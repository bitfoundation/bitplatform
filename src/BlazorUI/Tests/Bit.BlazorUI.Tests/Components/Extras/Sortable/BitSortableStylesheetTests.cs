using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Sortable;

/// <summary>
/// Pins what the sortable's stylesheet paints on the states of an item, which a bUnit render cannot see.
/// </summary>
[TestClass]
public class BitSortableStylesheetTests
{
    // A selected item and the swap target lay the primary's tint over the item's own background rather than fill it: the
    // item keeps its surface (a BitKanban card's, an app's Classes.Item) and its text the colors it reads in there, which
    // hold on the tint in every palette (BitThemePaletteContrastTests).
    [TestMethod]
    [DataRow("\n.bit-srt-sel {", "--bit-Sortable-selected-background")]
    [DataRow("\n.bit-srt-swp {", "--bit-Sortable-swap-background")]
    public void BitSortableShouldWashAMarkedItemOverItsOwnBackground(string rule, string variable)
    {
        var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI.Extras", "Components", "Sortable", "BitSortable.scss");

        var block = SourceFiles.GetScssBlock(stylesheet, rule);
        var wash = $"var({variable}, #{{$clr-pri-tint}})";

        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, rule), $"background-image: linear-gradient({wash}, {wash});");
        Assert.IsFalse(Regex.IsMatch(block, @"(^|[\s;{])background(-color)?\s*:"), $"{rule.Trim()} paints over the item's own background.");
        Assert.IsFalse(block.Contains("pri-light"), $"{rule.Trim()} reads the primary's light fill, which is light in a dark palette, under light text.");
    }
}
