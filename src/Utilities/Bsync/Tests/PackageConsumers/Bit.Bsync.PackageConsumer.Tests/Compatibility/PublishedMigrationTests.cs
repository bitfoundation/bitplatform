using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.PackageConsumer.Tests;

/// <summary>
/// Orchestration metadata written by published 0.5.0 (packages, pins, partial blobs, pending intents) is upgraded in
/// place by the packed packages; afterwards the 0.5.0 reader refuses the store without changing a byte, and the new
/// reader still opens it. Both sides are separate published executables built only from packages.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class PublishedMigrationTests
{
    private const string Published = "0.5.0";
    private const string Consumer = "Tests/PackageConsumers/Bit.Bsync.PackageConsumer.Migration/Bit.Bsync.PackageConsumer.Migration.csproj";
    private const string Binary = "Bit.Bsync.PackageConsumer.Migration.dll";

    [TestMethod(DisplayName = "Published 0.5.0 metadata upgrades in place, and the 0.5.0 reader then refuses it unchanged")]
    [Timeout(1_200_000)]
    public async Task PublishedMetadataUpgradesAndOldReaderRefusesWithoutWriting()
    {
        var run = CompatibilityRun.Create("capabilities-migration");
        foreach (var (label, version, features) in new[] { ("old", Published, "false"), ("new", CompatibilityRun.PackageVersion, "true") })
        {
            await run.DotnetAsync(label + "-build", TimeSpan.FromMinutes(8),
                "publish", CompatibilityRun.Project(Consumer), "-c", "Release", "-o", Path.Combine(run.Directory, label),
                "-p:BsyncPackageVersion=" + version, "-p:BsyncNewFeatures=" + features,
                "-p:BaseIntermediateOutputPath=" + Path.Combine(run.Directory, label + "-obj") + Path.DirectorySeparatorChar,
                "-p:RestorePackagesPath=" + run.Packages,
                "--configfile", CompatibilityRun.NuGetConfig);
        }

        // The new executable runs exactly the packed assemblies, not a build from source.
        foreach (var package in new[] { "Bit.Bsync", "Bit.Bsync.Storage.Sqlite" })
        {
            var archive = Path.Combine(CompatibilityRun.Root, "artifacts", "packages", $"{package}.{CompatibilityRun.PackageVersion}.nupkg");
            using var zip = ZipFile.OpenRead(archive);
            await using var packed = zip.GetEntry($"lib/net10.0/{package}.dll")!.Open();
            Assert.AreEqual(Convert.ToHexStringLower(await SHA256.HashDataAsync(packed)),
                CompatibilityRun.Sha256(Path.Combine(run.Directory, "new", package + ".dll")), package);
        }

        var fixture = Path.Combine(run.Directory, "fixture");
        string Old() => Path.Combine(run.Directory, "old", Binary);
        string New() => Path.Combine(run.Directory, "new", Binary);

        await run.DotnetAsync("create", TimeSpan.FromMinutes(2), Old(), "create", fixture);
        CopyDirectory(fixture, Path.Combine(run.Directory, "published-fixture"));
        await run.DotnetAsync("upgrade", TimeSpan.FromMinutes(2), New(), "upgrade", fixture);
        var upgraded = CompatibilityRun.Digests(fixture);
        var refusal = await run.DotnetAsync("downgrade-refusal", TimeSpan.FromMinutes(2), Old(), "refuse", fixture);
        StringAssert.Contains(refusal, "refused");
        CollectionAssert.AreEquivalent(upgraded.ToList(), CompatibilityRun.Digests(fixture).ToList(), "The 0.5.0 reader changed the upgraded store.");
        await run.DotnetAsync("new-reader-recheck", TimeSpan.FromMinutes(2), New(), "upgrade", fixture);
    }

    private static void CopyDirectory(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination);
        }
    }
}
