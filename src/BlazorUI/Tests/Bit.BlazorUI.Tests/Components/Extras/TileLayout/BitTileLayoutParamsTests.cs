using System.Collections.Generic;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.TileLayout;

/// <summary>
/// The BitParams cascade of the tile layout: its tiles, everything typed over them and its callbacks stay on each layout, while
/// the grid, what may be done in it and its look are shared.
/// </summary>
[TestClass]
public class BitTileLayoutParamsTests : BitParamsTestsBase<BitTileLayout<string>, BitTileLayoutParams>
{
    protected override string[] NotCascaded =>
    [
        nameof(BitTileLayout<string>.ColumnSpan),
        nameof(BitTileLayout<string>.HeaderTemplate),
        nameof(BitTileLayout<string>.ItemKey),
        nameof(BitTileLayout<string>.ItemLabel),
        nameof(BitTileLayout<string>.Items),
        nameof(BitTileLayout<string>.ItemsChanged),
        nameof(BitTileLayout<string>.ItemTemplate),
        nameof(BitTileLayout<string>.OnMove),
        nameof(BitTileLayout<string>.OnResize),
        nameof(BitTileLayout<string>.RowSpan),
        nameof(BitTileLayout<string>.SetSpans),
        nameof(BitTileLayout<string>.SpanLimits),
    ];

    protected override Dictionary<string, object> Own => new()
    {
        [nameof(BitTileLayout<string>.Items)] = new List<string> { "A", "B" },
    };

    [TestMethod]
    public void TheCascadedValuesShouldShow()
    {
        var component = RenderCascaded(new BitTileLayoutParams
        {
            Columns = 6,
            Dense = true,
            Resizable = true,
            Classes = new() { Tile = "cascaded" },
        });

        var root = component.Find(".bit-tly");
        StringAssert.Contains(root.GetAttribute("style"), "--bit-tly-cols:6");
        Assert.IsTrue(root.ClassList.Contains("bit-tly-dns"));
        Assert.AreEqual(2, component.FindAll(".bit-tly-til.cascaded").Count);
        Assert.AreEqual(2, component.FindAll(".bit-tly-rsz").Count);
    }

    [TestMethod]
    public void TheCascadedEmptyTextShouldShowInALayoutWithNoTile()
    {
        var component = RenderCascaded(new BitTileLayoutParams { EmptyText = "No tile yet" },
                                       new() { [nameof(BitTileLayout<string>.Items)] = new List<string>() });

        Assert.AreEqual("No tile yet", component.Find(".bit-tly-emp").TextContent.Trim());
    }
}
