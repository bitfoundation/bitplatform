using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>Task C3: one coordinator for many collections.</summary>
[TestClass]
public sealed class CoordinatorTests
{
    private static readonly BsyncEndpointOptions Options = new()
    {
        SupportedSchemas = new HashSet<string>([SyncTestHost.SchemaId], StringComparer.Ordinal),
        ResolveScope = http => http.User.FindFirst("tenant")?.Value,
    };

    private static BsyncInMemorySyncServer<Note> Server(IBsyncWriteHandler<Note>? handler = null)
    {
        var options = NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance);
        return new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            WriteHandler = handler,
        });
    }

    private static async Task<(WebApplication App, Func<int> HintRequests, Func<int> CollectionHintRequests)> HostAsync(IReadOnlyDictionary<string, BsyncInMemorySyncServer<Note>> servers, bool multiplexed, BsyncEndpointOptions? options = null)
    {
        options ??= Options;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        var app = builder.Build();
        var shared = 0;
        var perCollection = 0;
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.Value is { } path && path.EndsWith("/hints", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref path.Contains("/collections/", StringComparison.Ordinal) ? ref perCollection : ref shared);
            }

            await next();
        });
        app.UseAuthentication();
        app.UseAuthorization();
        if (multiplexed)
        {
            app.MapBitBsyncCollections(options, group =>
            {
                foreach (var (name, server) in servers)
                {
                    group.Add(name, server, SyncTestHost.Json);
                }
            }).RequireAuthorization();
        }
        else
        {
            foreach (var (name, server) in servers)
            {
                app.MapBitBsyncCollection(name, server, SyncTestHost.Json, options).RequireAuthorization();
            }
        }

        await app.StartAsync();
        return (app, () => Volatile.Read(ref shared), () => Volatile.Read(ref perCollection));
    }

    private static HttpClient Client(WebApplication app)
    {
        var client = app.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        return client;
    }

    private static BsyncSession<Note> Session(BsyncCoordinator coordinator, string name, Func<IBsyncTransport<Note>> transport, int priority = 0, IReadOnlyList<string>? dependsOn = null, bool hints = false) =>
        new(SessionOptions(coordinator, name, transport, priority, dependsOn, hints));

    private static BsyncSessionOptions<Note> SessionOptions(BsyncCoordinator coordinator, string name, Func<IBsyncTransport<Note>> transport, int priority = 0, IReadOnlyList<string>? dependsOn = null, bool hints = false) =>
        new()
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), $"node-{name}")),
            CreateTransport = _ => transport(),
            Interval = TimeSpan.FromMinutes(10),
            MinBackoff = TimeSpan.FromMilliseconds(50),
            MaxBackoff = TimeSpan.FromMilliseconds(500),
            LiveHints = hints,
            Coordination = new BsyncCoordination(coordinator, name, priority, dependsOn),
        };

    private static async Task WaitUntil(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.IsTrue(DateTime.UtcNow < deadline, $"Timed out waiting for: {what}");
            await Task.Delay(20);
        }
    }

    [TestMethod(DisplayName = "C3 I04 I14: fifteen collections pull in one batch request once the server offers it; a reset in one collection reaches only that collection")]
    public async Task PullsAreBatched()
    {
        var servers = Enumerable.Range(0, 15).ToDictionary(i => $"c{i:00}", _ => Server());
        foreach (var (name, server) in servers)
        {
            await new BsyncInProcessTransport<Note>(server, new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), "team"))
                .PushAsync(new BsyncPushRequest<Note>([new BsyncPushOperation<Note>($"op-{name}", $"doc-{name}", null, new Note { Id = $"doc-{name}", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "w") })]));
        }

        var (app, _, _) = await HostAsync(servers, multiplexed: true);
        await using var _ = app;
        var pulls = 0;
        var http = new HttpClient(new CountingHandler(() => Interlocked.Increment(ref pulls), app.GetTestServer().CreateHandler())) { BaseAddress = app.GetTestServer().BaseAddress };
        http.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        http.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        var batch = new BsyncHttpPullBatch(http, SyncTestHost.SchemaId) { Window = TimeSpan.FromMilliseconds(50) };
        var engines = servers.Keys.ToDictionary(
            name => name,
            name => new BsyncEngine<Note>(
                new BsyncInMemoryLocalStore<Note>(NoteJson.Clone),
                new BsyncHttpSyncTransport<Note>(http, new BsyncHttpSyncTransportOptions { Collection = name, SchemaId = SyncTestHost.SchemaId, PullBatch = batch }, SyncTestHost.Json),
                new BsyncHybridLogicalClock($"n-{name}"),
                NoteJson.Clone));

        await Task.WhenAll(engines.Values.Select(e => e.PullAsync())); // single pulls: the servers advertise pull-batch
        var single = Volatile.Read(ref pulls);
        foreach (var (name, server) in servers.Where(s => s.Key != "c00"))
        {
            await new BsyncInProcessTransport<Note>(server, new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), "team"))
                .PushAsync(new BsyncPushRequest<Note>([new BsyncPushOperation<Note>($"op2-{name}", $"more-{name}", null, new Note { Id = $"more-{name}", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "w") })]));
        }

        // c00 purges past the replica's checkpoint, so it answers reset-required (expired) within the batch.
        var c00 = new BsyncInProcessTransport<Note>(servers["c00"], new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), "team"));
        await c00.PushAsync(new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-gone", "gone", null, new Note { Id = "gone", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "w") })]));
        await c00.PushAsync(new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-gone2", "gone", servers["c00"].GetVersion("gone"), new Note { Id = "gone", Deleted = true, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 1, "w") })]));
        servers["c00"].PurgeTombstones(servers["c00"].HighestVersion);
        var results = await Task.WhenAll(engines.Values.Select(e => e.PullAsync()));

        Assert.AreEqual(15, single);
        Assert.IsInRange(1, 3, Volatile.Read(ref pulls) - single); // a batch or two, not fifteen requests
        Assert.IsInRange(1, 3, batch.Requests);
        Assert.AreEqual(14, results.Count(r => r.Pulled == 1 && !r.ResetPerformed));
        Assert.ContainsSingle(r => r.ResetPerformed, results);
        AssertEx.All(engines.Where(e => e.Key != "c00"), e => Assert.AreEqual(2, e.Value.QueryAsync().Result.Count));
    }

    [TestMethod(DisplayName = "C3 I04: fifteen collections push in one batch request once the server offers it, each decided on its own")]
    public async Task PushesAreBatched()
    {
        var servers = Enumerable.Range(0, 15).ToDictionary(i => $"c{i:00}", _ => Server());
        var (app, _, _) = await HostAsync(servers, multiplexed: true);
        await using var _ = app;
        var requests = 0;
        var http = new HttpClient(new CountingHandler(() => Interlocked.Increment(ref requests), app.GetTestServer().CreateHandler())) { BaseAddress = app.GetTestServer().BaseAddress };
        http.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        http.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        var batch = new BsyncHttpPullBatch(http, SyncTestHost.SchemaId) { Window = TimeSpan.FromMilliseconds(50) };
        var engines = servers.Keys.ToDictionary(
            name => name,
            name => new BsyncEngine<Note>(
                new BsyncInMemoryLocalStore<Note>(NoteJson.Clone),
                new BsyncHttpSyncTransport<Note>(http, new BsyncHttpSyncTransportOptions { Collection = name, SchemaId = SyncTestHost.SchemaId, PullBatch = batch }, SyncTestHost.Json),
                new BsyncHybridLogicalClock($"n-{name}", BsyncSystemPhysicalClock.Instance),
                NoteJson.Clone));
        await Task.WhenAll(engines.Values.Select(e => e.PullAsync())); // the servers advertise push-batch
        foreach (var (name, engine) in engines)
        {
            await engine.WriteAsync(new Note { Id = $"doc-{name}", Title = name });
        }

        var before = Volatile.Read(ref requests);
        var results = await Task.WhenAll(engines.Values.Select(e => e.PushAsync()));

        Assert.IsInRange(1, 3, Volatile.Read(ref requests) - before); // a batch or two, not fifteen requests
        Assert.IsInRange(1, 3, batch.PushRequests);
        AssertEx.All(results, r => Assert.AreEqual(1, r.Pushed));
        AssertEx.All(servers, s => Assert.IsNotNull(s.Value.GetVersion($"doc-{s.Key}")));
    }

    [TestMethod(DisplayName = "C3: pushes that fit one by one but not together are sent one by one when their batch is too large")]
    public async Task TooLargeBatchFallsBackToSinglePushes()
    {
        var servers = Enumerable.Range(0, 3).ToDictionary(i => $"c{i}", _ => Server());
        var (app, _, _) = await HostAsync(servers, multiplexed: true, new BsyncEndpointOptions
        {
            SupportedSchemas = Options.SupportedSchemas,
            ResolveScope = Options.ResolveScope,
            MaxRequestBodyBytes = 64 * 1024,
        });
        await using var _ = app;
        var http = Client(app);
        var batch = new BsyncHttpPullBatch(http, SyncTestHost.SchemaId) { Window = TimeSpan.FromMilliseconds(50) };
        var engines = servers.Keys.ToDictionary(
            name => name,
            name => new BsyncEngine<Note>(
                new BsyncInMemoryLocalStore<Note>(NoteJson.Clone),
                new BsyncHttpSyncTransport<Note>(http, new BsyncHttpSyncTransportOptions { Collection = name, SchemaId = SyncTestHost.SchemaId, PullBatch = batch }, SyncTestHost.Json),
                new BsyncHybridLogicalClock($"n-{name}", BsyncSystemPhysicalClock.Instance),
                NoteJson.Clone));
        await Task.WhenAll(engines.Values.Select(e => e.PullAsync())); // the servers advertise push-batch
        foreach (var (name, engine) in engines)
        {
            await engine.WriteAsync(new Note { Id = $"doc-{name}", Title = new string('x', 30 * 1024) }); // about 30 KB each, 90 KB together
        }

        var results = await Task.WhenAll(engines.Values.Select(e => e.PushAsync()));

        AssertEx.All(results, r => Assert.AreEqual(1, r.Pushed));
        AssertEx.All(results, r => Assert.AreEqual(0, r.Rejected));
        AssertEx.All(servers, s => Assert.IsNotNull(s.Value.GetVersion($"doc-{s.Key}")));
    }

    [TestMethod(DisplayName = "C3: a server without pull batches (collections mapped one by one) is pulled per collection")]
    public async Task NoBatchAgainstOlderServers()
    {
        var servers = Enumerable.Range(0, 3).ToDictionary(i => $"c{i:00}", _ => Server());
        var (app, _, _) = await HostAsync(servers, multiplexed: false);
        await using var _ = app;
        var http = Client(app);
        var batch = new BsyncHttpPullBatch(http, SyncTestHost.SchemaId);
        var engines = servers.Keys.Select(name => new BsyncEngine<Note>(
            new BsyncInMemoryLocalStore<Note>(NoteJson.Clone),
            new BsyncHttpSyncTransport<Note>(http, new BsyncHttpSyncTransportOptions { Collection = name, SchemaId = SyncTestHost.SchemaId, PullBatch = batch }, SyncTestHost.Json),
            new BsyncHybridLogicalClock($"n-{name}"),
            NoteJson.Clone)).ToList();

        await Task.WhenAll(engines.Select(e => e.PullAsync()));
        await Task.WhenAll(engines.Select(e => e.PullAsync()));

        Assert.AreEqual(0, batch.Requests);
    }

    /// <summary>Counts pull requests (single and batched) on their way to the test server.</summary>
    private sealed class CountingHandler(Action counted, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/pull", StringComparison.Ordinal) || request.RequestUri.AbsolutePath.EndsWith("/push", StringComparison.Ordinal))
            {
                counted();
            }

            return base.SendAsync(request, cancellationToken);
        }
    }

    [TestMethod(DisplayName = "C3 I13: fifteen collections share one hint stream, and a commit wakes only its collection")]
    public async Task FifteenCollectionsOneStream()
    {
        var servers = Enumerable.Range(0, 15).ToDictionary(i => $"c{i:00}", _ => Server());
        var (app, shared, perCollection) = await HostAsync(servers, multiplexed: true);
        await using var _ = app;
        var http = Client(app);
        await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions { Hints = BsyncHttpSyncHints.Multiplexed(_ => http, SyncTestHost.SchemaId) });
        var sessions = servers.Keys.Select(name => Session(coordinator, name, () => new BsyncHttpSyncTransport<Note>(http, new BsyncHttpSyncTransportOptions { Collection = name, SchemaId = SyncTestHost.SchemaId }, SyncTestHost.Json), hints: true)).ToList();
        try
        {
            foreach (var session in sessions)
            {
                await session.GetEngineAsync("alice");
            }

            await WaitUntil(() => coordinator.Status.State == BsyncState.Synced && coordinator.Status.Collections.Count == 15, "all synced");
            servers["c07"].Push(new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), "team"), new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "news", null, new Note { Id = "news", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "s") })]));
            var c07 = await sessions[7].GetEngineAsync("alice");
            await WaitUntil(() => c07.GetAsync("news").Result is not null, "the hinted collection pulled the change");

            Assert.AreEqual(1, shared());
            Assert.AreEqual(0, perCollection());
        }
        finally
        {
            foreach (var session in sessions)
            {
                await session.DisposeAsync();
            }
        }
    }

    [TestMethod(DisplayName = "C3 I13: against a server without the shared stream, each collection keeps its own")]
    public async Task OldServerFallsBack()
    {
        var servers = Enumerable.Range(0, 3).ToDictionary(i => $"c{i}", _ => Server());
        var (app, _, perCollection) = await HostAsync(servers, multiplexed: false);
        await using var __ = app;
        var http = Client(app);
        await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions { Hints = BsyncHttpSyncHints.Multiplexed(_ => http, SyncTestHost.SchemaId) });
        var sessions = servers.Keys.Select(name => Session(coordinator, name, () => new BsyncHttpSyncTransport<Note>(http, new BsyncHttpSyncTransportOptions { Collection = name, SchemaId = SyncTestHost.SchemaId }, SyncTestHost.Json), hints: true)).ToList();
        try
        {
            foreach (var session in sessions)
            {
                await session.GetEngineAsync("alice");
            }

            await WaitUntil(() => perCollection() >= 3, "one stream per collection");
        }
        finally
        {
            foreach (var session in sessions)
            {
                await session.DisposeAsync();
            }
        }
    }

    /// <summary>Rejects (terminally) a line whose order, named in its body, is not on the orders server.</summary>
    private sealed class OrderRequired(BsyncInMemorySyncServer<Note> orders) : IBsyncWriteHandler<Note>
    {
        public ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken) =>
            ValueTask.FromResult(orders.GetVersion(write.Submitted.Body) is null
                ? BsyncWriteDecision<Note>.Reject("order-missing")
                : BsyncWriteDecision<Note>.Accept(write.Submitted));
    }

    [TestMethod(DisplayName = "C3 I19: a child created before its parent is never rejected when the coordinator knows the dependency")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ParentsPushFirst(bool declareDependency)
    {
        var orders = Server();
        var lines = Server(new OrderRequired(orders));
        await using var coordinator = new BsyncCoordinator();
        await using var orderSession = Session(coordinator, "orders", () => new BsyncInProcessTransport<Note>(orders));
        await using var lineSession = Session(coordinator, "lines", () => new BsyncInProcessTransport<Note>(lines), dependsOn: declareDependency ? ["orders"] : null);
        var orderCollection = new BsyncLocalSyncCollection<Note>(orderSession, _ => Task.FromResult("alice"));
        var lineCollection = new BsyncLocalSyncCollection<Note>(lineSession, _ => Task.FromResult("alice"));
        await orderCollection.QueryAsync();
        await lineCollection.QueryAsync();
        await WaitUntil(() => coordinator.Status.State == BsyncState.Synced, "started");

        // Offline: the line is written before its order. When the app is back online, the child's session runs first.
        coordinator.Pause();
        await lineCollection.SaveAsync(new Note { Id = "line-1", Body = "order-1" });
        await orderCollection.SaveAsync(new Note { Id = "order-1" });
        lineSession.Resume();
        if (declareDependency)
        {
            await WaitUntil(() => lines.GetVersion("line-1") is not null, "line accepted");
            Assert.IsNull((await lineCollection.GetItemStatusAsync("line-1"))!.Detail);
        }
        else
        {
            await WaitUntil(() => lineCollection.GetItemStatusAsync("line-1").Result!.State == BsyncItemState.Rejected, "line rejected without the dependency");
        }

        orderSession.Resume();
    }

    private sealed class OrderAwaited(BsyncInMemorySyncServer<Note> orders) : IBsyncWriteHandler<Note>
    {
        public ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken) =>
            ValueTask.FromResult(orders.GetVersion(write.Submitted.Body) is null
                ? BsyncWriteDecision<Note>.RetryLater(BsyncPushErrorCodes.DependencyMissing)
                : BsyncWriteDecision<Note>.Accept(write.Submitted));
    }

    [TestMethod(DisplayName = "C3 I19: parent-first order is best effort: a held parent does not hold its child, and a server that needs the parent defers the child until it arrives")]
    public async Task HeldParentDoesNotHoldItsChild()
    {
        var orders = Server();
        var lines = Server(new OrderAwaited(orders));
        var hold = true;
        await using var coordinator = new BsyncCoordinator();
        await using var orderSession = new BsyncSession<Note>(SessionOptions(coordinator, "orders", () => new BsyncInProcessTransport<Note>(orders)) with
        {
            EngineOptions = new BsyncOptions<Note> { ReadyToPush = (_, _) => ValueTask.FromResult(!Volatile.Read(ref hold)) },
        });
        await using var lineSession = Session(coordinator, "lines", () => new BsyncInProcessTransport<Note>(lines), dependsOn: ["orders"]);
        var orderCollection = new BsyncLocalSyncCollection<Note>(orderSession, _ => Task.FromResult("alice"));
        var lineCollection = new BsyncLocalSyncCollection<Note>(lineSession, _ => Task.FromResult("alice"));
        await orderCollection.SaveAsync(new Note { Id = "order-1" });
        await lineCollection.SaveAsync(new Note { Id = "line-1", Body = "order-1" });

        var held = await lineSession.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromSeconds(1));

        // The line was sent although its order could not be (best effort); the server deferred it, so nothing arrived first.
        Assert.IsFalse(held.Reached);
        Assert.IsGreaterThan(0, held.Work.Deferred);
        Assert.IsNull(orders.GetVersion("order-1"));
        Assert.IsNull(lines.GetVersion("line-1"), "The line was committed before the order.");
        Assert.AreEqual(BsyncItemState.Pending, (await lineCollection.GetItemStatusAsync("line-1"))!.State);

        Volatile.Write(ref hold, false);
        orderSession.RequestSync();
        await WaitUntil(() => orders.GetVersion("order-1") is not null, "order accepted");
        lineSession.RequestSync();
        Assert.IsTrue((await lineSession.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        Assert.IsNotNull(lines.GetVersion("line-1"));
    }

    [TestMethod(DisplayName = "C4: a coordinator wait accepts only coordinated names, and a goal no collection evaluates is not reached")]
    public async Task GoalOverUnknownCollections()
    {
        await using var coordinator = new BsyncCoordinator();
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => coordinator.SyncAsync(BsyncGoal.Accepted("d", 3), TimeSpan.FromSeconds(1), ["orders"]));
        var none = await coordinator.SyncAsync(BsyncGoal.Accepted("d", 3), TimeSpan.FromSeconds(1));
        Assert.IsFalse(none.Reached, "No collection evaluated this goal.");
        Assert.IsFalse(none.HasObservation);
        Assert.AreSequenceEqual([new BsyncDocumentRevision("d", 3)], none.Unaccepted);

        await using var notes = Session(coordinator, "notes", () => new BsyncInProcessTransport<Note>(Server()));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => coordinator.SyncAsync(BsyncGoal.Background, TimeSpan.FromSeconds(1), ["notes", "orders"]));
        Assert.IsFalse((await coordinator.SyncAsync(BsyncGoal.Background, TimeSpan.FromSeconds(1), [])).Reached);
    }

    [TestMethod(DisplayName = "C4: a coordinator wait gives each collection only its own revisions; the same id in another collection never counts")]
    public async Task GoalRevisionsNameTheirCollection()
    {
        var orders = Server();
        var lines = Server();
        await using var coordinator = new BsyncCoordinator();
        await using var orderSession = new BsyncSession<Note>(SessionOptions(coordinator, "orders", () => new BsyncInProcessTransport<Note>(orders)) with
        {
            EngineOptions = new BsyncOptions<Note> { ReadyToPush = (_, _) => ValueTask.FromResult(false) }, // held: never uploaded
        });
        await using var lineSession = Session(coordinator, "lines", () => new BsyncInProcessTransport<Note>(lines));
        var order = await (await orderSession.GetEngineAsync("alice")).WriteAsync(new Note { Id = "doc" });
        var line = await (await lineSession.GetEngineAsync("alice")).WriteAsync(new Note { Id = "doc" });

        var lineAccepted = await coordinator.SyncAsync(BsyncGoal.Accepted("lines", "doc", line.LocalRevision), TimeSpan.FromSeconds(5));
        Assert.IsTrue(lineAccepted.Reached, "The orders collection evaluated the lines collection's revision.");
        Assert.IsNotNull(lines.GetVersion("doc"));

        var orderAccepted = await coordinator.SyncAsync(BsyncGoal.Accepted("orders", "doc", order.LocalRevision), TimeSpan.FromMilliseconds(300));
        Assert.IsFalse(orderAccepted.Reached, "The lines collection's acceptance of its own 'doc' counted for the orders collection.");
        Assert.AreSequenceEqual([new BsyncDocumentRevision("doc", order.LocalRevision) { Collection = "orders" }], orderAccepted.Unaccepted);

        // A revision must name its collection when the wait covers several, and only a collection the wait covers.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => coordinator.SyncAsync(BsyncGoal.Accepted("doc", line.LocalRevision), TimeSpan.FromSeconds(1)));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => coordinator.SyncAsync(BsyncGoal.Accepted("lines", "doc", line.LocalRevision), TimeSpan.FromSeconds(1), ["orders"]));
        Assert.IsTrue((await coordinator.SyncAsync(BsyncGoal.Accepted("doc", line.LocalRevision), TimeSpan.FromSeconds(5), ["lines"])).Reached);
        var both = await coordinator.SyncAsync(BsyncGoal.Accepted("lines", "doc", line.LocalRevision).And(BsyncGoal.Accepted("orders", "doc", order.LocalRevision)), TimeSpan.FromMilliseconds(300));
        Assert.IsFalse(both.Reached);
        Assert.AreSequenceEqual([new BsyncDocumentRevision("doc", order.LocalRevision) { Collection = "orders" }], both.Unaccepted);

        // A session's own wait refuses another collection's revision.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => lineSession.SyncAsync("alice", BsyncGoal.Accepted("orders", "doc", order.LocalRevision), TimeSpan.FromSeconds(1)));
        Assert.IsTrue((await lineSession.SyncAsync("alice", BsyncGoal.Accepted("lines", "doc", line.LocalRevision), TimeSpan.FromSeconds(5))).Reached);
    }

    [TestMethod(DisplayName = "C4: a coordinator wait for one collection's revisions does not need the other collections' replicas open")]
    public async Task GoalSkipsCollectionsWithNothingToWaitFor()
    {
        var lines = Server();
        await using var coordinator = new BsyncCoordinator();
        await using var orderSession = Session(coordinator, "orders", () => new BsyncInProcessTransport<Note>(Server())); // never opened
        await using var lineSession = Session(coordinator, "lines", () => new BsyncInProcessTransport<Note>(lines));
        var line = await (await lineSession.GetEngineAsync("alice")).WriteAsync(new Note { Id = "doc" });

        var accepted = await coordinator.SyncAsync(BsyncGoal.Accepted("lines", "doc", line.LocalRevision), TimeSpan.FromSeconds(5));

        Assert.IsTrue(accepted.Reached);
        Assert.IsNotNull(lines.GetVersion("doc"));
        // A part every collection evaluates still needs each replica.
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => coordinator.SyncAsync(BsyncGoal.Background, TimeSpan.FromSeconds(1)));
    }

    [TestMethod(DisplayName = "C3 I19: a failing collection does not starve the others, and the aggregate status names it")]
    public async Task FailingCollectionIsNamed()
    {
        await using var coordinator = new BsyncCoordinator(new BsyncCoordinatorOptions { MaxConcurrency = 1 });
        var good = new[] { Server(), Server() };
        await using var a = Session(coordinator, "a", () => new BsyncInProcessTransport<Note>(good[0]));
        await using var bad = Session(coordinator, "bad", () => new FailingTransport());
        await using var b = Session(coordinator, "b", () => new BsyncInProcessTransport<Note>(good[1]));
        var notes = new[] { a, bad, b }.Select(s => new BsyncLocalSyncCollection<Note>(s, _ => Task.FromResult("alice"))).ToList();
        foreach (var collection in notes)
        {
            await collection.SaveAsync(new Note { Id = "n1" });
        }

        await WaitUntil(() => good.All(s => s.GetVersion("n1") is not null), "the healthy collections synced");
        await WaitUntil(() => coordinator.Status.State == BsyncState.AttentionRequired, "attention");

        Assert.Contains("bad:", coordinator.Status.Detail!, StringComparison.Ordinal);
        Assert.DoesNotContain("a:", coordinator.Status.Detail!, StringComparison.Ordinal);
        Assert.AreEqual(BsyncState.Synced, coordinator.Status.Collections["a"].State);
        Assert.AreEqual(1, coordinator.Status.Pending);
    }

    [TestMethod(DisplayName = "C3 I13: the host bridge wakes a collection from the application's own real-time hub")]
    public async Task HostBridge()
    {
        var server = Server();
        await using var coordinator = new BsyncCoordinator();
        var pulls = 0;
        await using var session = Session(coordinator, "orders", () => new CountingPulls(new BsyncInProcessTransport<Note>(server), () => Interlocked.Increment(ref pulls)));
        await session.GetEngineAsync("alice");
        await WaitUntil(() => coordinator.Status.State == BsyncState.Synced, "synced");
        var before = Volatile.Read(ref pulls);

        coordinator.Hint("orders"); // for example from a SignalR handler: hub.On<string>("changed", coordinator.Hint)
        coordinator.Hint("unknown");

        await WaitUntil(() => Volatile.Read(ref pulls) > before, "hinted sync");
    }

    private sealed class FailingTransport : IBsyncTransport<Note>
    {
        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            throw new BsyncTransportException(BsyncErrorCodes.Forbidden, "This collection is closed.", isTransient: false);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            throw new BsyncTransportException(BsyncErrorCodes.Forbidden, "This collection is closed.", isTransient: false);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class CountingPulls(IBsyncTransport<Note> inner, Action onPull) : IBsyncTransport<Note>
    {
        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            onPull();
            return inner.PullAsync(request, cancellationToken);
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) => inner.PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => inner.StreamAsync(since, cancellationToken);
    }
}
