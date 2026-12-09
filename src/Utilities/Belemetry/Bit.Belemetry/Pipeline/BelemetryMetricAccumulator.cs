using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Bit.Belemetry;

/// <summary>
/// The metrics an exporter that sends them less often than they are collected (its <c>MetricsExportInterval</c>) has
/// not sent yet: each collection merged in, one point per series, until its interval has passed since its last send.
/// </summary>
/// <remarks>
/// A series is a metric - its meter, name and type - and a point's attribute set. Its time and cumulative values (a
/// sum's total, a histogram's count, sum, min, max and buckets) are the newest collection's, a gauge keeps its newest
/// value, its deltas add up from the oldest collection on (whose start it keeps) - their min and max over the
/// collections that had measurements - and a series the newer collections lack is still sent. So a cumulative backend
/// and a delta one both get every measurement, one point per series per interval. The collections are shared with the
/// exporters that send each of them (the in-memory exporter keeps them), so their points are copied, never changed.
/// </remarks>
/// <param name="interval">How often the exporter sends.</param>
internal sealed class BelemetryMetricAccumulator(TimeSpan interval)
{
    private readonly object _lock = new();
    private readonly long _interval = BelemetryTime.ToNanoseconds(interval);
    private readonly Dictionary<string, Series> _series = new(StringComparer.Ordinal);
    private List<BelemetryMetric> _metrics = [];
    private BelemetryConsentMark _mark;
    private long? _lastSent;

    /// <summary>
    /// Whether the interval has passed since the last send at <paramref name="nowUnixNano"/>, or since
    /// <paramref name="startUnixNano"/> (the collector's start) before any.
    /// </summary>
    public bool IsDue(long startUnixNano, long nowUnixNano)
    {
        lock (_lock)
        {
            return nowUnixNano - (_lastSent ?? startUnixNano) >= _interval;
        }
    }

    /// <summary>
    /// Merges a collection made under <paramref name="mark"/>. A pending set keeps the mark of its oldest collection: a
    /// revoke after it withdraws the whole set (<see cref="TakeWithdrawn"/>).
    /// </summary>
    public void Add(IReadOnlyList<BelemetryMetric> collection, BelemetryConsentMark mark)
    {
        if (collection.Count == 0) return;

        lock (_lock)
        {
            if (_metrics.Count == 0) _mark = mark;

            Dictionary<string, int>? metricKeys = null;
            foreach (var metric in collection)
            {
                var key = Occurrence(MetricKey(metric), ref metricKeys);
                if (_series.TryGetValue(key, out var series) is false)
                {
                    series = new Series(new BelemetryMetric { Name = metric.Name, Type = metric.Type });
                    _series[key] = series;
                    _metrics.Add(series.Metric);
                }

                var merged = series.Metric;
                merged.Description = metric.Description;
                merged.Unit = metric.Unit;
                merged.IsMonotonic = metric.IsMonotonic;
                merged.Scope = metric.Scope;

                Dictionary<string, int>? pointKeys = null;
                foreach (var point in metric.Points)
                {
                    var pointKey = Occurrence(PointKey(point.Attributes), ref pointKeys);
                    if (series.Points.TryGetValue(pointKey, out var pending))
                    {
                        Merge(pending, point);
                    }
                    else
                    {
                        var copy = Assign(new BelemetryMetricPoint { Attributes = point.Attributes.Clone() }, point);
                        series.Points[pointKey] = copy;
                        merged.Points.Add(copy);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Takes what is pending, with the mark of its oldest collection; null when nothing is. The next interval starts at
    /// <paramref name="nowUnixNano"/> either way.
    /// </summary>
    public (List<BelemetryMetric> Metrics, BelemetryConsentMark Mark)? Take(long nowUnixNano)
    {
        lock (_lock)
        {
            _lastSent = nowUnixNano;
            return _metrics.Count == 0 ? null : (TakeAll(), _mark);
        }
    }

    /// <summary>
    /// Takes what is pending when a feature of the consent it was collected under has been revoked since: it goes no
    /// further, as a batch withdrawn after it left the queue. Null when nothing is pending or it still stands.
    /// </summary>
    public List<BelemetryMetric>? TakeWithdrawn()
    {
        lock (_lock)
        {
            return _metrics.Count == 0 || _mark.IsWithdrawn is false ? null : TakeAll();
        }
    }

    private List<BelemetryMetric> TakeAll()
    {
        var metrics = _metrics;
        _metrics = [];
        _series.Clear();
        return metrics;
    }

    /// <summary>
    /// Folds a newer collection's point of the same series into <paramref name="pending"/>. Written for every type at
    /// once: a sum has no histogram fields and a gauge no deltas, so what does not apply to one adds or copies zeros.
    /// </summary>
    private static void Merge(BelemetryMetricPoint pending, BelemetryMetricPoint next)
    {
        // A histogram with other bounds (a processor's) cannot add its older bucket counts to these: it starts over.
        if (pending.DeltaBucketCounts.Length != next.DeltaBucketCounts.Length)
        {
            Assign(pending, next);
            return;
        }

        pending.StartTimeUnixNano = next.StartTimeUnixNano;
        pending.TimeUnixNano = next.TimeUnixNano;
        pending.IsInteger = next.IsInteger;
        pending.Value = next.Value;
        pending.LongValue = next.LongValue;
        pending.Count = next.Count;
        pending.Sum = next.Sum;
        pending.Min = next.Min;
        pending.Max = next.Max;
        pending.BucketCounts = next.BucketCounts;
        pending.ExplicitBounds = next.ExplicitBounds;

        // DeltaStartTimeUnixNano stays the oldest collection's: the deltas cover every collection since.
        if (next.DeltaCount > 0)
        {
            pending.DeltaMin = pending.DeltaCount > 0 ? Math.Min(pending.DeltaMin, next.DeltaMin) : next.DeltaMin;
            pending.DeltaMax = pending.DeltaCount > 0 ? Math.Max(pending.DeltaMax, next.DeltaMax) : next.DeltaMax;
        }
        pending.DeltaCount += next.DeltaCount;
        pending.DeltaSum += next.DeltaSum;
        pending.DeltaValue += next.DeltaValue;
        pending.DeltaLongValue += next.DeltaLongValue;
        for (var i = 0; i < pending.DeltaBucketCounts.Length; i++) pending.DeltaBucketCounts[i] += next.DeltaBucketCounts[i];
        pending.HasDeltaUpdate |= next.HasDeltaUpdate;
    }

    /// <summary>Copies every value of <paramref name="source"/> but its attributes; the delta buckets into an array of its own, which merging adds to.</summary>
    private static BelemetryMetricPoint Assign(BelemetryMetricPoint target, BelemetryMetricPoint source)
    {
        target.StartTimeUnixNano = source.StartTimeUnixNano;
        target.DeltaStartTimeUnixNano = source.DeltaStartTimeUnixNano;
        target.TimeUnixNano = source.TimeUnixNano;
        target.IsInteger = source.IsInteger;
        target.HasDeltaUpdate = source.HasDeltaUpdate;
        target.Value = source.Value;
        target.LongValue = source.LongValue;
        target.DeltaValue = source.DeltaValue;
        target.DeltaLongValue = source.DeltaLongValue;
        target.Count = source.Count;
        target.Sum = source.Sum;
        target.Min = source.Min;
        target.Max = source.Max;
        target.BucketCounts = source.BucketCounts;
        target.DeltaCount = source.DeltaCount;
        target.DeltaSum = source.DeltaSum;
        target.DeltaMin = source.DeltaMin;
        target.DeltaMax = source.DeltaMax;
        target.DeltaBucketCounts = (long[])source.DeltaBucketCounts.Clone();
        target.ExplicitBounds = source.ExplicitBounds;
        return target;
    }

    private static string MetricKey(BelemetryMetric metric) =>
        string.Join('\u0001', metric.Scope.Name, metric.Scope.Version, metric.Name, ((int)metric.Type).ToString(CultureInfo.InvariantCulture));

    /// <summary>The attribute set in key order, as the aggregator tells its points apart.</summary>
    private static string PointKey(BelemetryAttributes attributes)
    {
        if (attributes.Count == 0) return string.Empty;

        var pairs = attributes.ToArray();
        if (pairs.Length > 1) Array.Sort(pairs, static (a, b) => string.CompareOrdinal(a.Key, b.Key));

        var builder = new StringBuilder();
        foreach (var (key, value) in pairs) builder.Append(key).Append('\u0001').Append(BelemetryAttributes.ToInvariantString(value)).Append('\u0002');
        return builder.ToString();
    }

    /// <summary>
    /// Tells apart what one collection holds twice under one key - two meters of one name, or two attribute sets privacy
    /// or a processor made equal - by its order, so each stays a series of its own, as it is sent without merging.
    /// </summary>
    private static string Occurrence(string key, ref Dictionary<string, int>? seen)
    {
        seen ??= new(StringComparer.Ordinal);
        ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(seen, key, out _);
        var index = count++;
        return index == 0 ? key : key + "\u0003" + index.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A metric's pending points, by series key.</summary>
    private sealed class Series(BelemetryMetric metric)
    {
        public BelemetryMetric Metric { get; } = metric;

        public Dictionary<string, BelemetryMetricPoint> Points { get; } = new(StringComparer.Ordinal);
    }
}
