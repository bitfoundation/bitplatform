
namespace Bit.Bsync;

/// <summary>Extra account-owned resources, deleted after collection replicas in stable registration order.</summary>
/// <param name="Name">Stable resource identifier, unique across releases.</param>
/// <param name="StopAsync">Stops and joins active work before credentials change or deletion.</param>
/// <param name="DeleteAsync">Idempotently deletes only the supplied account's resources.</param>
public sealed record BsyncAccountResource(string Name, Func<BsyncAccountScope, CancellationToken, Task> StopAsync, Func<BsyncAccountScope, CancellationToken, Task> DeleteAsync)
{
    /// <summary>
    /// Inspects local workflows/transfers/other work without modifying it or requiring network access. Null reports unknown, so PreservePending refuses
    /// deletion. Empty cache/key-only resources may explicitly return (0,true). ExportPending must export all resources.
    /// </summary>
    public Func<BsyncAccountScope, CancellationToken, Task<BsyncAccountResourcePendingWork>>? InspectPendingAsync { get; init; }
}
