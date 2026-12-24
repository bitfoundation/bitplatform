using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Bit.Bsync;

/// <summary>O1: measurements every durable authority records, on the <see cref="BsyncDiagnostics.SourceName"/> meter.</summary>
internal static class BsyncAuthorityMetrics
{
    private static readonly Histogram<double> LockWait = BsyncDiagnostics.Meter.CreateHistogram(
        "bsync.authority.push.lock_wait", "s",
        "Time a push spent taking its feed lock and loading the rows it needs, by database system (O1).",
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [0.001, 0.0025, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10] });

    private static readonly Histogram<long> VersionsBehind = BsyncDiagnostics.Meter.CreateHistogram<long>(
        "bsync.authority.pull.versions_behind", "{version}",
        "How many versions of its feed a caller still had to pull after a page: replication lag (O1). Zero for an up-to-date caller.");

    /// <summary>Records the lock-and-load time of one push.</summary>
    public static void RecordLockWait(string system, long startTimestamp)
    {
        if (LockWait.Enabled)
        {
            LockWait.Record(Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds, new KeyValuePair<string, object?>("db.system", system));
        }
    }

    /// <summary>Records how far a pull page left its caller behind the feed head.</summary>
    public static void RecordVersionsBehind(string system, long head, long position)
    {
        if (VersionsBehind.Enabled)
        {
            VersionsBehind.Record(Math.Max(0, head - position), new KeyValuePair<string, object?>("db.system", system));
        }
    }
}
