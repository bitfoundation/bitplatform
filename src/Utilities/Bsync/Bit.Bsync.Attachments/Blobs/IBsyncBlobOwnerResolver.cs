
namespace Bit.Bsync;

/// <summary>Bounded host lookup. Released is permanent, backed by durable retirement; time/lease expiry alone is insufficient.</summary>
public interface IBsyncBlobOwnerResolver
{
    /// <summary>Resolves an app/ pin without holding cache metadata locks. Never return Released for a reusable identity.</summary>
    ValueTask<BsyncBlobOwnerResolution> ResolveAsync(string sha256, string owner, CancellationToken cancellationToken = default);
}
