using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// A durable <see cref="IBsyncLocalStore{TDocument}"/> in a Bit.BlazeDb database: Bsync's records, index entries and replica
/// state are rows of three tables of its own (<c>bsync_records</c>, <c>bsync_index</c>, <c>bsync_meta</c>), held in memory
/// like every BlazeDb row and journaled by BlazeDb's write-ahead log to OPFS or IndexedDB in the browser and to files on
/// the desktop. <see cref="BitBsyncStorageBlazeDb.UseBlazeDb"/> opens a database per account; open one yourself with
/// <see cref="BitBsyncStorageBlazeDb.AddBsyncReplicaTables"/> to keep replicas next to the application's own tables.
/// </summary>
/// <remarks>
/// <para>
/// Every <see cref="UpdateAsync"/> is one BlazeDb transaction: the records, their index entries, the clock high-water mark
/// and the cursor change together or not at all. With <see cref="BsyncBlazeDbDurability.Flushed"/> (the default) the store
/// then waits for <c>BlazeDbDatabase.FlushAsync</c> before it returns, so an acknowledged write is on storage; a flush that
/// fails is answered by a second transaction that puts every row back, and the write throws
/// <see cref="BsyncLocalStoreUnavailableException"/> (<c>quota</c> or <c>error</c>). Documents are stored as JSON written by
/// the supplied <see cref="JsonTypeInfo{T}"/> (source-generated metadata keeps the store trim/AOT safe). Index keys and
/// document ids are stored as text, which BlazeDb requires to be valid UTF-16.
/// </para>
/// <para>
/// Bsync's operations on one database take turns (reads included), so the store is safe on multi-threaded hosts as long
/// as nothing else uses the database on another thread at the same time. Opening a database written by a newer Bsync
/// throws <see cref="BsyncLocalStoreUnavailableException"/> (<c>outdated</c>) and changes nothing; a read-only replica
/// database is refused (<c>blocked</c>), since a replica must be able to write.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncBlazeDbLocalStore<TDocument> : IBsyncReplicaStore<TDocument>, IAsyncDisposable
    where TDocument : class, IBsyncEntity
{
    /// <summary>The layout of Bsync's tables this implementation writes and understands.</summary>
    public const int SchemaVersion = BsyncBlazeDbTables.SchemaVersion;

    private readonly BsyncBlazeDbTables _tables;
    private readonly string _collection;
    private readonly JsonTypeInfo<TDocument> _typeInfo;
    private readonly IReadOnlyList<BsyncIndex<TDocument>> _indexes;
    private readonly string _indexSignature;
    private readonly BsyncBlazeDbDurability _durability;
    private readonly List<BsyncBlazeDbChangeSet>? _capture;
    private bool _disposed;

    // Environment.TickCount64 of the last rebuild started by PrepareIndexAsync (P11); long.MinValue for none.
    private long _lastRebuild = long.MinValue;

    private BsyncBlazeDbLocalStore(BsyncBlazeDbTables tables, BsyncBlazeDbLocalStoreOptions options, JsonTypeInfo<TDocument> typeInfo, IReadOnlyList<BsyncIndex<TDocument>> indexes)
    {
        _tables = tables;
        _collection = options.Collection;
        _durability = options.Durability;
        _capture = options.Capture;
        _typeInfo = typeInfo;
        _indexes = indexes;
        _indexSignature = BsyncLocalStoreIndexing.Signature(indexes);
    }

    /// <summary>Called once the store is disposed (the registration closes an idle database with it).</summary>
    internal Func<ValueTask>? Released { get; set; }

    /// <summary>The database the replica lives in.</summary>
    internal BlazeDbDatabase Database => _tables.Database;

    /// <summary>Opens (creating its replica identity if needed) a store.</summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">The database was written by a newer Bsync (<c>outdated</c>) or is a read-only replica (<c>blocked</c>).</exception>
    public static Task<BsyncBlazeDbLocalStore<TDocument>> OpenAsync(
        BsyncBlazeDbLocalStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        CancellationToken cancellationToken = default) =>
        OpenAsync(options, typeInfo, [], cancellationToken);

    /// <summary>
    /// Opens (creating its replica identity if needed) a store that maintains <paramref name="indexes"/> (ADR-018). When the
    /// declared set differs from the one the stored index entries were built for, they are rebuilt once, here. Every store
    /// of a collection should declare the same indexes: a writer with a different set marks the entries unusable, and
    /// queries then evaluate in memory until a store with the right set is opened again.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">The database was written by a newer Bsync (<c>outdated</c>) or is a read-only replica (<c>blocked</c>).</exception>
    public static async Task<BsyncBlazeDbLocalStore<TDocument>> OpenAsync(
        BsyncBlazeDbLocalStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        IEnumerable<BsyncIndex<TDocument>> indexes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Database);
        ArgumentNullException.ThrowIfNull(typeInfo);
        if (!BsyncIds.IsValid(options.Collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(options));
        }

        if (options.Database.IsReadOnly && options.Capture is null)
        {
            throw new BsyncLocalStoreUnavailableException("blocked", "The BlazeDb database is a read-only replica; a Bsync replica needs the writer's database.");
        }

        var store = new BsyncBlazeDbLocalStore<TDocument>(BsyncBlazeDbTables.Of(options.Database), options, typeInfo, BsyncLocalStoreIndexing.Validate(indexes));
        await store.WriteAsync(
            undo =>
            {
                store._tables.EnsureSchema(undo);
                if (store._tables.GetMeta(store._collection, "incarnation") is null)
                {
                    undo.SetMeta(store._tables, store._collection, "replica_id", NewId());
                    undo.SetMeta(store._tables, store._collection, "incarnation", NewId());
                }

                store.RebuildIndexes(undo);
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        return store;
    }

    /// <summary>
    /// Multi-tab mode: a store that only reads a follower's read-only replica, or null when the collection is not ready
    /// there yet (no replica identity, or index entries built for another set): a write through the writer tab prepares it.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">The database was written by a newer Bsync (<c>outdated</c>).</exception>
    internal static async Task<BsyncBlazeDbLocalStore<TDocument>?> OpenReaderAsync(
        BsyncBlazeDbLocalStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        IReadOnlyList<BsyncIndex<TDocument>> indexes,
        CancellationToken cancellationToken)
    {
        var store = new BsyncBlazeDbLocalStore<TDocument>(BsyncBlazeDbTables.Of(options.Database), options, typeInfo, BsyncLocalStoreIndexing.Validate(indexes));
        var ready = await store.ReadAsync(
            () =>
            {
                if (store._tables.GetMeta("", "schema") is not { } schema)
                {
                    return false;
                }

                if (!int.TryParse(schema, NumberStyles.None, CultureInfo.InvariantCulture, out var version) || version > SchemaVersion)
                {
                    throw new BsyncLocalStoreUnavailableException(
                        "outdated",
                        $"The BlazeDb replica was written by a newer Bsync (layout '{schema}'; this version reads {SchemaVersion}). Update the app; the database was not changed.");
                }

                return store._tables.GetMeta(store._collection, "incarnation") is not null
                    && (store._indexes.Count == 0 || (store._tables.GetMeta(store._collection, "indexes") ?? string.Empty) == store._indexSignature);
            },
            cancellationToken).ConfigureAwait(false);
        return ready ? store : null;
    }

    /// <inheritdoc />
    public Task<BsyncRecord<TDocument>?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ReadAsync(() => _tables.Records.Get(BsyncBlazeDbTables.RecordKey(_collection, id)) is { } row ? ToRecord(row) : null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>> UpdateAsync(
        IReadOnlyList<BsyncRecordUpdate<TDocument>> updates,
        BsyncReplicaCursor? cursor = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updates);
        cancellationToken.ThrowIfCancellationRequested();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var update in updates)
        {
            ArgumentNullException.ThrowIfNull(update);
            if (!seen.Add(update.Id))
            {
                throw new ArgumentException($"Duplicate record id '{update.Id}' in one update.", nameof(updates));
            }
        }

        return WriteAsync<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>>(undo =>
        {
            var maintain = IndexesUsable(undo, invalidate: true);
            var highWater = ReadHighWater();
            var newHighWater = highWater;
            var results = new BsyncRecordUpdateResult<TDocument>[updates.Count];
            for (var i = 0; i < updates.Count; i++)
            {
                var update = updates[i];
                var row = _tables.Records.Get(BsyncBlazeDbTables.RecordKey(_collection, update.Id));

                // An independent copy of the committed state, rebuilt from its JSON.
                var before = row is null ? null : ToRecord(row);
                var next = update.Transform(before);
                if (next is null)
                {
                    // The caller never receives the transform's (possibly mutated) working copy (P13).
                    results[i] = new BsyncRecordUpdateResult<TDocument>(
                        row is null || update.ResultUnused ? null : update.Pure ? before : ToRecord(row),
                        Changed: false);
                    continue;
                }

                if (!string.Equals(next.Current.Id, update.Id, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Transform for '{update.Id}' returned a record with id '{next.Current.Id}'.");
                }

                var written = ToRow(next);
                undo.PutRecord(_tables, written);
                if (maintain)
                {
                    Reindex(undo, update.Id, next.MissingAfterReset || next.Current.Deleted ? null : next.Current);
                }

                newHighWater = Max(newHighWater, next.Current.UpdatedAt);
                if (next.Pending is { } pending)
                {
                    newHighWater = Max(newHighWater, pending.Payload.UpdatedAt);
                }

                // The committed state, rebuilt from the JSON written: as independent as a re-read. None when the caller
                // does not read it (P13).
                results[i] = new BsyncRecordUpdateResult<TDocument>(update.ResultUnused ? null : ToRecord(written), Changed: true);
            }

            if (newHighWater > highWater)
            {
                undo.SetMeta(_tables, _collection, "clock_high_water", newHighWater.Encode());
            }

            if (cursor is { } committed)
            {
                if (committed.Checkpoint.IsStart)
                {
                    undo.DeleteMeta(_tables, _collection, "checkpoint");
                }
                else
                {
                    undo.SetMeta(_tables, _collection, "checkpoint", committed.Checkpoint.Value!);
                }

                undo.SetMeta(_tables, _collection, "generation", committed.Generation.ToString(CultureInfo.InvariantCulture));
                undo.SetMeta(_tables, _collection, "resnapshot", committed.Resnapshot ? "1" : "0");
                undo.SetMeta(_tables, _collection, "purge_missing", committed.PurgeMissing ? "1" : "0");
            }

            return results;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetPendingAsync(
        int limit,
        IReadOnlySet<string>? exclude = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        return ReadAsync<IReadOnlyList<BsyncRecord<TDocument>>>(
            () => [.. _tables.Records
                .Range(
                    BsyncBlazeDbRecordRow.Indexes.Pending,
                    BlazeDbBound<(string?, string, string)>.At((_collection, "", "")),
                    BlazeDbBound<(string?, string, string)>.Exclusive((_collection, "\uffff", "")))
                .Where(row => exclude is null || !exclude.Contains(row.Id))
                .Take(limit)
                .Select(ToRecord)],
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<int> CountDirtyAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(() => _tables.Records.CountBy(BsyncBlazeDbRecordRow.Indexes.Dirty, (_collection, true)), cancellationToken);

    /// <inheritdoc />
    public Task<int> CountLiveAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(() => _tables.Records.CountBy(BsyncBlazeDbRecordRow.Indexes.Live, (_collection, true)), cancellationToken);

    /// <inheritdoc />
    public Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default) =>
        WriteAsync(undo =>
        {
            var gone = Rows()
                .Where(row => row is { IsDirty: false, ConflictServer: null, Deleted: true, BaseVersion: { } version } && version <= throughVersion && row.Generation == generation)
                .Select(row => row.Id)
                .ToList();
            foreach (var id in gone)
            {
                Remove(undo, id);
            }

            return gone.Count;
        }, cancellationToken);

    /// <inheritdoc />
    public Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(() =>
        {
            var rejected = _tables.Records.Lookup(BsyncBlazeDbRecordRow.Indexes.RejectedCollection, _collection).Where(row => row.IsDirty).ToList();
            return new BsyncIssueCounts(
                _tables.Records.CountBy(BsyncBlazeDbRecordRow.Indexes.ConflictCollection, _collection),
                rejected.Count,
                rejected.Count(row => row.RejectionCode == BsyncPushErrorCodes.GroupFailed));
        }, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) =>
        GetStaleAsync(generation, limit, null, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, string? afterId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        return ReadAsync<IReadOnlyList<BsyncRecord<TDocument>>>(
            () => [.. Rows(afterId).Where(row => !row.IsDirty && !row.Missing && row.Generation < generation).Take(limit).Select(ToRecord)],
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        return ReadAsync<IReadOnlyList<BsyncRecord<TDocument>>>(
            () => [.. _tables.Records.Lookup(BsyncBlazeDbRecordRow.Indexes.ConflictCollection, _collection).OrderBy(row => row.Id, StringComparer.Ordinal).Take(limit).Select(ToRecord)],
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        return ReadAsync<IReadOnlyList<BsyncRecord<TDocument>>>(
            () => [.. _tables.Records.Lookup(BsyncBlazeDbRecordRow.Indexes.RejectedCollection, _collection).OrderBy(row => row.Id, StringComparer.Ordinal).Take(limit).Select(ToRecord)],
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        cancellationToken.ThrowIfCancellationRequested();
        return WriteAsync(undo =>
        {
            var removed = 0;
            foreach (var id in ids.Distinct(StringComparer.Ordinal))
            {
                if (_tables.Records.Get(BsyncBlazeDbTables.RecordKey(_collection, id)) is { IsDirty: false, ConflictServer: null } row && row.Generation < generation)
                {
                    Remove(undo, id);
                    removed++;
                }
            }

            return removed;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<TDocument>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default) =>
        ReadAsync<IReadOnlyList<TDocument>>(
            () => [.. Rows().Where(row => !row.Missing && (includeDeleted || !row.Deleted)).Select(row => Deserialize(row.Current))],
            cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<TDocument>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        return ReadAsync<IReadOnlyList<TDocument>>(
            () => [.. Rows(afterId).Where(row => !row.Missing && (includeDeleted || !row.Deleted)).Take(limit).Select(row => Deserialize(row.Current))],
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(() => new BsyncReplicaCursor(
            new BsyncCheckpoint(_tables.GetMeta(_collection, "checkpoint")),
            _tables.GetMetaInt64(_collection, "generation"),
            _tables.GetMeta(_collection, "resnapshot") == "1",
            _tables.GetMeta(_collection, "purge_missing") == "1"),
            cancellationToken);

    /// <inheritdoc />
    public Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(ReadHighWater, cancellationToken);

    /// <inheritdoc />
    public Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default) =>
        WriteAsync(undo =>
        {
            undo.SetMeta(_tables, _collection, "clock_high_water", value.Encode());
            return true;
        }, cancellationToken);

    /// <summary>Returns the collection's replica id and current incarnation (each collection of a database has its own).</summary>
    public Task<BsyncReplicaIdentity> GetReplicaIdentityAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(ReadIdentity, cancellationToken);

    /// <summary>
    /// Assigns a new incarnation id. Call this when the database may be a copy (restored from an export, cloned to another
    /// device) before using it, and derive the HLC node id from the result.
    /// </summary>
    public Task<BsyncReplicaIdentity> BeginNewIncarnationAsync(CancellationToken cancellationToken = default) =>
        WriteAsync(undo =>
        {
            undo.SetMeta(_tables, _collection, "incarnation", NewId());
            return ReadIdentity();
        }, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryIndexAsync(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        if (Maintains(query.Index)
            && await ReadAsync(() => IndexesUsable(null, invalidate: false) ? Entries(query, after).Take(limit).Select(Document).ToList() : null, cancellationToken).ConfigureAwait(false) is { } documents)
        {
            return documents;
        }

        // Outside the turn: the in-memory evaluation reads through this store.
        return await BsyncLocalStoreIndexing.QueryAsync(this, query, after, limit, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> CountIndexAsync(BsyncIndexQuery<TDocument> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (Maintains(query.Index)
            && await ReadAsync(() => IndexesUsable(null, invalidate: false) ? Entries(query, null).Count() : (int?)null, cancellationToken).ConfigureAwait(false) is { } count)
        {
            return count;
        }

        return await BsyncLocalStoreIndexing.CountAsync(this, query, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> PrepareIndexAsync(BsyncIndex<TDocument> index, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(index);
        if (!Maintains(index))
        {
            return false;
        }

        if (await ReadAsync(() => IndexesUsable(null, invalidate: false), cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastRebuild);
        if ((last != long.MinValue && now - last < 60_000) || Interlocked.CompareExchange(ref _lastRebuild, now, last) != last)
        {
            return false;
        }

        return await WriteAsync(undo =>
        {
            RebuildIndexes(undo);
            return IndexesUsable(null, invalidate: false);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Marks the store closed. The database stays its opener's.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Released is { } released)
        {
            await released().ConfigureAwait(false);
        }
    }

    /// <summary>The collection's records in ordinal id order, after <paramref name="afterId"/> when given.</summary>
    private IEnumerable<BsyncBlazeDbRecordRow> Rows(string? afterId = null) =>
        _tables.Records.Range(
            BsyncBlazeDbRecordRow.Indexes.ById,
            afterId is null ? BlazeDbBound<(string, string)>.At((_collection, "")) : BlazeDbBound<(string, string)>.Exclusive((_collection, afterId)),
            BlazeDbBound<(string, string)>.Exclusive(BsyncBlazeDbTables.AfterCollection(_collection)));

    /// <summary>
    /// The entries of <paramref name="query"/>'s index in its range and order, after <paramref name="after"/>: the stored
    /// entries narrowed by the BlazeDb index, then decided by the query itself, as the in-memory store does.
    /// </summary>
    private IEnumerable<BsyncBlazeDbIndexRow> Entries(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after)
    {
        var name = query.Index.Name;

        // Every entry with key K sorts between (K, "") and (K + U+FFFF, ""); the query decides on the exact bounds.
        var low = query.Lower is null ? (_collection, name, "", "") : (_collection, name, query.Lower, "");
        var high = query.Upper is null
            ? (_collection, name + '\0', "", "")
            : (_collection, name, query.UpperExclusive ? query.Upper : query.Upper + '\uffff', "");
        if (after is { } resume)
        {
            // Continue from the last entry returned instead of skipping everything before it.
            var position = (_collection, name, resume.Key, resume.Id);
            if (query.IsDescending && Compare(position, high) < 0)
            {
                high = position;
            }
            else if (!query.IsDescending && Compare(position, low) > 0)
            {
                low = position;
            }
        }

        var entries = _tables.Index
            .Range(BsyncBlazeDbIndexRow.Indexes.Entries, BlazeDbBound<(string, string, string, string)>.At(low), BlazeDbBound<(string, string, string, string)>.At(high), query.IsDescending)
            .Where(row => query.Contains(row.Value));
        return after is { } cursor ? entries.Where(row => query.Compare(new BsyncIndexCursor(row.Value, row.Id), cursor) > 0) : entries;

        static int Compare((string, string, string, string) a, (string, string, string, string) b)
        {
            var c = string.CompareOrdinal(a.Item2, b.Item2);
            c = c != 0 ? c : string.CompareOrdinal(a.Item3, b.Item3);
            return c != 0 ? c : string.CompareOrdinal(a.Item4, b.Item4);
        }
    }

    private TDocument Document(BsyncBlazeDbIndexRow entry) =>
        Deserialize(_tables.Records.Get(BsyncBlazeDbTables.RecordKey(_collection, entry.Id))!.Current);

    private bool Maintains(BsyncIndex<TDocument> index) =>
        _indexes.Any(i => i.Name == index.Name && i.Version == index.Version);

    /// <summary>
    /// Whether the stored index entries were built for exactly this store's indexes. A writer with a different set
    /// (<paramref name="invalidate"/>) marks them unusable, since it cannot keep entries of indexes it does not know.
    /// </summary>
    private bool IndexesUsable(BsyncBlazeDbUndo? undo, bool invalidate)
    {
        var stored = _tables.GetMeta(_collection, "indexes") ?? string.Empty;
        if (stored == _indexSignature)
        {
            return true;
        }

        if (invalidate && stored != "!")
        {
            undo!.SetMeta(_tables, _collection, "indexes", "!");
        }

        return false;
    }

    /// <summary>
    /// Rebuilds the index entries when the stored set differs from this store's, in the caller's transaction. A store
    /// without indexes leaves them alone; if it writes, it marks them unusable instead.
    /// </summary>
    private void RebuildIndexes(BsyncBlazeDbUndo undo)
    {
        if (_indexes.Count == 0 || (_tables.GetMeta(_collection, "indexes") ?? string.Empty) == _indexSignature)
        {
            return;
        }

        foreach (var key in _tables.Index.Lookup(BsyncBlazeDbIndexRow.Indexes.Collection, _collection).Select(row => row.Key).ToList())
        {
            undo.DeleteIndex(_tables, key);
        }

        foreach (var row in Rows().Where(row => row.IsLive).ToList())
        {
            Reindex(undo, row.Id, Deserialize(row.Current));
        }

        undo.SetMeta(_tables, _collection, "indexes", _indexSignature);
    }

    /// <summary>Replaces a record's index entries: one per declared index while it is live and visible (<paramref name="live"/> set).</summary>
    private void Reindex(BsyncBlazeDbUndo undo, string id, TDocument? live)
    {
        foreach (var index in _indexes)
        {
            var key = BsyncBlazeDbTables.IndexKey(_collection, index.Name, id);
            if (live is null)
            {
                undo.DeleteIndex(_tables, key);
                continue;
            }

            var value = index.KeyOf(live);
            if (_tables.Index.Get(key)?.Value != value)
            {
                undo.PutIndex(_tables, new BsyncBlazeDbIndexRow { Key = key, Collection = _collection, Name = index.Name, Value = value, Id = id });
            }
        }
    }

    /// <summary>Removes a record and its index entries.</summary>
    private void Remove(BsyncBlazeDbUndo undo, string id)
    {
        undo.DeleteRecord(_tables, BsyncBlazeDbTables.RecordKey(_collection, id));
        foreach (var index in _indexes)
        {
            undo.DeleteIndex(_tables, BsyncBlazeDbTables.IndexKey(_collection, index.Name, id));
        }
    }

    private BsyncHlcTimestamp ReadHighWater() =>
        _tables.GetMeta(_collection, "clock_high_water") is { } value ? BsyncHlcTimestamp.Parse(value) : BsyncHlcTimestamp.MinValue;

    private BsyncReplicaIdentity ReadIdentity() =>
        new(_tables.GetMeta(_collection, "replica_id")!, _tables.GetMeta(_collection, "incarnation")!);

    /// <summary>Runs <paramref name="read"/> in the database's turn.</summary>
    private async Task<T> ReadAsync<T>(Func<T> read, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return read();
        }
        catch (ObjectDisposedException error)
        {
            throw Closed(error);
        }
        finally
        {
            Leave();
        }
    }

    /// <summary>Takes the database's turn, unless the caller holds it for this store (<see cref="BsyncBlazeDbLocalStoreOptions.Capture"/>).</summary>
    private Task EnterAsync(CancellationToken cancellationToken) =>
        _capture is null ? _tables.Gate.WaitAsync(cancellationToken) : Task.CompletedTask;

    private void Leave()
    {
        if (_capture is null)
        {
            _tables.Gate.Release();
        }
    }

    /// <summary>
    /// Runs <paramref name="write"/> as one transaction in the database's turn and, with <see cref="BsyncBlazeDbDurability.Flushed"/>,
    /// waits until it is on storage. A failed flush is taken back (see <see cref="BsyncBlazeDbUndo"/>).
    /// </summary>
    private async Task<T> WriteAsync<T>(Func<BsyncBlazeDbUndo, T> write, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var undo = new BsyncBlazeDbUndo();
            T result;
            try
            {
                result = _tables.Database.RunInTransaction(() => write(undo));
            }
            catch (Exception error) when (Translate(error, committed: false) is { } translated)
            {
                throw translated;
            }

            if (_capture is { } capture)
            {
                // A follower's write: the speculative transaction it joined is rolled back by the caller, who sends these rows on.
                capture.Add(undo.ToChangeSet(_tables));
                return result;
            }

            if (_durability == BsyncBlazeDbDurability.Flushed && !undo.IsEmpty)
            {
                try
                {
                    // The commit is made: only the flush is left, and it is not abandoned half-way.
                    await _tables.Database.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    try
                    {
                        _tables.Database.RunInTransaction(() => undo.Revert(_tables));
                    }
                    catch (Exception revertError)
                    {
                        throw new BsyncLocalStoreUnavailableException(
                            "error",
                            "The BlazeDb database could not flush a write, nor take it back: it stays in memory and reaches storage when a flush succeeds.",
                            new AggregateException(error, revertError));
                    }

                    throw Translate(error, committed: true)
                        ?? new BsyncLocalStoreUnavailableException("error", "The BlazeDb database could not flush the write to storage; it was taken back.", error);
                }
            }

            return result;
        }
        finally
        {
            Leave();
        }
    }

    /// <summary>The store's own exception for a failure of BlazeDb, or null for anything else (a transform's own exception).</summary>
    private Exception? Translate(Exception error, bool committed) => error switch
    {
        BlazeDbStorageQuotaExceededException => new BsyncLocalStoreUnavailableException(
            "quota",
            committed
                ? "The storage quota is exhausted: the write could not be flushed and was taken back."
                : "The storage quota is exhausted; nothing was committed.",
            error),
        BlazeDbDatabaseLockedException => new BsyncLocalStoreUnavailableException(
            "blocked",
            "This tab or process no longer holds the BlazeDb database's writer lock (another one took it over); nothing was committed.",
            error),
        ObjectDisposedException => Closed(error),
        _ => null,
    };

    private static BsyncLocalStoreUnavailableException Closed(Exception error) =>
        new("closed", "The BlazeDb database the replica lives in was closed.", error);

    private BsyncBlazeDbRecordRow ToRow(BsyncRecord<TDocument> record)
    {
        // Each distinct document instance is serialized once; a document equal to the current one is stored as a flag.
        var texts = new Dictionary<TDocument, string>(4, ReferenceEqualityComparer.Instance);
        string Json(TDocument document) => texts.TryGetValue(document, out var json) ? json : texts[document] = JsonSerializer.Serialize(document, _typeInfo);

        var current = Json(record.Current);
        var baseJson = record.Base is null ? null : Json(record.Base);
        var baseSame = baseJson is not null && string.Equals(baseJson, current, StringComparison.Ordinal);
        var payload = record.Pending is null ? null : Json(record.Pending.Payload);
        var payloadSame = payload is not null && string.Equals(payload, current, StringComparison.Ordinal);
        var observed = record.Observed is null ? null : Json(record.Observed);
        var observedSame = observed is not null && string.Equals(observed, current, StringComparison.Ordinal);
        var id = record.Current.Id;
        return new BsyncBlazeDbRecordRow
        {
            Key = BsyncBlazeDbTables.RecordKey(_collection, id),
            Collection = _collection,
            Id = id,
            Current = current,
            UpdatedAt = record.Current.UpdatedAt.Encode(),
            Deleted = record.Current.Deleted,
            Base = baseSame ? null : baseJson,
            BaseSame = baseSame,
            BaseVersion = record.BaseVersion,
            IsDirty = record.IsDirty,
            LocalRevision = record.LocalRevision,
            PendingId = record.Pending?.OperationId,
            PendingRevision = record.Pending?.Revision,
            PendingBase = record.Pending?.BaseVersion,
            PendingPayload = payloadSame ? null : payload,
            PayloadSame = payloadSame,
            PendingGroup = record.Pending?.Group,
            PendingGroupSize = record.Pending is { Group: not null } grouped ? grouped.GroupSize : null,
            RejectionRevision = record.Rejection?.Revision,
            RejectionCode = record.Rejection?.ErrorCode,
            RejectionMessage = record.Rejection?.Message,
            RejectionArguments = record.Rejection?.Arguments is { Count: > 0 } arguments
                ? JsonSerializer.Serialize(new Dictionary<string, string>(arguments, StringComparer.Ordinal), BsyncBlazeDbJson.Default.DictionaryStringString)
                : null,
            Observed = observedSame ? null : observed,
            ObservedSame = observedSame,
            ObservedVersion = record.ObservedVersion,
            Generation = record.Generation,
            Missing = record.MissingAfterReset,
            ConflictServer = record.Conflict is { } conflict ? Json(conflict.Server) : null,
            ConflictServerVersion = record.Conflict?.ServerVersion,
            ConflictLocal = record.Conflict is { } local ? Json(local.Local) : null,
            ConflictBase = record.Conflict?.Base is { } conflictBase ? Json(conflictBase) : null,
            ConflictEarlier = record.Conflict is { Earlier.Count: > 0 } earlier ? $"[{string.Join(',', earlier.Earlier.Select(Json))}]" : null,
            GroupId = record.Group?.Id,
            GroupMembers = record.Group is { } group ? JsonSerializer.Serialize(group.Members.ToArray(), BsyncBlazeDbJson.Default.StringArray) : null,
            SentGeneration = record.SentGeneration,
            ConfirmedRevision = record.ConfirmedRevision,
        };
    }

    private BsyncRecord<TDocument> ToRecord(BsyncBlazeDbRecordRow row)
    {
        // Equal texts share one deserialized copy: documents in records are never mutated in place (D9).
        var copies = new Dictionary<string, TDocument>(2, StringComparer.Ordinal);
        TDocument Copy(string json) => copies.TryGetValue(json, out var document) ? document : copies[json] = Deserialize(json);

        var current = Copy(row.Current);
        return new BsyncRecord<TDocument>(current, row.BaseSame ? current : row.Base is null ? null : Copy(row.Base), row.IsDirty)
        {
            BaseVersion = row.BaseVersion,
            LocalRevision = row.LocalRevision,
            Pending = row.PendingId is null
                ? null
                : new BsyncPendingOperation<TDocument>(row.PendingId, row.PendingRevision ?? 0, row.PendingBase, row.PayloadSame ? current : Copy(row.PendingPayload!))
                {
                    Group = row.PendingGroup,
                    GroupSize = row.PendingGroupSize ?? 0,
                },
            Rejection = row.RejectionCode is null
                ? null
                : new BsyncRejection(row.RejectionRevision ?? 0, row.RejectionCode, row.RejectionMessage)
                {
                    Arguments = row.RejectionArguments is { } arguments ? JsonSerializer.Deserialize(arguments, BsyncBlazeDbJson.Default.DictionaryStringString) : null,
                },
            Observed = row.ObservedSame ? current : row.Observed is null ? null : Copy(row.Observed),
            ObservedVersion = row.ObservedVersion,
            Generation = row.Generation,
            MissingAfterReset = row.Missing,
            Conflict = row.ConflictServer is null
                ? null
                : new BsyncConflict<TDocument>(Copy(row.ConflictServer), row.ConflictServerVersion ?? 0, Copy(row.ConflictLocal!), row.ConflictBase is null ? null : Copy(row.ConflictBase))
                {
                    Earlier = row.ConflictEarlier is null ? [] : DeserializeAll(row.ConflictEarlier),
                },
            Group = row.GroupId is null ? null : new BsyncGroup(row.GroupId, JsonSerializer.Deserialize(row.GroupMembers ?? "[]", BsyncBlazeDbJson.Default.StringArray)!),
            SentGeneration = row.SentGeneration,
            ConfirmedRevision = row.ConfirmedRevision,
        };
    }

    private TDocument Deserialize(string json) =>
        JsonSerializer.Deserialize(json, _typeInfo) ?? throw new InvalidDataException("A stored document deserialized to null.");

    private TDocument[] DeserializeAll(string array)
    {
        using var documents = JsonDocument.Parse(array);
        return [.. documents.RootElement.EnumerateArray().Select(document => Deserialize(document.GetRawText()))];
    }

    private static BsyncHlcTimestamp Max(BsyncHlcTimestamp a, BsyncHlcTimestamp b) => a >= b ? a : b;

    private static string NewId() => Guid.NewGuid().ToString("N");
}
