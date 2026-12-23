using System.Collections.Concurrent;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// C1 P3 (feature <c>hint-subscriptions</c>): with sync rules, a hint or page stream names the subscriptions its replica holds
/// and wakes only on commits that touched one of their buckets the caller may hold; a stream that names none still wakes on
/// every commit of its scope (older clients), and the client names its subscriptions on its streams.
/// </summary>
[TestClass]
public sealed class HintSubscriptionTests
{
    private const string Schema = "notes-v1";

    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(5);

    /// <summary>"user:project" pairs whose access the test revokes while streams are open.</summary>
    private readonly ConcurrentDictionary<string, bool> _revoked = new(StringComparer.Ordinal);

    // Notes encode "projects|owner" in the body: rule "project" (project claims, unless revoked) and rule "mine" (the caller).
    private BsyncRules<Note> Rules() => new BsyncRules<Note>()
        .Add("project", static note => note.Body.Split('|')[0].Split(',', StringSplitOptions.RemoveEmptyEntries), (caller, project) => caller.Principal.HasClaim("project", project) && !_revoked.ContainsKey(caller.Principal.Identity?.Name + ":" + project))
        .AddForCaller("mine", static note => note.Body.Split('|') is [_, var owner] && owner.Length > 0 ? owner : null, static caller => caller.Principal.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value);

    private static readonly BsyncCallContext Admin = new(new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
        [new("project", "p1"), new("project", "p2"), new("project", "p3")], "test")), "team");

    private sealed class Host(WebApplication app, IBsyncAuthority<Note> authority, ConcurrentQueue<string> requests) : IAsyncDisposable
    {
        private int _written;

        public WebApplication App => app;

        /// <summary>The path and query of every hint or stream request, and a stream request's body.</summary>
        public ConcurrentQueue<string> Requests => requests;

        public async Task WriteAsync(string body)
        {
            var id = $"n{Interlocked.Increment(ref _written)}";
            var outcome = (await authority.PushAsync(Admin, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-" + id, id, null, new Note
            {
                Id = id,
                Title = id,
                Body = body,
                UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "server"),
            })]))).Outcomes[0];
            Assert.AreEqual(BsyncPushOutcomeKind.Accepted, outcome.Kind);
        }

        public HttpClient Client(string user = "alice", string projects = "p1")
        {
            var client = app.GetTestServer().CreateClient();
            client.DefaultRequestHeaders.Add("Bsync-Protocol", "1");
            client.DefaultRequestHeaders.Add("Bsync-Schema", Schema);
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, user);
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
            client.DefaultRequestHeaders.Add(TestAuthHandler.ProjectsHeader, projects);
            return client;
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private async Task<Host> StartAsync(bool rules = true, bool require = false, Action? resolved = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        var collectionRules = rules ? Rules() : null;
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with { Rules = collectionRules }));
        var app = builder.Build();
        var requests = new ConcurrentQueue<string>();
        app.Use(async (http, next) =>
        {
            if (http.Request.Path.Value is { } path && (path.EndsWith("/hints", StringComparison.Ordinal) || path.EndsWith("/stream", StringComparison.Ordinal)))
            {
                var seen = path + Uri.UnescapeDataString(http.Request.QueryString.Value ?? "");
                if (HttpMethods.IsPost(http.Request.Method))
                {
                    http.Request.EnableBuffering();
                    seen += " " + await new StreamReader(http.Request.Body).ReadToEndAsync();
                    http.Request.Body.Position = 0;
                }

                requests.Enqueue(seen);
            }

            await next(http);
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBitBsync(schemas => new BsyncEndpointOptions
        {
            SupportedSchemas = schemas,
            ResolveScope = http =>
            {
                resolved?.Invoke();
                return http.User.FindFirst("tenant")?.Value;
            },
            RequireHintSubscriptions = require,
        });
        await app.StartAsync();
        return new Host(app, app.Services.GetRequiredService<IBsyncAuthority<Note>>(), requests);
    }

    /// <summary>An open Server-Sent Events stream, read in the background into a queue of events.</summary>
    private sealed class Events : IDisposable
    {
        private readonly HttpResponseMessage _response;
        private readonly System.Threading.Channels.Channel<(string Event, string Data)> _events = System.Threading.Channels.Channel.CreateUnbounded<(string, string)>();

        public Events(HttpResponseMessage response, Stream body)
        {
            _response = response;
            Ended = Task.Run(async () =>
            {
                using var reader = new StreamReader(body);
                var parser = new BsyncServerSentEvents();
                try
                {
                    while (await reader.ReadLineAsync() is { } line)
                    {
                        if (parser.Read(line) is { } completed)
                        {
                            _events.Writer.TryWrite((completed.Event, completed.Data));
                        }
                    }
                }
                catch (Exception error) when (error is IOException or ObjectDisposedException or OperationCanceledException)
                {
                }
                finally
                {
                    _events.Writer.TryComplete();
                }
            });
        }

        /// <summary>Completes when the server ends the stream.</summary>
        public Task Ended { get; }

        /// <summary>The next event, or null when none arrives in time (or the stream ended).</summary>
        public async Task<(string Event, string Data)?> NextAsync(TimeSpan timeout)
        {
            using var deadline = new CancellationTokenSource(timeout);
            try
            {
                return await _events.Reader.ReadAsync(deadline.Token);
            }
            catch (Exception error) when (error is OperationCanceledException or System.Threading.Channels.ChannelClosedException)
            {
                return null;
            }
        }

        public void Dispose() => _response.Dispose();
    }

    private static async Task<Events> OpenAsync(HttpClient client, string path, HttpContent? body = null)
    {
        using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, path) { Content = body };
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode, await Describe(response));
        var events = new Events(response, await response.Content.ReadAsStreamAsync());
        Assert.IsNotNull(await events.NextAsync(Soon), "the event sent on connect");
        return events;
    }

    private static async Task<string> Describe(HttpResponseMessage response) =>
        response.IsSuccessStatusCode ? "" : await response.Content.ReadAsStringAsync();

    private static string Query(string json) => Uri.EscapeDataString(json);

    [TestMethod(DisplayName = "C1 P3: a hint stream that names a subscription wakes on commits to its bucket only")]
    public async Task HintStreamWakesForItsBucketsOnly()
    {
        await using var host = await StartAsync();
        using var client = host.Client(projects: "p1,p2");
        using var stream = await OpenAsync(client, $"sync/collections/notes/hints?subscriptions={Query("""[{"rule":"project","parameter":"p1"}]""")}");

        await host.WriteAsync("p2|bob");
        var other = await stream.NextAsync(Quiet);
        await host.WriteAsync("p1|bob");
        var own = await stream.NextAsync(Soon);

        Assert.IsNull(other, "a commit to bucket p2 only must not wake a stream subscribed to p1");
        Assert.AreEqual("resync", own?.Event);
    }

    [TestMethod(DisplayName = "C1 P3: a subscription the caller may not hold is ignored: no wake from its bucket")]
    public async Task UnauthorizedSubscriptionIsIgnored()
    {
        await using var host = await StartAsync();
        using var client = host.Client(projects: "p1");
        using var stream = await OpenAsync(client, $"sync/collections/notes/hints?subscriptions={Query("""[{"rule":"project","parameter":"p1"},{"rule":"project","parameter":"p2"},{"rule":"mine","parameter":"bob"}]""")}");

        await host.WriteAsync("p2|bob"); // p2 and bob's "mine": neither is alice's
        var refused = await stream.NextAsync(Quiet);
        await host.WriteAsync("p3|alice"); // not subscribed
        var unsubscribed = await stream.NextAsync(Quiet);
        await host.WriteAsync("p1|carol");
        var own = await stream.NextAsync(Soon);

        Assert.IsNull(refused);
        Assert.IsNull(unsubscribed);
        Assert.AreEqual("resync", own?.Event);
    }

    [TestMethod(DisplayName = "C1 P3: a hint stream that names no subscriptions still wakes on every commit of its scope (older clients)")]
    public async Task StreamWithoutSubscriptionsWakesOnEveryCommit()
    {
        await using var host = await StartAsync();
        using var client = host.Client(projects: "p1");
        using var stream = await OpenAsync(client, "sync/collections/notes/hints");

        await host.WriteAsync("p3|bob");

        Assert.AreEqual("resync", (await stream.NextAsync(Soon))?.Event);
    }

    [TestMethod(DisplayName = "C1 P3: the multiplexed hint stream listens for the subscriptions named per collection")]
    public async Task MultiplexedStreamWakesForItsBucketsOnly()
    {
        await using var host = await StartAsync();
        using var client = host.Client(projects: "p1,p2");
        using var stream = await OpenAsync(client, $"sync/hints?collections=notes&subscriptions={Query("""{"notes":[{"rule":"project","parameter":"p1"},{"rule":"project","parameter":"p3"}]}""")}");

        await host.WriteAsync("p2|bob");
        var other = await stream.NextAsync(Quiet);
        await host.WriteAsync("p3|bob"); // named, but alice may not hold p3
        var refused = await stream.NextAsync(Quiet);
        await host.WriteAsync("p1|bob");
        var own = await stream.NextAsync(Soon);
        using var unnamed = await OpenAsync(client, "sync/hints?collections=notes");
        await host.WriteAsync("p3|bob");
        var everything = await unnamed.NextAsync(Soon);

        Assert.IsNull(other);
        Assert.IsNull(refused);
        Assert.AreEqual(("hint", "notes"), own);
        Assert.AreEqual(("hint", "notes"), everything);
    }

    [TestMethod(DisplayName = "C1 P3: the live page stream listens for the subscriptions of each collection's pull request")]
    public async Task PageStreamWakesForItsBucketsOnly()
    {
        await using var host = await StartAsync();
        await host.WriteAsync("p1|bob");
        using var client = host.Client(projects: "p1,p2");
        using var stream = await OpenAsync(client, "sync/stream", new StringContent(
            """{"collections":{"notes":{"checkpoint":null,"limit":100,"features":["removals"],"subscription":{"rule":"project","parameter":"p1"},"also":[{"rule":"project","parameter":"p3"}]}}}""",
            System.Text.Encoding.UTF8,
            "application/json"));

        await host.WriteAsync("p2|bob");
        var other = await stream.NextAsync(Quiet);
        await host.WriteAsync("p3|bob"); // in "also", but alice may not hold p3
        var refused = await stream.NextAsync(Quiet);
        await host.WriteAsync("p1|carol");
        var own = await stream.NextAsync(Soon);

        Assert.IsNull(other);
        Assert.IsNull(refused);
        Assert.AreEqual("page", own?.Event);
        StringAssert.Contains(own!.Value.Data, "\"n4\"");
    }

    [TestMethod(DisplayName = "C1 P3: a hint stream whose caller loses a subscribed bucket ends at the next wake without sending it")]
    public async Task LostBucketEndsTheStream()
    {
        await using var host = await StartAsync();
        using var client = host.Client(projects: "p1,p2");
        using var stream = await OpenAsync(client, $"sync/collections/notes/hints?subscriptions={Query("""[{"rule":"project","parameter":"p1"},{"rule":"project","parameter":"p2"}]""")}");

        _revoked["alice:p1"] = true;
        await host.WriteAsync("p1|bob");
        var sent = await stream.NextAsync(Soon);

        Assert.IsNull(sent);
        await stream.Ended.WaitAsync(Soon);
    }

    [TestMethod(DisplayName = "C1 P3: malformed subscriptions of a hint request are refused with 400 invalid-request")]
    [DataRow("sync/collections/notes/hints?subscriptions=%7B%7D")]
    [DataRow("sync/collections/notes/hints?subscriptions=%5B%7B%22parameter%22%3A%22p1%22%7D%5D")]
    [DataRow("sync/collections/notes/hints?subscriptions=%5B%5D&subscriptions=%5B%5D")]
    [DataRow("sync/hints?collections=notes&subscriptions=%5B%5D")]
    public async Task MalformedSubscriptionsAreRefused(string path)
    {
        await using var host = await StartAsync();
        using var client = host.Client();

        using var response = await client.GetAsync(path, HttpCompletionOption.ResponseHeadersRead);

        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("invalid-request", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "C1: a pull of a collection with sync rules advertises hint-subscriptions; one without rules does not")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PullsAdvertiseTheFeature(bool rules)
    {
        await using var host = await StartAsync(rules);
        using var client = host.Client();

        using var response = await client.PostAsync("sync/collections/notes/pull", new StringContent("""{"checkpoint":null,"limit":10}""", System.Text.Encoding.UTF8, "application/json"));
        var body = await response.Content.ReadAsStringAsync();

        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode, body);
        Assert.AreEqual(rules, body.Contains("\"hint-subscriptions\"", StringComparison.Ordinal), body);
    }

    [TestMethod(DisplayName = "C1 P3: the client names its subscriptions on its hint stream, reopens it when they change, and hears only their buckets")]
    public async Task ClientNamesItsSubscriptions()
    {
        await using var host = await StartAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(host.App.GetTestServer().BaseAddress, _ =>
            {
                var client = host.App.GetTestServer().CreateClient();
                client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
                client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
                client.DefaultRequestHeaders.Add(TestAuthHandler.ProjectsHeader, "p1,p2");
                return client;
            })
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { Interval = TimeSpan.FromHours(1) }));
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();
        var subscriptions = provider.GetRequiredService<BsyncSubscriptions<Note>>();
        async Task<string[]> Local() => [.. (await notes.QueryAsync()).Select(n => n.Id).Order(StringComparer.Ordinal)];
        bool Named(string json) => host.Requests.Any(r => r.StartsWith("/sync/collections/notes/hints?subscriptions=" + json, StringComparison.Ordinal));

        await host.WriteAsync("p1|bob"); // n1
        subscriptions.Subscribe("project", "p1");
        await WaitUntil(async () => (await Local()).SequenceEqual(["n1"]) && Named("""[{"rule":"project","parameter":"p1"}]"""), "p1 replicated and its stream named");

        subscriptions.Subscribe("project", "p2");
        await WaitUntil(() => Task.FromResult(Named("""[{"rule":"project","parameter":"p1"},{"rule":"project","parameter":"p2"}]""")), "the stream reopened with p2");
        var streams = host.Requests.Count;

        // A commit to a bucket the replica does not hold wakes no stream, so nothing is pulled; one to p2 arrives live.
        await host.WriteAsync("p3|bob"); // n2
        await Task.Delay(Quiet);
        await host.WriteAsync("p2|bob"); // n3
        await WaitUntil(async () => (await Local()).SequenceEqual(["n1", "n3"]), "the p2 note, live");
        Assert.AreEqual(streams, host.Requests.Count, "no stream reopened meanwhile");
    }

    [TestMethod(DisplayName = "C1 P3: the client's live page stream names the subscriptions of its pull requests and reconnects when they change")]
    public async Task PageStreamClientReconnectsWithNewSubscriptions()
    {
        BsyncInMemorySyncServer<Note> Server(BsyncRules<Note>? rules) => new(new BsyncInMemorySyncServerOptions<Note> { Cloner = NoteJson.Clone, Fingerprint = NoteJson.Fingerprint, Rules = rules });
        var (notes, tasks) = (Server(Rules()), Server(null));
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(TestAuthHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        var bodies = new ConcurrentQueue<string>();
        app.Use(async (http, next) =>
        {
            if (http.Request.Path.Value?.EndsWith("/stream", StringComparison.Ordinal) == true)
            {
                http.Request.EnableBuffering();
                bodies.Enqueue(await new StreamReader(http.Request.Body).ReadToEndAsync());
                http.Request.Body.Position = 0;
            }

            await next(http);
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBitBsyncCollections(new BsyncEndpointOptions
        {
            SupportedSchemas = new HashSet<string>([SyncTestHost.SchemaId], StringComparer.Ordinal),
            ResolveScope = http => http.User.FindFirst("tenant")?.Value,
        }, group => group.Add("notes", notes, SyncTestHost.Json).Add("tasks", tasks, SyncTestHost.Json));
        await app.StartAsync();

        var http = app.GetTestServer().CreateClient();
        http.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "alice");
        http.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, "team");
        http.DefaultRequestHeaders.Add(TestAuthHandler.ProjectsHeader, "p1,p2");
        var batch = new BsyncHttpPullBatch(http, SyncTestHost.SchemaId);
        BsyncHttpSyncTransport<Note> Transport(string name) => new(http, new BsyncHttpSyncTransportOptions { Collection = name, SchemaId = SyncTestHost.SchemaId, PullBatch = batch }, SyncTestHost.Json);
        var (notesTransport, tasksTransport) = (Transport("notes"), Transport("tasks"));
        var p1 = new BsyncSubscription("project", "p1");
        var p2 = new BsyncSubscription("project", "p2");
        var first = await notesTransport.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10) { Features = [BsyncFeatures.Removals], Subscription = p1 });
        await tasksTransport.PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10));

        using var stop = new CancellationTokenSource();
        var wakes = System.Threading.Channels.Channel.CreateUnbounded<bool>();
        var listening = Task.Run(async () =>
        {
            try
            {
                await foreach (var _ in notesTransport.StreamAsync(BsyncCheckpoint.Start, stop.Token))
                {
                    wakes.Writer.TryWrite(true);
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
        var tasksListening = Task.Run(async () =>
        {
            try
            {
                await foreach (var _ in tasksTransport.StreamAsync(BsyncCheckpoint.Start, stop.Token))
                {
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
        using var timeout = new CancellationTokenSource(Soon);
        await wakes.Reader.ReadAsync(timeout.Token); // the page sent on connect
        Assert.IsTrue(bodies.Any(body => body.Contains("\"parameter\":\"p1\"", StringComparison.Ordinal)));

        // The replica now holds p2 too: the stream reconnects naming it, and a commit to p2 alone reaches it.
        await notesTransport.PullAsync(new BsyncPullRequest(first.Checkpoint, 10) { Features = [BsyncFeatures.Removals], Subscription = p1, Also = [p2] });
        await WaitUntil(() => Task.FromResult(bodies.Any(body => body.Contains("\"parameter\":\"p2\"", StringComparison.Ordinal))), "a stream request naming p2");
        await Task.Delay(Quiet); // the reconnection's page
        while (wakes.Reader.TryRead(out _))
        {
        }

        notes.Push(Admin, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-x", "x", null, new Note { Id = "x", Title = "x", Body = "p2|bob", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "s") })]));
        using var heard = new CancellationTokenSource(Soon);
        await wakes.Reader.ReadAsync(heard.Token);

        await stop.CancelAsync();
        await Task.WhenAll(listening, tasksListening);
    }

    [TestMethod(DisplayName = "C1 P3: the multiplexed client names each collection's subscriptions and reopens at once when the application changes them")]
    public async Task MultiplexedClientNamesItsSubscriptions()
    {
        await using var host = await StartAsync();
        using var client = host.Client(projects: "p1,p2");
        var subscriptions = new BsyncSubscriptions<Note> { ActiveAccount = () => "a" };
        subscriptions.Subscribe("project", "p1");
        var hints = BsyncHttpSyncHints.Multiplexed(_ => client, Schema, "sync", new Dictionary<string, BsyncSubscriptions> { ["notes"] = subscriptions });
        using var stop = new CancellationTokenSource();
        var heard = System.Threading.Channels.Channel.CreateUnbounded<string>();
        var listening = Task.Run(async () =>
        {
            try
            {
                await foreach (var collection in hints("a", ["notes"], stop.Token))
                {
                    heard.Writer.TryWrite(collection);
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
        bool Named(string json) => host.Requests.Any(r => r == "/sync/hints?collections=notes&subscriptions=" + json);
        async Task<string?> Next(TimeSpan timeout)
        {
            using var deadline = new CancellationTokenSource(timeout);
            try
            {
                return await heard.Reader.ReadAsync(deadline.Token);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
        }

        Assert.AreEqual("notes", await Next(Soon)); // on connect
        Assert.IsTrue(Named("""{"notes":[{"rule":"project","parameter":"p1"}]}"""), string.Join("\n", host.Requests));
        subscriptions.Subscribe("project", "p2");
        Assert.AreEqual("notes", await Next(Soon)); // the reopened stream's announcement
        Assert.IsTrue(Named("""{"notes":[{"rule":"project","parameter":"p1"},{"rule":"project","parameter":"p2"}]}"""), string.Join("\n", host.Requests));

        await host.WriteAsync("p3|bob");
        var other = await Next(Quiet);
        await host.WriteAsync("p2|bob");
        var own = await Next(Soon);

        Assert.IsNull(other);
        Assert.AreEqual("notes", own);
        await stop.CancelAsync();
        await listening;
    }

    private static string Many(int count, int parameterLength = 2) =>
        "[" + string.Join(',', Enumerable.Range(0, count).Select(i => $$"""{"rule":"project","parameter":"{{i.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(parameterLength, '0')}}"}""")) + "]";

    [TestMethod(DisplayName = "C1 P3: a hint request names at most 64 subscriptions in all; more is refused with a clear 400 invalid-request")]
    public async Task TooManySubscriptionsAreRefused()
    {
        await using var host = await StartAsync();
        using var client = host.Client();

        using (var most = await client.GetAsync($"sync/collections/notes/hints?subscriptions={Query(Many(64))}", HttpCompletionOption.ResponseHeadersRead))
        {
            Assert.AreEqual(System.Net.HttpStatusCode.OK, most.StatusCode, await Describe(most));
        }

        foreach (var path in new[] { $"sync/collections/notes/hints?subscriptions={Query(Many(65))}", $"sync/hints?collections=notes&subscriptions={Query("{\"notes\":" + Many(65) + "}")}" })
        {
            using var response = await client.GetAsync(path, HttpCompletionOption.ResponseHeadersRead);
            Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, response.StatusCode, path);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("invalid-request", body, StringComparison.Ordinal);
            Assert.Contains("more than 64 subscriptions", body, StringComparison.Ordinal);
        }
    }

    [TestMethod(DisplayName = "C1 P3: the client names no subscriptions on a hint route when they exceed 64 or 6 KiB encoded, rather than sending a request that would be refused")]
    public void ClientNamesNoneAboveTheLimits()
    {
        BsyncSubscription[] Subscriptions(int count, int length) => [.. Enumerable.Range(0, count).Select(i => new BsyncSubscription("project", i.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(length, '0')))];
        IReadOnlyList<KeyValuePair<string, IReadOnlyList<BsyncSubscription>>> PerCollection(int count, int length) =>
            [KeyValuePair.Create<string, IReadOnlyList<BsyncSubscription>>("notes", Subscriptions(count, length)), KeyValuePair.Create<string, IReadOnlyList<BsyncSubscription>>("tasks", Subscriptions(count, length))];

        Assert.IsNotNull(BsyncHintSubscriptionQuery.Query(Subscriptions(64, 2)));
        Assert.IsNotNull(BsyncHintSubscriptionQuery.Query([.. Subscriptions(64, 2), .. Subscriptions(64, 2)]), "duplicates count once");
        Assert.IsNull(BsyncHintSubscriptionQuery.Query(Subscriptions(65, 2)));
        Assert.IsNull(BsyncHintSubscriptionQuery.Query(Subscriptions(20, 500)), "a request line that servers and proxies would refuse");
        Assert.IsNotNull(BsyncHintSubscriptionQuery.PerCollectionQuery(PerCollection(32, 2)));
        Assert.IsNull(BsyncHintSubscriptionQuery.PerCollectionQuery(PerCollection(33, 2)), "the limit counts every collection's subscriptions");
    }

    [TestMethod(DisplayName = "C1 P3: with RequireHintSubscriptions, a hint stream of a collection with sync rules that names none wakes only for commits the server cannot attribute, not for every commit of the scope")]
    public async Task RequiredSubscriptionsSilenceStreamsThatNameNone()
    {
        await using var host = await StartAsync(require: true);
        using var client = host.Client(projects: "p1");
        using var stream = await OpenAsync(client, "sync/collections/notes/hints");
        using var multiplexed = await OpenAsync(client, "sync/hints?collections=notes");
        using var named = await OpenAsync(client, $"sync/collections/notes/hints?subscriptions={Query("""[{"rule":"project","parameter":"p1"}]""")}");

        await host.WriteAsync("p3|bob");
        await host.WriteAsync("p1|bob");

        Assert.AreEqual("resync", (await named.NextAsync(Soon))?.Event, "a stream that names its subscriptions hears them");
        Assert.IsNull(await stream.NextAsync(Quiet));
        Assert.IsNull(await multiplexed.NextAsync(Quiet));
    }

    [TestMethod(DisplayName = "C1 P3: a stream re-checks its caller at most once a second however busy its buckets, and still checks before it sends")]
    public async Task RecheckIsThrottled()
    {
        var resolved = 0;
        await using var host = await StartAsync(resolved: () => Interlocked.Increment(ref resolved));
        using var client = host.Client(projects: "p1");
        using var stream = await OpenAsync(client, $"sync/collections/notes/hints?subscriptions={Query("""[{"rule":"project","parameter":"p1"}]""")}");
        var opened = Volatile.Read(ref resolved);

        var started = System.Diagnostics.Stopwatch.StartNew();
        for (var commit = 0; commit < 30; commit++)
        {
            await host.WriteAsync("p1|bob");
            await Task.Delay(10);
        }

        var burst = started.Elapsed;
        Assert.AreEqual("resync", (await stream.NextAsync(Soon))?.Event);
        await Task.Delay(BsyncStreamRecheckInterval + TimeSpan.FromMilliseconds(300));
        var checks = Volatile.Read(ref resolved) - opened;

        // At most one check per started second of the burst, plus the one that ends it.
        Assert.IsLessThanOrEqualTo((int)Math.Ceiling(burst.TotalSeconds / BsyncStreamRecheckInterval.TotalSeconds) + 2, checks, $"{checks} checks in {burst}");
        Assert.IsGreaterThan(0, checks);
    }

    private static readonly TimeSpan BsyncStreamRecheckInterval = TimeSpan.FromSeconds(1);

    [TestMethod(DisplayName = "C1 P3: the multiplexed client does not reopen its stream (and resync every collection) for subscription events that leave the named set as it was")]
    public async Task MultiplexedClientKeepsItsStreamForUnchangedSubscriptions()
    {
        await using var host = await StartAsync();
        using var client = host.Client(projects: "p1,p2");
        var subscriptions = new BsyncSubscriptions<Note> { ActiveAccount = () => "a" };
        subscriptions.Subscribe("project", "p1");
        var changes = 0;
        subscriptions.Changed += () => Interlocked.Increment(ref changes);
        var hints = BsyncHttpSyncHints.Multiplexed(_ => client, Schema, "sync", new Dictionary<string, BsyncSubscriptions> { ["notes"] = subscriptions });
        using var stop = new CancellationTokenSource();
        var heard = System.Threading.Channels.Channel.CreateUnbounded<string>();
        var listening = Task.Run(async () =>
        {
            try
            {
                await foreach (var collection in hints("a", ["notes"], stop.Token))
                {
                    heard.Writer.TryWrite(collection);
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
        using (var connected = new CancellationTokenSource(Soon))
        {
            Assert.AreEqual("notes", await heard.Reader.ReadAsync(connected.Token)); // on connect
        }

        var requests = host.Requests.Count;

        subscriptions.Subscribe("project", "p1"); // subscribed already
        subscriptions.Held("a", [new BsyncSubscription("project", "p1")]); // a pull stored what was named
        await Task.Delay(Quiet);

        Assert.AreEqual(0, Volatile.Read(ref changes), "subscribing again changes nothing");
        Assert.AreEqual(requests, host.Requests.Count, "the stream was not reopened");
        Assert.IsFalse(heard.Reader.TryRead(out _), "no announcement of a reopened stream");
        subscriptions.Subscribe("project", "p2");
        using (var reopened = new CancellationTokenSource(Soon))
        {
            Assert.AreEqual("notes", await heard.Reader.ReadAsync(reopened.Token)); // a real change still reopens it
        }

        Assert.AreEqual(1, Volatile.Read(ref changes));
        await stop.CancelAsync();
        await listening;
    }

    private static async Task WaitUntil(Func<Task<bool>> condition, string what)
    {
        for (var attempt = 0; attempt < 300; attempt++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail($"Timed out waiting for: {what}");
    }
}
