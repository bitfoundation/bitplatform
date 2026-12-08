using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>O2: an application's migrations own the schema; the authority then only checks it.</summary>
[TestClass]
public sealed class PostgreSqlSchemaScriptTests
{
    private PostgresDatabase _database = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _database = await PostgresDatabase.CreateAsync();

    [TestCleanup]
    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task RunAsync(IEnumerable<string> script)
    {
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        foreach (var statement in script)
        {
            await using var command = new NpgsqlCommand(statement, connection, transaction);
            await command.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    private Task<BsyncPostgreSqlSyncAuthority<Note>> VerifyingAsync() =>
        _database.AuthorityAsync(configure: o => new BsyncPostgreSqlSyncAuthorityOptions<Note>
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            CreateSchema = false,
        });

    [TestMethod(DisplayName = "O2: the authority starts on tables created by the schema script and creates nothing itself")]
    public async Task ScriptCreatesWhatTheAuthorityNeeds()
    {
        await RunAsync(BitBsyncServerPostgreSql.GetSchemaScript());

        await using var authority = await VerifyingAsync();
        var caller = new BsyncCallContext(new ClaimsPrincipal(), "team");
        var note = new Note { Id = "n1", Title = "migrated", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };
        var pushed = await authority.PushAsync(caller, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, note)]));
        var pulled = await authority.PullAsync(caller, new BsyncPullRequest(BsyncCheckpoint.Start, 10));

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Outcomes.Single().Kind);
        Assert.AreEqual("migrated", pulled.Changes.Single().Document.Title);
        StringAssert.StartsWith(authority.Epoch, "pg-");
    }

    [TestMethod(DisplayName = "O2: without schema creation, missing tables are refused and nothing is created")]
    public async Task MissingTablesAreRefused()
    {
        var error = await Assert.ThrowsExactlyAsync<BsyncPostgreSqlSchemaException>(VerifyingAsync);

        StringAssert.Contains(error.Message, "GetSchemaScript");
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var exists = new NpgsqlCommand("SELECT to_regclass('bs_meta') IS NOT NULL", connection);
        Assert.IsFalse((bool)(await exists.ExecuteScalarAsync())!);
    }

    [TestMethod(DisplayName = "O2: an older schema is refused with its upgrade script, which brings it to the current version")]
    public async Task OlderSchemaIsRefusedUntilUpgraded()
    {
        // Version 1 as an older release created it.
        await RunAsync([.. BitBsyncServerPostgreSql.GetSchemaScript().Take(1),
            "INSERT INTO bs_meta (key, value) VALUES ('schema_version', '1'), ('epoch', 'pg-old')"]);

        var error = await Assert.ThrowsExactlyAsync<BsyncPostgreSqlSchemaException>(VerifyingAsync);
        StringAssert.Contains(error.Message, "GetSchemaScript(1)");

        await RunAsync(BitBsyncServerPostgreSql.GetSchemaScript(1));
        await using var authority = await VerifyingAsync();

        Assert.AreEqual("pg-old", authority.Epoch);
        Assert.IsEmpty(BitBsyncServerPostgreSql.GetSchemaScript(3));
    }

    [TestMethod(DisplayName = "O2: the script builds the same schema as the authority's own bootstrap")]
    public async Task ScriptMatchesBootstrap()
    {
        await RunAsync(BitBsyncServerPostgreSql.GetSchemaScript());
        var scripted = await ColumnsAsync(_database);

        await using var bootstrapped = await PostgresDatabase.CreateAsync();
        await using (await bootstrapped.AuthorityAsync())
        {
        }

        CollectionAssert.AreEqual(await ColumnsAsync(bootstrapped), scripted);
    }

    private static async Task<List<string>> ColumnsAsync(PostgresDatabase database)
    {
        await using var connection = await database.DataSource.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT table_name || '.' || column_name || ':' || data_type || ':' || is_nullable
            FROM information_schema.columns WHERE table_schema = 'public' AND table_name LIKE 'bs\_%'
            UNION ALL
            SELECT 'index:' || indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename LIKE 'bs\_%'
            ORDER BY 1
            """, connection);
        var rows = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }
}
