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

    [TestMethod(DisplayName = "I04 I11: a group dropped unsent because a member was edited while preparing leaves no sent mark; its conflict is a first attempt")]
    public async Task AGroupDroppedUnsentLeavesNoSentMark()
    {
        var server = InMemorySyncServerRef.Create();
        var seen = new List<(string Id, bool MayAlreadyBeApplied)>();
        var handler = new BsyncDelegateConflictHandler<Note>(context =>
        {
            seen.Add((context.Fork.Id, context.MayAlreadyBeApplied));
            return BsyncConflictResolution<Note>.AcceptMaster();
        });
        BsyncEngine<Note>? engine = null;
        var edited = false;
        var a = new TestReplica(server, "a", handler, new BsyncOptions<Note>
        {
            // Shown "e", the check edits it: the group is prepared on the older revision of "e" and is not sent.
            ReadyToPush = async (note, cancellationToken) =>
            {
                if (note.Id == "e" && !edited)
                {
                    edited = true;
                    await engine!.WriteAsync(new Note { Id = "e", Title = "edited while preparing" }, cancellationToken);
                }

                return true;
            },
        });
        engine = a.Engine;
        var b = new TestReplica(server, "b");
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "v1" });
        await b.Engine.SyncAsync();
        await a.Engine.SyncAsync();
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "theirs" });
        await b.Engine.SyncAsync();
        await a.Engine.WriteGroupAsync([new Note { Id = "d", Title = "mine" }, new Note { Id = "e" }]);

        await a.Engine.PushAsync();

        Assert.IsTrue(edited);
        Assert.AreEqual(1, a.Transport.PushLog.SelectMany(p => p.Operations).Count(o => o.DocumentId == "d"));
        Assert.AreSequenceEqual([("d", false)], seen, "The group's first request was taken for a resend: an operation that never left kept its sent mark.");
    }

    [TestMethod(DisplayName = "I04 I11: a push cancelled while it takes back an unsent group still takes it back: no sent mark is left")]
    public async Task ACancelledPushStillTakesBackAnUnsentGroup()
    {
        var server = InMemorySyncServerRef.Create();
        BsyncEngine<Note>? engine = null;
        var edited = false;
        var a = new TestReplica(server, "a", options: new BsyncOptions<Note>
        {
            // Shown "e", the check edits it: the group is prepared on the older revision of "e" and is not sent.
            ReadyToPush = async (note, cancellationToken) =>
            {
                if (note.Id == "e" && !edited)
                {
                    edited = true;
                    await engine!.WriteAsync(new Note { Id = "e", Title = "edited while preparing" }, cancellationToken);
                }

                return true;
            },
        });
        engine = a.Engine;
        await a.Engine.SyncAsync(); // the server's features are known: groups are sent
        await a.Engine.WriteGroupAsync([new Note { Id = "d" }, new Note { Id = "e" }]);
        using var stop = new CancellationTokenSource();
        var prepared = false;
        a.Store.BeforeUpdate = (_, updates, _) =>
        {
            if (prepared)
            {
                stop.Cancel(); // the caller stops right after the prepare commit, before the take-back
            }

            prepared |= edited && updates.Count == 2 && updates.All(static u => u.Pure); // the prepare commit of "d" and "e"
            return Task.CompletedTask;
        };

        try
        {
            await a.Engine.PushAsync(stop.Token);
        }
        catch (OperationCanceledException)
        {
        }

        Assert.IsTrue(prepared && stop.IsCancellationRequested);
        a.Store.BeforeUpdate = null;
        var d = await a.RecordAsync("d");
        Assert.AreEqual((null, (long?)null), (d.Pending, d.SentGeneration), "The cancelled push left the unsent operation marked as sent.");
        Assert.IsEmpty(a.Transport.PushLog);
    }

    [TestMethod(DisplayName = "I04 I10: the members parked with a lost create after a reset were never sent: they keep no operation and no sent mark")]
    public async Task MembersParkedWithAnUncertainCreateCarryNoSentMark()
    {
        var (server, a, _) = await LostCreateDeletedAndPurgedAsync();
        Assert.IsTrue((await a.Engine.PullAsync()).ResetPerformed);
        await a.Engine.WriteGroupAsync([new Note { Id = "lost", Title = "edited" }, new Note { Id = "line" }]);

        await a.Engine.PushAsync();

        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
        var line = await a.RecordAsync("line");
        Assert.AreEqual(BsyncPushErrorCodes.GroupFailed, line.Rejection!.ErrorCode);
        Assert.IsNull(line.Pending, "An operation that never left stayed pending.");
        Assert.IsNull(line.SentGeneration, "A change that never left was marked sent.");
        Assert.IsFalse(a.Transport.PushLog.SelectMany(p => p.Operations).Any(o => o.DocumentId == "line"));

        // Retrying the create releases the member, sent for the first time with it.
        Assert.IsNotNull(await a.Engine.RetryRejectedAsync("lost"));
        Assert.IsTrue((await a.Engine.SyncAsync()).IsComplete);
        Assert.IsFalse(server.Get("line").Deleted);
        Assert.AreEqual("edited", server.Get("lost").Title);
    }

    [TestMethod(DisplayName = "I04 I19: a change refused as too large on its first attempt was never sent: made smaller, its conflict is a first attempt")]
    public async Task ALocalPayloadTooLargeLeavesNoSentMark()
    {
        var server = InMemorySyncServerRef.Create();
        var seen = new List<bool>();
        var handler = new BsyncDelegateConflictHandler<Note>(context =>
        {
            seen.Add(context.MayAlreadyBeApplied);
            return BsyncConflictResolution<Note>.AcceptMaster();
        });
        var a = new TestReplica(server, "a", handler);
        a.Transport.BeforePush = request => request.Operations.Any(o => o.Document.Title.Length > 100)
            ? throw new BsyncTransportException(BsyncErrorCodes.PayloadTooLarge, "The request is too large.", isTransient: false)
            : Task.CompletedTask;
        var b = new TestReplica(server, "b");
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "v1" });
        await b.Engine.SyncAsync();
        await a.Engine.SyncAsync();
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "theirs" });
        await b.Engine.SyncAsync();
        await a.Engine.WriteAsync(new Note { Id = "d", Title = new string('x', 200) });

        Assert.AreEqual(1, (await a.Engine.PushAsync()).Rejected);
        var parked = await a.RecordAsync("d");
        Assert.AreEqual(BsyncPushErrorCodes.PayloadTooLarge, parked.Rejection!.ErrorCode);
        Assert.IsNull(parked.SentGeneration, "A change the server never received was marked sent.");

        await a.Engine.WriteAsync(new Note { Id = "d", Title = "smaller" });
        await a.Engine.PushAsync();

        Assert.AreSequenceEqual([false], seen);
    }

    [TestMethod(DisplayName = "I04 I10: a restore after an expiry reset does not erase it: a create sent before the expiry is parked, not resent")]
    public async Task ARestoreAfterAnExpiryKeepsTheEarlierGeneration()
    {
        var (server, a, _) = await LostCreateDeletedAndPurgedAsync();
        Assert.IsTrue((await a.Engine.PullAsync()).ResetPerformed); // expired: the create is not pushed in this generation yet
        server.Restore(server.Server.CreateBackup());
        Assert.IsTrue((await a.Engine.PullAsync()).ResetPerformed); // epoch

        await a.Engine.SyncAsync();

        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Id == "lost" && !n.Deleted), "The restore erased the expiry: the create came back after its deletion was purged.");
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
    }

    [TestMethod(DisplayName = "I04 I10: a create parked with outcome-unknown stays parked across a restore, also after a later edit")]
    public async Task AParkedUncertainCreateStaysParkedAcrossARestore()
    {
        var (server, a, _) = await LostCreateDeletedAndPurgedAsync();
        await a.Engine.SyncAsync();
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
        server.Restore(server.Server.CreateBackup());
        Assert.IsTrue((await a.Engine.PullAsync()).ResetPerformed);

        await a.Engine.WriteAsync(new Note { Id = "lost", Title = "edited" });
        await a.Engine.SyncAsync();

        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Id == "lost" && !n.Deleted), "The edit un-parked the create after the restore carried its mark.");
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
    }

    [TestMethod(DisplayName = "I04 I10: a create parked in the generation a restore ends stays parked: the restore does not carry its mark, also after a later edit")]
    public async Task ACreateParkedByTheHorizonStaysParkedAcrossARestore()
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
        await a.Engine.PullAsync();
        server.Server.PurgeTombstones(server.Server.HighestVersion);
        server.Server.PurgeReceipts(server.Server.HighestVersion);
        Assert.IsFalse((await a.Engine.SyncAsync()).ResetPerformed);
        var parked = await a.RecordAsync("lost");
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, parked.Rejection!.ErrorCode); // in the generation the restore ends
        server.Restore(server.Server.CreateBackup());
        Assert.IsTrue((await a.Engine.PullAsync()).ResetPerformed);

        await a.Engine.WriteAsync(new Note { Id = "lost", Title = "edited" });
        await a.Engine.SyncAsync();

        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Id == "lost" && !n.Deleted), "The restore un-parked the create: it came back after its deletion was purged.");
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
    }

    /// <summary>A lost create whose deletion was pulled and then purged: parked by the horizon rule in the current generation.</summary>
    private static async Task<(InMemorySyncServerRef Server, TestReplica A)> CreateParkedByTheHorizonAsync()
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
        await a.Engine.PullAsync();
        server.Server.PurgeTombstones(server.Server.HighestVersion);
        server.Server.PurgeReceipts(server.Server.HighestVersion);
        Assert.IsFalse((await a.Engine.SyncAsync()).ResetPerformed);
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection!.ErrorCode);
        return (server, a);
    }

    [TestMethod(DisplayName = "I04 I10: a create parked by the horizon and edited before a restore stays parked: it is not resent and the purged deletion holds")]
    public async Task AParkedCreateEditedBeforeARestoreStaysParked()
    {
        var (server, a) = await CreateParkedByTheHorizonAsync();
        var edit = await a.Engine.WriteAsync(new Note { Id = "lost", Title = "edited" }); // before the restore, no push between
        var edited = await a.RecordAsync("lost");
        Assert.AreEqual((BsyncPushErrorCodes.OutcomeUnknown, edit.LocalRevision), (edited.Rejection?.ErrorCode, edited.Rejection?.Revision), "The edit released the parked create.");
        server.Restore(server.Server.CreateBackup());
        Assert.IsTrue((await a.Engine.PullAsync()).ResetPerformed);

        await a.Engine.SyncAsync();

        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Id == "lost" && !n.Deleted), "The edited create was resent after the restore: the purged deletion was undone.");
        var parked = await a.RecordAsync("lost");
        Assert.AreEqual(("edited", true, BsyncPushErrorCodes.OutcomeUnknown), (parked.Current.Title, parked.IsDirty, parked.Rejection?.ErrorCode));
        Assert.AreSequenceEqual(["lost"], (await a.Engine.GetRejectedAsync()).Select(r => r.Current.Id));

        // Retrying is the decision to create it again.
        Assert.IsNotNull(await a.Engine.RetryRejectedAsync("lost"));
        await a.Engine.SyncAsync();
        Assert.AreEqual("edited", server.Get("lost").Title);
    }

    [TestMethod(DisplayName = "I04 I10: an edit or a deletion of a parked create is stored and listed, but only a retry or a revert releases it")]
    public async Task EditsAndDeletesKeepAParkedCreateParked()
    {
        var (server, a) = await CreateParkedByTheHorizonAsync();
        var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(a.Store, "a")),
            CreateTransport = _ => new ServerRefTransport(server),
            StartReplication = false,
        });
        await using var _ = session;
        IBsyncCollection<Note> notes = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("alice"));

        var saved = await notes.SaveAsync(new Note { Id = "lost", Title = "edited" });
        Assert.AreEqual(BsyncConfirmation.SavedLocally, saved.Confirmation);
        Assert.AreEqual("edited", (await notes.GetAsync("lost"))!.Title);
        Assert.AreEqual(new BsyncItemStatus(BsyncItemState.Rejected, BsyncPushErrorCodes.OutcomeUnknown), await notes.GetItemStatusAsync("lost"));
        Assert.AreEqual((BsyncIssueKind.Rejected, BsyncPushErrorCodes.OutcomeUnknown), (await notes.GetIssuesAsync()).Items.Single() is var issue ? (issue.Kind, issue.ErrorCode) : default);
        Assert.AreEqual(BsyncConfirmation.SavedLocally, (await notes.DeleteAsync("lost")).Confirmation);
        Assert.AreEqual(BsyncPushErrorCodes.OutcomeUnknown, (await a.RecordAsync("lost")).Rejection?.ErrorCode, "The deletion released the parked create.");

        await a.Engine.SyncAsync();

        Assert.IsFalse(a.Transport.PushLog.SelectMany(p => p.Operations).Any(o => o.DocumentId == "lost" && o.Document.Title == "edited"));
        Assert.IsTrue(await notes.RevertAsync("lost"));
        Assert.IsNull(await notes.GetItemStatusAsync("lost") is { State: BsyncItemState.Rejected } ? "parked" : null);
    }

    [TestMethod(DisplayName = "I04 I10: a lost create whose live state the replica pulled is resent after the horizon passes it: the server answers with the document")]
    public async Task ALostCreateWithALiveObservedStateIsResentNotParked()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        await a.Engine.WriteAsync(new Note { Id = "n", Title = "mine" });
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.PushAsync());
        await b.Engine.SyncAsync();
        await b.Engine.WriteAsync(new Note { Id = "n", Title = "theirs" });
        await b.Engine.SyncAsync();
        await a.Engine.PullAsync();
        Assert.IsFalse((await a.RecordAsync("n")).Observed!.Deleted);
        server.Server.PurgeTombstones(server.Server.HighestVersion);
        server.Server.PurgeReceipts(server.Server.HighestVersion);

        var result = await a.Engine.SyncAsync();

        Assert.IsFalse(result.ResetPerformed);
        var record = await a.RecordAsync("n");
        Assert.IsNull(record.Rejection, "Parked although the server state it saw is live: nothing deleted can come back.");
        Assert.AreEqual(1, result.Conflicts);
        Assert.AreEqual("theirs", record.Conflict!.Server.Title);
        Assert.AreEqual("theirs", server.Get("n").Title);
    }
}
