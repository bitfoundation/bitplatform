using System.Diagnostics;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>Runs only where <c>pg_dump</c> and <c>pg_restore</c> are found (on PATH or in <c>BSYNC_PG_BIN</c>).</summary>
public sealed class PgToolsConditionAttribute : ConditionBaseAttribute
{
    public PgToolsConditionAttribute() : base(ConditionMode.Include) => IgnoreMessage = Reason();

    public override bool IsConditionMet => Reason() is null;

    public override string GroupName => "PgToolsCondition";

    private static string? Reason()
    {
        if (PostgreSqlRestoreDrillTests.Tool("pg_dump") is null || PostgreSqlRestoreDrillTests.Tool("pg_restore") is null)
        {
            return "The restore drill needs pg_dump and pg_restore on PATH or in BSYNC_PG_BIN.";
        }

        return null;
    }
}

/// <summary>
/// O6, T35: the documented restore procedure, with the real tools: dump, keep writing, restore the dump into a new
/// database, start a new epoch above everything issued. Replicas reset, keep their pending edits, and no version is
/// reissued.
/// </summary>
[TestClass]
public sealed class PostgreSqlRestoreDrillTests
{
    private PostgresDatabase _database = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _database = await PostgresDatabase.CreateAsync();

    [TestCleanup]
    public async Task DisposeAsync() => await _database.DisposeAsync();

    internal static string? Tool(string name)
    {
        var file = OperatingSystem.IsWindows() ? name + ".exe" : name;
        var folders = (Environment.GetEnvironmentVariable("BSYNC_PG_BIN") is { Length: > 0 } bin ? [bin] : Array.Empty<string>())
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        return folders.Select(folder => Path.Combine(folder, file)).FirstOrDefault(File.Exists);
    }

    private static async Task RunAsync(string tool, params string[] arguments)
    {
        var connection = new NpgsqlConnectionStringBuilder(PostgresDatabase.AdminConnectionString);
        var start = new ProcessStartInfo(Tool(tool)!) { RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var argument in arguments.Concat(["-h", connection.Host!, "-p", connection.Port.ToString(System.Globalization.CultureInfo.InvariantCulture), "-U", connection.Username!]))
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["PGPASSWORD"] = connection.Password;
        using var process = Process.Start(start)!;
        var errors = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.IsTrue(process.ExitCode == 0, $"{tool} failed: {errors}");
    }

    /// <summary>Points at the authority of the moment, as a load balancer does across a restore.</summary>
    private sealed class Routed : IBsyncAuthority<Note>
    {
        public IBsyncAuthority<Note> Target { get; set; } = null!;

        public BsyncAuthorityLimits Limits => Target.Limits;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            Target.PullAsync(context, request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            Target.PushAsync(context, request, cancellationToken);
    }

    private static TestReplica Replica(IBsyncAuthority<Note> authority, string node) =>
        new(InMemorySyncServerRef.Create(), node, physicalClock: BsyncSystemPhysicalClock.Instance, transport: _ => new BsyncInProcessTransport<Note>(authority));

    [TestMethod(DisplayName = "O6 T35 I14: pg_dump and pg_restore, then a new epoch with a version floor: replicas reset, keep pending edits, and no version is reissued")]
    [PgToolsCondition]
    public async Task DumpAndRestoreDrill()
    {
        var dump = Path.Combine(Path.GetTempPath(), $"bsync-drill-{Guid.NewGuid():N}.dump");
        var restoredName = _database.Name + "_restored";
        var routed = new Routed();
        try
        {
            long floor;
            await using (var original = await _database.AuthorityAsync())
            {
                routed.Target = original;
                var writer = Replica(routed, "writer");
                var reader = Replica(routed, "reader");
                var editor = Replica(routed, "editor");
                await writer.Engine.WriteAsync(new Note { Id = "kept", Title = "in the dump" });
                await writer.Engine.SyncAsync();
                await editor.Engine.SyncAsync();

                await RunAsync("pg_dump", "-Fc", "-f", dump, _database.Name);

                await writer.Engine.WriteAsync(new Note { Id = "lost", Title = "after the dump" });
                await writer.Engine.SyncAsync();
                await reader.Engine.SyncAsync(); // the reader saw a version the restore loses
                floor = await original.GetHighestVersionAsync("default") + 1000;
                await editor.Engine.WriteAsync(new Note { Id = "kept", Title = "edited offline" }); // pending across the restore

                await using (var admin = new NpgsqlConnection(PostgresDatabase.AdminConnectionString))
                {
                    await admin.OpenAsync();
                    await new NpgsqlCommand($"CREATE DATABASE {restoredName}", admin).ExecuteNonQueryAsync();
                }

                await RunAsync("pg_restore", "-d", restoredName, dump);
                await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(_database.ConnectionString) { Database = restoredName }.ConnectionString);
                await using var restored = await BsyncPostgreSqlSyncAuthority<Note>.CreateAsync(new BsyncPostgreSqlSyncAuthorityOptions<Note>
                {
                    DataSource = source,
                    DocumentType = NoteJsonContext.Default.Note,
                    Collection = "notes",
                    PhysicalClock = BsyncSystemPhysicalClock.Instance,
                });
                await restored.BeginNewEpochAsync(floor);
                routed.Target = restored;

                var pulled = await reader.Engine.SyncAsync();
                var edited = await editor.Engine.SyncAsync();

                Assert.IsTrue(pulled.IsComplete && edited.IsComplete);
                Assert.IsTrue(await reader.Engine.GetAsync("lost") is null or { MissingAfterReset: true }); // the reset hides what the restore lost
                var kept = (await restored.GetAsync(BsyncCallContext.Anonymous, "kept"))!;
                Assert.AreEqual("edited offline", kept.Document.Title); // the pending edit survived the reset
                Assert.IsTrue(kept.Version > floor); // no version is reissued
                await reader.Engine.SyncAsync();
                Assert.AreEqual("edited offline", (await reader.Engine.GetAsync("kept"))!.Current.Title);
            }
        }
        finally
        {
            File.Delete(dump);
            await using var admin = new NpgsqlConnection(PostgresDatabase.AdminConnectionString);
            await admin.OpenAsync();
            NpgsqlConnection.ClearAllPools();
            await new NpgsqlCommand($"DROP DATABASE IF EXISTS {restoredName} WITH (FORCE)", admin).ExecuteNonQueryAsync();
        }
    }
}
