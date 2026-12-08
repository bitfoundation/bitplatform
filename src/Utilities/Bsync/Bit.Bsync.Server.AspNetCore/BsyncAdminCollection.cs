
namespace Bit.Bsync;

/// <summary>A collection's state in the admin API (O2).</summary>
/// <param name="Name">The collection name.</param>
/// <param name="Epoch">The authority's epoch, if it reports one.</param>
/// <param name="Feeds">The state of each scope's feed.</param>
public sealed record BsyncAdminCollection(string Name, string? Epoch, IReadOnlyList<BsyncFeedState> Feeds);
