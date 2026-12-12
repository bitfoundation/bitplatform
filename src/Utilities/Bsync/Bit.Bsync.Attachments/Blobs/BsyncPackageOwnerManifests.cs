
namespace Bit.Bsync;

/// <summary>Reads a stored offline package manifest for owner checks; set by Bit.Bsync.Offline (D1).</summary>
internal static class BsyncPackageOwnerManifests
{
    /// <summary>The package id, revision and content hashes of a stored manifest, or null when it is not one.</summary>
    internal static Func<string, (string PackageId, string Revision, IReadOnlyList<string> Hashes)?>? Read { get; set; }
}
