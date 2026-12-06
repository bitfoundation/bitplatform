namespace Bit.Belemetry;

/// <summary>Picks the points of a metric that belong in an export of a given temporality.</summary>
internal static class BelemetryOtlpMetricPoints
{
    public static List<BelemetryMetricPoint> Select(BelemetryMetric metric, BelemetryMetricTemporality temporality)
    {
        return IsFiltered(metric, temporality) ? metric.Points.Where(p => HasDeltaValue(metric, p)).ToList() : metric.Points;
    }

    /// <summary>How many points <see cref="Select"/> picks, without picking them.</summary>
    public static int Count(BelemetryMetric metric, BelemetryMetricTemporality temporality)
    {
        return IsFiltered(metric, temporality) ? metric.Points.Count(p => HasDeltaValue(metric, p)) : metric.Points.Count;
    }

    /// <summary>How many points of all the metrics of <paramref name="metrics"/> an export picks: none means nothing to send.</summary>
    public static int Count(IEnumerable<BelemetryMetric> metrics, BelemetryMetricTemporality temporality)
    {
        return metrics.Sum(m => Count(m, temporality));
    }

    // A delta stream reports only what changed: a point without measurements in the interval would be a
    // misleading zero for a sum and an empty histogram, so it is left out, as the OTel SDKs do. Gauges and
    // cumulative streams always report their current state.
    private static bool IsFiltered(BelemetryMetric metric, BelemetryMetricTemporality temporality) =>
        temporality == BelemetryMetricTemporality.Delta && metric.Type != BelemetryMetricType.Gauge;

    private static bool HasDeltaValue(BelemetryMetric metric, BelemetryMetricPoint p) =>
        p.HasDeltaUpdate || (metric.Type == BelemetryMetricType.Sum && (p.DeltaValue != 0 || p.DeltaLongValue != 0));
}
