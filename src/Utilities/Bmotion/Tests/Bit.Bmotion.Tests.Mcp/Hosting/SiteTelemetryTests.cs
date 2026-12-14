using System.Diagnostics;
using Bit.Belemetry;
using Bit.Websites.Telemetry;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bit.Bmotion.Tests.Mcp.Hosting;

/// <summary>
/// bitplatform's own telemetry (src/Websites/Telemetry), which every website and demo server compiles in and turns on
/// only where the deployment hands it an Application Insights connection string. This demo's host stands for all of them:
/// the hosting startup has to run from the server's own assembly, without a line in its Program.cs.
/// </summary>
[TestClass]
public class SiteTelemetryTests
{
    // A well-formed connection string whose endpoints take nothing: no test sends a byte anywhere.
    private const string ConnectionString = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=http://127.0.0.1:9/;LiveEndpoint=http://127.0.0.1:9/";

    [TestMethod]
    public async Task WithoutAConnectionStringTheSiteSendsNothing()
    {
        await using var factory = CreateFactory(connectionString: null);

        var page = await factory.CreateClient().GetStringAsync("/");

        Assert.DoesNotContain("bit-belemetry-config", page);
        Assert.IsNull(factory.Services.GetService<SiteTelemetryMarker>());
    }

    [TestMethod]
    public async Task WithAConnectionStringTheBrowserGetsTheScriptAndTheExporter()
    {
        await using var factory = CreateFactory(ConnectionString);

        var page = await factory.CreateClient().GetStringAsync("/");

        Assert.Contains("<script type=\"application/json\" id=\"bit-belemetry-config\"", page);
        Assert.Contains("\"type\":\"azureMonitor\"", page);
        Assert.Contains("bit-belemetry", page[page.IndexOf("<script type=\"module\"", StringComparison.Ordinal)..]);
        Assert.IsNotNull(factory.Services.GetService<SiteTelemetryMarker>());
    }

    [TestMethod]
    public async Task ThePageSamplesItsRecordsLikeTheServer()
    {
        await using var factory = CreateFactory(ConnectionString);

        var page = await factory.CreateClient().GetStringAsync("/");

        Assert.Contains("\"recordRatio\":0.05", page);
        Assert.Contains("\"slowSpanMs\":1000", page);
        Assert.Contains("\"documentLoad\":false", page);
    }

    [TestMethod]
    public async Task TheServerLeavesOutHealthChecksLongConnectionsAndFineGrainedMeters()
    {
        await using var factory = CreateFactory(ConnectionString);

        var options = factory.Services.GetRequiredService<IOptions<BelemetryOptions>>().Value;

        foreach (var path in new[] { "/healthz", "/alive", "/_framework", "/_content", "/_blazor", "/service-worker", "/app-hub", "/hub/bcrdt" })
        {
            CollectionAssert.Contains(options.Server.IgnoredRequestPaths, path);
        }

        // The paths are prefixes: a bare /health would leave out /healthcare's requests, its failures included.
        CollectionAssert.DoesNotContain(options.Server.IgnoredRequestPaths, "/health");

        Assert.IsFalse(options.Metrics.Meters.Any(meter => meter.StartsWith("Microsoft.AspNetCore.Components", StringComparison.Ordinal)), "Blazor's meters send a series a minute each, from every site.");

        var rules = factory.Services.GetRequiredService<IOptions<LoggerFilterOptions>>().Value.Rules;
        Assert.IsTrue(rules.Any(rule => rule is { ProviderName: "Belemetry", CategoryName: "Microsoft.AspNetCore", LogLevel: LogLevel.Warning }));
    }

    [TestMethod]
    public void ABrokenConnectionStringStopsTheStartup()
    {
        using var factory = CreateFactory("IngestionEndpoint=http://127.0.0.1:9/");

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("InstrumentationKey", error.Message);
    }

    [TestMethod]
    public void TheSamplerDropsHealthChecks()
    {
        var sampler = new SiteTelemetrySampler(SiteTelemetry.DefaultSamplingRatio);
        var kept = TraceId(sampled: true);

        Assert.IsFalse(sampler.OnSpan(Span(kept, BelemetryStatusCode.Error, path: "/health")));
        Assert.IsFalse(sampler.OnSpan(Span(kept, BelemetryStatusCode.Unset, path: "/ALIVE")));
        Assert.IsTrue(sampler.OnSpan(Span(kept, BelemetryStatusCode.Unset, path: "/healthcare")));

        // The sites' own probe.
        Assert.IsFalse(sampler.OnSpan(Span(kept, BelemetryStatusCode.Unset, path: "/healthz")));

        // A call is read off the path of its url.full alone: neither its host nor its query makes it a probe.
        Assert.IsFalse(sampler.OnSpan(Call(kept, BelemetryStatusCode.Unset, "https://api.example.com/health")));
        Assert.IsTrue(sampler.OnSpan(Call(kept, BelemetryStatusCode.Error, "https://health.example.com/orders")));
        Assert.IsTrue(sampler.OnSpan(Call(kept, BelemetryStatusCode.Error, "https://example.com/login?returnUrl=/health")));

        // A probe's sub-endpoints, and a trailing slash.
        Assert.IsFalse(sampler.OnSpan(Span(kept, BelemetryStatusCode.Error, path: "/health/ready")));
        Assert.IsFalse(sampler.OnSpan(Span(kept, BelemetryStatusCode.Unset, path: "/healthz/")));
        Assert.IsFalse(sampler.OnSpan(Call(kept, BelemetryStatusCode.Error, "https://api.example.com/health/live")));
        Assert.IsTrue(sampler.OnSpan(Span(kept, BelemetryStatusCode.Unset, path: "/health-tips")));

        // A relative url.full is a path on every platform (Linux would parse it as a file:// URI), its query left out.
        Assert.IsFalse(sampler.OnSpan(Call(kept, BelemetryStatusCode.Unset, "/healthz?probe=1")));
        Assert.IsTrue(sampler.OnSpan(Call(kept, BelemetryStatusCode.Error, "/orders?next=/health")));
        Assert.IsTrue(sampler.OnSpan(Call(kept, BelemetryStatusCode.Error, "file:///health")));

        // Every attribute is read: an enricher's url.path does not hide the probe url.full names.
        var enriched = Call(kept, BelemetryStatusCode.Error, "https://svc/health");
        enriched.Attributes.Set(BelemetrySemanticConventions.UrlPath, "/orders");
        Assert.IsFalse(sampler.OnSpan(enriched));

        // The older conventions' attributes.
        foreach (var (key, value) in new[] { ("http.url", "https://svc/healthz"), ("http.target", "/health?full=1") })
        {
            var legacy = Call(kept, BelemetryStatusCode.Error, "https://svc/orders");
            legacy.Attributes.Remove(BelemetrySemanticConventions.UrlFull);
            legacy.Attributes.Set(key, value);
            Assert.IsFalse(sampler.OnSpan(legacy), key);
        }
    }

    [TestMethod]
    public void TheSamplerDropsWhatAProbeLogsBelowAnError()
    {
        var sampler = new SiteTelemetrySampler(SiteTelemetry.DefaultSamplingRatio);
        using var source = new ActivitySource(nameof(TheSamplerDropsWhatAProbeLogsBelowAnError));
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s == source,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);

        foreach (var (path, isProbe) in new[] { ("/healthz", true), ("/health/ready", true), ("/healthcare", false) })
        {
            // A trace the sampling keeps, so only the probe drops a record.
            var traceId = TraceId(sampled: true);
            using var request = source.StartActivity("request", ActivityKind.Server, new ActivityContext(ActivityTraceId.CreateFromString(traceId),
                ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded))!;
            request.SetTag(BelemetrySemanticConventions.UrlPath, path);
            using var inner = source.StartActivity("query", ActivityKind.Internal)!;

            Assert.AreEqual(isProbe is false, sampler.OnLog(new() { Severity = BelemetrySeverity.Info, TraceId = traceId }), path);
            Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Error, TraceId = traceId }), path);
        }

        // Outside any request, and a record of another trace than the current one's.
        Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Info, TraceId = TraceId(sampled: true) }));
        using (var probe = source.StartActivity("request", ActivityKind.Server)!)
        {
            probe.SetTag(BelemetrySemanticConventions.UrlPath, "/healthz");
            Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Info, TraceId = TraceId(sampled: true) }));
        }
    }

    [TestMethod]
    public void TheSamplerKeepsFailedAndSlowSpansAndATwentiethOfTheRest()
    {
        var sampler = new SiteTelemetrySampler(SiteTelemetry.DefaultSamplingRatio);
        var kept = TraceId(sampled: true);
        var dropped = TraceId(sampled: false);

        Assert.IsTrue(sampler.OnSpan(Span(dropped, BelemetryStatusCode.Error)));
        Assert.IsTrue(sampler.OnSpan(Span(dropped, BelemetryStatusCode.Unset, duration: TimeSpan.FromSeconds(2))));
        Assert.IsFalse(sampler.OnSpan(Span(dropped, BelemetryStatusCode.Unset)));

        var handled = Span(dropped, BelemetryStatusCode.Unset);
        handled.Events.Add(new() { Name = "exception" });
        Assert.IsFalse(sampler.OnSpan(handled));

        var job = Span(dropped, BelemetryStatusCode.Unset, duration: TimeSpan.FromMinutes(1));
        job.Attributes.Set("job.type", "Bit.Websites.Jobs.CleanupJob");
        Assert.IsFalse(sampler.OnSpan(job));

        var sampled = Span(kept, BelemetryStatusCode.Unset);
        Assert.IsTrue(sampler.OnSpan(sampled));
        Assert.AreEqual(0.05, sampled.SamplingRatio);

        // Relayed by a page that sampled it at its own record ratio.
        var relayed = Span(dropped, BelemetryStatusCode.Unset);
        relayed.SamplingRatio = 0.05;
        Assert.IsTrue(sampler.OnSpan(relayed));
        Assert.AreEqual(0.05, relayed.SamplingRatio);
    }

    [TestMethod]
    public void TheSamplerKeepsEventsAndErrorsAndATwentiethOfTheOtherLogs()
    {
        var sampler = new SiteTelemetrySampler(SiteTelemetry.DefaultSamplingRatio);
        var kept = TraceId(sampled: true);
        var dropped = TraceId(sampled: false);

        Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Info, EventName = "browser.page_view", TraceId = dropped }));
        Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Error, TraceId = dropped }));
        Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Fatal, TraceId = dropped }));
        Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Info, TraceId = dropped, SamplingRatio = 0.05 }));
        Assert.IsFalse(sampler.OnLog(new() { Severity = BelemetrySeverity.Warn, TraceId = dropped }));

        var log = new BelemetryLogRecord { Severity = BelemetrySeverity.Info, TraceId = kept };
        Assert.IsTrue(sampler.OnLog(log));
        Assert.AreEqual(0.05, log.SamplingRatio);

        // Outside a trace - the startup, a background job - each entry is decided on its own.
        var outside = Enumerable.Range(0, 2000)
            .Select(i => new BelemetryLogRecord { Severity = BelemetrySeverity.Info, TraceId = i % 2 is 0 ? null : new string('0', 32) })
            .ToArray();
        var keptOutside = outside.Where(sampler.OnLog).ToArray();
        Assert.IsTrue(keptOutside.Length is > 0 and < 2000);
        Assert.IsTrue(keptOutside.All(entry => entry.SamplingRatio is 0.05));
    }

    [TestMethod]
    public void TheSamplerDropsTheFineGrainedMetrics()
    {
        var sampler = new SiteTelemetrySampler(SiteTelemetry.DefaultSamplingRatio);

        foreach (var name in new[] { "aspnetcore.components.handle_event.duration", "aspnetcore.routing.match_attempts", "http.client.open_connections",
                                     "http.client.connection.duration", "http.client.request.time_in_queue", "dotnet.gc.last_collection.heap.size",
                                     "dotnet.jit.compiled_methods", "http.server.active_requests", "kestrel.active_connections", "belemetry.records.exported" })
        {
            Assert.IsFalse(sampler.OnMetric(new() { Name = name }), name);
        }

        Assert.IsTrue(sampler.OnMetric(new() { Name = "http.server.request.duration" }));
        Assert.IsTrue(sampler.OnMetric(new() { Name = "aspnetcore.components.navigate" }));
        Assert.IsTrue(sampler.OnMetric(new() { Name = "dotnet.process.memory.working_set" }));
    }

    private static WebApplicationFactory<Program> CreateFactory(string? connectionString) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting(SiteTelemetry.ConnectionStringKey, connectionString);
            // Without Persistence, so the exports that fail against the dead endpoint are not kept on this machine's disk.
            builder.UseSetting("Belemetry:Server:Features", "Errors, Logs, Traces, Metrics");
            builder.ConfigureServices(services => services.AddLogging(logging => logging.ClearProviders()));
        });

    private static BelemetrySpan Span(string traceId, BelemetryStatusCode status, string path = "/", TimeSpan duration = default)
    {
        var span = new BelemetrySpan
        {
            TraceId = traceId,
            SpanId = ActivitySpanId.CreateRandom().ToHexString(),
            Name = $"GET {path}",
            Status = status,
            StartTimeUnixNano = 0,
            EndTimeUnixNano = (duration == default ? TimeSpan.FromMilliseconds(20) : duration).Ticks * 100,
        };
        span.Attributes.Set(BelemetrySemanticConventions.UrlPath, path);
        return span;
    }

    private static BelemetrySpan Call(string traceId, BelemetryStatusCode status, string url)
    {
        var span = new BelemetrySpan
        {
            TraceId = traceId,
            SpanId = ActivitySpanId.CreateRandom().ToHexString(),
            Name = "GET",
            Kind = BelemetrySpanKind.Client,
            Status = status,
            StartTimeUnixNano = 0,
            EndTimeUnixNano = TimeSpan.FromMilliseconds(20).Ticks * 100,
        };
        span.Attributes.Set(BelemetrySemanticConventions.UrlFull, url);
        return span;
    }

    private static string TraceId(bool sampled)
    {
        while (true)
        {
            var traceId = ActivityTraceId.CreateRandom().ToHexString();
            if (BelemetrySampler.ShouldSample(traceId, SiteTelemetry.DefaultSamplingRatio) == sampled) return traceId;
        }
    }
}
