using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Buttons;

/// <summary>
/// An icon set draws the glyph, in the ::before of the icon, with a font other than the icon's own. Two fonts on one line
/// have two baselines, so a line-height of 1 does not hold the box at the size of the icon: it grew by a few pixels while
/// one of the fonts was still loading, and the button with it. The icon-glyph-box mixin gives the glyph a line of its own.
/// </summary>
[TestClass]
public class BitButtonsIconHeightTests
{
    [TestMethod,
        DataRow("Button", "\n.bit-btn-icn {"),
        DataRow("ActionButton", "\n.bit-acb-ico {"),
        DataRow("ButtonGroup", "\n.bit-btg-ico {"),
        DataRow("MenuButton", "\n.bit-mnb-ico,\n.bit-mnb-chv {"),
        DataRow("MenuButton", "\n.bit-mnb-iic {"),
        DataRow("MenuButton", "\n.bit-mnb-ick {"),
        DataRow("MenuButton", "\n.bit-mnb-sch {"),
        DataRow("ScrollToTop", "\n.bit-stt-ico {"),
        DataRow("ToggleButton", "\n.bit-tgb-ico {"),
        DataRow("ToggleButton", "\n.bit-tgb-chm {")]
    public void TheIconOfAButtonShouldKeepItsHeightWhateverFontDrawsIt(string component, string selector)
    {
        var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Buttons", component, $"Bit{component}.scss");

        var icon = SourceFiles.GetScssDeclarations(stylesheet, selector);
        StringAssert.Contains(icon, "@include icon-glyph-box;", $"{selector.Trim()} leaves its height to the fonts of its line.");

        // A height of the icon's own would leave a glyph of another font below its center, take the room of a padding given
        // to the icon out of the glyph, and win over the height of an icon class that draws an image.
        Assert.IsFalse(Regex.IsMatch(SourceFiles.GetScssBlock(stylesheet, selector), @"\n\s+height:"), $"{selector.Trim()} sets a height.");
    }

    [TestMethod]
    public void TheGlyphOfAnIconShouldHaveALineOfItsOwn()
    {
        var mixin = SourceFiles.GetScssBlock(SourceFiles.ReadStylesheet("Bit.BlazorUI", "Styles", "functions.scss"), "@mixin icon-glyph-box {");

        // The :is(i) outweighs the inline-block an icon library linked later gives the same ::before.
        StringAssert.Contains(SourceFiles.GetScssDeclarations(mixin, "&:is(i)::before {"), "display: block;");

        // The icon itself is left alone: .bit-icon and the classes of the app decide its display and its size.
        Assert.IsFalse(Regex.IsMatch(SourceFiles.GetScssDeclarations(mixin, "@mixin icon-glyph-box {"), @"\b(display|height):"), "The mixin sizes the icon itself.");
    }

    [TestMethod]
    public void TheIconTemplateOfAButtonShouldKeepTheHeightOfItsMarkup()
    {
        // Markup with a size of its own keeps it, so neither box of a template is given the height of the icon.
        foreach (var (component, selector) in new[] { ("Button", "\n.bit-btn-ict {"), ("ActionButton", "\n.bit-acb-ico,\n.bit-acb-ict {"), ("ActionButton", "\n.bit-acb-ict {") })
        {
            var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Buttons", component, $"Bit{component}.scss");

            Assert.IsFalse(Regex.IsMatch(SourceFiles.GetScssBlock(stylesheet, selector), @"\n\s+height:"), $"{selector.Trim()} sets a height.");
        }
    }
}
