using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// Plan item O1: every pull, push and batch part runs under a <c>Bsync.Server</c> activity and records its duration with
/// its result, and open hint streams are counted.
/// </summary>
[TestClass]
public sealed class ServerTelemetryTests : IDisposable
{
    private const string Pull = """{"checkpoint":null,"limit":10}""";

    private readonly string _collection = "telemetry" + Guid.NewGuid().ToString("N")[..8];
    private readonly MeterListener _meters = new();
    private readonly ActivityListener _activities;
    private readonly ConcurrentQueue<(string Endpoint, string Result)> _durations = new();
    private readonly ConcurrentQueue<Activity> _finished = new();
    private long _subscribers;
    private long _repeated;

    public ServerTelemetryTests()
    {
        _meters.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == BsyncEndpoints.MeterName && instrument.Name is "bsync.server.request.duration" or "bsync.server.hints.subscribers" or "bsync.server.push.repeated_unavailable")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _meters.SetMeasurementEventCallback<double>((instrument, value, tags, state) =>
        {
            var tag = Tags(tags);
            if (tag.GetValueOrDefault("bsync.collection") == _collection)
            {
                _durations.Enqueue((tag["bsync.endpoint"]!, tag["bsync.result"]!));
            }
        });
        _meters.SetMeasurementEventCallback<long>((instrument, value, tags, state) =>
        {
            if (Tags(tags).GetValueOrDefault("bsync.collection") == _collection)
            {
                Interlocked.Add(ref instrument.Name == "bsync.server.push.repeated_unavailable" ? ref _repeated : ref _subscribers, value);
            }
        });
        _meters.Start();
        _activities = new ActivityListener
        {
            ShouldListenTo = source => source.Name == BsyncEndpoints.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.GetTagItem("bsync.collection") as string == _collection)
                {
                    _finished.Enqueue(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(_activities);
    }

    public void Dispose()
    {
        _meters.Dispose();
        _activities.Dispose();
    }

    private static Dictionary<string, string?> Tags(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var tag in tags)
        {
            result[tag.Key] = tag.Value?.ToString();
        }

        return result;
    }

    private async Task<WebApplication> StartAsync(IBsyncAuthority<Note>? authority = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.MapBitBsyncCollections(
            new BsyncEndpointOptions
            {
                SupportedSchemas = new HashSet<string>([SyncTestHost.SchemaId], StringComparer.Ordinal),
                ResolveScope = BsyncEndpointOptions.SharedScope(),
                AllowAnonymous = true,
            },
            group => group.Add(_collection, authority ?? InMemorySyncServerRef.Create().Server, SyncTestHost.Json));
        await app.StartAsync();
        return app;
    }

    private static HttpClient Client(WebApplication app)
    {
        var client = app.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add("Bsync-Protocol", "1");
        client.DefaultRequestHeaders.Add("Bsync-Schema", SyncTestHost.SchemaId);
        return client;
    }

    [TestMethod(DisplayName = "O1: pulls, pushes and batch parts record their duration and result, each under an activity")]
    public async Task RequestsAreTimedAndTraced()
    {
        await using var app = await StartAsync();
        var client = Client(app);

        (await client.PostAsync($"sync/collections/{_collection}/pull", new StringContent(Pull, Encoding.UTF8, "application/json"))).EnsureSuccessStatusCode();
        await client.PostAsync($"sync/collections/{_collection}/push", new StringContent("{}", Encoding.UTF8, "application/json"));
        (await client.PostAsync("sync/pull", new StringContent("{\"collections\":{\"" + _collection + "\":" + Pull + "}}", Encoding.UTF8, "application/json"))).EnsureSuccessStatusCode();

        Assert.AreSequenceEqual(
            [("pull", "ok"), ("pull", "ok"), ("push", "invalid-request")],
            _durations.OrderBy(d => d.Endpoint, StringComparer.Ordinal).ThenBy(d => d.Result, StringComparer.Ordinal).ToList());
        var push = Assert.ContainsSingle(a => (string?)a.GetTagItem("bsync.endpoint") == "push", _finished);
        Assert.AreEqual(("invalid-request", ActivityStatusCode.Error), ((string?)push.GetTagItem("bsync.result"), push.Status));
        Assert.AreEqual(2, _finished.Count(a => (string?)a.GetTagItem("bsync.endpoint") == "pull" && a.Status != ActivityStatusCode.Error));
    }

    [TestMethod(DisplayName = "O1 A3: a push answered 503 again for the same operations is counted as a replica stuck resending it, and forgotten once it succeeds")]
    public async Task RepeatedUnavailablePushesAreCounted()
    {
        var authority = new FailingAuthority(InMemorySyncServerRef.Create().Server);
        await using var app = await StartAsync(authority);
        var client = Client(app);
        var push = $$$"""{"operations":[{"operationId":"op-{{{Guid.NewGuid():N}}}","documentId":"n1","baseVersion":null,"document":{"Id":"n1","UpdatedAt":"000000000001000:000000:n","Deleted":false,"Title":"","Body":""}}]}""";
        var request = JsonSerializerRead(push);
        var key = BsyncRepeatedFailures.KeyOf(request)!;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var response = await client.PostAsync($"sync/collections/{_collection}/push", new StringContent(push, Encoding.UTF8, "application/json"));
            Assert.AreEqual(System.Net.HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }

        Assert.AreEqual((3, 2L), (BsyncRepeatedFailures.CountOf(key), Interlocked.Read(ref _repeated))); // the first failure is not a repeat
        authority.Failing = false;
        (await client.PostAsync($"sync/collections/{_collection}/push", new StringContent(push, Encoding.UTF8, "application/json"))).EnsureSuccessStatusCode();
        Assert.AreEqual(0, BsyncRepeatedFailures.CountOf(key));
    }

    private static BsyncPushRequest<Note> JsonSerializerRead(string json) =>
        System.Text.Json.JsonSerializer.Deserialize(json, NoteJsonContext.Default.BsyncPushRequestNote)!;

    /// <summary>An authority whose pushes fail like a database outage until told otherwise.</summary>
    private sealed class FailingAuthority(IBsyncAuthority<Note> inner) : IBsyncAuthority<Note>
    {
        public volatile bool Failing = true;

        public BsyncAuthorityLimits Limits => inner.Limits;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            inner.PullAsync(context, request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            Failing ? throw new InvalidOperationException("The database is down.") : inner.PushAsync(context, request, cancellationToken);
    }

    [TestMethod(DisplayName = "O1: an open hint stream is counted while it is open")]
    public async Task HintStreamsAreCounted()
    {
        await using var app = await StartAsync();
        var client = Client(app);
        using var cancel = new CancellationTokenSource();

        var response = await client.GetAsync($"sync/collections/{_collection}/hints", HttpCompletionOption.ResponseHeadersRead, cancel.Token);
        var open = Interlocked.Read(ref _subscribers);
        await cancel.CancelAsync();
        response.Dispose();
        for (var attempt = 0; attempt < 100 && Interlocked.Read(ref _subscribers) != 0; attempt++)
        {
            await Task.Delay(20);
        }

        Assert.AreEqual(1, open);
        Assert.AreEqual(0, Interlocked.Read(ref _subscribers));
    }
}
