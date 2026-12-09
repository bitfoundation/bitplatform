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
        if (span.Attributes.Any(attribute => attribute.Value is string value && HealthCheckPath().IsMatch(value))) return false;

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
    /// Drops the metrics that come out every minute for each route, host or component and tell nothing the calls' own
    /// durations don't: a Blazor event handler's duration, the router's match attempts and the HTTP client's connection pool.
    /// </summary>
    public bool OnMetric(BelemetryMetric metric) => metric.Name is not ("aspnetcore.components.handle_event.duration"
        or "aspnetcore.routing.match_attempts" or "http.client.open_connections" or "http.client.connection.duration"
        or "http.client.request.time_in_queue");

    private static bool IsKnown(BelemetryAttributes attributes) => attributes.GetString(KnownExceptionAttribute) is "true";

    /// <summary>/alive or /health in any case, but not /healthcare.</summary>
    [GeneratedRegex(@"/(alive|health)(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HealthCheckPath();
}
