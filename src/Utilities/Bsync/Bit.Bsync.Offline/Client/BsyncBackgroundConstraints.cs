
namespace Bit.Bsync;

/// <summary>Constraints requested from the host; unsupported constraints must be reported, never silently promised.</summary>
/// <param name="RequiresNetwork">Wait for network when the host supports it.</param>
/// <param name="RequiresCharging">Wait for charging when the host supports it.</param>
public sealed record BsyncBackgroundConstraints(bool RequiresNetwork = true, bool RequiresCharging = false);
