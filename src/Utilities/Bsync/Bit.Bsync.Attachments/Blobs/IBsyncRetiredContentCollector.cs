namespace Bit.Bsync;

/// <summary>
/// A cache that keeps replaced content until its last reader released it (as <see cref="BsyncFileBlobCache"/> does after
/// a verified replacement): <see cref="BsyncManagedBlobCache"/> asks it to reclaim such content before each reservation
/// and during <see cref="BsyncManagedBlobCache.ReconcileAsync"/>. Retired bytes must stay in the cache's physical inventory
/// until they are reclaimed.
/// </summary>
public interface IBsyncRetiredContentCollector
{
    /// <summary>
    /// Reclaims at most <paramref name="limit"/> retired objects that no reader holds any more, continuing where the previous
    /// call stopped; returns the bytes removed. Content a reader still holds stays for a later call.
    /// </summary>
    Task<long> CollectRetiredAsync(int limit = 128, CancellationToken cancellationToken = default);
}
