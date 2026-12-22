using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// I04 I10: a change whose answer was lost may already be applied. The replica remembers that it was sent
/// (<see cref="BsyncRecord{TDocument}.SentGeneration"/>), and does not resend a create once the server's history may have moved
/// past it: the server could not tell the resend from a new document.
/// </summary>
[TestClass]
public sealed class UncertainCreateTests
{
    /// <summary>
    /// The owner's review probe at 7a1abb26 (line 44): a create applied with its answer lost, then deleted by another device,
    /// then the tombstone and the receipt purged. Returns the replica holding the lost create and its server.
    /// </summary>
    private static async Task<(InMemorySyncServerRef Server, TestReplica A, TestReplica B)> LostCreateDeletedAndPurgedAsync()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        await b.Engine.WriteAsync(new Note { Id = "seed" });
        await b.Engine.SyncAsync(); // a nonzero feed position
        await a.Engine.WriteAsync(new Note { Id = "lost" });
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.SyncAsync());
        await b.Engine.SyncAsync();
        await b.Engine.DeleteAsync("lost");
        await b.Engine.SyncAsync();
        var head = server.Server.HighestVersion;
        Assert.AreEqual(1, server.Server.PurgeTombstones(head));
        Assert.IsGreaterThan(0, server.Server.PurgeReceipts(head));
        return (server, a, b);
    }

    [TestMethod(DisplayName = "I04 I10: a lost create retried after an expiry is parked for a decision, not resent over a purged delete")]
    public async Task RetryingALostCreateAfterRetentionMustNotResurrectADelete()
    {
        var (server, a, _) = await LostCreateDeletedAndPurgedAsync();

        var result = await a.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Id == "lost" && !n.Deleted),
            "An old create committed a second time after the delete and receipt expired.");
        Assert.AreEqual(1, result.Rejected);
        var record = await a.RecordAsync("lost");
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, record.Rejection!.ErrorCode);
        Assert.IsNull(record.Pending);
        Assert.IsTrue(record.IsDirty);
        Assert.AreEqual(1, (await a.Engine.GetRejectedAsync()).Count);

        // Nothing goes out until a decision.
        var pushes = a.Transport.PushLog.Count;
        Assert.IsTrue((await a.Engine.SyncAsync()).IsComplete);
        Assert.AreEqual(pushes, a.Transport.PushLog.Count);

        // A later edit is no decision: it is parked the same way.
        await a.Engine.WriteAsync(new Note { Id = "lost", Title = "edited" });
        await a.Engine.SyncAsync();
        Assert.AreEqual(pushes, a.Transport.PushLog.Count);
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
    }

    [TestMethod(DisplayName = "I04 I10: retrying a create parked with outcome-unknown creates the document again; reverting discards it")]
    public async Task AParkedUncertainCreateWaitsForAnExplicitDecision()
    {
        var (server, a, _) = await LostCreateDeletedAndPurgedAsync();
        await a.Engine.SyncAsync();

        Assert.IsNotNull(await a.Engine.RetryRejectedAsync("lost"));
        Assert.IsTrue((await a.Engine.SyncAsync()).IsComplete);
        Assert.IsFalse(server.Get("lost").Deleted, "The deliberate re-create was not sent.");
        var record = await a.RecordAsync("lost");
        Assert.IsFalse(record.IsDirty);
        Assert.IsNull(record.SentGeneration);

        var (server2, other, _) = await LostCreateDeletedAndPurgedAsync();
        await other.Engine.SyncAsync();
        Assert.IsTrue(await other.Engine.RevertAsync("lost"));
        Assert.IsTrue((await other.Engine.SyncAsync()).IsComplete);
        Assert.IsFalse(server2.Server.Snapshot().Any(n => n.Id == "lost"));
        Assert.IsFalse((await other.Engine.QueryAsync()).Any(n => n.Id == "lost"), "A create the server never confirmed was shown after its revert.");
    }

    [TestMethod(DisplayName = "I04 I10: a push alone pulls first before it resends a lost create, and parks it after an expiry")]
    public async Task PushAloneLearnsTheResetBeforeResendingALostCreate()
    {
        var (server, a, _) = await LostCreateDeletedAndPurgedAsync();

        var result = await a.Engine.PushAsync();

        Assert.IsTrue(result.ResetPerformed, "The push resent the create without asking the server where its history is.");
        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Id == "lost" && !n.Deleted));
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
    }

    [TestMethod(DisplayName = "I04 I10: a lost create whose deletion the replica pulled is parked once the retention horizon passes that deletion")]
    public async Task ALostCreateWhoseObservedDeletionWasPurgedIsParked()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        await a.Engine.WriteAsync(new Note { Id = "lost" });
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.PushAsync());
        await b.Engine.SyncAsync();
        await b.Engine.DeleteAsync("lost");
        await b.Engine.SyncAsync();
        await a.Engine.PullAsync(); // the checkpoint moves past the deletion: no reset will tell
        Assert.AreEqual(server.Server.HighestVersion, (await a.RecordAsync("lost")).ObservedVersion);
        server.Server.PurgeTombstones(server.Server.HighestVersion);
        server.Server.PurgeReceipts(server.Server.HighestVersion);

        var result = await a.Engine.SyncAsync();

        Assert.IsFalse(result.ResetPerformed);
        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Id == "lost" && !n.Deleted), "The create came back after its deletion was purged.");
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
    }

    [TestMethod(DisplayName = "I04 I10: an edit after base-expired recreates the document, even when the expired update was sent before the reset")]
    public async Task AnEditAfterBaseExpiredIsADeliberateCreate()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "v1" });
        await b.Engine.SyncAsync();
        await a.Engine.SyncAsync();
        await a.Engine.WriteAsync(new Note { Id = "d", Title = "mine" });
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.PushAsync());
        await b.Engine.SyncAsync();
        await b.Engine.DeleteAsync("d");
        await b.Engine.SyncAsync();
        server.Server.PurgeTombstones(server.Server.HighestVersion);
        server.Server.PurgeReceipts(server.Server.HighestVersion);
        Assert.IsTrue((await a.Engine.SyncAsync()).ResetPerformed);
        Assert.AreEqual(BsyncPushErrorCodes.BaseExpired, (await a.RecordAsync("d")).Rejection!.ErrorCode);

        await a.Engine.WriteAsync(new Note { Id = "d", Title = "again" });
        Assert.IsTrue((await a.Engine.SyncAsync()).IsComplete);

        Assert.AreEqual("again", server.Get("d").Title);
        Assert.IsFalse((await a.RecordAsync("d")).IsDirty);
    }

    [TestMethod(DisplayName = "I04: a lost create resent before the server's history moves on is replayed as usual")]
    public async Task ALostCreateIsReplayedWhileTheServerKeepsItsReceipt()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        await a.Engine.WriteAsync(new Note { Id = "n", Title = "once" });
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.PushAsync());
        Assert.IsNotNull((await a.RecordAsync("n")).SentGeneration);

        Assert.IsTrue((await a.Engine.PushAsync()).IsComplete);

        var record = await a.RecordAsync("n");
        Assert.IsFalse(record.IsDirty);
        Assert.IsNull(record.SentGeneration);
        Assert.AreEqual(1, record.ConfirmedRevision);
        Assert.AreEqual(1, server.Server.Snapshot().Count(n => n.Id == "n"));
    }

    [TestMethod(DisplayName = "I04 I11: the mark that a change was sent survives a replaced operation; its conflict is told it may be applied")]
    public async Task MayAlreadyBeAppliedSurvivesAReplacedOperation()
    {
        var server = InMemorySyncServerRef.Create();
        var seen = new List<(string Id, bool MayAlreadyBeApplied)>();
        var handler = new BsyncDelegateConflictHandler<Note>(context =>
        {
            seen.Add((context.Fork.Id, context.MayAlreadyBeApplied));
            return BsyncConflictResolution<Note>.Defer();
        });
        var a = new TestReplica(server, "a", handler);
        var b = new TestReplica(server, "b");
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "v1" });
        await b.Engine.SyncAsync();
        await a.Engine.SyncAsync();

        // An edit in a group is applied, its answer lost; another device edits after it.
        await a.Engine.WriteGroupAsync([new Note { Id = "d", Title = "mine" }, new Note { Id = "e", Title = "with it" }]);
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.PushAsync());
        await b.Engine.SyncAsync();
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "theirs" });
        await b.Engine.SyncAsync();
        var sent = (await a.RecordAsync("d")).Pending!.OperationId;

        // A new group with e merges the groups: d's operation is replaced by a new one, under a new id.
        await a.Engine.WriteGroupAsync([new Note { Id = "e", Title = "edited" }, new Note { Id = "f" }]);
        await a.Engine.SyncAsync();

        Assert.AreSequenceEqual([sent], a.Transport.PushLog.SelectMany(p => p.Operations).Where(o => o.DocumentId == "d").Select(o => o.OperationId).Distinct().Take(1));
        Assert.AreEqual(2, a.Transport.PushLog.SelectMany(p => p.Operations).Where(o => o.DocumentId == "d").Select(o => o.OperationId).Distinct().Count());
        Assert.Contains(("d", true), seen, "The replacement's conflict was not told the change may be applied.");
    }

    [TestMethod(DisplayName = "I04 I11: a first attempt's conflict is not told the change may be applied")]
    public async Task AFirstAttemptIsNotMarkedMayAlreadyBeApplied()
    {
        var server = InMemorySyncServerRef.Create();
        var seen = new List<bool>();
        var handler = new BsyncDelegateConflictHandler<Note>(context =>
        {
            seen.Add(context.MayAlreadyBeApplied);
            return BsyncConflictResolution<Note>.AcceptMaster();
        });
        var a = new TestReplica(server, "a", handler);
        var b = new TestReplica(server, "b");
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "v1" });
        await b.Engine.SyncAsync();
        await a.Engine.SyncAsync();
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "theirs" });
        await b.Engine.SyncAsync();
        await a.Engine.WriteAsync(new Note { Id = "d", Title = "mine" });

        await a.Engine.PushAsync();

        Assert.AreSequenceEqual([false], seen);
        Assert.IsNull((await a.RecordAsync("d")).SentGeneration);
    }
}
