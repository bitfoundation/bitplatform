using System.Diagnostics;
using Bit.Bsync.Tests.Http;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Bit.Bsync.Tests;

/// <summary>A thread-safe exporter keeping this test's spans: the provider sees spans of tests running in parallel too.</summary>
internal sealed class SpanSink(string name) : BaseExporter<Activity>
{
    public System.Collections.Concurrent.ConcurrentQueue<Activity> Exported { get; } = new();

    public override ExportResult Export(in Batch<Activity> batch)
    {
        foreach (var activity in batch)
        {
            if (Equals(activity.GetTagItem(BsyncDiagnostics.NameTag), name))
            {
                Exported.Enqueue(activity);
            }
        }

        return ExportResult.Success;
    }
}
