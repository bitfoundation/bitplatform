using System.Diagnostics.Metrics;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
[DoNotParallelize]
public sealed class OfflineMetricsTests
{
    [TestMethod]
    public async Task QuarantineSnapshotMarksTruncationAndInvalidInventoryWithoutExposingPayloads()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var generation = new string('0', 32);
        var prefix = "encrypted-chunk/v2/" + generation + "/";
        await store.TryWriteAsync([
            new(prefix + new string('a', 64), null, "42"),
            new(prefix + new string('b', 64), null, "private-malformed-size"),
            new("encrypted-protected/v2/" + generation, null, "private-content-hash"),
            new("repair/v1/private-job", null, """{"SchemaVersion":1,"State":999,"ErrorCode":"private-error"}""")]);
        using var metrics = new BsyncOfflineMetrics(store);
        var partial = await metrics.RefreshAsync(1);
        Assert.IsTrue(partial.Truncated); Assert.AreEqual(42, partial.Counts["blob.quarantined_reserved_bytes"]);
        var full = await metrics.RefreshAsync(10);
        Assert.IsFalse(full.Truncated); Assert.AreEqual(2, full.UnsupportedRecords);
        Assert.AreEqual(42, full.Counts["blob.chunk_reserved_bytes"]);
        var exported = await BsyncOfflineDiagnosticExport.ExportJsonAsync(store);
        Assert.DoesNotContain("private", exported, StringComparison.Ordinal);
        Assert.DoesNotContain(generation, exported, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task BoundedSnapshotsExposeAgeAndUnknownsWithoutIdentifiersAndUnregisterOnClose()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var created = JsonSerializer.Serialize(DateTimeOffset.UtcNow.AddMinutes(-10));
        await store.TryWriteAsync([
            new("transfers/private-one", null, "{\"SchemaVersion\":1,\"State\":0,\"Size\":100,\"CreatedUtc\":" + created + "}"),
            new("transfers/private-two", null, """{"SchemaVersion":1,"State":5,"Size":20}"""),
        ]);
        using var listener = new MeterListener();
        var observations = new Dictionary<string, long>();
        listener.InstrumentPublished = (instrument, observer) =>
        {
            if (instrument.Meter.Name == "Bsync" && instrument.Name.StartsWith("bsync.transfer.", StringComparison.Ordinal)) observer.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            Assert.IsEmpty(tags.ToArray());
            observations[instrument.Name] = value;
        });
        listener.Start();
        var metrics = new BsyncOfflineMetrics(store);
        try
        {
            var report = await metrics.RefreshAsync(1);
            Assert.IsTrue(report.Truncated);
            listener.RecordObservableInstruments();
            Assert.AreEqual(1, observations["bsync.transfer.backlog"]);
            report = await metrics.RefreshAsync(10);
            Assert.IsFalse(report.Truncated);
            Assert.AreEqual(1, report.Counts["transfer.unknown_age"]);
            // Reports are caller-owned: mutating the returned dictionary cannot change the metrics snapshot.
            ((Dictionary<string, long>)report.Counts)["transfer.pending"] = 999;
            listener.RecordObservableInstruments();
            Assert.AreEqual(2, observations["bsync.transfer.backlog"]);
            Assert.AreEqual(120, observations["bsync.transfer.pending_expected_bytes"]);
            Assert.IsTrue(observations["bsync.transfer.oldest_known_age"] >= 600);
            Assert.AreEqual(1, observations["bsync.transfer.unknown_age"]);
        }
        finally { metrics.Dispose(); }
        listener.RecordObservableInstruments();
        Assert.AreEqual(0, observations["bsync.transfer.backlog"]);
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => metrics.RefreshAsync());
    }
}
