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
        var client = new TestReplica(server, "client");
        await client.Engine.WriteGroupAsync([Doc("a", "1"), Doc("b", "2")]);

        var pushOnly = await client.Engine.PushAsync();
        Assert.AreEqual(0, pushOnly.Pushed);
        Assert.IsTrue(pushOnly.HasRemainingWork);

        Assert.AreEqual(2, (await client.Engine.SyncAsync()).Pushed);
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
}
