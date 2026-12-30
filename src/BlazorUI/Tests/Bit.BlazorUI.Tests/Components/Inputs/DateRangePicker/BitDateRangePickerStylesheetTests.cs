using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.DateRangePicker;

/// <summary>
/// Pins the order the DateRangePicker's stylesheet reads its colors and sizes in, which a bUnit render cannot see:
/// what an explicit Color or Size publishes is read before the public --bit-DateRangePicker-* variable restyling it,
/// and the default an unset one stands for comes last - on the root and on the callout rendered outside it alike.
/// </summary>
[TestClass]
public class BitDateRangePickerStylesheetTests
{
    private static string ReadStylesheet() => SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Inputs", "DateRangePicker", "BitDateRangePicker.scss");

    [TestMethod]
    public void BitDateRangePickerShouldLetAParameterWinOverItsPublicVariable()
    {
        var stylesheet = ReadStylesheet();

        // An explicit Color publishes the role slots, which the resolution reads before the variables, then the primary
        // role an unset one stands for. The role classes themselves name no variable.
        var resolution = SourceFiles.GetScssBlock(stylesheet, "@mixin dtrp-color-resolution");
        StringAssert.Contains(resolution, "--bit-dtrp-clr: var(--bit-dtrp-rl-clr, var(--bit-DateRangePicker-color, #{$clr-pri}));");
        StringAssert.Contains(resolution, "--bit-dtrp-clr-txt: var(--bit-dtrp-rl-txt, var(--bit-DateRangePicker-text-color, #{$clr-pri-text}));");
        StringAssert.Contains(resolution, "--bit-dtrp-clr-hover: var(--bit-dtrp-rl-hover, var(--bit-DateRangePicker-hover-color, #{$clr-pri-hover}));");
        StringAssert.Contains(resolution, "--bit-dtrp-clr-active: var(--bit-dtrp-rl-active, var(--bit-DateRangePicker-active-color, #{$clr-pri-active}));");
        StringAssert.Contains(resolution, "--bit-dtrp-clr-body: var(--bit-dtrp-rl-body, var(--bit-DateRangePicker-range-background, color-mix(in srgb, var(--bit-dtrp-clr) 25%, transparent)));");
        StringAssert.Contains(resolution, "--bit-dtrp-clr-focus: var(--bit-dtrp-rl-focus, var(--bit-DateRangePicker-focus-color));");
        Assert.IsFalse(SourceFiles.GetScssBlock(stylesheet, "\n    .bit-dtrp-#{$role} {").Contains("--bit-DateRangePicker-"), "A role class reads a public variable ahead of its own color.");

        // So does an explicit Size, for the five sizes a variable restyles.
        StringAssert.Contains(stylesheet, "var(--bit-dtrp-inp-h, var(--bit-DateRangePicker-input-height, #{$siz-ctrl-md}))");
        StringAssert.Contains(stylesheet, "var(--bit-dtrp-inp-fs, var(--bit-DateRangePicker-input-font-size, #{$tg-fs-sm}))");
        StringAssert.Contains(stylesheet, "var(--bit-dtrp-lbl-fs, var(--bit-DateRangePicker-label-font-size, #{$tg-fs-sm}))");
        StringAssert.Contains(stylesheet, "var(--bit-dtrp-cell-size, var(--bit-DateRangePicker-day-size, #{spacing(3.5)}))");
        StringAssert.Contains(stylesheet, "var(--bit-dtrp-cell-fs, var(--bit-DateRangePicker-day-font-size, #{$tg-fs-xs}))");

        Assert.IsFalse(Regex.IsMatch(stylesheet, @"var\(--bit-DateRangePicker-[a-z-]+, var\(--bit-dtrp-"), "A public variable is read before the parameter it restyles the default of.");
        Assert.IsFalse(Regex.IsMatch(stylesheet, @"var\(--bit-dtrp-(inp-h|inp-fs|lbl-fs|cell-size|cell-fs)\)"), "A size the Size publishes is read with no default behind it.");
    }

    [TestMethod]
    public void BitDateRangePickerShouldPublishItsColorAndSizeOnlyWhereTheyAreSet()
    {
        var stylesheet = ReadStylesheet();
        var resets = SourceFiles.GetScssBlock(stylesheet, "@mixin dtrp-parameter-resets");

        // A DateRangePicker can sit in a template of another one, which must not inherit the outer one's Color or Size:
        // the root and the callout - which inherits nothing of the root - each start the values those classes publish
        // out unset, and the classes, declared further down at the same weight, still win on the element carrying them.
        foreach (var property in new[] { "--bit-dtrp-rl-clr", "--bit-dtrp-rl-txt", "--bit-dtrp-rl-hover", "--bit-dtrp-rl-active", "--bit-dtrp-rl-body",
                                         "--bit-dtrp-rl-focus", "--bit-dtrp-inp-h", "--bit-dtrp-inp-fs", "--bit-dtrp-cell-size", "--bit-dtrp-cell-fs",
                                         "--bit-dtrp-lbl-fs" })
        {
            StringAssert.Contains(resets, $"{property}: initial;");
        }

        foreach (var element in new[] { "\n.bit-dtrp {", "\n.bit-dtrp-cal {" })
        {
            var declarations = SourceFiles.GetScssDeclarations(stylesheet, element);
            StringAssert.Contains(declarations, "@include dtrp-parameter-resets;");
            StringAssert.Contains(declarations, "@include dtrp-color-resolution;");
        }

        var calloutIndex = stylesheet.IndexOf("\n.bit-dtrp-cal {", System.StringComparison.Ordinal);
        Assert.IsTrue(calloutIndex < stylesheet.IndexOf("\n    .bit-dtrp-#{$role} {", System.StringComparison.Ordinal), "The role classes come before the callout that resets what they publish.");
        Assert.IsTrue(calloutIndex < stylesheet.IndexOf("\n.bit-dtrp-sm {", System.StringComparison.Ordinal), "The size classes come before the callout that resets what they publish.");
    }

    [TestMethod]
    public void BitDateRangePickerShouldPaintTheDaysBetweenTheEndsWithAWashOfTheAccent()
    {
        var stylesheet = ReadStylesheet();

        // The days between the ends keep the day color, which a dark palette makes light, so their fill is a translucent
        // wash of the accent - never the light tier, a pastel in a dark palette too, under which that text drops to about
        // 1.6:1. The wash is deeper than the role's 10% tint, which in a light palette is fainter than the hover and preview
        // fills, and an unset Color washes the resolved accent, so --bit-DateRangePicker-color alone recolors the body too.
        // BitThemePaletteContrastTests holds the day color over every role's wash to 4.5:1.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n    .bit-dtrp-#{$role} {"), "--bit-dtrp-rl-body: #{role-wash($tokens, 25%)};");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "@mixin dtrp-color-resolution"), "var(--bit-DateRangePicker-range-background, color-mix(in srgb, var(--bit-dtrp-clr) 25%, transparent))");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-dtrp-dsb {"), "color: var(--bit-dtrp-sfg, var(--bit-DateRangePicker-day-color, #{$clr-fg-pri}));");
        Assert.IsFalse(Regex.IsMatch(SourceFiles.StripScssComments(stylesheet), @"\$clr-pri-light\b|role\(\$tokens, light\)"), "The range is painted in a light tier.");
    }

    [TestMethod]
    public void BitDateRangePickerShouldColorTheErrorMessageLikeTheInvalidBorderEvenWhileDisabled()
    {
        var stylesheet = ReadStylesheet();

        // The message follows the variable the invalid border does, so restyling one restyles the other.
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-dtrp-erm {"), "color: var(--bit-DateRangePicker-invalid-color, #{$clr-err-fg});");

        // Nothing else styles it - the disabled picker dims its own parts by name - so a message gone grey never
        // stops reading as the reason.
        Assert.AreEqual(1, Regex.Matches(SourceFiles.StripScssComments(stylesheet), @"\.bit-dtrp-erm\b").Count, "Another rule restyles the error message.");
    }

    [TestMethod]
    public void BitDateRangePickerShouldShareTheRowBetweenTheMonthsAndNeverCutTheirNames()
    {
        var cell = SourceFiles.GetScssDeclarations(ReadStylesheet(), "\n.bit-dtrp-pkb {");

        StringAssert.Contains(cell, "flex: 1 1 0;");
        StringAssert.Contains(cell, "min-width: max-content;");
        Assert.IsFalse(Regex.IsMatch(SourceFiles.StripScssComments(cell), @"(?<![a-z-])(max-)?width:"), "A month cell has a fixed width, which a long month name does not fit in.");
    }

    [TestMethod]
    public void BitDateRangePickerShouldPaintTheDisabledBackgroundOnTheFieldAlone()
    {
        // A translucent background painted by the input over the field's own would show as a second, darker shade.
        var disabled = SourceFiles.StripScssComments(SourceFiles.GetScssBlock(ReadStylesheet(), "&.bit-dis {"));

        StringAssert.Contains(SourceFiles.GetScssBlock(disabled, ".bit-dtrp-icn {"), "background: none ");
        Assert.IsFalse(SourceFiles.GetScssBlock(disabled, ".bit-dtrp-inp {").Contains("background"), "The input of a disabled field paints a background of its own.");
    }

    [TestMethod]
    public void BitDateRangePickerShouldHaveVariablesForTodayAndTheErrorText()
    {
        var stylesheet = ReadStylesheet();
        var today = SourceFiles.GetScssBlock(stylesheet, "\n.bit-dtrp-dtd {");

        // An explicit Color first, then today's own variable, then the accent of the whole picker.
        StringAssert.Contains(today, "color: var(--bit-dtrp-sfg, var(--bit-dtrp-rl-txt, var(--bit-DateRangePicker-today-color, var(--bit-DateRangePicker-text-color, #{$clr-pri-text}))));");
        StringAssert.Contains(today, "background-color: var(--bit-dtrp-sbg, var(--bit-dtrp-rl-clr, var(--bit-DateRangePicker-today-background, var(--bit-DateRangePicker-color, #{$clr-pri}))));");
        StringAssert.Contains(today, "--bit-dtrp-sbg: var(--bit-dtrp-rl-hover, var(--bit-DateRangePicker-today-hover-background, var(--bit-DateRangePicker-hover-color, #{$clr-pri-hover})));");
        StringAssert.Contains(today, "--bit-dtrp-sbg: var(--bit-dtrp-rl-active, var(--bit-DateRangePicker-today-active-background, var(--bit-DateRangePicker-active-color, #{$clr-pri-active})));");

        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-dtrp-erm {"), "font-size: var(--bit-DateRangePicker-error-font-size, #{$tg-fs-2xs});");
    }

    [TestMethod]
    public void BitDateRangePickerStandaloneShouldLineItsPanesUpWhereTheyWrap()
    {
        var group = SourceFiles.GetScssBlock(SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-dtrp-cal.bit-dtrp-sta {"), "> .bit-dtrp-cac > .bit-dtrp-grp {");

        StringAssert.Contains(group, "flex-wrap: wrap;");

        // A month without the padding of the first one would stand out of line with it on the line below.
        StringAssert.Contains(SourceFiles.GetScssBlock(group, "> .bit-dtrp-dwp {"), "padding: var(--bit-DateRangePicker-calendar-padding, #{spacing(1.5)});");

        // A time picker of the full width would never stand beside the days.
        StringAssert.Contains(SourceFiles.GetScssBlock(group, "> .bit-dtrp-twp {"), "width: auto;");
    }
}
