using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bit.BlazorUI.Tests.Components.Extras.Sortable;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.TileLayout;

/// <summary>
/// BitTileLayout (BL-53): the app's list of items shown as tiles of a grid in their order, each spanning its columns and
/// rows; where each lands in the grid (CSS grid's auto-placement, sparse and dense); a move - driven as the browser layer
/// reports one, through the tiles' sortable - reordering the app's list, raising OnMove and then ItemsChanged; what screen
/// readers hear of a tile's place; and the layout's markup.
/// </summary>
[TestClass]
public class BitTileLayoutTests : BitSortableTestContext
{
    private sealed record Tile(string Title, int Columns = 1, int Rows = 1)
    {
        public override string ToString() => Title;
    }

    // A (2 columns), B, C (2 rows), D, E (wider than the grid).
    private static List<Tile> Tiles() => [new("A", 2), new("B"), new("C", Rows: 2), new("D"), new("E", 6)];

    private IRenderedComponent<BitTileLayout<Tile>> RenderLayout(IList<Tile> tiles, Action<ComponentParameterCollectionBuilder<BitTileLayout<Tile>>>? extra = null)
        => Render<BitTileLayout<Tile>>(p =>
        {
            p.Add(c => c.Id, "tly");
            p.Add(c => c.Items, tiles);
            p.Add(c => c.ItemLabel, t => t.Title);
            p.Add(c => c.ColumnSpan, t => t.Columns);
            p.Add(c => c.RowSpan, t => t.Rows);
            extra?.Invoke(p);
        });

    private static IRenderedComponent<BitSortable<Tile>> List(IRenderedComponent<BitTileLayout<Tile>> layout)
        => layout.FindComponent<BitSortable<Tile>>();

    private static string TileLabels(IRenderedComponent<BitTileLayout<Tile>> layout)
        => string.Join(",", layout.FindAll(".bit-tly-ttl").Select(t => t.TextContent));

    [TestMethod]
    public void TheTiles_AreShownInTheirOrder_EachSpanningItsColumnsAndRows()
    {
        var layout = RenderLayout(Tiles(), p => p.Add(c => c.ItemTemplate, t => $"<i class=\"body\">{t.Title} body</i>"));

        var root = layout.Find(".bit-tly");
        StringAssert.Contains(root.GetAttribute("style"), "--bit-tly-cols:4");
        Assert.IsTrue(root.ClassList.Contains("bit-tly-ror"), "The tiles can be moved.");

        var list = List(layout);
        Assert.AreEqual("tly-list", list.Instance.Id);
        Assert.AreEqual("Tiles", list.Instance.AriaLabel);
        Assert.AreEqual(".bit-tly-hdr", list.Instance.Handle, "A tile is moved by its header.");
        Assert.IsFalse(list.Instance.Disabled);

        var tiles = layout.FindAll(".bit-tly-grd > .bit-tly-til");
        Assert.AreEqual("A,B,C,D,E", TileLabels(layout));
        Assert.AreSequenceEqual(
            ["grid-column:span 2;grid-row:span 1", "grid-column:span 1;grid-row:span 1", "grid-column:span 1;grid-row:span 2", "grid-column:span 1;grid-row:span 1", "grid-column:span 4;grid-row:span 1"],
            tiles.Select(t => t.GetAttribute("style")).ToList());
        Assert.AreSequenceEqual(["A body", "B body", "C body", "D body", "E body"], layout.FindAll(".bit-tly-cnt .body").Select(b => b.TextContent).ToList());

        // Fewer columns: every span is cut to them.
        layout.Render(p => p.Add(c => c.Columns, 1));
        StringAssert.Contains(layout.Find(".bit-tly").GetAttribute("style"), "--bit-tly-cols:1");
        Assert.IsTrue(layout.FindAll(".bit-tly-til").All(t => t.GetAttribute("style")!.StartsWith("grid-column:span 1;", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ThePlaces_AreTheGridsAutoPlacement_SparseAndDense()
    {
        var layout = RenderLayout(Tiles());

        // A takes columns 1-2; B 3; C 4 down two rows; D the next row's first column; E, wider than the room left beside
        // C, the row after.
        Assert.AreSequenceEqual([(1, 1), (1, 3), (1, 4), (2, 1), (3, 1)], layout.Instance.Place().ToList());

        // Sparse, a tile never goes before the one ahead of it; dense, it fills the first hole it fits.
        List<Tile> holes = [new("W", 3), new("X", 2), new("Y")];
        layout.Render(p => p.Add(c => c.Items, holes));
        Assert.AreSequenceEqual([(1, 1), (2, 1), (2, 3)], layout.Instance.Place().ToList());
        layout.Render(p => p.Add(c => c.Dense, true));
        Assert.IsTrue(layout.Find(".bit-tly").ClassList.Contains("bit-tly-dns"));
        Assert.AreSequenceEqual([(1, 1), (2, 1), (1, 4)], layout.Instance.Place().ToList());
    }

    [TestMethod]
    public async Task AMove_ReordersTheList_ThenRaisesOnMove_AndItemsChanged()
    {
        var tiles = Tiles();
        var raised = new List<string>();
        BitTileLayoutMoveEventArgs<Tile>? moved = null;
        var layout = RenderLayout(tiles, p =>
        {
            p.Add(c => c.OnMove, e => { raised.Add("OnMove"); moved = e; });
            p.Add(c => c.ItemsChanged, _ => raised.Add("ItemsChanged"));
        });

        // A, to after C: the gap after C, as the gaps are counted with A still there.
        await DragStartAsync(List(layout), "A");
        await DragOverAsync(List(layout), 3);
        await DropAsync(List(layout));

        Assert.AreSequenceEqual(["B", "C", "A", "D", "E"], tiles.Select(t => t.Title).ToList());
        Assert.AreEqual("B,C,A,D,E", TileLabels(layout));
        Assert.AreSequenceEqual(["OnMove", "ItemsChanged"], raised);
        Assert.IsNotNull(moved);
        Assert.AreEqual("A", moved.Item.Title);
        Assert.AreEqual(0, moved.OldIndex);
        Assert.AreEqual(2, moved.NewIndex);

        // A drag that ends where it began raises nothing.
        raised.Clear();
        await DragStartAsync(List(layout), "B");
        await EndAsync(List(layout), "cancel");
        Assert.IsEmpty(raised);
    }

    [TestMethod]
    public async Task TheKeyboard_SaysWhereTheTileIsInTheGrid()
    {
        // Four tiles of one cell in two columns: A B / C D.
        List<Tile> tiles = [new("A"), new("B"), new("C"), new("D")];
        var layout = RenderLayout(tiles, p => p.Add(c => c.Columns, 2));
        var list = List(layout);

        var picked = await Renderer.Dispatcher.InvokeAsync(() => Zone(list).KeyAsync(KeyOf(list, "A"), "pick", null, -1));
        StringAssert.EndsWith(picked.Announce, "Row 1, column 1.");
        var moved = await Renderer.Dispatcher.InvokeAsync(() => Zone(list).KeyAsync("", "to", "tly-list", 3, picked.Drag));
        StringAssert.EndsWith(moved.Announce, "Row 2, column 2.");
        var dropped = await Renderer.Dispatcher.InvokeAsync(() => Zone(list).KeyAsync("", "drop", null, -1, picked.Drag));
        StringAssert.EndsWith(dropped.Announce, "Row 2, column 2.");
        Assert.AreSequenceEqual(["B", "C", "D", "A"], tiles.Select(t => t.Title).ToList());
    }

    [TestMethod]
    public async Task TheWords_AreTheStrings()
    {
        List<Tile> tiles = [new("A"), new("B")];
        var layout = RenderLayout(tiles, p => p.Add(c => c.Strings, new BitTileLayoutStrings { Tiles = "Kacheln", Place = "Reihe {0}, Spalte {1}." }));
        var list = List(layout);

        Assert.AreEqual("Kacheln", list.Instance.AriaLabel);
        var picked = await Renderer.Dispatcher.InvokeAsync(() => Zone(list).KeyAsync(KeyOf(list, "B"), "pick", null, -1));
        StringAssert.EndsWith(picked.Announce, "Reihe 1, Spalte 2.");
        await Renderer.Dispatcher.InvokeAsync(() => Zone(list).KeyAsync("", "cancel", null, -1, picked.Drag));

        // The layout's own name wins.
        layout.Render(p => p.Add(c => c.AriaLabel, "Dashboard"));
        Assert.AreEqual("Dashboard", List(layout).Instance.AriaLabel);
    }

    [TestMethod]
    public void ALayoutThatCannotMove_LaysTheTilesOutAlone()
    {
        var layout = RenderLayout(Tiles(), p => p.Add(c => c.Reorderable, false));
        Assert.IsTrue(List(layout).Instance.Disabled);
        Assert.IsFalse(layout.Find(".bit-tly").ClassList.Contains("bit-tly-ror"));

        layout.Render(p => { p.Add(c => c.Reorderable, true); p.Add(c => c.Disabled, true); });
        Assert.IsTrue(List(layout).Instance.Disabled);
        Assert.IsTrue(layout.Find(".bit-tly").ClassList.Contains("bit-dis"));

        // A read-only list (an array) is shown, and none of it moved.
        var array = RenderLayout(Tiles().ToArray());
        Assert.IsTrue(List(array).Instance.Disabled);
        Assert.AreEqual("A,B,C,D,E", TileLabels(array));
    }

    [TestMethod]
    public void TheTemplates_TheEmptyLayout_AndTheClassesAndStyles_ReachTheirParts()
    {
        var layout = RenderLayout(Tiles(), p =>
        {
            p.Add(c => c.HeaderTemplate, t => $"<b class=\"head\">{t.Title}!</b>");
            p.Add(c => c.Classes, new BitTileLayoutClassStyles { Root = "r", Grid = "g", Tile = "t", Header = "h", Content = "c" });
            p.Add(c => c.Styles, new BitTileLayoutClassStyles { Tile = "color: red;" });
        });

        Assert.AreSequenceEqual(["A!", "B!", "C!", "D!", "E!"], layout.FindAll(".bit-tly-hdr.h > .head").Select(h => h.TextContent).ToList());
        Assert.IsEmpty(layout.FindAll(".bit-tly-ttl"));
        Assert.IsTrue(layout.Find(".bit-tly").ClassList.Contains("r"));
        Assert.AreEqual(1, layout.FindAll(".bit-tly-grd.g").Count);
        var tiles = layout.FindAll(".bit-tly-til.t");
        Assert.AreEqual(5, tiles.Count);
        Assert.IsTrue(tiles.All(t => t.GetAttribute("style")!.Contains("color: red;", StringComparison.Ordinal)));
        Assert.AreEqual(5, layout.FindAll(".bit-tly-cnt.c").Count);

        var empty = RenderLayout(new List<Tile>(), p => p.Add(c => c.EmptyText, "No tiles yet"));
        Assert.AreEqual("No tiles yet", empty.Find(".bit-tly-emp").TextContent.Trim());
    }
}