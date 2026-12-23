
namespace Bit.Bsync;

/// <summary>
/// An execution lease whose loss cancels network work. Local writes that must be fenced use the built-in
/// <see cref="BsyncExecutionLease.Fence"/> with <see cref="IBsyncOrchestrationStore.TryWriteAsync"/> (ADR-052).
/// </summary>
public interface IBsyncExecutionLease : IAsyncDisposable
{
    /// <summary>Canceled when this owner must stop. In-flight requests can still complete and must be replay-safe.</summary>
    CancellationToken Lost { get; }
}
