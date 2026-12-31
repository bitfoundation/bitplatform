namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.TileLayout;

public partial class BitTileLayoutDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Classes",
            Type = "BitTileLayoutClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the layout.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Columns",
            Type = "int",
            DefaultValue = "4",
            Description = "How many columns the grid has; a tile spans some of them. A tile wider than the grid takes a whole row.",
        },
        new()
        {
            Name = "ColumnSpan",
            Type = "Func<TItem, int>?",
            DefaultValue = "null",
            Description = "How many columns a tile spans: 1 when unset, and never more than Columns.",
        },
        new()
        {
            Name = "Dense",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether a tile fills the first hole it fits in, even one before the tile ahead of it in the order. The grid has fewer holes, but the tiles are no longer shown in their order: the keyboard, a screen reader and the eye then go different ways, so use it only where the order does not matter.",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "What an empty layout shows, in place of EmptyText.",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What an empty layout says. Defaults to BitStrings' NoItemsFound.",
        },
        new()
        {
            Name = "HeaderTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "What the header of every tile shows, in place of its title (its ItemLabel). The tile is moved by its header.",
        },
        new()
        {
            Name = "ItemKey",
            Type = "Func<TItem, object>?",
            DefaultValue = "null",
            Description = "How the layout tells its tiles apart, for items that are not compared by reference (records, or items made again from data): a value unique to each, such as its id.",
        },
        new()
        {
            Name = "ItemLabel",
            Type = "Func<TItem, string>?",
            DefaultValue = "null",
            Description = "What a tile is called: the title its header shows, and what screen readers hear when it is picked up, moved and dropped. Defaults to the item's ToString().",
        },
        new()
        {
            Name = "Items",
            Type = "IList<TItem>?",
            DefaultValue = "null",
            Description = "The tiles of the layout, in their order. A move changes the list, so it is not a read-only one; bind it with @bind-Items to hear about the change.",
        },
        new()
        {
            Name = "ItemsChanged",
            Type = "EventCallback<IList<TItem>>",
            DefaultValue = "",
            Description = "The callback for when a move changed Items, raised after OnMove.",
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "What a tile shows under its header.",
        },
        new()
        {
            Name = "OnMove",
            Type = "EventCallback<BitTileLayoutMoveEventArgs<TItem>>",
            DefaultValue = "",
            Description = "The callback for when a tile was moved to another place in the order: the place to save the new order.",
            LinkType = LinkType.Link,
            Href = "#move-event-args",
        },
        new()
        {
            Name = "OnResize",
            Type = "EventCallback<BitTileLayoutResizeEventArgs<TItem>>",
            DefaultValue = "",
            Description = "The callback for when a tile was resized (see Resizable), raised after SetSpans: the place to change its spans, when there is no SetSpans, and to save them.",
            LinkType = LinkType.Link,
            Href = "#resize-event-args",
        },
        new()
        {
            Name = "Reorderable",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the tiles can be moved: a tile is dragged by its header, by the mouse, a finger or a pen, and moved from the keyboard (Space on the tile, the arrows, Space).",
        },
        new()
        {
            Name = "Resizable",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the tiles can be resized: a handle at each tile's corner is dragged by the mouse, a finger or a pen, the tile snapping to whole cells as it goes (Escape puts it back), and its arrow keys add or take a column or a row. The new spans reach the app through SetSpans and OnResize, within the tile's SpanLimits.",
        },
        new()
        {
            Name = "RowSpan",
            Type = "Func<TItem, int>?",
            DefaultValue = "null",
            Description = "How many rows a tile spans: 1 when unset.",
        },
        new()
        {
            Name = "SetSpans",
            Type = "Action<TItem, int, int>?",
            DefaultValue = "null",
            Description = "Changes the spans of a resized tile, with its new columns and rows - the counterpart of ColumnSpan and RowSpan, which the layout calls itself before OnResize.",
        },
        new()
        {
            Name = "SpanLimits",
            Type = "Func<TItem, BitTileLayoutSpanLimits?>?",
            DefaultValue = "null",
            Description = "The fewest and most columns and rows a tile may be resized to. Unset, a tile spans from one cell to the grid's columns and any rows.",
            LinkType = LinkType.Link,
            Href = "#span-limits",
        },
        new()
        {
            Name = "Strings",
            Type = "BitTileLayoutStrings?",
            DefaultValue = "null",
            Description = "The layout's own words, to translate or reword them.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitTileLayoutClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the layout.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "move-event-args",
            Title = "BitTileLayoutMoveEventArgs<TItem>",
            Description = "A tile was moved to another place in the order of the tiles.",
            Parameters =
            [
                new() { Name = "Item", Type = "TItem", DefaultValue = "", Description = "The tile that was moved." },
                new() { Name = "OldIndex", Type = "int", DefaultValue = "0", Description = "Where the tile was in the order, from 0." },
                new() { Name = "NewIndex", Type = "int", DefaultValue = "0", Description = "Where the tile is now in the order, from 0." },
                new() { Name = "Input", Type = "BitSortableInput", DefaultValue = "BitSortableInput.Mouse", Description = "What moved it: the mouse, a finger, a pen or the keyboard." },
            ]
        },
        new()
        {
            Id = "resize-event-args",
            Title = "BitTileLayoutResizeEventArgs<TItem>",
            Description = "A tile was resized: it spans other columns and rows.",
            Parameters =
            [
                new() { Name = "Item", Type = "TItem", DefaultValue = "", Description = "The tile that was resized." },
                new() { Name = "OldColumnSpan", Type = "int", DefaultValue = "0", Description = "The columns it spanned." },
                new() { Name = "OldRowSpan", Type = "int", DefaultValue = "0", Description = "The rows it spanned." },
                new() { Name = "NewColumnSpan", Type = "int", DefaultValue = "0", Description = "The columns it spans now." },
                new() { Name = "NewRowSpan", Type = "int", DefaultValue = "0", Description = "The rows it spans now." },
                new() { Name = "Input", Type = "BitSortableInput", DefaultValue = "BitSortableInput.Mouse", Description = "What resized it: the mouse, a finger, a pen or the keyboard." },
            ]
        },
        new()
        {
            Id = "span-limits",
            Title = "BitTileLayoutSpanLimits",
            Description = "The sizes a tile may be resized to (see SpanLimits): its fewest and most columns and rows.",
            Parameters =
            [
                new() { Name = "MinColumns", Type = "int", DefaultValue = "1", Description = "The fewest columns the tile spans." },
                new() { Name = "MaxColumns", Type = "int?", DefaultValue = "null", Description = "The most columns the tile spans; never more than the grid's. Unset, the grid's." },
                new() { Name = "MinRows", Type = "int", DefaultValue = "1", Description = "The fewest rows the tile spans." },
                new() { Name = "MaxRows", Type = "int?", DefaultValue = "null", Description = "The most rows the tile spans. Unset, as many as it is given." },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitTileLayoutStrings",
            Description = "The words of the layout of its own, beside what its sortable says (picked up, moved, dropped).",
            Parameters =
            [
                new() { Name = "Tiles", Type = "string", DefaultValue = "\"Tiles\"", Description = "What the list of the tiles is called for screen readers, when the layout has no AriaLabel of its own." },
                new() { Name = "Place", Type = "string", DefaultValue = "\"Row {0}, column {1}.\"", Description = "Where a tile is in the grid, said after it is picked up, moved and dropped, with its row ({0}) and its column ({1}), both counted from 1 and the column from the start of the row." },
                new() { Name = "Resize", Type = "string", DefaultValue = "\"Resize {0}\"", Description = "The name of a tile's resize handle (see Resizable), with the tile's title ({0})." },
                new() { Name = "ResizeInstructions", Type = "string", DefaultValue = "\"Use the arrow keys to change the size.\"", Description = "What a resize handle tells screen readers it is used with." },
                new() { Name = "Size", Type = "Func<string, int, int, string>", DefaultValue = "\"{title}: {columns} columns by {rows} rows.\"", Description = "What screen readers hear when a tile was resized: from the tile's title, the columns and the rows it spans (a column and a row in the singular when there is one)." },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitTileLayoutClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitTileLayout." },
                new() { Name = "Grid", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the grid the tiles of the BitTileLayout are laid out in." },
                new() { Name = "Tile", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every tile of the BitTileLayout." },
                new() { Name = "Header", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the header of every tile of the BitTileLayout, which it is moved by." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the title of every tile of the BitTileLayout." },
                new() { Name = "Content", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the content of every tile of the BitTileLayout." },
                new() { Name = "ResizeHandle", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the resize handle of every tile of the BitTileLayout." },
                new() { Name = "Empty", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what an empty BitTileLayout shows." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-TileLayout-gap", DefaultValue = "spacing(2)", Description = "Space between the tiles." },
        new() { Name = "--bit-TileLayout-row-height", DefaultValue = "8rem", Description = "Height of a row of the grid; a tile spanning rows is as tall as they are, with the gaps between them." },
        new() { Name = "--bit-TileLayout-tile-background", DefaultValue = "--bit-clr-bg-pri", Description = "Background of a tile." },
        new() { Name = "--bit-TileLayout-tile-border-color", DefaultValue = "--bit-clr-brd-sec", Description = "Border of a tile, and the line under its header." },
        new() { Name = "--bit-TileLayout-tile-border-radius", DefaultValue = "--bit-shp-radius-surface", Description = "Corner radius of a tile." },
        new() { Name = "--bit-TileLayout-header-padding", DefaultValue = "spacing(1) spacing(1.5)", Description = "Space inside a tile's header." },
        new() { Name = "--bit-TileLayout-title-color", DefaultValue = "--bit-clr-fg-pri", Description = "A tile's title." },
        new() { Name = "--bit-TileLayout-content-padding", DefaultValue = "spacing(1.5)", Description = "Space inside a tile's content." },
        new() { Name = "--bit-TileLayout-resize-handle-color", DefaultValue = "--bit-clr-fg-sec", Description = "The handle that resizes a tile." },
        new() { Name = "--bit-TileLayout-resize-outline-color", DefaultValue = "--bit-clr-pri", Description = "The outline of a tile being resized by the pointer." },
    ];



    // A tile of the demo's layouts.
    public class DashboardTile
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Text { get; set; } = "";
        public string Icon { get; set; } = BitIconName.Tiles;
        public int Columns { get; set; } = 1;
        public int Rows { get; set; } = 1;
        public int Clicks { get; set; }
    }

    private static List<DashboardTile> Tiles() =>
    [
        new() { Id = 1, Title = "Revenue", Text = "$48,200 this month", Icon = BitIconName.Money, Columns = 2 },
        new() { Id = 2, Title = "Orders", Text = "1,284 orders", Icon = BitIconName.ShoppingCart },
        new() { Id = 3, Title = "Visitors", Text = "32,904 visitors", Icon = BitIconName.People, Rows = 2 },
        new() { Id = 4, Title = "Tasks", Text = "7 open tasks", Icon = BitIconName.TaskManager },
        new() { Id = 5, Title = "Messages", Text = "3 unread", Icon = BitIconName.Mail },
        new() { Id = 6, Title = "Activity", Text = "The last week, day by day", Icon = BitIconName.Chart, Columns = 3 },
    ];

    private IList<DashboardTile> basicTiles = Tiles();
    private IList<DashboardTile> templateTiles = Tiles();
    private IList<DashboardTile> eventTiles = Tiles();
    private IList<DashboardTile> resizeTiles = Tiles();
    private static readonly BitTileLayoutSpanLimits spanLimits = new() { MaxColumns = 3, MaxRows = 2 };
    private string lastResize = "none yet";
    private IList<DashboardTile> columnTiles = Tiles();
    private IList<DashboardTile> denseTiles = Tiles();
    private readonly IList<DashboardTile> fixedTiles = Tiles();
    private readonly IList<DashboardTile> emptyTiles = [];
    private readonly IList<DashboardTile> disabledTiles = Tiles();
    private readonly BitTileLayoutParams[] layoutParams =
    [
        new() { Columns = 3, Resizable = true }
    ];

    private IList<DashboardTile> paramsFirst = Tiles();
    private IList<DashboardTile> paramsSecond = Tiles();

    private IList<DashboardTile> styleTiles = Tiles();
    private IList<DashboardTile> classTiles = Tiles();
    private IList<DashboardTile> rtlTiles =
    [
        new() { Id = 1, Title = "درآمد", Text = "۴۸٬۲۰۰ دلار در این ماه", Columns = 2 },
        new() { Id = 2, Title = "سفارش‌ها", Text = "۱٬۲۸۴ سفارش" },
        new() { Id = 3, Title = "بازدیدکنندگان", Text = "۳۲٬۹۰۴ بازدید", Rows = 2 },
        new() { Id = 4, Title = "کارها", Text = "۷ کار باز" },
    ];

    private string lastMove = "none yet";

    private void HandleResize(BitTileLayoutResizeEventArgs<DashboardTile> e)
    {
        lastResize = $"{e.Item.Title}: {e.OldColumnSpan}x{e.OldRowSpan} to {e.NewColumnSpan}x{e.NewRowSpan} ({e.Input})";
    }

    private void HandleMove(BitTileLayoutMoveEventArgs<DashboardTile> e)
    {
        lastMove = $"{e.Item.Title}: #{e.OldIndex + 1} to #{e.NewIndex + 1} ({e.Input})";
    }
}