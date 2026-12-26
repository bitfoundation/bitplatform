using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.Calendar;

/// <summary>
/// Pins the order the calendar's stylesheet reads its colors and sizes in, which a bUnit render cannot see: what an
/// explicit Color or Size publishes is read before the public --bit-Calendar-* variable restyling it, and the default
/// an unset one stands for comes last.
/// </summary>
[TestClass]
public class BitCalendarStylesheetTests
{
    private static string ReadStylesheet() => SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Inputs", "Calendar", "BitCalendar.scss");

    [TestMethod]
    public void BitCalendarShouldLetAParameterWinOverItsPublicVariable()
    {
        var stylesheet = ReadStylesheet();

        // An explicit Size publishes these, so they are read before the variable, which only restyles the medium
        // size an unset one stands for.
        StringAssert.Contains(stylesheet, "--bit-cal-cell-size: var(--bit-cal-cell-size-sz, var(--bit-Calendar-day-size, #{spacing(3.5)}));");
        StringAssert.Contains(stylesheet, "--bit-cal-cell-fs: var(--bit-cal-cell-fs-sz, var(--bit-Calendar-day-font-size, #{$tg-fs-sm}));");

        // So does an explicit Color, for every color it paints.
        StringAssert.Contains(stylesheet, "var(--bit-cal-clr, var(--bit-Calendar-today-background, #{$clr-pri}))");
        StringAssert.Contains(stylesheet, "var(--bit-cal-clr-txt, var(--bit-Calendar-today-color, #{$clr-pri-text}))");
        StringAssert.Contains(stylesheet, "var(--bit-cal-clr-hover, var(--bit-Calendar-today-hover-background, #{$clr-pri-hover}))");
        StringAssert.Contains(stylesheet, "var(--bit-cal-clr-active, var(--bit-Calendar-today-active-background, #{$clr-pri-active}))");
        StringAssert.Contains(stylesheet, "focus-ring-own(var(--bit-cal-clr-focus, var(--bit-Calendar-focus-color)))");

        // An event's own color comes before both.
        StringAssert.Contains(stylesheet, "var(--bit-cal-evt-clr, var(--bit-cal-clr, var(--bit-Calendar-event-color, #{$clr-pri})))");

        Assert.IsFalse(Regex.IsMatch(stylesheet, @"var\(--bit-Calendar-[a-z-]+, var\(--bit-cal-"), "A public variable is read before the parameter it restyles the default of.");
    }

    [TestMethod]
    public void BitCalendarShouldPublishItsColorAndSizeOnlyWhereTheyAreSet()
    {
        var stylesheet = ReadStylesheet();
        var root = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-cal {");

        // A calendar can sit in a template of another one, which must not inherit the outer calendar's Color or Size:
        // each root starts the values those classes publish out unset, and the classes - declared further down at the
        // same weight - still win on the root that carries them.
        foreach (var property in new[] { "--bit-cal-clr", "--bit-cal-clr-txt", "--bit-cal-clr-hover", "--bit-cal-clr-active", "--bit-cal-clr-focus",
                                         "--bit-cal-evt-clr", "--bit-cal-cell-size-sz", "--bit-cal-cell-fs-sz" })
        {
            StringAssert.Contains(root, $"{property}: initial;");
        }

        Assert.IsTrue(stylesheet.IndexOf("\n.bit-cal {", System.StringComparison.Ordinal) < stylesheet.IndexOf("\n    .bit-cal-#{$role} {", System.StringComparison.Ordinal),
                      "The root that resets what the role classes publish comes before them, so they still win on the root that carries them.");
        Assert.IsTrue(stylesheet.IndexOf("\n.bit-cal {", System.StringComparison.Ordinal) < stylesheet.IndexOf("\n.bit-cal-sm {", System.StringComparison.Ordinal),
                      "The root that resets what the size classes publish comes before them, so they still win on the root that carries them.");
    }

    [TestMethod]
    public void BitCalendarShouldPaintTodayWithTheSelectionWhileItIsSelected()
    {
        var stylesheet = ReadStylesheet();

        // The rule every today takes says nothing of its colors, so the ones of the selection hold on a day that is both.
        var today = SourceFiles.StripScssComments(SourceFiles.GetScssBlock(stylesheet, "\n.bit-cal-dtd {"));
        Assert.IsFalse(Regex.IsMatch(today, @"(?<![a-z-])(background-)?color:"), "Today paints its own colors over the selection.");
        Assert.IsFalse(today.Contains("--bit-cal-sbg"), "Today hovers in its own colors over the selection.");

        // They are left to a today that is not selected, at the weight of the one class an app paints a day with.
        var unselected = SourceFiles.GetScssBlock(stylesheet, "\n.bit-cal-dtd:where(:not(.bit-cal-dbs)) {");
        StringAssert.Contains(unselected, "color: var(--bit-cal-clr-txt, var(--bit-Calendar-today-color, #{$clr-pri-text}));");
        StringAssert.Contains(unselected, "&:hover");
        StringAssert.Contains(unselected, "&:active");
    }

    [TestMethod]
    public void BitCalendarShouldShareTheRowBetweenTheMonthsAndNeverCutTheirNames()
    {
        var cell = SourceFiles.GetScssDeclarations(ReadStylesheet(), "\n.bit-cal-pkb {");

        StringAssert.Contains(cell, "flex: 1 1 0;");
        StringAssert.Contains(cell, "min-width: max-content;");
        Assert.IsFalse(Regex.IsMatch(SourceFiles.StripScssComments(cell), @"(?<![a-z-])(max-)?width:"), "A month cell has a fixed width, which a long month name does not fit in.");
    }

    [TestMethod]
    public void BitCalendarShouldDrawTheEventsOfASelectedTodayInTheColorOfAnyOtherDay()
    {
        // The dot takes the color that reads against today's fill, which a selected today is not painted with.
        StringAssert.Contains(ReadStylesheet(), "\n.bit-cal-dtd:where(:not(.bit-cal-dbs)) .bit-cal-evi {");
    }
}
