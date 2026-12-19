using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>The HTTP binding (docs/protocol.md §8): headers, errors, limits, authentication and scopes.</summary>
[TestClass]
public sealed class HttpBindingTests
{
    private static BsyncInMemorySyncServer<Note> Server(
        Func<BsyncCallContext, Note, bool>? canRead = null,
        Func<BsyncCallContext, BsyncPushOperation<Note>, Note?, bool>? canWrite = null,
        int maxOperationsPerPush = 1000)
    {
        var options = NoteJson.ServerOptions(maxOperationsPerPush: maxOperationsPerPush);
        return new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            MaxOperationsPerPush = maxOperationsPerPush,
            CanRead = canRead,
            CanWrite = canWrite,
        });
    }

    private static BsyncPushRequest<Note> Push(params (string Op, string Id, long? Base)[] ops) =>
        new(ops.Select(o => new BsyncPushOperation<Note>(o.Op, o.Id, o.Base, new Note { Id = o.Id, Title = o.Id, UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "n") })).ToList());

    private static HttpRequestMessage Raw(string path, string body, string? protocol = "1", string? schema = SyncTestHost.SchemaId, string contentType = "application/json")
    {
        var message = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, contentType) };
        if (protocol is not null)
        {
            message.Headers.Add("Bsync-Protocol", protocol);
        }

        if (schema is not null)
        {
            message.Headers.Add("Bsync-Schema", schema);
        }

        return message;
    }

    private static async Task<(HttpStatusCode Status, string? Code)> SendRawAsync(HttpClient client, HttpRequestMessage message)
    {
        using var response = await client.SendAsync(message);
        var problem = response.Content.Headers.ContentType?.MediaType == "application/problem+json"
            ? await response.Content.ReadFromJsonAsync<Dictionary<string, object>>()
            : null;
        return (response.StatusCode, problem?.GetValueOrDefault("code")?.ToString());
    }

    [TestMethod(DisplayName = "I17: missing or unsupported protocol and schema headers are refused before reading the body")]
    [DataRow(null, SyncTestHost.SchemaId, HttpStatusCode.BadRequest, "invalid-request")]
    [DataRow("2", SyncTestHost.SchemaId, HttpStatusCode.BadRequest, "upgrade-required")]
    [DataRow("1", "notes-v0", HttpStatusCode.BadRequest, "upgrade-required")]
    [DataRow("1", null, HttpStatusCode.BadRequest, "upgrade-required")]
    public async Task HeadersEnforced(string? protocol, string? schema, HttpStatusCode status, string code)
    {
        await using var host = await SyncTestHost.StartAsync(Server());
        var result = await SendRawAsync(host.Client(), Raw("sync/collections/notes/pull", """{"checkpoint":null,"limit":1}""", protocol, schema));
        Assert.AreEqual((status, code), result);
    }

    [TestMethod(DisplayName = "I17: the typed client surfaces upgrade-required as a permanent error")]
    public async Task UpgradeRequiredIsPermanent()
    {
        await using var host = await SyncTestHost.StartAsync(Server());
        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport(schemaId: "notes-v0").PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 1)));
        Assert.AreEqual(BsyncErrorCodes.UpgradeRequired, error.ErrorCode);
        Assert.IsFalse(error.IsTransient);
        Assert.AreEqual(400, error.StatusCode);
    }

    [TestMethod(DisplayName = "I09: malformed bodies and non-JSON content are refused")]
    [DataRow("""{"checkpoint":null}""", "application/json", HttpStatusCode.BadRequest)]
    [DataRow("""{"checkpoint":null,"limit":0}""", "application/json", HttpStatusCode.BadRequest)]
    [DataRow("not json", "application/json", HttpStatusCode.BadRequest)]
    [DataRow("""{"checkpoint":null,"limit":1}""", "text/plain", HttpStatusCode.UnsupportedMediaType)]
    public async Task MalformedRequests(string body, string contentType, HttpStatusCode status)
    {
        await using var host = await SyncTestHost.StartAsync(Server());
        var result = await SendRawAsync(host.Client(), Raw("sync/collections/notes/pull", body, contentType: contentType));
        Assert.AreEqual((status, "invalid-request"), result);
    }

    [TestMethod(DisplayName = "I08: too many operations or an oversized body is refused with payload-too-large")]
    public async Task Limits()
    {
        await using var host = await SyncTestHost.StartAsync(Server(maxOperationsPerPush: 2), maxRequestBodyBytes: 2_000);

        var tooMany = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport().PushAsync(Push(("a", "a", null), ("b", "b", null), ("c", "c", null))));
        var tooBig = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport().PushAsync(new BsyncPushRequest<Note>(
            [new BsyncPushOperation<Note>("big", "big", null, new Note { Id = "big", Body = new string('x', 5_000) })])));

        Assert.AreEqual((BsyncErrorCodes.PayloadTooLarge, 413), (tooMany.ErrorCode, tooMany.StatusCode));
        Assert.AreEqual((BsyncErrorCodes.PayloadTooLarge, 413), (tooBig.ErrorCode, tooBig.StatusCode));
        Assert.IsFalse(tooMany.IsTransient);
    }

    [TestMethod(DisplayName = "I07: an unauthenticated caller is refused when authentication is required")]
    public async Task AuthenticationRequired()
    {
        await using var host = await SyncTestHost.StartAsync(new BsyncScopedAuthority<Note>(_ => Server(), new BsyncAuthorityLimits(1000, 1000)), requireAuthentication: true);

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport().PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10)));
        var noTenant = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport(user: "alice").PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10)));

        Assert.AreEqual((BsyncErrorCodes.Unauthorized, 401), (error.ErrorCode, error.StatusCode));
        Assert.AreEqual((BsyncErrorCodes.Forbidden, 403), (noTenant.ErrorCode, noTenant.StatusCode));
    }

    [TestMethod(DisplayName = "T36 T40 I07: tenants never see each other's documents, versions, receipts or checkpoints")]
    public async Task TenantIsolation()
    {
        await using var host = await SyncTestHost.StartAsync(new BsyncScopedAuthority<Note>(_ => Server(), new BsyncAuthorityLimits(1000, 1000)), requireAuthentication: true);
        var alice = host.Transport("alice", "tenant-a");
        var bob = host.Transport("bob", "tenant-b");

        var a = (await alice.PushAsync(Push(("op-1", "shared-id", null)))).Outcomes[0];
        var b = (await bob.PushAsync(Push(("op-1", "shared-id", null)))).Outcomes[0]; // same op id and doc id

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, a.Kind);
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, b.Kind);
        Assert.IsFalse(b.IsDuplicate); // not a replay of tenant A's receipt

        var alicePage = await alice.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
        var bobPage = await bob.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));
        Assert.ContainsSingle(alicePage.Changes);
        Assert.ContainsSingle(bobPage.Changes);

        // A checkpoint from one tenant is not valid for another.
        await Assert.ThrowsExactlyAsync<BsyncResetRequiredException>(() => bob.PullAsync(new BsyncPullRequest(alicePage.Checkpoint, 10)));

        // Tenant id in a header without authentication grants nothing (the scope comes from claims only).
        await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport(tenant: "tenant-a").PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10)));
    }

    [TestMethod(DisplayName = "T40 I07: conflict and replayed outcomes never reveal a document the caller may not read")]
    public async Task ConflictDoesNotLeak()
    {
        static bool Owns(BsyncCallContext context, Note note) => note.Title.StartsWith(context.Principal.Identity?.Name ?? "?", StringComparison.Ordinal);
        await using var host = await SyncTestHost.StartAsync(Server(canRead: Owns), requireAuthentication: true);
        var alice = host.Transport("alice", "t");
        var mallory = host.Transport("mallory", "t");
        await alice.PushAsync(new BsyncPushRequest<Note>([new("a1", "secret", null, new Note { Id = "secret", Title = "alice's secret", UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "n") })]));

        using var raw = await host.Client("mallory", "t").SendAsync(Raw(
            "sync/collections/notes/push",
            """{"operations":[{"operationId":"m1","documentId":"secret","baseVersion":null,"document":{"Id":"secret","UpdatedAt":"000000000001000:000000:n","Deleted":false,"Title":"mallory","Body":""}}]}"""));
        var json = await raw.Content.ReadAsStringAsync();
        var replay = (await mallory.PushAsync(new BsyncPushRequest<Note>([new("m1", "secret", null, new Note { Id = "secret", Title = "mallory", UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "n") })]))).Outcomes[0];

        Assert.AreEqual(HttpStatusCode.OK, raw.StatusCode);
        Assert.Contains("\"kind\":\"rejected\"", json);
        Assert.DoesNotContain("secret\",\"UpdatedAt", json);
        Assert.DoesNotContain("alice", json);
        Assert.AreEqual(BsyncPushOutcomeKind.Rejected, replay.Kind);
        Assert.IsNull(replay.Document);
        Assert.IsEmpty((await mallory.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Changes);
    }

    [TestMethod(DisplayName = "T18 I18: HTTP and in-process callers get identical authorization decisions")]
    public async Task HostEquivalence()
    {
        static bool OnlyOwnPrefix(BsyncCallContext context, BsyncPushOperation<Note> op, Note? _) =>
            op.DocumentId.StartsWith(context.Principal.Identity?.Name ?? "?", StringComparison.Ordinal);
        var server = Server(canWrite: OnlyOwnPrefix);
        await using var host = await SyncTestHost.StartAsync(server, requireAuthentication: true);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice"), new Claim("tenant", "t")], "Test"));
        var inProcess = new BsyncInProcessTransport<Note>(server, new BsyncCallContext(principal, "t"));
        var overHttp = host.Transport("alice", "t");

        var local = (await inProcess.PushAsync(Push(("p1", "alice-1", null), ("p2", "bob-1", null)))).Outcomes;
        var remote = (await overHttp.PushAsync(Push(("h1", "alice-2", null), ("h2", "bob-2", null)))).Outcomes;

        Assert.AreSequenceEqual(local.Select(o => (o.Kind, o.ErrorCode)), remote.Select(o => (o.Kind, o.ErrorCode)));
        Assert.AreSequenceEqual([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Rejected], remote.Select(o => o.Kind));
    }

    [TestMethod(DisplayName = "I07 I14: the reset reason crosses the wire (scope change and expired checkpoint)")]
    public async Task ResetReasonOverHttp()
    {
        var fingerprint = "grants-1";
        var options = NoteJson.ServerOptions();
        var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            ScopeFingerprint = _ => fingerprint,
        });
        await using var host = await SyncTestHost.StartAsync(server);
        var client = host.Transport();
        await client.PushAsync(Push(("o1", "a", null)));
        var checkpoint = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Checkpoint;

        fingerprint = "grants-2";
        var scopeChanged = await Assert.ThrowsExactlyAsync<BsyncResetRequiredException>(() => client.PullAsync(new BsyncPullRequest(checkpoint, 10)));
        Assert.AreEqual(BsyncResetReasons.ScopeChanged, scopeChanged.Reason);

        var fresh = (await client.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Checkpoint;
        await client.PushAsync(Push(("o2", "b", null)));
        server.PurgeTombstones(server.HighestVersion);
        var expired = await Assert.ThrowsExactlyAsync<BsyncResetRequiredException>(() => client.PullAsync(new BsyncPullRequest(fresh, 10)));
        Assert.AreEqual(BsyncResetReasons.Expired, expired.Reason);
    }

    [TestMethod(DisplayName = "I08 T53: a transient server failure carries Retry-After and is classified as transient")]
    public async Task TransientFailure()
    {
        await using var host = await SyncTestHost.StartAsync(new FailingAuthority(new BsyncTransportException(BsyncErrorCodes.Unavailable, "maintenance", isTransient: true, TimeSpan.FromSeconds(7))));
        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => host.Transport().PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 1)));

        Assert.AreEqual((BsyncErrorCodes.Unavailable, 503, true), (error.ErrorCode, error.StatusCode, error.IsTransient));
        Assert.AreEqual(TimeSpan.FromSeconds(7), error.RetryAfter);
    }

    [TestMethod(DisplayName = "T13 I15: a network failure is transient and a caller cancellation is a cancellation")]
    public async Task NetworkFailureAndCancellation()
    {
        var offline = new BsyncHttpSyncTransport<Note>(
            new HttpClient(new ThrowingHandler()) { BaseAddress = new Uri("http://unreachable.invalid/") },
            new BsyncHttpSyncTransportOptions { Collection = "notes", SchemaId = SyncTestHost.SchemaId },
            SyncTestHost.Json);
        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => offline.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 1)));
        Assert.IsTrue(error.IsTransient);

        await using var host = await SyncTestHost.StartAsync(new SlowAuthority(Server(), TimeSpan.FromSeconds(10)));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAsync<OperationCanceledException>(() => host.Transport().PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 1), cts.Token));
    }

    [TestMethod(DisplayName = "T11 T15 I04 I15: a push that times out after the server committed is retried without a second effect")]
    public async Task TimeoutAfterCommitIsRetrySafe()
    {
        var server = Server();
        var slow = new SlowAuthority(server, TimeSpan.FromSeconds(2)) { DelayAfterCommit = true };
        await using var host = await SyncTestHost.StartAsync(slow);

        // Only the first push gets the short timeout. The retry must not race it on a loaded machine: it would time
        // out too, which is correct behaviour but not what this test is about.
        var transport = new SwitchableTransport(host.Transport(timeout: TimeSpan.FromMilliseconds(300)));
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a", transport: _ => transport);
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "once" });

        var timeout = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => client.Engine.PushAsync());
        Assert.IsTrue(timeout.IsTransient);
        slow.Delay = TimeSpan.Zero;
        transport.Current = host.Transport();
        var retry = await client.Engine.PushAsync();

        Assert.IsTrue(retry.IsComplete);
        Assert.AreEqual(1, server.ReceiptCount);
        Assert.AreEqual(1, server.HighestVersion);
    }

    [TestMethod(DisplayName = "T12 T35 I14 I20: replicas converge over HTTP through lost responses and an authority restore")]
    public async Task EnginesConvergeOverHttp()
    {
        var serverRef = InMemorySyncServerRef.Create();
        await using var host = await SyncTestHost.StartAsync(new RefAuthority(serverRef));
        var a = new TestReplica(serverRef, "a", transport: _ => host.Transport());
        var b = new TestReplica(serverRef, "b", transport: _ => host.Transport());

        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "one" });
        await a.Engine.SyncAsync();
        var backup = serverRef.Server.CreateBackup();
        await b.Engine.SyncAsync();
        await b.Engine.WriteAsync(new Note { Id = "n2", Title = "lost after restore" });
        b.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => b.Engine.SyncAsync());
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "pending across restore" });

        serverRef.Restore(backup);
        for (var i = 0; i < 3; i++)
        {
            await a.Engine.SyncAsync();
            await b.Engine.SyncAsync();
        }

        var expected = serverRef.Server.Snapshot().ToDictionary(n => n.Id, n => n.Title);
        Assert.AreEqual("pending across restore", expected["n1"]);
        AssertEx.DictionaryEqual((await a.Engine.QueryAsync()).ToDictionary(n => n.Id, n => n.Title), expected);
        AssertEx.DictionaryEqual((await b.Engine.QueryAsync()).ToDictionary(n => n.Id, n => n.Title), expected);
    }

    private sealed class FailingAuthority(Exception error) : IBsyncAuthority<Note>
    {
        public BsyncAuthorityLimits Limits { get; } = new(10, 10);

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) => Task.FromException<BsyncPullResult<Note>>(error);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) => Task.FromException<BsyncPushResult<Note>>(error);
    }

    private sealed class SlowAuthority(IBsyncAuthority<Note> inner, TimeSpan delay) : IBsyncAuthority<Note>
    {
        public TimeSpan Delay { get; set; } = delay;

        public bool DelayAfterCommit { get; init; }

        public BsyncAuthorityLimits Limits => inner.Limits;

        public async Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Delay, cancellationToken);
            return await inner.PullAsync(context, request, cancellationToken);
        }

        public async Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default)
        {
            if (!DelayAfterCommit)
            {
                await Task.Delay(Delay, cancellationToken);
            }

            var result = await inner.PushAsync(context, request, CancellationToken.None);
            if (DelayAfterCommit)
            {
                await Task.Delay(Delay, CancellationToken.None);
            }

            return result;
        }
    }

    private sealed class SwitchableTransport(IBsyncTransport<Note> initial) : IBsyncTransport<Note>
    {
        public IBsyncTransport<Note> Current { get; set; } = initial;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            Current.PullAsync(request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            Current.PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) =>
            Current.StreamAsync(since, cancellationToken);
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("connection refused");
    }
}
