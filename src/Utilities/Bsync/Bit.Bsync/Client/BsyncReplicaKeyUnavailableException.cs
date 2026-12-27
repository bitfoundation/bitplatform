
namespace Bit.Bsync;

/// <summary>
/// What a host's key callback (a storage's <c>EncryptionKey</c>, or <c>OpenReplica</c>) throws when it cannot supply an
/// account's key now. No data is deleted. The session reports <see cref="BsyncState.Locked"/> when the key can be unlocked
/// (<see cref="Locked"/>) and <see cref="BsyncState.AttentionRequired"/> when it is gone, and rethrows it to the caller; the
/// next operation asks for the key again.
/// </summary>
public sealed class BsyncReplicaKeyUnavailableException : Exception
{
    /// <summary>Creates an explicit key-access failure; do not include key bytes in the message.</summary>
    public BsyncReplicaKeyUnavailableException(bool locked) : base(locked ? "Local key access is locked." : "Local key is unavailable.") => Locked = locked;
    /// <summary>Whether the host can unlock the existing key.</summary>
    public bool Locked { get; }
}
