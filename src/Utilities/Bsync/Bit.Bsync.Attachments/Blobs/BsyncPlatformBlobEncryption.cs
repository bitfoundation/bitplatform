using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace Bit.Bsync;

/// <summary>Native platform AES-GCM. Browser hosts use BsyncBrowserBlobEncryption from Bit.Bsync.Blazor.</summary>
[UnsupportedOSPlatform("browser")]
public sealed class BsyncPlatformBlobEncryption : BsyncBlobEncryption
{
    /// <inheritdoc />
    public override ValueTask<byte[]> SealAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> plaintext, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (key.Length != 32) throw new ArgumentException("Expected a 256-bit key.", nameof(key));
        var result = new byte[checked(plaintext.Length + 28)];
        RandomNumberGenerator.Fill(result.AsSpan(0, 12));
        var subkey = DeriveEnvelopeKey(key.Span, associatedData.Span);
        try
        {
            using var aes = new AesGcm(subkey, 16);
            aes.Encrypt(result.AsSpan(0, 12), plaintext.Span, result.AsSpan(12, plaintext.Length), result.AsSpan(result.Length - 16), associatedData.Span);
            return ValueTask.FromResult(result);
        }
        finally { CryptographicOperations.ZeroMemory(subkey); }
    }

    /// <inheritdoc />
    public override ValueTask<byte[]> OpenAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> envelope, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (key.Length != 32) throw new ArgumentException("Expected a 256-bit key.", nameof(key));
        if (envelope.Length < 28) throw new CryptographicException("Truncated blob envelope.");
        var result = new byte[envelope.Length - 28];
        var subkey = DeriveEnvelopeKey(key.Span, associatedData.Span);
        try
        {
            if (TryOpen(subkey, envelope.Span, associatedData.Span, result) || TryOpen(key.Span, envelope.Span, associatedData.Span, result))
            {
                return ValueTask.FromResult(result);
            }

            throw new AuthenticationTagMismatchException("The blob envelope failed authentication.");
        }
        catch { CryptographicOperations.ZeroMemory(result); throw; }
        finally { CryptographicOperations.ZeroMemory(subkey); }
    }

    // The derived key first (0.6.0 and later), then the key itself (envelopes written before B12).
    private static bool TryOpen(ReadOnlySpan<byte> key, ReadOnlySpan<byte> envelope, ReadOnlySpan<byte> associatedData, Span<byte> result)
    {
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(envelope[..12], envelope.Slice(12, result.Length), envelope[^16..], result, associatedData);
            return true;
        }
        catch (AuthenticationTagMismatchException)
        {
            return false;
        }
    }
}
