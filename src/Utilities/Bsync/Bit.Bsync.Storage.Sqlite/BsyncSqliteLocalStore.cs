using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Data.Sqlite;

namespace Bit.Bsync;

/// <summary>
/// A durable <see cref="IBsyncLocalStore{TDocument}"/> backed by SQLite (Microsoft.Data.Sqlite), for native
/// hosts. Every <see cref="UpdateAsync"/> is one <c>BEGIN IMMEDIATE</c> transaction, so updates from any
/// number of store instances and processes on the same file are serialized and atomic.
/// </summary>
/// <remarks>
/// <para>
/// Documents are stored as JSON produced by the supplied <see cref="JsonTypeInfo{T}"/> (source-generated
/// metadata keeps the store trim/AOT safe). Ids are ordered by an extra UTF-16 big-endian key column, so
/// SQLite's byte ordering equals .NET ordinal ordering without a custom collation, and the file stays
/// readable by standard SQLite tools.
/// </para>
/// <para>
/// The schema version is kept in Bsync's metadata table and, since the store owns its file, mirrored in
/// <c>PRAGMA user_version</c>. Opening a database with a newer schema throws
/// <see cref="BsyncSqliteStoreSchemaException"/> and changes nothing.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed partial class BsyncSqliteLocalStore<TDocument> : IBsyncReplicaStore<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>The schema version this implementation creates and understands.</summary>
    public const int SchemaVersion = BsyncSqliteSchema.CurrentVersion;

    private const string DatabaseScope = BsyncSqliteSchema.DatabaseScope;

    private readonly byte[]? _key;
    private readonly string _dataSource;
    private readonly string _collection;
    private readonly JsonTypeInfo<TDocument> _typeInfo;
    private readonly string _synchronous;
    private readonly int _busyTimeoutMs;
    private readonly IReadOnlyList<BsyncIndex<TDocument>> _indexes;
    private readonly string _indexSignature;

    private BsyncSqliteLocalStore(BsyncSqliteLocalStoreOptions options, JsonTypeInfo<TDocument> typeInfo, IReadOnlyList<BsyncIndex<TDocument>> indexes)
    {
        _indexes = indexes;
        _indexSignature = BsyncLocalStoreIndexing.Signature(indexes);
        BsyncSqliteStorePool.EnsureNativeLibrary();
        if (options.EncryptionKey is { Length: not BsyncSqliteEncryption.KeyLength })
        {
            throw new ArgumentException("An encryption key is 32 bytes (256 bits).", nameof(options));
        }

        _key = options.EncryptionKey;
        _dataSource = options.DataSource;
        _collection = options.Collection;
        _typeInfo = typeInfo;
        _synchronous = options.Durability == BsyncSqliteDurability.Full ? "FULL" : "NORMAL";
        _busyTimeoutMs = (int)options.BusyTimeout.TotalMilliseconds;
    }

    /// <summary>Opens (creating or upgrading if needed) a store.</summary>
    /// <exception cref="BsyncSqliteStoreSchemaException">The database uses a newer schema.</exception>
    public static Task<BsyncSqliteLocalStore<TDocument>> OpenAsync(
        BsyncSqliteLocalStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        CancellationToken cancellationToken = default) =>
        OpenAsync(options, typeInfo, [], cancellationToken);

    /// <summary>
    /// Opens (creating or upgrading if needed) a store that maintains <paramref name="indexes"/> (ADR-018). When the
    /// declared set differs from the one the stored index rows were built for, they are rebuilt once, here. Every store
    /// instance of a collection should declare the same indexes: a writer with a different set marks the rows unusable,
    /// and queries then evaluate in memory until a store with the right set is opened again.
    /// </summary>
    /// <exception cref="BsyncSqliteStoreSchemaException">The database uses a newer schema.</exception>
    public static async Task<BsyncSqliteLocalStore<TDocument>> OpenAsync(
        BsyncSqliteLocalStoreOptions options,
        JsonTypeInfo<TDocument> typeInfo,
        IEnumerable<BsyncIndex<TDocument>> indexes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(typeInfo);
        ArgumentException.ThrowIfNullOrEmpty(options.DataSource);
        if (!BsyncIds.IsValid(options.Collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(options));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(options.BusyTimeout, TimeSpan.Zero, nameof(options.BusyTimeout));

        var store = new BsyncSqliteLocalStore<TDocument>(options, typeInfo, BsyncLocalStoreIndexing.Validate(indexes));
        await store.EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        await store.RebuildIndexesAsync(cancellationToken).ConfigureAwait(false);
        return store;
    }

    /// <inheritdoc />
    public async Task<BsyncRecord<TDocument>?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await ReadRecordAsync(connection, null, id, cancellationToken).ConfigureAwait(false);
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

        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false); // BEGIN IMMEDIATE
        await EnsureNotUpgradedAsync(connection, transaction, cancellationToken).ConfigureAwait(false);

        var results = new List<BsyncRecordUpdateResult<TDocument>>(updates.Count);
        await using var commands = new UpdateCommands(); // prepared once per transaction, not per record (D9)
        var maintainIndexes = await IndexesUsableAsync(connection, transaction, invalidate: true, cancellationToken).ConfigureAwait(false);
        var highWater = await ReadHighWaterAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        var newHighWater = highWater;
        foreach (var update in updates)
        {
            // A pure transform never mutates what it reads, so the documents it keeps are written back with the text they
            // were read from instead of being serialized again (P13).
            commands.Texts = update.Pure ? new Dictionary<TDocument, byte[]>(ReferenceEqualityComparer.Instance) : null;
            cancellationToken.ThrowIfCancellationRequested();
            var existing = ReadRecordRaw(connection, commands, update.Id);
            var next = update.Transform(existing);
            if (next is null)
            {
                // Re-read so the caller never receives the transform's (possibly mutated) working copy, unless the
                // transform is pure (it never mutates its input) or the caller does not read the result (P13).
                results.Add(new BsyncRecordUpdateResult<TDocument>(
                    existing is null || update.ResultUnused ? null
                        : update.Pure ? existing
                        : ReadRecordRaw(connection, commands, update.Id),
                    Changed: false));
                continue;
            }

            if (!string.Equals(next.Current.Id, update.Id, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Transform for '{update.Id}' returned a record with id '{next.Current.Id}'.");
            }

            var written = WriteRecordRaw(connection, commands, next, copy: !update.ResultUnused);
            if (maintainIndexes && _indexes.Count > 0)
            {
                await WriteIndexRowsAsync(connection, transaction, written, cancellationToken).ConfigureAwait(false);
            }
            newHighWater = Max(newHighWater, next.Current.UpdatedAt);
            if (next.Pending is { } pending)
            {
                newHighWater = Max(newHighWater, pending.Payload.UpdatedAt);
            }

            // The committed state, rebuilt from the JSON just written: as independent as a re-read, without the query.
            // None when the caller does not read it (P13).
            results.Add(new BsyncRecordUpdateResult<TDocument>(update.ResultUnused ? null : written, Changed: true));
        }

        if (newHighWater > highWater)
        {
            await SetMetaAsync(connection, transaction, _collection, "clock_high_water", newHighWater.Encode(), cancellationToken).ConfigureAwait(false);
        }

        if (cursor is { } committed)
        {
            if (committed.Checkpoint.IsStart)
            {
                await DeleteMetaAsync(connection, transaction, "checkpoint", cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await SetMetaAsync(connection, transaction, _collection, "checkpoint", committed.Checkpoint.Value!, cancellationToken).ConfigureAwait(false);
            }

            await SetMetaAsync(connection, transaction, _collection, "generation", committed.Generation.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
            await SetMetaAsync(connection, transaction, _collection, "resnapshot", committed.Resnapshot ? "1" : "0", cancellationToken).ConfigureAwait(false);
            await SetMetaAsync(connection, transaction, _collection, "purge_missing", committed.PurgeMissing ? "1" : "0", cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetPendingAsync(
        int limit,
        IReadOnlySet<string>? exclude = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        // Keyset pagination over the pending index; excluded ids are skipped without an unbounded IN list.
        // int.MaxValue reads everything (the engine's exports and resets): the capacity and the page size must not follow it.
        var found = new List<BsyncRecord<TDocument>>(Math.Min(limit, 1024));
        string? lastUpdatedAt = null;
        byte[]? lastKey = null;
        var page = (int)Math.Min((long)limit + Math.Min(exclude?.Count ?? 0, 1000), int.MaxValue);
        while (found.Count < limit)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = BsyncSqliteStatements.PendingPage(continued: lastKey is not null);
            command.Parameters.AddWithValue("$c", _collection);
            command.Parameters.AddWithValue("$n", page);
            if (lastKey is not null)
            {
                command.Parameters.AddWithValue("$u", lastUpdatedAt);
                command.Parameters.AddWithValue("$k", lastKey);
            }

            var rows = 0;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    rows++;
                    lastUpdatedAt = reader.GetString(BsyncSqliteStatements.ColumnCount);
                    lastKey = (byte[])reader.GetValue(BsyncSqliteStatements.ColumnCount + 1);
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
    public async Task<int> CountDirtyAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.CountDirty;
        command.Parameters.AddWithValue("$c", _collection);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false);
        await EnsureNotUpgradedAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = BsyncSqliteStatements.PurgeTombstones;
        command.Parameters.AddWithValue("$c", _collection);
        command.Parameters.AddWithValue("$v", throughVersion);
        command.Parameters.AddWithValue("$g", generation);
        var removed = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return removed;
    }

    /// <inheritdoc />
    public async Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.CountIssues;
        command.Parameters.AddWithValue("$c", _collection);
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
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.Stale;
        command.Parameters.AddWithValue("$c", _collection);
        command.Parameters.AddWithValue("$g", generation);
        command.Parameters.AddWithValue("$after", afterId is null ? DBNull.Value : OrdinalKey(afterId));
        command.Parameters.AddWithValue("$n", limit);
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> CountLiveAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.CountLive;
        command.Parameters.AddWithValue("$c", _collection);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.Conflicts;
        command.Parameters.AddWithValue("$c", _collection);
        command.Parameters.AddWithValue("$n", limit);
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.Rejected;
        command.Parameters.AddWithValue("$c", _collection);
        command.Parameters.AddWithValue("$n", limit);
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        cancellationToken.ThrowIfCancellationRequested();
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false); // BEGIN IMMEDIATE
        await EnsureNotUpgradedAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        var removed = 0;
        foreach (var id in ids)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = BsyncSqliteStatements.PurgeRecord;
            command.Parameters.AddWithValue("$c", _collection);
            command.Parameters.AddWithValue("$id", id);
            command.Parameters.AddWithValue("$g", generation);
            if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1)
            {
                removed++;

                // Index rows exist exactly for live, visible records, so counts need not look at the records.
                await using var rows = connection.CreateCommand();
                rows.Transaction = transaction;
                rows.CommandText = BsyncSqliteStatements.DeleteRecordIndexRows;
                rows.Parameters.AddWithValue("$c", _collection);
                rows.Parameters.AddWithValue("$key", OrdinalKey(id));
                await rows.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
        return removed;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.Query;
        command.Parameters.AddWithValue("$c", _collection);
        command.Parameters.AddWithValue("$all", includeDeleted ? 1 : 0);
        var documents = new List<TDocument>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            documents.Add(Deserialize(reader.GetString(0)));
        }

        return documents;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.QueryPage;
        command.Parameters.AddWithValue("$c", _collection);
        command.Parameters.AddWithValue("$all", includeDeleted ? 1 : 0);
        command.Parameters.AddWithValue("$after", afterId is null ? DBNull.Value : OrdinalKey(afterId));
        command.Parameters.AddWithValue("$n", limit);
        var documents = new List<TDocument>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            documents.Add(Deserialize(reader.GetString(0)));
        }

        return documents;
    }

    /// <inheritdoc />
    public async Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        // One statement reads one snapshot: the cursor's parts are written together, and reading them one by one could
        // pair a checkpoint with another write's generation (a commit of this or another process lands in between).
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteStatements.ScopeMeta;
        command.Parameters.AddWithValue("$c", _collection);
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
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await ReadHighWaterAsync(connection, null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false);
        await EnsureNotUpgradedAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        await SetMetaAsync(connection, transaction, _collection, "clock_high_water", value.Encode(), cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Returns the database's replica id and current incarnation.</summary>
    public async Task<BsyncReplicaIdentity> GetReplicaIdentityAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return new BsyncReplicaIdentity(
            (await GetMetaAsync(connection, null, DatabaseScope, "replica_id", cancellationToken).ConfigureAwait(false))!,
            (await GetMetaAsync(connection, null, DatabaseScope, "incarnation", cancellationToken).ConfigureAwait(false))!);
    }

    /// <summary>
    /// Assigns a new incarnation id. Call this when the database file may be a copy (restored from a device
    /// backup, cloned to another device) before using it, and derive the HLC node id from the result.
    /// </summary>
    public async Task<BsyncReplicaIdentity> BeginNewIncarnationAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false); // BEGIN IMMEDIATE
        await EnsureNotUpgradedAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        await SetMetaAsync(connection, transaction, DatabaseScope, "incarnation", NewId(), cancellationToken).ConfigureAwait(false);
        transaction.Commit();
        return await GetReplicaIdentityAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string NewId() => Guid.NewGuid().ToString("N");

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryIndexAsync(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: true);
        if (!Maintains(query.Index) || !await IndexesUsableAsync(connection, transaction, invalidate: false, cancellationToken).ConfigureAwait(false))
        {
            return await BsyncLocalStoreIndexing.QueryAsync(this, query, after, limit, cancellationToken).ConfigureAwait(false);
        }

        await using var command = IndexCommand(connection, transaction, query, "r.current", after);
        command.CommandText += BsyncSqliteStatements.IndexOrder(query.IsDescending);
        command.Parameters.AddWithValue("$limit", limit);
        // The limit can be int.MaxValue (read everything): reserve only a page's worth up front.
        var documents = new List<TDocument>(Math.Min(limit, 1024));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            documents.Add(Deserialize(reader.GetString(0)));
        }

        return documents;
    }

    /// <inheritdoc />
    public async Task<int> CountIndexAsync(BsyncIndexQuery<TDocument> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: true);
        if (!Maintains(query.Index) || !await IndexesUsableAsync(connection, transaction, invalidate: false, cancellationToken).ConfigureAwait(false))
        {
            return await BsyncLocalStoreIndexing.CountAsync(this, query, cancellationToken).ConfigureAwait(false);
        }

        await using var command = IndexCommand(connection, transaction, query, "COUNT(*)", null, join: false);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    private bool Maintains(BsyncIndex<TDocument> index) =>
        _indexes.Any(i => i.Name == index.Name && i.Version == index.Version);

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

        await RebuildIndexesAsync(cancellationToken).ConfigureAwait(false);
        return await KeysUsableAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> KeysUsableAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: true);
        return await IndexesUsableAsync(connection, transaction, invalidate: false, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Whether the stored index rows were built for exactly this store's indexes. A writer with a different set
    /// (<paramref name="invalidate"/>) marks them unusable, since it cannot keep rows of indexes it does not know.
    /// </summary>
    private async Task<bool> IndexesUsableAsync(SqliteConnection connection, SqliteTransaction transaction, bool invalidate, CancellationToken cancellationToken)
    {
        var stored = await GetMetaAsync(connection, transaction, _collection, "indexes", cancellationToken).ConfigureAwait(false) ?? string.Empty;
        if (stored == _indexSignature)
        {
            return true;
        }

        if (invalidate && stored != "!")
        {
            await SetMetaAsync(connection, transaction, _collection, "indexes", "!", cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>
    /// Rebuilds the index rows when the stored set differs from this store's (in one write transaction). A store without
    /// indexes leaves them alone; if it writes, it marks them unusable instead (<see cref="IndexesUsableAsync"/>).
    /// </summary>
    private async Task RebuildIndexesAsync(CancellationToken cancellationToken)
    {
        if (_indexes.Count == 0)
        {
            return;
        }

        await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false);
        await EnsureNotUpgradedAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        var stored = await GetMetaAsync(connection, transaction, _collection, "indexes", cancellationToken).ConfigureAwait(false) ?? string.Empty;
        if (stored == _indexSignature)
        {
            return;
        }

        await using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = BsyncSqliteStatements.ClearIndexRows;
            clear.Parameters.AddWithValue("$c", _collection);
            await clear.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        if (_indexes.Count > 0)
        {
            // P13: one document at a time, inserting its rows while the scan continues (SQLite allows writing another
            // table during a read on the same connection), so memory does not grow with the collection.
            await using var insert = InsertIndexCommand(connection, transaction);
            await using var read = connection.CreateCommand();
            read.Transaction = transaction;
            read.CommandText = BsyncSqliteStatements.IndexSource;
            read.Parameters.AddWithValue("$c", _collection);
            await using var reader = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var idKey = (byte[])reader.GetValue(0);
                var document = Deserialize(reader.GetString(1));
                foreach (var index in _indexes)
                {
                    insert.Parameters["$name"].Value = index.Name;
                    insert.Parameters["$key"].Value = OrdinalKey(index.KeyOf(document));
                    insert.Parameters["$id"].Value = idKey;
                    await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }

        await SetMetaAsync(connection, transaction, _collection, "indexes", _indexSignature, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Replaces a record's index rows: one per declared index while the record is live and visible.</summary>
    private async Task WriteIndexRowsAsync(SqliteConnection connection, SqliteTransaction transaction, BsyncRecord<TDocument> record, CancellationToken cancellationToken)
    {
        var idKey = OrdinalKey(record.Current.Id);
        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = BsyncSqliteStatements.DeleteRecordIndexRows;
            delete.Parameters.AddWithValue("$c", _collection);
            delete.Parameters.AddWithValue("$key", idKey);
            await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        if (_indexes.Count == 0 || record.MissingAfterReset || record.Current.Deleted)
        {
            return;
        }

        await using var insert = InsertIndexCommand(connection, transaction);
        foreach (var index in _indexes)
        {
            insert.Parameters["$name"].Value = index.Name;
            insert.Parameters["$key"].Value = OrdinalKey(index.KeyOf(record.Current));
            insert.Parameters["$id"].Value = idKey;
            await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private SqliteCommand InsertIndexCommand(SqliteConnection connection, SqliteTransaction transaction)
    {
        var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = BsyncSqliteStatements.InsertIndexRow;
        insert.Parameters.AddWithValue("$c", _collection);
        insert.Parameters.Add("$name", SqliteType.Text);
        insert.Parameters.Add("$key", SqliteType.Blob);
        insert.Parameters.Add("$id", SqliteType.Blob);
        return insert;
    }

    /// <summary>The range of <paramref name="query"/> (<see cref="BsyncSqliteStatements.IndexRange"/>) in <paramref name="transaction"/>.</summary>
    private SqliteCommand IndexCommand(SqliteConnection connection, SqliteTransaction transaction, BsyncIndexQuery<TDocument> query, string select, BsyncIndexCursor? after, bool join = true)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        BsyncSqliteStatements.IndexRange(command, _collection, query, select, after, join);
        return command;
    }

    private static BsyncHlcTimestamp Max(BsyncHlcTimestamp a, BsyncHlcTimestamp b) => a >= b ? a : b;

    private static byte[] OrdinalKey(string id) => BsyncSqliteStatements.OrdinalKey(id);

    private async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await BsyncSqliteSchema.EnsureAsync(connection, walJournal: true, sharedDatabase: false, static message => new BsyncSqliteStoreSchemaException(message), cancellationToken).ConfigureAwait(false);
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 26)
        {
            // SQLITE_NOTADB: encrypted with another key, encrypted while no key was given (or the reverse), or not SQLite.
            throw new BsyncSqliteStoreUnreadableException(
                "The database cannot be read: it is encrypted with another key, or not encrypted as expected, or not a SQLite database. Nothing was changed.",
                error);
        }
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = await BsyncSqliteStorePool.OpenAsync(_dataSource, _key, cancellationToken).ConfigureAwait(false);
        try
        {
            await ExecuteAsync(
                connection,
                null,
                $"PRAGMA synchronous = {_synchronous}; PRAGMA busy_timeout = {_busyTimeoutMs.ToString(CultureInfo.InvariantCulture)}",
                cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Throws <see cref="BsyncSqliteStoreSchemaException"/> when a newer version upgraded the database since it was opened.</summary>
    private static Task EnsureNotUpgradedAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken) =>
        BsyncSqliteSchema.EnsureNotUpgradedAsync(connection, transaction, static message => new BsyncSqliteStoreSchemaException(message), cancellationToken);

    private static Task ExecuteAsync(SqliteConnection connection, SqliteTransaction? transaction, string sql, CancellationToken cancellationToken) =>
        BsyncSqliteSchema.ExecuteAsync(connection, transaction, sql, cancellationToken);

    private static Task<string?> GetMetaAsync(SqliteConnection connection, SqliteTransaction? transaction, string scope, string key, CancellationToken cancellationToken) =>
        BsyncSqliteSchema.GetMetaAsync(connection, transaction, scope, key, cancellationToken);

    private static Task SetMetaAsync(SqliteConnection connection, SqliteTransaction transaction, string scope, string key, string value, CancellationToken cancellationToken) =>
        BsyncSqliteSchema.SetMetaAsync(connection, transaction, scope, key, value, cancellationToken);

    private Task DeleteMetaAsync(SqliteConnection connection, SqliteTransaction transaction, string key, CancellationToken cancellationToken) =>
        BsyncSqliteSchema.DeleteMetaAsync(connection, transaction, _collection, key, cancellationToken);

    private async Task<BsyncHlcTimestamp> ReadHighWaterAsync(SqliteConnection connection, SqliteTransaction? transaction, CancellationToken cancellationToken)
    {
        var value = await GetMetaAsync(connection, transaction, _collection, "clock_high_water", cancellationToken).ConfigureAwait(false);
        return value is null ? BsyncHlcTimestamp.MinValue : BsyncHlcTimestamp.Parse(value);
    }

    private async Task<BsyncRecord<TDocument>?> ReadRecordAsync(SqliteConnection connection, SqliteTransaction? transaction, string id, CancellationToken cancellationToken, UpdateCommands? commands = null)
    {
        var command = commands?.Read;
        if (command is null)
        {
            command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = BsyncSqliteStatements.SelectRecord;
            command.Parameters.AddWithValue("$c", _collection);
            command.Parameters.AddWithValue("$id", id);
            if (commands is not null)
            {
                commands.Read = command;
            }
        }
        else
        {
            command.Parameters["$id"].Value = id;
        }

        try
        {
            var records = await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
            return records.Count == 0 ? null : records[0];
        }
        finally
        {
            if (commands is null)
            {
                await command.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>The commands of one <see cref="UpdateAsync"/> transaction, reused for every record.</summary>
    private sealed class UpdateCommands : IAsyncDisposable
    {
        public SqliteCommand? Read { get; set; }

        public SqliteCommand? Write { get; set; }

        /// <summary>For a pure update: the UTF-8 text each document of the record was read from (P13).</summary>
        public Dictionary<TDocument, byte[]>? Texts { get; set; }

        /// <summary>The raw read and write statements of the transaction (P13), finalized on disposal.</summary>
        public SQLitePCL.sqlite3_stmt? RawRead { get; set; }

        public SQLitePCL.sqlite3_stmt? RawWrite { get; set; }

        public Dictionary<string, int>? WriteParameters { get; set; }

        public async ValueTask DisposeAsync()
        {
            RawRead?.Dispose();
            RawWrite?.Dispose();
            if (Read is not null)
            {
                await Read.DisposeAsync().ConfigureAwait(false);
            }

            if (Write is not null)
            {
                await Write.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task<IReadOnlyList<BsyncRecord<TDocument>>> ReadAllAsync(SqliteCommand command, CancellationToken cancellationToken)
    {
        var records = new List<BsyncRecord<TDocument>>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            records.Add(ReadRecord(reader));
        }

        return records;
    }

    private BsyncRecord<TDocument> ReadRecord(SqliteDataReader reader) => BsyncSqliteRecordReader.Read(reader, Deserialize);

    private string Serialize(TDocument document) => JsonSerializer.Serialize(document, _typeInfo);

    private TDocument Deserialize(string json) =>
        JsonSerializer.Deserialize(json, _typeInfo) ?? throw new InvalidDataException("A stored document deserialized to null.");
}
