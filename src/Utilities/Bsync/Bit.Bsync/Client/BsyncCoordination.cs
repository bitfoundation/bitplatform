
namespace Bit.Bsync;

/// <summary>How a session joins a <see cref="BsyncCoordinator"/>.</summary>
/// <param name="Coordinator">The coordinator.</param>
/// <param name="Name">The collection's name, unique in the coordinator (also the name in multiplexed hints).</param>
/// <param name="Priority">Higher runs first when collections wait for a slot. Default 0.</param>
/// <param name="DependsOn">Collections whose pending changes upload before this one's (parents before children).</param>
public sealed record BsyncCoordination(BsyncCoordinator Coordinator, string Name, int Priority = 0, IReadOnlyList<string>? DependsOn = null);
