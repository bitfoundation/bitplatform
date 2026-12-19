
namespace Bit.Bsync;

/// <summary>Optional provider contract for verified replacement through the ordinary partial-content operations.</summary>
/// <remarks>
/// Callers must serialize writers for the content identity. Appends must leave the existing object intact;
/// completion must verify the full hash before atomically replacing it, preserving already open readers.
/// Failed verification must retain the previous object. Providers without this capability are never automatically replaced.
/// </remarks>
public interface IBsyncBlobCacheReplacement : IBsyncBlobCache
{
    /// <summary>Whether this configured cache can safely replace existing content with a verified partial.</summary>
    bool SupportsVerifiedReplacement { get; }
}
