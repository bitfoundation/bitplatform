using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Card;

/// <summary>
/// Pins the public --bit-Card-* variables against the stylesheet that reads them, which a bUnit render cannot see:
/// every variable the header documents is read somewhere with a fallback, none of them is ever declared (so they keep
/// inheriting from :root and the ancestors), and nothing is read that the header does not document.
/// </summary>
[TestClass]
public partial class BitCardStylesheetTests
{
    [TestMethod]
    public void BitCardShouldReadEveryPublicVariableItDocuments()
    {
        var stylesheet = ReadStylesheet();

        var documented = DocumentedVariables(stylesheet);

        Assert.IsTrue(documented.Length > 0, "The stylesheet documents no public variable.");

        foreach (var name in documented)
        {
            // The accent color is the one read with no fallback, on purpose: the bar is only drawn where it, or an
            // Accent, gives it a color (see BitCardShouldOnlyDrawTheAccentBarWhereItHasAColor).
            if (name == AccentColorVariable)
            {
                StringAssert.Contains(stylesheet, $"var({name})", $"{name} is documented but never read.");
                continue;
            }

            StringAssert.Contains(stylesheet, $"var({name}, ", $"{name} is documented but never read with a fallback.");
        }
    }

    [TestMethod]
    public void BitCardShouldLetTheTitleGiveWayToTheActionsRatherThanCapItsWidth()
    {
        var stylesheet = ReadStylesheet();
        var root = Block(stylesheet, ".bit-crd");

        // A cap on the card would also hold back a Width asked for, and cut the surface short of a body that cannot shrink.
        StringAssert.Contains(root, "width: fit-content;");
        Assert.IsFalse(root.Contains("max-width:", System.StringComparison.Ordinal), "The card caps its own width.");

        // Beside the actions, the longest word of the title no longer counts in how narrow the card can get.
        var texts = SourceFiles.GetScssBlock(stylesheet, "\n:where(.bit-crd-hdr:has(> .bit-crd-act) > .bit-crd-htx) > .bit-crd-ttl,");
        StringAssert.Contains(texts, "> .bit-crd-sub {");
        StringAssert.Contains(texts, "overflow-wrap: anywhere;");
    }

    [TestMethod]
    public void BitCardShouldMoveTheActionsUnderTheTitleWhereTheTwoDoNotFit()
    {
        var stylesheet = ReadStylesheet();

        // Only in a header the card lays out itself (see BitCardShouldMarkOnlyAHeaderOfItsOwnWithActions), and only for
        // actions that render something.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-crd-hdr:where(.bit-crd-hac:has(> .bit-crd-act:not(:empty))) {"), "flex-wrap: wrap;");

        // The basis is the room the title keeps before the actions move, the max-width lets a shorter title keep less, and
        // the margin holds the actions at the end of the header.
        var texts = SourceFiles.GetScssBlock(stylesheet, "\n:where(.bit-crd-hac:has(> .bit-crd-act:not(:empty))) > .bit-crd-htx {");
        StringAssert.Contains(texts, "flex-basis: min(#{spacing(12)}, 33%);");
        StringAssert.Contains(texts, "max-width: max-content;");
        StringAssert.Contains(texts, "margin-inline-end: auto;");

        // On their own line the actions are held to the card, and stay at its end.
        var actions = SourceFiles.GetScssBlock(stylesheet, "\n:where(.bit-crd-hac) > .bit-crd-act {");
        StringAssert.Contains(actions, "max-width: 100%;");
        StringAssert.Contains(actions, "justify-content: safe flex-end;");
        Assert.IsFalse(actions.Contains("flex-shrink", System.StringComparison.Ordinal), "The actions would stack beside the title of a header kept on one line.");

        // They wrap only where the header may, and where they are all as wide as their content: a control as wide as the slot
        // would take a line for itself.
        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n:where(.bit-crd-hac) > .bit-crd-act:where(:not(:has(> :not(#{$crd-act-inline})))) {"), "flex-wrap: inherit;");
    }

    [TestMethod]
    public void BitCardShouldOnlyDrawTheAccentBarWhereItHasAColor()
    {
        var stylesheet = ReadStylesheet();

        var bar = Block(stylesheet, ".bit-crd::after");

        // A layer over the whole surface, taking the corner of the card and letting the pointer through, whose
        // inline-start border is the bar: it moves nothing inside the card and follows the direction it is laid out in.
        StringAssert.Contains(bar, "inset: 0;");
        StringAssert.Contains(bar, "position: absolute;");
        StringAssert.Contains(bar, "pointer-events: none;");
        StringAssert.Contains(bar, "border-radius: inherit;");

        // The Accent first, then the public variable - and no fallback after them, so a card given neither has the whole
        // declaration invalid at computed-value time and draws no bar, rather than a bar in some default color.
        StringAssert.Contains(bar, "border-inline-start: var(--bit-Card-accent-width, calc(2 * #{$shp-border-width-thick})) solid var(--bit-crd-acc, var(--bit-Card-accent-color));");
        Assert.IsFalse(stylesheet.Contains($"var({AccentColorVariable}, "), "The accent color is given a fallback, which would draw a bar on every card.");

        // Nothing but the bar's own rule draws it: the other rules touching it set its color alone, which a card with no
        // bar has no border style to show.
        foreach (Match match in Regex.Matches(SourceFiles.StripScssComments(stylesheet), @"border-inline-start(-[a-z]+)?\s*:"))
        {
            Assert.IsTrue(match.Value.StartsWith("border-inline-start:") || match.Value.StartsWith("border-inline-start-color"),
                          $"A rule sets {match.Value} on the card.");
        }

        Assert.AreEqual(1, Regex.Matches(stylesheet, @"border-inline-start:").Count, "The bar is drawn by more than one rule.");
    }

    [TestMethod]
    public void BitCardAccentBarShouldCoverTheRuleOfTheCard()
    {
        var stylesheet = ReadStylesheet();

        // The layer is placed against the padding box, inside the rule, so it is pulled out over it: the bar lies over the
        // start side of an Outlined card's rule, and the corner it inherits is the corner of the box it is drawn on.
        StringAssert.Contains(Block(stylesheet, ".bit-crd::after"), "margin: calc(-1 * var(--bit-crd-rul, 0px));");

        // The width of the rule is a root-only variable the layer cannot inherit, so the root resolves it into one the
        // layer can - and does so again where a forced-colors mode restores a rule of its own.
        var root = Block(stylesheet, ".bit-crd");
        StringAssert.Contains(root, "--bit-crd-rul: var(--bit-crd-brd-wid, var(--bit-Card-border-width, 0px));");
        StringAssert.Contains(stylesheet, "\n$crd-root-only-properties: shd, shd-hov, shd-act, brd-wid, sbr, lft;\n");

        var forced = SourceFiles.GetScssBlock(stylesheet, "@media (forced-colors: active) {");
        StringAssert.Contains(SourceFiles.GetScssBlock(forced, "    .bit-crd {"), "--bit-crd-rul: var(--bit-crd-brd-wid, #{$shp-border-width});");
    }

    [TestMethod]
    public void BitCardAccentBarShouldStepInsideTheSelectionAndTheFocusRings()
    {
        var stylesheet = ReadStylesheet();

        // Both rings are inset outlines the positioned layer would be painted over, so it steps inside the one shown.
        StringAssert.Contains(Block(stylesheet, ".bit-crd-sel::after"), "inset: #{$shp-border-width-thick};");
        StringAssert.Contains(Block(stylesheet, ".bit-crd:focus-visible::after"), "inset: #{$shp-focus-ring-width};");

        // The focus ring wins over the selection ring, so its rule comes later and weighs more.
        Assert.IsTrue(stylesheet.IndexOf("\n.bit-crd:focus-visible::after {", System.StringComparison.Ordinal) >
                      stylesheet.IndexOf("\n.bit-crd-sel::after {", System.StringComparison.Ordinal));
    }

    [TestMethod]
    public void BitCardThatScrollsItselfShouldKeepItsAccentBarInPlace()
    {
        var stylesheet = ReadStylesheet();

        // A layer positioned in a scroll container scrolls with its content, so a plain card with ScrollableBody turns the
        // layer off and paints the bar as a background image of its root, which stays put. That is the second rule of the
        // selector, after the one handing such a card its scrollbar.
        var scrolling = Block(stylesheet[stylesheet.IndexOf("\n// The accent bar:", System.StringComparison.Ordinal)..], ".bit-crd-scb:not(.bit-crd-sct)");
        StringAssert.Contains(scrolling, "--bit-crd-acc-img: linear-gradient(var(--bit-crd-acc-to, to right), var(--bit-crd-acc-paint, var(--bit-crd-acc, var(--bit-Card-accent-color))) var(--bit-Card-accent-width, calc(2 * #{$shp-border-width-thick})), transparent 0);");
        StringAssert.Contains(scrolling, "&::after {\n        display: none;\n    }");
        StringAssert.Contains(scrolling, "&:is(.bit-rtl, :dir(rtl)) {\n        --bit-crd-acc-to: to left;\n    }");
        StringAssert.Contains(scrolling, "&.bit-dis {\n        --bit-crd-acc-paint: color-mix(in srgb, currentcolor 100%, var(--bit-crd-acc, var(--bit-Card-accent-color)));\n    }");

        // The root paints the image, and a Text card paints it over its tint, so the bar competes with no background.
        StringAssert.Contains(Block(stylesheet, ".bit-crd"), "background-image: var(--bit-crd-acc-img, none);");
        Assert.AreEqual(3, Regex.Matches(stylesheet, @"background-image: var\(--bit-crd-acc-img, none\)").Count, "A background image of the card leaves the accent bar out.");
    }

    [TestMethod]
    public void BitCardShouldPublishTheAccentOnlyWhereItIsSet()
    {
        var stylesheet = ReadStylesheet();

        // Like the Color, the Accent publishes the role it names, and the root resets it so a nested card never draws the
        // bar of the card it sits in.
        StringAssert.Contains(stylesheet, """
            @each $role, $tokens in $bit-color-roles {
                .bit-crd-acc-#{$role} {
                    --bit-crd-acc: #{role($tokens, main)};
                }
            }
            """.Replace("\r\n", "\n"));

        StringAssert.Contains(Block(stylesheet, ".bit-crd"), "--bit-crd-acc: initial;");
    }

    [TestMethod]
    public void BitCardShouldDimTheAccentBarOfADisabledCardAndKeepItInForcedColors()
    {
        var stylesheet = ReadStylesheet();

        StringAssert.Contains(Block(stylesheet, ".bit-crd.bit-dis::after"), "border-inline-start-color: currentcolor;");

        var forced = SourceFiles.GetScssBlock(stylesheet, "@media (forced-colors: active) {");

        StringAssert.Contains(SourceFiles.GetScssBlock(forced, "    .bit-crd::after {"), "border-inline-start-color: CanvasText;");
        StringAssert.Contains(SourceFiles.GetScssBlock(forced, "    .bit-crd.bit-dis::after {"), "border-inline-start-color: GrayText;");
    }

    [TestMethod]
    public void BitCardShouldNotReadAPublicVariableItDoesNotDocument()
    {
        var stylesheet = ReadStylesheet();

        var documented = DocumentedVariables(stylesheet);
        var read = ReadVariable().Matches(stylesheet).Select(m => m.Groups[1].Value).Distinct();

        foreach (var name in read)
        {
            CollectionAssert.Contains(documented, name, $"{name} is read but not documented in the header.");
        }
    }

    [TestMethod]
    public void BitCardShouldNeverDeclareAPublicVariable()
    {
        var body = SourceFiles.StripScssComments(ReadStylesheet());

        Assert.IsFalse(DeclaredVariable().IsMatch(body), "A public --bit-Card-* variable is declared, which stops it inheriting.");
    }

    [TestMethod]
    public void BitCardShouldLetAParameterAndTheDisabledStateWinOverThePublicColors()
    {
        var stylesheet = ReadStylesheet();

        // The disabled colors first, then what a parameter asked for, then the public variable, then the theme - all
        // read by the one rule painting the root, so a Classes.Root class still competes with it at equal weight.
        StringAssert.Contains(stylesheet, "color: var(--bit-crd-dis-txt, var(--bit-crd-fg, var(--bit-Card-color, ");
        // The surface and the shadow chains are the shared $crd-bg / $crd-shd the states read as well.
        StringAssert.Contains(stylesheet, "$crd-bg: var(--bit-crd-bg, var(--bit-Card-background, ");
        StringAssert.Contains(stylesheet, "background-color: var(--bit-crd-dis-bg, var(--bit-crd-sbg, #{$crd-bg}));");
        StringAssert.Contains(stylesheet, "$crd-brd: var(--bit-crd-brd-clr, var(--bit-Card-border-color, ");
        StringAssert.Contains(stylesheet, "border-color: var(--bit-crd-dis-brd, var(--bit-crd-sbr, #{$crd-brd}));");
        StringAssert.Contains(stylesheet, "border-radius: var(--bit-crd-radius, var(--bit-Card-radius, ");
        StringAssert.Contains(stylesheet, "$crd-shd: var(--bit-crd-shd, var(--bit-Card-shadow, ");
        StringAssert.Contains(stylesheet, "box-shadow: $crd-shd;");
    }

    [TestMethod]
    public void BitCardShouldKeepItsOwnLookAwayFromACardNestedInIt()
    {
        var stylesheet = ReadStylesheet();

        var root = SourceFiles.GetScssBlock(stylesheet, "\n.bit-crd {");

        // Every private variable a parameter class or an inline style sets on the root would otherwise be inherited by a
        // card nested inside it - an Outlined card would hand its rule to every card it holds, a Fill card its text color.
        var setByAClass = PrivateDeclaration().Matches(SourceFiles.StripScssComments(stylesheet))
                                              .Select(m => m.Groups[1].Value)
                                              .Distinct()
                                              .Where(name => name.StartsWith("--bit-crd-clr") is false) // only read where the same class sets them
                                              .Where(name => name != "--bit-crd-rul") // declared by every root itself, so a nested card has its own
                                              .ToArray();

        Assert.IsTrue(setByAClass.Length > 0, "No private variable is set by a class.");

        foreach (var name in setByAClass)
        {
            StringAssert.Contains(root, $"{name}: initial;", $"{name} is not reset on the root, so a nested card inherits it.");
        }

        foreach (var name in new[] { "--bit-crd-img-height", "--bit-crd-img-position", "--bit-crd-cvr-width", "--bit-crd-cvr-ratio" })
        {
            StringAssert.Contains(root, $"{name}: initial;", $"{name} is not reset on the root, so a nested card inherits it.");
        }
    }

    [TestMethod]
    public void BitCardShouldLiftToTheThemeHoverElevation()
    {
        var stylesheet = ReadStylesheet();

        // The lift is a design-system decision (Fluent depth8, Material L2, none under Cupertino), so it comes from the
        // theme rather than from a fixed step of the numbered ramp - which under Fluent is the resting depth itself.
        StringAssert.Contains(stylesheet, "var(--bit-Card-hover-shadow, #{$box-shadow-card-hover})");
        Assert.IsFalse(stylesheet.Contains("$box-shadow-8"), "The hover lift is a fixed step of the numbered ramp.");

        // A pressed card settles back to where it rests rather than to a fixed shadow, so a flat card never rises on press.
        StringAssert.Contains(stylesheet, "var(--bit-crd-shd-act, var(--bit-Card-active-shadow, var(--bit-Card-shadow, #{$box-shadow-card})))");
    }

    [TestMethod,
        DataRow("sm"),
        DataRow("md"),
        DataRow("lg")]
    public void BitCardShouldReadItsInsetFromTheTheme(string size)
    {
        var stylesheet = ReadStylesheet();

        var block = SourceFiles.GetScssBlock(stylesheet, $"\n.bit-crd-{size} {{");

        // The inset is a design-system decision (Fluent 2 8/12/16px), so a preset re-pads every card through the theme.
        // The class publishes the plain token, so an explicit Size wins over --bit-Card-padding.
        StringAssert.Contains(block, $"--bit-crd-pad: #{{$spa-card-{size}}};");
        Assert.IsFalse(block.Contains("--bit-Card-"), $"A public variable wins over the {size} Size.");
    }

    [TestMethod]
    public void BitCardShouldLetAParameterWinOverItsPublicVariable()
    {
        var stylesheet = ReadStylesheet();

        // An explicit Size (or NoPadding) publishes these, so they are read before the variable, which only restyles the
        // medium card an unset one stands for.
        StringAssert.Contains(stylesheet, "$crd-pad: var(--bit-crd-pad, var(--bit-Card-padding, #{$spa-card-md}));");
        StringAssert.Contains(stylesheet, "$crd-gap: var(--bit-crd-gap, var(--bit-Card-gap, #{spacing(1.5)}));");
        StringAssert.Contains(stylesheet, "font-size: var(--bit-crd-ttl-fontsize, var(--bit-Card-title-font-size, #{$tg-fs-md}));");
        StringAssert.Contains(stylesheet, "font-size: var(--bit-crd-sub-fontsize, var(--bit-Card-subtitle-font-size, #{$tg-fs-sm}));");
        StringAssert.Contains(stylesheet, "font-size: var(--bit-crd-icn-fontsize, var(--bit-Card-icon-size, #{$siz-icon-md}));");
        Assert.IsFalse(Regex.IsMatch(stylesheet, @"var\(--bit-crd-(pad|gap)\)"), "A part reads the inset or the gap without the public variable and the default behind it.");

        Assert.IsFalse(Regex.IsMatch(stylesheet, @"var\(--bit-Card-[a-z-]+, var\(--bit-crd-"), "A public variable is read before the parameter it restyles the default of.");
    }

    [TestMethod]
    public void BitCardShouldSizeTheIconUrlPictureLikeTheGlyph()
    {
        var stylesheet = ReadStylesheet();

        // The tag test is wrapped in :where, so the rule costs one class and a class passed through Classes.Icon can
        // still resize the picture.
        Assert.IsFalse(stylesheet.Contains("img.bit-crd-hic"), "The IconUrl picture is sized by a rule that outweighs a class passed through Classes.Icon.");

        var picture = SourceFiles.GetScssBlock(stylesheet, "\n.bit-crd-hic:where(img) {");

        StringAssert.Contains(picture, "width: var(--bit-crd-icn-fontsize, var(--bit-Card-icon-size, #{$siz-icon-md}));");
        StringAssert.Contains(picture, "height: var(--bit-crd-icn-fontsize, var(--bit-Card-icon-size, #{$siz-icon-md}));");
        StringAssert.Contains(picture, "object-fit: contain;");
    }

    [TestMethod]
    public void BitCardShouldFadeTheIconUrlPictureWhenDisabled()
    {
        var dimmed = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-crd.bit-dis > .bit-crd-mai > .bit-crd-hdr > .bit-crd-hic:where(img) {");

        StringAssert.Contains(dimmed, "opacity: var(--bit-Card-disabled-icon-opacity, #{$opa-dis});");
    }

    [TestMethod]
    public void BitCardShouldPublishItsSizeOnlyWhereItIsSet()
    {
        var root = SourceFiles.GetScssBlock(ReadStylesheet(), "\n.bit-crd {");

        // A card can sit in another one, which must not inherit the outer card's Size: each root starts the values the
        // size classes publish out unset, and the classes - declared further down at the same weight - still win on the
        // root that carries them.
        foreach (var property in new[] { "--bit-crd-pad", "--bit-crd-gap", "--bit-crd-htx-gap", "--bit-crd-ttl-fontsize", "--bit-crd-sub-fontsize", "--bit-crd-icn-fontsize" })
        {
            StringAssert.Contains(root, $"{property}: initial;");
        }
    }

    [TestMethod]
    public void BitCardShouldTintTheTextVariantRatherThanPaintItInTheLightShade()
    {
        var stylesheet = ReadStylesheet();

        // The light shade of a role is a pastel in a dark scheme, which leaves the words in the role color unreadable on it.
        // The tint is the theme's own wash, laid over the surface rather than replacing it, so a Background still shows.
        Assert.IsFalse(stylesheet.Contains("role($tokens, light)"), "A card surface is painted in the role's light shade.");
        StringAssert.Contains(stylesheet, "--bit-crd-clr-tint: #{role($tokens, tint)};");
        StringAssert.Contains(Block(stylesheet, ".bit-crd-vtx"), "background-image: var(--bit-crd-acc-img, none), linear-gradient(var(--bit-crd-clr-tint), var(--bit-crd-clr-tint));");
    }

    [TestMethod,
        DataRow(".bit-crd-vot"),
        DataRow(".bit-crd-vtx")]
    public void BitCardShouldWriteAnUnfilledVariantInTheReadableShadeOfItsRole(string variant)
    {
        var stylesheet = ReadStylesheet();

        // A role's main color is picked to be a fill - a warning amber is under 2:1 on white - so the words of a card that
        // is not filled read the role's foreground shade, which the theme keeps readable on the page.
        StringAssert.Contains(stylesheet, "--bit-crd-clr-fg: #{role($tokens, fg)};");
        StringAssert.Contains(Block(stylesheet, variant), "--bit-crd-fg: var(--bit-crd-clr-fg);");
    }

    [TestMethod]
    public void BitCardShouldShadeACardThatIsAControlUnderThePointerAndThePress()
    {
        var stylesheet = ReadStylesheet();

        // A lift alone is lost on a flat card and absent under a design system with no shadows, so a control also shades
        // its surface: in its role's own shades when it is filled, otherwise the public variable, otherwise a wash of the
        // text color over whatever the card rests on.
        StringAssert.Contains(stylesheet, "$crd-bg: var(--bit-crd-bg, var(--bit-Card-background, #{$clr-bg-sec}));");
        StringAssert.Contains(stylesheet, "$crd-bg-hover: var(--bit-crd-bg-hov, var(--bit-Card-hover-background, color-mix(in srgb, currentcolor 5%, #{$crd-bg})));");
        StringAssert.Contains(stylesheet, "$crd-bg-active: var(--bit-crd-bg-act, var(--bit-Card-active-background, color-mix(in srgb, currentcolor 10%, #{$crd-bg})));");

        var fill = Block(stylesheet, ".bit-crd-vfl");
        StringAssert.Contains(fill, "--bit-crd-bg-hov: var(--bit-crd-clr-hover);");
        StringAssert.Contains(fill, "--bit-crd-bg-act: var(--bit-crd-clr-active);");

        // Only a control is shaded: a Hoverable card reacts to the pointer without being one, and only lifts.
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"var\(--bit-Card-hover-background,").Count);
        StringAssert.Contains(stylesheet, "    .bit-crd-int:hover {\n        --bit-crd-sbg: #{$crd-bg-hover};");
    }

    [TestMethod]
    public void BitCardShouldReadItsSurfaceChainsFromOnePlace()
    {
        var stylesheet = ReadStylesheet();

        // The resting surface is written once and read by the root and by every state, so a change to the default
        // surface cannot leave hover and press shading a different color from the card at rest.
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"var\(--bit-crd-bg, ").Count, "The resting surface chain is written more than once.");
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"var\(--bit-crd-shd, ").Count, "The resting shadow chain is written more than once.");
        StringAssert.Contains(stylesheet, "background-color: var(--bit-crd-dis-bg, var(--bit-crd-sbg, #{$crd-bg}));");
        StringAssert.Contains(stylesheet, "box-shadow: $crd-shd;");
    }

    [TestMethod]
    public void BitCardShouldRegisterItsRootOnlyVariablesAsNonInheriting()
    {
        var stylesheet = ReadStylesheet();

        // The shadow and the rule width are read by the root alone, so they are registered as properties that do not
        // inherit, while still being reset on the root with the rest for a browser without @property.
        StringAssert.Contains(stylesheet, "\n$crd-root-only-properties: shd, shd-hov, shd-act, brd-wid, sbr, lft;\n");
        StringAssert.Contains(stylesheet, """
            @each $name in $crd-root-only-properties {
                @property --bit-crd-#{$name} {
                    syntax: "*";
                    inherits: false;
                }
            }
            """.Replace("\r\n", "\n"));

        var privateList = SourceFiles.GetPrivatePropertyLists(stylesheet).Single(l => l.Name == "crd-private-properties");

        foreach (var name in new[] { "shd", "shd-hov", "shd-act", "brd-wid", "sbr", "lft" })
        {
            CollectionAssert.Contains(privateList.Names.ToArray(), name, $"{name} is registered but no longer reset on the root.");
        }
    }

    [TestMethod]
    public void BitCardShouldOnlyBePressedThroughItsOwnControl()
    {
        var stylesheet = ReadStylesheet();

        // A card that is a button is pressed through its root, in a rule that needs no :has, so a browser that cannot
        // read :has keeps the press of a root that is the control rather than dropping it with the rest of a list.
        StringAssert.Contains(stylesheet, "\n.bit-crd-btn:active {\n    box-shadow: $crd-shd-active;\n    --bit-crd-sbg: #{$crd-bg-active};\n}");

        // A linked card is pressed through its anchor alone, since :active on the root would also be the press of a
        // control in its header or its footer.
        StringAssert.Contains(stylesheet, "\n.bit-crd-int:has(> .bit-crd-lnk:active) {\n    box-shadow: $crd-shd-active;");
        Assert.IsFalse(stylesheet.Contains("\n.bit-crd-int:active"), "A linked card is pressed by any control inside it.");

        // ...and pressing one of the controls in the slots of a card that is a button leaves the card where it is.
        StringAssert.Contains(stylesheet, "\n.bit-crd-btn:active:has(> .bit-crd-fac:active, > .bit-crd-mai > .bit-crd-hdr > .bit-crd-act:active, > .bit-crd-mai > .bit-crd-ftr:active) {\n    box-shadow: $crd-shd;");
    }

    [TestMethod]
    public void BitCardShouldMoveItsRuleAndItsLiftUnderThePointer()
    {
        var stylesheet = ReadStylesheet();

        // The hover rule falls back to the resting one, and the color a Border or a role asked for stays put under the
        // pointer, since it is the more specific ask. The lift is nothing unless the variable asks for one, and never
        // below zero.
        StringAssert.Contains(stylesheet, "$crd-brd-hover: var(--bit-crd-brd-clr, var(--bit-Card-hover-border-color, var(--bit-Card-border-color, #{$clr-brd-pri})));");
        StringAssert.Contains(stylesheet, "$crd-lift: max(0px, var(--bit-Card-hover-lift, none));");

        // Both are states of every card that answers the pointer - a control or a Hoverable one, like the hover shadow -
        // and move a private variable the root paints from, so a class the app hands the root keeps its paint.
        var hover = SourceFiles.GetScssBlock(stylesheet, "\n    .bit-crd-int:hover,\n    .bit-crd-hov:hover {");
        StringAssert.Contains(hover, "--bit-crd-sbr: #{$crd-brd-hover};");
        StringAssert.Contains(hover, "--bit-crd-lft: calc(-1 * #{$crd-lift});");

        // The lift is a relative offset of the positioned root, never a transform: a transformed card would be a
        // stacking context trapping the z-index of a tooltip opened in it, and the containing block of what is fixed
        // in it. It is timed by the motion tokens, which is what collapses it under reduced motion.
        var root = SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-crd {");
        StringAssert.Contains(root, "position: relative;");
        StringAssert.Contains(root, "top: var(--bit-crd-lft, 0px);");
        StringAssert.Contains(root, "top $mot-duration-short $mot-easing;");
        Assert.IsFalse(root.Contains("translate:") || root.Contains("transform:"), "A lifted card would become a stacking context.");

        // The room the lift leaves under the card stays the card's, so a pointer near its bottom edge is not left behind
        // by the lift, which would end the hover and drop the card under it again, over and over.
        var room = SourceFiles.GetScssBlock(stylesheet, "\n    .bit-crd-int:hover::before,\n    .bit-crd-hov:hover::before {");
        StringAssert.Contains(room, "position: absolute;");
        StringAssert.Contains(room, "top: 100%;");
        StringAssert.Contains(room, "height: #{$crd-lift};");
        // It spans the rule through the width the root resolves for its layers: the root-only width does not inherit, so
        // the band reading it would miss the rule of an Outlined card or a Border.
        StringAssert.Contains(room, "margin-inline: calc(-1 * var(--bit-crd-rul, 0px));");
        StringAssert.Contains(room, "padding-block-end: var(--bit-crd-rul, 0px);");
        Assert.IsFalse(Regex.IsMatch(SourceFiles.StripScssComments(stylesheet), @"::(before|after)\s*\{[^}]*var\(--bit-crd-brd-wid"),
                       "A layer of the card reads the root-only border width, which it does not inherit.");

        // Nothing clips that room: a cover is clipped to the corners of the card by itself rather than by the card.
        Assert.IsFalse(stylesheet.Contains(".bit-crd-sct:has(> .bit-crd-cvr)"), "Clipping the card clips the room under a lifted one.");
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, "\n.bit-crd-cvr {"), "border-radius: inherit;");

        // A press keeps the card where the hover lifted it, so the release lands on the card the press did.
        foreach (var press in new[] { "\n.bit-crd-btn:active {", "\n.bit-crd-int:has(> .bit-crd-lnk:active) {" })
        {
            Assert.IsFalse(SourceFiles.GetScssBlock(stylesheet, press).Contains("--bit-crd-lft"), $"{press.Trim()} moves the card off the pointer.");
        }

        // Pressing a control inside a card that is a button shades the card for the hover only while it is hovered: a
        // key or a touch pressing the control is no hover.
        var controlPress = SourceFiles.GetScssBlock(stylesheet, "\n.bit-crd-btn:active:has(> .bit-crd-fac:active, > .bit-crd-mai > .bit-crd-hdr > .bit-crd-act:active, > .bit-crd-mai > .bit-crd-ftr:active) {");
        StringAssert.Contains(controlPress, "    @media (hover: hover) {\n        &:hover {\n            --bit-crd-sbg: #{$crd-bg-hover};\n        }\n    }");
        Assert.IsFalse(controlPress.Contains("--bit-crd-lft"), "Pressing a control inside the card lifts it.");
    }

    [TestMethod]
    public void BitCardStretchedButtonShouldCoverTheCardAndLetThePointerThrough()
    {
        var stylesheet = ReadStylesheet();

        // A button whose width is auto fits its content instead of stretching between its insets, and this one has
        // none, so the size is spelled out or the focus ring drawn inside it collapses to nothing.
        var overlay = Block(stylesheet, ".bit-crd-lnk");
        StringAssert.Contains(overlay, "inset: 0;");
        StringAssert.Contains(overlay, "width: 100%;");
        StringAssert.Contains(overlay, "height: 100%;");

        // The root answers a click anywhere on the card, so the button is left to the keyboard and lets the pointer
        // reach the body: its controls, its text and its scrollbar. The anchor of a linked card keeps the pointer.
        StringAssert.Contains(Block(stylesheet, "button.bit-crd-lnk"), "pointer-events: none;");
    }

    [TestMethod]
    public void BitCardShouldOnlyPaintTheScrimOverAnOverlaidCover()
    {
        var stylesheet = ReadStylesheet();

        var block = SourceFiles.GetScssBlock(stylesheet, "\n.bit-crd-ovl {");

        StringAssert.Contains(block, "background: var(--bit-Card-scrim, none);");
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"--bit-Card-scrim,").Count, "The scrim is painted outside the overlaid cover.");
    }

    [TestMethod]
    public void BitCardSkeletonWaveShouldStandOutFromTheBarItCrosses()
    {
        var bar = Block(ReadStylesheet(), ".bit-crd-skb");

        // The wave is a stronger wash of the text color than the bar at rest, the way BitShimmer's second color is set
        // apart from its first; the same wash twice would leave the sweep all but invisible.
        StringAssert.Contains(bar, "background-color: var(--bit-Card-skeleton-background, #{translucent(currentcolor, 10%)});");
        StringAssert.Contains(bar, "var(--bit-Card-skeleton-color, #{translucent(currentcolor, 20%)})");
    }

    [TestMethod]
    public void BitCardSkeletonBarShouldTakeItsCornerFromTheSubElementScale()
    {
        var bar = SourceFiles.GetScssDeclarations(ReadStylesheet(), "\n.bit-crd-skb {");

        // A bar is a part inside the card, not a surface: the surface alias would turn it into a pill under a preset
        // that rounds its cards heavily.
        StringAssert.Contains(bar, "border-radius: $shp-radius-xs;");
        Assert.IsFalse(bar.Contains("$shp-radius-surface"), "The skeleton bar takes the card's outer corner.");
    }

    [TestMethod]
    public void BitCardSkeletonWaveShouldFollowTheReadingDirectionOfAnyAncestor()
    {
        var stylesheet = ReadStylesheet();

        // :dir() reads the direction the bar inherits - from the page, an ancestor or Dir on the card - where the
        // bit-rtl class is only set by Dir on the card itself.
        StringAssert.Contains(stylesheet, "\n.bit-crd-skb:dir(rtl)::after {\n    animation-direction: reverse;\n}");

        // The class is read only where :dir() is unknown, so a card nested in one with the other direction keeps its
        // own wave wherever :dir() can tell them apart.
        var fallback = SourceFiles.GetScssBlock(stylesheet, "\n@supports not selector(:dir(rtl)) {");

        StringAssert.Contains(fallback, ".bit-crd.bit-rtl .bit-crd-skb::after {\n        animation-direction: reverse;");
        Assert.AreEqual(1, Regex.Matches(stylesheet, @"\.bit-rtl \.bit-crd-skb").Count, "The class is read outside the @supports fallback.");
    }

    private const string AccentColorVariable = "--bit-Card-accent-color";

    private static string[] DocumentedVariables(string stylesheet)
    {
        return DocumentedVariable().Matches(stylesheet).Select(m => m.Groups[1].Value).Distinct().ToArray();
    }

    private static string Block(string stylesheet, string selector)
    {
        return SourceFiles.GetScssBlock(stylesheet, $"\n{selector} {{");
    }

    private static string ReadStylesheet() => SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Surfaces", "Card", "BitCard.scss");

    [GeneratedRegex(@"^//\s+(--bit-Card-[a-z-]+)\s", RegexOptions.Multiline)]
    private static partial Regex DocumentedVariable();

    [GeneratedRegex(@"var\((--bit-Card-[a-z-]+)[,)]")]
    private static partial Regex ReadVariable();

    [GeneratedRegex(@"(^|[;{\s])--bit-Card-[a-z-]+\s*:", RegexOptions.Multiline)]
    private static partial Regex DeclaredVariable();

    // A private variable given a value other than the reset, anywhere in the rules.
    [GeneratedRegex(@"^\s*(--bit-crd-[a-z-]+):\s*(?!initial;)", RegexOptions.Multiline)]
    private static partial Regex PrivateDeclaration();
}
