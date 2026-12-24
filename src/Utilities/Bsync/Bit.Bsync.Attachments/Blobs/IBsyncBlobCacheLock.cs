namespace Bit.Bsync;

/// <summary>
/// Non-expiring mutual exclusion for a cache's physical operations. Every process/tab using a managed cache must use
/// the same lock namespace. Ownership ends only on disposal or process/context termination, never by a timer.
/// </summary>
public interface IBsyncBlobCacheLock
{
    /// <summary>Acquires a named exclusive lock: lowercase SHA-256, "metadata", or "lifetime-" plus a unique 64-digit lowercase hex token that is never reused.</summary>
    ValueTask<IAsyncDisposable> AcquireAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Acquires immediately or returns null. Providers without a nonblocking probe conservatively return null.</summary>
    ValueTask<IAsyncDisposable?> TryAcquireAsync(string name, CancellationToken cancellationToken = default) => ValueTask.FromResult<IAsyncDisposable?>(null);
}
