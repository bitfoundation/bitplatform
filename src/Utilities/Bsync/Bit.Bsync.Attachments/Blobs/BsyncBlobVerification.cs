using System.Buffers;
using System.Security.Cryptography;

namespace Bit.Bsync;

/// <summary>Bounded-buffer full-content verification without changing the cache or interpreting I/O errors as corruption.</summary>
public static class BsyncBlobVerification
{
    /// <summary>
    /// Verifies only if the declared plaintext size fits maximumContentBytes, under one cooperative deadline including
    /// opening and joined disposal. Reads at most size bytes plus a one-byte EOF probe, with a 64 KiB working buffer.
    /// Provider-internal reads/allocations are outside this allowance. Expiry and caller cancellation throw; no partial
    /// hash is persisted, so retry requires a budget sufficient for a complete pass. ContentLimitExceeded does no I/O.
    /// </summary>
    public static async Task<BsyncBlobVerificationResult> VerifyAsync(IBsyncBlobCache cache, string sha256, long size, TimeSpan budget,
        long maximumContentBytes, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        Validate(cache, sha256, size);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumContentBytes);
        using var deadline = new BsyncCooperativeDeadline(budget, timeProvider ?? TimeProvider.System, cancellationToken, "blob_verification");
        _ = deadline.Remaining;
        if (size > maximumContentBytes) return BsyncBlobVerificationResult.ContentLimitExceeded;
        var result = await VerifyAsync(cache, sha256, size, deadline.Token).ConfigureAwait(false);
        _ = deadline.Remaining;
        return result;
    }

    /// <summary>Checks the exact plaintext identity. Caller cancellation propagates; keys and unreadable bytes are preserved.</summary>
    public static async Task<BsyncBlobVerificationResult> VerifyAsync(IBsyncBlobCache cache, string sha256, long size, CancellationToken cancellationToken = default)
    {
        Validate(cache, sha256, size);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await using var stream = await cache.OpenReadAsync(sha256, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (stream is null) return BsyncBlobVerificationResult.Missing;
            if (stream.Length != size) return BsyncBlobVerificationResult.InvalidContent;
            using var hash = new BsyncStreamingSha256();
            var buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                var remaining = size;
                while (remaining > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var count = (int)Math.Min(remaining, 65536);
                    var read = await stream.ReadAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (read < 0 || read > count) throw new IOException("Invalid content stream read count.");
                    if (read == 0) return BsyncBlobVerificationResult.InvalidContent;
                    hash.AppendData(buffer, 0, read); remaining -= read;
                }
                cancellationToken.ThrowIfCancellationRequested();
                var extra = await stream.ReadAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return extra == 0 && Convert.ToHexStringLower(hash.GetHashAndReset()) == sha256
                    ? BsyncBlobVerificationResult.Verified : BsyncBlobVerificationResult.InvalidContent;
            }
            finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
        }
        catch (BsyncReplicaKeyUnavailableException error) { return error.Locked ? BsyncBlobVerificationResult.KeyLocked : BsyncBlobVerificationResult.KeyUnavailable; }
        catch (CryptographicException) { return BsyncBlobVerificationResult.AuthenticationFailed; }
        catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "outdated") { return BsyncBlobVerificationResult.UnsupportedFormat; }
        catch (BsyncLocalStoreUnavailableException) { return BsyncBlobVerificationResult.IoFailure; }
        catch (IOException) { return BsyncBlobVerificationResult.IoFailure; }
    }

    private static void Validate(IBsyncBlobCache cache, string sha256, long size)
    {
        ArgumentNullException.ThrowIfNull(cache);
        BsyncFileBlobCacheLock.ValidateName(sha256);
        if (sha256.Length != 64) throw new ArgumentException("Expected a content hash.", nameof(sha256));
        ArgumentOutOfRangeException.ThrowIfNegative(size);
    }
}
