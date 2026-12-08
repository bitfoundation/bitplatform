using System.Security.Claims;
using System.Text.Json;
using Bit.Bsync.Samples.Tasks;
using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

[TestClass]
public sealed class IntentLedgerTests
{
    private SqlServerDatabase _database = null!;
    private BsyncSqlServerSyncAuthority<TaskDocument> _tasks = null!;
    [TestInitialize]
    public async Task InitializeAsync()
    {
        _database = await SqlServerDatabase.CreateAsync();
        await TasksDb.EnsureTablesAsync(_database.ConnectionString);
        _tasks = await BsyncSqlServerSyncAuthority<TaskDocument>.CreateAsync(new()
        {
            ConnectionString = _database.ConnectionString,
            Collection = "tasks",
            DocumentType = TasksJson.Default.TaskDocument,
        });
        await _database.ExecuteAsync("INSERT dbo.Tasks(Tenant,Id,Title,Slug,Done,Deleted,Revision) VALUES('team','task','title','title',0,0,1)");
    }
    [TestCleanup]
    public async Task DisposeAsync() { await _tasks.DisposeAsync(); await _database.DisposeAsync(); }
    private async Task<BsyncWriteDecision<TaskIntent>> Execute(TaskIntent request, bool commit = true, string actor = "alice")
    {
        var copy = JsonSerializer.Deserialize(JsonSerializer.Serialize(request, TasksJson.Default.TaskIntent), TasksJson.Default.TaskIntent)!;
        await using var connection = await _database.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        var caller = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor)], "test")), "team");
        // New transport operation and absent result document simulate independent receipt/result retention.
        var context = new BsyncWriteContext<TaskIntent>(caller, new(Guid.NewGuid().ToString("N"), request.Id, null, copy), null, connection, transaction);
        var decision = await new IntentWriteHandler(_tasks).HandleAsync(context, default);
        if (commit && decision.Kind == BsyncWriteDecisionKind.Accept) await transaction.CommitAsync(); else await transaction.RollbackAsync();
        return decision;
    }

    [TestMethod]
    public async Task NewTransportOperationReplaysCommandResultAndExpiredResultNeverReexecutes()
    {
        var request = new TaskIntent { Id = "command", Kind = IntentKinds.Complete, TaskId = "task", TaskRevision = 1, State = IntentStates.Executed, ExecutedBy = "forged" };
        var first = await Execute(request);
        Assert.AreEqual("alice", first.Document!.ExecutedBy);
        var replay = await Execute(request);
        Assert.AreEqual(IntentStates.Executed, replay.Document!.State);
        Assert.AreEqual(2, await _database.ScalarAsync("SELECT Revision FROM dbo.Tasks WHERE Id='task'"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.IntentExecutions"));
        Assert.AreEqual(IntentCodes.Immutable, (await Execute(request, actor: "other")).ErrorCode);
        await _database.ExecuteAsync("UPDATE dbo.IntentExecutions SET Result=NULL,ResultExpiresAt='2000-01-01'");
        Assert.AreEqual(IntentCodes.ResultExpired, (await Execute(request)).ErrorCode);
        Assert.AreEqual(2, await _database.ScalarAsync("SELECT Revision FROM dbo.Tasks WHERE Id='task'"));
    }

    [TestMethod]
    public async Task UnsupportedOrOversizedRequestsNeverExecuteAndBusinessRefusalsRemainDistinct()
    {
        var request = new TaskIntent { Id = "invalid", Kind = IntentKinds.Rename, TaskId = "task", Title = new string('x', 65536) };
        Assert.AreEqual(IntentCodes.InvalidRequest, (await Execute(request)).ErrorCode);
        request.RequestSchema = 2;
        Assert.AreEqual(IntentCodes.UnsupportedSchema, (await Execute(request)).ErrorCode);
        request.RequestSchema = 1; request.Title = "valid"; request.TaskRevision = 99;
        var refusal = await Execute(request);
        Assert.AreEqual(BsyncWriteDecisionKind.Accept, refusal.Kind);
        Assert.AreEqual(IntentStates.Rejected, refusal.Document!.State);
        Assert.AreEqual(IntentCodes.TargetChanged, refusal.Document.Code);
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT Revision FROM dbo.Tasks WHERE Id='task'"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.IntentExecutions"));
    }

    [TestMethod]
    public async Task RollbackHasNeitherEffectNorLedgerAndConcurrentRetriesApplyOnce()
    {
        var request = new TaskIntent { Id = "command", Kind = IntentKinds.Rename, TaskId = "task", Title = "changed" };
        await Execute(request, commit: false);
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.IntentExecutions"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT Revision FROM dbo.Tasks WHERE Id='task'"));
        var decisions = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Execute(request)));
        AssertEx.All(decisions, d => Assert.AreEqual(IntentStates.Executed, d.Document!.State));
        Assert.AreEqual(2, await _database.ScalarAsync("SELECT Revision FROM dbo.Tasks WHERE Id='task'"));
        request.Title = "mutation";
        Assert.AreEqual(IntentCodes.Immutable, (await Execute(request)).ErrorCode);
    }
}
