using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Pins the library's one definition of what can hold the focus - Utils.focusableSelector with isFocusable and the
/// helpers built on it - which the initial focus, every focus trap and every script that hands the focus on asks.
/// Bit.BlazorUI.Extras and Bit.BlazorUI.AI call the core members through the ambient declaration of their
/// Scripts/BitBlazorUI.d.ts, which nothing compiles against the core script; these tests fail when a member declared
/// there is no longer in Utils, and when a script declares a focusable selector of its own again, which a fix to the
/// shared one would not reach. The same holds for Utils.isInteractive, the one definition of what a click activates.
/// </summary>
[TestClass]
public sealed class BitFocusablesContractTests
{
    public static IEnumerable<object[]> OverCore => BitPackages.Rows(BitPackages.OverCore);

    [TestMethod]
    [DynamicData(nameof(OverCore))]
    public void EveryMemberAPackageDeclaresShouldBeInTheCoreUtils(string project)
    {
        // The core namespace is spread over a file per feature (Utils.ts, Utils.Focus.ts, ...), each of which adds its
        // members to the one BitBlazorUI.Utils.
        var core = SourceFiles.ReadUtilsScripts();
        var declaration = SourceFiles.Read(project, "Scripts", "BitBlazorUI.d.ts");

        var utils = Regex.Match(declaration, @"namespace BitBlazorUI\.Utils \{(?<members>.*?)\n\}", RegexOptions.Singleline);

        Assert.IsTrue(utils.Success, "The Utils namespace was not found in BitBlazorUI.d.ts.");

        var declared = Regex.Matches(utils.Groups["members"].Value, @"\b(?:function|const|let)\s+(?<name>\w+)")
                            .Select(m => m.Groups["name"].Value)
                            .ToList();

        Assert.AreNotEqual(0, declared.Count, "BitBlazorUI.d.ts declares no member of Utils.");

        var missing = declared.Where(name => Regex.IsMatch(core, $@"\bexport\s+(?:async\s+)?(?:function|const|let)\s+{name}\b") is false).ToList();

        Assert.AreEqual(0, missing.Count,
            $"BitBlazorUI.d.ts declares members the core Utils exports no function or value for: {string.Join(", ", missing)}");
    }

    [TestMethod]
    public void NoOtherScriptShouldDeclareAFocusableSelectorOfItsOwn()
    {
        var shared = SourceFiles.GetPath("Bit.BlazorUI", "Scripts", "Utils.Focus.ts");

        // A list of what can hold the focus names the elements a tabindex makes focusable; no other selector does.
        var copies = BitPackages.Components
            .SelectMany(project => Directory.EnumerateFiles(SourceFiles.GetDirectory(project), "*.ts", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".d.ts", StringComparison.Ordinal) is false)
            .Where(file => file.Split(Path.DirectorySeparatorChar).Any(part => part is "node_modules" or "wwwroot" or "bin" or "obj") is false)
            .Where(file => string.Equals(Path.GetFullPath(file), Path.GetFullPath(shared), StringComparison.OrdinalIgnoreCase) is false)
            .Where(file => Regex.IsMatch(SourceFiles.ReadFullPath(file), @"['""`][^'""`\n]*\[tabindex\][^'""`\n]*['""`]"))
            .Select(file => Path.GetRelativePath(SourceFiles.Root, file))
            .ToList();

        Assert.AreEqual(0, copies.Count,
            $"These scripts declare a focusable selector of their own; ask BitBlazorUI.Utils instead: {string.Join(", ", copies)}");
    }

    // Utils.isInteractive is the one answer to "is a click on this element the element's own" - a drag surface and the
    // cells and rows of BitDataGrid ask it, and data-bit-interactive overrides it for all of them alike.
    [TestMethod]
    public void NoOtherScriptShouldDeclareAnInteractiveSelectorOfItsOwn()
    {
        var shared = SourceFiles.GetPath("Bit.BlazorUI", "Scripts", "Utils.Interactive.ts");

        // A list of what a click activates names the ARIA button; the lists of what consumes a key do not.
        var copies = BitPackages.Components
            .SelectMany(project => Directory.EnumerateFiles(SourceFiles.GetDirectory(project), "*.ts", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".d.ts", StringComparison.Ordinal) is false)
            .Where(file => file.Split(Path.DirectorySeparatorChar).Any(part => part is "node_modules" or "wwwroot" or "bin" or "obj") is false)
            .Where(file => string.Equals(Path.GetFullPath(file), Path.GetFullPath(shared), StringComparison.OrdinalIgnoreCase) is false)
            .Where(file => Regex.IsMatch(SourceFiles.ReadFullPath(file), @"['""`][^'""`\n]*\[role=\\?[""']?button\\?[""']?\][^'""`\n]*['""`]"))
            .Select(file => Path.GetRelativePath(SourceFiles.Root, file))
            .ToList();

        Assert.AreEqual(0, copies.Count,
            $"These scripts declare a selector of interactive elements of their own; ask BitBlazorUI.Utils.isInteractive instead: {string.Join(", ", copies)}");
    }
}
