using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>
/// O6, T35: the documented restore procedure with <c>BACKUP DATABASE</c> and <c>RESTORE DATABASE</c>, through the
/// server's own backup directory, so it runs against any instance the tests may create databases on (LocalDB, a local
/// instance, a CI container): replicas reset, keep their pending edits, and no version is reissued.
/// </summary>
[TestClass]
public sealed class SqlServerRestoreDrillTests
{
    private SqlServerDatabase _database = null!;

    [TestInitialize]

    public async Task InitializeAsync() => _database = await SqlServerDatabase.CreateAsync();

    [TestCleanup]

    public async Task DisposeAsync() => await _database.DisposeAsync();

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

    private static async Task<SqlConnection> MasterAsync()
    {
        var connection = new SqlConnection(new SqlConnectionStringBuilder(SqlServerDatabase.AdminConnectionString) { InitialCatalog = "master" }.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    [TestMethod(DisplayName = "O6 T35 I14: BACKUP and RESTORE DATABASE, then a new epoch with a version floor: replicas reset, keep pending edits, and no version is reissued")]
    public async Task BackupAndRestoreDrill()
    {
        await using var master = await MasterAsync();
        // Newer LocalDB versions configure no default backup folder; LocalDB runs as the test user, so its temp folder serves.
        var folder = await new SqlCommand("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(4000))", master).ExecuteScalarAsync() as string
            ?? Path.GetTempPath();
        var backup = folder.TrimEnd('\\', '/') + (folder.Contains('/') ? "/" : "\\") + $"bsync-drill-{Guid.NewGuid():N}.bak";
        var routed = new Routed();
        try
        {
            await using var original = await _database.AuthorityAsync();
            routed.Target = original;
            var writer = Replica(routed, "writer");
            var reader = Replica(routed, "reader");
            var editor = Replica(routed, "editor");
            await writer.Engine.WriteAsync(new Note { Id = "kept", Title = "in the backup" });
            await writer.Engine.SyncAsync();
            await editor.Engine.SyncAsync();

            await using (var command = new SqlCommand($"BACKUP DATABASE [{_database.Name}] TO DISK = @path WITH INIT, COPY_ONLY", master))
            {
                command.Parameters.AddWithValue("@path", backup);
                await command.ExecuteNonQueryAsync();
            }

            await writer.Engine.WriteAsync(new Note { Id = "lost", Title = "after the backup" });
            await writer.Engine.SyncAsync();
            await reader.Engine.SyncAsync(); // the reader saw a version the restore loses
            var floor = await original.GetHighestVersionAsync("default") + 1000;
            await editor.Engine.WriteAsync(new Note { Id = "kept", Title = "edited offline" }); // pending across the restore

            SqlConnection.ClearAllPools();
            await using (var command = new SqlCommand(
                $"ALTER DATABASE [{_database.Name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [{_database.Name}] FROM DISK = @path WITH REPLACE; ALTER DATABASE [{_database.Name}] SET MULTI_USER",
                master))
            {
                command.Parameters.AddWithValue("@path", backup);
                await command.ExecuteNonQueryAsync();
            }

            await using var restored = await _database.AuthorityAsync();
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
        finally
        {
            // The backup lives in the server's backup folder; remove it through the server, which can see it.
            await using var delete = new SqlCommand("EXEC master.sys.xp_delete_files @path", master);
            delete.Parameters.AddWithValue("@path", backup);
            try
            {
                await delete.ExecuteNonQueryAsync();
            }
            catch (SqlException)
            {
                // Older servers lack xp_delete_files; a stale drill backup in the backup folder is harmless.
            }
        }
    }
}
