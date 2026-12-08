namespace Bit.Bsync;

/// <summary>
/// Physical account lifetime exclusion. Shared access permits concurrent local replicas; exclusive access is required
/// for deletion/migration. Every participant must use the same namespace outside deleted account resources. Ownership
/// never expires while resources are open; release after closing all resources or on process/context termination.
/// </summary>
public interface IBsyncAccountResourceLock
{
    /// <summary>Acquires immediately or returns null. Exclusive access conflicts with all holders; shared holders coexist.</summary>
    ValueTask<IAsyncDisposable?> TryAcquireAsync(BsyncAccountScope account, bool exclusive, CancellationToken cancellationToken = default);
}
