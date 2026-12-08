
namespace Bit.Bsync;

/// <summary>One cooperative maintenance page. Providers must enforce limits before destructive work.</summary>
/// <param name="Continuation">Provider-specific durable cursor, or null to start.</param>
/// <param name="MaximumItems">Maximum units of work; each step documents its unit.</param>
/// <param name="MaximumBytes">Maximum accounted bytes examined/affected, as documented by the step; excludes runtime overhead.</param>
/// <param name="DryRun">Observe only: no data changes or durable checkpoint updates.</param>
public sealed record BsyncMaintenancePageRequest(string? Continuation, int MaximumItems, long MaximumBytes, bool DryRun);
