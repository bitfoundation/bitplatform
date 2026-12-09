using System.Collections.Frozen;
using Bit.Belemetry;

namespace Bit.Websites.Telemetry;

/// <summary>
/// Thins out the server's records the way bit Boilerplate's apps do (its AppBelemetryProcessor), decided once a span or
/// log has ended (tail-based): every failed span, every span slower than <see cref="SlowSpanThreshold"/> but a
/// background job's, every error log and every event is kept, and of the rest a <paramref name="ratio"/> - whole traces,
/// decided on the trace id, so a kept request keeps its calls and logs. What it keeps carries the ratio, so Application
/// Insights counts each one for those dropped and its request and dependency counts stay true. Health checks
/// (<see cref="SiteTelemetryHealthProbe"/>), what they log below an error, and the metrics <see cref="OnMetric"/> names
/// are dropped.
/// </summary>
internal sealed class SiteTelemetrySampler(double ratio) : IBelemetryProcessor
{
    public static readonly TimeSpan SlowSpanThreshold = TimeSpan.FromSeconds(1);

    public bool OnSpan(BelemetrySpan span)
    {
        if (SiteTelemetryHealthProbe.IsHealthCheck(span)) return false;

        // A span the page relayed was sampled there (Browser.RecordSampleRatio).
        if (span.SamplingRatio <= ratio) return true;

        if (span.Status is BelemetryStatusCode.Error) return true;

        // A background job taking minutes is its normal pace, and hangfire.job.duration measures every run.
        if (span.Duration > SlowSpanThreshold && span.Attributes.Contains("job.type") is false) return true;

        if (BelemetrySampler.ShouldSample(span.TraceId, ratio) is false) return false;

        // The decisions nest, so the trace was kept at the smaller ratio.
        span.SamplingRatio = Math.Min(span.SamplingRatio, ratio);
        return true;
    }

    public bool OnLog(BelemetryLogRecord log)
    {
        // Page views, web vitals and custom events are measurements rather than log lines, and an entry the page relayed
        // was sampled there.
        if (string.IsNullOrEmpty(log.EventName) is false || log.SamplingRatio <= ratio) return true;

        if (log.Severity >= BelemetrySeverity.Error) return true;

        // The probe's span is dropped, so what it logs below an error would be a trace of its own: its errors are kept above.
        if (SiteTelemetryHealthProbe.IsWrittenInHealthCheck(log)) return false;

        if (log.TraceId is { } traceId && traceId.Any(c => c is not '0'))
        {
            if (BelemetrySampler.ShouldSample(traceId, ratio) is false) return false;

            log.SamplingRatio = Math.Min(log.SamplingRatio, ratio);
        }
        else
        {
            if (Random.Shared.NextDouble() >= ratio) return false;

            log.SamplingRatio *= ratio;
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
}
