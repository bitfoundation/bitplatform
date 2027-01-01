using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using System.Text.RegularExpressions;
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

    /// <summary>
    /// The demo names the package of a split's component by hand (ComponentCatalog), since reading it off the component's type
    /// would load the assembly its WebAssembly client downloads with the component's page: the names are checked here against
    /// the assemblies, and the client's project against the list of the splits.
    /// </summary>
    [TestMethod]
    public void TheDemoNamesThePackageOfEachComponentOfASplitAndLazyLoadsIt()
    {
        const string client = "Bit.BlazorUI.Demo.Client.Core";
        var catalog = SourceFiles.ReadFullPath(Path.Combine(SourceFiles.Root, "Demo", "Client", client, "Models", "ComponentCatalog.cs"));
        var listed = Regex.Matches(catalog, """\["(\w+)"\] = "(Bit\.BlazorUI\.Extras\.\w+)",""").Select(m => $"{m.Groups[1].Value} in {m.Groups[2].Value}").Order(StringComparer.Ordinal);

        var pages = Path.Combine(SourceFiles.Root, "Demo", "Client", client, "Pages", "Components", "Extras");
        var shipped = BitPackages.ExtrasSplits
            .SelectMany(split => Assembly.Load(split).GetExportedTypes()
                                         .Where(t => t.IsAssignableTo(typeof(ComponentBase)) && t.Name.StartsWith("Bit", StringComparison.Ordinal))
                                         .Select(t => t.Name[3..].Split('`')[0])
                                         .Where(name => Directory.Exists(Path.Combine(pages, name)))
                                         .Select(name => $"{name} in {split}"))
            .Distinct().Order(StringComparer.Ordinal);

        CollectionAssert.AreEqual(shipped.ToArray(), listed.ToArray(), "ComponentCatalog names another package than the component's.");

        var project = SourceFiles.ReadFullPath(Path.Combine(SourceFiles.Root, "Demo", "Client", "Bit.BlazorUI.Demo.Client.Web", "Bit.BlazorUI.Demo.Client.Web.csproj"));
        foreach (var split in BitPackages.ExtrasSplits)
        {
            StringAssert.Contains(project, $"<BlazorWebAssemblyLazyLoad Include=\"{split}.wasm\"", $"The demo's WebAssembly client downloads {split} as it starts.");
        }
    }

    /// <summary>
    /// An assembly of .NET only a split uses is downloaded as an app starts unless the app marks it beside the split, which the
    /// Trimming page and the demo's LazyPackages say for the two splits that compress: another one that starts to, or one that
    /// no longer does, changes what they say.
    /// </summary>
    [TestMethod]
    public void TheDataGridAndPdfSplitsAloneUseCompression()
    {
        const string compression = "System.IO.Compression";

        CollectionAssert.AreEquivalent(
            new[] { "Bit.BlazorUI.Extras.DataGrid", "Bit.BlazorUI.Extras.Pdf" },
            BitPackages.ExtrasSplits.Where(split => Assembly.Load(split).GetReferencedAssemblies().Any(a => a.Name == compression)).ToArray());
        Assert.IsFalse(typeof(BitComponentBase).Assembly.GetReferencedAssemblies().Any(a => a.Name == compression), "The core, which every app starts with, uses it.");

        var project = SourceFiles.ReadFullPath(Path.Combine(SourceFiles.Root, "Demo", "Client", "Bit.BlazorUI.Demo.Client.Web", "Bit.BlazorUI.Demo.Client.Web.csproj"));
        StringAssert.Contains(project, $"<BlazorWebAssemblyLazyLoad Include=\"{compression}.wasm\"", $"The demo's WebAssembly client downloads {compression} as it starts.");
    }

    /// <summary>
    /// The router reads every public type of the demo's assembly as the site starts, with its base type and interfaces, so one
    /// deriving from a type of a split - which the WebAssembly client has not downloaded by then - leaves every page blank.
    /// </summary>
    [TestMethod]
    public void NoPublicTypeOfTheDemoDerivesFromATypeOfASplit()
    {
        var lazy = BitPackages.ExtrasSplits.SelectMany(split => Assembly.Load(split).GetExportedTypes()).Select(t => t.Name.Split('`')[0]).ToHashSet(StringComparer.Ordinal);
        var sources = Path.Combine(SourceFiles.Root, "Demo", "Client", "Bit.BlazorUI.Demo.Client.Core");

        var derived = Directory.EnumerateFiles(sources, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".razor", StringComparison.Ordinal))
            // The samples are text the pages show, and the build's own folders are not the demo's sources.
            .Where(f => f.EndsWith(".samples.cs", StringComparison.Ordinal) is false && Path.GetRelativePath(sources, f).Split(Path.DirectorySeparatorChar)[0] is not ("obj" or "bin"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"^\s*(?:public\s+(?:sealed\s+|abstract\s+|partial\s+|readonly\s+)*(?:class|record|struct|interface)\s+[^:{;\r\n]+:|@(?:inherits|implements)\s)(?<bases>[^{;\r\n]+)", RegexOptions.Multiline)
                                  .SelectMany(m => Regex.Matches(m.Groups["bases"].Value, @"\w+"))
                                  .Where(name => lazy.Contains(name.Value))
                                  .Select(name => $"{Path.GetFileName(f)}: {name.Value}"))
            .ToArray();

        Assert.IsEmpty(derived, "Make the type private or internal: " + string.Join(", ", derived));
    }
}
