
namespace Bit.Bsync;

/// <summary>An execution lease whose loss cancels network work. Persistence writes must additionally use its fence.</summary>
public interface IBsyncExecutionLease : IAsyncDisposable
{
    /// <summary>Canceled when this owner must stop. In-flight requests can still complete and must be replay-safe.</summary>
    CancellationToken Lost { get; }
}
