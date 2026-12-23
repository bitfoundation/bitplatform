
namespace Bit.Bsync;

/// <summary>Host execution capability, not a guarantee of delivery or frequency.</summary>
/// <param name="Headless">Can run without a live UI.</param>
/// <param name="NetworkConstraint">Can request network availability.</param>
/// <param name="ChargingConstraint">Can request charging.</param>
public sealed record BsyncBackgroundCapabilities(bool Headless, bool NetworkConstraint, bool ChargingConstraint);
