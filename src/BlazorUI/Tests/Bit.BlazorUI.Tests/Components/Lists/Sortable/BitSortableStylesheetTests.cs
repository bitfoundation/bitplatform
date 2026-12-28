using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Lists.Sortable;

/// <summary>
/// Pins what the sortable's stylesheet paints on the states of an item, which a bUnit render cannot see.
/// </summary>
[TestClass]
public class BitSortableStylesheetTests
{
    // The lists of a read-only BitKanban and of a BitTileLayout whose tiles cannot be moved are disabled ones, so a
    // disabled list's items inherit the disabled color: a rule giving it to them would outrank the cards' and the tiles' own.
    [TestMethod]
    public void BitSortableShouldLetTheItemsOfADisabledListInheritTheDisabledColor()
    {
        var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Lists", "Sortable", "BitSortable.scss");

        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, "\n.bit-srt {"), "color: $clr-fg-dis;");
        Assert.IsFalse(Regex.IsMatch(SourceFiles.GetScssBlock(stylesheet, "\n.bit-srt.bit-dis > .bit-srt-itm {"), @"(^|[\s;{])color\s*:"));
    }

    // A selected item and the swap target lay the primary's tint over the item's own background rather than fill it: the
    // item keeps its surface (a BitKanban card's, an app's Classes.Item) and its text the colors it reads in there, which
    // hold on the tint in every palette (BitThemePaletteContrastTests).
    [TestMethod]
    [DataRow("\n.bit-srt-sel {", "--bit-Sortable-selected-background")]
    [DataRow("\n.bit-srt-swp {", "--bit-Sortable-swap-background")]
    public void BitSortableShouldWashAMarkedItemOverItsOwnBackground(string rule, string variable)
    {
        var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Lists", "Sortable", "BitSortable.scss");

        var block = SourceFiles.GetScssBlock(stylesheet, rule);
        var wash = $"var({variable}, #{{$clr-pri-tint}})";

        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, rule), $"background-image: linear-gradient({wash}, {wash});");
        Assert.IsFalse(Regex.IsMatch(block, @"(^|[\s;{])background(-color)?\s*:"), $"{rule.Trim()} paints over the item's own background.");
        Assert.IsFalse(block.Contains("pri-light"), $"{rule.Trim()} reads the primary's light fill, which is light in a dark palette, under light text.");
    }
}
