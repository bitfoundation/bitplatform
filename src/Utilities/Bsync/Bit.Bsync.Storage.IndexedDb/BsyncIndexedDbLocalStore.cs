using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// A durable <see cref="IBsyncLocalStore{TDocument}"/> in the browser's IndexedDB, through a small JavaScript
/// module (<c>_content/Bit.Bsync.Storage.IndexedDb/bit-bsync-indexeddb.js</c>).
/// </summary>
/// <remarks>
/// <para>
/// Updates are optimistic: records are read with a write stamp, the transforms run in .NET, and the new
/// states, cursor and clock high-water mark are committed in one readwrite IndexedDB transaction only if no
/// stamp changed; otherwise the update is retried. No transaction spans a .NET await, and concurrent tabs
/// can never commit over each other's newer state. Commits request <c>durability: "strict"</c>.
/// </para>
/// <para>
/// Browsers may evict storage under pressure unless the origin was granted persistence
/// (<see cref="BsyncBrowserStorage.RequestPersistenceAsync"/>), and private browsing modes may discard it when the session
/// ends. Failures surface as <see cref="BsyncLocalStoreUnavailableException"/>, never as silent success.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed partial class BsyncIndexedDbLocalStore<TDocument> : IBsyncReplicaStore<TDocument>, IAsyncDisposable
    where TDocument : class, IBsyncEntity
{
    private const string ModulePath = "./_content/Bit.Bsync.Storage.IndexedDb/bit-bsync-indexeddb.js";

    private readonly IJSObjectReference _module;
    private readonly int _handle;
    private readonly string _collection;
    private readonly JsonTypeInfo<TDocument> _typeInfo;
    private readonly int _maxAttempts;
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly IReadOnlyList<BsyncIndex<TDocument>> _indexes;
    private readonly string _indexSignature;
    private int _disposed;

    private BsyncIndexedDbLocalStore(IJSObjectReference module, int handle, BsyncIndexedDbStoreOptions options, JsonTypeInfo<TDocument> typeInfo, IReadOnlyList<BsyncIndex<TDocument>> indexes)
    {
        _indexes = indexes;
        _indexSignature = BsyncLocalStoreIndexing.Signature(indexes);
        _module = module;
        _handle = handle;
        _collection = options.Collection;
        _typeInfo = typeInfo;
        _maxAttempts = options.MaxCommitAttempts;
    }

    /// <summary>Opens (creating if needed) the store. Call only after the browser runtime is interactive.</summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">IndexedDB is unavailable, blocked or newer than this application.</exception>
    public static Task<BsyncIndexedDbLocalStore<TDocument>> OpenAsync(
        IJSRuntime js,
        BsyncIndexedDbStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        CancellationToken cancellationToken = default) =>
        OpenAsync(js, options, typeInfo, [], cancellationToken);

    /// <summary>
    /// Opens (creating if needed) a store that maintains <paramref name="indexes"/> (ADR-018); keys of existing records
    /// are built here when the declared set changed. Every tab's store of a collection should declare the same indexes:
    /// a writer with another set marks the keys unusable, and queries are then evaluated in memory until a store with
    /// the right set opens again. Call only after the browser runtime is interactive.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">IndexedDB is unavailable, blocked or newer than this application.</exception>
    public static async Task<BsyncIndexedDbLocalStore<TDocument>> OpenAsync(
        IJSRuntime js,
        BsyncIndexedDbStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        IEnumerable<BsyncIndex<TDocument>> indexes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(typeInfo);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.DatabaseName);
        if (!BsyncIds.IsValid(options.Collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(options));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxCommitAttempts, 1, nameof(options.MaxCommitAttempts));

        var module = await ImportAsync(js, cancellationToken).ConfigureAwait(false);
        if (options.EncryptionKey is { Length: not 32 })
        {
            throw new ArgumentException("An encryption key is 32 bytes (256 bits).", nameof(options));
        }

        var key = options.EncryptionKey is { } bytes ? Convert.ToBase64String(bytes) : null;
        var handle = await Call(() => module.InvokeAsync<int>("open", cancellationToken, options.DatabaseName, (int)options.BlockedTimeout.TotalMilliseconds, key)).ConfigureAwait(false);
        var store = new BsyncIndexedDbLocalStore<TDocument>(module, handle, options, typeInfo, BsyncLocalStoreIndexing.Validate(indexes));
        await store.RebuildIndexesAsync(cancellationToken).ConfigureAwait(false);
        return store;
    }

    /// <summary>
    /// Deletes the replica of <paramref name="collection"/> from <paramref name="databaseName"/> (its records and metadata),
    /// and the database once nothing of any collection is left in it. Close that collection's stores first.
    /// </summary>
    internal static async Task DeleteCollectionAsync(IJSRuntime js, string databaseName, string collection, TimeSpan blockedTimeout, CancellationToken cancellationToken = default)
    {
        var module = await ImportAsync(js, cancellationToken).ConfigureAwait(false);
        await Call(() => module.InvokeVoidAsync("deleteCollection", cancellationToken, databaseName, (int)blockedTimeout.TotalMilliseconds, collection)).ConfigureAwait(false);
    }

    /// <summary>Deletes a whole database (all collections). For account removal and tests.</summary>
    public static async Task DeleteDatabaseAsync(IJSRuntime js, string databaseName, CancellationToken cancellationToken = default)
    {
        var module = await ImportAsync(js, cancellationToken).ConfigureAwait(false);
        await Call(() => module.InvokeVoidAsync("deleteDatabase", cancellationToken, databaseName)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<BsyncRecord<TDocument>?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        var read = await ReadManyAsync([id], cancellationToken).ConfigureAwait(false);
        Remember([id], read.Records);
        return read.Records[0] is { } record ? ToRecord(record) : null;
    }

    // P10: the stored state (with its stamp) of records this tab last read or wrote, so a local write usually needs one
    // call (the commit). A guess that is no longer current costs nothing but a retry: the commit compares stamps and
    // answers a conflict with the current records. Bounded; cleared when it grows too large.
    private readonly Dictionary<string, BsyncIdbRecord?> _known = new(StringComparer.Ordinal);
    private readonly Lock _knownGate = new();
    private (int Count, long At)? _dirtyAfterCommit;

    private void Remember(IReadOnlyList<string> ids, IReadOnlyList<BsyncIdbRecord?> records)
    {
        lock (_knownGate)
        {
            if (_known.Count > 4096)
            {
                _known.Clear();
            }

            for (var i = 0; i < ids.Count; i++)
            {
                _known[ids[i]] = records[i];
            }
        }
    }

    private void Forget()
    {
        lock (_knownGate)
        {
            _known.Clear();
            _dirtyAfterCommit = null;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>> UpdateAsync(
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

        // Writers in this tab take turns; only writers in other tabs can make a commit conflict.
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await CommitWithRetriesAsync(updates, cursor, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private async Task<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>> CommitWithRetriesAsync(
        IReadOnlyList<BsyncRecordUpdate<TDocument>> updates,
        BsyncReplicaCursor? cursor,
        CancellationToken cancellationToken)
    {
        var ids = updates.Select(u => u.Id).ToArray();

        // P10: start from what this tab knows; an id it has never seen is assumed absent (a new document). A wrong guess
        // is answered with the current records, which the next attempt uses.
        var known = new List<BsyncIdbRecord?>(ids.Length);
        var guessed = false;
        lock (_knownGate)
        {
            foreach (var id in ids)
            {
                guessed |= !_known.TryGetValue(id, out var record);
                known.Add(record);
            }
        }

        var read = new BsyncIdbRead(known, null);
        for (var attempt = 1; ; attempt++)
        {
            var entries = new List<BsyncIdbCommitEntry>(updates.Count);
            var results = new List<BsyncRecordUpdateResult<TDocument>>(updates.Count);
            BsyncHlcTimestamp? highWater = null;
            var reread = false;
            for (var i = 0; i < updates.Count; i++)
            {
                var stored = read.Records[i];
                var existing = stored is null ? null : ToRecord(stored);
                BsyncRecord<TDocument>? next;
                try
                {
                    next = updates[i].Transform(existing);
                }
                catch when (guessed)
                {
                    // A transform that needs the record (or refuses a missing one) was given a guess: read, then decide
                    // again; a second failure on the real state is the caller's.
                    reread = true;
                    break;
                }

                if (next is null)
                {
                    // A pure transform left its input alone, so it is the result; none when the caller ignores it (P10).
                    entries.Add(new BsyncIdbCommitEntry(ids[i], null, stored?.Stamp));
                    results.Add(new BsyncRecordUpdateResult<TDocument>(
                        stored is null || updates[i].ResultUnused ? null : updates[i].Pure ? existing : ToRecord(stored),
                        Changed: false));
                    continue;
                }

                if (!string.Equals(next.Current.Id, ids[i], StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Transform for '{ids[i]}' returned a record with id '{next.Current.Id}'.");
                }

                var dto = ToDto(next);
                entries.Add(new BsyncIdbCommitEntry(ids[i], dto, stored?.Stamp));
                results.Add(new BsyncRecordUpdateResult<TDocument>(updates[i].ResultUnused ? null : ToRecord(dto), Changed: true));
                highWater = Max(highWater, next.Current.UpdatedAt);
                if (next.Pending is { } pending)
                {
                    highWater = Max(highWater, pending.Payload.UpdatedAt);
                }
            }

            if (reread)
            {
                read = await ReadManyAsync(ids, cancellationToken).ConfigureAwait(false);
                Remember(ids, read.Records);
                guessed = false;
                attempt--;
                continue;
            }

            var meta = highWater is null && cursor is null
                ? null
                : new BsyncIdbMetaUpdate(
                    highWater?.Encode(),
                    cursor is { } c ? new BsyncIdbCursor(c.Checkpoint.Value, c.Generation.ToString(CultureInfo.InvariantCulture), c.Resnapshot, c.PurgeMissing) : null);

            cancellationToken.ThrowIfCancellationRequested();
            var answer = await Call(() => _module.InvokeAsync<string>(
                "commit",
                CancellationToken.None,
                _handle,
                _collection,
                JsonSerializer.Serialize(entries, BsyncIdbJsonContext.Default.ListBsyncIdbCommitEntry),
                meta is null ? null : JsonSerializer.Serialize(meta, BsyncIdbJsonContext.Default.BsyncIdbMetaUpdate),
                _indexSignature)).ConfigureAwait(false);
            var outcome = JsonSerializer.Deserialize(answer, BsyncIdbJsonContext.Default.BsyncIdbCommitResult)!;

            if (outcome.Outcome == "ok")
            {
                // The records as stored now, with their new stamps, are what this tab knows next.
                var stored = new List<BsyncIdbRecord?>(ids.Length);
                for (var i = 0; i < ids.Length; i++)
                {
                    if (entries[i].Record is { } written)
                    {
                        written.Stamp = outcome.Stamps![i];
                        stored.Add(written);
                    }
                    else
                    {
                        stored.Add(read.Records[i]);
                    }
                }

                Remember(ids, stored);
                lock (_knownGate)
                {
                    _dirtyAfterCommit = (outcome.Dirty, Environment.TickCount64);
                }

                return results;
            }

            read = new BsyncIdbRead(outcome.Records!, null);
            Remember(ids, read.Records);
            guessed = false; // the records are now as stored

            if (attempt >= _maxAttempts)
            {
                throw new BsyncLocalStoreUnavailableException("error", $"The update did not commit after {attempt} attempts because other tabs kept changing the same records.");
            }

            // Another tab committed first; back off a little (with jitter) before re-reading.
            await Task.Delay(Random.Shared.Next(1, 5 * attempt), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetPendingAsync(int limit, IReadOnlySet<string>? exclude = null, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var json = await Call(() => _module.InvokeAsync<string>("pending", cancellationToken, _handle, _collection, limit, exclude?.ToArray() ?? [])).ConfigureAwait(false);
        return ToRecords(json);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Right after a commit of this store (within 250 ms), answers with the count that commit took in its own
    /// transaction instead of another call (P10); the count after a local write is what a session reads next.
    /// </remarks>
    public Task<int> CountDirtyAsync(CancellationToken cancellationToken = default)
    {
        lock (_knownGate)
        {
            if (_dirtyAfterCommit is { } recent && Environment.TickCount64 - recent.At < 250)
            {
                _dirtyAfterCommit = null;
                return Task.FromResult(recent.Count);
            }
        }

        return Call(() => _module.InvokeAsync<int>("countDirty", cancellationToken, _handle, _collection).AsTask());
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) =>
        GetStaleAsync(generation, limit, null, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, string? afterId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var json = await Call(() => _module.InvokeAsync<string>("stale", cancellationToken, _handle, _collection, generation.ToString(CultureInfo.InvariantCulture), limit, afterId)).ConfigureAwait(false);
        return ToRecords(json);
    }

    /// <inheritdoc />
    public Task<int> CountLiveAsync(CancellationToken cancellationToken = default) =>
        Call(() => _module.InvokeAsync<int>("countLive", cancellationToken, _handle, _collection).AsTask());

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var json = await Call(() => _module.InvokeAsync<string>("conflicts", cancellationToken, _handle, _collection, limit)).ConfigureAwait(false);
        return ToRecords(json);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var json = await Call(() => _module.InvokeAsync<string>("rejected", cancellationToken, _handle, _collection, limit)).ConfigureAwait(false);
        return ToRecords(json);
    }

    /// <inheritdoc />
    public async Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default)
    {
        Forget();
        ArgumentNullException.ThrowIfNull(ids);
        cancellationToken.ThrowIfCancellationRequested();
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Call(() => _module.InvokeAsync<int>("purge", CancellationToken.None, _handle, _collection, ids.ToArray(), generation.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Checks and removes in one readwrite transaction, so a tombstone another tab re-created or changed since is kept;
    /// documents are neither decrypted nor read into .NET.
    /// </remarks>
    public async Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default)
    {
        Forget();
        cancellationToken.ThrowIfCancellationRequested();
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Call(() => _module.InvokeAsync<int>(
                "purgeTombstones", CancellationToken.None, _handle, _collection, throughVersion.ToString(CultureInfo.InvariantCulture), generation.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>Counted in the database, in one transaction, without reading the documents.</remarks>
    public async Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default)
    {
        var json = await Call(() => _module.InvokeAsync<string>("countIssues", cancellationToken, _handle, _collection, BsyncPushErrorCodes.GroupFailed)).ConfigureAwait(false);
        return JsonSerializer.Deserialize(json, BsyncIdbJsonContext.Default.BsyncIssueCounts)!;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        var utf8 = await Call(() => _module.InvokeAsync<byte[]>("query", cancellationToken, _handle, _collection, includeDeleted)).ConfigureAwait(false);
        return Documents(utf8)!;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var utf8 = await Call(() => _module.InvokeAsync<byte[]>("queryPage", cancellationToken, _handle, _collection, afterId, limit, includeDeleted)).ConfigureAwait(false);
        return Documents(utf8)!;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryIndexAsync(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        if (Maintains(query.Index))
        {
            var utf8 = await Call(() => _module.InvokeAsync<byte[]>(
                "queryIndex",
                cancellationToken,
                _handle,
                _collection,
                _indexSignature,
                query.Index.Name,
                query.Lower,
                query.LowerExclusive,
                query.Upper,
                query.UpperExclusive,
                after?.Key,
                after?.Id,
                query.IsDescending,
                limit)).ConfigureAwait(false);
            if (Documents(utf8) is { } page)
            {
                return page;
            }
        }

        return await BsyncLocalStoreIndexing.QueryAsync(this, query, after, limit, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> CountIndexAsync(BsyncIndexQuery<TDocument> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (Maintains(query.Index))
        {
            var count = await Call(() => _module.InvokeAsync<int>(
                "countIndex", cancellationToken, _handle, _collection, _indexSignature, query.Index.Name, query.Lower, query.LowerExclusive, query.Upper, query.UpperExclusive).AsTask()).ConfigureAwait(false);
            if (count >= 0)
            {
                return count;
            }
        }

        return await BsyncLocalStoreIndexing.CountAsync(this, query, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The index set the stored keys were built for (tests).</summary>
    internal Task<string> IndexStateAsync() => Call(() => _module.InvokeAsync<string>("indexState", CancellationToken.None, _handle, _collection).AsTask());

    private bool Maintains(BsyncIndex<TDocument> index) => _indexes.Any(i => i.Name == index.Name && i.Version == index.Version);

    // Environment.TickCount64 of the last rebuild started by PrepareIndexAsync (P11); long.MinValue for none.
    private long _lastRebuild = long.MinValue;

    /// <inheritdoc />
    public async Task<bool> PrepareIndexAsync(BsyncIndex<TDocument> index, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(index);
        if (!Maintains(index))
        {
            return false;
        }

        if (await IndexStateAsync().ConfigureAwait(false) == _indexSignature)
        {
            return true;
        }

        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastRebuild);
        if ((last != long.MinValue && now - last < 60_000) || Interlocked.CompareExchange(ref _lastRebuild, now, last) != last)
        {
            return false;
        }

        await RebuildIndexesAsync(cancellationToken).ConfigureAwait(false);
        return await IndexStateAsync().ConfigureAwait(false) == _indexSignature;
    }

    /// <summary>Builds the keys of existing records when the declared set differs from the one they were built for.</summary>
    private async Task RebuildIndexesAsync(CancellationToken cancellationToken)
    {
        if (_indexes.Count == 0)
        {
            return;
        }

        var token = await Call(() => _module.InvokeAsync<string>("beginReindex", cancellationToken, _handle, _collection, _indexSignature).AsTask()).ConfigureAwait(false);
        if (token.Length == 0)
        {
            return;
        }

        string? after = null;
        while (true)
        {
            var json = await Call(() => _module.InvokeAsync<string>("scanLive", cancellationToken, _handle, _collection, after, 200).AsTask()).ConfigureAwait(false);
            var page = JsonSerializer.Deserialize(json, BsyncIdbJsonContext.Default.ListBsyncIdbLiveRecord)!;
            if (page.Count == 0)
            {
                break;
            }

            var keys = page.Select(r => new BsyncIdbIndexKeys(r.Id, r.Stamp, KeysOf(Deserialize(r.Current)))).ToList();
            await Call(() => _module.InvokeVoidAsync("reindex", cancellationToken, _handle, _collection, JsonSerializer.Serialize(keys, BsyncIdbJsonContext.Default.ListBsyncIdbIndexKeys))).ConfigureAwait(false);
            after = page[^1].Id;
        }

        await Call(() => _module.InvokeAsync<bool>("endReindex", cancellationToken, _handle, _collection, _indexSignature, token).AsTask()).ConfigureAwait(false);
    }

    private Dictionary<string, string> KeysOf(TDocument document)
    {
        var keys = new Dictionary<string, string>(_indexes.Count, StringComparer.Ordinal);
        foreach (var index in _indexes)
        {
            keys[index.Name] = index.KeyOf(document);
        }

        return keys;
    }

    /// <inheritdoc />
    public async Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default)
    {
        var meta = await GetMetaAsync(cancellationToken).ConfigureAwait(false);
        return new BsyncReplicaCursor(new BsyncCheckpoint(meta.Checkpoint), long.Parse(meta.Generation, CultureInfo.InvariantCulture), meta.Resnapshot, meta.PurgeMissing);
    }

    /// <inheritdoc />
    public async Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default)
    {
        var meta = await GetMetaAsync(cancellationToken).ConfigureAwait(false);
        return meta.HighWater is null ? BsyncHlcTimestamp.MinValue : BsyncHlcTimestamp.Parse(meta.HighWater);
    }

    /// <inheritdoc />
    public Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default) =>
        Call(() => _module.InvokeVoidAsync("setHighWater", cancellationToken, _handle, _collection, value.Encode()));

    /// <summary>Returns the database's replica id and current incarnation.</summary>
    public async Task<BsyncReplicaIdentity> GetReplicaIdentityAsync(CancellationToken cancellationToken = default)
    {
        var meta = await GetMetaAsync(cancellationToken).ConfigureAwait(false);
        return new BsyncReplicaIdentity(meta.ReplicaId!, meta.Incarnation!);
    }

    /// <summary>Assigns a new incarnation id (after the database may have been copied or restored).</summary>
    public async Task<BsyncReplicaIdentity> BeginNewIncarnationAsync(CancellationToken cancellationToken = default)
    {
        await Call(() => _module.InvokeVoidAsync("newIncarnation", cancellationToken, _handle)).ConfigureAwait(false);
        return await GetReplicaIdentityAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            try
            {
                await _module.InvokeVoidAsync("close", _handle).ConfigureAwait(false);
            }
            catch (JSDisconnectedException)
            {
                // The page is gone; the browser closes the connection.
            }
        }
    }

    internal static async Task<IJSObjectReference> ImportAsync(IJSRuntime js, CancellationToken cancellationToken) =>
        await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath).ConfigureAwait(false);

    internal static async Task<T> Call<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (JSException error)
        {
            throw Translate(error);
        }
    }

    internal static Task<T> Call<T>(Func<ValueTask<T>> call) => Call(() => call().AsTask());

    internal static async Task Call(Func<ValueTask> call)
    {
        try
        {
            await call().ConfigureAwait(false);
        }
        catch (JSException error)
        {
            throw Translate(error);
        }
    }

    private static Exception Translate(JSException error)
    {
        var match = StoreError().Match(error.Message);
        return match.Success
            ? new BsyncLocalStoreUnavailableException(match.Groups[1].Value, match.Groups[2].Value.Trim(), error)
            : new BsyncLocalStoreUnavailableException("error", error.Message, error);
    }

    [GeneratedRegex(@"Bsync:([a-z-]+):([^\r\n]*)")]
    private static partial Regex StoreError();

    private static BsyncHlcTimestamp Max(BsyncHlcTimestamp? a, BsyncHlcTimestamp b) => a is { } x && x >= b ? x : b;

    private static string? Text(long? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static long? Number(string? value) => value is null ? null : long.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    private async Task<BsyncIdbRead> ReadManyAsync(string[] ids, CancellationToken cancellationToken)
    {
        var json = await Call(() => _module.InvokeAsync<string>("readMany", cancellationToken, _handle, _collection, ids)).ConfigureAwait(false);
        return JsonSerializer.Deserialize(json, BsyncIdbJsonContext.Default.BsyncIdbRead)!;
    }

    private async Task<BsyncIdbMeta> GetMetaAsync(CancellationToken cancellationToken)
    {
        var json = await Call(() => _module.InvokeAsync<string>("getMeta", cancellationToken, _handle, _collection)).ConfigureAwait(false);
        return JsonSerializer.Deserialize(json, BsyncIdbJsonContext.Default.BsyncIdbMeta)!;
    }

    private List<BsyncRecord<TDocument>> ToRecords(string json) =>
        JsonSerializer.Deserialize(json, BsyncIdbJsonContext.Default.ListBsyncIdbRecord)!.Select(ToRecord).ToList();

    private BsyncIdbRecord ToDto(BsyncRecord<TDocument> record)
    {
        // A clean record's base, a fresh pending payload and an acknowledged observed copy usually equal the current
        // document: they are flagged instead of stored (and sealed) again (P10).
        var current = Serialize(record.Current);
        string? Other(TDocument? document) => document is null ? null : ReferenceEquals(document, record.Current) ? current : Serialize(document);
        var baseJson = Other(record.Base);
        var payload = Other(record.Pending?.Payload);
        var observed = Other(record.Observed);
        var dto = ToDto(record, current);
        dto.BaseSame = baseJson is not null && baseJson == current;
        dto.Base = dto.BaseSame ? null : baseJson;
        dto.PayloadSame = payload is not null && payload == current;
        dto.PendingPayload = dto.PayloadSame ? null : payload;
        dto.ObservedSame = observed is not null && observed == current;
        dto.Observed = dto.ObservedSame ? null : observed;
        return dto;
    }

    private BsyncIdbRecord ToDto(BsyncRecord<TDocument> record, string current) => new()
    {
        Id = record.Current.Id,
        Current = current,
        UpdatedAt = record.Current.UpdatedAt.Encode(),
        Deleted = record.Current.Deleted,
        BaseVersion = Text(record.BaseVersion),
        IsDirty = record.IsDirty,
        LocalRevision = Text(record.LocalRevision)!,
        PendingId = record.Pending?.OperationId,
        PendingRevision = Text(record.Pending?.Revision),
        PendingBaseVersion = Text(record.Pending?.BaseVersion),
        RejectionRevision = Text(record.Rejection?.Revision),
        RejectionCode = record.Rejection?.ErrorCode,
        RejectionMessage = record.Rejection?.Message,
        RejectionArguments = record.Rejection?.Arguments is { Count: > 0 } arguments ? new Dictionary<string, string>(arguments, StringComparer.Ordinal) : null,
        ObservedVersion = Text(record.ObservedVersion),
        Generation = Text(record.Generation)!,
        Missing = record.MissingAfterReset,
        ConflictServer = record.Conflict is { } c ? Serialize(c.Server) : null,
        ConflictServerVersion = Text(record.Conflict?.ServerVersion),
        ConflictLocal = record.Conflict is { } cl ? Serialize(cl.Local) : null,
        ConflictBase = record.Conflict?.Base is { } cb ? Serialize(cb) : null,
        ConflictEarlier = record.Conflict is { Earlier.Count: > 0 } ce ? $"[{string.Join(',', ce.Earlier.Select(Serialize))}]" : null,
        GroupId = record.Group?.Id,
        GroupMembers = record.Group?.Members.ToList(),
        PendingGroup = record.Pending?.Group,
        PendingGroupSize = record.Pending is { Group: not null } pending ? pending.GroupSize : null,
        SentGeneration = Text(record.SentGeneration),
        ConfirmedRevision = Text(record.ConfirmedRevision),
        IndexKeys = _indexes.Count == 0 || record.Current.Deleted || record.MissingAfterReset ? null : KeysOf(record.Current),
    };

    private BsyncRecord<TDocument> ToRecord(BsyncIdbRecord dto)
    {
        // Flagged fields share the current document's copy: documents in records are never mutated in place (D9).
        var current = Deserialize(dto.Current);
        return ToRecord(dto, current, dto.BaseSame ? current : dto.Base is null ? null : Deserialize(dto.Base));
    }

    private BsyncRecord<TDocument> ToRecord(BsyncIdbRecord dto, TDocument current, TDocument? baseDocument) =>
        new(current, baseDocument, dto.IsDirty)
        {
            BaseVersion = Number(dto.BaseVersion),
            LocalRevision = Number(dto.LocalRevision) ?? 0,
            Pending = dto.PendingId is null
                ? null
                : new BsyncPendingOperation<TDocument>(dto.PendingId, Number(dto.PendingRevision) ?? 0, Number(dto.PendingBaseVersion), dto.PayloadSame ? current : Deserialize(dto.PendingPayload!))
                {
                    Group = dto.PendingGroup,
                    GroupSize = dto.PendingGroupSize ?? 0,
                },
            Rejection = dto.RejectionCode is null ? null : new BsyncRejection(Number(dto.RejectionRevision) ?? 0, dto.RejectionCode, dto.RejectionMessage) { Arguments = dto.RejectionArguments },
            Observed = dto.ObservedSame ? current : dto.Observed is null ? null : Deserialize(dto.Observed),
            ObservedVersion = Number(dto.ObservedVersion),
            Generation = Number(dto.Generation) ?? 0,
            MissingAfterReset = dto.Missing,
            Conflict = dto.ConflictLocal is null
                ? null
                : new BsyncConflict<TDocument>(
                    Deserialize(dto.ConflictServer!),
                    Number(dto.ConflictServerVersion) ?? 0,
                    Deserialize(dto.ConflictLocal),
                    dto.ConflictBase is null ? null : Deserialize(dto.ConflictBase))
                {
                    Earlier = dto.ConflictEarlier is null ? [] : DeserializeAll(dto.ConflictEarlier),
                },
            Group = dto.GroupId is null ? null : new BsyncGroup(dto.GroupId, dto.GroupMembers ?? []),
            SentGeneration = Number(dto.SentGeneration),
            ConfirmedRevision = Number(dto.ConfirmedRevision),
        };

    private string Serialize(TDocument document) => JsonSerializer.Serialize(document, _typeInfo);

    private TDocument[] DeserializeAll(string array)
    {
        using var documents = JsonDocument.Parse(array);
        return [.. documents.RootElement.EnumerateArray().Select(document => Deserialize(document.GetRawText()))];
    }

    /// <summary>
    /// P9: a JSON array of documents as UTF-8 bytes, read in one pass with the document's metadata; null for <c>null</c>
    /// (the store could not answer from its index).
    /// </summary>
    private List<TDocument>? Documents(byte[] utf8)
    {
        var reader = new Utf8JsonReader(utf8);
        if (!reader.Read() || reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected an array of documents.");
        }

        var documents = new List<TDocument>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            documents.Add(JsonSerializer.Deserialize(ref reader, _typeInfo) ?? throw new JsonException("A stored document is null."));
        }

        return documents;
    }

    private TDocument Deserialize(string json) =>
        JsonSerializer.Deserialize(json, _typeInfo) ?? throw new InvalidDataException("A stored document deserialized to null.");
}
