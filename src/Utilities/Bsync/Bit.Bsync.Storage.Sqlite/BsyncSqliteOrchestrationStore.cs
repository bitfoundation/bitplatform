using Microsoft.Data.Sqlite;

namespace Bit.Bsync;

/// <summary>
/// Transactional account-scoped orchestration metadata. Uses independent versioned tables (schema 1), so it may
/// share a document database without changing its schema version. WAL and synchronous=FULL protect acknowledged writes
/// from process termination within SQLite's guarantees. Network calls never run in these transactions.
/// </summary>
public sealed class BsyncSqliteOrchestrationStore : IBsyncOrchestrationFeatureStore
{
    private readonly byte[]? _key;
    private readonly string _dataSource;
    private readonly string _account;
    private readonly TimeProvider _time;
    private bool _disposed;

    private BsyncSqliteOrchestrationStore(string dataSource, byte[]? key, string account, TimeProvider time)
    {
        _dataSource = dataSource;
        _key = key;
        _account = account;
        _time = time;
    }

    /// <summary>Opens metadata for one account. Encryption requires the SQLCipher bundle; unavailable/wrong keys never cause a wipe.</summary>
    public static async Task<BsyncSqliteOrchestrationStore> OpenAsync(string dataSource, BsyncAccountScope account,
        byte[]? encryptionKey = null, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataSource);
        ArgumentNullException.ThrowIfNull(account);
        var store = new BsyncSqliteOrchestrationStore(dataSource, encryptionKey, account.StorageKey, timeProvider ?? TimeProvider.System);
        await using var connection = await store.ConnectionAsync(cancellationToken).ConfigureAwait(false);
        if (encryptionKey is not null && await ScalarAsync(connection, null, "PRAGMA cipher_version", cancellationToken).ConfigureAwait(false) is not string { Length: > 0 })
            throw new InvalidOperationException("Encrypted orchestration metadata requires SQLitePCLRaw.bundle_e_sqlcipher; never combine it with the plain bundle.");
        await using (var transaction = connection.BeginTransaction(deferred: false))
        {
            var exists = await ScalarAsync(connection, transaction, BsyncSqliteOrchestrationStatements.SchemaExists, cancellationToken).ConfigureAwait(false);
            if (Convert.ToInt64(exists) != 0)
            {
                var version = Convert.ToInt64(await ScalarAsync(connection, transaction, BsyncSqliteOrchestrationStatements.ReadVersion, cancellationToken).ConfigureAwait(false));
                if (version is < 1 or > 3) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported orchestration schema; nothing was changed.");
            }
            else
            {
                await ExecuteAsync(connection, transaction, BsyncSqliteOrchestrationStatements.Create, cancellationToken).ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();
        }
        await ExecuteAsync(connection, null, "PRAGMA journal_mode=WAL", cancellationToken).ConfigureAwait(false);
        return store;
    }

    /// <summary>Sets a permanent feature-format barrier. Quiesce older binaries under exclusive account ownership first; 0.4.0 rejects subsequent opens of version 2.</summary>
    public async Task RequireFeatureVersionAsync(int version, CancellationToken cancellationToken = default)
    {
        if (version is < 1 or > 3) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported feature version; nothing was changed.");
        await using var connection = await ConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var existing = Convert.ToInt64(await ScalarAsync(connection, transaction, BsyncSqliteOrchestrationStatements.ReadVersion, cancellationToken).ConfigureAwait(false));
        if (existing is < 1 or > 3) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported feature schema; nothing was changed.");
        if (version > existing) await ExecuteAsync(connection, transaction, BsyncSqliteOrchestrationStatements.SetVersion(version), cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested(); transaction.Commit();
    }

    private async Task<SqliteConnection> ConnectionAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var connection = await BsyncSqliteStorePool.OpenAsync(_dataSource, _key, cancellationToken).ConfigureAwait(false);
        try
        {
            await ExecuteAsync(connection, null, "PRAGMA synchronous=FULL", cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch { await connection.DisposeAsync().ConfigureAwait(false); throw; }
    }

    /// <inheritdoc />
    public async Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Key(key);
        await using var connection = await ConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await ReadAsync(connection, null, key, cancellationToken).ConfigureAwait(false);
    }

    private async Task<BsyncOrchestrationRecord?> ReadAsync(SqliteConnection connection, SqliteTransaction? transaction, string key, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = BsyncSqliteOrchestrationStatements.Read;
        command.Parameters.AddWithValue("$account", _account);
        command.Parameters.AddWithValue("$key", key);
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        return await reader.ReadAsync(token).ConfigureAwait(false) ? BsyncSqliteOrchestrationStatements.Record(reader) : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Page(prefix, afterKey, limit);
        await using var connection = await ConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteOrchestrationStatements.ReadPage;
        command.Parameters.AddWithValue("$account", _account);
        command.Parameters.AddWithValue("$prefix", prefix);
        command.Parameters.AddWithValue("$end", prefix + '\u007f');
        command.Parameters.AddWithValue("$after", afterKey ?? "");
        command.Parameters.AddWithValue("$limit", limit);
        var records = new List<BsyncOrchestrationRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) records.Add(BsyncSqliteOrchestrationStatements.Record(reader));
        return records;
    }

    /// <inheritdoc />
    public async Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Batch(mutations, fence);
        await using var connection = await ConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction(deferred: false);
        long? originalExpiration = null;
        if (fence is not null)
        {
            var lease = await ReadAsync(connection, transaction, fence.Key, cancellationToken).ConfigureAwait(false);
            if (lease?.Payload != fence.Token || lease.ExpiresAtUnixMilliseconds is not { } expiry
                || expiry <= _time.GetUtcNow().ToUnixTimeMilliseconds()) return false;
            originalExpiration = expiry;
        }
        foreach (var mutation in mutations)
        {
            var current = await ReadAsync(connection, transaction, mutation.Key, cancellationToken).ConfigureAwait(false);
            if (current?.Revision != mutation.ExpectedRevision) return false;
        }
        foreach (var mutation in mutations)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = mutation.Payload is null ? BsyncSqliteOrchestrationStatements.Delete : BsyncSqliteOrchestrationStatements.Upsert;
            command.Parameters.AddWithValue("$account", _account);
            command.Parameters.AddWithValue("$key", mutation.Key);
            if (mutation.Payload is not null)
            {
                command.Parameters.AddWithValue("$revision", Guid.NewGuid().ToString("N"));
                command.Parameters.AddWithValue("$payload", mutation.Payload);
                command.Parameters.AddWithValue("$expires", (object?)mutation.ExpiresAtUnixMilliseconds ?? DBNull.Value);
            }
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        // Recheck expiration at the commit boundary, after potentially expensive mutations.
        if (originalExpiration <= _time.GetUtcNow().ToUnixTimeMilliseconds()) return false;
        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
        return true;
    }

    /// <inheritdoc />
    public async Task DeleteAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await ConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = BsyncSqliteOrchestrationStatements.DeleteAll;
        command.Parameters.AddWithValue("$account", _account);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction? transaction, string sql, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
    }

    private static async Task<object?> ScalarAsync(SqliteConnection connection, SqliteTransaction? transaction, string sql, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return await command.ExecuteScalarAsync(token).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() { _disposed = true; return ValueTask.CompletedTask; }
}
