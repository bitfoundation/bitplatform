using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Notifications.SnackBar;

/// <summary>
/// Pins what a bUnit render cannot see of the snack bar: the public --bit-SnackBar-* custom properties, which are
/// read off the stylesheet with a fallback and never declared there so they inherit, and the parts of the layout
/// and the colors that only exist in CSS.
/// </summary>
[TestClass]
public class BitSnackBarStylesheetTests
{
    private static readonly string[] _publicVariables =
    [
        "--bit-SnackBar-z-index",
        "--bit-SnackBar-offset",
        "--bit-SnackBar-offset-block",
        "--bit-SnackBar-offset-inline",
        "--bit-SnackBar-gap",
        "--bit-SnackBar-min-width",
        "--bit-SnackBar-max-width",
        "--bit-SnackBar-background",
        "--bit-SnackBar-color",
        "--bit-SnackBar-border-color",
        "--bit-SnackBar-border-width",
        "--bit-SnackBar-fill-background",
        "--bit-SnackBar-fill-color",
        "--bit-SnackBar-fill-border-color",
        "--bit-SnackBar-fill-border-width",
        "--bit-SnackBar-outline-background",
        "--bit-SnackBar-outline-color",
        "--bit-SnackBar-outline-border-color",
        "--bit-SnackBar-outline-border-width",
        "--bit-SnackBar-text-background",
        "--bit-SnackBar-text-color",
        "--bit-SnackBar-text-border-color",
        "--bit-SnackBar-text-border-width",
        "--bit-SnackBar-radius",
        "--bit-SnackBar-shadow",
        "--bit-SnackBar-padding",
        "--bit-SnackBar-title-font-size",
        "--bit-SnackBar-title-font-weight",
        "--bit-SnackBar-body-font-size",
        "--bit-SnackBar-icon-color",
        "--bit-SnackBar-icon-size",
        "--bit-SnackBar-progress-color",
        "--bit-SnackBar-progress-height",
    ];

    [TestMethod]
    public void BitSnackBarStylesheetShouldReadEveryPublicVariableWithAFallback()
    {
        var rules = GetRules(ReadStylesheet());

        foreach (var name in _publicVariables)
        {
            Assert.IsTrue(Regex.IsMatch(rules, $@"var\({Regex.Escape(name)},\s*[^)\s]"), $"{name} is not read with a fallback.");
        }
    }

    [TestMethod]
    public void BitSnackBarStylesheetShouldNeverDeclareAPublicVariable()
    {
        var rules = GetRules(ReadStylesheet());

        Assert.IsFalse(Regex.IsMatch(rules, @"--bit-SnackBar-[A-Za-z-]+\s*:"), "A public variable is declared, which stops it inheriting.");
    }

    [TestMethod]
    public void BitSnackBarStylesheetShouldReadNoPublicVariableItDoesNotDocument()
    {
        var stylesheet = ReadStylesheet();

        var read = Regex.Matches(GetRules(stylesheet), @"var\((--bit-SnackBar-[A-Za-z-]+)").Select(m => m.Groups[1].Value).Distinct().Order().ToArray();
        var documented = Regex.Matches(GetHeader(stylesheet), @"(--bit-SnackBar-[A-Za-z-]+)").Select(m => m.Groups[1].Value).Distinct().Order().ToArray();

        CollectionAssert.AreEqual(_publicVariables.Order().ToArray(), read);
        CollectionAssert.AreEqual(read, documented);
    }

    [TestMethod,
        DataRow("otl", "outline"),
        DataRow("txt", "text")
    ]
    public void BitSnackBarUnfilledVariantsShouldReadTheRoleForegroundAsText(string variant, string name)
    {
        var rules = GetRules(ReadStylesheet());

        // A role's main color is picked to be a fill; on the page surface the text takes the shade meant to be read.
        StringAssert.Contains(rules, "--bit-snb-clr-txt: #{role($tokens, fg)};");
        StringAssert.Contains(GetRule(rules, variant), $"--bit-snb-clr: var(--bit-snb-clr-txt, var(--bit-SnackBar-{name}-color, var(--bit-SnackBar-color, #{{$clr-inf-fg}})));");
    }

    [TestMethod]
    public void BitSnackBarUnfilledVariantsShouldReadEveryRoleThroughTheSharedForeground()
    {
        var rules = GetRules(ReadStylesheet());

        // The shared map already gives a background or border role its on color as fg (BitColorRoleMapsTests), so the
        // snack bar reads the same slot as every other component instead of special-casing those roles itself.
        Assert.IsFalse(rules.Contains("--bit-snb-clr-txt: #{role($tokens, on)};"), "The snack bar special-cases the text of a role.");
    }

    [TestMethod,
        DataRow("tst", "top: var(--bit-snb-off-top);"),
        DataRow("tcn", "top: var(--bit-snb-off-top);"),
        DataRow("ten", "top: var(--bit-snb-off-top);"),
        DataRow("bst", "bottom: var(--bit-snb-off-bottom);"),
        DataRow("bcn", "bottom: var(--bit-snb-off-bottom);"),
        DataRow("ben", "bottom: var(--bit-snb-off-bottom);")
    ]
    public void BitSnackBarPositionsShouldClearTheSafeArea(string position, string declaration)
    {
        var rules = GetRules(ReadStylesheet());
        var rule = GetRule(rules, position);

        StringAssert.Contains(rule, declaration);
        StringAssert.Contains(rules, "--bit-snb-off-top: calc(var(--bit-snb-off-block) + env(safe-area-inset-top, 0px));");
        StringAssert.Contains(rules, "--bit-snb-off-bottom: calc(var(--bit-snb-off-block) + env(safe-area-inset-bottom, 0px));");

        // The sides clear the safe area too - the notch of a phone in landscape is on one of them - and a centered
        // stack is centered in what they leave rather than on the whole screen.
        StringAssert.Contains(rule, "left: var(--bit-snb-off-left);");
        StringAssert.Contains(rule, "right: var(--bit-snb-off-right);");
        Assert.IsFalse(rule.Contains("translateX"), $"{position} is centered on the whole screen.");
        StringAssert.Contains(rules, "--bit-snb-off-left: calc(var(--bit-snb-off-inline) + env(safe-area-inset-left, 0px));");
        StringAssert.Contains(rules, "--bit-snb-off-right: calc(var(--bit-snb-off-inline) + env(safe-area-inset-right, 0px));");
        StringAssert.Contains(rules, "max-width: calc(100% - var(--bit-snb-off-left) - var(--bit-snb-off-right));");
    }

    [TestMethod,
        DataRow("block"),
        DataRow("inline")
    ]
    public void BitSnackBarOffsetOfAnAxisShouldFallBackToTheSharedOneAndLoseToTheParameter(string axis)
    {
        var rules = GetRules(ReadStylesheet());

        StringAssert.Contains(rules, $"--bit-snb-off-{axis}: var(--bit-snb-off, var(--bit-SnackBar-offset-{axis}, var(--bit-SnackBar-offset, #{{spacing(1)}})));");

        // The variable the Offset parameter writes has to stay unset without it, or it would always win over the public ones.
        StringAssert.Contains(rules, "--bit-snb-off: initial;");
        Assert.IsFalse(Regex.IsMatch(rules, @"--bit-snb-off\s*:(?!\s*initial;)"), "--bit-snb-off is given a value by the stylesheet.");
    }

    [TestMethod]
    public void BitSnackBarOffsetOfEachAxisShouldBeRegisteredAsALength()
    {
        var stylesheet = ReadStylesheet();

        // Unregistered, a plain 0 stays a number, which calc() cannot add the safe area to, and the stack loses its edge.
        StringAssert.Contains(stylesheet, "$snb-length-properties: off-block, off-inline;");
        StringAssert.Contains(stylesheet, "@property --bit-snb-#{$name} {\n        syntax: \"<length-percentage>\";\n        inherits: false;\n        initial-value: 8px;");
    }

    [TestMethod,
        DataRow("tlf", "top: var(--bit-snb-off-top);", "left: var(--bit-snb-off-left);"),
        DataRow("trg", "top: var(--bit-snb-off-top);", "right: var(--bit-snb-off-right);"),
        DataRow("blf", "bottom: var(--bit-snb-off-bottom);", "left: var(--bit-snb-off-left);"),
        DataRow("brg", "bottom: var(--bit-snb-off-bottom);", "right: var(--bit-snb-off-right);"),
        DataRow("clf", "bottom: var(--bit-snb-off-bottom);", "left: var(--bit-snb-off-left);"),
        DataRow("crg", "bottom: var(--bit-snb-off-bottom);", "right: var(--bit-snb-off-right);"),
        DataRow("cst", "bottom: var(--bit-snb-off-bottom);", "left: var(--bit-snb-off-left);"),
        DataRow("cen", "bottom: var(--bit-snb-off-bottom);", "right: var(--bit-snb-off-right);"),
        DataRow("ctr", "bottom: var(--bit-snb-off-bottom);", "left: var(--bit-snb-off-left);")
    ]
    public void BitSnackBarCornerAndCenteredPositionsShouldClearTheSafeArea(string position, string blockDeclaration, string inlineDeclaration)
    {
        var rule = GetRule(GetRules(ReadStylesheet()), position);

        StringAssert.Contains(rule, blockDeclaration);
        StringAssert.Contains(rule, inlineDeclaration);

        // Pinned by the raw offsets, a stack ignores the notch; centered by a translate, it is centered on the
        // whole screen rather than on the part of it that is safe to draw on.
        Assert.IsFalse(rule.Contains("var(--bit-snb-off-block)"), $"{position} ignores the safe area of the block axis.");
        Assert.IsFalse(rule.Contains("var(--bit-snb-off-inline)"), $"{position} ignores the safe area of the inline axis.");
        Assert.IsFalse(rule.Contains("translate"), $"{position} is centered on the whole screen.");
    }

    [TestMethod]
    public void BitSnackBarItemsShouldSpanTheStackOnAPhoneUnlessAMinWidthIsGiven()
    {
        var rules = GetRules(ReadStylesheet());

        StringAssert.Contains(rules, "@include xs {\n    .bit-snb {\n        --bit-snb-min-w: 100%;");
        StringAssert.Contains(GetRule(rules, "itm"), "min-width: min(100%, var(--bit-SnackBar-min-width, var(--bit-snb-min-w, 0px)));");
    }

    [TestMethod]
    public void BitSnackBarShouldLetAParameterWinOverItsPublicVariable()
    {
        var rules = GetRules(ReadStylesheet());

        // An explicit Size publishes these, so they are read before the variable, which only restyles the medium item
        // an unset one stands for.
        StringAssert.Contains(rules, "padding: var(--bit-snb-pad, var(--bit-SnackBar-padding, #{spacing(1.25)}));");
        StringAssert.Contains(rules, "font-size: var(--bit-snb-ico-fs, var(--bit-SnackBar-icon-size, #{$siz-icon-md}));");
        StringAssert.Contains(rules, "font-size: var(--bit-snb-ttl-fs, var(--bit-SnackBar-title-font-size, #{$tg-fs-md}));");
        StringAssert.Contains(rules, "font-size: var(--bit-snb-bdy-fs, var(--bit-SnackBar-body-font-size, #{$tg-fs-sm}));");

        // So does the explicit Color of an item, for every color its role paints; the page surface the unfilled
        // variants float on is the variable's alone.
        var fill = GetRule(rules, "fil");
        StringAssert.Contains(fill, "--bit-snb-clr: var(--bit-snb-fg, var(--bit-SnackBar-fill-color, var(--bit-SnackBar-color, #{$clr-inf-text})));");
        StringAssert.Contains(fill, "--bit-snb-clr-bg: var(--bit-snb-bg, var(--bit-SnackBar-fill-background, var(--bit-SnackBar-background, #{$clr-inf})));");
        StringAssert.Contains(fill, "--bit-snb-clr-brd: var(--bit-snb-bg, var(--bit-SnackBar-fill-border-color, var(--bit-SnackBar-border-color, #{$clr-inf})));");
        StringAssert.Contains(GetRule(rules, "otl"), "--bit-snb-clr-bg: var(--bit-SnackBar-outline-background, var(--bit-SnackBar-background, #{$clr-bg-pri}));");

        // The one left in front is fed by no parameter: the phone-width floor comes from a media query.
        var publicFirst = Regex.Matches(rules, @"var\(--bit-SnackBar-[a-z-]+, var\(--bit-snb-([a-z-]+)").Select(m => m.Groups[1].Value).Order().ToArray();
        CollectionAssert.AreEqual(new[] { "min-w" }, publicFirst);
    }

    [TestMethod,
        DataRow("fill", "fil"),
        DataRow("outline", "otl"),
        DataRow("text", "txt")]
    public void BitSnackBarShouldReadTheVariablesOfItsVariantAheadOfTheSharedOnes(string variant, string suffix)
    {
        var rules = GetRules(ReadStylesheet());
        var rule = GetRule(rules, suffix);

        // Each variant reads a tier of its own ahead of every shared color variable and of the border width it decides
        // on, so a theme can set one look apart from the other two on :root - a neutral hairline around the outlined
        // items without a border on every filled one.
        foreach (var name in new[] { "color", "background", "border-color", "border-width" })
        {
            StringAssert.Contains(rule, $"var(--bit-SnackBar-{variant}-{name}, var(--bit-SnackBar-{name}, ",
                                  $".bit-snb-{suffix} does not read --bit-SnackBar-{variant}-{name} ahead of --bit-SnackBar-{name}.");
        }

        // A variant reads a shared variable only right behind its own twin, and never the tier of another variant.
        Assert.IsFalse(Regex.IsMatch(rule, $@"(?<!var\(--bit-SnackBar-{variant}-[a-z-]+, )var\(--bit-SnackBar-(?:color|background|border-color|border-width)\b"),
                       $".bit-snb-{suffix} reads a shared variable without its own tier ahead of it.");
        Assert.IsFalse(Regex.IsMatch(rule, $@"var\(--bit-SnackBar-(?!{variant}-)(?:fill|outline|text)-"),
                       $".bit-snb-{suffix} reads the variables of another variant.");

        // The item itself paints what the variants resolve, and reads none of those shared variables on its own.
        StringAssert.Contains(GetRule(rules, "itm"), "border-width: var(--bit-snb-brd-w);");
        Assert.IsFalse(Regex.IsMatch(GetRule(rules, "itm"), @"var\(--bit-SnackBar-(?:color|background|border-color|border-width)\b"),
                       "The item reads a variable the variants have a tier of.");
    }

    [TestMethod]
    public void BitSnackBarShouldPublishItsColorAndSizeOnlyWhereTheyAreSet()
    {
        var item = GetRule(GetRules(ReadStylesheet()), "itm");

        // A snack bar can be rendered in the template of an item of another one, whose items must not inherit the outer
        // item's Color or Size: each item starts the values those classes publish out unset, and the classes - declared
        // further down at the same weight - still win on the item that carries them.
        foreach (var property in new[] { "--bit-snb-bg", "--bit-snb-fg", "--bit-snb-clr-txt", "--bit-snb-gap", "--bit-snb-pad", "--bit-snb-hdr-gap",
                                         "--bit-snb-ttl-fs", "--bit-snb-bdy-fs", "--bit-snb-ico-fs", "--bit-snb-cbt-size" })
        {
            StringAssert.Contains(item, $"{property}: initial;");
        }
    }

    [TestMethod]
    public void BitSnackBarTitleAndIconShouldShareTheirMiddleWithTheDismissButton()
    {
        var rules = GetRules(ReadStylesheet());

        // The two move together or not at all, so a browser that can only do one of them keeps them beside each other.
        var block = SourceFiles.GetScssBlock(rules, "\n@supports (height: 1lh) and selector(:has(*)) {");

        StringAssert.Contains(block, ".bit-snb-ttl:where(:has(+ .bit-snb-cbt)) {");
        StringAssert.Contains(block, "padding-block-start: max(0px, calc((var(--bit-snb-cbt-size, #{$siz-ctrl-md}) - 1lh) / 2));");
        StringAssert.Contains(block, ".bit-snb-ict:where(:has(+ .bit-snb-cbt, + .bit-snb-ttl + .bit-snb-cbt)) {");
        StringAssert.Contains(block, "min-height: var(--bit-snb-cbt-size, #{$siz-ctrl-md});");

        // text-overflow draws no ellipsis in a flex box.
        Assert.IsFalse(GetRule(rules, "ttl").Contains("display:"), "A title kept to one line loses its ellipsis.");
    }

    [TestMethod]
    public void BitSnackBarCountdownBarShouldFollowAPageLevelRightToLeftDirection()
    {
        var rules = GetRules(ReadStylesheet());

        StringAssert.Contains(rules, ".bit-snb-prb:is(:dir(rtl), .bit-snb.bit-rtl > .bit-snb-itm > *) {\n    transform-origin: right center;");
    }

    /// <summary>
    /// The stylesheet with its leading comment block cut off, so a name documented there is not mistaken for one read.
    /// </summary>
    private static string GetRules(string stylesheet) => stylesheet[stylesheet.IndexOf("\n.bit-snb {")..];

    /// <summary>
    /// The body of the top-level rule of one class, up to the brace that closes it at the start of a line.
    /// </summary>
    private static string GetRule(string rules, string suffix) => Regex.Match(rules, $@"\n\.bit-snb-{suffix} \{{.*?\n\}}", RegexOptions.Singleline).Value;

    private static string GetHeader(string stylesheet) => stylesheet[..stylesheet.IndexOf("\n.bit-snb {")];

    private static string ReadStylesheet() => SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Notifications", "SnackBar", "BitSnackBar.scss");
}
