using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Bit.BlazorUI.Build;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Trimming;

/// <summary>
/// The fluent icon set of Bit.BlazorUI.Icons (styles/bit.blazorui.icons.fluent.css): its rules re-draw BitIconName icons, every one bit BlazorUI's components draw among them,
/// inside bit-icons="fluent" alone, its font holds exactly the glyphs they draw, and a publish can cut it down on .NET.
/// </summary>
/// <remarks>
/// ServerAppTrimmingTests in Bit.BlazorUI.Tests.Trimming publishes an app drawing these icons and reads what came out.
/// </remarks>
[TestClass]
public sealed class BitFluentIconsTests
{
    private const string Package = BitIconStylesheets.Package;

    private const string SetName = "fluent";

    private static readonly Lazy<PackageAssets> Assets = new(() => BitIconStylesheets.Assets);

    private static readonly Lazy<Dictionary<string, string>> Rules = new(() => AssetComposer.ReadGlyphs(Assets.Value, Set).Rules.ToDictionary(r => r.Key, r => r.Value));

    private static readonly Lazy<byte[]> FontBytes = new(() => File.ReadAllBytes(SourceFiles.GetPath(Package, "wwwroot", Set.Font!.Replace('/', Path.DirectorySeparatorChar))));

    private static readonly Lazy<TrueTypeFont> Font = new(() => Woff2.Read(FontBytes.Value));

    private static IconSet Set => BitIconStylesheets.Set(BitIconStylesheets.Of(SetName));

    [TestMethod]
    public void EveryIconItDrawsShouldBeABitIconName()
    {
        var icons = BitIconStylesheets.Assets;
        var names = AssetComposer.ReadGlyphs(icons, BitIconStylesheets.Set(BitIconStylesheets.Fabric)).Rules.Select(r => r.Key).ToHashSet();

        Assert.AreEqual("bit-icon--", Set.ClassPrefix);
        CollectionAssert.AreEqual(Array.Empty<string>(), Rules.Value.Keys.Where(n => names.Contains(n) is false).ToList(), "These are no BitIconName.");
        Assert.IsGreaterThan(300, Rules.Value.Count);
    }

    [TestMethod]
    [DataRow("Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss", "bit-icon--")]
    [DataRow("Bit.BlazorUI.Extras/Styles/fabric.mdl2.bit.blazoui.extras.scss", "bit-icon-ex--")]
    [DataRow("Bit.BlazorUI.AI/Styles/fabric.mdl2.bit.blazoui.ai.scss", "bit-icon-ai--")]
    public void EveryIconTheComponentsDrawShouldBeDrawnByItsFluentGlyph(string subset, string glyphClass)
    {
        // Each package's own glyphs are the ones its components draw, by the class of that subset (bit-icon-ex--Copy).
        var stylesheet = SourceFiles.Read(subset.Split('/'));
        var drawn = Regex.Matches(stylesheet, $@"\.{Regex.Escape(glyphClass)}(?<name>[A-Za-z0-9_]+)::before").Select(m => m.Groups["name"].Value).ToList();
        Assert.AreNotEqual(0, drawn.Count, $"{subset} has no .{glyphClass}Name rule.");

        var missing = drawn.Where(name => Rules.Value.TryGetValue(name, out var rule) is false || rule.Contains($" .{glyphClass}{name}::before", StringComparison.Ordinal) is false).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), missing, $"Drawn by the components through {subset} but not re-drawn by {Set.Bundle}.");
    }

    [TestMethod]
    public void EveryIconBitFabricNamesShouldBeDrawnByItsFluentGlyph()
    {
        // bit Fabric's pages draw this set, and a name it leaves out stays Fabric MDL2 beside the others: larger, in another stroke.
        string[] names =
        [
            "AccessibilityChecker", "AreaChart", "BarChart4", "BlockContact", "Blog", "BranchCommit", "BrowserTab", "Brush",
            "ButtonControl", "CityNext", "CommandPrompt", "CompanyDirectory", "ConstructionCone", "ConstructionConeSolid",
            "DesktopScreenshot", "Documentation", "Education", "FieldReadOnly", "Lifesaver", "MailCheck", "NewFolder", "NUIFace",
            "PieDouble", "PlayResume", "PostUpdate", "Preview", "ProductRelease", "ProjectCollection", "Relationship",
            "ServerProcesses", "ShieldAlert", "ShowGrid", "SiteScan", "StatusErrorFull", "SwitchUser", "SyncStatus", "Task",
            "TaskManager", "ThisPC", "TimelineMatrixView", "UnknownSolid", "UserRemove", "VerifiedBrand",
        ];

        var missing = names.Where(name => Rules.Value.ContainsKey(name) is false).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), missing, $"bit Fabric names these and {Set.Bundle} leaves them in Fabric MDL2.");
    }

    [TestMethod]
    [DataRow("ErrorBadge", "dismiss_circle")]
    [DataRow("ReadingMode", "book_open")]
    [DataRow("Permissions", "key")]
    [DataRow("Diamond", "premium")]
    public void AnIconWhoseFluentNamesakeMeansSomethingElseShouldBeMappedToTheGlyphOfItsMeaning(string name, string glyph)
    {
        // A circled x, an open book, a key and a gem in Fabric MDL2; Fluent's own diamond is a rhombus.
        StringAssert.Matches(SourceFiles.Read(Package, "update-icons", "fluent.mjs"), new Regex($@"\b{name}: '{glyph}'"), $"{name} is not mapped to {glyph}.");
    }

    [TestMethod]
    public void AnErrorBadgeShouldBeTheOutlineOfStatusErrorFullAndNotTheGlyphOfError()
    {
        // ErrorBadge is a circled x and Error a circled !, StatusErrorFull the filled x.
        var badge = IconFontSubsetter.Codepoints(Rules.Value["ErrorBadge"]);

        Assert.AreEqual(badge[1], IconFontSubsetter.Codepoints(Rules.Value["StatusErrorFull"]).Single());
        CollectionAssert.AreEqual(Array.Empty<int>(), badge.Intersect(IconFontSubsetter.Codepoints(Rules.Value["Error"])).ToList(), "ErrorBadge is drawn as Error.");
    }

    [TestMethod]
    public void EveryRuleShouldApplyInsideBitIconsFluentAloneAndTheFilledGlyphUnderBitIconFilled()
    {
        foreach (var (name, glyph) in Rules.Value)
        {
            var rules = Regex.Matches(glyph, @"(?<selectors>[^{}]+)\{(?<body>[^{}]*)\}").ToList();
            var selectors = rules.SelectMany(r => Selectors(r.Groups["selectors"].Value)).ToList();
            Assert.IsTrue(selectors.All(s => s.StartsWith("[bit-icons=fluent] ", StringComparison.Ordinal)), $"A rule of {name} applies outside bit-icons=\"fluent\": {glyph}");

            // The regular glyph, then - where Fluent has one - the filled one, which takes the font of the first.
            StringAssert.Contains(rules[0].Groups["body"].Value, "font-family:\"bit Fluent System Icons\"", $"The rule of {name} does not draw from the Fluent font.");
            Assert.IsFalse(rules[0].Groups["selectors"].Value.Contains(".bit-icon-filled", StringComparison.Ordinal), $"The first rule of {name} is not its regular glyph.");
            Assert.IsTrue(rules.Skip(1).All(r => Selectors(r.Groups["selectors"].Value).All(s => s.Contains(":is(.bit-icon-filled,.bit-icon-filled *).", StringComparison.Ordinal))), $"A filled rule of {name} applies without bit-icon-filled on the icon or around it.");
            Assert.AreEqual(rules.Count, IconFontSubsetter.Codepoints(glyph).Count, $"A rule of {name} draws no codepoint, or more than one.");
            Assert.IsLessThan(3, rules.Count, $"{name} has more than a regular and a filled rule.");
        }
    }

    [TestMethod]
    public void TheFontShouldHoldExactlyTheGlyphsTheRulesDraw()
    {
        Assert.IsTrue(Regex.IsMatch(Set.Font!, @"^fonts/FluentSystemIcons-Resizable\.\d+\.\d+\.\d+\.[\da-f]{8}\.woff2$"), $"The icon set does not name the font its @font-face loads: {Set.Font}.");

        var drawn = Rules.Value.Values.SelectMany(IconFontSubsetter.Codepoints).Distinct().ToList();
        var cmap = TrueTypeSubsetter.ReadCmap(Font.Value.Tables["cmap"]);

        CollectionAssert.AreEquivalent(drawn, cmap.Keys.ToList(), "The font and the glyphs the rules draw are not the same set.");
    }

    [TestMethod]
    public void EveryGlyphOfTheFontShouldReadAndBeWrittenBackAsItWas()
    {
        var font = Font.Value;
        Assert.AreEqual(Big16(font.Tables["maxp"], 4), font.Glyphs.Count, "The glyphs read are not as many as maxp says.");

        var back = Woff2.Read(Woff2.Write(font));
        Assert.AreEqual(font.Glyphs.Count, back.Glyphs.Count);
        for (var i = 0; i < font.Glyphs.Count; i++) AssertSameGlyph(font.Glyphs[i], back.Glyphs[i], $"Glyph {i} changed on its way through the writer.");
    }

    [TestMethod]
    public void ACutOfAnIconShouldHoldItsRegularAndFilledGlyphs()
    {
        var codepoints = IconFontSubsetter.Codepoints(Rules.Value["Add"]);
        Assert.AreEqual(2, codepoints.Count, "Add has no regular and filled glyph.");
        var cmap = TrueTypeSubsetter.ReadCmap(Font.Value.Tables["cmap"]);

        var bytes = Woff2.Write(TrueTypeSubsetter.Subset(Font.Value, codepoints));
        var cut = Woff2.Read(bytes);
        var cutCmap = TrueTypeSubsetter.ReadCmap(cut.Tables["cmap"]);

        Assert.AreEqual("wOF2", Encoding.ASCII.GetString(bytes, 0, 4));
        CollectionAssert.AreEquivalent(codepoints, cutCmap.Keys.ToList());
        Assert.AreEqual(3, cut.Glyphs.Count, "The cut holds more than .notdef and the two glyphs.");
        foreach (var codepoint in codepoints)
        {
            AssertSameGlyph(Font.Value.Glyphs[cmap[codepoint]], cut.Glyphs[cutCmap[codepoint]], $"U+{codepoint:X4} is not drawn with the font's own glyph.");
        }
        Assert.IsLessThan(FontBytes.Value.Length / 20, bytes.Length, $"A cut of two glyphs is {bytes.Length:N0} of the font's {FontBytes.Value.Length:N0} bytes.");
    }

    // A selector list split at its own commas, not those inside :is().
    private static string[] Selectors(string list) => Regex.Split(list, @",(?![^(]*\))");

    // A glyph read out of glyf and loca carries the padding that aligns the next one to four bytes.
    private static void AssertSameGlyph(byte[] expected, byte[] actual, string message)
    {
        var padding = actual.Length - expected.Length;
        Assert.IsTrue(padding is >= 0 and < 4 && actual.Take(expected.Length).SequenceEqual(expected) && actual.Skip(expected.Length).All(b => b == 0), message);
    }

    private static int Big16(byte[] b, int i) => (b[i] << 8) | b[i + 1];
}
