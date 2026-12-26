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
/// The fontawesome icon set of Bit.BlazorUI.Icons (styles/bit.blazorui.icons.fontawesome.css): its rules re-draw BitIconName icons, every one bit BlazorUI's components draw among them,
/// inside bit-icons="fontawesome" alone, Solid except where the outline is what the name says, from one static font that
/// holds exactly the glyphs they draw, each a 1em square, under a name other than the Reserved Font Name, with Font Awesome
/// Free's attribution and licenses carried along, and a publish can cut it down on .NET.
/// </summary>
/// <remarks>
/// ServerAppTrimmingTests in Bit.BlazorUI.Tests.Trimming publishes an app drawing these icons and reads what came out.
/// </remarks>
[TestClass]
public sealed class BitFontAwesomeIconsTests
{
    private const string Package = BitIconStylesheets.Package;

    private const string SetName = "fontawesome";

    private const int FilledPlane = 0x100000;

    // The names drawn Regular, whose Solid glyph bit-icon-filled draws: the off state of a toggle the components draw with
    // its Fill or Solid name as the on state, and the names of an empty shape.
    private static readonly string[] Regular = ["Checkbox", "CircleRing", "Dislike", "FavoriteStar", "Like"];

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
        Assert.IsGreaterThan(300, Rules.Value.Count);
    }

    [TestMethod]
    [DataRow("Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss", "bit-icon--")]
    [DataRow("Bit.BlazorUI.Extras/Styles/fabric.mdl2.bit.blazoui.extras.scss", "bit-icon-ex--")]
    [DataRow("Bit.BlazorUI.AI/Styles/fabric.mdl2.bit.blazoui.ai.scss", "bit-icon-ai--")]
    public void EveryIconTheComponentsDrawShouldBeDrawnByItsFontAwesomeGlyph(string subset, string glyphClass)
    {
        var stylesheet = SourceFiles.Read(subset.Split('/'));
        var drawn = Regex.Matches(stylesheet, $@"\.{Regex.Escape(glyphClass)}(?<name>[A-Za-z0-9_]+)::before").Select(m => m.Groups["name"].Value).ToList();
        Assert.AreNotEqual(0, drawn.Count, $"{subset} has no .{glyphClass}Name rule.");

        var missing = drawn.Where(name => Rules.Value.TryGetValue(name, out var rule) is false || rule.Contains($" .{glyphClass}{name}::before", StringComparison.Ordinal) is false).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), missing, $"Drawn by the components through {subset} but not re-drawn by {Set.Bundle}.");
    }

    [TestMethod]
    public void EveryRuleShouldApplyInsideBitIconsFontAwesomeAloneAndTheSolidGlyphUnderBitIconFilled()
    {
        foreach (var (name, glyph) in Rules.Value)
        {
            var rules = Regex.Matches(glyph, @"(?<selectors>[^{}]+)\{(?<body>[^{}]*)\}").ToList();
            var selectors = rules.SelectMany(r => Selectors(r.Groups["selectors"].Value)).ToList();
            Assert.IsTrue(selectors.All(s => s.StartsWith("[bit-icons=fontawesome] ", StringComparison.Ordinal)), $"A rule of {name} applies outside bit-icons=\"fontawesome\": {glyph}");

            StringAssert.Contains(rules[0].Groups["body"].Value, "font-family:\"bit FA Free\"", $"The rule of {name} does not draw from the package's font.");
            Assert.IsFalse(rules[0].Groups["selectors"].Value.Contains(".bit-icon-filled", StringComparison.Ordinal), $"The first rule of {name} is not the glyph it draws by default.");
            Assert.IsTrue(rules.Skip(1).All(r => Selectors(r.Groups["selectors"].Value).All(s => s.Contains(":is(.bit-icon-filled,.bit-icon-filled *).", StringComparison.Ordinal))), $"A filled rule of {name} applies without bit-icon-filled on the icon or around it.");
            Assert.AreEqual(rules.Count, IconFontSubsetter.Codepoints(glyph).Count, $"A rule of {name} draws no codepoint, or more than one.");
            Assert.IsLessThan(3, rules.Count, $"{name} has more than a default and a filled rule.");
        }
    }

    [TestMethod]
    public void OnlyTheNamesOfAnOutlineShouldBeDrawnRegularWithTheirSolidGlyphUnderBitIconFilled()
    {
        // Solid draws every icon, so a screen never puts Solid and Regular icons side by side but where the outline is the point.
        var regular = Rules.Value.Where(r => IconFontSubsetter.Codepoints(r.Value).Count == 2).Select(r => r.Key).Order(StringComparer.Ordinal).ToList();
        CollectionAssert.AreEqual(Regular, regular);

        foreach (var (name, glyph) in Rules.Value)
        {
            var codepoints = IconFontSubsetter.Codepoints(glyph);
            var solid = codepoints[^1];
            Assert.IsTrue(solid is >= 0xE000 and <= 0xF8FF, $"The Solid glyph of {name} (U+{solid:X}) is outside the private use area, where a screen reader would read it.");
            if (codepoints.Count == 2) Assert.AreEqual(FilledPlane | solid, codepoints[0], $"The Regular glyph of {name} is not at its Solid one's codepoint in plane 16.");
        }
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

        Assert.AreEqual(1, onGlyphs.Count, $"{on} has a filled glyph of its own.");
        Assert.AreNotEqual(offGlyphs[0], onGlyphs[0], $"{off} and {on} draw the same glyph.");
        Assert.AreEqual(onGlyphs[0], offGlyphs[^1], $"{off} under bit-icon-filled is not {on}.");
    }

    [TestMethod]
    public void TheFontShouldBeStaticTrueTypeAndHoldExactlyTheGlyphsTheRulesDraw()
    {
        Assert.IsTrue(Regex.IsMatch(Set.Font!, @"^fonts/FAFree\.\d+\.\d+\.\d+\.[\da-f]{8}\.woff2$"), $"The icon set does not name the font its @font-face loads: {Set.Font}.");

        var unused = new[] { "CFF ", "CFF2", "fvar", "gvar", "avar", "HVAR", "MVAR", "STAT", "GSUB", "GPOS" }.Where(Font.Value.Tables.ContainsKey).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), unused, "The font keeps tables a static TrueType font cut by codepoint has no use for.");

        var drawn = Rules.Value.Values.SelectMany(IconFontSubsetter.Codepoints).Distinct().ToList();
        var cmap = TrueTypeSubsetter.ReadCmap(Font.Value.Tables["cmap"]);

        CollectionAssert.AreEquivalent(drawn, cmap.Keys.ToList(), "The font and the glyphs the rules draw are not the same set.");
    }

    [TestMethod]
    public void EveryGlyphShouldBeA1emSquareThatHoldsItsOutline()
    {
        // Where a Fabric MDL2 glyph sits, from the baseline up: a box as wide as the em, the outline inside it.
        var unitsPerEm = U16(Font.Value.Tables["head"], 18);
        var hhea = Font.Value.Tables["hhea"];
        Assert.AreEqual(unitsPerEm, (int)I16(hhea, 4), "The font's ascent is not the em.");
        Assert.AreEqual(0, (int)I16(hhea, 6), "The font has a descent.");

        var hmtx = Font.Value.Tables["hmtx"];
        var metrics = U16(hhea, 34);
        for (var glyph = 1; glyph < Font.Value.Glyphs.Count; glyph++)
        {
            Assert.AreEqual(unitsPerEm, U16(hmtx, Math.Min(glyph, metrics - 1) * 4), $"Glyph {glyph} is not as wide as the em.");

            var outline = Font.Value.Glyphs[glyph];
            Assert.IsGreaterThan(0, (int)I16(outline, 0), $"Glyph {glyph} draws nothing.");
            Assert.IsTrue(I16(outline, 2) >= 0 && I16(outline, 4) >= 0 && I16(outline, 6) <= unitsPerEm && I16(outline, 8) <= unitsPerEm, $"Glyph {glyph} runs out of its square.");
        }
    }

    [TestMethod]
    public void TheFontShouldNotBeNamedByTheReservedFontName()
    {
        // The font is a Modified Version of Font Awesome Free under the SIL OFL, whose Reserved Font Name is "Font Awesome".
        var names = Names(Font.Value.Tables["name"]);
        foreach (var id in new[] { 1, 3, 4, 6, 16, 17, 21, 22 })
        {
            if (names.TryGetValue(id, out var value)) Assert.IsFalse(value.Contains("Font Awesome", StringComparison.OrdinalIgnoreCase) || value.Contains("FontAwesome", StringComparison.OrdinalIgnoreCase), $"Name {id} of the font is '{value}'.");
        }
        Assert.AreEqual("bit FA Free", names[1]);
        StringAssert.Contains(names[13], "SIL Open Font License");
        StringAssert.Contains(Rules.Value["Add"], "\"bit FA Free\"");
    }

    [TestMethod]
    public void TheStylesheetAndThePackageShouldCarryFontAwesomeFreesAttributionAndLicenses()
    {
        // The comment Font Awesome asks to keep, which the stylesheet's head keeps in every trimmed copy of it.
        StringAssert.Contains(Glyphs.Value.Prefix, "/*! Font Awesome Free ");
        StringAssert.Contains(Glyphs.Value.Prefix, "https://fontawesome.com");
        StringAssert.Contains(Glyphs.Value.Prefix, "Icons: CC BY 4.0, Fonts: SIL OFL 1.1, Code: MIT License");
        StringAssert.Contains(Glyphs.Value.Prefix, "Fonticons, Inc.");

        var notices = BitIconStylesheets.Notice(SetName);
        StringAssert.Contains(notices, "https://creativecommons.org/licenses/by/4.0/");
        StringAssert.Contains(notices, "SIL OPEN FONT LICENSE");
        StringAssert.Contains(notices, "with Reserved Font Name: \"Font Awesome\"");
        StringAssert.Contains(notices, "# Code: MIT License");
        StringAssert.Contains(notices, "They are changed:");
        StringAssert.Contains(SourceFiles.Read(Package, $"{Package}.csproj"), "<None Include=\"THIRD-PARTY-NOTICES.txt\" Pack=\"true\" PackagePath=\"\\\" />");
    }

    [TestMethod]
    public void EveryGlyphOfTheFontShouldReadAndBeWrittenBackAsItWas()
    {
        var font = Font.Value;
        Assert.AreEqual(U16(font.Tables["maxp"], 4), font.Glyphs.Count, "The glyphs read are not as many as maxp says.");

        var back = Woff2.Read(Woff2.Write(font));
        Assert.AreEqual(font.Glyphs.Count, back.Glyphs.Count);
        for (var i = 0; i < font.Glyphs.Count; i++) AssertSameGlyph(font.Glyphs[i], back.Glyphs[i], $"Glyph {i} changed on its way through the writer.");
    }

    [TestMethod]
    public void ACutOfAnIconShouldHoldItsRegularAndSolidGlyphs()
    {
        var codepoints = IconFontSubsetter.Codepoints(Rules.Value["FavoriteStar"]);
        Assert.AreEqual(2, codepoints.Count, "FavoriteStar has no Regular and Solid glyph.");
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
        Assert.IsLessThan(FontBytes.Value.Length / 10, bytes.Length, $"A cut of two glyphs is {bytes.Length:N0} of the font's {FontBytes.Value.Length:N0} bytes.");
    }

    // A selector list split at its own commas, not those inside :is().
    private static string[] Selectors(string list) => Regex.Split(list, @",(?![^(]*\))");

    // A glyph read out of glyf and loca carries the padding that aligns the next one to four bytes.
    private static void AssertSameGlyph(byte[] expected, byte[] actual, string message)
    {
        var padding = actual.Length - expected.Length;
        Assert.IsTrue(padding is >= 0 and < 4 && actual.Take(expected.Length).SequenceEqual(expected) && actual.Skip(expected.Length).All(b => b == 0), message);
    }

    // The Windows platform's English names of a name table, by name ID.
    private static Dictionary<int, string> Names(byte[] table)
    {
        var names = new Dictionary<int, string>();
        int count = U16(table, 2), strings = U16(table, 4);
        for (var i = 0; i < count; i++)
        {
            var record = 6 + i * 12;
            if (U16(table, record) != 3 || U16(table, record + 4) != 0x409) continue;
            names[U16(table, record + 6)] = Encoding.BigEndianUnicode.GetString(table, strings + U16(table, record + 10), U16(table, record + 8));
        }
        return names;
    }

    private static int U16(byte[] b, int i) => (b[i] << 8) | b[i + 1];

    private static short I16(byte[] b, int i) => (short)U16(b, i);
}
