
namespace Bit.Bsync;

/// <summary>Local readiness, distinct from synchronization completion or server acceptance.</summary>
public enum BsyncOfflinePackageReadiness
{
    /// <summary>No active revision exists.</summary>
    NoActiveRevision,
    /// <summary>A required item of the active revision is missing or corrupt.</summary>
    Incomplete,
    /// <summary>The active revision is locally complete; unseen server revisions remain unknown.</summary>
    ReadyFreshnessUnknown,
    /// <summary>The active revision is complete and a different revision is known locally.</summary>
    ReadyKnownOutdated,
}
