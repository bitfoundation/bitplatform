using System.Collections.Concurrent;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// I24: the builder's sessions switch account lazily, while the application's one HTTP client attaches the signed-in user's
/// credentials. A session nobody used since the switch must never send its account's work with the next account's
/// credentials, so neither its pushes land in the other scope nor the other scope's pages in its replica.
/// </summary>
[TestClass]
public sealed class AccountSwitchTests
{
    /// <summary>The application's credential handler: it attaches whoever is signed in now, and records what it sent.</summary>
    private sealed class SignedInCredentials(Func<string> signedIn, Func<string?> replicating, ConcurrentQueue<(string? Replicating, string? Stamped, string User)> sent) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var user = signedIn();
            request.Options.TryGetValue(BsyncHttpSyncTransportOptions.AccountOption, out var stamped);
            sent.Enqueue((replicating(), stamped, user));
            request.Headers.Add(TestAuthHandler.UserHeader, user);
            request.Headers.Add(TestAuthHandler.TenantHeader, "tenant-" + user);
            return base.SendAsync(request, cancellationToken);
        }
    }

    [TestMethod(DisplayName = "I24: a session still on the previous account sends nothing with the next account's credentials and closes")]
    public async Task StaleSessionNeverSendsWithTheNextAccountsCredentials()
    {
        var scopes = new ConcurrentDictionary<string, BsyncInMemorySyncServer<Note>>(StringComparer.Ordinal);
        await using var host = await SyncTestHost.StartAsync(
            new BsyncScopedAuthority<Note>(scope => scopes.GetOrAdd(scope, _ => new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions())), new BsyncAuthorityLimits(1000, 1000)),
            requireAuthentication: true);
        var signedIn = "alice";
        var sent = new ConcurrentQueue<(string? Replicating, string? Stamped, string User)>();
        ServiceProvider? provider = null;
        var client = new HttpClient(new SignedInCredentials(() => Volatile.Read(ref signedIn), () => provider?.GetService<BsyncSession<Note>>()?.Account, sent)
        {
            InnerHandler = host.Handler(),
        }) { BaseAddress = host.BaseAddress };
        var services = new ServiceCollection();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(host.BaseAddress, _ => client)
            .UseInMemory()
            .UseAccount((_, _) => Task.FromResult(Volatile.Read(ref signedIn)))
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with
            {
                Interval = TimeSpan.FromMilliseconds(50),
                LiveHints = false,
            }));
        await using (provider = services.BuildServiceProvider())
        {
            var notes = provider.GetRequiredService<IBsyncCollection<Note>>();
            var session = provider.GetRequiredService<BsyncSession<Note>>();
            await notes.SaveAsync(new Note { Id = "a1", Title = "alice's" });
            for (var attempt = 0; attempt < 250 && !(scopes.TryGetValue("tenant-alice", out var alice) && alice.Snapshot().Count == 1); attempt++)
            {
                await Task.Delay(20);
            }

            Assert.AreEqual(1, scopes["tenant-alice"].Snapshot().Count);

            // Bob signs in; nothing touches the collection, so its session still holds Alice's replica and keeps its interval.
            Volatile.Write(ref signedIn, "bob");
            for (var attempt = 0; attempt < 250 && session.Account is not null; attempt++)
            {
                await Task.Delay(20);
            }

            Assert.IsFalse(sent.Any(s => s.Replicating == "alice" && s.User != "alice"), "Alice's session sent with Bob's credentials.");
            Assert.IsNull(session.Account); // Alice's replication stopped on its own

            await notes.SaveAsync(new Note { Id = "b1", Title = "bob's" });
            for (var attempt = 0; attempt < 250 && !(scopes.TryGetValue("tenant-bob", out var bob) && bob.Snapshot().Count == 1); attempt++)
            {
                await Task.Delay(20);
            }

            Assert.AreEqual("b1", Assert.ContainsSingle(scopes["tenant-bob"].Snapshot()).Id);
            Assert.AreEqual("a1", Assert.ContainsSingle(scopes["tenant-alice"].Snapshot()).Id);
            Assert.IsTrue(sent.All(s => s.Stamped == s.Replicating), "Every request names the account it replicates for.");
        }
    }

    [TestMethod(DisplayName = "I24: UseHttp with a client per account asks for the client of the account a replica opens for")]
    public async Task ClientPerAccount()
    {
        var asked = new ConcurrentQueue<string>();
        var signedIn = "alice";
        var services = new ServiceCollection();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(new Uri("http://localhost/"), (_, account) =>
            {
                asked.Enqueue(account);
                return new HttpClient(new RefusingHandler()) { BaseAddress = new Uri("http://localhost/") };
            })
            .UseInMemory()
            .UseAccount((_, _) => Task.FromResult(signedIn))
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { Interval = TimeSpan.FromHours(1), LiveHints = false }));
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();
        await notes.SaveAsync(new Note { Id = "a1" });
        signedIn = "bob";
        await notes.SaveAsync(new Note { Id = "b1" });
        for (var attempt = 0; attempt < 250 && asked.Count < 2; attempt++)
        {
            await Task.Delay(20);
        }

        CollectionAssert.AreEqual(new[] { "alice", "bob" }, asked.ToArray());
    }

    /// <summary>An in-process server with sync rules, reached as each account (every account may hold project p1).</summary>
    private sealed class InProcessRules(BsyncInMemorySyncServer<Note> server) : IBsyncClientTransport
    {
        public IBsyncTransport<TDocument> Create<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, string account, string schemaId)
            where TDocument : class, IBsyncEntity =>
            (IBsyncTransport<TDocument>)(object)new BsyncInProcessTransport<Note>(server, Caller(account));
    }

    private static BsyncCallContext Caller(string account) =>
        new(new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([new("project", "p1"), new(System.Security.Claims.ClaimTypes.Name, account)], "test")), "team");

    /// <summary>Replicas that outlive their session, as on a device: an account's replica opens again with its documents.</summary>
    private sealed class KeptReplicas : IBsyncClientStorage
    {
        private readonly ConcurrentDictionary<string, BsyncInMemoryLocalStore<Note>> _stores = new(StringComparer.Ordinal);

        public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
            where TDocument : class, IBsyncEntity =>
            options with
            {
                Host = "memory",
                OpenReplica = (account, _) => Task.FromResult((BsyncLocalReplica<TDocument>)(object)new BsyncLocalReplica<Note>(_stores.GetOrAdd(account, _ => new BsyncInMemoryLocalStore<Note>(NoteJson.Clone)), account)),
            };
    }

    [TestMethod(DisplayName = "I24 C1: the account guard's refusal (another account signed in, or a resolver that failed) is no refused subscription: nothing is purged and the subscriptions stay")]
    [DataRow(false, DisplayName = "another account signed in")]
    [DataRow(true, DisplayName = "the resolver failed")]
    public async Task GuardRefusalKeepsSubscriptionsAndDocuments(bool resolverFails)
    {
        var p1 = new BsyncSubscription("project", "p1");
        var serverOptions = NoteJson.ServerOptions();
        var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = serverOptions.Cloner,
            Fingerprint = serverOptions.Fingerprint,
            PhysicalClock = serverOptions.PhysicalClock,
            Rules = new BsyncRules<Note>().Add("project", static note => note.Body, static (caller, project) => caller.Principal.HasClaim("project", project)),
        });
        var seeded = await new BsyncInProcessTransport<Note>(server, Caller("admin")).PushAsync(new BsyncPushRequest<Note>(
            [new BsyncPushOperation<Note>("seed-n1", "n1", null, new Note { Id = "n1", Title = "n1", Body = "p1", UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "server") })]));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, seeded.Outcomes[0].Kind);

        var signedIn = "alice";
        var failing = false;
        var services = new ServiceCollection();
        services.AddBitBsyncServices(bsync => bsync
            .UseTransport(new InProcessRules(server))
            .UseStorage(new KeptReplicas())
            .UseAccount((_, _) => Volatile.Read(ref failing) ? throw new HttpRequestException("The identity provider is out of reach.") : Task.FromResult(Volatile.Read(ref signedIn)))
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { Interval = TimeSpan.FromHours(1), LiveHints = false }));
        await using var provider = services.BuildServiceProvider();
        var session = provider.GetRequiredService<BsyncSession<Note>>();
        var subscriptions = provider.GetRequiredService<BsyncSubscriptions<Note>>();
        var engine = await session.GetEngineAsync("alice");
        subscriptions.Subscribe("project", "p1");
        async Task<string[]> Local() => [.. (await engine.QueryAsync()).Select(n => n.Id)];
        Assert.IsTrue((await session.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        CollectionAssert.AreEqual(new[] { "n1" }, await Local());

        if (resolverFails)
        {
            Volatile.Write(ref failing, true);
        }
        else
        {
            Volatile.Write(ref signedIn, "bob");
        }

        var refused = await Assert.ThrowsAsync<BsyncTransportException>(() => engine.SyncAsync());
        if (resolverFails)
        {
            Volatile.Write(ref failing, false);
        }
        else
        {
            // The guard closed Alice's replica; she signs in again and it opens with what it held.
            for (var attempt = 0; attempt < 250 && session.Account is not null; attempt++)
            {
                await Task.Delay(20);
            }

            Assert.IsNull(session.Account);
            Volatile.Write(ref signedIn, "alice");
            engine = await session.GetEngineAsync("alice");
        }

        Assert.IsEmpty(subscriptions.Refused, "the guard's refusal is no server refusal of a subscription");
        CollectionAssert.AreEqual(new[] { p1 }, subscriptions.Current.ToArray());
        CollectionAssert.AreEqual(new[] { "n1" }, await Local(), "nothing of the account was purged");
        Assert.IsTrue((await session.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        CollectionAssert.AreEqual(new[] { "n1" }, await Local());
        Assert.IsEmpty(subscriptions.Refused);
        Assert.AreEqual(resolverFails ? BsyncErrorCodes.Unavailable : BsyncErrorCodes.AccountSwitched, refused.ErrorCode);
        Assert.AreEqual(resolverFails, refused.IsTransient);
    }

    [TestMethod(DisplayName = "C3: the builder's pull batchers of accounts no replica uses any more are dropped")]
    public void BatchersOfClosedAccountsAreDropped()
    {
        var builder = new BsyncClientBuilder(new ServiceCollection());
        var http = new HttpClient { BaseAddress = new Uri("http://localhost/") };
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        void SignInMany()
        {
            for (var account = 0; account < 100; account++)
            {
                builder.Batch($"user{account}\nsync", () => new BsyncHttpPullBatch(http, "notes-v1"));
            }
        }

        SignInMany();
        var held = builder.Batch("current\nsync", () => new BsyncHttpPullBatch(http, "notes-v1"));
        Assert.AreSame(held, builder.Batch("current\nsync", () => throw new AssertFailedException("a batcher in use is shared")));
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        builder.Batch("next\nsync", () => new BsyncHttpPullBatch(http, "notes-v1"));

        Assert.IsLessThanOrEqualTo(2, builder.BatchCount);
        Assert.AreSame(held, builder.Batch("current\nsync", () => throw new AssertFailedException("a batcher in use is shared")));
    }

    private sealed class RefusingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
    }
}
