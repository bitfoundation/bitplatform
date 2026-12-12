
namespace Bit.Bsync;

/// <summary>Host inspection of additional account work. Known=false preserves uncertainty; Pending must be nonnegative.</summary>
/// <param name="Pending">Count of work requiring preservation or a decision.</param>
/// <param name="Known">Whether the host established the complete count.</param>
public sealed record BsyncAccountResourcePendingWork(long Pending, bool Known = true);
