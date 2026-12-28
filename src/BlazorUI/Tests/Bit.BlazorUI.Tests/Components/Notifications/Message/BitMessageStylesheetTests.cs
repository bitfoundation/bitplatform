using System;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Notifications.Message;

/// <summary>
/// Pins what a bUnit render cannot see of the message: the color its unfilled variants put on the page as text, which
/// only exists in CSS.
/// </summary>
[TestClass]
public class BitMessageStylesheetTests
{
    [TestMethod,
        DataRow("\n.bit-msg-otl {", "outline"),
        DataRow("\n.bit-msg-txt {", "text")]
    public void BitMessageUnfilledVariantsShouldWriteTheirTextInTheRoleForeground(string variant, string name)
    {
        var stylesheet = ReadStylesheet();

        // The two variants drop the fill and leave the text on the page's own surface, so it reads the role's fg - the
        // shade meant to be read there, which for a background or border role is its on color (BitColorRoleMapsTests).
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, variant), $"--bit-msg-fg: var(--bit-msg-clr-txt, var(--bit-Message-{name}-color, var(--bit-Message-color, #{{$clr-inf-fg}})));");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n    .bit-msg-#{$role} {"), "--bit-msg-clr-txt: #{role($tokens, fg)};");
    }

    [TestMethod]
    public void BitMessageUnfilledVariantsShouldNeverWriteTheirTextInTheRoleMain()
    {
        var roles = SourceFiles.GetScssBlock(ReadStylesheet(), "\n    .bit-msg-#{$role} {");

        // A role's main is picked to be a fill; a background role's main as text on the page is the page itself.
        Assert.IsFalse(roles.Contains("--bit-msg-clr-txt: #{role($tokens, main)};"), "The unfilled text is the role's main.");
    }

    [TestMethod,
        DataRow("\n.bit-msg-otl {", "outline"),
        DataRow("\n.bit-msg-txt {", "text")]
    public void BitMessageTintedVariantShouldWashTheSurfaceWithTheRoleTint(string variant, string name)
    {
        var stylesheet = ReadStylesheet();

        // The tint is a faint wash of the role, picked to keep the fg text above it readable. Only the two unfilled
        // variants render it, so each writes it itself, reading its own background ahead of the shared one.
        var tinted = SourceFiles.GetScssDeclarations(SourceFiles.GetScssBlock(stylesheet, variant), "&.bit-msg-tnt {");
        StringAssert.Contains(tinted, $"--bit-msg-bg: var(--bit-msg-clr-tint, var(--bit-Message-{name}-background, var(--bit-Message-background, #{{$clr-inf-tint}})));");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n    .bit-msg-#{$role} {"), "--bit-msg-clr-tint: #{role($tokens, tint)};");
    }

    [TestMethod]
    public void BitMessageShouldLetAParameterWinOverItsPublicVariable()
    {
        var stylesheet = ReadStylesheet();

        // An explicit Size publishes these, so they are read before the variable, which only restyles the medium
        // message an unset one stands for.
        StringAssert.Contains(stylesheet, "font-size: var(--bit-msg-fontsize, var(--bit-Message-font-size, #{$tg-fs-sm}));");
        StringAssert.Contains(stylesheet, "font-size: var(--bit-msg-ico-fontsize, var(--bit-Message-icon-size, #{$siz-icon-md}));");
        StringAssert.Contains(stylesheet, "height: var(--bit-msg-track-size, var(--bit-Message-progress-height, #{$siz-track-md}));");

        // So does an explicit Color, for every color its role paints; the transparent background of Outline and Text is
        // the variable's alone.
        var fill = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-msg-fil {");
        StringAssert.Contains(fill, "--bit-msg-fg: var(--bit-msg-clr, var(--bit-Message-fill-color, var(--bit-Message-color, #{$clr-inf-text})));");
        StringAssert.Contains(fill, "--bit-msg-bg: var(--bit-msg-clr-bg, var(--bit-Message-fill-background, var(--bit-Message-background, #{$clr-inf})));");
        StringAssert.Contains(fill, "--bit-msg-brd: var(--bit-msg-clr-bg, var(--bit-Message-fill-border-color, var(--bit-Message-border-color, #{$clr-inf})));");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-msg-otl {"), "--bit-msg-bg: var(--bit-Message-outline-background, var(--bit-Message-background, transparent));");
        StringAssert.Contains(stylesheet, "--bit-msg-focus: var(--bit-msg-clr-focus, var(--bit-Message-focus-color, #{$clr-inf-focus}));");

        Assert.IsFalse(Regex.IsMatch(stylesheet, @"var\(--bit-Message-[a-z-]+, var\(--bit-msg-"), "A public variable is read before the parameter it restyles the default of.");
    }

    [TestMethod,
        DataRow("fill", ".bit-msg-fil"),
        DataRow("outline", ".bit-msg-otl"),
        DataRow("text", ".bit-msg-txt")]
    public void BitMessageShouldReadTheVariablesOfItsVariantAheadOfTheSharedOnes(string variant, string selector)
    {
        var stylesheet = ReadStylesheet();
        var block = SourceFiles.GetScssBlock(stylesheet, $"\n{selector} {{");

        // Each variant reads a tier of its own ahead of every shared color variable, so a theme can set one look apart
        // from the other two on :root - a neutral hairline around the outlined messages without a border on every filled one.
        foreach (var name in new[] { "color", "background", "border-color" })
        {
            StringAssert.Contains(block, $"var(--bit-Message-{variant}-{name}, var(--bit-Message-{name}, ",
                                  $"{selector} does not read --bit-Message-{variant}-{name} ahead of --bit-Message-{name}.");
        }

        // A variant reads a shared color variable only right behind its own twin, and never the tier of another variant.
        Assert.IsFalse(Regex.IsMatch(block, $@"(?<!var\(--bit-Message-{variant}-[a-z-]+, )var\(--bit-Message-(?:color|background|border-color)\b"),
                       $"{selector} reads a shared color variable without its own tier ahead of it.");
        Assert.IsFalse(Regex.IsMatch(block, $@"var\(--bit-Message-(?!{variant}-)(?:fill|outline|text)-"),
                       $"{selector} reads the variables of another variant.");
    }

    [TestMethod]
    public void BitMessageShouldPublishItsColorAndSizeOnlyWhereTheyAreSet()
    {
        var root = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-msg {");

        // A message can sit in the content of another one, which must not inherit the outer message's Color or Size:
        // each root starts the values those classes publish out unset, and the classes - declared further down at the
        // same weight - still win on the root that carries them.
        foreach (var property in new[] { "--bit-msg-clr", "--bit-msg-clr-bg", "--bit-msg-clr-txt", "--bit-msg-clr-focus", "--bit-msg-clr-tint",
                                         "--bit-msg-margin", "--bit-msg-fontsize", "--bit-msg-ico-margin", "--bit-msg-ico-fontsize",
                                         "--bit-msg-btn-size", "--bit-msg-btn-icosize", "--bit-msg-act-maxheight", "--bit-msg-track-size" })
        {
            StringAssert.Contains(root, $"{property}: initial;");
        }
    }

    [TestMethod]
    public void BitMessageInlineTitleAndContentShouldGiveEachOtherTheRoomTheyLeave()
    {
        var inline = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-msg-cwi {");

        // Each is held to its own text rather than to a share of the line, so the other one gets the rest; the shares
        // only tell where both are too long. A percentage cut a title off beside a content that left it the room. Only
        // the content's columns are auto, the ones a grid stretches over what is left of a line both fit on.
        StringAssert.Contains(inline, "grid-template-columns: repeat(3, minmax(0, max-content)) repeat(2, minmax(0, auto));");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(inline, "> .bit-msg-ttl {"), "grid-column: span 3;");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(inline, "> .bit-msg-cnt {"), "grid-column: span 2;");
    }

    [TestMethod]
    public void BitMessageCapShouldUseTheStandardLineClampAfterThePrefixedOne()
    {
        var cap = SourceFiles.GetScssDeclarations(SourceFiles.StripScssComments(ReadStylesheet()), "\n.bit-msg-clp {");

        // An engine that supports the standard property takes it only where it comes last; left on the prefixed one, it
        // lays the content out as the legacy box, which counts every flex item and table cell in it as a line. Both read
        // the same variable, which is the one the overflow observer lifts to tell whether the cap hides anything.
        StringAssert.Matches(cap, new Regex(@"\s-webkit-line-clamp: var\(--bit-msg-maxlines\);\s+line-clamp: var\(--bit-msg-maxlines\);"));
    }

    [TestMethod]
    public void BitMessageOverflowObserverShouldLiftTheVariableTheCapReads()
    {
        var script = SourceFiles.Read("Bit.BlazorUI", "Components", "Notifications", "Message", "BitMessage.ts");

        StringAssert.Contains(script, "setProperty('--bit-msg-maxlines', ");
        Assert.IsFalse(script.Contains(".scrollHeight", StringComparison.Ordinal), "The clip of a cap is read off the scroll height, which the standard line-clamp leaves the hidden lines out of.");
    }

    [TestMethod]
    public void BitMessageMultilineBodyShouldWrapTheActionsOnlyWhereTheyDoNotFit()
    {
        var stylesheet = ReadStylesheet();
        const string content = "\n:where(.bit-msg-mbd) > .bit-msg-con {";

        // The content asks for the width of its text, not for the whole line, or the actions would always wrap.
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-msg-mbd {"), "flex-wrap: wrap;");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, content), "width: auto;");

        // It weighs what the rule it overrides does, so it only wins by coming after it.
        Assert.IsTrue(stylesheet.IndexOf(content, StringComparison.Ordinal) > stylesheet.IndexOf("\n.bit-msg-con {", StringComparison.Ordinal));

        // On a single line the body draws no box, so the content and the actions are laid out among the buttons.
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-msg-bdy {"), "display: contents;");
    }

    [TestMethod]
    public void BitMessageActionsShouldBeCenteredOnTheLineOrTheRoundButtonsAndKeepAGap()
    {
        var stylesheet = ReadStylesheet();
        var actions = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-msg-act {");

        // The row aligns its children to the top, where an action lower than the line would sit.
        StringAssert.Contains(actions, "align-self: center;");
        StringAssert.Contains(actions, "gap: spacing(1);");

        // Actions of different heights share a middle, and one taller than the cap never starts above the message.
        StringAssert.Contains(actions, "align-items: safe center;");

        // The message can be taller than its round buttons, which sit at its top, so the actions keep to their height.
        var besideButtons = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-msg-abt {");
        StringAssert.Contains(besideButtons, "align-self: start;");
        StringAssert.Contains(besideButtons, "min-height: var(--bit-msg-btn-size, #{$siz-ctrl-md});");
        Assert.IsTrue(stylesheet.IndexOf("\n.bit-msg-abt {", StringComparison.Ordinal) > stylesheet.IndexOf("\n.bit-msg-act {", StringComparison.Ordinal));
    }

    [TestMethod]
    public void BitMessageIconShouldBeCenteredInARowAsTallAsTheFirstLineAndItsInset()
    {
        var stylesheet = ReadStylesheet();
        var icon = SourceFiles.GetScssBlock(stylesheet, "\n.bit-msg-ict {");

        // The box and the empty line in it split the very inset of the text, so the two stay in line at every size of the text
        // and an icon taller than the line keeps the half of the box.
        const string inset = "var(--bit-msg-margin, #{spacing(1)})";
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-msg-ict {"), $"padding-block: calc({inset} / 2);");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(icon, "&::after {"), $"padding-block: calc({inset} / 2);");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-msg-cnw {"), $"margin: {inset};");
        StringAssert.Contains(icon, "align-items: center;");
    }

    private static string ReadStylesheet() => SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Notifications", "Message", "BitMessage.scss");
}
