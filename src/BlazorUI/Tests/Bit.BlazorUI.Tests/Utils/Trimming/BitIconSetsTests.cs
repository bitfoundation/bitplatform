using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Bit.BlazorUI.Build;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Trimming;

/// <summary>
/// What every icon set of Bit.BlazorUI.Icons holds to beside the others: one stylesheet and one font of its own in the one
/// package, a font family no other font on a page has, every icon bit BlazorUI's components draw on their own re-drawn -
/// those whose name differs in the set by a deliberate mapping, the two states of a toggle told apart - and a trimming
/// that keeps the same icons in every set and cuts each set's font to them.
/// </summary>
/// <remarks>
/// BitFluentIconsTests, BitMaterialIconsTests, BitPhosphorIconsTests, BitFontAwesomeIconsTests and BitBootstrapIconsTests
/// pin what is each set's own; ServerAppTrimmingTests in Bit.BlazorUI.Tests.Trimming publishes an app drawing them.
/// </remarks>
[TestClass]
public sealed partial class BitIconSetsTests
{
    private const int FilledPlane = 0x100000;

    // The family each set's @font-face declares, and the one upstream ships its own font under, which an app may load beside it.
    private static readonly Dictionary<string, (string Family, string Upstream, string FontFile)> Families = new()
    {
        ["fluent"] = ("bit Fluent System Icons", "FluentSystemIcons-Resizable", "FluentSystemIcons-Resizable."),
        ["material"] = ("bit Material Symbols", "Material Symbols Outlined", "MaterialSymbolsOutlined."),
        ["phosphor"] = ("bit Phosphor", "Phosphor", "Phosphor-Regular."),
        ["fontawesome"] = ("bit FA Free", "Font Awesome 7 Free", "FAFree."),
        ["bootstrap"] = ("bit Bootstrap Icons", "bootstrap-icons", "bootstrap-icons."),
    };

    private static IEnumerable<object[]> SetRows => BitIconStylesheets.Sets.Select(s => new object[] { s });

    private static Dictionary<string, string> RulesOf(string bundle)
        => AssetComposer.ReadGlyphs(BitIconStylesheets.Assets, BitIconStylesheets.Set(bundle)).Rules.ToDictionary(r => r.Key, r => r.Value);

    private static List<int> CodepointsOf(string set, string name) => IconFontSubsetter.Codepoints(RulesOf(BitIconStylesheets.Of(set))[name]);

    [TestMethod]
    public void ThePackageShouldShipFabricAndEverySetEachAsAStylesheetWithAFontOfItsOwn()
    {
        var expected = new[] { BitIconStylesheets.Fabric }.Concat(BitIconStylesheets.Sets.Select(BitIconStylesheets.Of)).ToList();
        CollectionAssert.AreEqual(expected, BitIconStylesheets.Assets.IconSets.Select(s => s.Bundle).ToList(), "The package's icon stylesheets are not Fabric's and one per set, in that order.");

        var fonts = BitIconStylesheets.Assets.IconSets.Select(s => s.Font).ToList();
        Assert.IsTrue(fonts.All(f => f is not null), "An icon stylesheet names no single font, so a publish would never cut it.");
        Assert.AreEqual(fonts.Count, fonts.Distinct(StringComparer.Ordinal).Count(), "Two icon stylesheets load one font: cutting it for one would cut the other's glyphs away.");
        Assert.IsTrue(BitIconStylesheets.Assets.IconSets.All(s => s.ClassPrefix == "bit-icon--"), "An icon set does not re-draw the bit-icon--Name classes.");

        foreach (var set in BitIconStylesheets.Assets.IconSets)
        {
            Assert.IsTrue(File.Exists(SourceFiles.GetPath(BitIconStylesheets.Package, "wwwroot", set.Font!.Replace('/', Path.DirectorySeparatorChar))), $"{set.Font} is missing.");
            Assert.IsTrue(File.Exists(SourceFiles.GetPath(BitIconStylesheets.Package, "wwwroot", set.Bundle.Replace('/', Path.DirectorySeparatorChar))), $"{set.Bundle} was not written.");
        }

        // The project builds every stylesheet it names into the manifest, and the targets point the trimming at that one manifest.
        var csproj = SourceFiles.Read(BitIconStylesheets.Package, $"{BitIconStylesheets.Package}.csproj");
        foreach (var set in BitIconStylesheets.Sets) StringAssert.Contains(csproj, $"bit.blazorui.icons.{set}", $"The csproj builds no stylesheet of the {set} set.");
        StringAssert.Contains(SourceFiles.Read(BitIconStylesheets.Package, "buildTransitive", $"{BitIconStylesheets.Package}.targets"), "Package=\"Bit.BlazorUI.Icons\"");
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void EverySetShouldDrawFromAFontFamilyOfItsOwnThatNoUpstreamFontHas(string set)
    {
        var (family, upstream, fontFile) = Families[set];
        var bundle = BitIconStylesheets.Of(set);
        var glyphs = AssetComposer.ReadGlyphs(BitIconStylesheets.Assets, BitIconStylesheets.Set(bundle));

        // One @font-face, of the set's own family, loading the set's own font: an app that also links the upstream font
        // (under its own family) would otherwise have two faces of one family fighting over the same codepoints.
        var faces = Regex.Matches(glyphs.Prefix, @"@font-face\s*\{(?<body>[^}]*)\}");
        Assert.AreEqual(1, faces.Count, $"{bundle} declares {faces.Count} @font-face rules.");
        var declared = Regex.Match(faces[0].Groups["body"].Value, @"font-family:\s*[""'](?<family>[^""']+)[""']").Groups["family"].Value;
        Assert.AreEqual(family, declared, $"{bundle} declares its font under another family.");
        Assert.AreNotEqual(upstream, declared, $"{bundle} declares the family upstream ships its own font under.");
        StringAssert.Contains(BitIconStylesheets.Set(bundle).Font!, fontFile);
        StringAssert.Contains(faces[0].Groups["body"].Value, "font-display:block", $"{bundle} lets another font's character of the private use area show while its own loads.");

        var others = Families.Where(f => f.Key != set).Select(f => f.Value.Family).Append("Fabric MDL2").Append("Fabric MDL2 bit BlazorUI");
        foreach (var (name, rule) in glyphs.Rules)
        {
            var families = Regex.Matches(rule, @"font-family:\s*[""'](?<family>[^""']+)[""']").Select(m => m.Groups["family"].Value).ToList();
            Assert.AreEqual(1, families.Count, $"The rules of {name} in {bundle} name {families.Count} font families.");
            Assert.AreEqual(family, families[0], $"{name} in {bundle} is drawn from another set's font.");
            Assert.IsFalse(others.Any(o => rule.Contains(o, StringComparison.Ordinal)), $"{name} in {bundle} names another set's font.");
        }
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void EveryRuleOfASetShouldApplyInsideItsOwnBitIconsValueAlone(string set)
    {
        // Two sets linked on one page, each region on its own: no rule of one may reach inside the other's region.
        var bundle = BitIconStylesheets.Of(set);
        foreach (var (name, rule) in RulesOf(bundle))
        {
            foreach (Match selectors in Regex.Matches(rule, @"(?<selectors>[^{}]+)\{"))
            {
                foreach (var selector in Regex.Split(selectors.Groups["selectors"].Value, @",(?![^(]*\))"))
                {
                    StringAssert.StartsWith(selector.Trim(), $"[bit-icons={set}] ", $"A rule of {name} in {bundle} applies outside bit-icons=\"{set}\": {selector}");
                    Assert.AreEqual(1, Regex.Matches(selector, @"\[bit-icons").Count, $"A rule of {name} in {bundle} reads more than one bit-icons value: {selector}");
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void EveryIconTheComponentsDrawOnTheirOwnShouldBeDrawnByEverySet(string set)
    {
        // The defaults outside the glyph subsets (a persona's presence, a file's type, BitStepper's CheckMark, BitMenuButton's
        // StatusCircleInner) are drawn by the full Fabric font, and so in an app on another set by that set's glyph alone.
        var rules = RulesOf(BitIconStylesheets.Of(set));
        var missing = ComponentIcons.Value.Where(n => rules.ContainsKey(n) is false).ToList();

        CollectionAssert.AreEqual(Array.Empty<string>(), missing, $"bit BlazorUI's components draw these on their own, and the {set} set leaves them in Fabric MDL2.");
    }

    [TestMethod]
    public void TheListOfTheComponentsOwnIconsShouldBeBitIconNamesTheirSourcesName()
    {
        var fabric = RulesOf(BitIconStylesheets.Fabric);
        CollectionAssert.AreEqual(Array.Empty<string>(), ComponentIcons.Value.Where(n => fabric.ContainsKey(n) is false).ToList(), "These are no BitIconName.");
        Assert.AreEqual(ComponentIcons.Value.Count, ComponentIcons.Value.Distinct(StringComparer.Ordinal).Count(), "The list names an icon twice.");

        // A name the components no longer draw is a mapping every set has to keep for nothing.
        var sources = string.Concat(ComponentSources().Select(SourceFiles.ReadFullPath));
        var unused = ComponentIcons.Value.Where(n => sources.Contains($"\"{n}\"", StringComparison.Ordinal) is false && sources.Contains($"--{n}", StringComparison.Ordinal) is false && Regex.IsMatch(sources, $@"""{n} ") is false).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), unused, "component-icons.mjs lists icons no source of the components names.");
    }

    [TestMethod]
    public void EveryDefaultIconTheComponentsSourcesNameShouldBeInTheList()
    {
        // The defaults written the ways the components write them: a fallback of an icon parameter, a BitIconInfo.Bit call,
        // a glyph class, an IconName handed to an inner component, a constant named for an icon. A new one goes into
        // update-icons/component-icons.mjs, and every set's script then fails until the set maps it.
        var listed = ComponentIcons.Value.Concat(SubsetIcons()).ToHashSet(StringComparer.Ordinal);
        var fabric = RulesOf(BitIconStylesheets.Fabric);

        var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in ComponentSources())
        {
            var lines = SourceFiles.ReadFullPath(file).Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal)) continue;

                foreach (var name in DefaultIconNames(line).Where(fabric.ContainsKey))
                {
                    found.TryAdd(name, $"{Path.GetFileName(file)}:{i + 1}");
                }
            }
        }

        var unlisted = found.Where(f => listed.Contains(f.Key) is false).Select(f => $"{f.Key} ({f.Value})").ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), unlisted, "The components draw these on their own, and update-icons/component-icons.mjs does not list them.");
        Assert.IsGreaterThan(40, found.Count, "The sources were not read.");
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void TheTwoStatesOfWhatTheComponentsToggleShouldLookDifferentInEverySet(string set)
    {
        // Each pair is one control in two states - a password field's eye, a carousel's autoplay, a rating's star, the AI
        // feedback, read-aloud and send buttons, an artifact's size, the theme switcher - or two directions of one control:
        // a mapping that draws both alike leaves the control saying nothing.
        string[][] pairs =
        [
            ["Hide3", "View"], ["Play", "Pause"], ["FavoriteStar", "FavoriteStarFill"], ["Like", "LikeSolid"],
            ["Dislike", "DislikeSolid"], ["Like", "Dislike"], ["ReadOutLoud", "StopSolid"], ["Send", "StopSolid"],
            ["BackToWindow", "FullScreen"], ["Sunny", "ClearNight"], ["Copy", "Accept"], ["ChevronUp", "ChevronDown"],
            ["ChevronLeft", "ChevronRight"], ["Up", "Down"], ["Completed", "ErrorBadge"], ["Info", "Warning"],
            ["Warning", "ErrorBadge"], ["CheckMark", "ErrorBadge"], ["Add", "Cancel"], ["Search", "Cancel"],
        ];

        var same = pairs.Where(p => CodepointsOf(set, p[0])[0] == CodepointsOf(set, p[1])[0]).Select(p => $"{p[0]}/{p[1]}").ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), same, $"The {set} set draws both states of these alike.");
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void TheFileIconsTheComponentsChooseShouldTellTheKindsApart(string set)
    {
        // BitFileInput and BitFileUpload pick a file's icon by its type: a document, a spreadsheet, slides, an archive, a
        // PDF, an image, audio and video, each a glyph of its own.
        string[] kinds = ["WordDocument", "ExcelDocument", "PowerPointDocument", "ZipFolder", "PDF", "FileImage", "MusicInCollection", "Video"];

        var byGlyph = kinds.GroupBy(k => CodepointsOf(set, k)[0]).Where(g => g.Count() > 1).Select(g => string.Join("/", g)).ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), byGlyph, $"The {set} set draws these file kinds alike.");
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void APhoneShouldNotBeDrawnAsACellPhoneInAnySet(string set)
    {
        // Phone is a handset, the icon of a call button, and CellPhone a mobile device - which is what some sets call "phone".
        var shared = CodepointsOf(set, "Phone").Intersect(CodepointsOf(set, "CellPhone")).Select(c => $"U+{c:X}").ToList();
        CollectionAssert.AreEqual(Array.Empty<string>(), shared, $"The {set} set draws Phone as the mobile phone of CellPhone.");
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void EveryFilledGlyphOfASetShouldBeTheIconsOwnInPlane16OrAGlyphOfItsOwn(string set)
    {
        // A set either keeps its filled glyphs in plane 16, at the codepoint of the glyph they fill in, or (Fluent) at their own
        // codepoints in the private use area; either way the publish keeps an icon's two glyphs as one piece.
        foreach (var (name, rule) in RulesOf(BitIconStylesheets.Of(set)))
        {
            var codepoints = IconFontSubsetter.Codepoints(rule);
            Assert.IsTrue(codepoints.Count is 1 or 2, $"{name} draws {codepoints.Count} glyphs.");
            Assert.IsTrue(codepoints.All(c => (c & 0xFFFF) is >= 0xE000 and <= 0xF8FF || c >> 16 is 0xF or 0x10), $"{name} draws a codepoint outside the private use areas: {string.Join(", ", codepoints.Select(c => $"U+{c:X}"))}.");
            if (codepoints.Count == 2) Assert.AreNotEqual(codepoints[0], codepoints[1], $"{name}'s filled glyph is its regular one.");
        }
    }

    [TestMethod]
    public void AnIconTheAppNamesShouldBeKeptInEverySetAndTheirFontsCutToIt()
    {
        // The selection is one set of names for the whole package, read off the same code once, so each set's stylesheet keeps
        // the same icons - including the Extras' and the AI package's own glyph classes, which name the same icons.
        var assets = BitIconStylesheets.Assets;
        var selection = new AssetSelection([assets]);
        var known = assets.IconSets.SelectMany(s => AssetComposer.ReadGlyphs(assets, s).Rules.Select(r => r.Key)).Distinct().ToList();
        selection.SelectIcons(["Home", "<i class=\"bit-icon bit-icon--Add\"></i>", "bit-icon-ex--Copy", "bit-icon-ai--Send", "Nothing"], known, ["bit-icon--", "bit-icon-ex--", "bit-icon-ai--"]);
        CollectionAssert.AreEquivalent(new[] { "Add", "Copy", "Home", "Send" }, selection.Icons.ToList());

        var output = Path.Combine(Path.GetTempPath(), "bit-blazorui-icon-sets", Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var set in assets.IconSets)
            {
                var glyphs = AssetComposer.ReadGlyphs(assets, set);
                var composed = AssetComposer.ComposeIcons(assets, set, glyphs, selection, output);
                var css = File.ReadAllText(composed.Path, Encoding.UTF8);
                var kept = glyphs.Rules.Where(r => css.Contains(r.Value, StringComparison.Ordinal)).Select(r => r.Key).ToList();

                CollectionAssert.AreEquivalent(new[] { "Add", "Copy", "Home", "Send" }.Where(n => glyphs.Rules.Any(r => r.Key == n)).ToList(), kept, $"{set.Bundle} keeps other icons than the app names.");
                StringAssert.StartsWith(css.TrimStart('﻿'), glyphs.Prefix.TrimStart('﻿'), $"{set.Bundle} lost the part before its glyphs (the @font-face, a license banner).");

                var font = Path.Combine(SourceFiles.GetPath(BitIconStylesheets.Package, "wwwroot"), set.Font!.Replace('/', Path.DirectorySeparatorChar));
                var cut = IconFontSubsetter.Subset(assets, set, glyphs, selection, font, IconFontSubsetter.Engine.DotNet, output, "", null);
                Assert.IsNotNull(cut.Output, $"{set.Font} was not cut: {string.Join("; ", cut.Failures)}");

                var expected = glyphs.Rules.Where(r => selection.Icons.Contains(r.Key)).SelectMany(r => IconFontSubsetter.Codepoints(r.Value)).Distinct().ToList();
                var cmap = TrueTypeSubsetter.ReadCmap(Woff2.Read(File.ReadAllBytes(cut.Output!.Path)).Tables["cmap"]);
                var full = TrueTypeSubsetter.ReadCmap(Woff2.Read(File.ReadAllBytes(font)).Tables["cmap"]);
                CollectionAssert.AreEquivalent(expected.Where(full.ContainsKey).ToList(), cmap.Keys.ToList(), $"The cut of {set.Font} does not hold exactly the glyphs its kept rules draw.");
                if (set.Bundle != BitIconStylesheets.Fabric) Assert.IsTrue(expected.All(full.ContainsKey), $"{set.Font} lacks a glyph its rules draw.");
            }
        }
        finally
        {
            if (Directory.Exists(output)) Directory.Delete(output, recursive: true);
        }
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void TheFontOfEverySetShouldBeNamedByItsContent(string set)
    {
        // A font re-cut under the URL of the last one is not fetched again by a browser that cached it, which then draws nothing for the glyphs added since.
        var font = BitIconStylesheets.Set(BitIconStylesheets.Of(set)).Font!;
        var bytes = File.ReadAllBytes(SourceFiles.GetPath(BitIconStylesheets.Package, "wwwroot", font.Replace('/', Path.DirectorySeparatorChar)));
        var revision = Convert.ToHexString(SHA256.HashData(bytes))[..8].ToLowerInvariant();
        StringAssert.EndsWith(font, $".{revision}.woff2", $"The font changed and its name did not: write it with update-icons/{set}.mjs.");
    }

    [TestMethod]
    [DynamicData(nameof(SetRows))]
    public void EverySetShouldBeWrittenByItsScriptAndCarryItsLicense(string set)
    {
        var scss = Directory.EnumerateFiles(SourceFiles.GetPath(BitIconStylesheets.Package, "Styles"), "*.scss")
                            .Select(SourceFiles.ReadFullPath)
                            .Where(text => text.Contains($"[bit-icons=\"{set}\"]", StringComparison.Ordinal))
                            .ToList();
        Assert.AreEqual(1, scss.Count, $"Not one stylesheet source holds the {set} set's rules.");
        StringAssert.StartsWith(scss[0].TrimStart('﻿'), $"// Written by update-icons/{set}.mjs from ", "The set's rules do not say which script writes them.");
        Assert.IsTrue(File.Exists(SourceFiles.GetPath(BitIconStylesheets.Package, "update-icons", $"{set}.mjs")), $"update-icons/{set}.mjs is missing.");

        var notice = BitIconStylesheets.Notice(set);
        StringAssert.Contains(notice, $"wwwroot/{BitIconStylesheets.Set(BitIconStylesheets.Of(set)).Font}", "The set's notice does not name the font it covers.");
        StringAssert.Matches(notice, new Regex("(MIT License|Apache License|SIL OPEN FONT LICENSE|Creative Commons)", RegexOptions.IgnoreCase), "The set's notice carries no license.");
        StringAssert.Contains(SourceFiles.Read(BitIconStylesheets.Package, "README.md"), $"bit.blazorui.icons.{set}.css", "The package's README does not say how to link the set.");
    }

    [TestMethod]
    public void EverySetShouldDrawItsIconsInABoxOfOneEmAndTheOtherSetsAtOneSize()
    {
        // An icon's box is its font's line box, and what fills it is the glyph's ink: a set whose box or ink differed would
        // move, grow or shrink every icon of a page switched to it. The upstream designs differ - Material Symbols' ink is
        // 0.7em across, Bootstrap Icons' the whole em - and their scripts scale them (update-icons/material.mjs,
        // bootstrap.mjs) to the 0.8em Fluent's, Phosphor's and Font Awesome's fill. Fabric MDL2's fills the em, as the
        // library's own icons always have.
        string[] sample = ["Add", "Search", "Delete", "Home", "Settings", "Mail", "Calendar", "Contact", "Lock", "Edit", "Info", "Warning",
                           "Completed", "ErrorBadge", "FavoriteStar", "Download", "Upload", "Share", "Filter", "Refresh", "Save", "Clock",
                           "View", "ChevronDown", "Cancel", "Accept", "More", "Play"];

        var ink = new Dictionary<string, double>();
        foreach (var set in BitIconStylesheets.Assets.IconSets)
        {
            var font = Woff2.Read(File.ReadAllBytes(SourceFiles.GetPath(BitIconStylesheets.Package, "wwwroot", set.Font!.Replace('/', Path.DirectorySeparatorChar))));
            var upm = (double)Big16(font.Tables["head"], 18);
            var ascent = (short)Big16(font.Tables["hhea"], 4) / upm;
            var descent = (short)Big16(font.Tables["hhea"], 6) / upm;
            Assert.AreEqual(1, ascent - descent, 0.01, $"{set.Font}'s line box is {ascent - descent:0.000}em tall.");

            var cmap = TrueTypeSubsetter.ReadCmap(font.Tables["cmap"]);
            var rules = RulesOf(set.Bundle);
            // Off the glyphs' points, not their headers' boxes, which some upstream fonts write from the origin (Fluent's).
            var boxes = sample.Where(rules.ContainsKey)
                              .Select(n => PointsBox(font.Glyphs[cmap[IconFontSubsetter.Codepoints(rules[n])[0]]]))
                              .OfType<(int XMin, int YMin, int XMax, int YMax)>()
                              .ToList();
            Assert.IsGreaterThan(20, boxes.Count, $"{set.Bundle} draws too few of the sample to measure.");

            ink[set.Bundle] = Median(boxes.Select(b => Math.Max(b.XMax - b.XMin, b.YMax - b.YMin) / upm));
            var middle = Median(boxes.Select(b => (b.YMin + b.YMax) / 2.0 / upm));
            Assert.AreEqual((ascent + descent) / 2, middle, 0.03, $"{set.Font}'s icons are not centred in their line box.");
        }

        var sizes = BitIconStylesheets.Sets.ToDictionary(s => s, s => ink[BitIconStylesheets.Of(s)]);
        var median = Median(sizes.Values);
        foreach (var (set, size) in sizes)
        {
            Assert.AreEqual(median, size, 0.03, $"The {set} set's icons are {size:0.000}em across, the sets' median {median:0.000}em: {string.Join(", ", sizes.Select(s => $"{s.Key} {s.Value:0.000}"))}.");
        }
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
    }

    private static int Big16(byte[] b, int i) => (b[i] << 8) | b[i + 1];

    // The box of a simple glyph's points (its outline's on- and off-curve points), or null for an empty or composite glyph.
    private static (int XMin, int YMin, int XMax, int YMax)? PointsBox(byte[] glyph)
    {
        if (glyph.Length < 10 || (short)Big16(glyph, 0) <= 0) return null;

        var contours = (short)Big16(glyph, 0);
        var count = Big16(glyph, 10 + (contours - 1) * 2) + 1;
        var at = 10 + contours * 2;
        at += 2 + Big16(glyph, at);

        var flags = new byte[count];
        for (var i = 0; i < count; i++)
        {
            var flag = glyph[at++];
            flags[i] = flag;
            if ((flag & 8) == 0) continue;
            var repeat = glyph[at++];
            for (var r = 0; r < repeat; r++) flags[++i] = flag;
        }

        int[] Read(int shortBit, int sameBit)
        {
            var values = new int[count];
            var value = 0;
            for (var i = 0; i < count; i++)
            {
                if ((flags[i] & shortBit) != 0) value += (flags[i] & sameBit) != 0 ? glyph[at++] : -glyph[at++];
                else if ((flags[i] & sameBit) == 0) { value += (short)Big16(glyph, at); at += 2; }
                values[i] = value;
            }
            return values;
        }

        var xs = Read(2, 16);
        var ys = Read(4, 32);
        return (xs.Min(), ys.Min(), xs.Max(), ys.Max());
    }

    private static readonly Lazy<List<string>> ComponentIcons = new(() =>
    {
        var list = SourceFiles.Read(BitIconStylesheets.Package, "update-icons", "component-icons.mjs");
        var body = list.Substring(list.IndexOf("export const componentIcons = [", StringComparison.Ordinal));
        return [.. Regex.Matches(body.Substring(0, body.IndexOf("];", StringComparison.Ordinal)), @"'(?<name>[A-Za-z0-9]+)'").Select(m => m.Groups["name"].Value)];
    });

    // The glyphs of the core's, the Extras' and the AI package's own font subsets, which the update scripts read beside the list.
    private static IEnumerable<string> SubsetIcons()
        => new[] { ("Bit.BlazorUI", "fabric.mdl2.bit.blazoui.scss"), ("Bit.BlazorUI.Extras", "fabric.mdl2.bit.blazoui.extras.scss"),
                   ("Bit.BlazorUI.Extras.DataGrid", "fabric.mdl2.bit.blazoui.extras.datagrid.scss"), ("Bit.BlazorUI.Extras.FileManager", "fabric.mdl2.bit.blazoui.extras.filemanager.scss"), ("Bit.BlazorUI.AI", "fabric.mdl2.bit.blazoui.ai.scss") }
            .SelectMany(s => Regex.Matches(SourceFiles.Read(s.Item1, "Styles", s.Item2), @"\.bit-icon(?:-ex|-ai)?--(?<name>[A-Za-z0-9]+)::before").Select(m => m.Groups["name"].Value));

    private static IEnumerable<string> ComponentSources()
        => BitPackages.Components
            .SelectMany(p => Directory.EnumerateFiles(SourceFiles.GetDirectory(p), "*.*", SearchOption.AllDirectories))
            .Where(f => f.EndsWith(".razor", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".ts", StringComparison.Ordinal))
            .Where(f => f.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "node_modules" or "wwwroot") is false);

    private static IEnumerable<string> DefaultIconNames(string line)
    {
        foreach (Match m in DefaultIconPattern().Matches(line))
        {
            foreach (Group g in m.Groups.Cast<Group>().Skip(1).Where(g => g.Success)) yield return g.Value;
        }
    }

    // BitIconInfo.From(XIcon, XIconName ?? "Name"), BitIconInfo.Bit("Name"), a glyph class (bit-icon--Name, -ex--, -ai--),
    // IconName="Name" on an inner component, and a constant naming an icon (DefaultCompletedIconName = "CheckMark").
    [GeneratedRegex(@"BitIconInfo\.From\([^;]*?\?\?\s*\(?[^;""]*?""(?<a>[A-Z][A-Za-z0-9]+)(?:\s[^""]*)?""|BitIconInfo\.Bit\(""(?<b>[A-Z][A-Za-z0-9]+)""|bit-icon(?:-ex|-ai)?--(?<c>[A-Z][A-Za-z0-9]+)|\bIconName=""(?<d>[A-Z][A-Za-z0-9]+)""|IconName\s*=\s*""(?<e>[A-Z][A-Za-z0-9]+)""")]
    private static partial Regex DefaultIconPattern();
}
