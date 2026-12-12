namespace Bit.Bsync;

/// <summary>What a person must decide about (task C5).</summary>
public enum BsyncIssueKind
{
    /// <summary>A local change kept after a conflict: resolve or discard it.</summary>
    Conflict,

    /// <summary>A local change the server rejected: fix and retry it, or revert it.</summary>
    Rejected,

    /// <summary>A member of a dependency group parked because another member failed.</summary>
    Blocked,
}
