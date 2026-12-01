using Bit.Belemetry;

namespace Bit.BlazorUI.Demo.Client.Telemetry;

/// <summary>
/// Thins out what the apps send, as bit Boilerplate's apps do (its AppBelemetryProcessor): every unexpected error and
/// every span slower than a second is kept, and of the rest only <see cref="SamplingRatio"/> - whole traces, decided on
/// the trace id, so a kept call keeps its logs. What is kept carries the ratio it was kept at, so Application Insights
/// counts each one for those dropped. Metrics are not sampled.
/// </summary>
internal sealed class AppTelemetrySampler : IBelemetryProcessor
{
    public const double SamplingRatio = 0.05;

    /// <summary>What <see cref="AppTelemetry.ReportHandledException"/> marks an expected exception with.</summary>
    public const string KnownExceptionAttribute = "HasKnownException";

    public bool OnSpan(BelemetrySpan span)
    {
        var isUnexpectedFailure = span.Status is BelemetryStatusCode.Error && IsKnown(span.Attributes) is false;
        var wasSlow = span.Duration > TimeSpan.FromSeconds(1);

        if (isUnexpectedFailure || wasSlow) return true;

        if (BelemetrySampler.ShouldSample(span.TraceId, SamplingRatio) is false) return false;

        span.SamplingRatio = Math.Min(span.SamplingRatio, SamplingRatio);
        return true;
    }

    public bool OnLog(BelemetryLogRecord log)
    {
        // Events - page views, web vitals, the exceptions Belemetry records itself - are measurements or errors rather
        // than log lines: they pass as they are.
        if (string.IsNullOrEmpty(log.EventName) is false) return true;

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

    private static bool IsKnown(BelemetryAttributes attributes) => attributes.GetString(KnownExceptionAttribute) is "true";
}
