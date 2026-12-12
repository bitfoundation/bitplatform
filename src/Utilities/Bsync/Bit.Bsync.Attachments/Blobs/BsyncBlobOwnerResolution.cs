
namespace Bit.Bsync;

/// <summary>Host reconciliation of an immutable application pin identity; uncertainty always preserves content.</summary>
public enum BsyncBlobOwnerResolution
{
    /// <summary>The owner still needs the bytes.</summary>
    Live,
    /// <summary>The durable owner is permanently retired. Its identity must never be reused or pinned again.</summary>
    Released,
    /// <summary>The host cannot recognize the owner.</summary>
    Unknown,
    /// <summary>The authoritative owner registry is temporarily inaccessible.</summary>
    Unavailable,
}
