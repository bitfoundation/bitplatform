using System.Diagnostics;
using Bit.Belemetry;
using Bit.Websites.Telemetry;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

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
    public void ABrokenConnectionStringStopsTheStartup()
    {
        using var factory = CreateFactory("IngestionEndpoint=http://127.0.0.1:9/");

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("InstrumentationKey", error.Message);
    }

    [TestMethod]
    public void TheSamplerKeepsEveryErrorAndATenthOfTheRest()
    {
        var sampler = new SiteTelemetrySampler(0.1);
        var kept = TraceId(sampled: true);
        var dropped = TraceId(sampled: false);

        Assert.IsTrue(sampler.OnSpan(Span(dropped, BelemetryStatusCode.Error)));
        Assert.IsFalse(sampler.OnSpan(Span(dropped, BelemetryStatusCode.Unset)));

        var handled = Span(dropped, BelemetryStatusCode.Unset);
        handled.Events.Add(new() { Name = "exception" });
        Assert.IsTrue(sampler.OnSpan(handled));

        var sampled = Span(kept, BelemetryStatusCode.Unset);
        Assert.IsTrue(sampler.OnSpan(sampled));
        Assert.AreEqual(0.1, sampled.SamplingRatio);

        Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Error, TraceId = dropped }));
        Assert.IsFalse(sampler.OnLog(new() { Severity = BelemetrySeverity.Warn, TraceId = dropped }));
        Assert.IsTrue(sampler.OnLog(new() { Severity = BelemetrySeverity.Info }));

        var log = new BelemetryLogRecord { Severity = BelemetrySeverity.Info, TraceId = kept };
        Assert.IsTrue(sampler.OnLog(log));
        Assert.AreEqual(0.1, log.SamplingRatio);
    }

    private static WebApplicationFactory<Program> CreateFactory(string? connectionString) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting(SiteTelemetry.ConnectionStringKey, connectionString);
            // Without Persistence, so the exports that fail against the dead endpoint are not kept on this machine's disk.
            builder.UseSetting("Belemetry:Server:Features", "Errors, Logs, Traces, Metrics");
            builder.ConfigureServices(services => services.AddLogging(logging => logging.ClearProviders()));
        });

    private static BelemetrySpan Span(string traceId, BelemetryStatusCode status) =>
        new() { TraceId = traceId, SpanId = ActivitySpanId.CreateRandom().ToHexString(), Name = "GET /", Status = status };

    private static string TraceId(bool sampled)
    {
        while (true)
        {
            var traceId = ActivityTraceId.CreateRandom().ToHexString();
            if (BelemetrySampler.ShouldSample(traceId, 0.1) == sampled) return traceId;
        }
    }
}
