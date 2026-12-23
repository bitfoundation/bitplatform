using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Plan item B5: a locked key defers a job and retries it instead of failing it for good, credential waits can be listed
/// and resumed together, and an unexpected exception in one job neither leaves it Running nor stops the drain.
/// </summary>
[TestClass]
public sealed class TransferJobRecoveryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bsync-b5-").FullName;
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-11-25T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
    private readonly BsyncInMemoryOrchestrationStore _store;

    public TransferJobRecoveryTests() => _store = new(_time);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>A cache whose appends fail the way a locked key or a bug would.</summary>
    private sealed class Faulty(IBsyncBlobCache inner) : IBsyncBlobCache
    {
        public Func<Exception>? Fault { get; set; }

        public Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default) => inner.SizeAsync(sha256, cancellationToken);

        public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) => inner.PartialLengthAsync(sha256, cancellationToken);

        public Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) =>
            Fault is { } fault ? throw fault() : inner.AppendPartialAsync(sha256, bytes, cancellationToken);

        public Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.CompletePartialAsync(sha256, cancellationToken);

        public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.DiscardPartialAsync(sha256, cancellationToken);

        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => inner.OpenReadAsync(sha256, cancellationToken);

        public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => inner.ImportAsync(content, cancellationToken);

        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => inner.DeleteAsync(sha256, cancellationToken);

        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);
    }

    private sealed class Server(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer(request));
    }

    private static (byte[] Content, string Sha256) Content(int seed)
    {
        var bytes = new byte[1024];
        new Random(seed).NextBytes(bytes);
        return (bytes, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private BsyncBlobTransferManager Manager(IBsyncBlobCache cache, Func<HttpRequestMessage, HttpResponseMessage> answer) =>
        new(_store, cache, new BsyncHttpBlobTransfer(new HttpClient(new Server(answer)) { BaseAddress = new Uri("https://example.test/") }),
            new BsyncBlobTransferManagerOptions { TimeProvider = _time });

    [TestMethod(DisplayName = "B5: a locked key defers a download with backoff; it completes once the key is unlocked")]
    public async Task LockedKeyIsDeferred()
    {
        var (content, sha256) = Content(1);
        var cache = new Faulty(new BsyncFileBlobCache(Path.Combine(_root, "cache"))) { Fault = () => new BsyncReplicaKeyUnavailableException(locked: true) };
        var manager = Manager(cache, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        await manager.EnqueueAsync(sha256, content.Length, BsyncBlobTransferDirection.Download);

        await manager.DrainAsync(TimeSpan.FromSeconds(30));
        var deferred = (await manager.GetAsync(sha256, BsyncBlobTransferDirection.Download))!;

        Assert.AreEqual((BsyncBlobTransferState.WaitingForConnectivity, "key-locked"), (deferred.State, deferred.ErrorCode));
        Assert.IsNotNull(deferred.NextAttemptUtc);
        cache.Fault = null;
        _time.Advance(TimeSpan.FromMinutes(5));
        await manager.DrainAsync(TimeSpan.FromSeconds(30));
        Assert.AreEqual(BsyncBlobTransferState.Complete, (await manager.GetAsync(sha256, BsyncBlobTransferDirection.Download))!.State);
    }

    [TestMethod(DisplayName = "B5: a key that is gone (not just locked) still fails the job")]
    public async Task UnavailableKeyFails()
    {
        var (content, sha256) = Content(2);
        var cache = new Faulty(new BsyncFileBlobCache(Path.Combine(_root, "cache"))) { Fault = () => new BsyncReplicaKeyUnavailableException(locked: false) };
        var manager = Manager(cache, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        await manager.EnqueueAsync(sha256, content.Length, BsyncBlobTransferDirection.Download);

        await manager.DrainAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual((BsyncBlobTransferState.Failed, "key-unavailable"), ((await manager.GetAsync(sha256, BsyncBlobTransferDirection.Download))!.State, (await manager.GetAsync(sha256, BsyncBlobTransferDirection.Download))!.ErrorCode));
    }

    [TestMethod(DisplayName = "B5: jobs can be listed by state, and every credential wait resumes in one call")]
    public async Task CredentialWaitsAreListedAndResumed()
    {
        var cache = new BsyncFileBlobCache(Path.Combine(_root, "cache"));
        var hashes = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            var (content, sha256) = Content(10 + i);
            await cache.ImportAsync(new MemoryStream(content));
            hashes.Add(sha256);
        }

        var authorized = false;
        var manager = Manager(cache, request => authorized
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"received\":1024,\"complete\":true}") }
            : new HttpResponseMessage(HttpStatusCode.Unauthorized));
        foreach (var sha256 in hashes)
        {
            await manager.EnqueueAsync(sha256, 1024, BsyncBlobTransferDirection.Upload);
        }

        await manager.DrainAsync(TimeSpan.FromSeconds(30));
        var waiting = await manager.ListAsync(BsyncBlobTransferState.WaitingForCredentials);
        authorized = true;
        var resumed = await manager.ResumeCredentialWaitsAsync();
        await manager.DrainAsync(TimeSpan.FromSeconds(30));

        Assert.AreSequenceEqual(hashes.Order(), waiting.Select(j => j.Sha256).Order());
        Assert.AreEqual(3, resumed);
        Assert.AreEqual(3, (await manager.ListAsync(BsyncBlobTransferState.Complete)).Count);
        Assert.IsEmpty(await manager.ListAsync(BsyncBlobTransferState.WaitingForCredentials));
    }

    [TestMethod(DisplayName = "B5: an unexpected exception in one job is recorded on it; the drain finishes the others")]
    public async Task UnexpectedExceptionIsContained()
    {
        var (content, sha256) = Content(3);
        var cache = new Faulty(new BsyncFileBlobCache(Path.Combine(_root, "cache"))) { Fault = () => new InvalidOperationException("a bug") };
        var manager = Manager(cache, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        await manager.EnqueueAsync(sha256, content.Length, BsyncBlobTransferDirection.Download);

        var drained = await manager.DrainAsync(TimeSpan.FromSeconds(30));
        var job = (await manager.GetAsync(sha256, BsyncBlobTransferDirection.Download))!;

        Assert.AreEqual(0, drained.Completed);
        Assert.AreEqual((BsyncBlobTransferState.WaitingForConnectivity, "unexpected-error"), (job.State, job.ErrorCode));
        Assert.IsNotNull(job.NextAttemptUtc);
    }

    [TestMethod(DisplayName = "B8: a recently confirmed upload is not confirmed again on every ReadyToPush; an older one is")]
    public async Task RecentConfirmationIsReused()
    {
        var cache = new BsyncFileBlobCache(Path.Combine(_root, "cache"));
        var (content, sha256) = Content(30);
        await cache.ImportAsync(new MemoryStream(content));
        var requests = 0;
        var manager = new BsyncBlobTransferManager(_store, cache,
            new BsyncHttpBlobTransfer(new HttpClient(new Server(_ =>
            {
                Interlocked.Increment(ref requests);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"received\":1024,\"complete\":true}") };
            }))
            { BaseAddress = new Uri("https://example.test/") }),
            new BsyncBlobTransferManagerOptions { TimeProvider = _time, UploadConfirmationValidity = TimeSpan.FromMinutes(10) });
        BsyncBlobReference[] required = [new("file", sha256, content.Length, "application/octet-stream", "file.bin")];

        Assert.IsTrue(await manager.EnsureUploadsAsync(required, TimeSpan.FromSeconds(30)));
        Assert.IsTrue(await manager.EnsureUploadsAsync(required, TimeSpan.FromSeconds(30)));
        Assert.AreEqual(1, requests);

        _time.Advance(TimeSpan.FromMinutes(11));
        Assert.IsTrue(await manager.EnsureUploadsAsync(required, TimeSpan.FromSeconds(30)));
        Assert.AreEqual(2, requests);
    }
}
