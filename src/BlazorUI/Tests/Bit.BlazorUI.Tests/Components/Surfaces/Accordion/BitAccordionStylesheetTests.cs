using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Accordion;

/// <summary>
/// Pins the contract of the public --bit-Accordion-* CSS variables, which a bUnit render cannot see: they are read
/// with a fallback and never declared (so they inherit from :root, an ancestor or the Style of an instance), and the
/// parameters the instance asks for itself win over a value inherited from an ancestor.
/// </summary>
[TestClass]
public class BitAccordionStylesheetTests
{
    // The rule of the whole accordion under the pointer: not disabled, read-only or busy.
    private const string HoverRule = "\n.bit-acd:not(.bit-dis, .bit-acd-rdo, :has(> .bit-acd-hwr > .bit-acd-hed > .bit-acd-bsy)) {";

    private static readonly string[] PublicVariables =
    [
        "--bit-Accordion-color",
        "--bit-Accordion-background",
        "--bit-Accordion-border-color",
        "--bit-Accordion-border-width",
        "--bit-Accordion-radius",
        "--bit-Accordion-shadow",
        "--bit-Accordion-hover-background",
        "--bit-Accordion-hover-border-color",
        "--bit-Accordion-hover-shadow",
        "--bit-Accordion-expanded-background",
        "--bit-Accordion-expanded-border-color",
        "--bit-Accordion-expanded-shadow",
        "--bit-Accordion-font-size",
        "--bit-Accordion-header-padding",
        "--bit-Accordion-header-hover-background",
        "--bit-Accordion-header-active-background",
        "--bit-Accordion-header-expanded-background",
        "--bit-Accordion-header-expanded-color",
        "--bit-Accordion-title-color",
        "--bit-Accordion-title-font-size",
        "--bit-Accordion-title-font-weight",
        "--bit-Accordion-description-color",
        "--bit-Accordion-icon-size",
        "--bit-Accordion-icon-color",
        "--bit-Accordion-expander-color",
        "--bit-Accordion-content-padding",
        "--bit-Accordion-content-background",
        "--bit-Accordion-divider-color",
        "--bit-Accordion-focus-color",
        "--bit-Accordion-disabled-color",
        "--bit-Accordion-disabled-background",
    ];

    [TestMethod]
    public void BitAccordionShouldReadEveryPublicVariableWithAFallbackAndNeverDeclareIt()
    {
        var stylesheet = SourceFiles.StripScssComments(ReadStylesheet());

        foreach (var variable in PublicVariables)
        {
            // A variable of the hover or expanded state of the whole accordion is published bare into the private
            // variable of its state: unset, it leaves that one guaranteed-invalid, so the root's read of the states
            // falls on to the next state and then to the value at rest, which is its fallback.
            var publishedIntoAState = Regex.IsMatch(stylesheet, $@"--bit-acd-[a-z]+-(hov|exp): var\({Regex.Escape(variable)}\);");

            Assert.IsTrue(publishedIntoAState || stylesheet.Contains($"var({variable}, "), $"{variable} is never read with a fallback.");
            Assert.IsFalse(Regex.IsMatch(stylesheet, $@"(^|[\s;{{]){Regex.Escape(variable)}\s*:", RegexOptions.Multiline), $"{variable} is declared, which stops it from inheriting.");
        }

        // Every public variable the stylesheet reads is one the list above (and the demo page) documents.
        var read = Regex.Matches(stylesheet, @"var\((--bit-Accordion-[a-z-]+)").Select(m => m.Groups[1].Value).Distinct();

        CollectionAssert.IsSubsetOf(read.ToArray(), PublicVariables);
    }

    [TestMethod]
    public void BitAccordionShouldDocumentEveryPublicVariableOnTheDemoPage()
    {
        // The demo page's CSS variables table is the only source of these names the site and the MCP server have,
        // so a variable the stylesheet reads but the table leaves out is one nobody gets to know about.
        var demo = SourceFiles.Read("Demo", "Client", "Bit.BlazorUI.Demo.Client.Core", "Pages", "Components", "Surfaces", "Accordion", "BitAccordionDemo.razor.cs");

        var documented = Regex.Matches(demo, @"Name = ""(--bit-Accordion-[a-z-]+)""").Select(m => m.Groups[1].Value).ToArray();

        CollectionAssert.AreEquivalent(PublicVariables, documented);
    }

    [TestMethod]
    public void BitAccordionShouldLetBackgroundAndBorderWinOverAnInheritedVariable()
    {
        var stylesheet = ReadStylesheet();

        // The fill and the outline are resolved into private variables on the root, which the Background and Border
        // classes declared after it replace on the same element, so a value inherited from an ancestor does not undo
        // the parameters.
        var root = SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd {");

        StringAssert.Contains(root, "--bit-acd-bg: var(--bit-Accordion-background, #{$clr-bg-pri});");
        StringAssert.Contains(root, "--bit-acd-brd: var(--bit-Accordion-border-color, #{$clr-brd-pri});");
        StringAssert.Contains(root, "background-color: var(--bit-acd-bg-hov, var(--bit-acd-bg-exp, var(--bit-acd-bg)));");

        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-tbg {"), "--bit-acd-bg: #{$clr-bg-ter};");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-sbr {"), "--bit-acd-brd: #{$clr-brd-sec};");

        Assert.IsTrue(stylesheet.IndexOf("\n.bit-acd {", System.StringComparison.Ordinal) < stylesheet.IndexOf("\n.bit-acd-tbg {", System.StringComparison.Ordinal));
    }

    [TestMethod]
    public void BitAccordionShouldPaintTheWholeAccordionFromItsHoverAndExpandedStates()
    {
        var stylesheet = ReadStylesheet();
        var root = SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd {");

        // The root paints from the state it is in - under the pointer, then expanded, then at rest - and the states
        // only move the variables it paints from, so a root the app paints through Class or Classes keeps that paint.
        StringAssert.Contains(root, "box-shadow: var(--bit-acd-shd-hov, var(--bit-acd-shd-exp, var(--bit-Accordion-shadow, none)));");
        StringAssert.Contains(root, "$shp-border-style var(--bit-acd-brd-hov, var(--bit-acd-brd-exp, var(--bit-acd-brd)));");

        // Each state publishes its public variable alone: an unset one leaves the private one guaranteed-invalid, so the
        // root's chain moves on to the next state and then to the value at rest, and nothing reads a public variable
        // ahead of what the Background and Border classes publish. A disabled accordion keeps the look it has at rest,
        // its outline and elevation included.
        var expanded = SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-exp:not(.bit-dis) {");

        StringAssert.Contains(expanded, "--bit-acd-shd-exp: var(--bit-Accordion-expanded-shadow);");
        StringAssert.Contains(expanded, "--bit-acd-bg-exp: var(--bit-Accordion-expanded-background);");
        StringAssert.Contains(expanded, "--bit-acd-brd-exp: var(--bit-Accordion-expanded-border-color);");
        Assert.IsFalse(stylesheet.Contains("\n.bit-acd-exp {"), "A disabled accordion takes the expanded outline and elevation.");

        // Hover is the pointer anywhere over the accordion, on a device that has one. A disabled, read-only or busy
        // accordion answers the pointer with nothing, the way its header does not, and one with the pointer over an
        // accordion nested in its panel leaves the hover look to that one.
        var hover = SourceFiles.GetScssBlock(stylesheet, HoverRule);

        StringAssert.Contains(hover, "@media (hover: hover) {");
        StringAssert.Contains(SourceFiles.GetScssBlock(hover, "&:hover:not(:has(.bit-acd:hover)) {"), "--bit-acd-shd-hov: var(--bit-Accordion-hover-shadow);");
        StringAssert.Contains(hover, "--bit-acd-bg-hov: var(--bit-Accordion-hover-background);");
        StringAssert.Contains(hover, "--bit-acd-brd-hov: var(--bit-Accordion-hover-border-color);");
        Assert.AreEqual(3, Regex.Matches(hover, @"&:hover:not\(:has\(\.bit-acd:hover\)\)").Count);

        // Read by the root alone, so registered as not inheriting - an outer accordion's state never reaches one nested
        // in its panel - and still reset on the root with the rest for a browser without @property.
        StringAssert.Contains(stylesheet, "\n$acd-root-only-properties: bg-hov, brd-hov, shd-hov, bg-exp, brd-exp, shd-exp;\n");
        StringAssert.Contains(stylesheet, "@each $name in $acd-root-only-properties {\n    @property --bit-acd-#{$name} {\n        syntax: \"*\";\n        inherits: false;");

        var privateList = SourceFiles.GetPrivatePropertyLists(stylesheet).Single(l => l.Name == "acd-private-properties");

        foreach (var name in new[] { "bg-hov", "brd-hov", "shd-hov", "bg-exp", "brd-exp", "shd-exp" })
        {
            CollectionAssert.Contains(privateList.Names.ToArray(), name, $"{name} is not reset on the root.");
        }
    }

    [TestMethod]
    public void BitAccordionShouldLeaveAnExplicitBackgroundAndBorderToTheItemStates()
    {
        var stylesheet = ReadStylesheet();

        // The state rules outrank the Background and Border classes, so they skip an accordion carrying one: the hover
        // and expanded variables restyle the default fill and outline, never a choice.
        const string notBackground = ":not(.bit-acd-pbg, .bit-acd-sbg, .bit-acd-tbg, .bit-acd-rbg) {";
        const string notBorder = ":not(.bit-acd-pbr, .bit-acd-sbr, .bit-acd-tbr, .bit-acd-rbr) {";

        var expanded = SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-exp:not(.bit-dis) {");

        StringAssert.Contains(SourceFiles.GetScssBlock(expanded, $"&{notBackground}"), "--bit-acd-bg-exp:");
        StringAssert.Contains(SourceFiles.GetScssBlock(expanded, $"&{notBorder}"), "--bit-acd-brd-exp:");

        var hover = SourceFiles.GetScssBlock(stylesheet, HoverRule);

        StringAssert.Contains(SourceFiles.GetScssBlock(hover, $"&:hover:not(:has(.bit-acd:hover)){notBackground}"), "--bit-acd-bg-hov:");
        StringAssert.Contains(SourceFiles.GetScssBlock(hover, $"&:hover:not(:has(.bit-acd:hover)){notBorder}"), "--bit-acd-brd-hov:");

        // ...and those are the only rules setting them, besides the reset of the root.
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"--bit-acd-bg-exp: (?!initial;)").Count);
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"--bit-acd-brd-exp: (?!initial;)").Count);
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"--bit-acd-bg-hov: (?!initial;)").Count);
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"--bit-acd-brd-hov: (?!initial;)").Count);
    }

    [TestMethod]
    public void BitAccordionShouldKeepTheExpandedHeaderColorOffNestedAccordions()
    {
        var stylesheet = ReadStylesheet();

        // Set on the open accordion's own header line, never on the root, where it would inherit into every accordion
        // nested in the panel; and not on a disabled one, which keeps its greyed-out text.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-exp:not(.bit-dis) > .bit-acd-hwr {"), "color: var(--bit-Accordion-header-expanded-color, inherit);");
        StringAssert.DoesNotMatch(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd {"), new Regex("header-expanded-color"));

        // The hover and pressed shades do not replace an expanded fill, whose text color was picked against it; the
        // rule has the specificity of the generic one and so has to follow it.
        var expandedHover = stylesheet.IndexOf("\n.bit-acd-exp:not(.bit-dis, .bit-acd-rdo) > .bit-acd-hwr {", System.StringComparison.Ordinal);

        Assert.IsTrue(expandedHover > stylesheet.IndexOf("\n.bit-acd:not(.bit-dis, .bit-acd-rdo) > .bit-acd-hwr {", System.StringComparison.Ordinal));
        StringAssert.Contains(stylesheet[expandedHover..], "--bit-acd-hwr-sbg: var(--bit-Accordion-header-expanded-background, var(--bit-acd-hov));");
        StringAssert.Contains(stylesheet[expandedHover..], "--bit-acd-hwr-sbg: var(--bit-Accordion-header-expanded-background, var(--bit-acd-prs));");

        // The states only move the variable; the open header line at rest is the rule that paints it.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-exp > .bit-acd-hwr {"),"background-color: var(--bit-acd-hwr-sbg, var(--bit-Accordion-header-expanded-background, transparent));");
    }

    [TestMethod]
    public void BitAccordionShouldDrawTheDividerWithoutTakingRoom()
    {
        var stylesheet = ReadStylesheet();

        // An inset shadow on the panel, not a border that would add to the height of a collapsed one; the fill sits
        // on the grid row, which is no taller than what is showing of the panel.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-con {"), "box-shadow: inset 0 var(--bit-Accordion-border-width, #{$shp-border-width}) 0 0 var(--bit-Accordion-divider-color, transparent);");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-cnt {\n    display: grid;"), "background-color: var(--bit-Accordion-content-background, transparent);");
    }

    [TestMethod]
    public void BitAccordionShouldOpenARevealedPanelFromTheStylesheet()
    {
        var stylesheet = ReadStylesheet();

        // A HiddenUntilFound panel is hidden by its attribute alone, and one the browser has revealed (the class
        // without the attribute) is opened by the stylesheet before the render that expands the accordion.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-huf {"), "visibility: inherit;");
        StringAssert.Contains(stylesheet, ".bit-acd-cnt:has(> .bit-acd-cwr > .bit-acd-huf:not([hidden])) {\n    grid-template-rows: 1fr;");

        // At once, the row and the padding alike: the browser scrolls to the match as it reveals it, and a panel still
        // growing around it would move it away again.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, ".bit-acd-cnt:has(> .bit-acd-cwr > .bit-acd-huf:not([hidden])) {"), "transition: none;");
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-huf {"), "transition: none;");

        // So does the render that expands the accordion around a reveal, for where it lands ahead of the browser's
        // own reveal (WebAssembly renders inside the beforematch event) and the pair above never applies. The class is
        // on the grid row itself, so the row stops animating in an engine without :has() as well.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-rvl,\n.bit-acd-rvl > .bit-acd-cwr > .bit-acd-con {"), "transition: none;");
        Assert.IsFalse(stylesheet.Contains(":has(> .bit-acd-cwr > .bit-acd-rvl)"));
    }

    [TestMethod]
    public void BitAccordionShouldNotHoldAHiddenUntilFoundPanelBackWithADiscreteTransition()
    {
        var code = ReadStylesheet().Split('\n').Where(line => line.TrimStart().StartsWith("//", System.StringComparison.Ordinal) is false);

        // WebKit lays out a panel mid-way through a discrete content-visibility transition as already hidden, which
        // snaps the row shut; the component applies hidden="until-found" once the close has played instead.
        Assert.IsFalse(code.Any(line => line.Contains("allow-discrete")), "A discrete transition snaps a HiddenUntilFound close shut in WebKit.");
    }

    [TestMethod]
    public void BitAccordionShouldNotPaintABusyHeaderUnderThePointer()
    {
        var stylesheet = ReadStylesheet();

        // A busy header answers no click, so neither the hover nor the pressed fill offers it as one.
        foreach (var selector in new[] { "\n.bit-acd:not(.bit-dis, .bit-acd-rdo) > .bit-acd-hwr {", "\n.bit-acd-exp:not(.bit-dis, .bit-acd-rdo) > .bit-acd-hwr {" })
        {
            var block = SourceFiles.GetScssBlock(stylesheet, selector);

            StringAssert.Contains(block, "&:has(> .bit-acd-hed > .bit-acd-hdr:not(.bit-acd-bsy):hover)");
            StringAssert.Contains(block, "&:has(> .bit-acd-hed > .bit-acd-hdr:not(.bit-acd-bsy):active)");
        }
    }

    [TestMethod]
    public void BitAccordionShouldKeepTheExpanderAsFarFromTheTextAsTheIcon()
    {
        var stylesheet = ReadStylesheet();

        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-ico {"), "margin-inline-end: spacing(1);");

        // The side facing the text is the start of an expander that closes the header and the end of one that leads it.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-eiw {"), "margin-inline: spacing(1) spacing(0.625);");
        const string leading = "\n:where(.bit-acd-sei > .bit-acd-hwr > .bit-acd-hed) .bit-acd-eiw {";
        const string empty = "\n.bit-acd-eiw:where(:empty) {";
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, leading), "margin-inline: spacing(0.625) spacing(1);");

        // A template that renders nothing takes no room.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, empty), "margin-inline: 0;");

        // The three weigh the same, so source order is what decides between them.
        var wrapperIndex = stylesheet.IndexOf("\n.bit-acd-eiw {", System.StringComparison.Ordinal);
        var leadingIndex = stylesheet.IndexOf(leading, System.StringComparison.Ordinal);
        Assert.IsTrue(wrapperIndex < leadingIndex, "The margin of a leading expander has to follow the default one.");
        Assert.IsTrue(leadingIndex < stylesheet.IndexOf(empty, System.StringComparison.Ordinal), "The margin of an empty expander has to follow the other two.");

        // On the wrapper alone, which an ExpanderTemplate and the spinner share, and outside the box that turns over:
        // what stands in it has a margin of zero, which keeps an element rule of the app's from giving it one.
        foreach (var part in new[] { "eic", "spn" })
        {
            var margins = Regex.Matches(SourceFiles.GetScssBlock(stylesheet, $"\n.bit-acd-{part} {{"), @"margin[\w-]*:[^;]*;").Select(m => m.Value).ToArray();

            CollectionAssert.AreEqual(new[] { "margin: 0;" }, margins, part);
        }
    }

    [TestMethod]
    public void BitAccordionShouldKeepItsStateOffTheAccordionsInItsActions()
    {
        var stylesheet = ReadStylesheet();

        // The Actions stand in the header line beside the heading, so a rule that reaches the parts from the header line
        // hands the state of the accordion to one placed there as well.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-acd-sei > .bit-acd-hwr > .bit-acd-hed {"), "order: -1;");
        StringAssert.Contains(SourceFiles.GetScssBlock(SourceFiles.GetScssBlock(stylesheet, "\n    &.bit-dis {"), "> .bit-acd-hwr > .bit-acd-hed {"), "cursor: default;");
        StringAssert.DoesNotMatch(stylesheet, new Regex(@"\.bit-acd-sei > \.bit-acd-hwr(?! > \.bit-acd-hed)"));
    }

    [TestMethod]
    public void BitAccordionShouldPrintAHiddenUntilFoundPanelWithExpandOnPrint()
    {
        // hidden="until-found" hides the content through content-visibility, which paper would honor too.
        var print = ReadStylesheet()[ReadStylesheet().IndexOf("@media print {", System.StringComparison.Ordinal)..];

        StringAssert.Contains(print, "content-visibility: visible;");
    }

    [TestMethod]
    public void BitAccordionShouldMarkADisabledAccordionInForcedColors()
    {
        StringAssert.Contains(ReadStylesheet(), "@media (forced-colors: active) {\n    .bit-acd.bit-dis > .bit-acd-hwr > .bit-acd-hed {");
    }

    [TestMethod]
    public void BitAccordionShouldLetAParameterWinOverItsPublicVariable()
    {
        var stylesheet = ReadStylesheet();

        // An explicit Size publishes these, so they are read before the variable, which only restyles the medium
        // accordion an unset one stands for.
        StringAssert.Contains(stylesheet, "font-size: var(--bit-acd-fontsize, var(--bit-Accordion-font-size, #{$tg-fs-sm}));");
        StringAssert.Contains(stylesheet, "padding: var(--bit-acd-pad, var(--bit-Accordion-header-padding, #{spacing(1.5)}));");
        StringAssert.Contains(stylesheet, "padding: var(--bit-acd-pad, var(--bit-Accordion-content-padding, #{spacing(1.5)}));");
        StringAssert.Contains(stylesheet, "font-size: var(--bit-acd-icn-fontsize, var(--bit-Accordion-icon-size, #{$siz-icon-md}));");
        StringAssert.Contains(stylesheet, "font-size: var(--bit-acd-ttl-fontsize, var(--bit-Accordion-title-font-size, #{$tg-fs-md}));");

        // An explicit Background brings the header shades of its own fill, which the hover variables do not reach.
        foreach (var (kind, token) in new[] { ("pbg", "pri"), ("sbg", "sec"), ("tbg", "ter") })
        {
            var block = SourceFiles.GetScssBlock(stylesheet, $"\n.bit-acd-{kind} {{");

            StringAssert.Contains(block, $"--bit-acd-hov: #{{$clr-bg-{token}-hover}};");
            StringAssert.Contains(block, $"--bit-acd-prs: #{{$clr-bg-{token}-active}};");
            Assert.IsFalse(block.Contains("--bit-Accordion-"), $"A public variable wins over the {kind} Background.");
        }

        // Only an open header's own fill - a state of its own - is still read before a shade of the Background.
        var publicFirst = Regex.Matches(stylesheet, @"var\(--bit-Accordion-([a-z-]+), var\(--bit-acd-").Select(m => m.Groups[1].Value).Distinct().ToArray();
        CollectionAssert.AreEqual(new[] { "header-expanded-background" }, publicFirst);

        // A hover fill given to the whole accordion is what the default header shades fall back to, so the header under
        // the pointer does not paint the shade of the default fill over it; a Background still brings its own.
        foreach (var token in new[] { "pri", "sec" })
        {
            StringAssert.Contains(stylesheet, $"--bit-acd-hov: var(--bit-Accordion-header-hover-background, var(--bit-Accordion-hover-background, #{{$clr-bg-{token}-hover}}));");
            StringAssert.Contains(stylesheet, $"--bit-acd-prs: var(--bit-Accordion-header-active-background, var(--bit-Accordion-header-hover-background, var(--bit-Accordion-hover-background, #{{$clr-bg-{token}-active}})));");
        }
    }

    [TestMethod]
    public void BitAccordionShouldPublishItsSizeOnlyWhereItIsSet()
    {
        var root = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-acd {");

        // An accordion can sit in the panel of another one, which must not inherit the outer accordion's Size: each
        // root starts the values the size classes publish out unset, and the classes - declared further down at the
        // same weight - still win on the root that carries them. The fill and the outline are declared on every root
        // already (see BitAccordionShouldLetBackgroundAndBorderWinOverAnInheritedVariable).
        foreach (var property in new[] { "--bit-acd-pad", "--bit-acd-ttl-fontsize", "--bit-acd-fontsize", "--bit-acd-icn-fontsize" })
        {
            StringAssert.Contains(root, $"{property}: initial;");
        }
    }

    private static string ReadStylesheet()
    {
        return SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Surfaces", "Accordion", "BitAccordion.scss");
    }
}
