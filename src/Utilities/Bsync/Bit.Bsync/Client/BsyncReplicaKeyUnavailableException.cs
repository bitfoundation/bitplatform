
namespace Bit.Bsync;

/// <summary>Host key provider can throw this from OpenReplica to report locked/unavailable keys without deleting data.</summary>
public sealed class BsyncReplicaKeyUnavailableException : Exception
{
    /// <summary>Creates an explicit key-access failure; do not include key bytes in the message.</summary>
    public BsyncReplicaKeyUnavailableException(bool locked) : base(locked ? "Local key access is locked." : "Local key is unavailable.") => Locked = locked;
    /// <summary>Whether the host can unlock the existing key.</summary>
    public bool Locked { get; }
}
