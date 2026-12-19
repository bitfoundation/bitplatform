using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class BlobRepairTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bsync-recovery-").FullName;
    private readonly BsyncInMemoryOrchestrationStore _store = new();
    private static readonly byte[] Content = [1, 2, 3, 4];
    private static readonly string Hash = Convert.ToHexStringLower(SHA256.HashData(Content));
    private string ObjectPath => Path.Combine(_root, "objects", Hash[..2], Hash);
    public void Dispose() => Directory.Delete(_root, true);
    private BsyncManagedBlobCache Cache(long capacity = 1024, IBsyncOrchestrationStore? store = null) =>
        new(new BsyncFileBlobCache(_root), store ?? _store, new BsyncFileBlobCacheLock(_root + "/locks"), capacity, capacity);
    private static BsyncOfflinePackageManifest Manifest(string revision, string hash) => new(1, "manual", revision, null, [new("page", hash, 4, true, [])]);
    private (BsyncBlobTransferManager Transfers, BsyncOfflinePackageManager Packages) Managers(BsyncManagedBlobCache cache, HttpClient http, IBsyncOrchestrationStore? store = null)
    {
        var transfers = new BsyncBlobTransferManager(store ?? _store, cache, new(http));
        return (transfers, new(store ?? _store, cache, transfers, new BsyncFileBlobCacheLock(_root + "/locks"), (_, _) => Task.FromResult(true)));
    }
    private async Task Damage(BsyncManagedBlobCache cache, BsyncOfflinePackageManager packages)
    {
        await cache.ImportAsync(new MemoryStream(Content));
        await packages.StageAsync(Manifest("one", Hash));
        await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10));
        await File.WriteAllBytesAsync(ObjectPath, [9, 9, 9, 9]);
    }

    [TestMethod]
    public async Task AuthorizationRecheckRetainsReplacementStagingAndOldGeneration()
    {
        var cache = Cache(); var allowed = false;
        var handler = new Handler(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Content) });
        using var http = new HttpClient(handler) { BaseAddress = new("https://repair.test/") };
        var transfers = new BsyncBlobTransferManager(_store, cache, new(http), new() { AuthorizePromotionAsync = (_, _, _) => ValueTask.FromResult(allowed) });
        var packages = new BsyncOfflinePackageManager(_store, cache, transfers, new BsyncFileBlobCacheLock(_root + "/locks"), (_, _) => Task.FromResult(true));
        await Damage(cache, packages);
        await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10));
        Assert.AreSequenceEqual(new byte[] { 9, 9, 9, 9 }, await File.ReadAllBytesAsync(ObjectPath));
        Assert.AreEqual(4, await cache.PartialLengthAsync(Hash));
        Assert.AreEqual("authorization-required", (await transfers.GetRepairAsync(Hash))!.ErrorCode);
        allowed = true;
        await transfers.SetStateAsync(Hash, BsyncBlobTransferDirection.Download, BsyncBlobTransferState.Queued);
        await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10));
        Assert.AreEqual(1, handler.Requests);
        Assert.AreSequenceEqual(Content, await File.ReadAllBytesAsync(ObjectPath));
    }

    [TestMethod]
    public async Task PhysicalInventoryCountsRetiredReaderBytesUntilExclusiveReclamation()
    {
        var backing = new BsyncFileBlobCache(_root);
        await backing.ImportAsync(new MemoryStream(Content));
        var reader = (await backing.OpenReadAsync(Hash))!;
        await backing.ImportAsync(new MemoryStream(Content));
        Assert.AreEqual(8, await backing.GetStoredBytesAsync());
        Assert.AreEqual(0, await backing.CollectRetiredAsync());
        await reader.DisposeAsync();
        Assert.AreEqual(4, await backing.CollectRetiredAsync());
        Assert.AreEqual(4, await backing.GetStoredBytesAsync());
    }

    [TestMethod]
    public async Task RetiredCollectionAdvancesPastUnknownAndLiveFilesAcrossRestarts()
    {
        var cache = new BsyncFileBlobCache(_root);
        var retired = Path.Combine(_root, "retired");
        var first = new string('0', 64) + "-" + new string('0', 32) + ".old";
        var last = new string('1', 64) + "-" + new string('1', 32) + ".old";
        await File.WriteAllBytesAsync(Path.Combine(retired, "!unknown"), [1]);
        await File.WriteAllBytesAsync(Path.Combine(retired, first), [2, 3]);
        await File.WriteAllBytesAsync(Path.Combine(retired, last), [4, 5, 6]);
        await using (var reader = new FileStream(Path.Combine(retired, first), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            var page = await cache.CollectRetiredPageAsync(limit: 2);
            Assert.AreEqual(2, page.ExaminedFiles); Assert.AreEqual(0, page.RemovedBytes); Assert.AreEqual(first, page.Continuation);
            var next = await new BsyncFileBlobCache(_root).CollectRetiredPageAsync(page.Continuation, 2);
            Assert.AreEqual(1, next.ExaminedFiles); Assert.AreEqual(3, next.RemovedBytes); Assert.IsNull(next.Continuation);
            await File.WriteAllBytesAsync(Path.Combine(retired, last), [4, 5, 6]);
            Assert.AreEqual(0, await cache.CollectRetiredAsync(2));
            Assert.AreEqual(3, await cache.CollectRetiredAsync(2));
            Assert.AreEqual(3, await cache.GetStoredBytesAsync());
        }
        Assert.AreEqual(2, await cache.CollectRetiredAsync(2));
        Assert.AreEqual(1, await cache.GetStoredBytesAsync());
        using var canceled = new CancellationTokenSource(); canceled.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => cache.CollectRetiredPageAsync(cancellationToken: canceled.Token));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => cache.CollectRetiredPageAsync("../outside"));
    }

    [TestMethod(DisplayName = "Corrupt content is repaired through a custom transport: verified replacement, then promotion")]
    public async Task CustomTransportRepairsCorruptContent()
    {
        var cache = Cache();
        var transport = new Bit.Bsync.Tests.TestSupport.InMemoryBlobTransport();
        transport.Server[Hash] = Content;
        var transfers = new BsyncBlobTransferManager(_store, cache, transport);
        var packages = new BsyncOfflinePackageManager(_store, cache, transfers, new BsyncFileBlobCacheLock(_root + "/locks"), (_, _) => Task.FromResult(true));
        await Damage(cache, packages);
        await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10));
        Assert.AreSequenceEqual(Content, await File.ReadAllBytesAsync(ObjectPath));
        var repair = (await transfers.GetRepairAsync(Hash))!;
        Assert.AreEqual(BsyncBlobRepairState.Completed, repair.State);
        Assert.AreEqual("memory://blobs/", repair.SourceAuthority);
        Assert.AreSequenceEqual(new long[] { 0 }, transport.DownloadOffsets.ToArray());
    }

    [TestMethod]
    public async Task ActiveRevisionRepairsEvenWhenCandidateIsUnavailable()
    {
        var cache = Cache();
        using var http = new HttpClient(new Handler(r => r.RequestUri!.AbsolutePath.EndsWith(Hash, StringComparison.Ordinal)
            ? new(HttpStatusCode.OK) { Content = new ByteArrayContent(Content) } : new(HttpStatusCode.NotFound)))
        { BaseAddress = new("https://repair.test/") };
        var (transfers, packages) = Managers(cache, http);
        await Damage(cache, packages);
        await packages.StageAsync(Manifest("two", new string('a', 64)));
        var status = await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10));
        Assert.AreEqual("one", status.ActiveRevision);
        Assert.AreEqual(BsyncOfflinePackageReadiness.ReadyKnownOutdated, status.Readiness);
        Assert.AreEqual(BsyncBlobRepairState.Completed, (await transfers.GetRepairAsync(Hash))!.State);
        Assert.IsFalse((await packages.GetPreparationAsync("manual"))!.RequiredContentComplete);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CapacityAndBadSourcePreserveOldBytesAndDoNotRetryForever(bool capacity)
    {
        var cache = Cache(capacity ? 7 : 1024);
        var handler = new Handler(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(capacity ? Content : [8, 8, 8, 8]) });
        using var http = new HttpClient(handler) { BaseAddress = new("https://repair.test/") };
        var (transfers, packages) = Managers(cache, http);
        await Damage(cache, packages);
        Assert.AreEqual(BsyncOfflinePackageReadiness.Incomplete, (await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10))).Readiness);
        Assert.AreSequenceEqual(new byte[] { 9, 9, 9, 9 }, await File.ReadAllBytesAsync(ObjectPath));
        var job = (await transfers.GetAsync(Hash, BsyncBlobTransferDirection.Download))!;
        Assert.AreEqual(capacity ? "capacity-required" : "hash-or-length-mismatch", job.ErrorCode);
        Assert.AreEqual(capacity ? BsyncBlobRepairState.Deferred : BsyncBlobRepairState.RecoveryRequired, (await transfers.GetRepairAsync(Hash))!.State);
        await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10));
        Assert.AreEqual(1, handler.Requests);
    }

    [TestMethod]
    public async Task OldReaderSurvivesReplacementAndConcurrentImportWaitsForRepair()
    {
        var cache = Cache();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var http = new HttpClient(new AsyncHandler(async (_, ct) =>
        {
            entered.SetResult(); await release.Task.WaitAsync(ct);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(Content) };
        }))
        { BaseAddress = new("https://repair.test/") };
        var (_, packages) = Managers(cache, http);
        await Damage(cache, packages);
        await using var reader = await cache.OpenReadAsync(Hash);
        var repair = packages.PrepareAsync("manual", TimeSpan.FromSeconds(10));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var import = cache.ImportAsync(new MemoryStream(Content));
        Assert.IsFalse(import.IsCompleted);
        release.SetResult();
        await Task.WhenAll(repair, import).WaitAsync(TimeSpan.FromSeconds(10));
        byte[] old = new byte[4]; await reader!.ReadExactlyAsync(old);
        Assert.AreSequenceEqual(new byte[] { 9, 9, 9, 9 }, old);
        Assert.AreSequenceEqual(Content, await File.ReadAllBytesAsync(ObjectPath));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task PreparationDeadlineCoversAuthorizationAndRetainsActiveRevision(bool cooperative)
    {
        var time = new FakeTimeProvider(); var expire = false;
        var cache = Cache();
        using var http = new HttpClient(new Handler(_ => throw new Exception("Unexpected network"))) { BaseAddress = new("https://repair.test/") };
        var transfers = new BsyncBlobTransferManager(_store, cache, new(http));
        var packages = new BsyncOfflinePackageManager(_store, cache, transfers, new BsyncFileBlobCacheLock(_root + "/locks"), (_, ct) =>
        {
            if (expire) time.Advance(TimeSpan.FromSeconds(2));
            if (cooperative) ct.ThrowIfCancellationRequested();
            return Task.FromResult(true);
        }, time);
        await cache.ImportAsync(new MemoryStream(Content));
        await packages.StageAsync(Manifest("one", Hash));
        Assert.IsTrue(await packages.TryActivateAsync("manual", "one"));
        await packages.StageAsync(Manifest("two", new string('a', 64)));
        expire = true;
        await Assert.ThrowsAsync<OperationCanceledException>(() => packages.PrepareAsync("manual", TimeSpan.FromSeconds(1)));
        expire = false;
        Assert.AreEqual("one", (await packages.GetStatusAsync("manual")).ActiveRevision);
    }

    [TestMethod]
    public async Task CancellationKeepsReplacementStagingAndRestartFinishesWithoutRedownload()
    {
        var cache = Cache();
        var handler = new Handler(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Content) });
        using var http = new HttpClient(handler) { BaseAddress = new("https://repair.test/") };
        using var stop = new CancellationTokenSource();
        var transport = new BsyncHttpBlobTransfer(http);
        var transfers = new BsyncBlobTransferManager(_store, cache, transport);
        var packages = new BsyncOfflinePackageManager(_store, cache, transfers, new BsyncFileBlobCacheLock(_root + "/locks"), (_, _) => Task.FromResult(true));
        await Damage(cache, packages);
        transport.Progress += progress => { if (!progress.Verified && progress.AvailableBytes == 4) stop.Cancel(); };
        await Assert.ThrowsAsync<OperationCanceledException>(() => packages.PrepareAsync("manual", TimeSpan.FromSeconds(10), stop.Token));
        Assert.AreSequenceEqual(new byte[] { 9, 9, 9, 9 }, await File.ReadAllBytesAsync(ObjectPath));
        Assert.AreEqual(4, await cache.PartialLengthAsync(Hash));
        Assert.IsNull(await packages.GetLastVerificationAsync("manual"));
        var restarted = Managers(cache, http);
        Assert.AreEqual(BsyncOfflinePackageReadiness.ReadyFreshnessUnknown, (await restarted.Packages.PrepareAsync("manual", TimeSpan.FromSeconds(10))).Readiness);
        Assert.AreEqual(1, handler.Requests);
        Assert.AreEqual(BsyncBlobRepairState.Completed, (await restarted.Transfers.GetRepairAsync(Hash))!.State);
    }

    [TestMethod]
    public async Task TerminalCleanupRecoversAfterDeleteBeforeUnpinAndPreservesOtherOwners()
    {
        var store = new FaultStore(_store);
        var cache = Cache(store: store);
        using var http = new HttpClient(new Handler(_ => throw new Exception("Unexpected network"))) { BaseAddress = new("https://repair.test/") };
        var (transfers, _) = Managers(cache, http, store);
        await cache.ImportPinnedAsync(new MemoryStream(Content), "pending/draft");
        // Kept offline, so the finished job still owns a pin for the cleanup journal to release (B4).
        await transfers.EnqueueAsync(Hash, 4, BsyncBlobTransferDirection.Download, keepOffline: true);
        await transfers.DrainAsync(TimeSpan.FromSeconds(10));
        store.FailAfterCleanupCommit = true;
        await Assert.ThrowsExactlyAsync<IOException>(() => transfers.ReleaseTerminalAsync(Hash, BsyncBlobTransferDirection.Download));
        Assert.IsNull(await transfers.GetAsync(Hash, BsyncBlobTransferDirection.Download));
        Assert.AreEqual(2, (await cache.GetEntryAsync(Hash)).Owners.Length);
        var restarted = Managers(cache, http, store).Transfers;
        Assert.AreEqual(1, await restarted.ReconcileReleasedAsync(1));
        Assert.AreSequenceEqual(["pending/draft"], (await cache.GetEntryAsync(Hash)).Owners);
        Assert.AreEqual(0, await restarted.ReconcileReleasedAsync());
        await restarted.EnqueueAsync(Hash, 4, BsyncBlobTransferDirection.Download);
        Assert.AreEqual(2, (await cache.GetEntryAsync(Hash)).Owners.Length);
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> action) : HttpMessageHandler
    {
        public int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        { Requests++; return Task.FromResult(action(request)); }
    }
    private sealed class AsyncHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> action) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => action(request, cancellationToken); }
    private sealed class FaultStore(IBsyncOrchestrationStore inner) : IBsyncOrchestrationStore
    {
        public bool FailAfterCleanupCommit;
        public Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default) => inner.ReadAsync(key, cancellationToken);
        public Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default) => inner.ReadPageAsync(prefix, afterKey, limit, cancellationToken);
        public async Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default)
        {
            var result = await inner.TryWriteAsync(mutations, fence, cancellationToken);
            if (result && FailAfterCleanupCommit && mutations.Any(m => m.Key.StartsWith("transfer-cleanup/", StringComparison.Ordinal) && m.Payload is not null))
            { FailAfterCleanupCommit = false; throw new IOException("Lost cleanup commit acknowledgement"); }
            return result;
        }
        public Task DeleteAllAsync(CancellationToken cancellationToken = default) => inner.DeleteAllAsync(cancellationToken);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
