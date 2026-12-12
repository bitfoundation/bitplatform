using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
[DoNotParallelize]
public sealed class BlobMetricsTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RepairAndRetentionMeasurementsCountCommittedWorkWithoutIdentityTags(bool missing)
    {
        var root = Directory.CreateTempSubdirectory("bsync-metrics-").FullName;
        var values = new ConcurrentQueue<(string Name, double Value, KeyValuePair<string, object?>[] Tags)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meter) =>
        {
            if (instrument.Meter.Name == BsyncDiagnostics.SourceName) meter.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((i, v, t, _) => values.Enqueue((i.Name, v, t.ToArray())));
        listener.SetMeasurementEventCallback<double>((i, v, t, _) => values.Enqueue((i.Name, v, t.ToArray())));
        listener.Start();
        try
        {
            await using var store = new BsyncInMemoryOrchestrationStore();
            var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(root), store, new BsyncFileBlobCacheLock(root + "/locks"), 1000, 1000);
            using var http = new HttpClient(new Download()) { BaseAddress = new("https://private-authority.test/") };
            var transfers = new BsyncBlobTransferManager(store, cache, new(http));
            var packages = new BsyncOfflinePackageManager(store, cache, transfers, new BsyncFileBlobCacheLock(root + "/locks"), (_, _) => Task.FromResult(true));
            var blob = await cache.ImportAsync(new MemoryStream([1, 2, 3, 4]));
            await packages.StageAsync(new(1, "private-package", "one", null, [new("private-item", blob.Sha256, 4, true, [])]));
            await packages.PrepareAsync("private-package", TimeSpan.FromSeconds(10));
            for (var i = 0; i < 2; i++)
            {
                var path = Path.Combine(root, "objects", blob.Sha256[..2], blob.Sha256);
                if (missing) File.Delete(path);
                else await File.WriteAllBytesAsync(path, [9, 9, 9, 9]);
                await packages.PrepareAsync("private-package", TimeSpan.FromSeconds(10));
                await packages.PrepareAsync("private-package", TimeSpan.FromSeconds(10));
            }
            var repairs = values.Where(v => v.Name == "bsync.blob.repairs").ToArray();
            foreach (var state in missing ? new[] { "Needed", "Downloading", "Completed" } : new[] { "Needed", "Downloading", "Promoting", "Completed" })
                Assert.AreEqual(2, repairs.Where(v => v.Tags.Any(t => t.Key == "bsync.state" && Equals(t.Value, state))).Sum(v => v.Value));
            Assert.AreEqual(8, values.Where(v => v.Name == "bsync.blob.repaired_bytes").Sum(v => v.Value));
            Assert.AreEqual(2, values.Count(v => v.Name == "bsync.blob.repair_attempt_duration"));
            await cache.MaintainOwnersAsync(new UnknownOwner(), TimeSpan.FromSeconds(5));
            Assert.AreEqual(4, Assert.ContainsSingle(v => v.Name == "bsync.cache.protected_page_bytes", values).Value);

            var generation = new string('0', 32);
            await store.TryWriteAsync([new("encrypted-chunk/v2/" + generation + "/" + new string('a', 64), null, "42"),
                new("encrypted-protected/v2/" + generation, null, blob.Sha256)]);
            var chunks = new BsyncChunkedEncryptedBlobCache(new BsyncBlobCacheChunkStore(new BsyncFileBlobCache(root + "/chunks")), store,
                new BsyncFileBlobCacheLock(root + "/operations"), new BsyncFileAccountResourceLock(root + "/lifetimes"),
                new LockedKeys(), new(new("private", "authority", "account"), "key", 1), new BsyncPlatformBlobEncryption());
            Assert.AreEqual(42, (await chunks.ObserveStoragePageAsync()).QuarantinedBytes);
            Assert.AreEqual(42, Assert.ContainsSingle(v => v.Name == "bsync.blob.quarantined_page_bytes", values).Value);
            await store.TryWriteAsync([new("repair/v1/private-job", null, """{"SchemaVersion":1,"State":0,"ErrorCode":"private-error"}""")]);
            using (var metrics = new BsyncOfflineMetrics(store))
            {
                var report = await metrics.RefreshAsync();
                Assert.IsFalse(report.Truncated); Assert.AreEqual(0, report.UnsupportedRecords);
                Assert.AreEqual(42, report.Counts["blob.quarantined_reserved_bytes"]);
                Assert.AreEqual(1, report.Counts["repair.Needed"]);
                listener.RecordObservableInstruments();
                Assert.AreEqual(42, values.Last(v => v.Name == "bsync.blob.quarantined_reserved_bytes").Value);
                Assert.AreEqual(1, values.Last(v => v.Name == "bsync.blob.repair_queued").Value);
            }
            listener.RecordObservableInstruments();
            Assert.AreEqual(0, values.Last(v => v.Name == "bsync.blob.quarantined_reserved_bytes").Value);
            AssertEx.All(values.Where(v => v.Name.StartsWith("bsync.blob.", StringComparison.Ordinal) || v.Name == "bsync.cache.protected_page_bytes"), v =>
                AssertEx.All(v.Tags, t => Assert.Contains(t.Key, new[] { "bsync.state", "bsync.error", "bsync.dry_run", "bsync.direction", "bsync.result" })));
            Assert.DoesNotContain(t => t.Value?.ToString()?.Contains("private", StringComparison.Ordinal) == true || Equals(t.Value, blob.Sha256), values.SelectMany(v => v.Tags));
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class Download : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3, 4]) });
    }
    private sealed class UnknownOwner : IBsyncBlobOwnerResolver
    {
        public ValueTask<BsyncBlobOwnerResolution> ResolveAsync(string sha256, string owner, CancellationToken cancellationToken = default) => ValueTask.FromResult(BsyncBlobOwnerResolution.Unknown);
    }
    private sealed class LockedKeys : IBsyncLocalKeyProvider
    {
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Observations must not acquire keys.");
    }
}
