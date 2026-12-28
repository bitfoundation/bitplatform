using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Pins <see cref="BitPackages"/>, the one list of packages the contract tests read, to the packages in the source tree:
/// a package the list misses is one no contract test reads, and nothing else would say so.
/// </summary>
[TestClass]
public sealed class BitPackagesTests
{
    [TestMethod]
    public void EveryPackageSplitOutOfExtrasShouldBeListed()
    {
        // Filtered by name as well: on Windows the pattern also matches Bit.BlazorUI.Extras itself, ".*" matching an
        // empty extension there.
        var folders = Directory.EnumerateDirectories(SourceFiles.Root, BitPackages.Extras + ".*")
                               .Select(Path.GetFileName)
                               .Where(name => name!.StartsWith(BitPackages.Extras + ".", StringComparison.Ordinal))
                               .Where(name => File.Exists(SourceFiles.GetPath(name!, name + ".csproj")))
                               .Order(StringComparer.Ordinal)
                               .ToArray();

        CollectionAssert.AreEqual(folders, BitPackages.ExtrasSplits.Order(StringComparer.Ordinal).ToArray(),
                                  "BitPackages.ExtrasSplits lists the Bit.BlazorUI.Extras.* projects beside Bit.BlazorUI.Extras, and only them.");
    }

    [TestMethod]
    public void EveryListedPackageShouldHaveItsProjectAndLoad()
    {
        foreach (var package in BitPackages.ComponentsAndLegacy.Append(BitPackages.Assets))
        {
            Assert.IsTrue(File.Exists(SourceFiles.GetPath(package, package + ".csproj")), $"No project of {package} where SourceFiles reads it.");
            Assert.AreEqual(package, Assembly.Load(package).GetName().Name, $"The test project does not reference {package}.");
        }
    }
}
