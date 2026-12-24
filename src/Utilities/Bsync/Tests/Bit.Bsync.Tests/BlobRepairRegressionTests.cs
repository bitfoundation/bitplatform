using System.Net;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class BlobRepairRegressionTests
{
    [TestMethod]
    [DataRow("missing")]
    [DataRow("truncated")]
    [DataRow("same-length")]
    public async Task PreparationRepairsCompletedContentAndPreservesPins(string damage)
    {
        var root = Path.Combine(Path.GetTempPath(), "bsync-repair-" + Guid.NewGuid().ToString("N"));
        try
        {
            byte[] bytes = [1, 2, 3, 4];
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            var store = new BsyncInMemoryOrchestrationStore();
            var locks = new BsyncFileBlobCacheLock(Path.Combine(root, "locks"));
            var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(root), store, locks, 1024, 1024);
            var handler = new ContentHandler(bytes);
            using var http = new HttpClient(handler) { BaseAddress = new("https://repair.test/") };
            var transfers = new BsyncBlobTransferManager(store, cache, new(http));
            var packages = new BsyncOfflinePackageManager(store, cache, transfers, locks, (_, _) => Task.FromResult(true));
            await cache.ImportAsync(new MemoryStream(bytes));
            await packages.StageAsync(new(1, "manual", "one", null, [new("page", hash, bytes.Length, true, [])]));
            Assert.AreEqual(BsyncOfflinePackageReadiness.ReadyFreshnessUnknown, (await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10))).Readiness);
            Assert.AreEqual(BsyncBlobTransferState.Complete, (await transfers.GetAsync(hash, BsyncBlobTransferDirection.Download))!.State);
            var owners = (await cache.GetEntryAsync(hash)).Owners;
            var path = Path.Combine(root, "objects", hash[..2], hash);
            if (damage == "missing") File.Delete(path);
            else await File.WriteAllBytesAsync(path, damage == "truncated" ? [9] : [9, 9, 9, 9]);
            // Reconstruct managers: repair must follow durable work, not an in-memory notification.
            transfers = new(store, cache, new(http));
            packages = new(store, cache, transfers, locks, (_, _) => Task.FromResult(true));
            var status = await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10));
            Assert.AreEqual(BsyncOfflinePackageReadiness.ReadyFreshnessUnknown, status.Readiness);
            Assert.AreEqual(1, handler.Requests);
            Assert.AreSequenceEqual(bytes, await File.ReadAllBytesAsync(path));
            Assert.AreSequenceEqual(owners.Order(), (await cache.GetEntryAsync(hash)).Owners.Order());
            Assert.AreEqual(BsyncBlobTransferState.Complete, (await transfers.GetAsync(hash, BsyncBlobTransferDirection.Download))!.State);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private sealed class ContentHandler(byte[] bytes) : HttpMessageHandler
    {
        public int Requests { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }
    }
}
