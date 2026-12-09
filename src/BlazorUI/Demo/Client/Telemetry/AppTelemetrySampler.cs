using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Bit.Belemetry;

namespace Bit.BlazorUI.Demo.Client.Telemetry;

/// <summary>
/// Thins out what the apps send, as bit Boilerplate's apps do (its AppBelemetryProcessor) and the sites' servers do
/// (SiteTelemetrySampler): every unexpected error, every span slower than <see cref="SlowSpanThreshold"/> but a background
/// job's, and every event is kept, and of the rest only <see cref="SamplingRatio"/> - whole traces, decided on the trace
/// id, so a kept call keeps its logs. What is kept carries the ratio it was kept at, so Application Insights counts each
/// one for those dropped. Health checks and the metrics <see cref="OnMetric"/> names are dropped.
/// </summary>
internal sealed partial class AppTelemetrySampler : IBelemetryProcessor
{
    public const double SamplingRatio = 0.05;

    public static readonly TimeSpan SlowSpanThreshold = TimeSpan.FromSeconds(1);

    /// <summary>What <see cref="AppTelemetry.ReportHandledException"/> marks an expected exception with.</summary>
    public const string KnownExceptionAttribute = "HasKnownException";

    public bool OnSpan(BelemetrySpan span)
    {
        if (IsHealthCheck(span)) return false;

        // A span the web view relayed was sampled there (Browser.RecordSampleRatio).
        if (span.SamplingRatio <= SamplingRatio) return true;

        if (span.Status is BelemetryStatusCode.Error && IsKnown(span.Attributes) is false) return true;

        // A background job taking minutes is its normal pace, and hangfire.job.duration measures every run.
        if (span.Duration > SlowSpanThreshold && span.Attributes.Contains("job.type") is false) return true;

        if (BelemetrySampler.ShouldSample(span.TraceId, SamplingRatio) is false) return false;

        span.SamplingRatio = Math.Min(span.SamplingRatio, SamplingRatio);
        return true;
    }

    public bool OnLog(BelemetryLogRecord log)
    {
        // Events - page views, web vitals, the exceptions Belemetry records itself - are measurements or errors rather
        // than log lines, and an entry the web view relayed was sampled there: they pass as they are.
        if (string.IsNullOrEmpty(log.EventName) is false || log.SamplingRatio <= SamplingRatio) return true;

        if (log.Severity >= BelemetrySeverity.Error && IsKnown(log.Attributes) is false) return true;

        // The rest at the spans' ratio, decided on the trace id like them when the entry was written within a trace.
        if (log.TraceId is { } traceId && traceId.Any(c => c is not '0'))
        {
            if (BelemetrySampler.ShouldSample(traceId, SamplingRatio) is false) return false;

            log.SamplingRatio = Math.Min(log.SamplingRatio, SamplingRatio);
        }
        else
        {
            if (Random.Shared.NextDouble() >= SamplingRatio) return false;

            log.SamplingRatio *= SamplingRatio;
        }

        return true;
    }

    /// <summary>
    /// Drops the metrics no chart or alert reads, which come out on every export for each route, host, component or heap
    /// generation: a Blazor event handler's duration, the router's match attempts, the HTTP client's connection pool, the
    /// GC heap's size by generation (the working set and the committed memory stay), and the counters that help only while
    /// watching a problem live: the JIT, Kestrel's connections, the requests in flight, SignalR, Belemetry's own exports, and
    /// authentication and authorization.
    /// </summary>
    public bool OnMetric(BelemetryMetric metric) => DroppedMetrics.Contains(metric.Name) is false
        && DroppedMetricPrefixes.Any(prefix => metric.Name.StartsWith(prefix, StringComparison.Ordinal)) is false;

    private static readonly FrozenSet<string> DroppedMetrics = FrozenSet.Create(StringComparer.Ordinal,
        "aspnetcore.components.handle_event.duration", "aspnetcore.routing.match_attempts",
        "http.client.open_connections", "http.client.connection.duration", "http.client.request.time_in_queue",
        "dotnet.gc.last_collection.heap.size", "dotnet.gc.last_collection.heap.fragmentation.size",
        "dotnet.jit.compiled_methods", "dotnet.jit.compiled_il.size", "dotnet.jit.compilation.time",
        "dotnet.assembly.count", "dotnet.timer.count", "dotnet.process.cpu.count",
        "http.server.active_requests", "http.client.active_requests");

    private static readonly string[] DroppedMetricPrefixes =
        ["kestrel.", "signalr.", "belemetry.", "aspnetcore.authentication.", "aspnetcore.authorization."];

    private static bool IsKnown(BelemetryAttributes attributes) => attributes.GetString(KnownExceptionAttribute) is "true";

    /// <summary>
    /// A health probe's span: one whose path - a request's <c>url.path</c> or <c>http.route</c>, else the path of a call's
    /// <c>url.full</c> - ends in /health, /healthz or /alive. Only the path is read, so a call to health.example.com or one
    /// carrying ?returnUrl=/health is no probe, and is kept when it fails or is slow.
    /// </summary>
    private static bool IsHealthCheck(BelemetrySpan span)
    {
        var path = span.Attributes.GetString(BelemetrySemanticConventions.UrlPath)
                   ?? span.Attributes.GetString(BelemetrySemanticConventions.HttpRoute)
                   ?? (Uri.TryCreate(span.Attributes.GetString(BelemetrySemanticConventions.UrlFull), UriKind.Absolute, out var url) ? url.AbsolutePath : null);

        return path is not null && HealthCheckPath().IsMatch(path);
    }

    /// <summary>A path ending in /alive, /health or /healthz in any case, but not /healthcare.</summary>
    [GeneratedRegex(@"/(alive|healthz?)/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HealthCheckPath();
}
