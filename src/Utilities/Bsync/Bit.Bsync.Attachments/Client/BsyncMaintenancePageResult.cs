
namespace Bit.Bsync;

/// <summary>A replayable page result. An interrupted page must be safe to repeat from its previous cursor.</summary>
/// <param name="Items">Units examined, including protected units.</param>
/// <param name="Bytes">Accounted bytes charged against the request.</param>
/// <param name="Continuation">Next cursor; null completes this step's current scan.</param>
/// <param name="RequiresLargerBudget">The next indivisible unit exceeds the remaining item/byte allowance; no work was done on that unit.</param>
public sealed record BsyncMaintenancePageResult(int Items, long Bytes, string? Continuation, bool RequiresLargerBudget = false);
