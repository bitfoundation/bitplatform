namespace Bit.Bsync;

/// <summary>
/// Marks a cache that stores content as is: <see cref="IBsyncBlobCache.SizeAsync"/> plus
/// <see cref="IBsyncBlobCache.PartialLengthAsync"/> are the bytes it keeps for a hash, and nothing else grows with each write.
/// <see cref="BsyncManagedBlobCache"/> keeps a running total only over such a cache (B2); over a cache that adds per-write
/// overhead (encryption envelopes, chunk manifests) it measures every entry on each reservation as before. Implement it on
/// a cache of your own only when that holds.
/// </summary>
public interface IBsyncPlainBlobCache;
