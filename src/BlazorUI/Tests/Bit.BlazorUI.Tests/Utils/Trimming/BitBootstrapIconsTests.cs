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
/// The bootstrap icon set of Bit.BlazorUI.Icons (styles/bit.blazorui.icons.bootstrap.css): its rules re-draw BitIconName icons, every one bit BlazorUI's components draw among them,
/// inside bit-icons="bootstrap" alone, its one static font holds exactly the glyphs they draw, all in the private use area,
/// each -fill glyph at its outline's codepoint in plane 16 and none for a line icon, with Bootstrap Icons' MIT notice
/// carried along, and a publish can cut it down on .NET.
/// </summary>
/// <remarks>
/// ServerAppTrimmingTests in Bit.BlazorUI.Tests.Trimming publishes an app drawing these icons and reads what came out.
/// </remarks>
[TestClass]
public sealed class BitBootstrapIconsTests
{
    private const string Package = BitIconStylesheets.Package;

    private const string SetName = "bootstrap";

    private const int FilledPlane = 0x100000;

    private static readonly Lazy<PackageAssets> Assets = new(() => BitIconStylesheets.Assets);

    private static readonly Lazy<AssetComposer.IconGlyphs> Glyphs = new(() => AssetComposer.ReadGlyphs(Assets.Value, Set));

    private static readonly Lazy<Dictionary<string, string>> Rules = new(() => Glyphs.Value.Rules.ToDictionary(r => r.Key, r => r.Value));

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
        Assert.IsGreaterThan(400, Rules.Value.Count);
    }

    [TestMethod]
    [DataRow("Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss", "bit-icon--")]
    [DataRow("Bit.BlazorUI.Extras/Styles/fabric.mdl2.bit.blazoui.extras.scss", "bit-icon-ex--")]
    [DataRow("Bit.BlazorUI.AI/Styles/fabric.mdl2.bit.blazoui.ai.scss", "bit-icon-ai--")]
    public void EveryIconTheComponentsDrawShouldBeDrawnByItsBootstrapGlyph(string subset, string glyphClass)
    {
        var stylesheet = SourceFiles.Read(subset.Split('/'));
        var drawn = Regex.Matches(stylesheet, $@"\.{Regex.Escape(glyphClass)}(?<name>[A-Za-z0-9_]+)::before").Select(m => m.Groups["name"].Value).ToList();
        Assert.AreNotEqual(0, drawn.Count, $"{subset} has no .{glyphClass}Name rule.");

        var missing = drawn.Where(name => Rules.Value.TryGetValue(name, out var rule) is false || rule.Contains($" .{glyphClass}{name}::before", StringComparison.Ordinal) is false).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), missing, $"Drawn by the components through {subset} but not re-drawn by {Set.Bundle}.");
    }

    [TestMethod]
    public void EveryRuleShouldApplyInsideBitIconsBootstrapAloneAndTheFilledGlyphUnderBitIconFilled()
    {
        foreach (var (name, glyph) in Rules.Value)
        {
            var rules = Regex.Matches(glyph, @"(?<selectors>[^{}]+)\{(?<body>[^{}]*)\}").ToList();
            var selectors = rules.SelectMany(r => Selectors(r.Groups["selectors"].Value)).ToList();
            Assert.IsTrue(selectors.All(s => s.StartsWith("[bit-icons=bootstrap] ", StringComparison.Ordinal)), $"A rule of {name} applies outside bit-icons=\"bootstrap\": {glyph}");

            StringAssert.Contains(rules[0].Groups["body"].Value, "font-family:\"bit Bootstrap Icons\"", $"The rule of {name} does not draw from the Bootstrap font.");
            Assert.IsFalse(rules[0].Groups["selectors"].Value.Contains(".bit-icon-filled", StringComparison.Ordinal), $"The first rule of {name} is not the glyph it draws by default.");
            Assert.IsTrue(rules.Skip(1).All(r => Selectors(r.Groups["selectors"].Value).All(s => s.Contains(":is(.bit-icon-filled,.bit-icon-filled *).", StringComparison.Ordinal))), $"A filled rule of {name} applies without bit-icon-filled on the icon or around it.");
            Assert.AreEqual(rules.Count, IconFontSubsetter.Codepoints(glyph).Count, $"A rule of {name} draws no codepoint, or more than one.");
            Assert.IsLessThan(3, rules.Count, $"{name} has more than an outlined and a filled rule.");
        }
    }

    [TestMethod]
    public void EveryFilledGlyphShouldSitAtItsOutlinesCodepointInPlane16AndDifferFromIt()
    {
        var cmap = TrueTypeSubsetter.ReadCmap(Font.Value.Tables["cmap"]);
        foreach (var (name, glyph) in Rules.Value)
        {
            var codepoints = IconFontSubsetter.Codepoints(glyph);
            if (codepoints.Count == 2) Assert.AreEqual(FilledPlane | codepoints[0], codepoints[1], $"The filled glyph of {name} is not at its outline's codepoint in plane 16.");
        }

        foreach (var filled in cmap.Keys.Where(c => c >= FilledPlane))
        {
            if (cmap.TryGetValue(filled & 0xFFFF, out var outline) is false) continue;
            Assert.IsFalse(Font.Value.Glyphs[cmap[filled]].SequenceEqual(Font.Value.Glyphs[outline]), $"U+{filled:X} draws the same glyph as U+{filled & 0xFFFF:X4}.");
        }
        Assert.IsGreaterThan(150, cmap.Keys.Count(c => c >= FilledPlane));
    }

    [TestMethod]
    public void EveryGlyphShouldSitInThePrivateUseArea()
    {
        // Bootstrap Icons runs past U+F8FF into the CJK compatibility ideographs (suitcase is U+F900), which a screen reader reads.
        foreach (var codepoint in TrueTypeSubsetter.ReadCmap(Font.Value.Tables["cmap"]).Keys)
        {
            Assert.IsTrue((codepoint & 0xFFFF) is >= 0xE000 and <= 0xF8FF && codepoint >> 16 is 0 or 0x10, $"U+{codepoint:X4} is outside the private use area.");
        }
        Assert.IsTrue(IconFontSubsetter.Codepoints(Rules.Value["Suitcase"]).All(c => (c & 0xFFFF) < 0xF900), "Suitcase is drawn at the codepoint Bootstrap Icons gives it.");
    }

    [TestMethod]
    [DataRow("Accept")]
    [DataRow("Cancel")]
    [DataRow("ChevronDownSmall")]
    [DataRow("ChevronRight")]
    [DataRow("More")]
    [DataRow("Sort")]
    [DataRow("Pause")]
    public void ALineIconShouldHaveNoFilledGlyph(string name)
    {
        // Bootstrap Icons has no -fill icon for most line icons, and its pause-fill thickens the bars rather than filling them in.
        Assert.AreEqual(1, IconFontSubsetter.Codepoints(Rules.Value[name]).Count, $"{name} has a filled glyph.");
    }

    [TestMethod]
    [DataRow("FavoriteStar", "FavoriteStarFill")]
    [DataRow("Like", "LikeSolid")]
    [DataRow("Dislike", "DislikeSolid")]
    public void TheOffAndOnStatesOfAToggleTheComponentsDrawShouldDiffer(string off, string on)
    {
        // A rating's stars and the AI feedback's buttons tell their state by these names alone.
        var offGlyphs = IconFontSubsetter.Codepoints(Rules.Value[off]);
        var onGlyphs = IconFontSubsetter.Codepoints(Rules.Value[on]);

        Assert.AreEqual(2, offGlyphs.Count, $"{off} has no filled glyph.");
        Assert.AreEqual(1, onGlyphs.Count, $"{on} has a filled glyph of its own.");
        Assert.AreNotEqual(offGlyphs[0], onGlyphs[0], $"{off} and {on} draw the same glyph.");
        Assert.AreEqual(onGlyphs[0], offGlyphs[1], $"{off} under bit-icon-filled is not {on}.");
    }

    [TestMethod]
    public void TheFontShouldBeStaticAndHoldExactlyTheGlyphsTheRulesDraw()
    {
        Assert.IsTrue(Regex.IsMatch(Set.Font!, @"^fonts/bootstrap-icons\.\d+\.\d+\.\d+\.[\da-f]{8}\.woff2$"), $"The icon set does not name the font its @font-face loads: {Set.Font}.");

        var unused = new[] { "CFF ", "CFF2", "fvar", "gvar", "avar", "HVAR", "MVAR", "STAT", "GSUB", "GPOS" }.Where(Font.Value.Tables.ContainsKey).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), unused, "The font keeps tables a static TrueType font cut by codepoint has no use for.");

        var drawn = Rules.Value.Values.SelectMany(IconFontSubsetter.Codepoints).Distinct().ToList();
        var cmap = TrueTypeSubsetter.ReadCmap(Font.Value.Tables["cmap"]);

        CollectionAssert.AreEquivalent(drawn, cmap.Keys.ToList(), "The font and the glyphs the rules draw are not the same set.");
    }

    [TestMethod]
    public void TheStylesheetAndThePackageShouldCarryBootstrapIconsLicense()
    {
        // The comment Bootstrap Icons' own stylesheet starts with, which the stylesheet's head keeps in every trimmed copy of it.
        StringAssert.Contains(Glyphs.Value.Prefix, "/*! Bootstrap Icons v");
        StringAssert.Contains(Glyphs.Value.Prefix, "The Bootstrap Authors");
        StringAssert.Contains(Glyphs.Value.Prefix, "Licensed under MIT (https://github.com/twbs/icons/blob/main/LICENSE)");

        var notices = BitIconStylesheets.Notice(SetName);
        StringAssert.Contains(notices, "The MIT License (MIT)");
        StringAssert.Contains(notices, "The Bootstrap Authors");
        StringAssert.Contains(notices, "They are changed:");
        StringAssert.Contains(SourceFiles.Read(Package, $"{Package}.csproj"), "<None Include=\"THIRD-PARTY-NOTICES.txt\" Pack=\"true\" PackagePath=\"\\\" />");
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
    public void ACutOfAnIconShouldHoldItsOutlinedAndFilledGlyphs()
    {
        var codepoints = IconFontSubsetter.Codepoints(Rules.Value["Delete"]);
        Assert.AreEqual(2, codepoints.Count, "Delete has no outlined and filled glyph.");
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
