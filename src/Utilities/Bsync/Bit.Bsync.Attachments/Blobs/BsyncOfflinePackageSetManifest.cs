
namespace Bit.Bsync;

/// <summary>Immutable flat root with 1..32 children. Schema 1 requires all children; schema 2 permits optional children. Nested sets are not supported.</summary>
public sealed record BsyncOfflinePackageSetManifest(int SchemaVersion, string SetId, string Revision,
    DateTimeOffset? PublishedUtc, BsyncOfflinePackageSetChild[] Children);
