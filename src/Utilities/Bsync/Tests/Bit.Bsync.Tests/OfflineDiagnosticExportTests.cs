using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class OfflineDiagnosticExportTests
{
    [TestMethod]
    public async Task ExportAllowlistsCountsAndNeverCopiesIdentifiersPayloadsOrUnknownStates()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        await store.TryWriteAsync([
            new("transfers/private-endpoint/private-hash", null, """{"SchemaVersion":1,"State":3,"ErrorCode":"Bearer secret","Sha256":"private"}"""),
            new("cache/private-hash", null, """{"SchemaVersion":1,"Bytes":42,"Owners":["private-owner"]}"""),
            new("workflow/private-action", null, """{"SchemaVersion":1,"State":"running","Steps":["private-business-data"]}"""),
            new("workflow/private-malformed", null, """{"SchemaVersion":1,"State":"secret"}"""),
            new("background/private-account", null, """{"SchemaVersion":99,"LastOutcome":0,"Pending":true,"secret":"secret"}"""),
            new("custom/private", null, "secret"),
        ]);
        var report = await BsyncOfflineDiagnosticExport.CaptureAsync(store);
        Assert.AreEqual(6, report.RecordsScanned); Assert.IsFalse(report.Truncated); Assert.AreEqual(2, report.UnsupportedRecords);
        Assert.AreEqual(1, report.Counts["transfer.WaitingForCredentials"]);
        Assert.AreEqual(42, report.Counts["cache.pinned_reserved_bytes"]);
        Assert.AreEqual(1, report.Counts["workflow.running"]);
        var json = await BsyncOfflineDiagnosticExport.ExportJsonAsync(store);
        Assert.DoesNotContain("private", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bearer", json, StringComparison.OrdinalIgnoreCase);
        using var parsed = JsonDocument.Parse(json);
        Assert.AreEqual(1, parsed.RootElement.GetProperty("FormatVersion").GetInt32());
    }

    [TestMethod(DisplayName = "Read models of both formats are counted: v1 under read-model/, reader-owned v2 under read-model-v2/")]
    public async Task ReadModelsOfBothFormatsAreCounted()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        await store.TryWriteAsync([
            new("read-model/hash-a/state", null, """{"FormatVersion":1,"Active":{"Generation":"g1"},"BuildingGeneration":null}"""),
            new("read-model-v2/account/hash-b/state", null, """{"FormatVersion":2,"Active":null,"BuildingGeneration":"g2"}"""),
            new("read-model-v2/account/hash-c/state", null, """{"FormatVersion":1,"Active":null,"BuildingGeneration":null}"""),
        ]);

        var report = await BsyncOfflineDiagnosticExport.CaptureAsync(store);

        Assert.AreEqual(2, report.Counts["read-model.models"]);
        Assert.AreEqual(1, report.Counts["read-model.active"]);
        Assert.AreEqual(1, report.Counts["read-model.building"]);
        Assert.AreEqual(1, report.UnsupportedRecords); // a v1 state under the v2 prefix is not one the reader-owned model wrote
    }

    [TestMethod]
    public async Task BoundsExplicitlyLabelPartialCountsAndMalformedPayloadsAreContentFree()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        await store.TryWriteAsync([new("cache/a", null, "not json secret"), new("cache/b", null, "{\"SchemaVersion\":1}")]);
        var partial = await BsyncOfflineDiagnosticExport.CaptureAsync(store, 1);
        Assert.IsTrue(partial.Truncated); Assert.AreEqual(1, partial.RecordsScanned); Assert.AreEqual(1, partial.UnsupportedRecords);
        var full = await BsyncOfflineDiagnosticExport.CaptureAsync(store, 2);
        Assert.IsFalse(full.Truncated); Assert.AreEqual(2, full.UnsupportedRecords); Assert.IsEmpty(full.Counts);
    }
}
