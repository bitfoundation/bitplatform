using System.Text.Json;

namespace Bit.Bsync;

/// <summary>Registers how blob maintenance reads package manifests when this assembly loads (D1).</summary>
internal static class BsyncPackageOwnerRegistration
{
#pragma warning disable CA2255 // A library registers its own reader for a lower layer's maintenance; nothing else runs.
    [System.Runtime.CompilerServices.ModuleInitializer]
#pragma warning restore CA2255
    internal static void Register() => BsyncPackageOwnerManifests.Read = static payload =>
    {
        var manifest = JsonSerializer.Deserialize(payload, BsyncPackageJson.Default.BsyncOfflinePackageManifest);
        if (manifest is null)
        {
            return null;
        }

        BsyncOfflinePackageManager.Validate(manifest);
        return (manifest.PackageId, manifest.Revision, [.. manifest.Items.Select(i => i.Sha256)]);
    };
}
