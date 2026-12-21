using System.Data;
using Microsoft.Data.SqlClient;

namespace Bit.Bsync;

/// <summary>
/// An <see cref="IBsyncReplicaAudit"/> in a table of the application's SQL Server database (task H): one row each time a
/// replica reaches a new checkpoint of a feed (a repeated checkpoint is not recorded again). The table
/// <c>[schema].[replica_acknowledgements]</c> is created on first use (and given an index on <c>acknowledged_at</c> if an
/// earlier version created it without one); it is not part of the authority's schema. Replica ids
/// come from clients, so purge it by age (<see cref="PurgeAsync"/>, or <c>BsyncRetentionOptions.ReplicaAuditHorizon</c>).
/// </summary>
public sealed class BsyncSqlServerReplicaAudit : IBsyncReplicaAudit
{
    private readonly Func<SqlConnection> _connect;
    private readonly string _table;
    private readonly SemaphoreSlim _created = new(1, 1);
    private volatile bool _exists;

    /// <param name="connectionString">The application's database.</param>
    /// <param name="schema">The database schema of the table. Default <c>bsync</c> (shared with the authority).</param>
    public BsyncSqlServerReplicaAudit(string connectionString, string schema = "bsync")
        : this(Connect(connectionString), schema)
    {
    }

    /// <param name="createConnection">Creates each connection (unopened) to the application's database, for example with an access token callback.</param>
    /// <param name="schema">The database schema of the table. Default <c>bsync</c> (shared with the authority).</param>
    public BsyncSqlServerReplicaAudit(Func<SqlConnection> createConnection, string schema = "bsync")
    {
        ArgumentNullException.ThrowIfNull(createConnection);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        if (!schema.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            throw new ArgumentException("The schema name may contain only ASCII letters, digits and underscores.", nameof(schema));
        }

        _connect = createConnection;
        _table = $"[{schema}].[replica_acknowledgements]";
        Schema = schema;
    }

    /// <summary>The database schema of the table.</summary>
    public string Schema { get; }

    /// <inheritdoc />
    public async Task RecordAsync(BsyncReplicaAcknowledgement acknowledgement, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(acknowledgement);
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new SqlCommand(
            $"""
            INSERT INTO {_table} (replica, account, collection, scope, [checkpoint], acknowledged_at)
            SELECT @replica, @account, @collection, @scope, @checkpoint, @at
            WHERE NOT EXISTS (
                SELECT 1 FROM (
                    SELECT TOP (1) [checkpoint] FROM {_table} WITH (UPDLOCK, HOLDLOCK)
                    WHERE replica = @replica AND collection = @collection AND scope = @scope
                    ORDER BY id DESC) AS latest
                WHERE latest.[checkpoint] = @checkpoint)
            """,
            connection);
        command.Parameters.Add("@replica", SqlDbType.NVarChar, 256).Value = acknowledgement.Replica;
        command.Parameters.Add("@account", SqlDbType.NVarChar, 256).Value = (object?)acknowledgement.Account ?? DBNull.Value;
        command.Parameters.Add("@collection", SqlDbType.NVarChar, 256).Value = acknowledgement.Collection;
        command.Parameters.Add("@scope", SqlDbType.NVarChar, 256).Value = acknowledgement.Scope;
        command.Parameters.Add("@checkpoint", SqlDbType.NVarChar, 1024).Value = acknowledgement.Checkpoint;
        command.Parameters.Add("@at", SqlDbType.DateTimeOffset).Value = acknowledgement.At;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncReplicaAcknowledgement>> GetAsync(string replica, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(replica);
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new SqlCommand(
            $"SELECT replica, account, collection, scope, [checkpoint], acknowledged_at FROM {_table} WHERE replica = @replica ORDER BY id",
            connection);
        command.Parameters.Add("@replica", SqlDbType.NVarChar, 256).Value = replica;
        var results = new List<BsyncReplicaAcknowledgement>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new BsyncReplicaAcknowledgement(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetDateTimeOffset(5)));
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncReplicaAcknowledgement>> GetQuietAsync(DateTimeOffset before, int limit = 100, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new SqlCommand(
            $"""
            SELECT TOP (@limit) replica, account, collection, scope, [checkpoint], acknowledged_at FROM (
                SELECT *, ROW_NUMBER() OVER (PARTITION BY replica, collection, scope ORDER BY acknowledged_at DESC, id DESC) AS newest FROM {_table}
            ) latest
            WHERE newest = 1 AND acknowledged_at < @before
            ORDER BY acknowledged_at
            """,
            connection);
        command.Parameters.Add("@limit", SqlDbType.Int).Value = limit;
        command.Parameters.Add("@before", SqlDbType.DateTimeOffset).Value = before;
        var results = new List<BsyncReplicaAcknowledgement>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new BsyncReplicaAcknowledgement(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetDateTimeOffset(5)));
        }

        return results;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Deletes in batches of 1,000 rows, each its own statement, so no batch escalates to a table lock or holds locks for
    /// long; the rows are found by an index on <c>acknowledged_at</c>. One purge runs at a time per table: a call made
    /// while another instance's purge holds the table's purge lock returns 0 at once, since that purge removes the same
    /// rows.
    /// </remarks>
    public async Task<int> PurgeAsync(DateTimeOffset before, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using (var acquire = new SqlCommand(
            "DECLARE @result int; EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0; SELECT @result;",
            connection))
        {
            acquire.Parameters.Add("@resource", SqlDbType.NVarChar, 255).Value = PurgeResource;
            if ((int)(await acquire.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))! < 0)
            {
                return 0;
            }
        }

        try
        {
            var purged = 0;
            while (true)
            {
                await using var command = new SqlCommand($"DELETE TOP ({PurgeBatchSize}) FROM {_table} WHERE acknowledged_at < @before", connection);
                command.Parameters.Add("@before", SqlDbType.DateTimeOffset).Value = before;
                var deleted = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                purged += deleted;
                if (deleted < PurgeBatchSize)
                {
                    return purged;
                }
            }
        }
        finally
        {
            await using var release = new SqlCommand("EXEC sp_releaseapplock @Resource = @resource, @LockOwner = 'Session';", connection);
            release.Parameters.Add("@resource", SqlDbType.NVarChar, 255).Value = PurgeResource;
            await release.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    // Below SQL Server's lock escalation threshold (5,000 locks), so a batch never locks the whole table.
    private const int PurgeBatchSize = 1000;

    private string PurgeResource => $"bsync-replica-audit-purge-{Schema}";

    private static Func<SqlConnection> Connect(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return () => new SqlConnection(connectionString);
    }

    private async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = _connect();
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await EnsureTableAsync(connection, cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task EnsureTableAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        if (!_exists)
        {
            await _created.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!_exists)
                {
                    // Under a lock, so processes starting together do not race; the age index is added to tables created
                    // before it existed (once, which reads the table, so without a command timeout).
                    await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                    await using var create = new SqlCommand(
                        $"""
                        EXEC sp_getapplock @Resource = N'bsync-replica-audit-{Schema}', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 60000;
                        IF SCHEMA_ID(N'{Schema}') IS NULL EXEC(N'CREATE SCHEMA [{Schema}]');
                        IF OBJECT_ID(N'{_table}', N'U') IS NULL
                        BEGIN
                            CREATE TABLE {_table} (
                                id bigint IDENTITY(1, 1) NOT NULL CONSTRAINT [PK_replica_acknowledgements] PRIMARY KEY,
                                replica nvarchar(256) NOT NULL,
                                account nvarchar(256) NULL,
                                collection nvarchar(256) NOT NULL,
                                scope nvarchar(256) NOT NULL,
                                [checkpoint] nvarchar(1024) NOT NULL,
                                acknowledged_at datetimeoffset NOT NULL);
                            CREATE INDEX [IX_replica_acknowledgements_replica] ON {_table} (replica, collection, scope, id);
                        END
                        IF INDEXPROPERTY(OBJECT_ID(N'{_table}'), N'IX_replica_acknowledgements_acknowledged_at', 'IndexID') IS NULL
                            CREATE INDEX [IX_replica_acknowledgements_acknowledged_at] ON {_table} (acknowledged_at);
                        """,
                        connection,
                        transaction) { CommandTimeout = 0 };
                    await create.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                    await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                    _exists = true;
                }
            }
            finally
            {
                _created.Release();
            }
        }
    }
}
