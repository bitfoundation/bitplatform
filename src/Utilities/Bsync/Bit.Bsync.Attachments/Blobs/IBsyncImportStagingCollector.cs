namespace Bit.Bsync;

/// <summary>
/// A cache whose imports stage bytes under a private name that a crash can leave behind (B6):
/// <see cref="BsyncManagedBlobCache"/> asks it to collect them during maintenance.
/// </summary>
public interface IBsyncImportStagingCollector
{
    /// <summary>Removes at most <paramref name="limit"/> staged imports idle for <paramref name="minimumAge"/>; returns the bytes removed.</summary>
    Task<long> CollectAbandonedImportsAsync(TimeSpan minimumAge, int limit = 128, CancellationToken cancellationToken = default);
}
