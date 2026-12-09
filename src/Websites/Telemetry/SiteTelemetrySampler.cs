using System.Text.RegularExpressions;
using Bit.Belemetry;

namespace Bit.Websites.Telemetry;

/// <summary>
/// Thins out the server's records the way bit Boilerplate's apps do (its AppBelemetryProcessor), decided once a span or
/// log has ended (tail-based): every failed span, every span slower than <see cref="SlowSpanThreshold"/> but a
/// background job's, every error log and every event is kept, and of the rest a <paramref name="ratio"/> - whole traces,
/// decided on the trace id, so a kept request keeps its calls and logs. What it keeps carries the ratio, so Application
/// Insights counts each one for those dropped and its request and dependency counts stay true. Health checks and the
/// metrics <see cref="OnMetric"/> names are dropped.
/// </summary>
internal sealed partial class SiteTelemetrySampler(double ratio) : IBelemetryProcessor
{
    public static readonly TimeSpan SlowSpanThreshold = TimeSpan.FromSeconds(1);

    public bool OnSpan(BelemetrySpan span)
    {
        if (span.Attributes.Any(attribute => attribute.Value is string value && HealthCheckPath().IsMatch(value))) return false;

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
    /// Drops the metrics that come out every minute for each route, host or component and tell nothing the requests' own
    /// durations don't: a Blazor event handler's duration, the router's match attempts and the HTTP client's connection pool.
    /// </summary>
    public bool OnMetric(BelemetryMetric metric) => metric.Name is not ("aspnetcore.components.handle_event.duration"
        or "aspnetcore.routing.match_attempts" or "http.client.open_connections" or "http.client.connection.duration"
        or "http.client.request.time_in_queue");

    /// <summary>/alive or /health in any case, but not /healthcare.</summary>
    [GeneratedRegex(@"/(alive|health)(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HealthCheckPath();
}
