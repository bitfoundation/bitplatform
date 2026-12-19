
namespace Bit.Bsync;

/// <summary>Authenticated chunk scrub state; this does not recompute the full plaintext SHA-256.</summary>
public enum BsyncChunkScrubStatus
{
    /// <summary>The complete object is absent.</summary>
    Missing,
    /// <summary>The invocation expired or could not fit the next chunk; persisted progress is retained.</summary>
    Deferred,
    /// <summary>All chunks in the sealed manifest have authenticated over this scan's successive invocations.</summary>
    Complete,
}
