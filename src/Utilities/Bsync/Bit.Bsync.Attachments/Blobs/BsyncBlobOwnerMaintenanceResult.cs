
namespace Bit.Bsync;

/// <summary>One bounded application-owner reconciliation page. Bytes are accounted payload bytes, not filesystem overhead.</summary>
/// <param name="ExaminedOwners">Application owners queried.</param>
/// <param name="ReleasedOwners">Proven retired owners removed (or removable in dry-run mode).</param>
/// <param name="UnknownOwners">Unrecognized owners retained.</param>
/// <param name="UnavailableOwners">Temporarily inaccessible owners retained.</param>
/// <param name="ProtectedBytes">Accounted bytes retained by at least one owner in the scanned page.</param>
/// <param name="Continuation">Last scanned hash, or null at the end.</param>
public sealed record BsyncBlobOwnerMaintenanceResult(int ExaminedOwners, int ReleasedOwners, int UnknownOwners, int UnavailableOwners, long ProtectedBytes, string? Continuation);
