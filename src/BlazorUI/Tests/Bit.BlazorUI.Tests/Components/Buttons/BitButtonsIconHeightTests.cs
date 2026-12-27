using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Buttons;

/// <summary>
/// An icon set draws the glyph, in the ::before of the icon, with a font other than the icon's own. Two fonts on one line
/// have two baselines, so a line-height of 1 does not hold the box at the size of the icon: it grew by a few pixels while
/// one of the fonts was still loading, and the button with it.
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

        // In em, so the box follows a font size the app gives the icon through Styles or Classes.
        var icon = SourceFiles.GetScssDeclarations(stylesheet, selector);
        Assert.IsTrue(Regex.IsMatch(icon, @"\n\s+height: 1em;"), $"{selector.Trim()} leaves its height to the font of the glyph.");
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
