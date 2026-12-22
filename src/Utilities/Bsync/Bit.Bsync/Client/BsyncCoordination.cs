
namespace Bit.Bsync;

/// <summary>How a session joins a <see cref="BsyncCoordinator"/>.</summary>
/// <param name="Coordinator">The coordinator.</param>
/// <param name="Name">The collection's name, unique in the coordinator (also the name in multiplexed hints).</param>
/// <param name="Priority">Higher runs first when collections wait for a slot. Default 0.</param>
/// <param name="DependsOn">
/// Collections (coordinated before this one) whose pending changes are uploaded before this one's, parents before children,
/// best effort: before each of this collection's runs, a parent that reports pending changes syncs first, but a parent change
/// that cannot upload now (held back by <see cref="BsyncOptions{TDocument}.ReadyToPush"/>, deferred by the server, or failing)
/// does not hold this collection's changes back. A server that needs the parent should answer the child
/// <see cref="BsyncWriteDecision{TDocument}.RetryLater(string, string)"/> with <see cref="BsyncPushErrorCodes.DependencyMissing"/>,
/// so the child is retried rather than rejected.
/// </param>
public sealed record BsyncCoordination(BsyncCoordinator Coordinator, string Name, int Priority = 0, IReadOnlyList<string>? DependsOn = null);
