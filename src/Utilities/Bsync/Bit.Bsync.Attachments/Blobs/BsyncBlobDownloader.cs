using static Bit.Bsync.BsyncBlobTransferMetrics;

namespace Bit.Bsync;

/// <summary>
/// The transport-independent half of a download: verifies content already present, continues the cache's partial, appends
/// what <c>open</c> yields in whole chunks, rejects overlong content and promotes only hash-verified bytes.
/// </summary>
internal static class BsyncBlobDownloader
{
    /// <summary>The append granularity for transports that do not choose one (the HTTP transfer's default chunk size).</summary>
    public const int DefaultChunkSize = 4 * 1024 * 1024;

    // open: the content from the given offset (the bytes from there to the end). report: available bytes, total bytes, verified.
    public static async Task<long> DownloadAsync(IBsyncBlobCache cache, string sha256, long size, bool replacement,
        Func<CancellationToken, Task>? beforePromotion, Func<long, CancellationToken, Task<Stream>> open, int chunkSize,
        Action<long, long, bool> report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        if (!replacement && await cache.SizeAsync(sha256, cancellationToken).ConfigureAwait(false) is { } existing)
        {
            if (existing != size) throw new BsyncBlobCorruptedException("Existing content length disagrees with the requested blob length; content was retained.");
            await using var verified = await cache.OpenReadAsync(sha256, cancellationToken).ConfigureAwait(false);
            // A recorded size without readable content (bytes lost under stale size metadata) is missing content, which
            // downloading restores; only readable bytes that fail verification are retained for explicit repair.
            if (verified is not null)
            {
                if (verified.Length != size ||
                    Convert.ToHexStringLower(await BsyncStreamingSha256.HashDataAsync(verified, cancellationToken).ConfigureAwait(false)) != sha256)
                    throw new BsyncBlobCorruptedException("Existing content failed verification; content was retained for explicit repair.");
                report(size, size, true);
                return 0;
            }
        }

        var received = 0L;
        var result = "failed";
        try
        {
            // Content the cache cannot hold is refused before a byte is fetched: a capacity failure ends the job, while a
            // failure at the limit would come only after downloading that much.
            if (cache is IBsyncBlobSizeLimit limit && size > limit.MaximumBlobBytes) throw new BsyncBlobCapacityException();

            var held = await cache.PartialLengthAsync(sha256, cancellationToken).ConfigureAwait(false);
            if (held > size)
            {
                await cache.DiscardPartialAsync(sha256, cancellationToken).ConfigureAwait(false);
                held = 0;
            }
            report(held, size, false);

            if (held < size)
            {
                await using var stream = await open(held, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidDataException("The transport returned no download stream.");
                var buffer = new byte[chunkSize];
                while (held < size)
                {
                    // Appended in whole chunks (B1): one append per chunk, not per socket read, since each append costs a
                    // durable write. Bytes that arrived before a failure are still kept, so a retry continues there.
                    var wanted = (int)Math.Min(buffer.Length, size - held);
                    var read = 0;
                    Exception? failure = null;
                    try
                    {
                        while (read < wanted)
                        {
                            var count = await stream.ReadAsync(buffer.AsMemory(read, wanted - read), cancellationToken).ConfigureAwait(false);
                            if (count == 0)
                            {
                                break;
                            }

                            read += count;
                        }
                    }
                    catch (Exception error) when (read > 0 && error is IOException or HttpRequestException or BsyncTransportException or OperationCanceledException)
                    {
                        failure = error;
                    }

                    if (read == 0)
                    {
                        break;
                    }

                    await cache.AppendPartialAsync(sha256, buffer.AsMemory(0, read), CancellationToken.None).ConfigureAwait(false);
                    held += read;
                    received += read;
                    Bytes.Add(read, Down);
                    report(held, size, false);
                    if (failure is not null)
                    {
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
                    }

                    if (read < wanted)
                    {
                        break;
                    }
                }

                if (held < size)
                {
                    throw new IOException($"The download of {sha256} ended at {held} of {size} bytes.");
                }
                if (await stream.ReadAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false) != 0)
                {
                    await cache.DiscardPartialAsync(sha256, cancellationToken).ConfigureAwait(false);
                    throw new InvalidDataException("Download exceeds its announced content length; partial discarded.");
                }
            }

            if (size == 0) await cache.AppendPartialAsync(sha256, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
            if (beforePromotion is not null) await beforePromotion(cancellationToken).ConfigureAwait(false);
            if (!await cache.CompletePartialAsync(sha256, cancellationToken).ConfigureAwait(false))
            {
                result = "corrupt";
                throw new BsyncBlobCorruptedException($"The downloaded content of {sha256} does not match its hash; it was discarded.");
            }

            result = "complete";
            report(size, size, true);
            return received;
        }
        finally
        {
            Transfers.Add(1, Down, new KeyValuePair<string, object?>("bsync.result", result));
        }
    }

    /// <summary>Downloads through any transport; progress is recorded on the meter only.</summary>
    public static Task<long> DownloadAsync(IBsyncBlobTransport transport, IBsyncBlobCache cache, string sha256, long size, bool replacement,
        Func<CancellationToken, Task>? beforePromotion, CancellationToken cancellationToken) =>
        DownloadAsync(cache, sha256, size, replacement, beforePromotion,
            (offset, token) => transport.OpenDownloadAsync(sha256, offset, size, token), DefaultChunkSize, ReportVerified, cancellationToken);

    private static void ReportVerified(long available, long total, bool verified)
    {
        if (available < 0 || available > total) throw new InvalidDataException("Invalid transfer progress offset.");
        if (verified) VerifiedBytes.Add(total, Down);
    }

    /// <summary>Uploads through any transport, recording the same instruments as the HTTP transfer.</summary>
    public static async Task<long> UploadAsync(IBsyncBlobTransport transport, string sha256, IBsyncBlobSource source, CancellationToken cancellationToken)
    {
        var result = "failed";
        try
        {
            var sent = await transport.UploadAsync(sha256, source, cancellationToken).ConfigureAwait(false);
            if (sent > 0) Bytes.Add(sent, Up);
            VerifiedBytes.Add(source.Length, Up);
            result = "complete";
            return sent;
        }
        catch (BsyncBlobCorruptedException)
        {
            result = "corrupt";
            throw;
        }
        finally
        {
            Transfers.Add(1, Up, new KeyValuePair<string, object?>("bsync.result", result));
        }
    }
}
