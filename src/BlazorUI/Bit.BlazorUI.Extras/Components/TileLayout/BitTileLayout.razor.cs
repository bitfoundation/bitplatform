namespace Bit.BlazorUI;

/// <summary>
/// BitTileLayout is a grid of tiles a person arranges - a dashboard of cards, charts and lists - each spanning some
/// columns and rows, moved to another place by the mouse, a finger, a pen or the keyboard.
/// </summary>
/// <remarks>
/// The layout shows the app's own list of items (<see cref="Items"/>) as tiles in its order: they flow into the grid of
/// <see cref="Columns"/> columns left to right (right to left in RTL) and down, each in the first place it fits, spanning
/// the columns and rows its <see cref="ColumnSpan"/> and <see cref="RowSpan"/> say. A move changes the order of that list.
/// The tiles are the items of a <see cref="BitSortable{TItem}"/>, so dragging, the keyboard and what screen readers hear
/// work as the sortable's do.
/// </remarks>
/// <typeparam name="TItem">The type of the tiles.</typeparam>
public partial class BitTileLayout<TItem> : BitComponentBase
{
    private BitSortableClassStyles? _sortableClasses;
    private BitSortableClassStyles? _sortableStyles;
    private BitSortableStrings? _sortableStrings;



    /// <summary>
    /// Custom CSS classes for different parts of the layout.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitTileLayoutClassStyles? Classes { get; set; }

    /// <summary>
    /// How many columns the grid has; a tile spans some of them. A tile wider than the grid takes a whole row. Defaults
    /// to 4.
    /// </summary>
    [Parameter, ResetStyleBuilder] public int Columns { get; set; } = 4;

    /// <summary>
    /// How many columns a tile spans: 1 when unset, and never more than <see cref="Columns"/>.
    /// </summary>
    [Parameter] public Func<TItem, int>? ColumnSpan { get; set; }

    /// <summary>
    /// Whether a tile fills the first hole it fits in, even one before the tile ahead of it in the order. The grid has
    /// fewer holes, but the tiles are no longer shown in their order: the keyboard, a screen reader and the eye then go
    /// different ways, so use it only where the order does not matter.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool Dense { get; set; }

    /// <summary>
    /// What an empty layout shows, in place of <see cref="EmptyText"/>.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What an empty layout says. Defaults to BitStrings' NoItemsFound.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// What the header of every tile shows, in place of its title (its <see cref="ItemLabel"/>). The tile is moved by
    /// its header.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? HeaderTemplate { get; set; }

    /// <summary>
    /// How the layout tells its tiles apart, for items that are not compared by reference (records, or items made again
    /// from data): a value unique to each, such as its id.
    /// </summary>
    [Parameter] public Func<TItem, object>? ItemKey { get; set; }

    /// <summary>
    /// What a tile is called: the title its header shows, and what screen readers hear when it is picked up, moved and
    /// dropped. Defaults to the item's ToString().
    /// </summary>
    [Parameter] public Func<TItem, string>? ItemLabel { get; set; }

    /// <summary>
    /// The tiles of the layout, in their order. A move changes the list, so it is not a read-only one; bind it with
    /// <c>@bind-Items</c> to hear about the change.
    /// </summary>
    [Parameter, ResetClassBuilder] public IList<TItem>? Items { get; set; }

    /// <summary>
    /// The callback for when a move changed <see cref="Items"/>, raised after <see cref="OnMove"/>.
    /// </summary>
    [Parameter] public EventCallback<IList<TItem>> ItemsChanged { get; set; }

    /// <summary>
    /// What a tile shows under its header.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// The callback for when a tile was moved to another place in the order: the place to save the new order.
    /// </summary>
    [Parameter] public EventCallback<BitTileLayoutMoveEventArgs<TItem>> OnMove { get; set; }

    /// <summary>
    /// Whether the tiles can be moved: a tile is dragged by its header, by the mouse, a finger or a pen, and moved from
    /// the keyboard (Space on the tile, the arrows, Space). Defaults to true.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool Reorderable { get; set; } = true;

    /// <summary>
    /// How many rows a tile spans: 1 when unset.
    /// </summary>
    [Parameter] public Func<TItem, int>? RowSpan { get; set; }

    /// <summary>
    /// The layout's own words, to translate or reword them.
    /// </summary>
    [Parameter] public BitTileLayoutStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the layout.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitTileLayoutClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-tly";

    protected override void RegisterCssClasses()
    {
        ClassBuilder.Register(() => Dense ? "bit-tly-dns" : string.Empty);
        ClassBuilder.Register(() => CanMove ? "bit-tly-ror" : string.Empty);

        ClassBuilder.Register(() => Classes?.Root);
    }

    protected override void RegisterCssStyles()
    {
        // The grid's columns, as a private variable the grid reads: a parameter, so it never inherits into a layout
        // nested in a tile (the root rule resets it).
        StyleBuilder.Register(() => FormattableString.Invariant($"--bit-tly-cols:{ColumnCount}"));

        StyleBuilder.Register(() => Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        _sortableClasses = new() { Item = $"bit-tly-til {Classes?.Tile}", Empty = $"bit-tly-emp {Classes?.Empty}" };
        _sortableStyles = Styles is null ? null : new() { Item = Styles.Tile, Empty = Styles.Empty };
        _sortableStrings ??= SortableStrings();
    }



    private int ColumnCount => Math.Max(1, Columns);

    // A read-only list (an array) can be shown, but no tile of it moved.
    private bool IsReadOnly => Items is null || Items.IsReadOnly;

    private bool CanMove => Reorderable && Disabled is false && IsReadOnly is false;

    private string ListId => $"{_Id}-list";

    private BitTileLayoutStrings Words => Strings ?? BitTileLayoutStrings.Default;

    private string LabelOf(TItem item) => ItemLabel?.Invoke(item) ?? item?.ToString() ?? "";

    // The columns a tile spans, cut to the grid's, and the rows it spans.
    private int ColumnSpanOf(TItem item) => Math.Clamp(ColumnSpan?.Invoke(item) ?? 1, 1, ColumnCount);

    private int RowSpanOf(TItem item) => Math.Max(1, RowSpan?.Invoke(item) ?? 1);

    // A tile's spans, written on the sortable's item that is the tile.
    private string? SpanStyle(TItem item)
        => FormattableString.Invariant($"grid-column:span {ColumnSpanOf(item)};grid-row:span {RowSpanOf(item)}");

    // What the tiles' sortable says: its own words, a pick-up, a move and a drop followed by where the tile is in the grid.
    private BitSortableStrings SortableStrings()
    {
        var defaults = BitSortableStrings.Default;
        return new BitSortableStrings
        {
            PickedUp = a => WithPlace(defaults.PickedUp(a), a),
            Moved = a => WithPlace(defaults.Moved(a), a),
            Dropped = a => WithPlace(defaults.Dropped(a), a),
        };
    }

    private string WithPlace(string text, BitSortableAnnouncement a)
    {
        var places = Place();
        var index = a.Position - 1;
        if (index < 0 || index >= places.Count) return text;
        var (row, column) = places[index];
        return $"{text} {string.Format(System.Globalization.CultureInfo.CurrentCulture, Words.Place, row, column)}";
    }

    /// <summary>
    /// Where each tile is in the grid, in the order of <see cref="Items"/>: its row and its column, from 1 - CSS grid's
    /// auto-placement of the tiles by row, sparse (each tile after the one before it) or, with <see cref="Dense"/>, dense
    /// (each tile in the first place it fits).
    /// </summary>
    internal IReadOnlyList<(int Row, int Column)> Place()
    {
        var places = new List<(int Row, int Column)>();
        if (Items is null) return places;

        var columns = ColumnCount;
        var taken = new List<bool[]>();
        int row = 0, column = 0;
        foreach (var item in Items)
        {
            var width = ColumnSpanOf(item);
            var height = RowSpanOf(item);
            if (Dense) (row, column) = (0, 0);

            while (true)
            {
                if (column + width > columns)
                {
                    row++;
                    column = 0;
                    continue;
                }
                if (IsFree(row, column, width, height)) break;
                column++;
            }

            for (int r = row; r < row + height; r++)
            {
                while (taken.Count <= r) taken.Add(new bool[columns]);
                for (int c = column; c < column + width; c++) taken[r][c] = true;
            }
            places.Add((row + 1, column + 1));
            column += width;
        }
        return places;

        bool IsFree(int row, int column, int width, int height)
        {
            for (int r = row; r < row + height && r < taken.Count; r++)
            {
                for (int c = column; c < column + width; c++)
                {
                    if (taken[r][c]) return false;
                }
            }
            return true;
        }
    }

    // A drag ended: the sortable reordered Items, which the page hears of.
    private async Task HandleEndAsync(BitSortableEventArgs<TItem> e)
    {
        if (e.Canceled || e.IsClone || Items is null || e.OldIndex == e.NewIndex) return;

        await OnMove.InvokeAsync(new() { Item = e.Item, OldIndex = e.OldIndex, NewIndex = e.NewIndex, Input = e.Input });
        await ItemsChanged.InvokeAsync(Items);
    }
}