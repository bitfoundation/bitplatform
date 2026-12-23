using System.Threading.Channels;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>Task C2: one live connection per account carries the pages of all its collections.</summary>
[TestClass]
public sealed class PageStreamTests
{
    private static readonly BsyncEndpointOptions Options = new()
    {
        SupportedSchemas = new HashSet<string>([SyncTestHost.SchemaId], StringComparer.Ordinal),
        ResolveScope = http => http.User.FindFirst("tenant")?.Value,
    };

    private static readonly BsyncCallContext Team = new(new System.Security.Claims.ClaimsPrincipal(), "team");

    private static BsyncInMemorySyncServer<Note> Server()
    {
        var options = NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance);
        return new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
        });
    }

    private static BsyncPushRequest<Note> Create(string id) =>
        new([new BsyncPushOperation<Note>("op-" + id, id, null, new Note { Id = id, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "s") })]);

    /// <summary>Counts requests by the last segment of their path.</summary>
    private sealed class CountingHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _counts = new(StringComparer.Ordinal);

        public int this[string endpoint] => _counts.GetValueOrDefault(endpoint);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _counts.AddOrUpdate(request.RequestUri!.AbsolutePath.Split('/')[^1], 1, (_, n) => n + 1);
            return base.SendAsync(request, cancellationToken);
        }
    }

    [TestMethod(DisplayName = "C2: one stream carries the pages of every collection, and pulls after a commit need no request")]
    public async Task StreamCarriesPages()
    {
        var servers = new Dictionary<string, BsyncInMemorySyncServer<Note>> { ["notes"] = Server(), ["tasks"] = Server() };
        servers["notes"].Push(Team, Create("n1"));
        servers["tasks"].Push(Team, Create("t1"));
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBitBsyncCollections(Options, group =>
        {
            foreach (var (name, server) in servers)
            {
                group.Add(name, server, SyncTestHost.Json);
            }
        }).RequireAuthorization();
        await app.StartAsync();

        var counting = new CountingHandler(app.GetTestServer().CreateHandler());
        var http = new HttpClient(counting) { BaseAddress = app.GetTestServer().BaseAddress };
        http.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        http.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        var batch = new BsyncHttpPullBatch(http, SyncTestHost.SchemaId);
        var transports = servers.Keys.ToDictionary(name => name, name => new BsyncHttpSyncTransport<Note>(http, new BsyncHttpSyncTransportOptions { Collection = name, SchemaId = SyncTestHost.SchemaId, PullBatch = batch }, SyncTestHost.Json));
        var engines = transports.ToDictionary(t => t.Key, t => new BsyncEngine<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), t.Value, new BsyncHybridLogicalClock($"n-{t.Key}"), NoteJson.Clone));
        foreach (var engine in engines.Values)
        {
            await engine.PullAsync();
        }

        // Listen as live sessions do; count the wake-ups per collection.
        using var stop = new CancellationTokenSource();
        var wakes = servers.Keys.ToDictionary(name => name, _ => Channel.CreateUnbounded<bool>());
        var listeners = transports.Select(t => Task.Run(async () =>
        {
            try
            {
                await foreach (var _ in t.Value.StreamAsync(BsyncCheckpoint.Start, stop.Token))
                {
                    wakes[t.Key].Writer.TryWrite(true);
                }
            }
            catch (OperationCanceledException)
            {
            }
        })).ToList();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        foreach (var wake in wakes.Values)
        {
            await wake.Reader.ReadAsync(timeout.Token); // the pages sent on connect
        }

        var pullsBefore = counting["pull"];
        foreach (var engine in engines.Values)
        {
            await engine.PullAsync();
        }

        servers["notes"].Push(Team, Create("n2"));
        await wakes["notes"].Reader.ReadAsync(timeout.Token);
        await engines["notes"].PullAsync();

        Assert.IsNotNull(await engines["notes"].GetAsync("n2"));
        Assert.AreEqual(pullsBefore, counting["pull"]);
        Assert.AreEqual(1, counting["stream"]);
        Assert.AreEqual(1, batch.StreamRequests);
        Assert.IsTrue(batch.StreamedPages >= 3, $"{batch.StreamedPages} pulls were answered from the stream");
        await stop.CancelAsync();
        await Task.WhenAll(listeners);
    }

    [TestMethod(DisplayName = "C2 I07: a page stream sends no more pages once the caller's scope no longer resolves, and ends")]
    public async Task RevokedCallerGetsNoMorePages()
    {
        var server = Server();
        server.Push(Team, Create("n1"));
        var revoked = false;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();

        // A resolver that reads current state (here a flag; in an application a membership table).
        app.MapBitBsyncCollections(new BsyncEndpointOptions
        {
            SupportedSchemas = Options.SupportedSchemas,
            ResolveScope = http => revoked ? null : http.User.FindFirst("tenant")?.Value,
        }, group => group.Add("notes", server, SyncTestHost.Json)).RequireAuthorization();
        await app.StartAsync();

        var http = app.GetTestServer().CreateClient();
        http.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        http.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        http.DefaultRequestHeaders.Add("Bsync-Protocol", "1");
        http.DefaultRequestHeaders.Add("Bsync-Schema", SyncTestHost.SchemaId);
        var pull = System.Text.Json.Nodes.JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(new BsyncPullRequest(BsyncCheckpoint.Start, 10), SyncTestHost.Json.PullRequest));
        var body = new System.Text.Json.Nodes.JsonObject { ["collections"] = new System.Text.Json.Nodes.JsonObject { ["notes"] = pull } };
        using var request = new HttpRequestMessage(HttpMethod.Post, "sync/stream") { Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json") };
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        var events = Channel.CreateUnbounded<string>();
        var reading = Task.Run(async () =>
        {
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
            try
            {
                while (await reader.ReadLineAsync() is { } line)
                {
                    if (line.StartsWith("data: ", StringComparison.Ordinal))
                    {
                        events.Writer.TryWrite(line["data: ".Length..]);
                    }
                }
            }
            catch (Exception error) when (error is IOException or ObjectDisposedException or OperationCanceledException)
            {
            }
            finally
            {
                events.Writer.TryComplete();
            }
        });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var first = await events.Reader.ReadAsync(timeout.Token);

        revoked = true;
        server.Push(Team, Create("n2"));
        await reading.WaitAsync(timeout.Token); // the server ended the stream
        var later = new List<string>();
        while (events.Reader.TryRead(out var data))
        {
            later.Add(data);
        }

        Assert.Contains("\"n1\"", first, StringComparison.Ordinal);
        Assert.IsEmpty(later, string.Join(" | ", later));
    }

    [TestMethod(DisplayName = "C2: without the live stream (a single collection's routes), the transport keeps its own hint stream")]
    public async Task OlderServerKeepsHints()
    {
        var server = Server();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBitBsyncCollection("notes", server, SyncTestHost.Json, Options).RequireAuthorization();
        await app.StartAsync();

        var counting = new CountingHandler(app.GetTestServer().CreateHandler());
        var http = new HttpClient(counting) { BaseAddress = app.GetTestServer().BaseAddress };
        http.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        http.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        var batch = new BsyncHttpPullBatch(http, SyncTestHost.SchemaId);
        var transport = new BsyncHttpSyncTransport<Note>(http, new BsyncHttpSyncTransportOptions { Collection = "notes", SchemaId = SyncTestHost.SchemaId, PullBatch = batch }, SyncTestHost.Json);
        await new BsyncEngine<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), transport, new BsyncHybridLogicalClock("n"), NoteJson.Clone).PullAsync();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var events = transport.StreamAsync(BsyncCheckpoint.Start, timeout.Token).GetAsyncEnumerator();
        Assert.IsTrue(await events.MoveNextAsync());

        Assert.AreEqual(1, counting["hints"]);
        Assert.AreEqual(0, counting["stream"]);
    }
}
