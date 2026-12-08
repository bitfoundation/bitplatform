using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Plan item B4: a finished download no longer keeps its content pinned (so the cache can evict it) unless it was queued
/// to keep offline, and old finished jobs are pruned, so a long-running cache does not fill with pins and job records.
/// </summary>
[TestClass]
public sealed class TransferPinReleaseTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bsync-b4-").FullName;
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-11-25T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
    private readonly BsyncInMemoryOrchestrationStore _store;

    public TransferPinReleaseTests() => _store = new(_time); // leases are checked against the same clock

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private BsyncManagedBlobCache Cache() =>
        new(new BsyncFileBlobCache(Path.Combine(_root, "bytes")), _store, new BsyncFileBlobCacheLock(Path.Combine(_root, "locks")), 1 << 20, 1 << 20, _time);

    private sealed class Server(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
    }

    private BsyncBlobTransferManager Manager(BsyncManagedBlobCache cache, byte[] content, TimeSpan? retention = null) =>
        new(_store, cache, new BsyncHttpBlobTransfer(new HttpClient(new Server(content)) { BaseAddress = new Uri("https://example.test/") }),
            new BsyncBlobTransferManagerOptions { TimeProvider = _time, TerminalJobRetention = retention ?? TimeSpan.FromDays(7) });

    private static (byte[] Content, string Sha256) Content(int seed)
    {
        var bytes = new byte[2048];
        new Random(seed).NextBytes(bytes);
        return (bytes, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    [TestMethod(DisplayName = "B4: a finished download releases its pin, so the content becomes evictable")]
    public async Task FinishedDownloadIsUnpinned()
    {
        var (content, sha256) = Content(1);
        var cache = Cache();
        var manager = Manager(cache, content);

        await manager.EnqueueAsync(sha256, content.Length, BsyncBlobTransferDirection.Download);
        Assert.IsNotEmpty((await cache.GetEntryAsync(sha256)).Owners); // pinned while transferring
        var drained = await manager.DrainAsync(TimeSpan.FromSeconds(30));
        Assert.IsTrue(drained.Completed == 1, drained.ToString());

        var done = (await manager.GetAsync(sha256, BsyncBlobTransferDirection.Download))!;
        Assert.IsTrue(done.State == BsyncBlobTransferState.Complete, done.ToString());
        Assert.IsEmpty((await cache.GetEntryAsync(sha256)).Owners);
        Assert.AreEqual(content.Length, await cache.SizeAsync(sha256));
    }

    [TestMethod(DisplayName = "B4: a download queued to keep offline stays pinned after it finished")]
    public async Task KeepOfflineStaysPinned()
    {
        var (content, sha256) = Content(2);
        var cache = Cache();
        var manager = Manager(cache, content);

        await manager.EnqueueAsync(sha256, content.Length, BsyncBlobTransferDirection.Download, keepOffline: true);
        await manager.DrainAsync(TimeSpan.FromSeconds(30));

        Assert.ContainsSingle((await cache.GetEntryAsync(sha256)).Owners);
        Assert.IsTrue((await manager.GetAsync(sha256, BsyncBlobTransferDirection.Download))!.KeepOffline);
    }

    [TestMethod(DisplayName = "B4: pin reconciliation does not pin a finished download again")]
    public async Task ReconciliationKeepsFinishedDownloadsUnpinned()
    {
        var (content, sha256) = Content(3);
        var cache = Cache();
        var manager = Manager(cache, content);
        await manager.EnqueueAsync(sha256, content.Length, BsyncBlobTransferDirection.Download);
        await manager.DrainAsync(TimeSpan.FromSeconds(30));
        var accounts = new BsyncAccountComposition(new BsyncInMemoryOrchestrationStore(), new BsyncFileAccountResourceLock(Path.Combine(_root, "account")));
        await using var scope = await accounts.OpenMaintenanceAsync(new BsyncAccountScope("tests", "b4", "alice"));

        await manager.ReconcilePinsAsync(scope, new BsyncMaintenancePageRequest(null, 16, long.MaxValue, false));

        Assert.IsEmpty((await cache.GetEntryAsync(sha256)).Owners);
    }

    [TestMethod(DisplayName = "B4: finished jobs older than the retention are pruned by a drain; newer ones stay")]
    public async Task OldFinishedJobsArePruned()
    {
        var (old, oldSha) = Content(4);
        var (fresh, freshSha) = Content(5);
        var cache = Cache();
        await Manager(cache, old, TimeSpan.FromDays(1)).EnqueueAsync(oldSha, old.Length, BsyncBlobTransferDirection.Download);
        await Manager(cache, old, TimeSpan.FromDays(1)).DrainAsync(TimeSpan.FromSeconds(30));
        _time.Advance(TimeSpan.FromDays(2));
        var manager = Manager(cache, fresh, TimeSpan.FromDays(1));
        await manager.EnqueueAsync(freshSha, fresh.Length, BsyncBlobTransferDirection.Download);

        await manager.DrainAsync(TimeSpan.FromSeconds(30));

        Assert.IsNull(await manager.GetAsync(oldSha, BsyncBlobTransferDirection.Download));
        Assert.AreEqual(BsyncBlobTransferState.Complete, (await manager.GetAsync(freshSha, BsyncBlobTransferDirection.Download))!.State);
        Assert.AreEqual(old.Length, await cache.SizeAsync(oldSha)); // pruning a job never deletes content
    }
}
