
namespace Bit.Bsync;

/// <summary>One exclusive-account cache owner reconciliation page. Unknown owners and uncertain records are preserved.</summary>
/// <param name="Progress">Record-count and conservative cache-byte charge for the maintenance runner.</param>
/// <param name="ReleasedOwners">Proven abandoned pins removed, or removable during dry run.</param>
/// <param name="RetainedOwners">Pins still required or conservatively preserved.</param>
/// <param name="UnknownOwners">Subset retained because the owner or supporting record cannot be interpreted safely.</param>
/// <param name="Conflicts">Records changed by a nonparticipating writer and left unchanged.</param>
public sealed record BsyncBlobBuiltInMaintenanceResult(BsyncMaintenancePageResult Progress, int ReleasedOwners, int RetainedOwners, int UnknownOwners, int Conflicts);
