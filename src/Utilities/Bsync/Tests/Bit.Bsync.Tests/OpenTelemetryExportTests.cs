using Bit.Bsync.Tests.Http;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Bit.Bsync.Tests;

/// <summary>Phase 10: the documented OpenTelemetry wiring exports Bsync's spans and metrics through the SDK.</summary>
[TestClass]
public sealed class OpenTelemetryExportTests
{
    [TestMethod(DisplayName = "The OpenTelemetry SDK exports Bsync spans, client metrics and server metrics as documented")]
    public async Task SdkExports()
    {
        var name = $"otel-{Guid.NewGuid():N}";
        var spans = new SpanSink(name);
        var metrics = new List<Metric>();
        using var tracing = Sdk.CreateTracerProviderBuilder()
            .AddSource(BsyncDiagnostics.SourceName)
            .SetSampler(new AlwaysOnSampler())
            .AddProcessor(new SimpleActivityExportProcessor(spans))
            .Build();
        using var meters = Sdk.CreateMeterProviderBuilder()
            .AddMeter(BsyncDiagnostics.SourceName, BsyncEndpoints.MeterName)
            .AddInMemoryExporter(metrics)
            .Build();

        await using var host = await SyncTestHost.StartAsync(new RefAuthority(InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance)));
        var engine = new BsyncEngine<Note>(
            new BsyncInMemoryLocalStore<Note>(NoteJson.Clone),
            host.Transport(),
            new BsyncHybridLogicalClock("otel"),
            NoteJson.Clone,
            options: new BsyncOptions<Note> { DiagnosticsName = name });
        await engine.WriteAsync(new Note { Id = "n1" });
        await engine.SyncAsync();

        tracing.ForceFlush();
        meters.ForceFlush();

        var sync = Assert.ContainsSingle(s => s.OperationName == "bsync.sync", spans.Exported);
        Assert.AreEqual(1, sync.GetTagItem("bsync.pushed"));
        var names = metrics.Select(m => m.Name).ToHashSet();
        Assert.Contains("bsync.push.operations", names);
        Assert.Contains("bsync.run.duration", names);
        Assert.Contains("bsync.queue.depth", names);
        Assert.Contains("bsync.server.requests", names);
        Assert.Contains("bsync.server.push.operations", names);
    }
}
