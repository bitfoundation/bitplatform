using System;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Progress.Progress;

/// <summary>
/// Pins what a bUnit render cannot see of the progress: its public --bit-Progress-* variables, which the stylesheet
/// reads and the header comment of that stylesheet documents, and the theme tokens the parts fall back to.
/// </summary>
[TestClass]
public class BitProgressStylesheetTests
{
    private static readonly Regex PublicVariableRead = new(@"var\(\s*(--bit-Progress-[a-zA-Z0-9-]+)", RegexOptions.Compiled);
    private static readonly Regex PublicVariableDeclaration = new(@"^\s*(--bit-Progress-[a-zA-Z0-9-]+)\s*:", RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex DocumentedVariable = new(@"^//\s+(--bit-Progress-[a-zA-Z0-9-]+)\s", RegexOptions.Compiled | RegexOptions.Multiline);

    [TestMethod]
    public void BitProgressShouldDocumentEveryPublicVariableItReads()
    {
        var stylesheet = ReadStylesheet();

        var read = PublicVariableRead.Matches(stylesheet).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var documented = DocumentedVariable.Matches(stylesheet).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

        CollectionAssert.AreEquivalent(documented.Order().ToArray(), read.Order().ToArray(),
            "The --bit-Progress-* variables the stylesheet reads and the ones its header comment documents have drifted apart.");
    }

    [TestMethod]
    public void BitProgressShouldNeverDeclareItsPublicVariables()
    {
        // Read with a fallback and never declared, so a value set on :root or on an ancestor reaches every progress
        // below it: a declaration on the progress would shadow them all.
        var declared = PublicVariableDeclaration.Matches(ReadStylesheet()).Select(m => m.Groups[1].Value).ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), declared);
    }

    [TestMethod]
    public void BitProgressShouldLetAParameterWinOverItsPublicVariable()
    {
        var stylesheet = ReadStylesheet();
        var root = SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb {");

        // An explicit Color or Size publishes these only while it is set, so they are read before the variable, which
        // only restyles the default an unset one stands for.
        StringAssert.Contains(root, "font-size: var(--bit-prb-fs, var(--bit-Progress-font-size, #{$tg-fs-sm}));");
        StringAssert.Contains(root, "--bit-prb-bar-color: var(--bit-prb-clr, var(--bit-Progress-bar-color, #{$clr-pri}));");
        StringAssert.Contains(root, "--bit-prb-bar-on-color: var(--bit-prb-clr-on, var(--bit-Progress-bar-text-color, #{$clr-pri-text}));");
        StringAssert.Contains(root, "--bit-prb-thickness: var(--bit-prb-thk, var(--bit-Progress-thickness, #{$siz-track-sm}));");
        StringAssert.Contains(root, "--bit-prb-ring-width: var(--bit-prb-ring-stroke, var(--bit-Progress-thickness, #{$siz-spinner-stroke}));");
        StringAssert.Contains(root, "--bit-prb-diameter: var(--bit-prb-dia, var(--bit-Progress-diameter, #{spacing(6.25)}));");

        // No parameter paints the buffer - its default is only derived from the bar color - so the variable keeps it.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-buf {"), "background-color: var(--bit-Progress-buffer-color, ");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-cbf {"), "stroke: var(--bit-Progress-buffer-color, ");
        Assert.DoesNotContain("--bit-prb-buf-clr", stylesheet);

        // The role classes are generated, so it is their template that is pinned: bare, so they win over the variables.
        StringAssert.Contains(stylesheet, "--bit-prb-clr: #{role($tokens, main)};");
        StringAssert.Contains(stylesheet, "--bit-prb-clr-on: #{role($tokens, on)};");

        // The readout of a ring is the one exception: its step is worked out from the drawn size, not asked for.
        Assert.IsFalse(Regex.IsMatch(stylesheet, @"var\(--bit-Progress-[a-z-]+, var\(--bit-prb-(?!ctx-fs)"), "A public variable is read before the parameter it restyles the default of.");
    }

    [TestMethod]
    public void BitProgressShouldPublishItsColorAndSizeOnlyWhereTheyAreSet()
    {
        var root = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-prb {");

        // A progress can sit in the label of another one, which must not inherit the outer progress's Color or Size:
        // each root starts the values those classes publish out unset, and the classes - declared further down at the
        // same weight - still win on the root that carries them.
        foreach (var property in new[] { "--bit-prb-fs", "--bit-prb-des-fs", "--bit-prb-clr", "--bit-prb-clr-on", "--bit-prb-thk", "--bit-prb-dia", "--bit-prb-ring-stroke" })
        {
            StringAssert.Contains(root, $"{property}: initial;");
        }
    }

    [TestMethod]
    public void BitProgressRoundedShouldWinOverTheRadiusVariable()
    {
        var rounded = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-prb-rnd {");

        // Rounded is a parameter, so it says the last word on the corners of the bar whatever the variable says.
        StringAssert.Contains(rounded, "--bit-prb-radius: #{$shp-radius-full};");
        Assert.IsFalse(rounded.Contains("--bit-Progress-radius"), "Rounded reads the public radius variable.");
    }

    [TestMethod]
    public void BitProgressExplicitShapesShouldWinOverTheRadiusVariable()
    {
        var stylesheet = ReadStylesheet();
        var themed = SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-shr {");
        var square = SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-sqr {");

        // Rounded and Square are choices too, so neither reads the public variable that restyles the default.
        StringAssert.Contains(themed, "--bit-prb-radius: #{$shp-radius-progress};");
        StringAssert.Contains(square, "--bit-prb-radius: #{$shp-radius-none};");
        Assert.IsFalse(themed.Contains("--bit-Progress-radius"), "Shape Rounded reads the public radius variable.");
        Assert.IsFalse(square.Contains("--bit-Progress-radius"), "Shape Square reads the public radius variable.");
    }

    [TestMethod]
    public void BitProgressSegmentsShouldDefaultToSquareCornersBeforeTheShapeClasses()
    {
        var stylesheet = ReadStylesheet();

        // The segment mask cuts every inner edge square, so a theme's rounded corner would only reach the two
        // outer ends; the default of a segmented bar is square, and an explicit shape - declared later at the
        // same weight - still wins over it.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-seg {"), "--bit-prb-radius: var(--bit-Progress-radius, #{$shp-radius-none});");

        var segments = stylesheet.IndexOf("\n.bit-prb-seg {", StringComparison.Ordinal);

        foreach (var shape in new[] { "\n.bit-prb-rnd {", "\n.bit-prb-shr {", "\n.bit-prb-sqr {" })
        {
            Assert.IsTrue(segments < stylesheet.IndexOf(shape, StringComparison.Ordinal), $"the segment default is declared after {shape.Trim()} and outranks it");
        }
    }

    [TestMethod]
    public void BitProgressBarShouldTakeItsThicknessFromTheTrackToken()
    {
        var stylesheet = ReadStylesheet();

        foreach (var size in new[] { "sm", "md", "lg" })
        {
            StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, $"\n.bit-prb-{size} {{"), $"--bit-prb-thk: #{{$siz-track-{size}}};");
        }
    }

    [TestMethod]
    public void BitProgressRingShouldTakeItsStrokeFromTheSpinnerToken()
    {
        // A design system sizes its spinner stroke apart from its bar track (Material draws a 4px ring over a 4px
        // track, Fluent 2 a 2px ring over a 1px one), so the ring reads the spinner token rather than the track's.
        var stylesheet = ReadStylesheet();

        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb {"), "var(--bit-Progress-thickness, #{$siz-spinner-stroke})");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-sm {"), "--bit-prb-ring-stroke: #{$siz-spinner-stroke};");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-md {"), "--bit-prb-ring-stroke: calc(#{$siz-spinner-stroke} * 2);");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-lg {"), "--bit-prb-ring-stroke: calc(#{$siz-spinner-stroke} * 4);");
    }

    [TestMethod]
    public void BitProgressHorizontalSweepShouldMoveByTranslateAndBeMirroredRightToLeft()
    {
        var stylesheet = ReadStylesheet();
        var keyframes = SourceFiles.GetScssBlock(stylesheet, "@keyframes bit-prb-animation {");
        var mirrored = SourceFiles.GetScssBlock(stylesheet, "@keyframes bit-prb-rtl-animation {");

        // An inset is laid out on every frame; a translate is the compositor's alone. A translate is physical, so a
        // right-to-left bar runs the same travel mirrored, which CssAnimationsE2ETests reads in a browser.
        Assert.IsFalse(keyframes.Contains("inset"), "The sweep is moved by a translate, not an inset.");
        StringAssert.Contains(keyframes, "translate: -203% 0;");
        StringAssert.Contains(keyframes, "translate: 303% 0;");
        StringAssert.Contains(mirrored, "translate: 203% 0;");
        StringAssert.Contains(mirrored, "translate: -303% 0;");

        // Never on a vertical bar, which does not mirror, nor on a disabled one, which does not sweep.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb:is(.bit-rtl, :dir(rtl)):not(.bit-prb-ver, .bit-dis) > .bit-prb-bcn > .bit-prb-ind {"),
                              "animation-name: bit-prb-rtl-animation;");
    }

    [TestMethod]
    public void BitProgressDescriptionShouldFollowTheSize()
    {
        var stylesheet = ReadStylesheet();

        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-des {"), "font-size: var(--bit-prb-des-fs, var(--bit-Progress-description-font-size, #{$tg-fs-2xs}));");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-sm {"), "--bit-prb-des-fs: #{$tg-fs-2xs};");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-md {"), "--bit-prb-des-fs: #{$tg-fs-2xs};");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-lg {"), "--bit-prb-des-fs: #{$tg-fs-xs};");
    }

    [TestMethod]
    public void BitProgressLabelShouldWrapRatherThanBeCutOff()
    {
        // A truncated name is lost to the reader: nothing else on the page repeats it.
        var label = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-prb-lbl {");

        Assert.IsFalse(label.Contains("text-overflow"), "The label is truncated with an ellipsis.");
        Assert.IsFalse(label.Contains("nowrap"), "The label is kept to one line.");
    }

    [TestMethod]
    public void BitProgressRadiusShouldFallBackToAShapeToken()
    {
        // A literal corner is a design-system decision no preset can reach, and so is a point on the scale:
        // rounding --bit-shp-radius-none would round everything else that means "square". The progress
        // token is one a preset can set on its own.
        StringAssert.Contains(SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-prb {"), "--bit-prb-radius: var(--bit-Progress-radius, #{$shp-radius-progress});");
    }

    [TestMethod]
    public void BitProgressRingReadoutShouldTakeItsSizeFromTheTypeRamp()
    {
        var stylesheet = ReadStylesheet();
        var readout = SourceFiles.GetScssBlock(stylesheet, "\n.bit-prb-ctx {");

        // Type comes from the ramp a preset re-skins, never from the spacing the diameter is measured in.
        StringAssert.Contains(readout, "font-size: var(--bit-Progress-percent-font-size, var(--bit-prb-ctx-fs, #{$tg-fs-xs}));");
        Assert.IsFalse(readout.Contains("--bit-prb-diameter"), "The ring readout derives its type from the diameter.");

        // A readout cut off by the ring is cut off with a sign that something is missing.
        StringAssert.Contains(readout, "text-overflow: ellipsis;");

        foreach (var (step, token) in new[] { ("fxs", "xs"), ("fsm", "sm"), ("fmd", "md"), ("flg", "lg"), ("fxl", "xl"), ("f2x", "2xl"), ("f3x", "3xl"), ("f4x", "4xl") })
        {
            StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, $"\n.bit-prb-{step} {{"), $"--bit-prb-ctx-fs: #{{$tg-fs-{token}}};");
        }
    }

    [TestMethod]
    public void BitProgressPrerenderHoldShouldHaveNoRevealOfItsOwn()
    {
        var hold = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-prb-dlh {");

        StringAssert.Contains(hold, "visibility: hidden;");
        Assert.IsFalse(hold.Contains("animation"), "The prerender hold reveals itself, which the interactive render then replays.");
    }

    private static string ReadStylesheet() => SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Progress", "Progress", "BitProgress.scss");
}
