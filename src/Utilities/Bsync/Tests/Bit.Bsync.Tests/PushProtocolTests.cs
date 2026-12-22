using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Push batching, operation identity, outcome correlation and fairness.</summary>
[TestClass]
public sealed class PushProtocolTests
{
    [TestMethod(DisplayName = "T01-T04 I08: batching drains zero, exact, batch+1 and many batches")]
    [DataRow(0, 3, 0)]
    [DataRow(3, 3, 1)]
    [DataRow(4, 3, 2)]
    [DataRow(25, 3, 9)]
    public async Task Batching(int records, int batchSize, int expectedRequests)
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a", options: new BsyncOptions<Note> { PushBatchSize = batchSize });
        for (var i = 0; i < records; i++)
        {
            await client.Engine.WriteAsync(new Note { Id = $"n{i:D2}" });
        }

        var result = await client.Engine.PushAsync();

        Assert.AreEqual(records, result.Pushed);
        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual(expectedRequests, client.Transport.PushLog.Count);
        Assert.AreEqual(0, await client.Engine.CountDirtyAsync());
        AssertEx.All(client.Transport.PushLog, r => Assert.IsInRange(1, batchSize, r.Operations.Count));
    }

    [TestMethod(DisplayName = "T05 I08 I19: mixed accepted, conflicting and rejected rows report residual status")]
    public async Task MixedOutcomes()
    {
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(validator: (_, op, _) => op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null)));
        var other = new TestReplica(server, "b");
        await other.Engine.WriteAsync(new Note { Id = "c", Title = "server" });
        await other.Engine.SyncAsync();

        var client = new TestReplica(server, "a", new BsyncServerWinsConflictHandler<Note>());
        await client.Engine.WriteAsync(new Note { Id = "ok", Title = "fine" });
        await client.Engine.WriteAsync(new Note { Id = "bad", Title = "bad" });
        await client.Engine.WriteAsync(new Note { Id = "c", Title = "mine" }); // same-id insert: conflicts

        var result = await client.Engine.PushAsync();

        Assert.AreEqual(1, result.Pushed);
        Assert.AreEqual(1, result.Conflicts);
        Assert.AreEqual(1, result.Rejected);
        Assert.IsFalse(result.HasRemainingWork); // the rejected record is parked, not pending
        Assert.AreEqual("server", (await client.RecordAsync("c")).Current.Title);
        var bad = await client.RecordAsync("bad");
        Assert.IsTrue(bad.IsDirty);
        Assert.AreEqual(BsyncPushErrorCodes.Forbidden, bad.Rejection!.ErrorCode);
        Assert.AreEqual(1, await client.Engine.CountDirtyAsync());
    }

    [TestMethod(DisplayName = "T57 I19: a rejected record does not block later records and is retried after a new edit")]
    public async Task RejectedRecordDoesNotStarveQueue()
    {
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(validator: (_, op, _) => op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null)));
        var client = new TestReplica(server, "a", options: new BsyncOptions<Note> { PushBatchSize = 1 });
        await client.Engine.WriteAsync(new Note { Id = "a-first", Title = "bad" }); // oldest, head of queue
        for (var i = 0; i < 3; i++)
        {
            await client.Engine.WriteAsync(new Note { Id = $"later{i}", Title = "ok" });
        }

        var first = await client.Engine.PushAsync();
        var second = await client.Engine.PushAsync();

        Assert.AreEqual(3, first.Pushed);
        Assert.AreEqual(0, second.Pushed + second.Rejected); // parked record is not resent
        Assert.AreEqual(4, client.Transport.PushLog.Count);

        await client.Engine.WriteAsync(new Note { Id = "a-first", Title = "fixed" });
        var third = await client.Engine.PushAsync();
        Assert.AreEqual(1, third.Pushed);
        Assert.IsNull((await client.RecordAsync("a-first")).Rejection);
    }

    [TestMethod(DisplayName = "T15 I09: a delayed old response cannot regress a newer accepted operation")]
    public async Task StaleResponseIsIgnored()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "v1" });
        BsyncPushResult<Note>? captured = null;
        client.Transport.AfterPush = r => { captured = r; return Task.FromResult(r); };
        await client.Engine.PushAsync();
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "v2" });
        await client.Engine.PushAsync();
        var before = await client.RecordAsync("n1");

        // Replay the first (now stale) response into a third push.
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "v3" });
        client.Transport.AfterPush = r => Task.FromResult(new BsyncPushResult<Note>([.. r.Outcomes, .. captured!.Outcomes]));
        await Assert.ThrowsExactlyAsync<BsyncProtocolException>(() => client.Engine.PushAsync());

        var after = await client.RecordAsync("n1");
        Assert.AreEqual(before.BaseVersion, after.BaseVersion);
        Assert.AreEqual("v3", after.Current.Title);
        Assert.IsTrue(after.IsDirty);
    }

    [TestMethod(DisplayName = "T11 T15 I03 I09: a replayed acknowledgement does not hide a newer version pulled while dirty")]
    public async Task ReplayedAcknowledgementAdoptsNewerObservedVersion()
    {
        // Found by RandomizedConvergenceTests before the fix: the pull skipped v2 (record dirty) and moved
        // the checkpoint past it, then the retried push received the replayed v1 acknowledgement.
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a");
        var other = new TestReplica(server, "b");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine" });
        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());

        await other.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();

        await client.Engine.PullAsync();
        Assert.AreEqual(server.Server.GetVersion("n1"), (await client.RecordAsync("n1")).ObservedVersion);
        var retry = await client.Engine.PushAsync();

        Assert.IsTrue(retry.IsComplete);
        var record = await client.RecordAsync("n1");
        Assert.AreEqual("theirs", record.Current.Title);
        Assert.IsFalse(record.IsDirty);
        Assert.AreEqual(server.Server.GetVersion("n1"), record.BaseVersion);
        Assert.IsNull(record.Observed);
    }

    [TestMethod(DisplayName = "I09: an outcome for an unknown operation is rejected before anything is applied")]
    public async Task UnknownOutcomeIsProtocolError()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a");
        await client.Engine.WriteAsync(new Note { Id = "n1" });
        client.Transport.AfterPush = r => Task.FromResult(new BsyncPushResult<Note>([.. r.Outcomes, BsyncPushOutcome<Note>.Accepted("ghost", 9, new Note { Id = "zz" })]));

        await Assert.ThrowsExactlyAsync<BsyncProtocolException>(() => client.Engine.PushAsync());

        var record = await client.RecordAsync("n1");
        Assert.IsTrue(record.IsDirty);
        Assert.IsNotNull(record.Pending); // resent with the same id next time
    }

    [TestMethod(DisplayName = "I09: a duplicated outcome is rejected")]
    public async Task DuplicatedOutcomeIsProtocolError()
    {
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        await client.Engine.WriteAsync(new Note { Id = "n1" });
        client.Transport.AfterPush = r => Task.FromResult(new BsyncPushResult<Note>([.. r.Outcomes, .. r.Outcomes]));

        await Assert.ThrowsExactlyAsync<BsyncProtocolException>(() => client.Engine.PushAsync());
        Assert.IsTrue((await client.RecordAsync("n1")).IsDirty);
    }

    [TestMethod(DisplayName = "I09: an accepted outcome for the wrong document is rejected")]
    public async Task MismatchedDocumentIsProtocolError()
    {
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        await client.Engine.WriteAsync(new Note { Id = "n1" });
        client.Transport.AfterPush = r => Task.FromResult(new BsyncPushResult<Note>(
            [BsyncPushOutcome<Note>.Accepted(r.Outcomes[0].OperationId, 5, new Note { Id = "other" })]));

        await Assert.ThrowsExactlyAsync<BsyncProtocolException>(() => client.Engine.PushAsync());
        Assert.IsTrue((await client.RecordAsync("n1")).IsDirty);
    }

    [TestMethod(DisplayName = "I09 I15: an omitted outcome leaves the operation pending and is not marked clean")]
    public async Task OmittedOutcomeIsDeferred()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a");
        await client.Engine.WriteAsync(new Note { Id = "n1" });
        await client.Engine.WriteAsync(new Note { Id = "n2" });
        client.Transport.AfterPush = r => Task.FromResult(new BsyncPushResult<Note>([r.Outcomes[0]]));

        var result = await client.Engine.PushAsync();

        Assert.AreEqual(1, result.Pushed);
        Assert.AreEqual(1, result.Deferred);
        Assert.IsTrue(result.HasRemainingWork);
        Assert.IsFalse(result.IsComplete);
        var n2 = await client.RecordAsync("n2");
        Assert.IsTrue(n2.IsDirty);
        var pendingId = n2.Pending!.OperationId;

        client.Transport.AfterPush = null;
        var retry = await client.Engine.PushAsync();
        Assert.AreEqual(1, retry.Pushed);
        Assert.AreEqual(pendingId, client.Transport.PushLog[^1].Operations.Single().OperationId);
    }

    [TestMethod(DisplayName = "I08: a retryable outcome keeps the operation pending")]
    public async Task RetryLaterKeepsOperation()
    {
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        await client.Engine.WriteAsync(new Note { Id = "n1" });
        client.Transport.AfterPush = r => Task.FromResult(new BsyncPushResult<Note>(
            [BsyncPushOutcome<Note>.RetryLater(r.Outcomes[0].OperationId, BsyncPushErrorCodes.Unavailable)]));

        var result = await client.Engine.PushAsync();

        Assert.AreEqual(1, result.Deferred);
        Assert.ContainsSingle(client.Transport.PushLog); // not retried in a tight loop
        Assert.IsNotNull((await client.RecordAsync("n1")).Pending);
    }

    [TestMethod(DisplayName = "T09 I08 I11: a document that keeps conflicting is bounded and does not starve others")]
    public async Task ConflictBudget()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "b");
        await other.Engine.WriteAsync(new Note { Id = "hot", Title = "0" });
        await other.Engine.SyncAsync();

        var client = new TestReplica(server, "a", new BsyncClientWinsConflictHandler<Note>(), new BsyncOptions<Note> { MaxConflictRetries = 2, PushBatchSize = 1 });
        await client.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "hot", Title = "mine" });
        await client.Engine.WriteAsync(new Note { Id = "zz-cold", Title = "cold" });

        // Another writer commits before every push from the client.
        var n = 0;
        client.Transport.BeforePush = async request =>
        {
            if (request.Operations.Any(o => o.DocumentId == "hot"))
            {
                await other.Engine.WriteAsync(new Note { Id = "hot", Title = $"other {++n}" });
                await other.Engine.PushAsync();
            }
        };
        var result = await client.Engine.PushAsync();

        Assert.AreEqual(2, result.Conflicts);
        Assert.AreEqual(1, result.Deferred);
        Assert.IsTrue(result.HasRemainingWork);
        Assert.AreEqual("cold", server.Get("zz-cold").Title);
        Assert.AreEqual("mine", (await client.RecordAsync("hot")).Current.Title); // client-wins intent preserved
    }

    [TestMethod(DisplayName = "T05 I16: a conflict that settles on the final retry is not reported as deferred")]
    public async Task SettledConflictAtBudgetIsComplete()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "b");
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();
        var client = new TestReplica(server, "a", new BsyncServerWinsConflictHandler<Note>(), new BsyncOptions<Note> { MaxConflictRetries = 1 });
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine" });

        var result = await client.Engine.PushAsync();

        Assert.AreEqual(1, result.Conflicts);
        Assert.AreEqual(0, result.Deferred);
        Assert.IsTrue(result.IsComplete);
    }

    [TestMethod(DisplayName = "T09 I02: an edit made while a conflict is being resolved is not lost")]
    public async Task EditDuringConflictResolution()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "b");
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await other.Engine.SyncAsync();
        var forksSeen = new List<string>();
        var handler = new BsyncDelegateConflictHandler<Note>(c =>
        {
            forksSeen.Add(c.Fork.Title);
            return BsyncConflictResolution<Note>.AcceptMaster();
        });
        var client = new TestReplica(server, "a", handler);
        await client.Engine.SyncAsync();

        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine 1" });

        // Commit a newer local edit after the resolution for "mine 1" was computed but before it commits
        // (single-record commits: 1 = prepare operation, 2 = conflict resolution).
        var calls = 0;
        client.Store.BeforeUpdate = async (_, updates, _) =>
        {
            if (updates.Count == 1 && ++calls == 2)
            {
                client.Store.BeforeUpdate = null;
                await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine 2" });
            }
        };
        await client.Engine.PushAsync();

        // The resolution for "mine 1" was not applied to "mine 2"; the policy was re-run on "mine 2".
        Assert.AreSequenceEqual(["mine 1", "mine 2"], forksSeen);
        var record = await client.RecordAsync("n1");
        Assert.AreEqual("theirs", record.Current.Title);
        Assert.IsFalse(record.IsDirty);
    }

    [TestMethod(DisplayName = "I11: a merge resolution is re-stamped and pushed against the current version")]
    public async Task MergeResolutionIsPushed()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "b");
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "t", Body = "base" });
        await other.Engine.SyncAsync();
        var merger = new BsyncDelegateConflictHandler<Note>(c =>
        {
            c.Fork.Body = $"{c.RealMaster.Body}+{c.Fork.Body}";
            return BsyncConflictResolution<Note>.Resolve(c.Fork);
        });
        var client = new TestReplica(server, "a", merger);
        await client.Engine.SyncAsync();

        await other.Engine.WriteAsync(new Note { Id = "n1", Body = "theirs" });
        await other.Engine.SyncAsync();
        var local = await client.Engine.WriteAsync(new Note { Id = "n1", Body = "mine" });
        var result = await client.Engine.SyncAsync();

        Assert.AreEqual(1, result.Conflicts);
        Assert.AreEqual(1, result.Pushed);
        Assert.AreEqual("theirs+mine", server.Get("n1").Body);
        Assert.IsTrue(server.Get("n1").UpdatedAt > local.UpdatedAt);
        Assert.IsFalse((await client.RecordAsync("n1")).IsDirty);
    }

    [TestMethod(DisplayName = "I02: WriteAsync does not mutate the caller's object and returns a receipt")]
    public async Task WriteDoesNotMutateCaller()
    {
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        var note = new Note { Id = "n1", Title = "x" };

        var receipt = await client.Engine.WriteAsync(note);
        note.Title = "mutated later";

        Assert.AreEqual(BsyncHlcTimestamp.MinValue, note.UpdatedAt);
        Assert.AreEqual(1, receipt.LocalRevision);
        Assert.AreEqual("x", (await client.RecordAsync("n1")).Current.Title);
    }

    [TestMethod(DisplayName = "T59 I08: adversarial ids are rejected locally")]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public async Task AdversarialIdsRejected(int index)
    {
        // Built in code: xUnit replaces unpaired surrogates in serialized inline data.
        string[] ids = ["", "a\u0000b", "\ud800", "x\udc00", new string('x', BsyncIds.MaxLength + 1)];
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => client.Engine.WriteAsync(new Note { Id = ids[index] }));
    }

    [TestMethod(DisplayName = "T59 I08: non-ASCII and maximum-length ids round-trip")]
    public async Task NonAsciiIdsRoundTrip()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a");
        var ids = new[] { "ノート-😀", new string('x', BsyncIds.MaxLength) };
        foreach (var id in ids)
        {
            await client.Engine.WriteAsync(new Note { Id = id });
        }

        await client.Engine.SyncAsync();

        var reader = new TestReplica(server, "b");
        await reader.Engine.SyncAsync();
        Assert.AreSequenceEqual(ids.Order(StringComparer.Ordinal), (await reader.Engine.QueryAsync()).Select(n => n.Id).Order(StringComparer.Ordinal));
    }

    [TestMethod(DisplayName = "T59 I08: the server refuses oversized push requests")]
    public void OversizedPushRefused()
    {
        var server = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(maxOperationsPerPush: 2));
        var ops = Enumerable.Range(0, 3).Select(i => new BsyncPushOperation<Note>($"op{i}", $"n{i}", null, new Note { Id = $"n{i}" })).ToList();

        var error = Assert.ThrowsExactly<BsyncTransportException>(() => server.Push(new BsyncPushRequest<Note>(ops)));
        Assert.AreEqual(BsyncErrorCodes.PayloadTooLarge, error.ErrorCode);
        Assert.IsEmpty(server.Snapshot());
    }

    [TestMethod(DisplayName = "I04 C5: a pending operation is resent with its first payload; neither the lazy nor the stored upgrade rewrites it")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task UpgradeNeverRewritesPendingPayload(bool eagerly)
    {
        var server = InMemorySyncServerRef.Create();
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        var v1 = new TestReplica(server, "device", store: store);
        await v1.Engine.SyncAsync();
        await v1.Engine.WriteAsync(new Note { Id = "d", Title = "t" });
        v1.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => v1.Engine.PushAsync());
        var sent = v1.Transport.PushLog.Single().Operations.Single();

        static Note Upgrade(Note n) => n.Body.Length > 0 ? n : new Note { Id = n.Id, UpdatedAt = n.UpdatedAt, Deleted = n.Deleted, Title = n.Title, Body = "v2:" + n.Title };
        var v2 = new TestReplica(server, "device", store: store, options: new BsyncOptions<Note> { Upgrade = Upgrade });
        if (eagerly)
        {
            Assert.IsNull(await v2.Engine.UpgradeStoredAsync());
            Assert.AreEqual(("v2:t", ""), ((await store.GetAsync("d"))!.Current.Body, (await store.GetAsync("d"))!.Pending!.Payload.Body));
        }

        var result = await v2.Engine.SyncAsync();

        var resent = v2.Transport.PushLog.Single().Operations.Single();
        Assert.AreEqual((sent.OperationId, ""), (resent.OperationId, resent.Document.Body));
        Assert.AreEqual((1, 0), (result.Pushed, result.Rejected)); // the receipt replays: not answered operation-id-reused
        Assert.IsFalse((await v2.RecordAsync("d")).IsDirty);
    }

    [TestMethod(DisplayName = "I04: each engine instance of a session stamps with a node of its own; the replica id sent to the server stays the node id")]
    public async Task InstanceClockKeepsReplicaIdentity()
    {
        var first = BsyncHybridLogicalClock.ForInstance("replica");
        var second = BsyncHybridLogicalClock.ForInstance("replica");
        Assert.AreNotEqual(first.Node, second.Node);
        StringAssert.StartsWith(first.Node, "replica.");
        Assert.AreEqual("replica", first.Replica);
        var tooLong = new string('n', BsyncHlcTimestamp.MaxNodeLength - 8);
        Assert.AreEqual(tooLong, BsyncHybridLogicalClock.ForInstance(tooLong).Node); // no room for a suffix: unchanged

        var server = InMemorySyncServerRef.Create();
        var pulls = new List<BsyncPullRequest>();
        var wire = new RecordingPulls(new ServerRefTransport(server), pulls);
        var engine = new BsyncEngine<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), wire, first, NoteJson.Clone);
        var receipt = await engine.WriteAsync(new Note { Id = "d" });
        await engine.SyncAsync();

        Assert.AreEqual(first.Node, receipt.UpdatedAt.Node);
        Assert.AreEqual("replica", pulls.Single().Replica);
    }

    private sealed class RecordingPulls(IBsyncTransport<Note> inner, List<BsyncPullRequest> pulls) : IBsyncTransport<Note>
    {
        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            pulls.Add(request);
            return inner.PullAsync(request, cancellationToken);
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) => inner.PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => inner.StreamAsync(since, cancellationToken);
    }
}
