using System.Net;
using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>Task B4: several collections under one policy, the caller in validation, and advertised limits.</summary>
[TestClass]
public sealed class ServerErgonomicsTests
{
    private static readonly BsyncEndpointOptions Options = new()
    {
        SupportedSchemas = new HashSet<string>([SyncTestHost.SchemaId, BsyncHttpAuthorityDriver.SchemaId], StringComparer.Ordinal),
        ResolveScope = http => http.User.FindFirst("tenant")?.Value,
    };

    private static async Task<WebApplication> StartAsync(Action<WebApplicationBuilder>? services, Action<WebApplication> map)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization(o => o.AddPolicy("sync", p => p.RequireClaim("tenant")));
        services?.Invoke(builder);
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        map(app);
        await app.StartAsync();
        return app;
    }

    private static HttpClient Client(WebApplication app, string? tenant)
    {
        var client = app.GetTestServer().CreateClient();
        if (tenant is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "user");
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenant);
        }

        return client;
    }

    [TestMethod(DisplayName = "B4 I07 I18: collections mapped together share the scope resolver and one authorization policy")]
    public async Task CollectionsShareOptionsAndPolicy()
    {
        var notes = new BsyncScopedAuthority<Note>(_ => new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance)), new BsyncAuthorityLimits(1000, 1000));
        await using var app = await StartAsync(
            b => b.Services.AddSingleton<IBsyncAuthority<BsyncConformanceDocument>>(new BsyncInMemorySyncServer<BsyncConformanceDocument>(new BsyncInMemorySyncServerOptions<BsyncConformanceDocument>
            {
                Cloner = BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument),
                Fingerprint = BsyncDocumentCloner.JsonFingerprint(BsyncConformanceJsonContext.Default.BsyncConformanceDocument),
            })).AddSingleton(BsyncHttpAuthorityDriver.Json),
            a => a.MapBitBsyncCollections(Options, group => group
                .Add("notes", notes, SyncTestHost.Json)
                .Add<BsyncConformanceDocument>(BsyncHttpAuthorityDriver.Collection)).RequireAuthorization("sync"));

        var anonymous = await Client(app, null).PostAsync("sync/collections/notes/pull", new StringContent("{}"));
        var anonymousOther = await Client(app, null).PostAsync($"sync/collections/{BsyncHttpAuthorityDriver.Collection}/pull", new StringContent("{}"));
        var a = new BsyncHttpSyncTransport<Note>(Client(app, "tenant-a"), new BsyncHttpSyncTransportOptions { Collection = "notes", SchemaId = SyncTestHost.SchemaId }, SyncTestHost.Json);
        var b = new BsyncHttpSyncTransport<Note>(Client(app, "tenant-b"), new BsyncHttpSyncTransportOptions { Collection = "notes", SchemaId = SyncTestHost.SchemaId }, SyncTestHost.Json);
        var other = new BsyncHttpSyncTransport<BsyncConformanceDocument>(Client(app, "tenant-a"), new BsyncHttpSyncTransportOptions { Collection = BsyncHttpAuthorityDriver.Collection, SchemaId = BsyncHttpAuthorityDriver.SchemaId }, BsyncHttpAuthorityDriver.Json);
        var stamp = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n");
        await a.PushAsync(new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", UpdatedAt = stamp })]));
        await other.PushAsync(new BsyncPushRequest<BsyncConformanceDocument>([new BsyncPushOperation<BsyncConformanceDocument>("o1", "c1", null, new BsyncConformanceDocument { Id = "c1", UpdatedAt = stamp })]));

        Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, anonymousOther.StatusCode);
        Assert.ContainsSingle((await a.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Changes);
        Assert.IsEmpty((await b.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Changes); // tenant-b's scope is resolved separately
        Assert.ContainsSingle((await other.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Changes);
    }

    [TestMethod(DisplayName = "B4: a collection cannot be mapped twice in one group")]
    public async Task DuplicateCollectionRefused()
    {
        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => StartAsync(null, a => a.MapBitBsyncCollections(Options, group => group
            .Add("notes", new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions()), SyncTestHost.Json)
            .Add("notes", new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions()), SyncTestHost.Json))));

        Assert.Contains("notes", error.Message);
    }

    [TestMethod(DisplayName = "B4 F5 I18: validation receives the caller")]
    public async Task ValidatorReceivesCaller()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(validator: (caller, _, _) => caller.Principal.IsInRole("reader") ? BsyncPushErrorCodes.Forbidden : null));
        var reader = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "reader")], "test")), "default");
        var writer = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "writer")], "test")), "default");
        Note Doc(string id) => new() { Id = id, UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "n") };

        var refused = (await authority.PushAsync(reader, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "a", null, Doc("a"))]))).Outcomes.Single();
        var allowed = (await authority.PushAsync(writer, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o2", "b", null, Doc("b"))]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushErrorCodes.Forbidden, refused.ErrorCode);
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, allowed.Kind);
    }

    [TestMethod(DisplayName = "B4 F6 I08: the server advertises its limits and the replica clamps its batch sizes to them")]
    public async Task ReplicaClampsToAdvertisedLimits()
    {
        var options = NoteJson.ServerOptions(maxOperationsPerPush: 3);
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            MaxOperationsPerPush = 3,
            MaxPageSize = 2,
        }));
        var pulls = new List<int>();
        var client = new TestReplica(server, "c", options: new BsyncOptions<Note> { PushBatchSize = 50, PullBatchSize = 50 }, transport: inner => new JsonWireTransport<Note>(new RecordingPulls(inner, pulls), NoteJsonContext.Default));
        for (var i = 0; i < 10; i++)
        {
            await client.Engine.WriteAsync(new Note { Id = $"n{i}", Title = "x" });
        }

        var result = await client.Engine.SyncAsync();
        var other = new TestReplica(server, "o", options: new BsyncOptions<Note> { PullBatchSize = 50 }, transport: inner => new RecordingPulls(inner, pulls));
        await other.Engine.PullAsync();
        var page = await server.Server.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 1));

        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual(10, result.Pushed);
        AssertEx.All(client.Transport.PushLog, push => Assert.IsInRange(1, 3, push.Operations.Count));
        Assert.AreEqual(50, pulls[0]); // before the server is known, the configured size
        Assert.Contains(2, pulls.Skip(1));
        Assert.AreSequenceEqual([BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention], page.Features);
        Assert.AreEqual(new BsyncLimits(3, 2), page.Limits);
    }

    private sealed class RecordingPulls(IBsyncTransport<Note> inner, List<int> batches) : IBsyncTransport<Note>
    {
        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            lock (batches)
            {
                batches.Add(request.BatchSize);
            }

            return inner.PullAsync(request, cancellationToken);
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) => inner.PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => inner.StreamAsync(since, cancellationToken);
    }
}
