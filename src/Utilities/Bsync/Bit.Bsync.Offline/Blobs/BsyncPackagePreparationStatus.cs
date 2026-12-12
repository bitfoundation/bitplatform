
namespace Bit.Bsync;

/// <summary>Fresh bounded verification of the latest candidate, separate from active-revision readiness.</summary>
/// <param name="PackageId">Package identity.</param>
/// <param name="Revision">Latest staged candidate.</param>
/// <param name="RequiredContentComplete">True when required candidate bytes are verified; does not imply activation.</param>
/// <param name="BytesRemaining">Full byte sizes of distinct missing required hashes; excludes optional content and does not discount unverified partials.</param>
/// <param name="Issues">Missing required/optional items and resumable job outcomes.</param>
/// <param name="VerifiedUtc">Observation time. Concurrent transfer state can change afterwards.</param>
public sealed record BsyncPackagePreparationStatus(string PackageId, string Revision, bool RequiredContentComplete, long BytesRemaining,
    BsyncPackagePreparationIssue[] Issues, DateTimeOffset VerifiedUtc);
