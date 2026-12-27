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

    // A tile whose template renders a component is drawn behind a gate of its own, so a render of the layout - every step of
    // a resize, or a drag that ends where it started - does not draw the header, the app's template and the resize handle
    // of every tile again.
    [TestMethod]
    public async Task ATileIsDrawnAgain_OnlyWhenThePageAResizeOrADropMayHaveChangedIt()
    {
        var tiles = Tiles();
        var spans = tiles.ToDictionary(t => t.Title, t => t.Columns);
        var drawn = new List<string>();
        string[] Take() { string[] all = [.. drawn]; drawn.Clear(); return all; }
        var layout = Render<BitTileLayout<Tile>>(p =>
        {
            p.Add(c => c.Items, tiles);
            p.Add(c => c.Resizable, true);
            p.Add(c => c.ColumnSpan, t => spans[t.Title]);
            p.Add(c => c.SetSpans, (t, columns, _) => spans[t.Title] = columns);
            p.Add(c => c.ItemTemplate, t => builder => { drawn.Add(t.Title); builder.OpenComponent<BitIcon>(0); builder.CloseComponent(); });
        });
        // The first tile's template is run once more, to find out whether it renders a component.
        CollectionAssert.AreEqual(new[] { "A", "B", "C", "D", "E" }, Take().Distinct().ToArray());

        // A resize may have changed what any tile shows, and the spans it may be given.
        Assert.AreEqual("3,1", await layout.InvokeAsync(() => layout.Instance._ResizeTile(1, 3, 1, "keyboard")));
        Assert.HasCount(5, Take().Distinct().ToArray());
        Assert.AreEqual("3", layout.FindAll(".bit-tly-rsz")[1].GetAttribute("data-bit-tly-cols"));
        StringAssert.Contains(layout.Find(".bit-tly-liv").TextContent, "3");

        // A drag that ends where it started draws nothing; one that moves a tile may have changed what any shows.
        await DragStartAsync(List(layout), "A");
        await EndAsync(List(layout), "cancel");
        Assert.IsEmpty(Take());

        await DragStartAsync(List(layout), "A");
        await DragOverAsync(List(layout), 2);
        Take();
        await DropAsync(List(layout));
        Assert.HasCount(5, Take().Distinct().ToArray());

        layout.Render(p => p.Add(c => c.AriaLabel, "again"));
        Assert.HasCount(5, Take());
    }

    // A gate is a component per tile, which costs more than it saves on a tile of elements and text: such a tile is drawn
    // with the layout, again with each render of it, its new spans and the page's changes included.
    [TestMethod]
    public async Task TilesOfElementsAndText_AreDrawnWithoutAComponentEach()
    {
        var tiles = Tiles();
        var spans = tiles.ToDictionary(t => t.Title, t => t.Columns);
        var suffix = "1";
        var drawn = 0;
        IRenderedComponent<BitTileLayout<Tile>> Layout(bool componentHeader) => Render<BitTileLayout<Tile>>(p =>
        {
            p.Add(c => c.Items, tiles);
            p.Add(c => c.Resizable, true);
            p.Add(c => c.ColumnSpan, t => spans[t.Title]);
            p.Add(c => c.SetSpans, (t, columns, _) => spans[t.Title] = columns);
            p.Add(c => c.ItemTemplate, t => builder => { drawn++; builder.AddContent(0, t.Title + suffix); });
            if (componentHeader) p.Add(c => c.HeaderTemplate, _ => builder => { builder.OpenComponent<BitIcon>(0); builder.CloseComponent(); });
        });
        var layout = Layout(false);

        drawn = 0;
        Assert.AreEqual("3,1", await layout.InvokeAsync(() => layout.Instance._ResizeTile(1, 3, 1, "keyboard")));
        Assert.AreEqual(5, drawn, "No gate holds a tile back.");
        Assert.AreEqual("3", layout.FindAll(".bit-tly-rsz")[1].GetAttribute("data-bit-tly-cols"));

        suffix = "2";
        layout.Render(p => p.Add(c => c.AriaLabel, "again"));
        Assert.AreSequenceEqual(tiles.Select(t => t.Title + "2").ToList(), layout.FindAll(".bit-tly-cnt").Select(e => e.TextContent.Trim()).ToList());

        // A component in the header alone is reason enough for the gates.
        var gated = Layout(true);
        drawn = 0;
        await DragStartAsync(List(gated), "A2");
        await EndAsync(List(gated), "cancel");
        Assert.AreEqual(0, drawn);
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

    // A tile whose spans the app keeps and changes.
    private sealed class Panel(string title, int columns = 1, int rows = 1)
    {
        public string Title { get; } = title;
        public int Columns { get; set; } = columns;
        public int Rows { get; set; } = rows;
        public override string ToString() => Title;
    }

    private IRenderedComponent<BitTileLayout<Panel>> RenderResizable(IList<Panel> panels, Action<ComponentParameterCollectionBuilder<BitTileLayout<Panel>>>? extra = null)
        => Render<BitTileLayout<Panel>>(p =>
        {
            p.Add(c => c.Id, "tly");
            p.Add(c => c.Items, panels);
            p.Add(c => c.ItemLabel, t => t.Title);
            p.Add(c => c.ColumnSpan, t => t.Columns);
            p.Add(c => c.RowSpan, t => t.Rows);
            p.Add(c => c.Resizable, true);
            p.Add(c => c.SetSpans, (t, columns, rows) => { t.Columns = columns; t.Rows = rows; });
            extra?.Invoke(p);
        });

    private static string Said<T>(IRenderedComponent<BitTileLayout<T>> layout) => layout.Find(".bit-tly-liv").TextContent.Trim('\u00A0', ' ');

    [TestMethod]
    public void Resizable_GivesEveryTileANamedHandle_WithItsSpansAndLimits()
    {
        List<Panel> panels = [new("A", 2), new("B")];
        var layout = RenderResizable(panels, p => p.Add(c => c.SpanLimits, t => t.Title == "A" ? new BitTileLayoutSpanLimits { MinColumns = 2, MaxColumns = 9, MaxRows = 3 } : null));

        Assert.IsTrue(layout.Find(".bit-tly").ClassList.Contains("bit-tly-rsb"));
        var handles = layout.FindAll(".bit-tly-til > .bit-tly-rsz");
        Assert.AreEqual(2, handles.Count);
        Assert.AreEqual("Resize A", handles[0].GetAttribute("aria-label"));
        Assert.AreEqual("button", handles[0].GetAttribute("type"));
        var instructions = layout.Find($"#{handles[0].GetAttribute("aria-describedby")}");
        Assert.AreEqual("Use the arrow keys to change the size.", instructions.TextContent);
        Assert.IsTrue(instructions.HasAttribute("hidden"));

        // A's limits, its most columns cut to the grid's; B's the defaults, its most rows the most a tile can span.
        Assert.AreSequenceEqual(["2", "1", "2", "4", "1", "3"], new[] { "cols", "rows", "min-cols", "max-cols", "min-rows", "max-rows" }.Select(n => handles[0].GetAttribute($"data-bit-tly-{n}")).ToList());
        Assert.AreSequenceEqual(["1", "1", "1", "4", "1", "1000"], new[] { "cols", "rows", "min-cols", "max-cols", "min-rows", "max-rows" }.Select(n => handles[1].GetAttribute($"data-bit-tly-{n}")).ToList());

        // The script is set up on the layout's root.
        Assert.IsTrue(JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.BitTileLayout.setup"));

        // Not resizable, there are no handles.
        layout.Render(p => p.Add(c => c.Resizable, false));
        Assert.IsEmpty(layout.FindAll(".bit-tly-rsz"));
        Assert.IsEmpty(layout.FindAll(".bit-tly-liv"));
    }

    [TestMethod]
    public async Task AResize_IsClampedToTheLimits_ThenSetsTheSpans_RaisesOnResize_AndSaysTheSize()
    {
        List<Panel> panels = [new("A", 2), new("B")];
        var raised = new List<BitTileLayoutResizeEventArgs<Panel>>();
        var layout = RenderResizable(panels, p =>
        {
            p.Add(c => c.SpanLimits, _ => new BitTileLayoutSpanLimits { MaxColumns = 3, MaxRows = 2 });
            p.Add(c => c.OnResize, e => raised.Add(e));
        });

        // Past its limits by the pointer: as large as it may be.
        var answer = await layout.InvokeAsync(() => layout.Instance._ResizeTile(0, 5, 4, "mouse"));
        Assert.AreEqual("3,2", answer);
        Assert.AreEqual(3, panels[0].Columns);
        Assert.AreEqual(2, panels[0].Rows);
        Assert.HasCount(1, raised);
        Assert.AreEqual((2, 1, 3, 2), (raised[0].OldColumnSpan, raised[0].OldRowSpan, raised[0].NewColumnSpan, raised[0].NewRowSpan));
        Assert.AreEqual(BitSortableInput.Mouse, raised[0].Input);
        Assert.AreEqual("A: 3 columns by 2 rows.", Said(layout));
        Assert.AreEqual("grid-column:span 3;grid-row:span 2", layout.FindAll(".bit-tly-til")[0].GetAttribute("style"));
        Assert.AreEqual("3", layout.FindAll(".bit-tly-rsz")[0].GetAttribute("data-bit-tly-cols"));

        // Down to one cell from the keyboard.
        Assert.AreEqual("1,1", await layout.InvokeAsync(() => layout.Instance._ResizeTile(0, 1, 1, "keyboard")));
        Assert.AreEqual(BitSortableInput.Keyboard, raised[^1].Input);
        Assert.AreEqual("A: 1 column by 1 row.", Said(layout));

        // A step past a limit changes nothing, and the size the tile keeps is said again.
        raised.Clear();
        Assert.AreEqual("1,1", await layout.InvokeAsync(() => layout.Instance._ResizeTile(0, 0, 1, "keyboard")));
        Assert.IsEmpty(raised);
        Assert.AreEqual("A: 1 column by 1 row.", Said(layout));

        // A tile that is gone is no tile.
        Assert.AreEqual("", await layout.InvokeAsync(() => layout.Instance._ResizeTile(5, 2, 2, "mouse")));
    }

    [TestMethod]
    public async Task ADisabledLayout_ResizesNoTile_AndTheResizeWordsAreTheStrings()
    {
        List<Panel> panels = [new("A")];
        var raised = 0;
        var layout = RenderResizable(panels, p =>
        {
            p.Add(c => c.Disabled, true);
            p.Add(c => c.OnResize, _ => raised++);
            p.Add(c => c.Strings, new BitTileLayoutStrings
            {
                Resize = "{0} anpassen",
                ResizeInstructions = "Mit den Pfeiltasten.",
                Size = (title, columns, rows) => $"{title}: {columns} x {rows}.",
            });
        });

        var handle = layout.Find(".bit-tly-rsz");
        Assert.IsTrue(handle.HasAttribute("disabled"));
        Assert.AreEqual("true", handle.GetAttribute("aria-disabled"));
        Assert.AreEqual("A anpassen", handle.GetAttribute("aria-label"));
        Assert.AreEqual("Mit den Pfeiltasten.", layout.Find($"#{handle.GetAttribute("aria-describedby")}").TextContent);

        Assert.AreEqual("1,1", await layout.InvokeAsync(() => layout.Instance._ResizeTile(0, 3, 3, "mouse")));
        Assert.AreEqual(0, raised);
        Assert.AreEqual(1, panels[0].Columns);
        Assert.AreEqual("A: 1 x 1.", Said(layout));
    }

    [TestMethod]
    public async Task Resizing_ATile_GivesTheOthersTheLimitsAndTheContentItLeavesThem()
    {
        List<Panel> panels = [new("A"), new("B")];
        var layout = RenderResizable(panels, p =>
        {
            p.Add(c => c.Columns, 6);
            p.Add(c => c.SpanLimits, t => new BitTileLayoutSpanLimits { MaxColumns = 6 - panels.Where(o => o != t).Sum(o => o.Columns) });
            p.Add(c => c.ItemTemplate, _ => builder =>
            {
                builder.OpenComponent<BitText>(0);
                builder.AddComponentParameter(1, nameof(BitText.ChildContent), (RenderFragment)(b => b.AddContent(0, $"total {panels.Sum(o => o.Columns)}")));
                builder.CloseComponent();
            });
        });
        Assert.AreEqual("5", layout.FindAll(".bit-tly-rsz")[1].GetAttribute("data-bit-tly-max-cols"));

        await layout.InvokeAsync(() => layout.Instance._ResizeTile(0, 4, 1, "keyboard"));

        Assert.AreEqual("2", layout.FindAll(".bit-tly-rsz")[1].GetAttribute("data-bit-tly-max-cols"));
        StringAssert.Contains(layout.FindAll(".bit-tly-cnt")[1].TextContent, "total 5");
    }
}
