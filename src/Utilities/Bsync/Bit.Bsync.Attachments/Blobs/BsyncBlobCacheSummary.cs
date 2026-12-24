
namespace Bit.Bsync;

/// <summary>
/// The running accounting total (B2): the sum of every entry's <see cref="BsyncBlobCacheEntry.Bytes"/>, kept in the same
/// atomic write as each entry change, plus the bytes outside any entry (legacy, staging, retired) as last measured.
/// </summary>
internal sealed record BsyncBlobCacheSummary(int Schema, long Bytes, long Unaccounted, DateTimeOffset MeasuredUtc);
