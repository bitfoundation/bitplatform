
namespace Bit.Bsync;

/// <summary>Result of checking one bounded manifest's content.</summary>
/// <param name="PackageId">Package identity.</param>
/// <param name="ActiveRevision">Active pointer, if any.</param>
/// <param name="LatestKnownRevision">Last staged publisher revision, if any.</param>
/// <param name="Readiness">Completeness of the active revision.</param>
/// <param name="MissingRequired">Unavailable required item IDs of the checked revision.</param>
/// <param name="MissingOptional">Unavailable optional item IDs.</param>
/// <param name="BytesRemaining">Bytes required to repair missing required content.</param>
/// <param name="VerifiedUtc">Time of this local verification.</param>
public sealed record BsyncOfflinePackageStatus(string PackageId, string? ActiveRevision, string? LatestKnownRevision,
    BsyncOfflinePackageReadiness Readiness, string[] MissingRequired, string[] MissingOptional, long BytesRemaining, DateTimeOffset VerifiedUtc);
