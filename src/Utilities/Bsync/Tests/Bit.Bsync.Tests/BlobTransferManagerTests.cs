using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class BlobTransferManagerTests
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "bsync-jobs-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _time = new();
    private readonly byte[] _bytes = Enumerable.Range(0, 4096).Select(i => (byte)i).ToArray();
    private string Hash => Convert.ToHexStringLower(SHA256.HashData(_bytes));
    [TestInitialize]
    public Task InitializeAsync() { Directory.CreateDirectory(_directory); return Task.CompletedTask; }
    [TestCleanup]
    public async Task DisposeAsync()
    {
        await BsyncSqliteStorePool.DeleteDatabaseAsync(Path.Combine(_directory, "jobs.db"));
        Directory.Delete(_directory, true);
    }
    private Task<BsyncSqliteOrchestrationStore> Store() => BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(_directory, "jobs.db"), new("test", "test", "alice"), timeProvider: _time);
    private BsyncFileBlobCache Cache() => new(Path.Combine(_directory, "cache"));
    private BsyncBlobTransferManager Manager(IBsyncOrchestrationStore store, HttpMessageHandler handler, string endpoint = "https://example.test/", int scanLimit = 1000) =>
        new(store, Cache(), new(new HttpClient(handler) { BaseAddress = new(endpoint) }, new() { ChunkSize = 1024 }),
            new() { TimeProvider = _time, ScanLimit = scanLimit, UploadConfirmationValidity = TimeSpan.Zero });

    [TestMethod]
    public async Task ReadyToPushRevalidatesHistoricalCompletionAndPreservesExplicitPause()
    {
        await using var store = await Store();
        await Cache().ImportAsync(new MemoryStream(_bytes));
        var starts = 0; var available = true;
        var manager = Manager(store, new Handler((_, _) =>
        {
            starts++;
            return Task.FromResult(available
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{{\"received\":{_bytes.Length},\"complete\":true}}") }
                : new HttpResponseMessage(HttpStatusCode.Unauthorized));
        }));
        BsyncBlobReference[] required = [new("file", Hash, _bytes.Length, "text/plain", "file.txt")];
        Assert.IsTrue(await manager.EnsureUploadsAsync(required, TimeSpan.FromSeconds(5)));
        Assert.AreEqual(1, starts);
        available = false;
        Assert.IsFalse(await manager.EnsureUploadsAsync(required, TimeSpan.FromSeconds(5)));
        Assert.AreEqual(2, starts);
        Assert.AreEqual(BsyncBlobTransferState.WaitingForCredentials, (await manager.GetAsync(Hash, BsyncBlobTransferDirection.Upload))!.State);
        available = true;
        Assert.IsTrue(await manager.ResumeCredentialWaitAsync(Hash, BsyncBlobTransferDirection.Upload));
        Assert.IsFalse(await manager.ResumeCredentialWaitAsync(Hash, BsyncBlobTransferDirection.Upload));
        Assert.IsTrue(await manager.EnsureUploadsAsync(required, TimeSpan.FromSeconds(5)));
        available = false;
        Assert.IsFalse(await manager.EnsureUploadsAsync(required, TimeSpan.FromSeconds(5)));
        await manager.SetStateAsync(Hash, BsyncBlobTransferDirection.Upload, BsyncBlobTransferState.Paused);
        available = true;
        Assert.IsFalse(await manager.ResumeCredentialWaitAsync(Hash, BsyncBlobTransferDirection.Upload));
        Assert.IsFalse(await manager.EnsureUploadsAsync(required, TimeSpan.FromSeconds(5)));
        Assert.AreEqual(4, starts);
    }

    [TestMethod]
    public async Task DownloadTicketsRefreshExpiredUrlsWithoutForwardingCredentialsAndResumeFromDisk()
    {
        var tickets = 0; var downloads = 0;
        using var application = new HttpClient(new Handler((request, _) =>
        {
            Assert.AreEqual("secret", request.Headers.GetValues("X-App-Credential").Single());
            Assert.EndsWith("/download", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent($"{{\"schema\":1,\"downloadUrl\":\"https://bucket.test/content?ticket={++tickets}\"}}") });
        }))
        { BaseAddress = new("https://application.test/") };
        application.DefaultRequestHeaders.Add("X-App-Credential", "secret");
        using var bucket = new HttpClient(new Handler((request, _) =>
        {
            Assert.IsFalse(request.Headers.Contains("X-App-Credential"));
            Assert.IsNull(request.Headers.Authorization);
            Assert.AreEqual(1536, request.Headers.Range!.Ranges.Single().From);
            if (++downloads == 1) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(_bytes[1536..]) };
            response.Content.Headers.ContentRange = new(1536, _bytes.Length - 1, _bytes.Length);
            return Task.FromResult(response);
        }));
        await Cache().AppendPartialAsync(Hash, _bytes.AsMemory(0, 1536));
        var transfer = new BsyncHttpBlobTransfer(application, new() { DownloadTickets = true, DirectClient = bucket, ChunkSize = 1024 });
        Assert.AreEqual(_bytes.Length - 1536, await transfer.DownloadAsync(Cache(), Hash, _bytes.Length));
        Assert.AreEqual(2, tickets); Assert.AreEqual(2, downloads);
        Assert.AreEqual(_bytes.Length, await Cache().SizeAsync(Hash));
    }

    [TestMethod]
    public async Task UnsupportedTicketEndpointAndRepeatedExpiryNeverFallBackToCredentialedRedirects()
    {
        var requests = 0;
        using var application = new HttpClient(new Handler((request, _) =>
        {
            requests++; Assert.EndsWith("/download", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }))
        { BaseAddress = new("https://old-server.test/") };
        var transfer = new BsyncHttpBlobTransfer(application, new() { DownloadTickets = true });
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => transfer.DownloadAsync(Cache(), Hash, _bytes.Length));
        Assert.AreEqual(1, requests);
        Assert.AreEqual(0, await Cache().PartialLengthAsync(Hash));
        using var current = new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent("{\"schema\":1,\"downloadUrl\":\"https://bucket.test/expired\"}") })))
        { BaseAddress = new("https://new-server.test/") };
        var bucketRequests = 0;
        using var bucket = new HttpClient(new Handler((_, _) => { bucketRequests++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)); }));
        await Assert.ThrowsExactlyAsync<IOException>(() => new BsyncHttpBlobTransfer(current, new() { DownloadTickets = true, DirectClient = bucket }).DownloadAsync(Cache(), Hash, _bytes.Length));
        Assert.AreEqual(2, bucketRequests);
    }

    [TestMethod]
    public async Task WrongContentRangeAndOversizedBodyNeverBecomeVerifiedContent()
    {
        await Cache().AppendPartialAsync(Hash, _bytes.AsMemory(0, 100));
        using var wrongRange = new HttpClient(new Handler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(_bytes[100..]) };
            response.Content.Headers.ContentRange = new(0, _bytes.Length - 101, _bytes.Length);
            return Task.FromResult(response);
        }))
        { BaseAddress = new("https://server.test/") };
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => new BsyncHttpBlobTransfer(wrongRange).DownloadAsync(Cache(), Hash, _bytes.Length));
        Assert.AreEqual(100, await Cache().PartialLengthAsync(Hash));
        await Cache().DiscardPartialAsync(Hash);
        using var oversized = new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new ByteArrayContent([.. _bytes, 9]) })))
        { BaseAddress = new("https://server.test/") };
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => new BsyncHttpBlobTransfer(oversized).DownloadAsync(Cache(), Hash, _bytes.Length));
        Assert.IsNull(await Cache().SizeAsync(Hash));
    }

    [TestMethod]
    public async Task SameLengthCorruptionIsNotReportedVerifiedOrSilentlyDeleted()
    {
        await Cache().ImportAsync(new MemoryStream(_bytes));
        var path = Path.Combine(_directory, "cache", "objects", Hash[..2], Hash);
        await File.WriteAllBytesAsync(path, new byte[_bytes.Length]);
        var transfer = new BsyncHttpBlobTransfer(new HttpClient(new Handler((_, _) => throw new Exception("Unexpected network"))) { BaseAddress = new("https://offline.test/") });
        var progress = new List<BsyncBlobTransferProgress>();
        transfer.Progress += progress.Add;
        await Assert.ThrowsExactlyAsync<BsyncBlobCorruptedException>(() => transfer.DownloadAsync(Cache(), Hash, _bytes.Length));
        Assert.IsEmpty(progress);
        Assert.AreEqual(_bytes.Length, await Cache().SizeAsync(Hash));
        AssertEx.All(await File.ReadAllBytesAsync(path), value => Assert.AreEqual(0, value));
    }

    [TestMethod]
    public async Task ProgressDistinguishesDurablePartialFromVerifiedContentAndIsolatesObservers()
    {
        var truncate = true;
        var transfer = new BsyncHttpBlobTransfer(new HttpClient(new Handler((request, _) => Task.FromResult(new HttpResponseMessage(
            request.Headers.Range is null ? HttpStatusCode.OK : HttpStatusCode.PartialContent)
        { Content = new ByteArrayContent(truncate ? _bytes[..1536] : _bytes[1536..]) })))
        { BaseAddress = new("https://example.test/") }, new() { ChunkSize = 1024 });
        var progress = new List<BsyncBlobTransferProgress>();
        transfer.Progress += _ => throw new InvalidOperationException("UI failure");
        transfer.Progress += progress.Add;
        await Assert.ThrowsExactlyAsync<IOException>(() => transfer.DownloadAsync(Cache(), Hash, _bytes.Length));
        Assert.AreEqual(1536, progress[^1].AvailableBytes);
        Assert.DoesNotContain(p => p.Verified, progress);
        truncate = false; progress.Clear();
        await transfer.DownloadAsync(Cache(), Hash, _bytes.Length);
        Assert.AreEqual(1536, progress[0].AvailableBytes);
        Assert.IsTrue(progress[^1].Verified);
        Assert.AreEqual(_bytes.Length, progress[^1].AvailableBytes);
        Assert.ContainsSingle(p => p.Verified, progress);
        await Assert.ThrowsExactlyAsync<BsyncBlobCorruptedException>(() => transfer.DownloadAsync(Cache(), Hash, _bytes.Length + 1));
        Assert.AreEqual(_bytes.Length, await Cache().SizeAsync(Hash));
    }

    [TestMethod]
    public async Task InterruptedDownloadResumesAfterReconstructionFromDurableOffset()
    {
        await using (var store = await Store())
        {
            var first = Manager(store, new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_bytes[..1536]) })));
            await first.EnqueueAsync(Hash, _bytes.Length, BsyncBlobTransferDirection.Download);
            Assert.AreEqual(0, (await first.DrainAsync(TimeSpan.FromSeconds(5))).Completed);
            Assert.AreEqual(1536, await Cache().PartialLengthAsync(Hash));
            Assert.AreEqual(BsyncBlobTransferState.WaitingForConnectivity, (await first.GetAsync(Hash, BsyncBlobTransferDirection.Download))!.State);
        }
        _time.Advance(TimeSpan.FromSeconds(3));
        await using var reopened = await Store();
        var resumed = Manager(reopened, new Handler((request, _) =>
        {
            Assert.AreEqual(1536, request.Headers.Range!.Ranges.Single().From);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(_bytes[1536..]) });
        }));
        Assert.AreEqual(1, (await resumed.DrainAsync(TimeSpan.FromSeconds(5))).Completed);
        Assert.AreEqual(BsyncBlobTransferState.Complete, (await resumed.GetAsync(Hash, BsyncBlobTransferDirection.Download))!.State);
        await using var content = await Cache().OpenReadAsync(Hash);
        Assert.AreEqual(Hash, Convert.ToHexStringLower(await SHA256.HashDataAsync(content!)));
    }

    [TestMethod]
    [DataRow(HttpStatusCode.Unauthorized, BsyncBlobTransferState.WaitingForCredentials)]
    [DataRow(HttpStatusCode.Forbidden, BsyncBlobTransferState.WaitingForCredentials)]
    [DataRow(HttpStatusCode.NotFound, BsyncBlobTransferState.Failed)]
    [DataRow(HttpStatusCode.RequestEntityTooLarge, BsyncBlobTransferState.Failed)]
    [DataRow(HttpStatusCode.ServiceUnavailable, BsyncBlobTransferState.WaitingForConnectivity)]
    public async Task FailuresAreDurableAndClassified(HttpStatusCode status, BsyncBlobTransferState expected)
    {
        await using var store = await Store();
        var manager = Manager(store, new Handler((_, _) => Task.FromResult(new HttpResponseMessage(status))));
        await manager.EnqueueAsync(Hash, _bytes.Length, BsyncBlobTransferDirection.Download);
        Assert.IsTrue((await manager.DrainAsync(TimeSpan.FromSeconds(5))).HasRemainingWork);
        Assert.AreEqual(expected, (await manager.GetAsync(Hash, BsyncBlobTransferDirection.Download))!.State);
    }

    [TestMethod]
    public async Task ConcurrentCancellationWinsOverLateResponseAndOtherOwnerCannotDrain()
    {
        await using var store = await Store();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new Handler(async (_, token) => { entered.SetResult(); await Task.Delay(Timeout.Infinite, token); return new(); });
        var manager = Manager(store, handler);
        await manager.EnqueueAsync(Hash, _bytes.Length, BsyncBlobTransferDirection.Download);
        var drain = manager.DrainAsync(TimeSpan.FromSeconds(5));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsFalse((await Manager(store, handler).DrainAsync(TimeSpan.FromSeconds(5))).Owned);
        await manager.SetStateAsync(Hash, BsyncBlobTransferDirection.Download, BsyncBlobTransferState.Canceled);
        await drain;
        Assert.AreEqual(BsyncBlobTransferState.Canceled, (await manager.GetAsync(Hash, BsyncBlobTransferDirection.Download))!.State);
        Assert.IsNull(await Cache().SizeAsync(Hash));
    }

    [TestMethod]
    public async Task JobsDeduplicateWithinEndpointAndScanRotatesPastTerminalRecords()
    {
        await using var store = await Store();
        var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_bytes) }));
        var manager = Manager(store, handler, scanLimit: 1);
        var firstHash = new string('0', 64);
        await manager.EnqueueAsync(firstHash, 1, BsyncBlobTransferDirection.Download);
        await manager.SetStateAsync(firstHash, BsyncBlobTransferDirection.Download, BsyncBlobTransferState.Canceled);
        var job = await manager.EnqueueAsync(Hash, _bytes.Length, BsyncBlobTransferDirection.Download);
        Assert.AreEqual(job, await manager.EnqueueAsync(Hash, _bytes.Length, BsyncBlobTransferDirection.Download));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => manager.EnqueueAsync(Hash, 1, BsyncBlobTransferDirection.Download));
        Assert.IsNull(await Manager(store, handler, "https://other.test/").GetAsync(Hash, BsyncBlobTransferDirection.Download));
        Assert.AreEqual(0, (await manager.DrainAsync(TimeSpan.FromSeconds(5))).Completed);
        Assert.AreEqual(1, (await manager.DrainAsync(TimeSpan.FromSeconds(5))).Completed);
    }

    [TestMethod]
    public async Task CorruptionNeverBecomesCompleteAndMissingUploadRequiresRepair()
    {
        await using var store = await Store();
        var manager = Manager(store, new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[_bytes.Length]) })));
        await manager.EnqueueAsync(Hash, _bytes.Length, BsyncBlobTransferDirection.Download);
        await manager.EnqueueAsync(Hash, _bytes.Length, BsyncBlobTransferDirection.Upload);
        await manager.DrainAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual("hash-or-length-mismatch", (await manager.GetAsync(Hash, BsyncBlobTransferDirection.Download))!.ErrorCode);
        Assert.AreEqual("missing-local-content", (await manager.GetAsync(Hash, BsyncBlobTransferDirection.Upload))!.ErrorCode);
        Assert.IsNull(await Cache().SizeAsync(Hash));
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }

    [TestMethod]
    public async Task ExpiredPresignedUploadRefreshesWithoutForwardingApplicationCredentials()
    {
        var offers = 0; var puts = 0; var finished = false;
        using var application = new HttpClient(new Handler((request, _) =>
        {
            Assert.AreEqual("app-secret", request.Headers.Authorization!.Parameter);
            var finish = request.RequestUri!.AbsolutePath.EndsWith("/finish", StringComparison.Ordinal);
            if (finish) finished = true; else offers++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(finish ? "{\"received\":4096,\"complete\":true}"
                    : "{\"received\":0,\"complete\":false,\"uploadUrl\":\"https://bucket.test/" + offers + "\"}")
            });
        }))
        { BaseAddress = new("https://app.test/") };
        application.DefaultRequestHeaders.Authorization = new("Bearer", "app-secret");
        using var bucket = new HttpClient(new Handler((request, _) =>
        {
            Assert.IsNull(request.Headers.Authorization);
            puts++;
            return Task.FromResult(new HttpResponseMessage(puts == 1 ? HttpStatusCode.Forbidden : HttpStatusCode.OK));
        }));
        var cache = Cache();
        await cache.ImportAsync(new MemoryStream(_bytes));
        var transfer = new BsyncHttpBlobTransfer(application, new() { DirectClient = bucket });
        Assert.AreEqual(_bytes.Length, await transfer.UploadAsync(cache, Hash));
        Assert.AreEqual(2, offers); Assert.AreEqual(2, puts); Assert.IsTrue(finished);
    }

    [TestMethod]
    public async Task EmptyContentIsVerifiedWithoutNetwork()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Array.Empty<byte>()));
        var transfer = new BsyncHttpBlobTransfer(new HttpClient(new Handler((_, _) => throw new Exception("Unexpected network"))) { BaseAddress = new("https://test/") });
        Assert.AreEqual(0, await transfer.DownloadAsync(Cache(), hash, 0));
        Assert.AreEqual(0, await Cache().SizeAsync(hash));
    }
}
