
namespace Bit.Bsync;

/// <summary>Durable pin ownership and accounted bytes, including partially written/reserved content.</summary>
/// <param name="SchemaVersion">Metadata schema.</param>
/// <param name="Bytes">Conservative accounted byte count.</param>
/// <param name="LastAccessUtc">Deterministic LRU ordering; hash breaks ties.</param>
/// <param name="Owners">Stable owners, not a mutable reference count. Owners survive restart until explicitly released.</param>
public sealed record BsyncBlobCacheEntry(int SchemaVersion, long Bytes, DateTimeOffset LastAccessUtc, string[] Owners);
