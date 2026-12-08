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
            Assert.AreEqual(0, await Client().UploadAsync(hash, source));
            Assert.AreEqual(3, authority.Puts); // first accepted part, expired URL, final part
            Assert.AreEqual(1, authority.Completed);
            Assert.AreSequenceEqual(new long[] { 0, 5242880 }, source.Offsets);
            var durable = Assert.ContainsSingle((await store.ReadPageAsync("multipart/", null, 10)));
            Assert.DoesNotContain("secret", durable.Payload);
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
