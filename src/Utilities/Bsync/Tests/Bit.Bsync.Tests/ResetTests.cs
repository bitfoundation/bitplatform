using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// T33/T35 I10 I14: the authority is restored from a backup (new epoch, lost history). Replicas must reset,
/// resnapshot, keep pending edits and mark records the new history does not contain as missing.
/// </summary>
[TestClass]
public sealed class ResetTests
{
    [TestMethod(DisplayName = "Protocol 6.1: an in-memory restore needs an explicit version floor, since a new epoch does not make a reused version harmless")]
    public async Task RestoreNeedsAVersionFloor()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "kept" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        var options = NoteJson.ServerOptions();

        var refused = Assert.ThrowsExactly<ArgumentException>(() => new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            RestoreFrom = backup,
        }));
        Assert.Contains("VersionFloor", refused.Message, StringComparison.Ordinal);

        // An explicit floor is the operator's statement about the lost history; the backup's sequence is the least one used.
        var restored = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            RestoreFrom = backup,
            VersionFloor = 0,
        });
        Assert.AreEqual(backup.Sequence, restored.HighestVersion);
        Assert.AreEqual(0, new BsyncInMemorySyncServer<Note>(options).HighestVersion); // without a restore no floor is needed
    }

    [TestMethod(DisplayName = "Protocol 6.1: a new epoch alone does not make a reused version harmless: a change based on a lost version overwrites another state")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReusedVersionLosesAnUpdate(bool floorAboveLostHistory)
    {
        var options = NoteJson.ServerOptions();
        var caller = new BsyncCallContext(new(), "default");
        var original = new BsyncInMemorySyncServer<Note>(options);
        await original.PushAsync(caller, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", Title = "kept" })]));
        var backup = original.CreateBackup();
        await original.PushAsync(caller, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o2", "n1", 1, new Note { Id = "n1", Title = "lost" })]));
        var restored = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            RestoreFrom = backup,
            VersionFloor = floorAboveLostHistory ? original.HighestVersion : backup.Sequence,
        });

        // Another device edits the restored state; then a replica uploads a change it made on the lost version 2, keeping
        // that base across its epoch reset (protocol 6: a pending change keeps its base).
        await restored.PushAsync(caller, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o3", "n1", 1, new Note { Id = "n1", Title = "other" })]));
        var late = await restored.PushAsync(caller, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o4", "n1", 2, new Note { Id = "n1", Title = "pending" })]));

        Assert.AreNotEqual(original.Epoch, restored.Epoch);
        Assert.AreEqual(floorAboveLostHistory ? BsyncPushOutcomeKind.Conflict : BsyncPushOutcomeKind.Accepted, late.Outcomes.Single().Kind);
        Assert.AreEqual(floorAboveLostHistory ? "other" : "pending", restored.Snapshot().Single().Title); // without the floor "other" is lost silently
    }

    [TestMethod(DisplayName = "T35 I14: after a restore a clean replica adopts the restored (older) state")]
    public async Task CleanReplicaAdoptsRestoredState()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "kept" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "lost" });
        await a.Engine.SyncAsync();

        server.Restore(backup);
        var result = await a.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.IsTrue(result.IsComplete);
        var record = await a.RecordAsync("n1");
        Assert.AreEqual("kept", record.Current.Title);
        Assert.IsFalse(record.IsDirty);
        Assert.AreEqual(1, record.Generation);
        Assert.AreEqual(1, (await a.Store.GetCursorAsync()).Generation);
        Assert.IsFalse((await a.Store.GetCursorAsync()).Resnapshot);
    }

    [TestMethod(DisplayName = "T33 I10 I14: clean records missing from the restored history are marked, hidden and not deleted on the server")]
    public async Task MissingRecordsAreMarked()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        await a.Engine.WriteAsync(new Note { Id = "old" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        await a.Engine.WriteAsync(new Note { Id = "created-after-backup" });
        await a.Engine.SyncAsync();

        server.Restore(backup);
        var result = await a.Engine.SyncAsync();

        Assert.AreEqual(1, result.MissingAfterReset);
        Assert.AreSequenceEqual(["old"], (await a.Engine.QueryAsync(includeDeleted: true)).Select(n => n.Id));
        var missing = await a.RecordAsync("created-after-backup");
        Assert.IsTrue(missing.MissingAfterReset);
        Assert.IsFalse(missing.IsDirty);
        Assert.AreEqual(0, result.Pushed); // not resurrected on the server
        Assert.IsNull(server.Server.GetVersion("created-after-backup"));
    }

    [TestMethod(DisplayName = "P12: the resnapshot sweep continues after each batch and ends with one pass from the start")]
    public async Task SweepContinuesAfterEachBatch()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a", options: new BsyncOptions<Note> { PullBatchSize = 2 });
        await a.Engine.WriteAsync(new Note { Id = "kept" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        foreach (var id in new[] { "n1", "n2", "n3", "n4", "n5" })
        {
            await a.Engine.WriteAsync(new Note { Id = id });
        }

        await a.Engine.SyncForAsync(TimeSpan.FromSeconds(30));
        server.Restore(backup);
        a.Store.StaleRequests.Clear();

        var result = await a.Engine.SyncForAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(5, result.MissingAfterReset);
        Assert.AreSequenceEqual([null, "n2", "n4", "n5", null], a.Store.StaleRequests);
        Assert.AreSequenceEqual(["kept"], (await a.Engine.QueryAsync(includeDeleted: true)).Select(n => n.Id));
    }

    [TestMethod(DisplayName = "I10 I14: an unknown reset reason is handled like an epoch reset: records are hidden, never removed")]
    public async Task UnknownReasonHides()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a", transport: inner => new FutureReasonTransport(inner));
        await a.Engine.WriteAsync(new Note { Id = "old" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        await a.Engine.WriteAsync(new Note { Id = "created-after-backup" });
        await a.Engine.SyncAsync();

        server.Restore(backup);
        var result = await a.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreEqual((1, 0), (result.MissingAfterReset, result.PurgedAfterReset));
        Assert.IsTrue((await a.RecordAsync("created-after-backup")).MissingAfterReset);
    }

    /// <summary>Rewrites every reset reason to one this client does not know.</summary>
    private sealed class FutureReasonTransport(IBsyncTransport<Note> inner) : IBsyncTransport<Note>
    {
        public async Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                return await inner.PullAsync(request, cancellationToken);
            }
            catch (BsyncResetRequiredException error)
            {
                throw new BsyncResetRequiredException(error.Message, "some-future-reason");
            }
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            inner.PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) =>
            inner.StreamAsync(since, cancellationToken);
    }

    [TestMethod(DisplayName = "T35 I14: reverting a pending edit after a restore returns to the restored state, never to the lost base")]
    public async Task RevertAfterRestoreDoesNotBringBackLostState()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "kept" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "lost" });
        await a.Engine.WriteAsync(new Note { Id = "gone", Title = "lost" });
        await a.Engine.SyncAsync();
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "local" });
        await a.Engine.WriteAsync(new Note { Id = "gone", Title = "local" });

        server.Restore(backup);
        var pulled = await a.Engine.PullAsync();
        Assert.IsTrue(pulled.ResetPerformed);
        Assert.AreEqual(("local", "local"), ((await a.RecordAsync("n1")).Current.Title, (await a.RecordAsync("gone")).Current.Title));

        Assert.IsTrue(await a.Engine.RevertAsync("n1"));
        Assert.IsTrue(await a.Engine.RevertAsync("gone"));

        // n1: the restored state, although its version is lower than that of the lost base.
        var n1 = await a.RecordAsync("n1");
        Assert.AreEqual(("kept", false, false), (n1.Current.Title, n1.IsDirty, n1.MissingAfterReset));
        Assert.AreEqual(server.Server.GetVersion("n1"), n1.BaseVersion);

        // gone: the restored history does not have it, so nothing is shown.
        var gone = await a.RecordAsync("gone");
        Assert.AreEqual((false, true), (gone.IsDirty, gone.MissingAfterReset));
        Assert.AreSequenceEqual(["n1"], (await a.Engine.QueryAsync(includeDeleted: true)).Select(n => n.Id));
        Assert.IsTrue((await a.Engine.SyncAsync()).IsComplete);
        Assert.AreEqual(("kept", null), (server.Get("n1").Title, server.Server.GetVersion("gone")));
    }

    [TestMethod(DisplayName = "T35 I14: reverting an edit of a record the restored history does not have keeps it hidden; the lost state is not shown again")]
    public async Task RevertAfterEditingAMissingRecordStaysHidden()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        await a.Engine.WriteAsync(new Note { Id = "kept", Title = "kept" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        await a.Engine.WriteAsync(new Note { Id = "gone", Title = "lost" });
        await a.Engine.SyncAsync();

        server.Restore(backup);
        Assert.IsTrue((await a.Engine.PullAsync()).ResetPerformed);
        Assert.IsTrue((await a.RecordAsync("gone")).MissingAfterReset);
        await a.Engine.WriteAsync(new Note { Id = "gone", Title = "edited" });
        Assert.IsTrue(await a.Engine.RevertAsync("gone"));

        var gone = await a.RecordAsync("gone");
        Assert.AreEqual((false, true), (gone.IsDirty, gone.MissingAfterReset));
        Assert.AreSequenceEqual(["kept"], (await a.Engine.QueryAsync(includeDeleted: true)).Select(n => n.Id));
    }

    [TestMethod(DisplayName = "T35 I14: a revert racing a reset that completes before it commits still hides a record the restored history does not have")]
    public async Task RevertRacingAResetHidesTheLostState()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        await a.Engine.WriteAsync(new Note { Id = "kept", Title = "kept" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        await a.Engine.WriteAsync(new Note { Id = "gone", Title = "lost" });
        await a.Engine.SyncAsync();
        await a.Engine.WriteAsync(new Note { Id = "gone", Title = "edited" });
        server.Restore(backup);

        // The revert reads the cursor, then a sync completes the whole reset before the revert commits.
        var racing = true;
        a.Store.BeforeUpdate = async (_, updates, _) =>
        {
            if (racing && updates is [{ Id: "gone" }])
            {
                racing = false;
                Assert.IsTrue((await a.Engine.PullAsync()).ResetPerformed);
            }
        };
        Assert.IsTrue(await a.Engine.RevertAsync("gone"));
        Assert.IsFalse(racing);

        var gone = await a.RecordAsync("gone");
        Assert.AreEqual((false, true), (gone.IsDirty, gone.MissingAfterReset));
        Assert.AreSequenceEqual(["kept"], (await a.Engine.QueryAsync(includeDeleted: true)).Select(n => n.Id));
    }

    [TestMethod(DisplayName = "T35 I14: a pending edit survives a reset and is pushed")]
    public async Task PendingEditSurvives()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "v1" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        await a.Engine.WriteAsync(new Note { Id = "offline", Title = "new" });
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "edited offline" });

        server.Restore(backup);
        var result = await a.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreEqual(2, result.Pushed);
        Assert.AreEqual("edited offline", server.Get("n1").Title);
        Assert.AreEqual("new", server.Get("offline").Title);
        Assert.AreEqual(0, await a.Engine.CountDirtyAsync());
    }

    [TestMethod(DisplayName = "T35 I11 I14: an edit based on a version the restore lost goes through conflict resolution")]
    public async Task EditOnLostVersionConflicts()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a", new BsyncServerWinsConflictHandler<Note>());
        var b = new TestReplica(server, "b");
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "v1" });
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        await b.Engine.SyncAsync();
        await b.Engine.WriteAsync(new Note { Id = "n1", Title = "lost" });
        await b.Engine.SyncAsync();
        await a.Engine.SyncAsync();
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "based on lost" });

        server.Restore(backup);
        var result = await a.Engine.SyncAsync();

        // The base version names a state the restored server never had, so it cannot silently overwrite.
        Assert.AreEqual(1, result.Conflicts);
        Assert.AreEqual("v1", server.Get("n1").Title);
        Assert.AreEqual("v1", (await a.RecordAsync("n1")).Current.Title);
    }

    [TestMethod(DisplayName = "T11 T35 I04: an operation committed before the backup is replayed, not applied twice")]
    public async Task ReceiptSurvivesRestore()
    {
        var server = InMemorySyncServerRef.Create();
        var merges = 0;
        var a = new TestReplica(server, "a", new BsyncDelegateConflictHandler<Note>(c => { merges++; return BsyncConflictResolution<Note>.KeepFork(); }));
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "once" });
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.SyncAsync());
        var backup = server.Server.CreateBackup();

        server.Restore(backup);
        await a.Engine.PullAsync(); // establishes a checkpoint on the new epoch first
        var result = await a.Engine.SyncAsync();

        Assert.AreEqual(0, merges);
        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual(1, server.Server.ReceiptCount);
        Assert.IsFalse((await a.RecordAsync("n1")).IsDirty);
    }

    [TestMethod(DisplayName = "T19 I14: a crash during the resnapshot resumes and completes")]
    public async Task CrashDuringResnapshot()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a", options: new BsyncOptions<Note> { PullBatchSize = 2 });
        for (var i = 0; i < 5; i++)
        {
            await a.Engine.WriteAsync(new Note { Id = $"n{i}", Title = "kept" });
        }

        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        for (var i = 0; i < 5; i++)
        {
            await a.Engine.WriteAsync(new Note { Id = $"n{i}", Title = "lost" });
            await a.Engine.WriteAsync(new Note { Id = $"extra{i}" });
        }

        await a.Engine.SyncAsync();
        server.Restore(backup);

        // Crash on the second snapshot page, then again during the missing-record sweep.
        var pages = 0;
        a.Store.BeforeUpdate = (_, updates, cursor) =>
            cursor is { Resnapshot: true } && updates.Count > 0 && ++pages == 2
                ? throw new InjectedFaultException("crash mid-snapshot")
                : Task.CompletedTask;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.SyncAsync());
        Assert.IsTrue((await a.Store.GetCursorAsync()).Resnapshot);

        a.Store.BeforeUpdate = (_, updates, cursor) =>
            cursor is null && updates.Count > 0 && updates.All(u => u.Id.StartsWith("extra", StringComparison.Ordinal))
                ? throw new InjectedFaultException("crash mid-sweep")
                : Task.CompletedTask;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.SyncAsync());
        Assert.IsTrue((await a.Store.GetCursorAsync()).Resnapshot);

        a.Store.BeforeUpdate = null;
        var result = await a.Engine.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        Assert.IsFalse((await a.Store.GetCursorAsync()).Resnapshot);
        Assert.AreEqual(5, result.MissingAfterReset);
        AssertEx.All(await a.Engine.QueryAsync(), n => Assert.AreEqual("kept", n.Title));
        Assert.AreEqual(5, (await a.Engine.QueryAsync()).Count);
    }

    [TestMethod(DisplayName = "T37 I10: a missing record reappears when the server has it again, or when written locally")]
    public async Task MissingRecordReappears()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        var backup = server.Server.CreateBackup();
        await a.Engine.WriteAsync(new Note { Id = "x", Title = "lost" });
        await a.Engine.WriteAsync(new Note { Id = "y", Title = "lost" });
        await a.Engine.SyncAsync();

        server.Restore(backup);
        await a.Engine.SyncAsync();
        Assert.IsTrue((await a.RecordAsync("x")).MissingAfterReset);

        await b.Engine.WriteAsync(new Note { Id = "x", Title = "recreated elsewhere" });
        await b.Engine.SyncAsync();
        await a.Engine.WriteAsync(new Note { Id = "y", Title = "rewritten locally" });
        await a.Engine.SyncAsync();

        Assert.IsFalse((await a.RecordAsync("x")).MissingAfterReset);
        Assert.AreEqual("recreated elsewhere", (await a.RecordAsync("x")).Current.Title);
        Assert.IsFalse((await a.RecordAsync("y")).MissingAfterReset);
        Assert.AreEqual("rewritten locally", server.Get("y").Title);
        Assert.AreEqual(2, (await a.Engine.QueryAsync()).Count);
    }

    [TestMethod(DisplayName = "I14: a reset required for a start checkpoint is not retried")]
    public async Task ResetAtStartIsNotRetried()
    {
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        client.Transport.AfterPull = _ => throw new BsyncResetRequiredException("always");

        await Assert.ThrowsExactlyAsync<BsyncResetRequiredException>(() => client.Engine.PullAsync());
        Assert.AreEqual(0, (await client.Store.GetCursorAsync()).Generation);
    }

    [TestMethod(DisplayName = "I14 I17: a checkpoint stored by an older server version resets the replica; a malformed one is a protocol error")]
    public async Task LegacyCheckpointResets()
    {
        var server = InMemorySyncServerRef.Create();
        await new TestReplica(server, "writer").Engine.WriteAsync(new Note { Id = "n1" });
        var client = new TestReplica(server, "a");
        await client.Store.UpdateAsync([], new BsyncReplicaCursor(new BsyncCheckpoint($"{server.Server.Epoch}:0"), 0, false));

        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreEqual(1, (await client.Store.GetCursorAsync()).Generation);
        var garbage = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        await Assert.ThrowsExactlyAsync<BsyncProtocolException>(() => garbage.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(new BsyncCheckpoint("no-position"), 10)));
    }

    [TestMethod(DisplayName = "T32 I10: a checkpoint issued for an empty feed expires once a purge passes it, so a document deleted elsewhere is removed")]
    public async Task IssuedZeroCheckpointExpiresAfterPurge()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        await a.Engine.WriteAsync(new Note { Id = "first" });
        await a.Engine.SyncAsync(); // the pull saw an empty feed (checkpoint at version 0), the push created the document
        Assert.IsFalse((await a.Store.GetCursorAsync()).Checkpoint.IsStart);
        await b.Engine.PullAsync();
        await b.Engine.DeleteAsync("first");
        await b.Engine.SyncAsync();
        Assert.AreEqual(1, server.Server.PurgeTombstones(server.Server.HighestVersion));

        var first = await a.Engine.SyncAsync();
        for (var i = 0; i < 2; i++)
        {
            Assert.IsTrue((await a.Engine.SyncAsync()).IsComplete);
        }

        Assert.IsTrue(first.IsComplete);
        Assert.IsTrue(first.ResetPerformed);
        Assert.AreEqual(0, await a.Engine.CountLiveAsync(), "The replica kept a document deleted and purged on the server.");
    }
}
