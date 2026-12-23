using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>I19 and protocol §4.1: dependency groups are uploaded together and applied all-or-nothing.</summary>
[TestClass]
public sealed class GroupTests
{
    private static Note Doc(string id, string title) => new() { Id = id, Title = title };

    private static async Task<(InMemorySyncServerRef Server, TestReplica Other, TestReplica Client)> WithSharedDocumentsAsync(IBsyncConflictHandler<Note>? handler = null, Func<BsyncCallContext, BsyncPushOperation<Note>, Note?, string?>? validator = null)
    {
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(validator: validator)));
        var other = new TestReplica(server, "other");
        var client = new TestReplica(server, "client", handler);
        await other.Engine.WriteAsync(Doc("order", "v1"));
        await other.Engine.WriteAsync(Doc("line", "v1"));
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();
        return (server, other, client);
    }

    [TestMethod(DisplayName = "I19: a group is committed locally at once, sent in one request and applied together")]
    public async Task AppliedTogether()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "client", options: new BsyncOptions<Note> { PushBatchSize = 1 });
        await client.Engine.SyncAsync();

        var receipts = await client.Engine.WriteGroupAsync([Doc("a", "1"), Doc("b", "2"), Doc("c", "3")]);
        Assert.AreEqual(3, receipts.Count);
        Assert.AreEqual(3, await client.Engine.CountDirtyAsync());
        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        var request = Assert.ContainsSingle(client.Transport.PushLog);
        Assert.AreEqual(3, request.Operations.Count); // one request even with a push batch of 1
        AssertEx.All(request.Operations, o => Assert.AreEqual((request.Operations[0].Group, 3), (o.Group, o.GroupSize)));
        Assert.AreSequenceEqual(["a", "b", "c"], server.Server.Snapshot().Select(n => n.Id).Order());
        AssertEx.All(["a", "b", "c"], id => Assert.IsNull(client.RecordAsync(id).Result.Group));
    }

    [TestMethod(DisplayName = "I11 I19: a kept conflict in a group applies nothing and parks the rest; resolving it sends the whole group again")]
    public async Task ConflictParksAndResolveReleases()
    {
        var (server, other, client) = await WithSharedDocumentsAsync();
        await other.Engine.WriteAsync(Doc("line", "theirs"));
        await other.Engine.SyncAsync();

        await client.Engine.WriteGroupAsync([Doc("order", "total 30"), Doc("line", "3 items")]);
        var result = await client.Engine.SyncAsync();

        Assert.AreEqual(1, result.Conflicts);
        Assert.AreEqual("v1", server.Get("order").Title); // nothing of the group applied
        Assert.AreEqual(BsyncPushErrorCodes.GroupFailed, (await client.RecordAsync("order")).Rejection!.ErrorCode);
        Assert.IsNotNull((await client.RecordAsync("line")).Conflict);
        Assert.AreEqual(0, (await client.Engine.SyncAsync()).Pushed); // parked, not retried in a loop

        await client.Engine.ResolveConflictAsync("line", Doc("line", "3 items (merged)"));
        var resolved = await client.Engine.SyncAsync();

        Assert.IsTrue(resolved.IsComplete);
        Assert.AreEqual(("total 30", "3 items (merged)"), (server.Get("order").Title, server.Get("line").Title));
        var last = client.Transport.PushLog[^1].Operations;
        Assert.AreSequenceEqual(["line", "order"], last.Select(o => o.DocumentId).Order());
        Assert.ContainsSingle(last.Select(o => o.Group).Distinct());
    }

    [TestMethod(DisplayName = "I11 I19: discarding a kept conflict in a group releases the parked rest, which is sent without it")]
    public async Task DiscardReleasesGroup()
    {
        var (server, other, client) = await WithSharedDocumentsAsync();
        await other.Engine.WriteAsync(Doc("line", "theirs"));
        await other.Engine.SyncAsync();
        await client.Engine.WriteGroupAsync([Doc("order", "total 30"), Doc("line", "3 items")]);
        await client.Engine.SyncAsync();
        Assert.AreEqual(BsyncPushErrorCodes.GroupFailed, (await client.RecordAsync("order")).Rejection!.ErrorCode);

        Assert.IsTrue(await client.Engine.DiscardConflictAsync("line"));
        var released = await client.Engine.SyncAsync();

        Assert.IsTrue(released.IsComplete);
        Assert.IsNull((await client.RecordAsync("order")).Rejection);
        Assert.AreEqual(("total 30", "theirs"), (server.Get("order").Title, server.Get("line").Title));
        Assert.AreSequenceEqual(["order"], client.Transport.PushLog[^1].Operations.Select(o => o.DocumentId));
    }

    [TestMethod(DisplayName = "I19: reverting a rejected member of a group releases the parked rest, which is sent without it")]
    public async Task RevertReleasesGroup()
    {
        var (server, _, client) = await WithSharedDocumentsAsync(validator: (_, op, _) => op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null);
        await client.Engine.WriteGroupAsync([Doc("order", "fine"), Doc("line", "bad")]);
        await client.Engine.SyncAsync();
        Assert.AreEqual(BsyncPushErrorCodes.GroupFailed, (await client.RecordAsync("order")).Rejection!.ErrorCode);

        Assert.IsTrue(await client.Engine.RevertAsync("line"));

        Assert.IsTrue((await client.Engine.SyncAsync()).IsComplete);
        Assert.AreEqual(("fine", "v1"), (server.Get("order").Title, server.Get("line").Title));
    }

    [TestMethod(DisplayName = "I19: a conflict the handler resolves is resent with the rest of the group in the same sync")]
    public async Task HandlerResolutionResendsGroup()
    {
        var (server, other, client) = await WithSharedDocumentsAsync(new BsyncClientWinsConflictHandler<Note>());
        await other.Engine.WriteAsync(Doc("line", "theirs"));
        await other.Engine.SyncAsync();

        await client.Engine.WriteGroupAsync([Doc("order", "mine"), Doc("line", "mine")]);
        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual(("mine", "mine"), (server.Get("order").Title, server.Get("line").Title));
        var aborted = client.Transport.PushLog[0];
        Assert.AreEqual(2, aborted.Operations.Count);
        Assert.AreEqual(aborted.Operations.Single(o => o.DocumentId == "order").OperationId, client.Transport.PushLog[^1].Operations.Single(o => o.DocumentId == "order").OperationId); // same operation, decided once
    }

    [TestMethod(DisplayName = "I19: a rejected member parks the group; retrying it after the fix applies the whole group")]
    public async Task RejectionAndRetry()
    {
        var strict = true;
        var (server, _, client) = await WithSharedDocumentsAsync(validator: (_, op, _) => strict && op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null);

        await client.Engine.WriteGroupAsync([Doc("order", "fine"), Doc("line", "bad")]);
        await client.Engine.SyncAsync();

        Assert.AreEqual(BsyncPushErrorCodes.Forbidden, (await client.RecordAsync("line")).Rejection!.ErrorCode);
        Assert.AreEqual(BsyncPushErrorCodes.GroupFailed, (await client.RecordAsync("order")).Rejection!.ErrorCode);
        Assert.AreEqual("v1", server.Get("order").Title);

        strict = false;
        await client.Engine.RetryRejectedAsync("line");
        Assert.IsTrue((await client.Engine.SyncAsync()).IsComplete);
        Assert.AreEqual(("fine", "bad"), (server.Get("order").Title, server.Get("line").Title));
    }

    private sealed class NoFeatures(IBsyncTransport<Note> inner) : IBsyncTransport<Note>
    {
        public async Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            await inner.PullAsync(request, cancellationToken) with { Features = null };

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) => inner.PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => inner.StreamAsync(since, cancellationToken);
    }

    [TestMethod(DisplayName = "I19: a server without group support never receives a group piecemeal; other work continues")]
    public async Task UnsupportedServerParksGroups()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "client", transport: inner => new NoFeatures(inner));
        await client.Engine.WriteGroupAsync([Doc("a", "1"), Doc("b", "2")]);
        await client.Engine.WriteAsync(Doc("single", "ok"));

        var result = await client.Engine.SyncAsync();

        Assert.AreEqual(1, result.Pushed);
        Assert.AreSequenceEqual(["single"], server.Server.Snapshot().Select(n => n.Id));
        Assert.AreEqual(BsyncPushErrorCodes.GroupsUnsupported, (await client.RecordAsync("a")).Rejection!.ErrorCode);
        Assert.DoesNotContain(o => o.Group is not null, client.Transport.PushLog.SelectMany(p => p.Operations));
    }

    [TestMethod(DisplayName = "I19: before the server's features are known, a push leaves groups for the next sync")]
    public async Task PushBeforePullWaits()
    {
        var server = InMemorySyncServerRef.Create();
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        await new TestReplica(server, "client", store: store).Engine.SyncAsync();
        var client = new TestReplica(server, "client", store: store); // restarted: it pulled before, so a push does not pull first
        await client.Engine.WriteGroupAsync([Doc("a", "1"), Doc("b", "2")]);

        var pushOnly = await client.Engine.PushAsync();
        Assert.AreEqual(0, pushOnly.Pushed);
        Assert.IsTrue(pushOnly.HasRemainingWork);

        Assert.AreEqual(2, (await client.Engine.SyncAsync()).Pushed);
    }

    [TestMethod(DisplayName = "I19 protocol 3.2: a replica that never pulled pulls before its first push, which then sends its groups")]
    public async Task FirstPushPullsAndSendsGroups()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "client");
        await client.Engine.WriteGroupAsync([Doc("a", "1"), Doc("b", "2")]);

        var pushOnly = await client.Engine.PushAsync();

        Assert.AreEqual(2, pushOnly.Pushed);
        Assert.IsFalse(pushOnly.HasRemainingWork);
        Assert.AreEqual(1, client.Transport.PullCalls); // one pull, before the push
    }

    [TestMethod(DisplayName = "I04 I05: the authority applies a group all-or-nothing; aborted members get no receipt; incomplete groups are refused")]
    public async Task AuthorityAtomicity()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        Note Stamped(string id, string title) => new() { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "n") };
        authority.Push(new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("seed", "taken", null, Stamped("taken", "exists"))]));

        var outcome = authority.Push(new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("g1", "fresh", null, Stamped("fresh", "x")) { Group = "grp", GroupSize = 2 },
            new BsyncPushOperation<Note>("g2", "taken", null, Stamped("taken", "y")) { Group = "grp", GroupSize = 2 },
        ])).Outcomes;

        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, BsyncPushErrorCodes.GroupAborted), (outcome[0].Kind, outcome[0].ErrorCode));
        Assert.AreEqual(BsyncPushOutcomeKind.Conflict, outcome[1].Kind);
        Assert.IsNull(authority.GetVersion("fresh"));
        Assert.AreEqual(2, authority.ReceiptCount); // the seed and the conflict; the aborted member was not decided

        var incomplete = authority.Push(new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("g3", "fresh", null, Stamped("fresh", "x")) { Group = "grp2", GroupSize = 2 }])).Outcomes;
        Assert.AreEqual(BsyncPushErrorCodes.Invalid, incomplete[0].ErrorCode);

        var retried = authority.Push(new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("g1", "fresh", null, Stamped("fresh", "x")) { Group = "grp", GroupSize = 2 },
            new BsyncPushOperation<Note>("g4", "taken", 1, Stamped("taken", "y")) { Group = "grp", GroupSize = 2 },
        ])).Outcomes;
        AssertEx.All(retried, o => Assert.AreEqual(BsyncPushOutcomeKind.Accepted, o.Kind));
        Assert.AreEqual(authority.GetVersion("fresh") + 1, authority.GetVersion("taken")); // committed together
    }

    [TestMethod(DisplayName = "I19: a restart between settling a member with the server state and parking the rest never uploads the rest alone")]
    public async Task RestartAfterServerWinsKeepsSiblingParked()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "other");
        var client = new TestReplica(server, "client", new BsyncServerWinsConflictHandler<Note>());
        await other.Engine.WriteAsync(Doc("a", "initial"));
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();
        await client.Engine.WriteGroupAsync([Doc("a", "local"), Doc("b", "local")]);
        await other.Engine.WriteAsync(Doc("a", "remote"));
        await other.Engine.SyncAsync();

        // The process dies at the first commit after the member was settled with the server state.
        client.Store.BeforeUpdate = async (_, _, _) =>
        {
            if ((await client.RecordAsync("a")).IsDirty == false && (await client.RecordAsync("b")).IsDirty)
            {
                throw new InjectedFaultException("crash after resolving a");
            }
        };
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.SyncAsync());

        var restarted = new TestReplica(server, "client", new BsyncServerWinsConflictHandler<Note>(), store: client.Store.Inner);
        await restarted.Engine.SyncAsync();

        Assert.IsNull(server.Server.GetVersion("b"), "The rest of the group was committed alone after the restart.");
        Assert.AreEqual(BsyncPushErrorCodes.GroupFailed, (await restarted.RecordAsync("b")).Rejection!.ErrorCode);
    }

    [TestMethod(DisplayName = "I19: without an interruption, settling a member with the server state parks the rest across a restart")]
    public async Task ServerWinsParksSiblingAcrossRestart()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "other");
        var client = new TestReplica(server, "client", new BsyncServerWinsConflictHandler<Note>());
        await other.Engine.WriteAsync(Doc("a", "initial"));
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();
        await client.Engine.WriteGroupAsync([Doc("a", "local"), Doc("b", "local")]);
        await other.Engine.WriteAsync(Doc("a", "remote"));
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();

        var restarted = new TestReplica(server, "client", new BsyncServerWinsConflictHandler<Note>(), store: client.Store.Inner);
        await restarted.Engine.SyncAsync();

        Assert.AreEqual(BsyncPushErrorCodes.GroupFailed, (await restarted.RecordAsync("b")).Rejection!.ErrorCode);
        Assert.IsNull(server.Server.GetVersion("b"));
    }

    [TestMethod(DisplayName = "I04 I19: an answer missing one member's outcome applies nothing of the group; the replay keeps ids, bases, payloads and size, also after a restart")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MissingGroupOutcomeKeepsOperations(bool restart)
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "c");
        await client.Engine.SyncAsync();
        await client.Engine.WriteGroupAsync([Doc("a", "1"), Doc("b", "2")]);
        client.Transport.AfterPush = r => Task.FromResult(r with { Outcomes = [r.Outcomes[0]] });

        var first = await client.Engine.SyncAsync();

        Assert.AreEqual((0, 2), (first.Pushed, first.Deferred)); // the authority committed both, the replica learned nothing
        AssertEx.All(["a", "b"], id => Assert.IsTrue(client.RecordAsync(id).Result.IsDirty));
        var sent = client.Transport.PushLog[0].Operations;
        var replica = client;
        if (restart)
        {
            replica = new TestReplica(server, "c", store: client.Store.Inner);
            await replica.Engine.PullAsync();
        }
        else
        {
            client.Transport.AfterPush = null;
        }

        var second = await replica.Engine.SyncAsync();

        var replay = replica.Transport.PushLog[^1].Operations;
        Assert.HasCount(2, replay);
        foreach (var original in sent)
        {
            var again = replay.Single(o => o.DocumentId == original.DocumentId);
            Assert.AreEqual((original.OperationId, original.BaseVersion, original.Group, original.GroupSize, original.Document.Title, original.Document.UpdatedAt),
                (again.OperationId, again.BaseVersion, again.Group, again.GroupSize, again.Document.Title, again.Document.UpdatedAt));
        }

        Assert.AreEqual(2, second.Pushed);
        AssertEx.All(["a", "b"], id => Assert.IsFalse(replica.RecordAsync(id).Result.IsDirty));
        Assert.AreEqual(2, server.Server.Snapshot().Count); // replayed from the receipts, nothing written twice
    }

    [TestMethod(DisplayName = "I19: a second group that takes a member of an unsent group merges them; the earlier group is never uploaded in part")]
    public async Task OverlappingGroupsMerge()
    {
        var server = InMemorySyncServerRef.Create();
        var replica = new TestReplica(server, "a", options: new BsyncOptions<Note> { ReadyToPush = (n, _) => ValueTask.FromResult(n.Id != "c") });
        await replica.Engine.SyncAsync();
        await replica.Engine.WriteGroupAsync([Doc("a", "order"), Doc("b", "line")]);
        await replica.Engine.WriteGroupAsync([Doc("b", "line v2"), Doc("c", "held")]);

        await replica.Engine.SyncAsync();

        Assert.IsNull(server.Server.GetVersion("a"), "Only a reached the authority from the original a+b group.");
        var group = (await replica.RecordAsync("a")).Group!;
        Assert.AreSequenceEqual(["b", "c", "a"], group.Members);
        AssertEx.All(["b", "c"], id => Assert.AreEqual(group.Id, replica.RecordAsync(id).Result.Group!.Id));

        var ready = new TestReplica(server, "a", store: replica.Store.Inner);
        await ready.Engine.SyncAsync();
        var request = Assert.ContainsSingle(ready.Transport.PushLog);
        Assert.AreEqual(3, request.Operations.Count);
        AssertEx.All(request.Operations, o => Assert.AreEqual((group.Id, 3), (o.Group, o.GroupSize)));
        Assert.AreEqual(3, server.Server.Snapshot().Count);
    }

    [TestMethod(DisplayName = "I19: importing local work skips the whole group when one of its members is skipped")]
    public async Task ImportSkipsWholeGroup()
    {
        var server = InMemorySyncServerRef.Create();
        var source = new TestReplica(server, "source");
        var target = new TestReplica(server, "target");
        await source.Engine.WriteGroupAsync([Doc("order", "o"), Doc("line", "l")]);
        await source.Engine.WriteAsync(Doc("solo", "s"));
        await target.Engine.WriteAsync(Doc("order", "unrelated pending edit"));

        var skipped = await target.Engine.ImportLocalChangesAsync(await source.Engine.ExportLocalChangesAsync());

        Assert.AreSequenceEqual(["line", "order"], skipped.Order(StringComparer.Ordinal));
        Assert.IsNull(await target.Engine.GetAsync("line"));
        Assert.IsTrue((await target.RecordAsync("solo")).IsDirty);
        await target.Engine.SyncAsync();
        Assert.IsNull(server.Server.GetVersion("line"), "Imported only the line and sent it as a group of one.");
        Assert.AreEqual("unrelated pending edit", server.Get("order").Title);
    }

    [TestMethod(DisplayName = "I19: importing a whole group keeps its operations and sends it in one request")]
    public async Task ImportWholeGroup()
    {
        var server = InMemorySyncServerRef.Create();
        var source = new TestReplica(server, "source");
        var target = new TestReplica(server, "target", options: new BsyncOptions<Note> { PushBatchSize = 1 });
        await source.Engine.WriteGroupAsync([Doc("order", "o"), Doc("line", "l")]);

        Assert.IsEmpty(await target.Engine.ImportLocalChangesAsync(await source.Engine.ExportLocalChangesAsync()));
        await target.Engine.SyncAsync();

        var request = Assert.ContainsSingle(target.Transport.PushLog);
        Assert.AreEqual(2, request.Operations.Count);
        Assert.AreEqual(2, server.Server.Snapshot().Count);
    }
}
