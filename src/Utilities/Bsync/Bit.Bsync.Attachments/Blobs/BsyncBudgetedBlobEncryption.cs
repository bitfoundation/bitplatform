#pragma warning disable CS0618 // the retired ledger types refer to each other
using System.Security.Cryptography;

namespace Bit.Bsync;

/// <summary>
/// Applies invocation admission to any native/browser encryption provider. Share this decorator across chunks,
/// manifests, v1 envelopes and protected metadata using the same actual keys. Decryption consumes no invocation.
/// It does not own or dispose the wrapped provider or budget. Missing host-wide accounting is not inferred safe.
/// </summary>
[Obsolete("Retired (B12): the built-in BsyncBlobEncryption implementations seal every envelope context with its own HKDF-derived subkey, so no invocation ledger is needed.")]
public sealed class BsyncBudgetedBlobEncryption(BsyncBlobEncryption encryption, IBsyncEncryptionUsageBudget budget) : BsyncBlobEncryption
{
    private readonly BsyncBlobEncryption _encryption = encryption ?? throw new ArgumentNullException(nameof(encryption));
    private readonly IBsyncEncryptionUsageBudget _budget = budget ?? throw new ArgumentNullException(nameof(budget));

    /// <inheritdoc />
    public override async ValueTask<byte[]> SealAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> plaintext,
        ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (key.Length != 32) throw new ArgumentException("Expected a 256-bit key.", nameof(key));
        // Own the key across the admission await: caller mutation must not charge one key and use another.
        var copy = key.ToArray();
        try
        {
            var domain = "Bsync.encryption-use/v1\0"u8;
            var input = new byte[32 + domain.Length];
            domain.CopyTo(input);
            copy.CopyTo(input, domain.Length);
            string fingerprint;
            try { fingerprint = Convert.ToHexStringLower(SHA256.HashData(input)); }
            finally { CryptographicOperations.ZeroMemory(input); }
            await _budget.ReserveAsync(fingerprint, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return await _encryption.SealAsync(copy, plaintext, associatedData, cancellationToken).ConfigureAwait(false);
        }
        finally { CryptographicOperations.ZeroMemory(copy); }
    }

    /// <inheritdoc />
    public override ValueTask<byte[]> OpenAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> envelope,
        ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default) =>
        _encryption.OpenAsync(key, envelope, associatedData, cancellationToken);
}
