namespace Bit.Belemetry;

/// <summary>Picks the points of a metric that belong in an export of a given temporality.</summary>
internal static class BelemetryOtlpMetricPoints
{
    public static List<BelemetryMetricPoint> Select(BelemetryMetric metric, BelemetryMetricTemporality temporality)
    {
        return IsFiltered(metric, temporality) ? metric.Points.Where(p => HasDeltaValue(metric, p)).ToList() : metric.Points;
    }

    /// <summary>The metrics of <paramref name="metrics"/> with any point to export, each with the points <see cref="Select"/> picks.</summary>
    public static List<(BelemetryMetric Metric, List<BelemetryMetricPoint> Points)> SelectAll(IEnumerable<BelemetryMetric> metrics, BelemetryMetricTemporality temporality)
    {
        var selected = new List<(BelemetryMetric, List<BelemetryMetricPoint>)>();
        foreach (var metric in metrics)
        {
            var points = Select(metric, temporality);
            if (points.Count > 0) selected.Add((metric, points));
        }
        return selected;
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

    // The same rule as Azure Monitor's items, so both exporters agree on what is new. The values cover a point built
    // without HasDeltaUpdate, such as one a metric processor makes.
    private static bool HasDeltaValue(BelemetryMetric metric, BelemetryMetricPoint p) => p.HasDeltaUpdate || metric.Type switch
    {
        BelemetryMetricType.Sum => p.DeltaValue != 0 || p.DeltaLongValue != 0,
        BelemetryMetricType.Histogram => p.DeltaCount != 0,
        _ => false,
    };
}
