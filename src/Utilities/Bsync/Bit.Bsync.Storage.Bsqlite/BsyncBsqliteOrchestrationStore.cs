using System.Data;
using System.Data.Common;
using System.Globalization;
using Bit.Bsqlite;

namespace Bit.Bsync;

/// <summary>
/// Transactional account-scoped orchestration metadata (attachment cache entries, transfer jobs, workflow state, leases)
/// in a Bit.Bsqlite database, with the SQLite store's tables (<c>bs_orchestration_schema</c>,
/// <c>bs_orchestration_records</c>), which never touch <c>PRAGMA user_version</c>, so they share a database with the
/// replicas and with the application's own tables. Network calls never run in these transactions.
/// </summary>
public sealed class BsyncBsqliteOrchestrationStore : IBsyncOrchestrationFeatureStore
{
    private readonly Func<CancellationToken, ValueTask<BsqliteConnection>> _connection;
    private readonly string _account;
    private readonly TimeProvider _time;

    // The connection the tables were last checked on: a database opened again is checked again.
    private BsqliteConnection? _ready;
    private bool _disposed;

    private BsyncBsqliteOrchestrationStore(Func<CancellationToken, ValueTask<BsqliteConnection>> connection, string account, TimeProvider time)
    {
        _connection = connection;
        _account = account;
        _time = time;
    }

    /// <summary>
    /// Opens the metadata of <paramref name="account"/> in the database <paramref name="connection"/> returns (called before
    /// every operation, as <see cref="BsyncBsqliteLocalStoreOptions.Connection"/> is), creating the tables if needed.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">The tables were written by a newer version (<c>outdated</c>); nothing was changed.</exception>
    public static async Task<BsyncBsqliteOrchestrationStore> OpenAsync(
        Func<CancellationToken, ValueTask<BsqliteConnection>> connection,
        BsyncAccountScope account,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(account);
        var store = new BsyncBsqliteOrchestrationStore(connection, account.StorageKey, timeProvider ?? TimeProvider.System);
        using (await store.EnterAsync(cancellationToken).ConfigureAwait(false))
        {
        }

        return store;
    }

    /// <inheritdoc />
    public async Task RequireFeatureVersionAsync(int version, CancellationToken cancellationToken = default)
    {
        if (version is < BsyncSqliteOrchestrationStatements.MinimumVersion or > BsyncSqliteOrchestrationStatements.MaximumVersion)
        {
            throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported feature version; nothing was changed.");
        }

        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await turn.Connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        var existing = Convert.ToInt64(await ScalarAsync(turn.Connection, transaction, BsyncSqliteOrchestrationStatements.ReadVersion, cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
        if (existing is < BsyncSqliteOrchestrationStatements.MinimumVersion or > BsyncSqliteOrchestrationStatements.MaximumVersion)
        {
            throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported feature schema; nothing was changed.");
        }

        if (version > existing)
        {
            await BsyncSqliteSchema.ExecuteAsync(turn.Connection, transaction, BsyncSqliteOrchestrationStatements.SetVersion(version), cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Key(key);
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        return await ReadAsync(turn.Connection, null, key, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Page(prefix, afterKey, limit);
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = BsyncSqliteOrchestrationStatements.ReadPage;
        command.Parameters.Add("$account", _account);
        command.Parameters.Add("$prefix", prefix);
        command.Parameters.Add("$end", prefix + '\u007f');
        command.Parameters.Add("$after", afterKey ?? "");
        command.Parameters.Add("$limit", limit);
        var records = new List<BsyncOrchestrationRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            records.Add(BsyncSqliteOrchestrationStatements.Record(reader));
        }

        return records;
    }

    /// <inheritdoc />
    public async Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default)
    {
        BsyncOrchestrationValidation.Batch(mutations, fence);
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        var connection = turn.Connection;
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        long? originalExpiration = null;
        if (fence is not null)
        {
            var lease = await ReadAsync(connection, transaction, fence.Key, cancellationToken).ConfigureAwait(false);
            if (lease?.Payload != fence.Token || lease.ExpiresAtUnixMilliseconds is not { } expiry
                || expiry <= _time.GetUtcNow().ToUnixTimeMilliseconds())
            {
                return false;
            }

            originalExpiration = expiry;
        }

        foreach (var mutation in mutations)
        {
            var current = await ReadAsync(connection, transaction, mutation.Key, cancellationToken).ConfigureAwait(false);
            if (current?.Revision != mutation.ExpectedRevision)
            {
                return false;
            }
        }

        await using (var batch = connection.CreateBatch())
        {
            batch.Transaction = transaction;
            foreach (var mutation in mutations)
            {
                var command = new BsqliteBatchCommand
                {
                    CommandText = mutation.Payload is null ? BsyncSqliteOrchestrationStatements.Delete : BsyncSqliteOrchestrationStatements.Upsert,
                };
                command.Parameters.Add("$account", _account);
                command.Parameters.Add("$key", mutation.Key);
                if (mutation.Payload is not null)
                {
                    command.Parameters.Add("$revision", Guid.NewGuid().ToString("N"));
                    command.Parameters.Add("$payload", mutation.Payload);
                    command.Parameters.Add("$expires", mutation.ExpiresAtUnixMilliseconds);
                }

                batch.BatchCommands.Add(command);
            }

            await batch.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        // Recheck expiration at the commit boundary, after potentially expensive mutations.
        if (originalExpiration <= _time.GetUtcNow().ToUnixTimeMilliseconds())
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public async Task DeleteAllAsync(CancellationToken cancellationToken = default)
    {
        using var turn = await EnterAsync(cancellationToken).ConfigureAwait(false);
        await using var command = turn.Connection.CreateCommand();
        command.CommandText = BsyncSqliteOrchestrationStatements.DeleteAll;
        command.Parameters.Add("$account", _account);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return ValueTask.CompletedTask;
    }

    /// <summary>Takes the connection's turn, creating or checking the tables on a connection not seen yet.</summary>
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
                await EnsureTablesAsync(connection, cancellationToken).ConfigureAwait(false);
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

    private static async Task EnsureTablesAsync(BsqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
        if (Convert.ToInt64(await ScalarAsync(connection, transaction, BsyncSqliteOrchestrationStatements.SchemaExists, cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture) != 0)
        {
            var version = Convert.ToInt64(await ScalarAsync(connection, transaction, BsyncSqliteOrchestrationStatements.ReadVersion, cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
            if (version is < BsyncSqliteOrchestrationStatements.MinimumVersion or > BsyncSqliteOrchestrationStatements.MaximumVersion)
            {
                throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported orchestration schema; nothing was changed.");
            }
        }
        else
        {
            await BsyncSqliteSchema.ExecuteAsync(connection, transaction, BsyncSqliteOrchestrationStatements.Create, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<BsyncOrchestrationRecord?> ReadAsync(BsqliteConnection connection, DbTransaction? transaction, string key, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = BsyncSqliteOrchestrationStatements.Read;
        command.Parameters.Add("$account", _account);
        command.Parameters.Add("$key", key);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? BsyncSqliteOrchestrationStatements.Record(reader) : null;
    }

    private static async Task<object?> ScalarAsync(BsqliteConnection connection, DbTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>One operation's hold on the connection.</summary>
    private sealed class Turn(BsqliteConnection connection, SemaphoreSlim gate) : IDisposable
    {
        private SemaphoreSlim? _gate = gate;

        public BsqliteConnection Connection { get; } = connection;

        public void Dispose() => Interlocked.Exchange(ref _gate, null)?.Release();
    }
}
