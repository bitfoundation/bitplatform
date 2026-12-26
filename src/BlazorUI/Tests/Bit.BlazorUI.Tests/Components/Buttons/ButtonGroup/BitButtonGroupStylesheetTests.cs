using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Buttons.ButtonGroup;

/// <summary>
/// Pins the public --bit-ButtonGroup-* variables against the stylesheet that reads them, which a bUnit render cannot
/// see: every variable the header documents is read with a fallback and never declared (so it keeps inheriting from
/// :root and the ancestors), and each one ranks below the parameter written on the group itself.
/// </summary>
[TestClass]
public partial class BitButtonGroupStylesheetTests
{
    [TestMethod]
    public void BitButtonGroupShouldReadEveryPublicVariableItDocumentsWithoutDeclaringIt()
    {
        var stylesheet = ReadStylesheet();

        var documented = DocumentedVariable().Matches(stylesheet).Select(m => m.Groups[1].Value).Distinct().ToArray();
        var read = ReadVariable().Matches(stylesheet).Select(m => m.Groups[1].Value).Distinct().ToArray();

        Assert.IsTrue(documented.Length > 0, "The stylesheet documents no public variable.");
        CollectionAssert.AreEquivalent(documented, read, "The variables the header documents are not the ones the stylesheet reads.");

        Assert.IsFalse(DeclaredVariable().IsMatch(SourceFiles.StripScssComments(stylesheet)), "A public --bit-ButtonGroup-* variable is declared, which stops it inheriting.");
    }

    [TestMethod]
    public void BitButtonGroupShouldLetAParameterWinOverItsPublicVariable()
    {
        var stylesheet = ReadStylesheet();

        // An explicit Size publishes these on the group, so the buttons read them before the variable, which only
        // restyles the medium group an unset one stands for.
        StringAssert.Contains(stylesheet, "padding: var(--bit-btg-itm-padding, var(--bit-ButtonGroup-padding, #{$siz-ctrl-pad-y-md} #{$siz-ctrl-pad-x-md}));");
        StringAssert.Contains(stylesheet, "min-height: calc(var(--bit-btg-itm-min-height, var(--bit-ButtonGroup-min-height, #{$siz-ctrl-md})) - var(--bit-btg-itm-off-hgt));");
        StringAssert.Contains(stylesheet, "--bit-btg-itm-fs: var(--bit-btg-itm-fontsize, var(--bit-ButtonGroup-font-size, #{$tg-fs-sm}));");
        StringAssert.Contains(stylesheet, "--bit-btg-itm-ics: var(--bit-btg-itm-iconsize, var(--bit-ButtonGroup-icon-size, #{$siz-icon-md}));");
        StringAssert.Contains(stylesheet, "font-size: var(--bit-btg-itm-bdg-fs, var(--bit-ButtonGroup-badge-font-size, #{$tg-fs-xs}));");
        StringAssert.Contains(stylesheet, "padding: var(--bit-btg-itm-pad-y, var(--bit-ButtonGroup-padding, #{$siz-ctrl-pad-y-md}));");

        // Rounded is a choice as well, so its full radius outranks the public radius, on the group and on the detached
        // buttons alike.
        StringAssert.Contains(stylesheet, "border-radius: var(--bit-btg-rad, var(--bit-ButtonGroup-radius, #{$shp-radius-button}));");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg-rnd {"), "--bit-btg-rad: #{$shp-radius-full};");

        // So does an explicit Color, for every color it paints - read on the button itself, where a variable set on the
        // Style of a single button arrives, with the default of the variant after it. The hover and press states set the
        // variables the rules at rest paint from (--bit-btg-itm-sfg / -sbg / -sbr), never the colors themselves, so the
        // state's value is read ahead of the rest value it stands in for.
        StringAssert.Contains(stylesheet, "color: var(--bit-btg-itm-sfg, var(--bit-btg-itm-clr-txt, var(--bit-ButtonGroup-fill-color, var(--bit-ButtonGroup-color, var(--bit-btg-dfl-txt)))));");
        StringAssert.Contains(stylesheet, "background-color: var(--bit-btg-itm-sbg, var(--bit-btg-itm-clr-bg, var(--bit-ButtonGroup-fill-background, var(--bit-ButtonGroup-background, var(--bit-btg-dfl-bg)))));");
        StringAssert.Contains(stylesheet, "border-color: var(--bit-btg-clr-outer, var(--bit-ButtonGroup-fill-border-color, var(--bit-ButtonGroup-border-color, var(--bit-btg-dfl-outer))));");
        StringAssert.Contains(stylesheet, "--bit-btg-sep-lin: var(--bit-btg-itm-clr-brd, var(--bit-ButtonGroup-fill-separator-color, var(--bit-ButtonGroup-separator-color, var(--bit-ButtonGroup-fill-border-color, var(--bit-ButtonGroup-border-color, var(--bit-btg-dfl-brd))))));");
        StringAssert.Contains(stylesheet, "--bit-btg-itm-sbg: var(--bit-btg-itm-clr-bg-hover, var(--bit-ButtonGroup-fill-hover-background, var(--bit-ButtonGroup-hover-background, #{$clr-pri-hover})));");
        StringAssert.Contains(stylesheet, "background-color: var(--bit-btg-itm-sbg, var(--bit-btg-clr-dark, var(--bit-ButtonGroup-selected-background, #{$clr-pri-dark})));");

        // The variables the states move start out unset on each button, so one nested in another never inherits its state.
        var item = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg-itm {");
        StringAssert.Contains(item, "--bit-btg-itm-sfg: initial;");
        StringAssert.Contains(item, "--bit-btg-itm-sbg: initial;");
        StringAssert.Contains(item, "--bit-btg-itm-sbr: initial;");
        StringAssert.Contains(stylesheet, "background-color: var(--bit-btg-itm-clr-bg-dis, var(--bit-ButtonGroup-fill-disabled-background, var(--bit-ButtonGroup-disabled-background, var(--bit-btg-dfl-bg-dis))));");
        StringAssert.Contains(stylesheet, "focus-ring-own(var(--bit-btg-clr-focus, var(--bit-ButtonGroup-focus-color)))");

        // The default of each variant is the primary role, and what a Color does not paint - the transparent background
        // of Outline - has no value of the Color's in front of the variable.
        var fill = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg-fil {");
        StringAssert.Contains(fill, "--bit-btg-itm-clr-bg: var(--bit-btg-clr);");
        StringAssert.Contains(fill, "--bit-btg-dfl-bg: #{$clr-pri};");
        var outline = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg-otl {");
        StringAssert.Contains(outline, "--bit-btg-itm-clr-bg: initial;");
        StringAssert.Contains(outline, "--bit-btg-dfl-bg: transparent;");

        Assert.IsFalse(Regex.IsMatch(stylesheet, @"var\(--bit-ButtonGroup-[a-z-]+, var\(--bit-btg-(?!dfl-)"), "A public variable is read before the parameter it restyles the default of.");
    }

    [TestMethod,
        DataRow("fill", "bit-btg-fil", "bit-btg-ifl"),
        DataRow("outline", "bit-btg-otl", "bit-btg-iol"),
        DataRow("text", "bit-btg-txt", "bit-btg-itx")]
    public void BitButtonGroupShouldReadTheVariablesOfItsVariantAheadOfTheSharedOnes(string variant, string variantClass, string itemVariantClass)
    {
        var stylesheet = ReadStylesheet();

        // The group's outer border and the colors its separators pick between are read on the group, by the variant's
        // own rule; the colors of the buttons on each button, by the rule of the variant class every button carries -
        // one class, so it weighs no more than .bit-btg-itm, it finds a button whatever element wraps it, and a variable
        // set on the Style of a single button still arrives.
        var group = SourceFiles.GetScssBlock(stylesheet, $"\n.{variantClass} {{");
        var buttons = SourceFiles.GetScssBlock(stylesheet, $"\n.{itemVariantClass} {{");

        foreach (var name in new[] { "border-color", "separator-color", "disabled-border-color" })
        {
            StringAssert.Contains(group, $"var(--bit-ButtonGroup-{variant}-{name}, var(--bit-ButtonGroup-{name}, ",
                                  $".{variantClass} does not read --bit-ButtonGroup-{variant}-{name} ahead of --bit-ButtonGroup-{name}.");
        }

        foreach (var name in new[] { "color", "background", "hover-color", "hover-background", "active-background",
                                     "disabled-background", "disabled-border-color" })
        {
            StringAssert.Contains(buttons, $"var(--bit-ButtonGroup-{variant}-{name}, var(--bit-ButtonGroup-{name}, ",
                                  $"The buttons of .{variantClass} do not read --bit-ButtonGroup-{variant}-{name} ahead of --bit-ButtonGroup-{name}.");
        }

        // A variant reads a shared color variable only right behind its own twin, and never the tier of another variant.
        foreach (var block in new[] { group, buttons })
        {
            Assert.IsFalse(Regex.IsMatch(block, $@"(?<!var\(--bit-ButtonGroup-{variant}-[a-z-]+, )var\(--bit-ButtonGroup-(?:hover-|active-|disabled-|separator-)?(?:color|background|border-color)\b"),
                           $".{variantClass} reads a shared color variable without its own tier ahead of it.");
            Assert.IsFalse(Regex.IsMatch(block, $@"var\(--bit-ButtonGroup-(?!{variant}-)(?:fill|outline|text)-"),
                           $".{variantClass} reads the variables of another variant.");
        }

        // No rule shared by the three variants reads a color they each have a tier of: the group and the buttons read
        // only what their variant resolved.
        var shared = SourceFiles.StripScssComments(SourceFiles.GetScssBlock(stylesheet, "\n.bit-btg {") + SourceFiles.GetScssBlock(stylesheet, "\n.bit-btg-itm {"));
        Assert.IsFalse(Regex.IsMatch(shared, @"var\(--bit-ButtonGroup-(?:hover-|active-|separator-)?(?:color|background|border-color)\b|var\(--bit-ButtonGroup-disabled-(?:background|border-color)\b"),
                       "A rule shared by the variants reads a color variable that has a tier per variant.");
    }

    [TestMethod]
    public void BitButtonGroupShouldPublishItsColorSizeAndRoundedOnlyWhereTheyAreSet()
    {
        var root = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-btg {");

        // A group can sit in the template of another one's button, which must not inherit the outer group's Color, Size
        // or Rounded: each root starts the values those classes publish out unset, and the classes - declared further
        // down at the same weight - still win on the root that carries them.
        foreach (var property in new[] { "--bit-btg-clr", "--bit-btg-clr-fg", "--bit-btg-clr-txt", "--bit-btg-clr-brd", "--bit-btg-clr-hover", "--bit-btg-clr-active",
                                         "--bit-btg-clr-focus", "--bit-btg-clr-dark", "--bit-btg-clr-dark-hover", "--bit-btg-clr-dark-active",
                                         "--bit-btg-clr-dis", "--bit-btg-clr-dis-text", "--bit-btg-itm-min-height", "--bit-btg-itm-pad-y",
                                         "--bit-btg-itm-padding", "--bit-btg-itm-fontsize", "--bit-btg-itm-bdg-fs", "--bit-btg-itm-iconsize", "--bit-btg-rad" })
        {
            StringAssert.Contains(root, $"{property}: initial;");
        }
    }

    [TestMethod,
        DataRow("bit-btg-otl"),
        DataRow("bit-btg-txt")]
    public void BitButtonGroupShouldDrawTheLabelsOfAnUnfilledVariantInTheRoleTextColor(string variantClass)
    {
        var stylesheet = ReadStylesheet();

        // The labels of an Outline or Text group sit on the page rather than on the role's fill, so they are drawn in the
        // role's text color: a secondary or a warning main is picked to fill a surface and is under 3:1 as text on white.
        var group = SourceFiles.GetScssDeclarations(stylesheet, $"\n.{variantClass} {{");
        StringAssert.Contains(group, "--bit-btg-itm-clr-txt: var(--bit-btg-clr-fg, var(--bit-btg-clr));");
        StringAssert.Contains(group, "--bit-btg-dfl-txt: #{$clr-pri};");

        // Only the labels: the focus ring keeps the role's main.
        StringAssert.Contains(group, "--bit-btg-itm-clr-fcs: var(--bit-btg-clr);");

        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n    .bit-btg-#{$role} {"), "--bit-btg-clr-fg: #{role-text($role, $tokens)};");

        // The surface roles are written out by hand, with the text color role-text gives them: the fg of the role map - the
        // on-color a background or border role is paired with (its main is the page, or a hairline on it) and the main of a
        // foreground one.
        foreach (var (role, text) in new[] { ("pbg", "fg-pri"), ("sbg", "fg-pri"), ("tbg", "fg-pri"), ("pfg", "fg-pri"), ("sfg", "fg-sec"),
                                             ("tfg", "fg-ter"), ("pbr", "fg-pri"), ("sbr", "fg-pri"), ("tbr", "fg-pri") })
        {
            StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, $"\n.bit-btg-{role} {{"), $"--bit-btg-clr-fg: #{{$clr-{text}}};");
        }
    }

    [TestMethod]
    public void BitButtonGroupShouldDrawTheLabelsOnASurfaceRoleFillInTheRoleMapOnColor()
    {
        var stylesheet = ReadStylesheet();

        // The labels of a Fill group sit on the role's fill, so a hand-written surface role takes the on-color the role map
        // pairs it with (color-role-maps.scss): the primary foreground on the backgrounds and on the light secondary and
        // tertiary borders, the page's own color on the foregrounds and on the mid tone of the primary border - which the
        // primary foreground does not reach 4.5:1 on (WCAG 1.4.3), and white on the light borders reached barely 2:1.
        foreach (var (role, text) in new[] { ("pbg", "fg-pri"), ("sbg", "fg-pri"), ("tbg", "fg-pri"), ("pfg", "bg-pri"), ("sfg", "bg-pri"),
                                             ("tfg", "bg-pri"), ("pbr", "bg-pri"), ("sbr", "fg-pri"), ("tbr", "fg-pri") })
        {
            StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, $"\n.bit-btg-{role} {{"), $"--bit-btg-clr-txt: #{{$clr-{text}}};");
        }
    }

    [TestMethod]
    public void BitButtonGroupShouldDrawTheBadgeAsARingThatKeepsTheLabelContrast()
    {
        var stylesheet = ReadStylesheet();
        var badge = SourceFiles.StripScssComments(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg-bdg {"));

        // The badge's text is the button's own text on the button's own background, ringed rather than washed: a tint of
        // the text color under it blended the background towards the text, under 4:1 for white on the primary fill and
        // for the primary on its own tint at the badge's small size (WCAG 1.4.3).
        StringAssert.Contains(badge, "background-color: var(--bit-ButtonGroup-badge-background, transparent);");
        StringAssert.Contains(badge, "box-shadow: inset 0 0 0 $shp-border-width var(--bit-ButtonGroup-badge-color, currentcolor);");
        Assert.IsFalse(SourceFiles.StripScssComments(SourceFiles.GetScssBlock(stylesheet, "\n.bit-btg-bdg {")).Contains("translucent("),
                       "The badge is tinted with its own text color again.");
    }

    [TestMethod]
    public void BitButtonGroupShouldShareAFullWidthRowEquallyBetweenItsButtons()
    {
        var stylesheet = ReadStylesheet();
        const string selector = "\n.bit-btg-flw:where(:not(.bit-btg-vrt):not(.bit-btg-wrp)) .bit-btg-itm {";

        // A basis of zero takes the texts out of the sum. The width floor is Justified's to give up, not this rule's.
        var rule = SourceFiles.GetScssBlock(stylesheet, selector);

        StringAssert.Contains(rule, "flex: 1 1 0;");
        Assert.IsFalse(rule.Contains("min-width"), "A full width group cuts its labels short.");

        // The rules of the same weight that keep the buttons at their natural width come after it.
        Assert.IsTrue(stylesheet.IndexOf(selector) < stylesheet.IndexOf("\n.bit-btg-scr,\n.bit-btg-scb {"), "A scrolling group shares its row out.");
    }

    [TestMethod]
    public void BitButtonGroupShouldCountItsBorderTowardsItsHeight()
    {
        var stylesheet = ReadStylesheet();

        // The group, whose box owns the border, has the control height as a floor of its own, so the border that counts
        // is the one that is really drawn.
        const string floor = "var(--bit-btg-itm-min-height, var(--bit-ButtonGroup-min-height, #{$siz-ctrl-md}))";
        var root = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg {");
        StringAssert.Contains(root, $"min-height: {floor};");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n    &:where(.bit-btg-vrt) {"), $"min-width: {floor};");

        // The border comes off the floor size of the buttons, on the axis across them alone: the height of a row and the
        // width of a column of icons. One thinner than a pixel comes off as the whole pixel it can be drawn as.
        StringAssert.Contains(root, "--bit-btg-brd-wid: var(--bit-ButtonGroup-border-width, #{$shp-border-width});");
        StringAssert.Contains(root, "--bit-btg-itm-off: calc(2 * max(var(--bit-btg-brd-wid), min(1px, 100 * var(--bit-btg-brd-wid))));");
        StringAssert.Contains(root, "--bit-btg-itm-off-hgt: var(--bit-btg-itm-off);");
        StringAssert.Contains(root, "--bit-btg-itm-off-wid: 0px;");

        var vertical = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg-vrt {");
        StringAssert.Contains(vertical, "--bit-btg-itm-off-hgt: 0px;");
        StringAssert.Contains(vertical, "--bit-btg-itm-off-wid: var(--bit-btg-itm-off);");
        StringAssert.Contains(stylesheet, "min-width: calc(var(--bit-btg-itm-min-height, var(--bit-ButtonGroup-min-height, #{$siz-ctrl-md})) - var(--bit-btg-itm-off-wid));");

        // The layouts whose buttons draw the outline themselves have no border of the group's to leave room for.
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg-dtc {"), "--bit-btg-brd-wid: 0px;");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-btg-wrp:not(.bit-btg-dtc) {"), "--bit-btg-brd-wid: 0px;");

        // A border width of a plain 0 is documented, and calc() cannot subtract it unless it is registered as a length.
        var registration = SourceFiles.GetScssBlock(stylesheet, "\n@property --bit-btg-brd-wid {");
        StringAssert.Contains(registration, "syntax: \"<length>\";");
        StringAssert.Contains(registration, "inherits: true;");
    }

    [TestMethod]
    public void BitButtonGroupShouldDrawTheFocusRingOfItsEndsAlongItsCorners()
    {
        var stylesheet = ReadStylesheet();

        // The corner is inherited, so it is the one the group really has, whatever set it. The group and the state sit in
        // a :where(), so a radius an app hands a button through a class of its own is kept. Each layout is left out of the
        // corners its buttons do not reach.
        (string Selector, string Corner)[] corners =
        [
            (":where(.bit-btg:not(.bit-btg-wrp)) > .bit-btg-fst", "start-start"),
            (":where(.bit-btg:not(.bit-btg-wrp, .bit-btg-vrt, .bit-btg-scb)) > .bit-btg-fst", "end-start"),
            (":where(.bit-btg-vrt:not(.bit-btg-wrp, .bit-btg-scb)) > .bit-btg-fst", "start-end"),
            (":where(.bit-btg:not(.bit-btg-wrp, .bit-btg-vrt, .bit-btg-flw.bit-btg-scr, .bit-btg-flw.bit-btg-scb)) > .bit-btg-lst", "start-end"),
            (":where(.bit-btg-vrt:not(.bit-btg-wrp)) > .bit-btg-lst", "end-start"),
            (":where(.bit-btg:not(.bit-btg-wrp, .bit-btg-scb, .bit-btg-flw.bit-btg-scr:not(.bit-btg-vrt))) > .bit-btg-lst", "end-end"),
        ];

        foreach (var (selector, corner) in corners)
        {
            StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, $"\n{selector}:where(:focus-visible) {{"), $"border-{corner}-radius: inherit;");
        }
    }

    private static string ReadStylesheet() => SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Buttons", "ButtonGroup", "BitButtonGroup.scss");

    [GeneratedRegex(@"^//\s+(--bit-ButtonGroup-[a-z-]+)\s", RegexOptions.Multiline)]
    private static partial Regex DocumentedVariable();

    [GeneratedRegex(@"var\((--bit-ButtonGroup-[a-z-]+)[,)]")]
    private static partial Regex ReadVariable();

    [GeneratedRegex(@"(^|[;{\s])--bit-ButtonGroup-[a-z-]+\s*:", RegexOptions.Multiline)]
    private static partial Regex DeclaredVariable();
}
