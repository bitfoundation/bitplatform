
namespace Bit.Bsync;

/// <summary>One bounded reconciliation page; continue until Continuation is null, then periodically repeat the scan.</summary>
/// <param name="Examined">Logical records examined.</param>
/// <param name="AccountedBytes">Conservative payload bytes for this page, not a whole-cache total.</param>
/// <param name="Continuation">Opaque continuation for the next page, or null when both inventories are exhausted.</param>
public sealed record BsyncBlobReconciliationResult(int Examined, long AccountedBytes, string? Continuation);
