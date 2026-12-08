using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// B12: every envelope context is sealed with its own HKDF-derived subkey, so the random-nonce limit applies per context
/// and no invocation ledger is needed; envelopes sealed with the key itself (before 0.6.0) still open.
/// </summary>
[TestClass]
public sealed class BlobEnvelopeKeyTests
{
    private static readonly byte[] Key = [.. Enumerable.Range(0, 32).Select(i => (byte)i)];

    [TestMethod(DisplayName = "B12: the envelope key is HKDF-SHA256(key, info = \"Bsync.blob-envelope/2\\0\" || SHA-256(aad)), as computed independently")]
    public void DerivationMatchesIndependentVector() =>
        // Computed with Python's hmac/hashlib (RFC 5869 with an empty salt), not with this library.
        Assert.AreEqual(
            "9d3610b34c432003b936b84f9e444bbbc034ce683c5ae1598d83f3f6c1333769",
            Convert.ToHexStringLower(BsyncBlobEncryption.DeriveEnvelopeKey(Key, "abc"u8)));

    [TestMethod(DisplayName = "B12: a sealed envelope uses the derived key, not the key itself, and each context has its own key")]
    public async Task SealUsesTheDerivedKey()
    {
        var crypto = new BsyncPlatformBlobEncryption();
        byte[] aad = [1, 2, 3];
        var envelope = await crypto.SealAsync(Key, "secret"u8.ToArray(), aad);

        Assert.AreSequenceEqual("secret"u8.ToArray(), Open(BsyncBlobEncryption.DeriveEnvelopeKey(Key, aad), envelope, aad));
        Assert.Throws<CryptographicException>(() => Open(Key, envelope, aad));
        Assert.AreNotSequenceEqual(BsyncBlobEncryption.DeriveEnvelopeKey(Key, [1, 2, 3]), BsyncBlobEncryption.DeriveEnvelopeKey(Key, [1, 2, 4]));
        Assert.AreSequenceEqual("secret"u8.ToArray(), await crypto.OpenAsync(Key, envelope, aad));
    }

    [TestMethod(DisplayName = "B12: an envelope sealed with the key itself (before 0.6.0) still opens; a tampered one opens with neither key")]
    public async Task LegacyEnvelopesOpen()
    {
        var crypto = new BsyncPlatformBlobEncryption();
        byte[] aad = [9];
        var legacy = new byte[28 + 5];
        RandomNumberGenerator.Fill(legacy.AsSpan(0, 12));
        using (var aes = new AesGcm(Key, 16))
        {
            aes.Encrypt(legacy.AsSpan(0, 12), "older"u8, legacy.AsSpan(12, 5), legacy.AsSpan(legacy.Length - 16), aad);
        }

        Assert.AreSequenceEqual("older"u8.ToArray(), await crypto.OpenAsync(Key, legacy, aad));
        legacy[14] ^= 1;
        await Assert.ThrowsAsync<CryptographicException>(async () => await crypto.OpenAsync(Key, legacy, aad));
    }

    private static byte[] Open(byte[] key, byte[] envelope, byte[] aad)
    {
        var plaintext = new byte[envelope.Length - 28];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(envelope.AsSpan(0, 12), envelope.AsSpan(12, plaintext.Length), envelope.AsSpan(envelope.Length - 16), plaintext, aad);
        return plaintext;
    }
}
