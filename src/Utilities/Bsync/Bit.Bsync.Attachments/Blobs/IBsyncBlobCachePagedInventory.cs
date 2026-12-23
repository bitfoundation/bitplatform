namespace Bit.Bsync;

/// <summary>Optional bounded inventory of complete logical objects. Pages are ordinal, not a stable snapshot.</summary>
public interface IBsyncBlobCachePagedInventory
{
    /// <summary>Returns at most limit identities after the last returned hash, or an empty list at end. Limit is 1..1000.</summary>
    Task<IReadOnlyList<string>> ListCompletedPageAsync(string? afterHash = null, int limit = 100, CancellationToken cancellationToken = default);
}
