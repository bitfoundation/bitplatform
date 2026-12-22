using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bit.Bsqlite;

namespace Bit.Bsync;

/// <summary>
/// A durable <see cref="IBsyncLocalStore{TDocument}"/> in a Bit.Bsqlite database: SQLite in the browser (OPFS, IndexedDB,
/// Cache Storage or memory, in Bsqlite's worker) and in a file on the device in Blazor Hybrid. It keeps the SQLite store's
/// tables (<c>bs_meta</c>, <c>bs_records</c>, <c>bs_index</c>) and statements, so the application's own tables, for example
/// its EF Core model, can live in the same database. The schema version is a row of Bsync's metadata, never
/// <c>PRAGMA user_version</c>, which stays the application's (a database an earlier Bsync wrote has its version moved there
/// once and <c>user_version</c> set back to 0).
/// </summary>
/// <remarks>
/// <para>
/// Every <see cref="UpdateAsync"/> is one <c>BEGIN IMMEDIATE</c> transaction, so updates from any number of store
/// instances, tabs and windows on the same database are serialized and atomic. Its reads and writes each cross to the
/// engine once per batch of records, not once per record.
/// </para>
/// <para>
/// The connection is the application's: Bsync's operations take turns with each other on it, and a transaction the
/// application holds on it (an EF Core <c>SaveChangesAsync</c>, say) makes Bsync's writes wait for it. Do not call Bsync
/// while the same code holds a Bsqlite transaction: Bsqlite refuses the nested transaction.
/// </para>
/// <para>
/// Documents are stored as JSON produced by the supplied <see cref="JsonTypeInfo{T}"/> (source-generated metadata keeps the
/// store trim/AOT safe). Opening a database with a newer Bsync schema throws <see cref="BsyncLocalStoreUnavailableException"/>
/// (<c>outdated</c>) and changes nothing.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncBsqliteLocalStore<TDocument> : IBsyncReplicaStore<TDocument>, IAsyncDisposable
    where TDocument : class, IBsyncEntity
{
    /// <summary>The schema version this implementation creates and understands (the SQLite store's).</summary>
    public const int SchemaVersion = BsyncSqliteSchema.CurrentVersion;

    // Ids per IN list and commands per batch: well under SQLite's variable limit, and one message to the engine each.
    private const int Chunk = 200;

    private readonly Func<CancellationToken, ValueTask<BsqliteConnection>> _connection;
    private readonly string _scope;
    private readonly string _identityScope;
    private readonly bool _ownIdentity;
    private readonly JsonTypeInfo<TDocument> _typeInfo;
    private readonly IReadOnlyList<BsyncIndex<TDocument>> _indexes;
    private readonly string _indexSignature;

    // The connection the schema was last checked on: a database opened again is checked again.
    private BsqliteConnection? _ready;
    private bool _disposed;

    // Environment.TickCount64 of the last rebuild started by PrepareIndexAsync (P11); long.MinValue for none.
    private long _lastRebuild = long.MinValue;

    private BsyncBsqliteLocalStore(BsyncBsqliteLocalStoreOptions options, JsonTypeInfo<TDocument> typeInfo, IReadOnlyList<BsyncIndex<TDocument>> indexes)
    {
        _connection = options.Connection;
        _scope = BsyncBsqliteConnections.Scope(options.Account, options.Collection);
        _ownIdentity = options.Account is not null;
        _identityScope = _ownIdentity ? _scope : BsyncSqliteSchema.DatabaseScope;
        _typeInfo = typeInfo;
        _indexes = indexes;
        _indexSignature = BsyncLocalStoreIndexing.Signature(indexes);
    }

    /// <summary>Called once the store is disposed (the registration closes an idle database with it).</summary>
    internal Func<ValueTask>? Released { get; set; }

    /// <summary>Opens (creating or upgrading the tables if needed) a store.</summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">The database uses a newer schema (<c>outdated</c>).</exception>
    public static Task<BsyncBsqliteLocalStore<TDocument>> OpenAsync(
        BsyncBsqliteLocalStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        CancellationToken cancellationToken = default) =>
        OpenAsync(options, typeInfo, [], cancellationToken);

    /// <summary>
    /// Opens (creating or upgrading the tables if needed) a store that maintains <paramref name="indexes"/> (ADR-018). When
    /// the declared set differs from the one the stored index rows were built for, they are rebuilt once, here. Every store
    /// instance of a collection should declare the same indexes: a writer with a different set marks the rows unusable,
    /// and queries then evaluate in memory until a store with the right set is opened again.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">The database uses a newer schema (<c>outdated</c>).</exception>
    public static async Task<BsyncBsqliteLocalStore<TDocument>> OpenAsync(
        BsyncBsqliteLocalStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        IEnumerable<BsyncIndex<TDocument>> indexes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Connection);
        ArgumentNullException.ThrowIfNull(typeInfo);
        if (!BsyncIds.IsValid(options.Collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(options));
        }

        if (options.Account is { Length: 0 })
        {
            throw new ArgumentException("The account must not be empty; leave it null for none.", nameof(options));
        }

        var store = new BsyncBsqliteLocalStore<TDocument>(options, typeInfo, BsyncLocalStoreIndexing.Validate(indexes));
        using (await store.EnterAsync(cancellationToken).ConfigureAwait(false))
        {
        }

        return store;
    }

    /// <inheritdoc />
    public async Task<BsyncRecord<TDocument>?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.SelectRecord;
        command.Parameters.Add("$c", _scope);
        command.Parameters.Add("$id", id);
        var records = await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
        return records.Count == 0 ? null : records[0];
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

        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        var connection = turn.Connection;
        try
        {
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
            await BsyncSqliteSchema.EnsureNotUpgradedAsync(connection, transaction, BsyncBsqliteConnections.SchemaError, cancellationToken).ConfigureAwait(false);
            var maintainIndexes = await IndexesUsableAsync(connection, transaction, invalidate: true, cancellationToken).ConfigureAwait(false);
            var highWater = await ReadHighWaterAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
            var newHighWater = highWater;

            // The write lock is held from BEGIN IMMEDIATE and each id occurs once, so reading every record first is the
            // state each transform would see at its own turn.
            var existing = await ReadRecordsAsync(connection, transaction, [.. seen], cancellationToken).ConfigureAwait(false);
            var results = new BsyncRecordUpdateResult<TDocument>?[updates.Count];
            var rereads = new List<int>();
            var writes = new Writes(connection, transaction);
            for (var i = 0; i < updates.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var update = updates[i];
                var before = existing.GetValueOrDefault(update.Id);
                var next = update.Transform(before);
                if (next is null)
                {
                    // The caller never receives the transform's (possibly mutated) working copy: a pure transform never
                    // mutates its input, and otherwise the committed state is read again (P13).
                    if (before is null || update.ResultUnused)
                    {
                        results[i] = new BsyncRecordUpdateResult<TDocument>(null, Changed: false);
                    }
                    else if (update.Pure)
                    {
                        results[i] = new BsyncRecordUpdateResult<TDocument>(before, Changed: false);
                    }
                    else
                    {
                        rereads.Add(i);
                    }

                    continue;
                }

                if (!string.Equals(next.Current.Id, update.Id, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Transform for '{update.Id}' returned a record with id '{next.Current.Id}'.");
                }

                // The committed state, rebuilt from the JSON written: as independent as a re-read, without the query. None
                // when the caller does not read it (P13).
                var written = await writes.RecordAsync(this, next, copy: !update.ResultUnused, cancellationToken).ConfigureAwait(false);
                if (maintainIndexes && _indexes.Count > 0)
                {
                    await writes.IndexRowsAsync(this, next, cancellationToken).ConfigureAwait(false);
                }

                newHighWater = Max(newHighWater, next.Current.UpdatedAt);
                if (next.Pending is { } pending)
                {
                    newHighWater = Max(newHighWater, pending.Payload.UpdatedAt);
                }

                results[i] = new BsyncRecordUpdateResult<TDocument>(update.ResultUnused ? null : written, Changed: true);
            }

            if (rereads.Count > 0)
            {
                // Before the writes reach the engine: still the committed state.
                var reread = await ReadRecordsAsync(connection, transaction, [.. rereads.Select(i => updates[i].Id)], cancellationToken).ConfigureAwait(false);
                foreach (var i in rereads)
                {
                    results[i] = new BsyncRecordUpdateResult<TDocument>(reread.GetValueOrDefault(updates[i].Id), Changed: false);
                }
            }

            if (newHighWater > highWater)
            {
                await writes.SetMetaAsync(_scope, "clock_high_water", newHighWater.Encode(), cancellationToken).ConfigureAwait(false);
            }

            if (cursor is { } committed)
            {
                if (committed.Checkpoint.IsStart)
                {
                    await writes.DeleteMetaAsync(_scope, "checkpoint", cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await writes.SetMetaAsync(_scope, "checkpoint", committed.Checkpoint.Value!, cancellationToken).ConfigureAwait(false);
                }

                await writes.SetMetaAsync(_scope, "generation", committed.Generation.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
                await writes.SetMetaAsync(_scope, "resnapshot", committed.Resnapshot ? "1" : "0", cancellationToken).ConfigureAwait(false);
                await writes.SetMetaAsync(_scope, "purge_missing", committed.PurgeMissing ? "1" : "0", cancellationToken).ConfigureAwait(false);
            }

            await writes.FlushAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
            return [.. results.Select(r => r!)];
        }
        catch (BsqliteQuotaExceededException error)
        {
            throw new BsyncLocalStoreUnavailableException("quota", "The browser's storage quota for the database is exhausted; nothing was committed.", error);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetPendingAsync(
        int limit,
        IReadOnlySet<string>? exclude = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);

        // Keyset pagination over the pending index; excluded ids are skipped without an unbounded IN list.
        // int.MaxValue reads everything (the engine's exports and resets): the capacity and the page size must not follow it.
        var found = new List<BsyncRecord<TDocument>>(Math.Min(limit, 1024));
        string? lastUpdatedAt = null;
        byte[]? lastKey = null;
        var page = (int)Math.Min((long)limit + Math.Min(exclude?.Count ?? 0, 1000), int.MaxValue);
        while (found.Count < limit)
        {
            await using var command = turn.Connection.CreateCommand();
            command.CommandText = BsyncSqliteStatements.PendingPage(continued: lastKey is not null);
            command.Parameters.Add("$c", _scope);
            command.Parameters.Add("$n", page);
            if (lastKey is not null)
            {
                command.Parameters.Add("$u", lastUpdatedAt);
                command.Parameters.Add("$k", lastKey);
            }

            var rows = 0;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    rows++;
                    lastUpdatedAt = reader.GetString(BsyncSqliteStatements.ColumnCount);
                    lastKey = reader.GetFieldValue<byte[]>(BsyncSqliteStatements.ColumnCount + 1);
                    var record = ReadRecord(reader);
                    if ((exclude is null || !exclude.Contains(record.Current.Id)) && found.Count < limit)
                    {
                        found.Add(record);
                    }
                }
            }

            if (rows < page)
            {
                break;
            }
        }

        return found;
    }

    /// <inheritdoc />
    public async Task<int> CountDirtyAsync(CancellationToken cancellationToken = default) =>
        await CountAsync(BsyncSqliteStatements.CountDirty, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await turn.Connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        await BsyncSqliteSchema.EnsureNotUpgradedAsync(turn.Connection, transaction, BsyncBsqliteConnections.SchemaError, cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = BsyncSqliteStatements.PurgeTombstones;
        command.Parameters.Add("$c", _scope);
        command.Parameters.Add("$v", throughVersion);
        command.Parameters.Add("$g", generation);
        var removed = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
        return removed;
    }

    /// <inheritdoc />
    public async Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.CountIssues;
        command.Parameters.Add("$c", _scope);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        return new BsyncIssueCounts(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) =>
        GetStaleAsync(generation, limit, null, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, string? afterId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.Stale;
        command.Parameters.Add("$c", _scope);
        command.Parameters.Add("$g", generation);
        command.Parameters.Add("$after", afterId is null ? null : BsyncSqliteStatements.OrdinalKey(afterId));
        command.Parameters.Add("$n", limit);
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> CountLiveAsync(CancellationToken cancellationToken = default) =>
        await CountAsync(BsyncSqliteStatements.CountLive, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default) =>
        ReadLimitedAsync(BsyncSqliteStatements.Conflicts, limit, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default) =>
        ReadLimitedAsync(BsyncSqliteStatements.Rejected, limit, cancellationToken);

    /// <inheritdoc />
    public async Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        cancellationToken.ThrowIfCancellationRequested();
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        var connection = turn.Connection;
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        await BsyncSqliteSchema.EnsureNotUpgradedAsync(connection, transaction, BsyncBsqliteConnections.SchemaError, cancellationToken).ConfigureAwait(false);
        var removed = 0;
        foreach (var chunk in ids.Distinct(StringComparer.Ordinal).Chunk(Chunk))
        {
            await using var purge = connection.CreateBatch();
            purge.Transaction = transaction;
            foreach (var id in chunk)
            {
                var command = new BsqliteBatchCommand { CommandText = BsyncSqliteStatements.PurgeRecord };
                command.Parameters.Add("$c", _scope);
                command.Parameters.Add("$id", id);
                command.Parameters.Add("$g", generation);
                purge.BatchCommands.Add(command);
            }

            await purge.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            // Index rows exist exactly for live, visible records, so counts need not look at the records.
            await using var rows = connection.CreateBatch();
            rows.Transaction = transaction;
            for (var i = 0; i < chunk.Length; i++)
            {
                if (purge.BatchCommands[i].RecordsAffected == 1)
                {
                    removed++;
                    var command = new BsqliteBatchCommand { CommandText = BsyncSqliteStatements.DeleteRecordIndexRows };
                    command.Parameters.Add("$c", _scope);
                    command.Parameters.Add("$key", BsyncSqliteStatements.OrdinalKey(chunk[i]));
                    rows.BatchCommands.Add(command);
                }
            }

            if (rows.BatchCommands.Count > 0)
            {
                await rows.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
        return removed;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.Query;
        command.Parameters.Add("$c", _scope);
        command.Parameters.Add("$all", includeDeleted ? 1 : 0);
        return await ReadDocumentsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.QueryPage;
        command.Parameters.Add("$c", _scope);
        command.Parameters.Add("$all", includeDeleted ? 1 : 0);
        command.Parameters.Add("$after", afterId is null ? null : BsyncSqliteStatements.OrdinalKey(afterId));
        command.Parameters.Add("$n", limit);
        return await ReadDocumentsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.ScopeMeta;
        command.Parameters.Add("$c", _scope);
        var meta = new Dictionary<string, string>(StringComparer.Ordinal);
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                meta[reader.GetString(0)] = reader.GetString(1);
            }
        }

        return new BsyncReplicaCursor(
            new BsyncCheckpoint(meta.GetValueOrDefault("checkpoint")),
            meta.TryGetValue("generation", out var generation) ? long.Parse(generation, CultureInfo.InvariantCulture) : 0,
            meta.GetValueOrDefault("resnapshot") == "1",
            meta.GetValueOrDefault("purge_missing") == "1");
    }

    /// <inheritdoc />
    public async Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        return await ReadHighWaterAsync(turn.Connection, null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await turn.Connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        await BsyncSqliteSchema.EnsureNotUpgradedAsync(turn.Connection, transaction, BsyncBsqliteConnections.SchemaError, cancellationToken).ConfigureAwait(false);
        await BsyncSqliteSchema.SetMetaAsync(turn.Connection, transaction, _scope, "clock_high_water", value.Encode(), cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns the replica id and current incarnation: the account's own when the store has an account, otherwise the
    /// database's.
    /// </summary>
    public async Task<BsyncReplicaIdentity> GetReplicaIdentityAsync(CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        return await ReadIdentityAsync(turn.Connection, null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Assigns a new incarnation id. Call this when the database may be a copy (restored from a backup, cloned to another
    /// device) before using it, and derive the HLC node id from the result.
    /// </summary>
    public async Task<BsyncReplicaIdentity> BeginNewIncarnationAsync(CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await turn.Connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        await BsyncSqliteSchema.EnsureNotUpgradedAsync(turn.Connection, transaction, BsyncBsqliteConnections.SchemaError, cancellationToken).ConfigureAwait(false);
        await BsyncSqliteSchema.SetMetaAsync(turn.Connection, transaction, _identityScope, "incarnation", BsyncSqliteSchema.NewId(), cancellationToken).ConfigureAwait(false);
        var identity = await ReadIdentityAsync(turn.Connection, transaction, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
        return identity;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryIndexAsync(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        if (Maintains(query.Index))
        {
            using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
            await using var transaction = await turn.Connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
            if (await IndexesUsableAsync(turn.Connection, transaction, invalidate: false, cancellationToken).ConfigureAwait(false))
            {
                await using var command = turn.Connection.CreateCommand();
                command.Transaction = transaction;
                BsyncSqliteStatements.IndexRange(command, _scope, query, "r.current", after, join: true);
                command.CommandText += BsyncSqliteStatements.IndexOrder(query.IsDescending);
                command.Parameters.Add("$limit", limit);
                var documents = await ReadDocumentsAsync(command, cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
                return documents;
            }
        }

        // Outside the turn: the in-memory evaluation reads through this store.
        return await BsyncLocalStoreIndexing.QueryAsync(this, query, after, limit, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> CountIndexAsync(BsyncIndexQuery<TDocument> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (Maintains(query.Index))
        {
            using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
            await using var transaction = await turn.Connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
            if (await IndexesUsableAsync(turn.Connection, transaction, invalidate: false, cancellationToken).ConfigureAwait(false))
            {
                await using var command = turn.Connection.CreateCommand();
                command.Transaction = transaction;
                BsyncSqliteStatements.IndexRange(command, _scope, query, "COUNT(*)", null, join: false);
                var count = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
                await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
                return count;
            }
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

        if (await KeysUsableAsync(cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastRebuild);
        if ((last != long.MinValue && now - last < 60_000) || Interlocked.CompareExchange(ref _lastRebuild, now, last) != last)
        {
            return false;
        }

        using (var turn = await EnterAsync(cancellationToken).ConfigureAwait(false))
        {
            await RebuildIndexesAsync(turn.Connection, cancellationToken).ConfigureAwait(false);
        }

        return await KeysUsableAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Marks the store closed. The connection stays the application's.</summary>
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

    private bool Maintains(BsyncIndex<TDocument> index) =>
        _indexes.Any(i => i.Name == index.Name && i.Version == index.Version);

    private async Task<bool> KeysUsableAsync(CancellationToken cancellationToken)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        return await IndexesUsableAsync(turn.Connection, null, invalidate: false, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes the connection's turn for one operation and, on a connection the store has not checked yet (the first, or a
    /// database opened again), brings the tables up to date, creates the account's replica identity and rebuilds index
    /// rows built for another index set.
    /// </summary>
    private async Task<Turn> EnterAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var connection = await _connection(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The Bsqlite connection callback returned null.");
        var gate = BsyncBsqliteConnections.GateOf(connection);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!ReferenceEquals(_ready, connection))
            {
                await BsyncSqliteSchema.EnsureAsync(connection, walJournal: false, sharedDatabase: true, BsyncBsqliteConnections.SchemaError, cancellationToken).ConfigureAwait(false);
                if (_ownIdentity)
                {
                    await EnsureIdentityAsync(connection, cancellationToken).ConfigureAwait(false);
                }

                await RebuildIndexesAsync(connection, cancellationToken).ConfigureAwait(false);
                _ready = connection;
            }

            return new Turn(connection, gate);
        }
        catch
        {
            gate.Release();
            throw;
        }
    }

    /// <summary>An account's replica identity, created with its first store (the database's is created with the tables).</summary>
    private async Task EnsureIdentityAsync(BsqliteConnection connection, CancellationToken cancellationToken)
    {
        if (await BsyncSqliteSchema.GetMetaAsync(connection, null, _identityScope, "incarnation", cancellationToken).ConfigureAwait(false) is not null)
        {
            return;
        }

        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        if (await BsyncSqliteSchema.GetMetaAsync(connection, transaction, _identityScope, "incarnation", cancellationToken).ConfigureAwait(false) is null)
        {
            await BsyncSqliteSchema.SetMetaAsync(connection, transaction, _identityScope, "replica_id", BsyncSqliteSchema.NewId(), cancellationToken).ConfigureAwait(false);
            await BsyncSqliteSchema.SetMetaAsync(connection, transaction, _identityScope, "incarnation", BsyncSqliteSchema.NewId(), cancellationToken).ConfigureAwait(false);
        }

        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<BsyncReplicaIdentity> ReadIdentityAsync(BsqliteConnection connection, DbTransaction? transaction, CancellationToken cancellationToken) =>
        new(
            (await BsyncSqliteSchema.GetMetaAsync(connection, transaction, _identityScope, "replica_id", cancellationToken).ConfigureAwait(false))!,
            (await BsyncSqliteSchema.GetMetaAsync(connection, transaction, _identityScope, "incarnation", cancellationToken).ConfigureAwait(false))!);

    /// <summary>
    /// Whether the stored index rows were built for exactly this store's indexes. A writer with a different set
    /// (<paramref name="invalidate"/>) marks them unusable, since it cannot keep rows of indexes it does not know.
    /// </summary>
    private async Task<bool> IndexesUsableAsync(BsqliteConnection connection, DbTransaction? transaction, bool invalidate, CancellationToken cancellationToken)
    {
        var stored = await BsyncSqliteSchema.GetMetaAsync(connection, transaction, _scope, "indexes", cancellationToken).ConfigureAwait(false) ?? string.Empty;
        if (stored == _indexSignature)
        {
            return true;
        }

        if (invalidate && stored != "!")
        {
            await BsyncSqliteSchema.SetMetaAsync(connection, transaction!, _scope, "indexes", "!", cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>
    /// Rebuilds the index rows when the stored set differs from this store's (in one write transaction), a page of records
    /// at a time. A store without indexes leaves them alone; if it writes, it marks them unusable instead.
    /// </summary>
    private async Task RebuildIndexesAsync(BsqliteConnection connection, CancellationToken cancellationToken)
    {
        if (_indexes.Count == 0)
        {
            return;
        }

        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        await BsyncSqliteSchema.EnsureNotUpgradedAsync(connection, transaction, BsyncBsqliteConnections.SchemaError, cancellationToken).ConfigureAwait(false);
        var stored = await BsyncSqliteSchema.GetMetaAsync(connection, transaction, _scope, "indexes", cancellationToken).ConfigureAwait(false) ?? string.Empty;
        if (stored == _indexSignature)
        {
            await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
            return;
        }

        await using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = BsyncSqliteStatements.ClearIndexRows;
            clear.Parameters.Add("$c", _scope);
            await clear.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        byte[]? after = null;
        var writes = new Writes(connection, transaction);
        while (true)
        {
            await using var read = connection.CreateCommand();
            read.Transaction = transaction;
            read.CommandText = BsyncSqliteStatements.IndexSourcePage;
            read.Parameters.Add("$c", _scope);
            read.Parameters.Add("$after", after);
            read.Parameters.Add("$n", Chunk);
            var rows = 0;
            await using (var reader = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    rows++;
                    after = reader.GetFieldValue<byte[]>(0);
                    var document = Deserialize(reader.GetString(1));
                    foreach (var index in _indexes)
                    {
                        await writes.IndexRowAsync(_scope, index.Name, index.KeyOf(document), after, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            await writes.FlushAsync(cancellationToken).ConfigureAwait(false);
            if (rows < Chunk)
            {
                break;
            }
        }

        await BsyncSqliteSchema.SetMetaAsync(connection, transaction, _scope, "indexes", _indexSignature, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<int> CountAsync(string sql, CancellationToken cancellationToken)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("$c", _scope);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    private async Task<IReadOnlyList<BsyncRecord<TDocument>>> ReadLimitedAsync(string sql, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("$c", _scope);
        command.Parameters.Add("$n", limit);
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    private async Task<BsyncHlcTimestamp> ReadHighWaterAsync(BsqliteConnection connection, DbTransaction? transaction, CancellationToken cancellationToken)
    {
        var value = await BsyncSqliteSchema.GetMetaAsync(connection, transaction, _scope, "clock_high_water", cancellationToken).ConfigureAwait(false);
        return value is null ? BsyncHlcTimestamp.MinValue : BsyncHlcTimestamp.Parse(value);
    }

    /// <summary>The records with <paramref name="ids"/> that exist, by id, a chunk of ids per statement.</summary>
    private async Task<Dictionary<string, BsyncRecord<TDocument>>> ReadRecordsAsync(BsqliteConnection connection, DbTransaction transaction, IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        var found = new Dictionary<string, BsyncRecord<TDocument>>(ids.Count, StringComparer.Ordinal);
        foreach (var chunk in ids.Chunk(Chunk))
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = BsyncSqliteStatements.SelectRecords(chunk.Length);
            command.Parameters.Add("$c", _scope);
            for (var i = 0; i < chunk.Length; i++)
            {
                command.Parameters.Add("$i" + i.ToString(CultureInfo.InvariantCulture), chunk[i]);
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                found[reader.GetString(0)] = ReadRecord(reader);
            }
        }

        return found;
    }

    private async Task<IReadOnlyList<BsyncRecord<TDocument>>> ReadAllAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var records = new List<BsyncRecord<TDocument>>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            records.Add(ReadRecord(reader));
        }

        return records;
    }

    private async Task<IReadOnlyList<TDocument>> ReadDocumentsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var documents = new List<TDocument>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            documents.Add(Deserialize(reader.GetString(0)));
        }

        return documents;
    }

    private BsyncRecord<TDocument> ReadRecord(DbDataReader reader) => BsyncSqliteRecordReader.Read(reader, Deserialize);

    private static BsyncHlcTimestamp Max(BsyncHlcTimestamp a, BsyncHlcTimestamp b) => a >= b ? a : b;

    private string Serialize(TDocument document) => JsonSerializer.Serialize(document, _typeInfo);

    private TDocument Deserialize(string json) =>
        JsonSerializer.Deserialize(json, _typeInfo) ?? throw new InvalidDataException("A stored document deserialized to null.");

    /// <summary>One operation's hold on the connection; disposing it lets the next Bsync operation in.</summary>
    private sealed class Turn(BsqliteConnection connection, SemaphoreSlim gate) : IDisposable
    {
        private SemaphoreSlim? _gate = gate;

        public BsqliteConnection Connection { get; } = connection;

        public void Dispose() => Interlocked.Exchange(ref _gate, null)?.Release();
    }

    /// <summary>The writes of one transaction, sent to the engine a batch at a time.</summary>
    private sealed class Writes(BsqliteConnection connection, DbTransaction transaction)
    {
        private BsqliteBatch? _batch;

        /// <summary>
        /// Queues one record's row. Each distinct document instance is serialized once; with <paramref name="copy"/>, returns
        /// the committed state rebuilt from the written text, otherwise the record itself.
        /// </summary>
        public async Task<BsyncRecord<TDocument>> RecordAsync(BsyncBsqliteLocalStore<TDocument> store, BsyncRecord<TDocument> record, bool copy, CancellationToken cancellationToken)
        {
            var texts = new Dictionary<TDocument, string>(4, ReferenceEqualityComparer.Instance);
            string Json(TDocument document) => texts.TryGetValue(document, out var json) ? json : texts[document] = store.Serialize(document);

            var current = Json(record.Current);
            var baseJson = record.Base is null ? null : Json(record.Base);
            var baseSame = baseJson is not null && string.Equals(baseJson, current, StringComparison.Ordinal);
            var payload = record.Pending is null ? null : Json(record.Pending.Payload);
            var payloadSame = payload is not null && string.Equals(payload, current, StringComparison.Ordinal);
            var observed = record.Observed is null ? null : Json(record.Observed);
            var observedSame = observed is not null && string.Equals(observed, current, StringComparison.Ordinal);
            var conflictServer = record.Conflict is { } c ? Json(c.Server) : null;
            var conflictLocal = record.Conflict is { } cl ? Json(cl.Local) : null;
            var conflictBase = record.Conflict?.Base is { } cb ? Json(cb) : null;

            var command = new BsqliteBatchCommand { CommandText = BsyncSqliteStatements.WriteRecord };
            var parameters = command.Parameters;
            parameters.Add("$c", store._scope);
            parameters.Add("$id", record.Current.Id);
            parameters.Add("$key", BsyncSqliteStatements.OrdinalKey(record.Current.Id));
            parameters.Add("$current", current);
            parameters.Add("$updated", record.Current.UpdatedAt.Encode());
            parameters.Add("$deleted", record.Current.Deleted ? 1 : 0);
            parameters.Add("$base", baseSame ? null : baseJson);
            parameters.Add("$baseSame", baseSame ? 1 : 0);
            parameters.Add("$baseVersion", record.BaseVersion);
            parameters.Add("$dirty", record.IsDirty ? 1 : 0);
            parameters.Add("$revision", record.LocalRevision);
            parameters.Add("$pendingId", record.Pending?.OperationId);
            parameters.Add("$pendingRevision", record.Pending?.Revision);
            parameters.Add("$pendingBase", record.Pending?.BaseVersion);
            parameters.Add("$pendingPayload", payloadSame ? null : payload);
            parameters.Add("$payloadSame", payloadSame ? 1 : 0);
            parameters.Add("$rejectionRevision", record.Rejection?.Revision);
            parameters.Add("$rejectionCode", record.Rejection?.ErrorCode);
            parameters.Add("$rejectionMessage", record.Rejection?.Message);
            parameters.Add("$rejectionArguments", record.Rejection?.Arguments is { Count: > 0 } rejectionArguments
                ? JsonSerializer.Serialize(new Dictionary<string, string>(rejectionArguments, StringComparer.Ordinal), BsyncSqliteJson.Default.DictionaryStringString)
                : null);
            parameters.Add("$observed", observedSame ? null : observed);
            parameters.Add("$observedSame", observedSame ? 1 : 0);
            parameters.Add("$observedVersion", record.ObservedVersion);
            parameters.Add("$generation", record.Generation);
            parameters.Add("$missing", record.MissingAfterReset ? 1 : 0);
            parameters.Add("$conflictServer", conflictServer);
            parameters.Add("$conflictServerVersion", record.Conflict?.ServerVersion);
            parameters.Add("$conflictLocal", conflictLocal);
            parameters.Add("$conflictBase", conflictBase);
            parameters.Add("$conflictEarlier", record.Conflict is { } ce ? BsyncSqliteEarlierJson.Write(ce.Earlier, Json) : null);
            parameters.Add("$groupId", record.Group?.Id);
            parameters.Add("$groupMembers", record.Group is { } g ? JsonSerializer.Serialize(g.Members.ToArray(), BsyncSqliteJson.Default.StringArray) : null);
            parameters.Add("$pendingGroup", record.Pending?.Group);
            parameters.Add("$pendingGroupSize", record.Pending is { Group: not null } pg ? pg.GroupSize : null);
            parameters.Add("$sentGeneration", record.SentGeneration);
            parameters.Add("$confirmedRevision", record.ConfirmedRevision);
            await AddAsync(command, cancellationToken).ConfigureAwait(false);

            if (!copy)
            {
                return record;
            }

            // Equal texts share one deserialized copy (D9).
            var copies = new Dictionary<string, TDocument>(2, StringComparer.Ordinal);
            TDocument Copy(string json) => copies.TryGetValue(json, out var document) ? document : copies[json] = store.Deserialize(json);
            return record with
            {
                Current = Copy(current),
                Base = baseJson is null ? null : Copy(baseJson),
                Pending = record.Pending is { } pending ? pending with { Payload = Copy(payload!) } : null,
                Observed = observed is null ? null : Copy(observed),
                Conflict = record.Conflict is { } conflict
                    ? conflict with { Server = Copy(conflictServer!), Local = Copy(conflictLocal!), Base = conflictBase is null ? null : Copy(conflictBase), Earlier = [.. conflict.Earlier.Select(earlier => Copy(Json(earlier)))] }
                    : null,
                Group = record.Group is { } group ? group with { Members = [.. group.Members] } : null,
            };
        }

        /// <summary>Replaces a record's index rows: one per declared index while the record is live and visible.</summary>
        public async Task IndexRowsAsync(BsyncBsqliteLocalStore<TDocument> store, BsyncRecord<TDocument> record, CancellationToken cancellationToken)
        {
            var idKey = BsyncSqliteStatements.OrdinalKey(record.Current.Id);
            var delete = new BsqliteBatchCommand { CommandText = BsyncSqliteStatements.DeleteRecordIndexRows };
            delete.Parameters.Add("$c", store._scope);
            delete.Parameters.Add("$key", idKey);
            await AddAsync(delete, cancellationToken).ConfigureAwait(false);
            if (record.MissingAfterReset || record.Current.Deleted)
            {
                return;
            }

            foreach (var index in store._indexes)
            {
                await IndexRowAsync(store._scope, index.Name, index.KeyOf(record.Current), idKey, cancellationToken).ConfigureAwait(false);
            }
        }

        public Task IndexRowAsync(string scope, string name, string key, byte[] idKey, CancellationToken cancellationToken)
        {
            var insert = new BsqliteBatchCommand { CommandText = BsyncSqliteStatements.InsertIndexRow };
            insert.Parameters.Add("$c", scope);
            insert.Parameters.Add("$name", name);
            insert.Parameters.Add("$key", BsyncSqliteStatements.OrdinalKey(key));
            insert.Parameters.Add("$id", idKey);
            return AddAsync(insert, cancellationToken);
        }

        public Task SetMetaAsync(string scope, string key, string value, CancellationToken cancellationToken)
        {
            var command = new BsqliteBatchCommand { CommandText = BsyncSqliteStatements.SetMeta };
            command.Parameters.Add("$c", scope);
            command.Parameters.Add("$k", key);
            command.Parameters.Add("$v", value);
            return AddAsync(command, cancellationToken);
        }

        public Task DeleteMetaAsync(string scope, string key, CancellationToken cancellationToken)
        {
            var command = new BsqliteBatchCommand { CommandText = BsyncSqliteStatements.DeleteMeta };
            command.Parameters.Add("$c", scope);
            command.Parameters.Add("$k", key);
            return AddAsync(command, cancellationToken);
        }

        /// <summary>Sends what is queued.</summary>
        public async Task FlushAsync(CancellationToken cancellationToken)
        {
            if (_batch is not { } batch)
            {
                return;
            }

            _batch = null;
            await using (batch.ConfigureAwait(false))
            {
                await batch.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task AddAsync(BsqliteBatchCommand command, CancellationToken cancellationToken)
        {
            if (_batch is null)
            {
                _batch = connection.CreateBatch();
                _batch.Transaction = transaction;
            }

            _batch.BatchCommands.Add(command);
            if (_batch.BatchCommands.Count >= Chunk)
            {
                await FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
