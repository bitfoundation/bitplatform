using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>O2: an application's migrations own the schema; the authority then only checks it.</summary>
[TestClass]
public sealed class SqlServerSchemaScriptTests
{
    private SqlServerDatabase _database = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _database = await SqlServerDatabase.CreateAsync();

    [TestCleanup]
    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static async Task RunAsync(SqlServerDatabase database, IEnumerable<string> script)
    {
        // As migrationBuilder.Sql does: one batch per statement, all in the migration's transaction.
        await using var connection = await database.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        foreach (var statement in script)
        {
            await using var command = new SqlCommand(statement, connection, transaction);
            await command.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    private Task<BsyncSqlServerSyncAuthority<Note>> VerifyingAsync() =>
        _database.AuthorityAsync(configure: o => new BsyncSqlServerSyncAuthorityOptions<Note>
        {
            ConnectionString = o.ConnectionString,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            CreateSchema = false,
        });

    [TestMethod(DisplayName = "O2: the authority starts on tables created by the schema script and creates nothing itself")]
    public async Task ScriptCreatesWhatTheAuthorityNeeds()
    {
        await RunAsync(_database, BitBsyncServerSqlServer.GetSchemaScript());

        await using var authority = await VerifyingAsync();
        var caller = new BsyncCallContext(new ClaimsPrincipal(), "team");
        var note = new Note { Id = "n1", Title = "migrated", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };
        var pushed = await authority.PushAsync(caller, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, note)]));
        var pulled = await authority.PullAsync(caller, new BsyncPullRequest(BsyncCheckpoint.Start, 10));

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Outcomes.Single().Kind);
        Assert.AreEqual("migrated", pulled.Changes.Single().Document.Title);
        StringAssert.StartsWith(authority.Epoch, "mssql-");
    }

    [TestMethod(DisplayName = "O2: without schema creation, missing tables are refused and nothing is created")]
    public async Task MissingTablesAreRefused()
    {
        var error = await Assert.ThrowsExactlyAsync<BsyncSqlServerSchemaException>(VerifyingAsync);

        StringAssert.Contains(error.Message, "GetSchemaScript");
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM sys.schemas WHERE name = 'bsync'"));
    }

    [TestMethod(DisplayName = "O2: an older schema is refused with its upgrade script, which brings it to the current version")]
    public async Task OlderSchemaIsRefusedUntilUpgraded()
    {
        // Version 1 as an older release created it.
        await RunAsync(_database, [.. BitBsyncServerSqlServer.GetSchemaScript().Take(2),
            "INSERT INTO [bsync].[meta] ([key], [value]) VALUES ('schema_version', '1'), ('epoch', 'mssql-old'), ('version_floor', '0')"]);

        var error = await Assert.ThrowsExactlyAsync<BsyncSqlServerSchemaException>(VerifyingAsync);
        StringAssert.Contains(error.Message, "GetSchemaScript(\"bsync\", 1)");

        await RunAsync(_database, BitBsyncServerSqlServer.GetSchemaScript(fromVersion: 1));
        await using var authority = await VerifyingAsync();

        Assert.AreEqual("mssql-old", authority.Epoch);
        Assert.IsEmpty(BitBsyncServerSqlServer.GetSchemaScript(fromVersion: 4));
    }

    [TestMethod(DisplayName = "O2: the script builds the same schema as the authority's own bootstrap")]
    public async Task ScriptMatchesBootstrap()
    {
        await RunAsync(_database, BitBsyncServerSqlServer.GetSchemaScript());
        var scripted = await ShapeAsync(_database);

        await using var bootstrapped = await SqlServerDatabase.CreateAsync();
        await using (await bootstrapped.AuthorityAsync())
        {
        }

        CollectionAssert.AreEqual(await ShapeAsync(bootstrapped), scripted);
    }

    private static async Task<List<string>> ShapeAsync(SqlServerDatabase database)
    {
        await using var connection = await database.OpenAsync();
        await using var command = new SqlCommand(
            """
            SELECT CONCAT(t.name, '.', c.name, ':', ty.name, ':', c.max_length, ':', c.is_nullable) COLLATE DATABASE_DEFAULT
            FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id JOIN sys.types ty ON ty.user_type_id = c.user_type_id
            WHERE SCHEMA_NAME(t.schema_id) = 'bsync'
            UNION ALL
            SELECT CONCAT('index:', t.name, '.', i.name, ':', i.type_desc, ':', i.is_unique) COLLATE DATABASE_DEFAULT
            FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
            WHERE SCHEMA_NAME(t.schema_id) = 'bsync' AND i.name IS NOT NULL
            UNION ALL
            SELECT CONCAT('type:', name) COLLATE DATABASE_DEFAULT FROM sys.types WHERE is_user_defined = 1 AND SCHEMA_NAME(schema_id) = 'bsync'
            """, connection);
        var rows = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }

        rows.Sort(StringComparer.Ordinal);
        return rows;
    }
}
