using Bit.Bsync.Samples.Tasks;
using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

[TestClass]
public sealed class ProjectionOutboxTests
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
    private async Task Write(string id, string title, bool commit = true, bool deleted = false)
    {
        await using var connection = await _database.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        await _authority.AcquirePublicationLockAsync("team", transaction);
        await using var command = new SqlCommand("""
            UPDATE dbo.Tasks SET Title=@title,Revision=Revision+1,Deleted=@deleted WHERE Tenant='team' AND Id=@id;
            IF @@ROWCOUNT=0 INSERT dbo.Tasks(Tenant,Id,Title,Slug,Done,Deleted,Revision) VALUES('team',@id,@title,@title,0,@deleted,1);
            """, connection, transaction);
        command.Parameters.AddWithValue("@id", id); command.Parameters.AddWithValue("@title", title); command.Parameters.AddWithValue("@deleted", deleted);
        await command.ExecuteNonQueryAsync();
        await TaskProjectionOutbox.RequestAsync(connection, transaction, "team", id);
        if (commit) await transaction.CommitAsync(); else await transaction.RollbackAsync();
    }
    [TestMethod]
    public async Task CommandAndOutboxKeysSupportTheirDeclaredFullLengths()
    {
        await using var connection = await _database.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        var tenant = new string('t', 256); var id = new string('i', 256);
        await _authority.AcquirePublicationLockAsync(tenant, transaction);
        await TaskProjectionOutbox.RequestAsync(connection, transaction, tenant, id);
        await using var ledger = new SqlCommand("INSERT dbo.IntentExecutions(Tenant,CommandId,RequestHash,ResultExpiresAt) VALUES(@tenant,@id,@hash,SYSUTCDATETIME())", connection, transaction);
        ledger.Parameters.AddWithValue("@tenant", tenant); ledger.Parameters.AddWithValue("@id", id); ledger.Parameters.AddWithValue("@hash", new string('0', 64));
        Assert.AreEqual(1, await ledger.ExecuteNonQueryAsync());
        await transaction.CommitAsync();
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.IntentExecutions"));
    }

    [TestMethod]
    public async Task CoalescingPreservesOldestUnpublishedRequestAge()
    {
        await Write("task", "old");
        await _database.ExecuteAsync("UPDATE dbo.TaskProjectionOutbox SET RequestedAt='2020-01-01T00:00:00'");
        await Write("task", "latest");
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox WHERE RequestedAt='2020-01-01T00:00:00'"));
        Assert.AreEqual(1, await new TaskProjectionOutbox(_database.ConnectionString, _authority).DrainAsync());
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
    }

    [TestMethod]
    public async Task RollbackCoalescingRestartAndDeletionHaveExplicitEventualPublication()
    {
        await Write("rollback", "never", commit: false);
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.Tasks"));
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
        await Write("task", "old"); await Write("task", "latest");
        var caller = BsyncCallContext.Anonymous with { Scope = "team" };
        Assert.IsNull(await _authority.GetAsync(caller, "task"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
        var dispatcher = new TaskProjectionOutbox(_database.ConnectionString, _authority);
        Assert.AreEqual(1, await dispatcher.DrainAsync());
        Assert.AreEqual("latest", (await _authority.GetAsync(caller, "task"))!.Document.Title);
        Assert.AreEqual(0, await new TaskProjectionOutbox(_database.ConnectionString, _authority).DrainAsync());
        await Write("task", "latest", deleted: true);
        Assert.AreEqual(1, await dispatcher.DrainAsync());
        Assert.IsTrue((await _authority.GetAsync(caller, "task"))!.Document.Deleted);
    }
    [TestMethod]
    public async Task PoisonProjectionIsRetainedWhileIndependentWorkProgresses()
    {
        await Write("", "invalid document identity"); await Write("healthy", "valid");
        var dispatcher = new TaskProjectionOutbox(_database.ConnectionString, _authority);
        Assert.AreEqual(1, await dispatcher.DrainAsync());
        Assert.IsNotNull(await _authority.GetAsync(BsyncCallContext.Anonymous with { Scope = "team" }, "healthy"));
        for (var i = 0; i < 4; i++)
        {
            await _database.ExecuteAsync("UPDATE dbo.TaskProjectionOutbox SET RetryAt=NULL");
            Assert.AreEqual(0, await dispatcher.DrainAsync());
        }
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox WHERE Poisoned=1 AND Attempts=5"));
    }

    [TestMethod]
    public async Task BoundedFullReconciliationRepairsMissingChangedAndDeletedProjectionsAtomically()
    {
        await Write("one", "old"); await Write("removed", "old");
        await new TaskProjectionOutbox(_database.ConnectionString, _authority).DrainAsync();
        await Write("one", "latest"); await Write("new", "new"); await Write("removed", "old", deleted: true);
        var repair = new TaskProjectionReconciler(_database.ConnectionString, _authority);
        var caller = BsyncCallContext.Anonymous with { Scope = "team" };
        // The bounded read must refuse a partial snapshot rather than tombstoning the unseen tail.
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => repair.ReconcileAsync("team", maximumTasks: 1));
        Assert.AreEqual("old", (await _authority.GetAsync(caller, "one"))!.Document.Title);
        Assert.IsFalse((await _authority.GetAsync(caller, "removed"))!.Document.Deleted);
        Assert.AreEqual(3, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
        var result = await repair.ReconcileAsync("team");
        Assert.AreEqual(2, result.Written);
        Assert.AreEqual(1, result.Deleted);
        Assert.AreEqual("latest", (await _authority.GetAsync(caller, "one"))!.Document.Title);
        Assert.IsNotNull(await _authority.GetAsync(caller, "new"));
        Assert.IsTrue((await _authority.GetAsync(caller, "removed"))!.Document.Deleted);
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
        Assert.AreEqual(0, (await repair.ReconcileAsync("team")).Written);
    }

    [TestMethod]
    public async Task ReconciliationWaitsForDomainWriterAndCapturesItsCommittedAttachments()
    {
        await Write("task", "old");
        await new TaskProjectionOutbox(_database.ConnectionString, _authority).DrainAsync();
        await using var connection = await _database.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        await _authority.AcquirePublicationLockAsync("team", transaction);
        await using var change = new SqlCommand("""
            UPDATE dbo.Tasks SET Title=N'concurrent' WHERE Tenant=N'team' AND Id=N'task';
            INSERT dbo.TaskAttachments(Tenant,TaskId,AttachmentId,Sha256,Size,ContentType,FileName)
                VALUES(N'team',N'task',N'file',REPLICATE('a',64),1,N'text/plain',N'page.txt');
            """, connection, transaction);
        await change.ExecuteNonQueryAsync();
        await TaskProjectionOutbox.RequestAsync(connection, transaction, "team", "task");
        var rebuilding = new TaskProjectionReconciler(_database.SecondProcessConnectionString, _authority).ReconcileAsync("team");
        Assert.IsFalse(rebuilding.IsCompleted);
        await transaction.CommitAsync();
        await rebuilding.WaitAsync(TimeSpan.FromSeconds(10));
        var task = (await _authority.GetAsync(BsyncCallContext.Anonymous with { Scope = "team" }, "task"))!.Document;
        Assert.AreEqual("concurrent", task.Title);
        Assert.AreEqual("file", Assert.ContainsSingle(task.Attachments).Id);
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
    }

    [TestMethod]
    public async Task FailureAfterFirstProjectionRollsBackWholeRepairAndCanRestart()
    {
        await Write("a", "first"); await Write("zfail", "last");
        await _database.ExecuteAsync("""
            CREATE TRIGGER bsync.FailRepair ON bsync.documents AFTER INSERT,UPDATE AS
            BEGIN
                IF EXISTS(SELECT 1 FROM inserted WHERE id_key=0x007a006600610069006c)
                    THROW 51000,'Injected repair failure',1;
            END
            """);
        var repair = new TaskProjectionReconciler(_database.ConnectionString, _authority);
        await Assert.ThrowsExactlyAsync<SqlException>(() => repair.ReconcileAsync("team"));
        var caller = BsyncCallContext.Anonymous with { Scope = "team" };
        Assert.IsNull(await _authority.GetAsync(caller, "a"));
        Assert.IsNull(await _authority.GetAsync(caller, "zfail"));
        Assert.AreEqual(2, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
        await _database.ExecuteAsync("DROP TRIGGER bsync.FailRepair");
        Assert.AreEqual(2, (await repair.ReconcileAsync("team")).Written);
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.TaskProjectionOutbox"));
    }
}
