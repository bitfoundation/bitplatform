using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// A custom <see cref="IBsyncBlobTransport"/> over an in-memory authority: resumable uploads that the authority verifies
/// at the end, ranged downloads, and injectable failures.
/// </summary>
internal sealed class InMemoryBlobTransport(Uri? endpoint = null, ConcurrentDictionary<string, byte[]>? server = null) : IBsyncBlobTransport
{
    private readonly ConcurrentDictionary<string, MemoryStream> _uploads = new(StringComparer.Ordinal);

    /// <summary>The authority's complete, verified objects.</summary>
    public ConcurrentDictionary<string, byte[]> Server { get; } = server ?? new(StringComparer.Ordinal);

    public Uri Endpoint { get; } = endpoint ?? new("memory://blobs/");

    /// <summary>Thrown by every call while set.</summary>
    public Exception? Failure { get; set; }

    /// <summary>The next download stream yields this many bytes, then fails with an <see cref="IOException"/>.</summary>
    public int? BreakNextDownloadAfter { get; set; }

    public ConcurrentQueue<long> DownloadOffsets { get; } = new();

    public int UploadCalls;

    public async Task<long> UploadAsync(string sha256, IBsyncBlobSource source, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref UploadCalls);
        if (Failure is { } failure) throw failure;
        if (Server.ContainsKey(sha256)) return 0;
        var held = _uploads.GetOrAdd(sha256, _ => new MemoryStream());
        var from = held.Length;
        await using (var stream = await source.OpenAsync(from, cancellationToken))
        {
            held.Position = from;
            await stream.CopyToAsync(held, cancellationToken);
        }

        _uploads.TryRemove(sha256, out _);
        var bytes = held.ToArray();
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != sha256) throw new BsyncBlobCorruptedException("The authority discarded the upload: the bytes did not match the hash.");
        Server[sha256] = bytes;
        return bytes.Length - from;
    }

    public Task<Stream> OpenDownloadAsync(string sha256, long offset, long size, CancellationToken cancellationToken = default)
    {
        DownloadOffsets.Enqueue(offset);
        if (Failure is { } failure) throw failure;
        if (!Server.TryGetValue(sha256, out var bytes)) throw new BsyncTransportException("not-found", "The authority has no such object.", isTransient: false, statusCode: 404);
        var rest = bytes.AsSpan((int)offset).ToArray();
        if (BreakNextDownloadAfter is { } limit)
        {
            BreakNextDownloadAfter = null;
            return Task.FromResult<Stream>(new BreakingStream(rest.AsSpan(0, limit).ToArray()));
        }

        return Task.FromResult<Stream>(new MemoryStream(rest));
    }

    /// <summary>Yields its bytes, then fails as a dropped connection does.</summary>
    private sealed class BreakingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Position < Length ? base.ReadAsync(buffer, cancellationToken) : throw new IOException("The connection dropped.");
    }
}
