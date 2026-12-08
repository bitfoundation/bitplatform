
namespace Bit.Bsync;

/// <summary>Content-free summary of a bounded invocation; counts describe completed callbacks, not an atomic store snapshot.</summary>
/// <param name="Outcome">Stop reason.</param>
/// <param name="Items">Units reported by completed callbacks.</param>
/// <param name="Bytes">Accounted bytes reported by completed callbacks.</param>
/// <param name="Pages">Completed callbacks.</param>
public sealed record BsyncAccountMaintenanceResult(BsyncMaintenanceOutcome Outcome, int Items, long Bytes, int Pages);
