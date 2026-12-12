using System.Net;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Plan item B1: a download appends whole chunks of <see cref="BsyncHttpBlobTransferOptions.ChunkSize"/>, not whatever one
/// socket read returns, and bytes received before a connection drops are still kept for resuming.
/// </summary>
[TestClass]
public sealed class HttpBlobDownloadChunkingTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bsync-b1-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Returns at most <paramref name="perRead"/> bytes per read and fails after <paramref name="failAfter"/>.</summary>
    private sealed class TrickleStream(byte[] content, int perRead, long failAfter = long.MaxValue) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => _position; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (_position >= failAfter)
            {
                throw new IOException("The connection was reset.");
            }

            var count = (int)Math.Min(Math.Min(buffer.Length, perRead), Math.Min(content.Length - _position, failAfter - _position));
            content.AsSpan(_position, count).CopyTo(buffer);
            _position += count;
            return count;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.FromResult(Read(buffer.Span));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class Server(byte[] content, int perRead, long failAfter = long.MaxValue) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var from = request.Headers.Range?.Ranges.Single().From ?? 0;
            var body = content[(int)from..];
            var response = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
            {
                Content = new StreamContent(new TrickleStream(body, perRead, failAfter)),
            };
            response.Content.Headers.ContentLength = body.Length;
            if (from > 0)
            {
                response.Content.Headers.ContentRange = new System.Net.Http.Headers.ContentRangeHeaderValue(from, content.Length - 1, content.Length);
            }

            return Task.FromResult(response);
        }
    }

    /// <summary>Counts appended pieces.</summary>
    private sealed class Counting(IBsyncBlobCache inner) : IBsyncBlobCache
    {
        public List<int> Appends { get; } = [];

        public Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default) => inner.SizeAsync(sha256, cancellationToken);

        public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) => inner.PartialLengthAsync(sha256, cancellationToken);

        public Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
        {
            Appends.Add(bytes.Length);
            return inner.AppendPartialAsync(sha256, bytes, cancellationToken);
        }

        public Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.CompletePartialAsync(sha256, cancellationToken);

        public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.DiscardPartialAsync(sha256, cancellationToken);

        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => inner.OpenReadAsync(sha256, cancellationToken);

        public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => inner.ImportAsync(content, cancellationToken);

        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => inner.DeleteAsync(sha256, cancellationToken);

        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);
    }

    /// <summary>Reports a size for content whose bytes are gone, as a store whose size record outlived its bytes does.</summary>
    private sealed class StaleSize(IBsyncBlobCache inner, long size) : IBsyncBlobCache
    {
        public async Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default) => await inner.SizeAsync(sha256, cancellationToken) ?? size;

        public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) => inner.PartialLengthAsync(sha256, cancellationToken);

        public Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) => inner.AppendPartialAsync(sha256, bytes, cancellationToken);

        public Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.CompletePartialAsync(sha256, cancellationToken);

        public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.DiscardPartialAsync(sha256, cancellationToken);

        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => inner.OpenReadAsync(sha256, cancellationToken);

        public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => inner.ImportAsync(content, cancellationToken);

        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => inner.DeleteAsync(sha256, cancellationToken);

        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);
    }

    private static BsyncHttpBlobTransfer Transfer(HttpMessageHandler server, int chunkSize) =>
        new(new HttpClient(server) { BaseAddress = new Uri("http://localhost/") }, new BsyncHttpBlobTransferOptions { ChunkSize = chunkSize, DirectUploads = false });

    [TestMethod(DisplayName = "B1: a download that arrives in small reads is appended in whole chunks")]
    public async Task AppendsWholeChunks()
    {
        var content = RandomNumberGenerator.GetBytes(100_000);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        var cache = new Counting(new BsyncFileBlobCache(Path.Combine(_root, "cache")));

        var received = await Transfer(new Server(content, perRead: 1_000), chunkSize: 32_768).DownloadAsync(cache, sha256, content.Length);

        Assert.AreEqual(content.Length, received);
        Assert.AreSequenceEqual([32_768, 32_768, 32_768, 1_696], cache.Appends);
    }

    [TestMethod(DisplayName = "B1: bytes received before the connection drops are kept, and the download resumes from them")]
    public async Task KeepsBytesBeforeADrop()
    {
        var content = RandomNumberGenerator.GetBytes(100_000);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        var cache = new Counting(new BsyncFileBlobCache(Path.Combine(_root, "cache")));

        await Assert.ThrowsAsync<IOException>(() => Transfer(new Server(content, perRead: 1_000, failAfter: 50_000), chunkSize: 32_768).DownloadAsync(cache, sha256, content.Length));
        var kept = await cache.PartialLengthAsync(sha256);
        var resumed = await Transfer(new Server(content, perRead: 1_000), chunkSize: 32_768).DownloadAsync(cache, sha256, content.Length);

        Assert.AreEqual(50_000, kept);
        Assert.AreEqual(50_000, resumed);
        await using var read = (await cache.OpenReadAsync(sha256))!;
        var copy = new MemoryStream();
        await read.CopyToAsync(copy);
        Assert.AreSequenceEqual(content, copy.ToArray());
    }

    [TestMethod(DisplayName = "B4: content whose size is still recorded but whose bytes are gone is downloaded again")]
    public async Task RecordedSizeWithoutBytesDownloads()
    {
        var content = RandomNumberGenerator.GetBytes(10_000);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        var cache = new StaleSize(new BsyncFileBlobCache(Path.Combine(_root, "cache")), content.Length);

        var received = await Transfer(new Server(content, perRead: 4_096), chunkSize: 32_768).DownloadAsync(cache, sha256, content.Length);

        Assert.AreEqual(content.Length, received);
        await using var read = (await cache.OpenReadAsync(sha256))!;
        Assert.AreEqual(content.Length, read.Length);
    }
}
