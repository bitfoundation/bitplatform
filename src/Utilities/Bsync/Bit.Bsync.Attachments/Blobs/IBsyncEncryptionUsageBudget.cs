
namespace Bit.Bsync;

/// <summary>
/// Host authority for aggregate AES-GCM invocation admission. Reservations must be durable, atomic and never
/// refunded after uncertain completion. Hosts sharing actual keys across devices must share this authority or
/// provision disjoint durable allocations whose total stays within their reviewed key-use policy.
/// </summary>
[Obsolete("Retired (B12): the built-in BsyncBlobEncryption implementations seal every envelope context with its own HKDF-derived subkey, so no invocation ledger is needed.")]
public interface IBsyncEncryptionUsageBudget
{
    /// <summary>Reserves one invocation for a domain-separated fingerprint of actual key bytes, not a key alias.</summary>
    Task ReserveAsync(string keyFingerprint, CancellationToken cancellationToken = default);
}
