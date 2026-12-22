using System.Net;
using System.Security.Claims;
using Bit.Bsync.Tests.Http;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>C1: the client side of sync rules — subscriptions across resets, refusals, evictions and accounts.</summary>
[TestClass]
public sealed class SubscriptionTransportTests
{
    // Notes encode "projects|owner" in the body: rule "project" (authorized by project claims) and rule "mine" (the caller).
    private static readonly BsyncRules<Note> Rules = new BsyncRules<Note>()
        .Add("project", static note => note.Body.Split('|')[0].Split(',', StringSplitOptions.RemoveEmptyEntries), static (caller, project) => caller.Principal.HasClaim("project", project))
        .AddForCaller("mine", static note => note.Body.Split('|') is [_, var owner] && owner.Length > 0 ? owner : null, static caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value);

    private static readonly BsyncSubscription P1 = new("project", "p1");
    private static readonly BsyncSubscription P2 = new("project", "p2");

    private static BsyncInMemorySyncServer<Note> Server()
    {
        var options = NoteJson.ServerOptions();
        return new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            Rules = Rules,
        });
    }

    private static BsyncCallContext Alice(params string[] projects) =>
        new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice"), .. projects.Select(p => new Claim("project", p))], "test")), "team");

    private static readonly BsyncCallContext Admin = Alice("p1", "p2", "p3");

    private static async Task<long> Seed(BsyncInMemorySyncServer<Note> server, string id, string body, long? baseVersion = null, bool deleted = false)
    {
        var outcome = (await new BsyncInProcessTransport<Note>(server, Admin).PushAsync(new BsyncPushRequest<Note>(
            [new BsyncPushOperation<Note>($"seed-{id}-{baseVersion}-{deleted}", id, baseVersion, new Note { Id = id, Title = id, Body = body, Deleted = deleted, UpdatedAt = new BsyncHlcTimestamp(1_000, (int)(baseVersion ?? 0), "server") })]))).Outcomes[0];
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, outcome.Kind, outcome.Message);
        return outcome.Version!.Value;
    }

    // A replica of alice's, whose permissions the test may change, over a shared local store.
    private sealed class Replica
    {
        public Replica(BsyncInMemorySyncServer<Note> server, Func<BsyncCallContext> caller, IBsyncLocalStore<Note>? store = null, BsyncSubscriptions? subscriptions = null, List<int>? also = null)
        {
            Subscriptions = subscriptions ?? new BsyncSubscriptions();
            Node = new TestReplica(
                new InMemorySyncServerRef(server),
                "alice",
                store: store,
                transport: _ => new BsyncSubscriptionTransport<Note>(new CallerTransport(server, caller, also), Subscriptions));
        }

        public BsyncSubscriptions Subscriptions { get; }

        public TestReplica Node { get; }

        public IBsyncLocalStore<Note> Store => Node.Store;

        public async Task<string[]> Local() => [.. (await Node.Engine.QueryAsync()).Select(n => n.Id).Order(StringComparer.Ordinal)];
    }

    private sealed class CallerTransport(BsyncInMemorySyncServer<Note> server, Func<BsyncCallContext> caller, List<int>? also = null) : IBsyncTransport<Note>
    {
        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            also?.Add(request.Also?.Count ?? 0);
            return new BsyncInProcessTransport<Note>(server, caller()).PullAsync(request, cancellationToken);
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            new BsyncInProcessTransport<Note>(server, caller()).PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) =>
            new BsyncInProcessTransport<Note>(server, caller()).StreamAsync(since, cancellationToken);
    }

    [TestMethod(DisplayName = "C1 T32: a reset keeps the replica's subscriptions, also after a restart that lost the pending changes")]
    public async Task ResetKeepsSubscriptions()
    {
        var server = Server();
        await Seed(server, "plan", "p1|bob");
        await Seed(server, "todo", "p2|bob");
        var first = new Replica(server, () => Alice("p1", "p2"));
        first.Subscriptions.Subscribe(P1.Rule, P1.Parameter);
        await first.Node.Engine.SyncAsync();
        CollectionAssert.AreEqual(new[] { "plan" }, await first.Local());

        // The application restarts: nothing is subscribed in memory, the subscriptions live in the stored checkpoint. Then
        // retention purges a delete the replica has not seen, so its next pull is answered reset-required (expired).
        var restarted = new Replica(server, () => Alice("p1", "p2"), first.Store);
        var gone = await Seed(server, "gone", "p1|bob");
        await Seed(server, "gone", "p1|bob", gone, deleted: true);
        server.PurgeTombstones(server.HighestVersion);
        var reset = await restarted.Node.Engine.SyncAsync();

        Assert.IsTrue(reset.ResetPerformed);
        CollectionAssert.AreEqual(new[] { "plan" }, await restarted.Local());
        CollectionAssert.AreEqual(new[] { P1 }, restarted.Subscriptions.Current.ToArray());
        await Seed(server, "later", "p1|bob");
        await restarted.Node.Engine.SyncAsync();
        CollectionAssert.AreEqual(new[] { "later", "plan" }, await restarted.Local());
    }

    [TestMethod(DisplayName = "C1 protocol 8: a replica holds at most MaxSubscriptions subscriptions; more is refused at once, and every pull at the cap is accepted")]
    public async Task SubscriptionCapRefusedEarly()
    {
        var server = Server();
        await Seed(server, "plan", "p1|bob");
        var caller = Alice([.. Enumerable.Range(0, BsyncSubscriptions.MaxSubscriptions + 2).Select(i => $"p{i}")]);
        var also = new List<int>(); // the size of every pull's also
        var replica = new Replica(server, () => caller, also: also);
        BsyncSubscription[] full = [.. Enumerable.Range(0, BsyncSubscriptions.MaxSubscriptions).Select(i => new BsyncSubscription("project", $"p{i}"))];
        replica.Subscriptions.Set(full);

        var extra = new BsyncSubscription("project", $"p{BsyncSubscriptions.MaxSubscriptions}");
        Assert.ThrowsExactly<InvalidOperationException>(() => replica.Subscriptions.Subscribe(extra.Rule, extra.Parameter));
        Assert.ThrowsExactly<ArgumentException>(() => replica.Subscriptions.Set([.. full, extra]));
        Assert.HasCount(BsyncSubscriptions.MaxSubscriptions, replica.Subscriptions.Current);
        replica.Subscriptions.Subscribe(full[0].Rule, full[0].Parameter); // already held: no change, no refusal

        await replica.Node.Engine.SyncAsync();
        Assert.AreEqual(BsyncSubscriptions.MaxSubscriptions - 1, also.Max());
        also.Clear();

        // Swapping one subscription pulls the dropped one as leaving, naming every subscription still held: the server's
        // bound on also (BsyncRules.MaxAlso) accepts that too.
        replica.Subscriptions.Unsubscribe(full[^1].Rule, full[^1].Parameter);
        replica.Subscriptions.Subscribe(extra.Rule, extra.Parameter);
        await replica.Node.Engine.SyncAsync();
        Assert.AreEqual(BsyncSubscriptions.MaxSubscriptions, also[0]);
        CollectionAssert.AreEqual(new[] { "plan" }, await replica.Local());
    }

    [TestMethod(DisplayName = "C1 protocol 8: after a restart, additions beyond the cap made before the first pull are refused at that pull; uploads continue")]
    public async Task SubscriptionCapAfterARestartRefusesTheOverflow()
    {
        var server = Server();
        await Seed(server, "plan", "p1|bob");
        var caller = Alice([.. Enumerable.Range(0, BsyncSubscriptions.MaxSubscriptions + 2).Select(i => $"p{i}")]);
        var first = new Replica(server, () => caller);
        first.Subscriptions.Set([.. Enumerable.Range(0, BsyncSubscriptions.MaxSubscriptions - 1).Select(i => new BsyncSubscription("project", $"p{i}"))]);
        await first.Node.Engine.SyncAsync();

        // The application restarts: what the replica holds lives only in its stored checkpoint until the first pull.
        var restarted = new Replica(server, () => caller, first.Store);
        var fits = new BsyncSubscription("project", $"p{BsyncSubscriptions.MaxSubscriptions - 1}");
        var overflow = new BsyncSubscription("project", $"p{BsyncSubscriptions.MaxSubscriptions}");
        restarted.Subscriptions.Subscribe(fits.Rule, fits.Parameter);
        restarted.Subscriptions.Subscribe(overflow.Rule, overflow.Parameter);
        await restarted.Node.Engine.WriteAsync(new Note { Id = "mine", Body = "p1|alice" });

        await restarted.Node.Engine.SyncAsync();

        Assert.IsTrue(restarted.Node.Transport.PushLog.SelectMany(p => p.Operations).Any(o => o.DocumentId == "mine"), "The local change was not uploaded.");
        Assert.AreSequenceEqual([overflow], restarted.Subscriptions.Refused);
        Assert.HasCount(BsyncSubscriptions.MaxSubscriptions, restarted.Subscriptions.Current);
        Assert.Contains(fits, restarted.Subscriptions.Current);
        Assert.ThrowsExactly<InvalidOperationException>(() => restarted.Subscriptions.Subscribe(overflow.Rule, overflow.Parameter));
    }

    [TestMethod(DisplayName = "C1: leaving a subscription the caller may no longer hold still evicts its documents, through a reset")]
    public async Task RefusedLeavingSubscriptionEvicts()
    {
        var server = Server();
        await Seed(server, "plan", "p1|bob");
        await Seed(server, "todo", "p2|bob");
        string[] projects = ["p1", "p2"];
        var replica = new Replica(server, () => Alice(projects));
        replica.Subscriptions.Subscribe(P1.Rule, P1.Parameter);
        replica.Subscriptions.Subscribe(P2.Rule, P2.Parameter);
        await replica.Node.Engine.SyncAsync();
        CollectionAssert.AreEqual(new[] { "plan", "todo" }, await replica.Local());

        projects = ["p2"]; // alice leaves project p1, and the app drops its subscription before the next sync
        replica.Subscriptions.Unsubscribe(P1.Rule, P1.Parameter);
        var result = await replica.Node.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        CollectionAssert.AreEqual(new[] { "todo" }, await replica.Local());
        CollectionAssert.AreEqual(new[] { P2 }, replica.Subscriptions.Current.ToArray());
    }

    [TestMethod(DisplayName = "C1: once the last subscription is left, the next syncs pull unsubscribed instead of sending the client's own state")]
    public async Task EmptiedSubscriptionsKeepSyncing()
    {
        var server = Server();
        await Seed(server, "plan", "p1|bob");
        await Seed(server, "todo", "p2|bob");
        var replica = new Replica(server, () => Alice("p1", "p2"));
        replica.Subscriptions.Subscribe(P1.Rule, P1.Parameter);
        await replica.Node.Engine.SyncAsync();
        replica.Subscriptions.Unsubscribe(P1.Rule, P1.Parameter);
        await replica.Node.Engine.SyncAsync();
        Assert.IsEmpty(await replica.Local());

        await replica.Node.Engine.SyncAsync(); // used to send "bsync-rules:{...}" to the server: a malformed checkpoint
        replica.Subscriptions.Subscribe(P2.Rule, P2.Parameter);
        await replica.Node.Engine.SyncAsync();

        CollectionAssert.AreEqual(new[] { "todo" }, await replica.Local());
    }

    [TestMethod(DisplayName = "C1: leaving evicts a document that moved out of the subscription while the replica was away")]
    public async Task LeavingEvictsDocumentsThatMovedAway()
    {
        var server = Server();
        var plan = await Seed(server, "plan", "p1|bob");
        await Seed(server, "spec", "p1|bob");
        var replica = new Replica(server, () => Alice("p1", "p2"));
        replica.Subscriptions.Subscribe(P1.Rule, P1.Parameter);
        await replica.Node.Engine.SyncAsync();

        await Seed(server, "plan", "p3|bob", plan); // moved to a project the replica does not hold
        replica.Subscriptions.Unsubscribe(P1.Rule, P1.Parameter);
        await replica.Node.Engine.SyncAsync();

        Assert.IsEmpty(await replica.Local());
    }

    [TestMethod(DisplayName = "C1: each account keeps its own subscription changes and refusals; changes made before any replica opens go to the next one opened, not to one synced in the background")]
    public void SubscriptionsArePerAccount()
    {
        string? active = null;
        var subscriptions = new BsyncSubscriptions { ActiveAccount = () => active };

        subscriptions.Subscribe("mine"); // before any replica is open
        Assert.IsEmpty(subscriptions.Desired("b", [])); // b syncs in the background while no replica is open
        active = "a";
        CollectionAssert.AreEqual(new[] { new BsyncSubscription("mine") }, subscriptions.Desired("a", []).ToArray());
        Assert.IsEmpty(subscriptions.Desired("b", []));

        subscriptions.Set([P1]);
        subscriptions.Refuse("a", P2);
        Assert.AreSequenceEqual([P1], subscriptions.Desired("a", [new BsyncSubscription("mine")]));
        Assert.AreSequenceEqual([P2], subscriptions.Desired("b", [P2])); // b's replica keeps what it holds
        Assert.AreSequenceEqual([P2], subscriptions.Refused);

        active = "b";
        subscriptions.Subscribe(P1.Rule, P1.Parameter);
        Assert.IsEmpty(subscriptions.Refused);
        Assert.AreSequenceEqual([P2, P1], subscriptions.Desired("b", [P2]));
        Assert.AreSequenceEqual([P1], subscriptions.Desired("a", [P1]));
    }

    [TestMethod(DisplayName = "C1: without a session, changes made before any replica opens go to the first account that syncs")]
    public void UnboundSubscriptionsWithoutSession()
    {
        var subscriptions = new BsyncSubscriptions();

        subscriptions.Subscribe("mine");

        Assert.AreSequenceEqual([new BsyncSubscription("mine")], subscriptions.Desired("a", []));
        Assert.IsEmpty(subscriptions.Desired("b", []));
    }

    [TestMethod(DisplayName = "C1 ADR-015: a dirty record hidden when its subscription was left shows again when it is rejoined at the same version, and uploads")]
    public async Task RejoiningAtTheSameVersionRevealsTheHiddenRecord()
    {
        var options = NoteJson.ServerOptions();
        var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            Rules = new BsyncRules<Note>().Add("project", static note => new[] { note.Body }, static (_, _) => true),
        });
        var caller = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test")), "team");
        var subscriptions = new BsyncSubscriptions();
        var a = new TestReplica(new InMemorySyncServerRef(server), "a",
            transport: _ => new BsyncSubscriptionTransport<Note>(new BsyncInProcessTransport<Note>(server, caller), subscriptions));
        subscriptions.Subscribe("project", "p1");
        await a.Engine.WriteAsync(new Note { Id = "d", Body = "p1" });
        await a.Engine.SyncAsync();
        await a.Engine.SyncAsync();
        await a.Engine.WriteAsync(new Note { Id = "d", Body = "p1", Title = "editing" });

        subscriptions.Unsubscribe("project", "p1");
        await a.Engine.PullAsync();
        Assert.IsTrue((await a.RecordAsync("d")).MissingAfterReset);
        Assert.AreEqual(0, await a.Engine.CountLiveAsync());

        subscriptions.Subscribe("project", "p1");
        await a.Engine.SyncAsync();
        await a.Engine.SyncAsync();

        var record = await a.RecordAsync("d");
        Assert.AreEqual((false, false), (record.IsDirty, record.MissingAfterReset));
        Assert.AreEqual(1, await a.Engine.CountLiveAsync());
        Assert.AreEqual("editing", server.Snapshot().Single().Title);
    }

    [TestMethod(DisplayName = "C3: a batched push whose caller stopped before the batch left is never sent; one already sent is aborted before the caller returns")]
    public async Task StoppedBatchPushesDoNotOutliveTheirCaller()
    {
        var handler = new HoldingHandler();
        var batch = new BsyncHttpPullBatch(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") }, SyncTestHost.SchemaId) { Window = TimeSpan.FromMilliseconds(200) };
        var request = new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op", "doc", null, new Note { Id = "doc" })]);

        using (var stop = new CancellationTokenSource())
        {
            var queued = batch.PushAsync("notes", request, SyncTestHost.Json.PushRequest, stop.Token);
            await stop.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => queued);
        }

        await Task.Delay(500);
        Assert.AreEqual(0, handler.Sent);

        using (var stop = new CancellationTokenSource())
        {
            var sent = batch.PushAsync("notes", request, SyncTestHost.Json.PushRequest, stop.Token);
            await handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await stop.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => sent);
            Assert.IsTrue(handler.Aborted.Task.IsCompleted, "The caller returned while its request was still on the wire.");
        }

        Assert.AreEqual(1, handler.Sent);
    }

    private sealed class HoldingHandler : HttpMessageHandler
    {
        private int _sent;

        public int Sent => Volatile.Read(ref _sent);

        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Aborted { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _sent);
            Entered.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            finally
            {
                Aborted.TrySetResult();
            }

            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
