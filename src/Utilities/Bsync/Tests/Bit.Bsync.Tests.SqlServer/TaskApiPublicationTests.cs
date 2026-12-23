using Bit.Bsync.Samples.Tasks;
using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

[TestClass]
public sealed class TaskApiPublicationTests
{
    private SqlServerDatabase _database = null!;
    private BsyncSqlServerSyncAuthority<TaskDocument> _authority = null!;
    [TestInitialize]
    public async Task InitializeAsync()
    {
        _database = await SqlServerDatabase.CreateAsync();
        await TasksDb.EnsureTablesAsync(_database.ConnectionString);
        _authority = await BsyncSqlServerSyncAuthority<TaskDocument>.CreateAsync(new()
        { ConnectionString = _database.ConnectionString, Collection = "tasks", DocumentType = TasksJson.Default.TaskDocument });
    }
    [TestCleanup]
    public async Task DisposeAsync() { await _authority.DisposeAsync(); await _database.DisposeAsync(); }

    [TestMethod]
    [DataRow("before-commit")]
    [DataRow("after-commit")]
    public async Task ExecutionStrategyRetriesWholeTransactionIncludingLostCommitResponse(string failureBoundary)
    {
        var failed = false; var retries = 0;
        var recipe = new TaskApiPublication(_database.ConnectionString, _authority)
        {
            StrategyFactory = db => new TestStrategy(db, () => retries++),
            Boundary = boundary =>
            {
                if (boundary == failureBoundary && !failed) { failed = true; throw new RetryableFailure(); }
                return Task.CompletedTask;
            },
        };
        var document = await recipe.CreateAsync("team", "alice", new("task", "One creation"));
        Assert.AreEqual(1, retries);
        Assert.AreEqual(1, document.Revision);
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM dbo.Tasks"));
        var canonical = (await _authority.GetAsync(BsyncCallContext.Anonymous with { Scope = "team" }, "task"))!;
        Assert.AreEqual("One creation", canonical.Document.Title);
        var version = canonical.Version;
        await recipe.CreateAsync("team", "alice", new("task", "One creation"));
        Assert.AreEqual(version, (await _authority.GetAsync(BsyncCallContext.Anonymous with { Scope = "team" }, "task"))!.Version);
        await Assert.ThrowsExactlyAsync<TaskCreationConflictException>(() => recipe.CreateAsync("team", "bob", new("task", "One creation")));
        await _database.ExecuteAsync("UPDATE dbo.Tasks SET Revision=2,Title='Newer' WHERE Id='task'");
        await Assert.ThrowsExactlyAsync<TaskCreationConflictException>(() => recipe.CreateAsync("team", "alice", new("task", "One creation")));
    }

    [TestMethod]
    public async Task PermanentFailureRollsBackDomainAndFeed()
    {
        var recipe = new TaskApiPublication(_database.ConnectionString, _authority)
        { Boundary = _ => throw new InvalidDataException("Permanent failure") };
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => recipe.CreateAsync("team", "alice", new("task", "Never committed")));
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM dbo.Tasks"));
        Assert.IsNull(await _authority.GetAsync(BsyncCallContext.Anonymous with { Scope = "team" }, "task"));
    }

    private sealed class RetryableFailure : Exception;
    private sealed class TestStrategy(DbContext context, Action retried) : ExecutionStrategy(context, 2, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) { if (exception is not RetryableFailure) return false; retried(); return true; }
    }
}
