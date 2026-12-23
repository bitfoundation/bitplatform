using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class MultipartUploadTests
{
    [TestMethod]
    public async Task ReconcilesAcceptedPartAfterLostReplyAndRetriesCompletionWithoutRetransmitting()
    {
        var root = Directory.CreateTempSubdirectory("bsync-multipart-").FullName;
        try
        {
            await using var store = new BsyncInMemoryOrchestrationStore();
            var authority = new Authority();
            using var direct = new HttpClient(authority);
            var source = new Source(new byte[5242880 + 17]);
            var hash = Convert.ToHexStringLower(SHA256.HashData(source.Bytes));
            BsyncResumableMultipartUpload Client() => new(store, new BsyncFileBlobCacheLock(root), authority, direct);
            await Assert.ThrowsExactlyAsync<HttpRequestException>(() => Client().UploadAsync(hash, source));
            Assert.ContainsSingle(authority.Parts);
            authority.LosePartReply = false; authority.LoseCompleteReply = true;
            await Assert.ThrowsExactlyAsync<IOException>(() => Client().UploadAsync(hash, source));
            Assert.AreEqual(2, authority.Parts.Count);
            var durable = Assert.ContainsSingle((await store.ReadPageAsync("multipart/", null, 10)));
            Assert.DoesNotContain("secret", durable.Payload);
            Assert.AreEqual(0, await Client().UploadAsync(hash, source));
            Assert.AreEqual(3, authority.Puts); // first accepted part, expired URL, final part
            Assert.AreEqual(1, authority.Completed);
            Assert.AreSequenceEqual(new long[] { 0, 5242880 }, source.Offsets);
            Assert.IsEmpty(await store.ReadPageAsync("multipart/", null, 10)); // Verified: nothing is left to resume.
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public async Task AbortReconcilesLostInitiationReplyAndRetainsStateOnFailedAbort()
    {
        var root = Directory.CreateTempSubdirectory("bsync-multipart-").FullName;
        try
        {
            await using var store = new BsyncInMemoryOrchestrationStore();
            var authority = new Authority { LoseStartReply = true, FailAbort = true };
            using var direct = new HttpClient(authority);
            var client = new BsyncResumableMultipartUpload(store, new BsyncFileBlobCacheLock(root), authority, direct);
            var hash = new string('a', 64);
            await Assert.ThrowsExactlyAsync<IOException>(() => client.UploadAsync(hash, new Source([1])));
            authority.LoseStartReply = false;
            await Assert.ThrowsExactlyAsync<IOException>(() => client.AbortAsync(hash));
            Assert.ContainsSingle((await store.ReadPageAsync("multipart/", null, 10)));
            authority.FailAbort = false;
            await client.AbortAsync(hash);
            Assert.IsTrue(authority.Aborted);
            Assert.IsEmpty((await store.ReadPageAsync("multipart/", null, 10)));
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod(DisplayName = "A verified upload is not replayed: uploading the same content again starts a new operation")]
    public async Task CompletedUploadIsNotReplayed()
    {
        var root = Directory.CreateTempSubdirectory("bsync-multipart-").FullName;
        try
        {
            await using var store = new BsyncInMemoryOrchestrationStore();
            var authority = new CollectingAuthority();
            using var direct = new HttpClient(authority);
            var source = new Source(new byte[5242880 + 3]);
            var hash = Convert.ToHexStringLower(SHA256.HashData(source.Bytes));
            var client = new BsyncResumableMultipartUpload(store, new BsyncFileBlobCacheLock(root), authority, direct);
            Assert.AreEqual(source.Length, await client.UploadAsync(hash, source));
            Assert.IsEmpty(await store.ReadPageAsync("multipart/", null, 10));

            // The authority later collects the object (no document references it any more); the content is attached again.
            authority.Collect();
            Assert.AreEqual(source.Length, await client.UploadAsync(hash, source));
            Assert.AreEqual(2, authority.Operations.Distinct().Count());
            Assert.AreEqual(4, authority.Puts);
            Assert.IsTrue(authority.Stored);
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod(DisplayName = "A resume the authority no longer holds (KeyNotFoundException, 410, or a part upload's 404) starts over once under a new operation")]
    [DataRow(CollectingAuthority.RouteGone)]
    [DataRow(CollectingAuthority.InProcessGone)]
    [DataRow(CollectingAuthority.PartGone)]
    public async Task CollectedSessionRestartsUnderNewOperation(string gone)
    {
        var root = Directory.CreateTempSubdirectory("bsync-multipart-").FullName;
        try
        {
            await using var store = new BsyncInMemoryOrchestrationStore();
            var authority = new CollectingAuthority { Gone = gone, FailSecondPut = true };
            using var direct = new HttpClient(authority);
            var source = new Source(new byte[5242880 + 3]);
            var hash = Convert.ToHexStringLower(SHA256.HashData(source.Bytes));
            var client = new BsyncResumableMultipartUpload(store, new BsyncFileBlobCacheLock(root), authority, direct);
            await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.UploadAsync(hash, source));
            Assert.ContainsSingle(await store.ReadPageAsync("multipart/", null, 10)); // The first part's receipt is kept.

            // The upload is abandoned long enough for the authority to sweep the session and its parts.
            authority.Collect();
            Assert.AreEqual(source.Length, await client.UploadAsync(hash, source));
            Assert.AreEqual(2, authority.Operations.Distinct().Count());
            Assert.IsTrue(authority.Stored);
            Assert.IsEmpty(await store.ReadPageAsync("multipart/", null, 10));

            // A fresh operation that is gone as well fails definitively (410) after one restart, never starting new
            // remote operations without bound.
            authority.RefuseEverything = true;
            var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.UploadAsync(hash, new Source(source.Bytes)));
            Assert.AreEqual(HttpStatusCode.Gone, error.StatusCode);
            Assert.AreEqual(4, authority.Operations.Distinct().Count());
            Assert.IsEmpty(await store.ReadPageAsync("multipart/", null, 10));
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod(DisplayName = "Aborting an operation the authority no longer holds (KeyNotFoundException or 410) only drops the local state")]
    [DataRow(CollectingAuthority.RouteGone)]
    [DataRow(CollectingAuthority.InProcessGone)]
    public async Task AbortOfCollectedOperationDropsState(string gone)
    {
        var root = Directory.CreateTempSubdirectory("bsync-multipart-").FullName;
        try
        {
            await using var store = new BsyncInMemoryOrchestrationStore();
            var authority = new CollectingAuthority { Gone = gone, FailSecondPut = true, FailAbort = true };
            using var direct = new HttpClient(authority);
            var source = new Source(new byte[5242880 + 3]);
            var hash = Convert.ToHexStringLower(SHA256.HashData(source.Bytes));
            var client = new BsyncResumableMultipartUpload(store, new BsyncFileBlobCacheLock(root), authority, direct);
            await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.UploadAsync(hash, source));

            await client.AbortAsync(hash);
            Assert.IsEmpty(await store.ReadPageAsync("multipart/", null, 10));
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod(DisplayName = "A 404 from a control route (a missing route, a proxy) keeps the resume state and starts no new operation")]
    public async Task ControlRoute404KeepsResumeState()
    {
        var root = Directory.CreateTempSubdirectory("bsync-multipart-").FullName;
        try
        {
            await using var store = new BsyncInMemoryOrchestrationStore();
            var authority = new CollectingAuthority { FailSecondPut = true };
            using var direct = new HttpClient(authority);
            var source = new Source(new byte[5242880 + 3]);
            var hash = Convert.ToHexStringLower(SHA256.HashData(source.Bytes));
            var client = new BsyncResumableMultipartUpload(store, new BsyncFileBlobCacheLock(root), authority, direct);
            await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.UploadAsync(hash, source));
            var state = Assert.ContainsSingle(await store.ReadPageAsync("multipart/", null, 10));

            authority.RoutesMissing = true;
            var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.UploadAsync(hash, source));
            Assert.AreEqual(HttpStatusCode.NotFound, error.StatusCode);
            await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.AbortAsync(hash));
            Assert.AreEqual(1, authority.Operations.Distinct().Count());
            Assert.AreEqual(state.Payload, Assert.ContainsSingle(await store.ReadPageAsync("multipart/", null, 10)).Payload);

            // The route is back: the same operation resumes from its receipts.
            authority.RoutesMissing = false;
            Assert.AreEqual(3, await client.UploadAsync(hash, source));
            Assert.AreEqual(1, authority.Operations.Distinct().Count());
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod(DisplayName = "The transfer manager fails an upload whose multipart operation stays gone, instead of retrying it forever")]
    public async Task PersistentlyGoneUploadFailsTheJob()
    {
        var root = Directory.CreateTempSubdirectory("bsync-multipart-").FullName;
        try
        {
            var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
            await using var store = new BsyncInMemoryOrchestrationStore(time);
            var authority = new CollectingAuthority { RefuseEverything = true };
            using var direct = new HttpClient(authority);
            var bytes = new byte[100];
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            var cache = new BsyncFileBlobCache(Path.Combine(root, "cache"));
            await cache.ImportAsync(new MemoryStream(bytes));
            var multipart = new BsyncResumableMultipartUpload(store, new BsyncFileBlobCacheLock(Path.Combine(root, "locks")), authority, direct);
            using var application = new HttpClient(new Unreachable()) { BaseAddress = new("https://authority.test/") };
            var manager = new BsyncBlobTransferManager(store, cache, new BsyncHttpBlobTransfer(application, new() { MultipartUploads = multipart }),
                new() { TimeProvider = time, RetryDelay = TimeSpan.FromSeconds(1), UploadConfirmationValidity = TimeSpan.Zero });

            Assert.IsFalse(await manager.EnsureUploadsAsync([new("file", hash, bytes.Length, "application/octet-stream", "file.bin")], TimeSpan.FromSeconds(5)));
            time.Advance(TimeSpan.FromMinutes(10)); // past any retry delay: a retried job would start new operations
            await manager.DrainAsync(TimeSpan.FromSeconds(1));

            var job = (await manager.GetAsync(hash, BsyncBlobTransferDirection.Upload))!;
            Assert.AreEqual((BsyncBlobTransferState.Failed, "not-found"), (job.State, job.ErrorCode));
            Assert.AreEqual(2, authority.Operations.Distinct().Count()); // the operation and one restart
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class Unreachable : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The single-request upload route must not be used.");
    }

    /// <summary>
    /// An authority that forgets collected operations, as one that swept them does: its routes answer 410
    /// (<see cref="RouteGone"/>), an in-process provider throws <see cref="KeyNotFoundException"/> (<see cref="InProcessGone"/>),
    /// or the object store answers part uploads with 404 while the authority still returns the session (<see cref="PartGone"/>).
    /// </summary>
    private sealed class CollectingAuthority : HttpMessageHandler, IBsyncMultipartUploadProtocol
    {
        public const string RouteGone = "410";
        public const string InProcessGone = "KeyNotFoundException";
        public const string PartGone = "part 404";

        private readonly Dictionary<string, BsyncMultipartUploadSession> _sessions = [];
        private readonly HashSet<string> _collected = [];
        private readonly HashSet<string> _partsGone = [];
        public Uri Endpoint => new("https://authority.test/multipart/");
        public string Gone { get; init; } = RouteGone;
        public bool FailSecondPut { get; set; }
        public bool FailAbort { get; set; }
        public bool RefuseEverything { get; set; }
        public bool RoutesMissing { get; set; }
        public bool Stored { get; private set; }
        public int Puts { get; private set; }
        public List<string> Operations { get; } = [];

        public void Collect()
        {
            if (Gone == PartGone)
            {
                foreach (var id in _sessions.Keys) _partsGone.Add(id);
            }
            else
            {
                foreach (var id in _sessions.Keys) _collected.Add(id);
                _sessions.Clear();
            }

            Stored = false;
        }

        private Exception Refusal() => RoutesMissing ? new HttpRequestException("No such route.", null, HttpStatusCode.NotFound)
            : Gone == InProcessGone ? new KeyNotFoundException("Unknown multipart session.")
            : new HttpRequestException("Unknown multipart session.", null, HttpStatusCode.Gone);

        private bool Refusing => RoutesMissing || RefuseEverything && Gone != PartGone;

        private BsyncMultipartUploadSession Live(string id) =>
            !Refusing && _sessions.TryGetValue(id, out var session) ? session : throw Refusal();

        public Task<BsyncMultipartUploadSession?> StartAsync(string operationId, string sha256, long size, CancellationToken cancellationToken)
        {
            Operations.Add(operationId);
            if (Refusing || _collected.Contains(operationId)) throw Refusal();
            if (!_sessions.TryGetValue(operationId, out var session)) _sessions[operationId] = session = new(1, operationId, sha256, size, 5242880, [], false);
            return Task.FromResult<BsyncMultipartUploadSession?>(session);
        }

        public Task<BsyncMultipartPartTicket> AuthorizePartAsync(string sessionId, string sha256, int number, CancellationToken cancellationToken)
        {
            var session = Live(sessionId);
            var offset = (number - 1L) * session.PartSize;
            return Task.FromResult(new BsyncMultipartPartTicket(new Uri($"https://object.test/{sessionId}/{number}"), number, offset, (int)Math.Min(session.PartSize, session.Size - offset)));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Puts++;
            if (FailSecondPut && Puts == 2) throw new HttpRequestException("Connection lost.");
            var segments = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
            if (_partsGone.Contains(segments[0]) || RefuseEverything && Gone == PartGone) return new HttpResponseMessage(HttpStatusCode.NotFound); // S3 NoSuchUpload
            var session = Live(segments[0]);
            var number = int.Parse(segments[1], System.Globalization.CultureInfo.InvariantCulture);
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            _sessions[session.SessionId] = session with { Parts = [.. session.Parts.Where(p => p.Number != number), new(number, (number - 1L) * session.PartSize, bytes.Length, "\"r\"")] };
            var result = new HttpResponseMessage(HttpStatusCode.OK);
            result.Headers.ETag = new EntityTagHeaderValue("\"r\"");
            return result;
        }

        public Task<BsyncMultipartUploadSession> CompleteAsync(string sessionId, string sha256, CancellationToken cancellationToken)
        {
            var session = Live(sessionId);
            if (session.Parts.Sum(p => (long)p.Length) != session.Size) throw new InvalidDataException("Incomplete.");
            _sessions[sessionId] = session = session with { Parts = [.. session.Parts.OrderBy(p => p.Number)], VerifiedComplete = true };
            Stored = true;
            return Task.FromResult(session);
        }

        public Task AbortAsync(string sessionId, string sha256, CancellationToken cancellationToken)
        {
            if (Refusing || FailAbort) throw Refusal();
            return Task.CompletedTask;
        }
    }

    private sealed class Source(byte[] bytes) : IBsyncBlobSource
    {
        public byte[] Bytes => bytes;
        public List<long> Offsets { get; } = [];
        public long Length => bytes.Length;
        public ValueTask<Stream> OpenAsync(long offset, CancellationToken cancellationToken = default)
        { Offsets.Add(offset); var stream = new MemoryStream(bytes, false); stream.Position = offset; return ValueTask.FromResult<Stream>(stream); }
    }
    private sealed class Authority : HttpMessageHandler, IBsyncMultipartUploadProtocol
    {
        public Uri Endpoint => new("https://authority.test/multipart/");
        public bool LoseStartReply, LosePartReply = true, LoseCompleteReply, FailAbort, Aborted;
        public int Puts, Completed;
        public List<BsyncMultipartPartReceipt> Parts { get; } = [];
        private string? _operation;
        private BsyncMultipartUploadSession _session = null!;
        public Task<BsyncMultipartUploadSession?> StartAsync(string operationId, string sha256, long size, CancellationToken cancellationToken)
        {
            Assert.IsTrue(_operation is null || _operation == operationId); _operation = operationId;
            _session ??= new(1, "session", sha256, size, 5242880, [], false);
            if (LoseStartReply) throw new IOException("Lost initiation reply.");
            return Task.FromResult<BsyncMultipartUploadSession?>(_session with { Parts = Parts.ToArray() });
        }
        public Task<BsyncMultipartPartTicket> AuthorizePartAsync(string sessionId, string sha256, int number, CancellationToken cancellationToken) =>
            Task.FromResult(new BsyncMultipartPartTicket(new Uri($"https://object.test/{number}?signature=secret"), number, (number - 1L) * 5242880, (int)Math.Min(5242880, _session.Size - (number - 1L) * 5242880)));
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.IsNull(request.Headers.Authorization);
            Assert.IsFalse(request.Headers.Contains("Cookie"));
            Puts++;
            if (Puts == 2) return new(HttpStatusCode.Forbidden);
            var number = int.Parse(request.RequestUri!.AbsolutePath.Trim('/'));
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            Parts.Add(new(number, (number - 1L) * 5242880, bytes.Length, "\"receipt\""));
            if (LosePartReply) throw new HttpRequestException("Lost https://object.test/?signature=secret");
            var result = new HttpResponseMessage(HttpStatusCode.OK); result.Headers.ETag = new EntityTagHeaderValue("\"receipt\""); return result;
        }
        public Task<BsyncMultipartUploadSession> CompleteAsync(string sessionId, string sha256, CancellationToken cancellationToken)
        {
            Completed++; _session = _session with { VerifiedComplete = true, Parts = Parts.ToArray() };
            if (LoseCompleteReply) throw new IOException("Lost completion reply.");
            return Task.FromResult(_session);
        }
        public Task AbortAsync(string sessionId, string sha256, CancellationToken cancellationToken)
        { if (FailAbort) throw new IOException("Abort unavailable."); Aborted = true; return Task.CompletedTask; }
    }
}
