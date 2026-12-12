namespace Bit.Bsync;

/// <summary>Optional physical payload inventory required for managed capacity accounting.</summary>
public interface IBsyncBlobCacheInventory
{
    /// <summary>Total stored payload bytes including complete objects, partials and abandoned import staging. Excludes filesystem/database overhead.</summary>
    Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default);
}
