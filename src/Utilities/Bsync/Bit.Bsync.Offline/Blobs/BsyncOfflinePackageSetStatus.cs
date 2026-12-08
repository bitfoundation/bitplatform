
namespace Bit.Bsync;

/// <summary>Fresh local verification of the latest known root, with active-root repair status reported separately. Completeness never asserts absence of newer server publications.</summary>
public sealed record BsyncOfflinePackageSetStatus(string SetId, string? ActiveRevision, string? LatestKnownRevision,
    BsyncPackageSetMissingItem[] MissingRequired, long BytesRemaining, DateTimeOffset VerifiedUtc)
{
    /// <summary>Missing content in the currently active root, including externally evicted or corrupted bytes.</summary>
    public BsyncPackageSetMissingItem[] ActiveMissingRequired { get; init; } = [];
    /// <summary>Candidate optional-child failures; these never contribute to required bytes remaining.</summary>
    public BsyncPackageSetOptionalFailure[] OptionalFailures { get; init; } = [];
    /// <summary>Optional-child failures in the active revision, observed separately from the candidate.</summary>
    public BsyncPackageSetOptionalFailure[] ActiveOptionalFailures { get; init; } = [];
}
