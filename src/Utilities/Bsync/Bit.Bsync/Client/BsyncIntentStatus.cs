
namespace Bit.Bsync;

/// <summary>Independent observations; transport Synced must never be interpreted as business success.</summary>
/// <param name="LocallyPersisted">True only after the ordinary replica save completed durably.</param>
/// <param name="Transport">Ordinary replica status, or null if not available.</param>
/// <param name="Execution">Server-owned execution observation, or null if unknown.</param>
public sealed record BsyncIntentStatus(bool LocallyPersisted, BsyncItemStatus? Transport, BsyncIntentExecutionResult? Execution);
