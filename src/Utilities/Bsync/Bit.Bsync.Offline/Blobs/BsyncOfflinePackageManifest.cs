
namespace Bit.Bsync;

/// <summary>Publisher-created coherent immutable content revision. Collection checkpoints are not a global snapshot.</summary>
/// <param name="SchemaVersion">Manifest format; currently 1.</param>
/// <param name="PackageId">Package identity.</param>
/// <param name="Revision">Opaque immutable revision identity.</param>
/// <param name="PublishedUtc">Publisher freshness evidence, not proof that no newer revision exists.</param>
/// <param name="Items">At most 256 uniquely named items.</param>
public sealed record BsyncOfflinePackageManifest(int SchemaVersion, string PackageId, string Revision, DateTimeOffset? PublishedUtc, BsyncOfflinePackageItem[] Items);
