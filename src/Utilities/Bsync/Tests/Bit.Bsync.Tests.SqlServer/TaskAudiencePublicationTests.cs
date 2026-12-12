using System.Security.Claims;
using Bit.Bsync.Samples.Tasks;
using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

[TestClass]
public sealed class TaskAudiencePublicationTests
{
    private SqlServerDatabase _database = null!;
    private BsyncSqlServerSyncAuthority<TaskDocument> _tasks = null!;
    private BsyncSqlServerSyncAuthority<AudienceTask> _audience = null!;
    private TaskAudiencePublication _recipe = null!;
    [TestInitialize]
    public async Task InitializeAsync()
    {
        _database = await SqlServerDatabase.CreateAsync();
        await TasksDb.EnsureTablesAsync(_database.ConnectionString);
        _tasks = await BsyncSqlServerSyncAuthority<TaskDocument>.CreateAsync(new() { ConnectionString = _database.ConnectionString, DocumentType = TasksJson.Default.TaskDocument, Collection = "tasks" });
        _audience = await TaskAudiencePublication.CreateAuthorityAsync(_database.ConnectionString);
        _recipe = new(_database.ConnectionString, _tasks, _audience); await _recipe.InitializeAsync();
        await new TaskApiPublication(_database.ConnectionString, _tasks).CreateAsync("team", "admin", new("task", "Private task"));
    }
    [TestCleanup]
    public async Task DisposeAsync() { await _audience.DisposeAsync(); await _tasks.DisposeAsync(); await _database.DisposeAsync(); }
    private static BsyncCallContext Caller(string principal) => new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, principal)], "test")), "team");

    [TestMethod]
    public async Task RelatedAclMutationPublishesRemovalAndGrantWithoutTrustingSubmittedReaders()
    {
        await _recipe.SetReadersAsync("team", "task", ["alice"]);
        var initial = await _audience.PullAsync(Caller("alice"), new(BsyncCheckpoint.Start, 10) { Features = [BsyncFeatures.Removals] });
        Assert.ContainsSingle(initial.Changes);
        Assert.IsNull(await _audience.GetAsync(Caller("bob"), "task"));
        await _recipe.SetReadersAsync("team", "task", ["bob"]);
        var removed = await _audience.PullAsync(Caller("alice"), new(initial.Checkpoint, 10) { Features = [BsyncFeatures.Removals] });
        Assert.Contains("task", removed.Removals!);
        Assert.IsNotNull(await _audience.GetAsync(Caller("bob"), "task"));
        var forged = await _audience.PushAsync(Caller("mallory"), new([new("forge", "task", null, new AudienceTask { Id = "task", Readers = ["mallory"] })]));
        Assert.IsNull(await _audience.GetAsync(Caller("mallory"), "task"));
        Assert.AreEqual(BsyncPushOutcomeKind.Rejected, forged.Outcomes.Single().Kind);
    }

    [TestMethod]
    public async Task AclRollbackAndConcurrentRepairCannotExposeUncommittedGrants()
    {
        await _recipe.SetReadersAsync("team", "task", ["alice"]);
        var original = (await _audience.GetAsync(Caller("alice"), "task"))!.Version;
        await using (var connection = new SqlConnection(_database.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = connection.BeginTransaction();
            await _recipe.AcquirePublicationLocksAsync("team", transaction);
            await using var mutation = new SqlCommand("DELETE dbo.TaskReaders WHERE Tenant='team' AND TaskId='task'", connection, transaction);
            await mutation.ExecuteNonQueryAsync();
            await _recipe.PublishAsync(connection, transaction, "team", "task");
            await transaction.RollbackAsync();
        }
        Assert.AreEqual(original, (await _audience.GetAsync(Caller("alice"), "task"))!.Version);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var changes = Enumerable.Range(0, 12).Select(i => i % 3 == 0
            ? _recipe.ReconcileAsync("team", cancellationToken: timeout.Token)
            : _recipe.SetReadersAsync("team", "task", [i % 2 == 0 ? "alice" : "bob"], timeout.Token));
        await Task.WhenAll(changes);
        await _recipe.SetReadersAsync("team", "task", ["bob"]);
        await _recipe.ReconcileAsync("team");
        Assert.IsNull(await _audience.GetAsync(Caller("alice"), "task"));
        Assert.IsNotNull(await _audience.GetAsync(Caller("bob"), "task"));
    }

    [TestMethod]
    public async Task FullRepairReconcilesHardDeletionAndMembershipAndRefusesPartialSnapshots()
    {
        await _recipe.SetReadersAsync("team", "task", ["alice"]);
        var before = (await _audience.GetAsync(Caller("alice"), "task"))!.Version;
        await new TaskApiPublication(_database.ConnectionString, _tasks).CreateAsync("team", "admin", new("second", "Second"));
        await _recipe.SetReadersAsync("team", "second", ["alice"]);
        var checkpoint = (await _audience.PullAsync(Caller("alice"), new(BsyncCheckpoint.Start, 10) { Features = [BsyncFeatures.Removals] })).Checkpoint;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _recipe.ReconcileAsync("team", maximumTasks: 1));
        Assert.AreEqual(before, (await _audience.GetAsync(Caller("alice"), "task"))!.Version);
        // Offline administrative repair input: no concurrent writers during these deliberately unpublished mutations.
        await _database.ExecuteAsync("DELETE dbo.Tasks WHERE Id='second'; DELETE dbo.TaskReaders WHERE TaskId='task'");
        await _recipe.ReconcileAsync("team");
        Assert.IsNull(await _audience.GetAsync(Caller("alice"), "task"));
        var repaired = await _audience.PullAsync(Caller("alice"), new(checkpoint, 10) { Features = [BsyncFeatures.Removals] });
        Assert.Contains("task", repaired.Removals!);
        Assert.AreEqual("second", Assert.ContainsSingle(repaired.Changes).Document.Id);
        Assert.IsTrue(repaired.Changes.Single().Document.Deleted);
    }
}
