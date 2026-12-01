using Bit.Belemetry;

namespace Bit.Websites.Telemetry;

/// <summary>
/// Keeps every error and a <paramref name="ratio"/> of the rest, decided once a span or log has ended (tail-based),
/// on its trace id: what it keeps of a successful request is the whole request, its calls and logs with it. What it
/// keeps carries the ratio, so Application Insights counts each one for those dropped and its request and dependency
/// counts stay true.
/// </summary>
internal sealed class SiteTelemetrySampler(double ratio) : IBelemetryProcessor
{
    public bool OnSpan(BelemetrySpan span)
    {
        // A failed request or call, and a span an exception was recorded on, though it was handled.
        if (span.Status is BelemetryStatusCode.Error || span.Events.Any(e => e.Name is "exception")) return true;

        if (BelemetrySampler.ShouldSample(span.TraceId, ratio) is false) return false;

        // The decisions nest, so the trace was kept at the smaller ratio.
        span.SamplingRatio = Math.Min(span.SamplingRatio, ratio);
        return true;
    }

    public bool OnLog(BelemetryLogRecord log)
    {
        if (log.Severity >= BelemetrySeverity.Error || log.HasException) return true;

        // Outside a request - the startup, a background job - logs are few, and each tells something a sample might drop.
        if (string.IsNullOrEmpty(log.TraceId)) return true;

        if (BelemetrySampler.ShouldSample(log.TraceId, ratio) is false) return false;

        log.SamplingRatio = Math.Min(log.SamplingRatio, ratio);
        return true;
    }
}
