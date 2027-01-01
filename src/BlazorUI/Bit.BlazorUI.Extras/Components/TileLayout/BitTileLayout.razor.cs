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
    // The resizing script's handle, set up once the layout can be resized, and what its live region last said (a space
    // added or taken each time, so the same words are said again).
    private DotNetObjectReference<BitTileLayout<TItem>>? _dotnetObj;
    private IJSObjectReference? _resizing;
    private bool _resizingStarted;
    private string _announcement = "";
    private bool _announceTick;
    // The templates of the tiles' sortable, each made once, whether the tiles are drawn behind gates, and the version of
    // what the tiles show (see TileTemplate).
    private RenderFragment<TItem>? _tileTemplate;
    private RenderFragment<TItem>? _gatedTemplate;
    private bool? _gatesTiles;
    private int _tilesVersion;

    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// The default values of the parameters of the layout, cascaded through a <see cref="BitParams"/>. A value set
    /// on the layout itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitTileLayoutParams.ParamName)]
    public BitTileLayoutParams? CascadingParameters { get; set; }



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
    /// The callback for when a tile was resized (see <see cref="Resizable"/>), raised after <see cref="SetSpans"/>: the
    /// place to change its spans, when there is no SetSpans, and to save them.
    /// </summary>
    [Parameter] public EventCallback<BitTileLayoutResizeEventArgs<TItem>> OnResize { get; set; }

    /// <summary>
    /// Whether the tiles can be moved: a tile is dragged by its header, by the mouse, a finger or a pen, and moved from
    /// the keyboard (Space on the tile, the arrows, Space). Defaults to true.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool Reorderable { get; set; } = true;

    /// <summary>
    /// Whether the tiles can be resized: a handle at each tile's corner is dragged by the mouse, a finger or a pen, the
    /// tile snapping to whole cells as it goes (Escape puts it back), and its arrow keys add or take a column or a row.
    /// The new spans reach the app through <see cref="SetSpans"/> and <see cref="OnResize"/>, within the tile's
    /// <see cref="SpanLimits"/>.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool Resizable { get; set; }

    /// <summary>
    /// How many rows a tile spans: 1 when unset.
    /// </summary>
    [Parameter] public Func<TItem, int>? RowSpan { get; set; }

    /// <summary>
    /// Changes the spans of a resized tile, with its new columns and rows - the counterpart of <see cref="ColumnSpan"/>
    /// and <see cref="RowSpan"/>, which the layout calls itself before <see cref="OnResize"/>.
    /// </summary>
    [Parameter] public Action<TItem, int, int>? SetSpans { get; set; }

    /// <summary>
    /// The fewest and most columns and rows a tile may be resized to. Unset, a tile spans from one cell to the grid's
    /// columns and any rows.
    /// </summary>
    [Parameter] public Func<TItem, BitTileLayoutSpanLimits?>? SpanLimits { get; set; }

    /// <summary>
    /// The layout's own words, to translate or reword them.
    /// </summary>
    [Parameter] public BitTileLayoutStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the layout.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitTileLayoutClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-tly";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Dense, "bit-tly-dns");
        parts.Add(CanMove, "bit-tly-ror");
        parts.Add(Resizable, "bit-tly-rsb");

        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        // The grid's columns, as a private variable the grid reads: a parameter, so it never inherits into a layout
        // nested in a tile (the root rule resets it).
        parts.Add(FormattableString.Invariant($"--bit-tly-cols:{ColumnCount}"));

        parts.Add(Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        // Before anything below reads the parameters a BitParams may fill in.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();

        _tilesVersion++;

        _sortableClasses = new() { Item = $"bit-tly-til {Classes?.Tile}", Empty = $"bit-tly-emp {Classes?.Empty}" };
        _sortableStyles = Styles is null ? null : new() { Item = Styles.Tile, Empty = Styles.Empty };
        _sortableStrings ??= SortableStrings();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The script is set up the first time the layout is resizable, and stays: it only acts on the handles there are.
        // Marked as started before the round trip, so a render while it is out does not set it up a second time.
        if (Resizable && _resizingStarted is false && IsDisposed is false)
        {
            _resizingStarted = true;
            _dotnetObj ??= DotNetObjectReference.Create(this);
            var resizing = await _js.BitTileLayoutSetup(RootElement, _dotnetObj);

            // Disposed while the setup was out: DisposeAsync had nothing to end, so this ends it.
            if (IsDisposed)
            {
                try
                {
                    await resizing.InvokeVoidAsync("dispose");
                    await resizing.DisposeAsync();
                }
                catch (JSDisconnectedException) { } // we can ignore this exception here
                return;
            }

            _resizing = resizing;
        }
    }



    private int ColumnCount => Math.Max(1, Columns);

    // A read-only list (an array) can be shown, but no tile of it moved.
    private bool IsReadOnly => Items is null || Items.IsReadOnly;

    private bool CanMove => Reorderable && Disabled is false && IsReadOnly is false;

    private string ListId => $"{_Id}-list";

    private string InstructionsId => $"{_Id}-rsz";

    // What draws the tiles. Tiles the app's templates put components in are each drawn behind a gate: again only when it is
    // another tile, its spans changed or what it shows may have (the page gave the layout its parameters again, a tile was
    // dropped or resized), not with each render of the layout or step of a drag. The gate is a component per tile, which costs more
    // than it saves on a tile of elements and text, or of parts that are gates themselves (a dashboard's widget), so such a
    // tile is drawn in the list. Decided once, by the first tile there is: a gate added or taken away later would make the
    // components of every tile anew.
    private RenderFragment<TItem> TileTemplate
    {
        get
        {
            if (_gatesTiles is null && Items?.Count > 0 && (HeaderTemplate is not null || ItemTemplate is not null))
            {
                var first = Items[0];
                _gatesTiles = BitRenderFragments.RendersComponent(HeaderTemplate?.Invoke(first)) ||
                              BitRenderFragments.RendersComponent(ItemTemplate?.Invoke(first));
            }

            if (_gatesTiles is not true) return _tileTemplate ??= TileFragment;

            return _gatedTemplate ??= item => BitItemGate.Render(new TileState(new(item, _tilesVersion), ColumnSpanOf(item), RowSpanOf(item)), tile => TileFragment(tile.Item.Item));
        }
    }

    private readonly record struct TileState(BitItemState<TItem> Item, int ColumnSpan, int RowSpan)
    {
        // By hand, for the AOT build (BitGenericRecordsAotContractTests).
        public bool Equals(TileState other) => Item.Equals(other.Item) && ColumnSpan == other.ColumnSpan && RowSpan == other.RowSpan;

        public override int GetHashCode() => HashCode.Combine(Item, ColumnSpan, RowSpan);
    }

    // The spans a tile may be resized to: its own limits, within one cell and the grid's columns.
    private (int MinColumns, int MaxColumns, int MinRows, int MaxRows) LimitsOf(TItem item)
    {
        var limits = SpanLimits?.Invoke(item);
        var maxColumns = Math.Clamp(limits?.MaxColumns ?? ColumnCount, 1, ColumnCount);
        var minColumns = Math.Clamp(limits?.MinColumns ?? 1, 1, maxColumns);
        var maxRows = Math.Clamp(limits?.MaxRows ?? BitTileLayoutSpanLimits.MaxRowSpan, 1, BitTileLayoutSpanLimits.MaxRowSpan);
        var minRows = Math.Clamp(limits?.MinRows ?? 1, 1, maxRows);
        return (minColumns, maxColumns, minRows, maxRows);
    }

    private string ResizeLabel(TItem item)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture, Words.Resize, LabelOf(item));

    private static BitSortableInput InputOf(string input) => input switch
    {
        "touch" => BitSortableInput.Touch,
        "pen" => BitSortableInput.Pen,
        "keyboard" => BitSortableInput.Keyboard,
        _ => BitSortableInput.Mouse,
    };

    private BitTileLayoutStrings Words => Strings ?? BitTileLayoutStrings.Default;

    private string LabelOf(TItem item) => ItemLabel?.Invoke(item) ?? item?.ToString() ?? "";

    // The columns a tile spans, cut to the grid's, and the rows it spans.
    private int ColumnSpanOf(TItem item) => Math.Clamp(ColumnSpan?.Invoke(item) ?? 1, 1, ColumnCount);

    private int RowSpanOf(TItem item) => Math.Clamp(RowSpan?.Invoke(item) ?? 1, 1, BitTileLayoutSpanLimits.MaxRowSpan);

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

    /// <summary>
    /// A tile's handle asked for other spans (the pointer let go of it, or an arrow key was pressed on it): within the
    /// tile's limits they are handed to the app (<see cref="SetSpans"/>, then <see cref="OnResize"/>), and the size the
    /// tile has then is said. Answers with the spans the tile has, as "columns,rows".
    /// </summary>
    [JSInvokable("ResizeTile")]
    public async Task<string> _ResizeTile(int index, int columns, int rows, string input)
    {
        if (IsDisposed || Items is null || index < 0 || index >= Items.Count) return "";

        var item = Items[index];
        var oldColumns = ColumnSpanOf(item);
        var oldRows = RowSpanOf(item);
        if (Resizable && Disabled is false)
        {
            var (minColumns, maxColumns, minRows, maxRows) = LimitsOf(item);
            var newColumns = Math.Clamp(columns, minColumns, maxColumns);
            var newRows = Math.Clamp(rows, minRows, maxRows);
            if (newColumns != oldColumns || newRows != oldRows)
            {
                SetSpans?.Invoke(item, newColumns, newRows);
                // What the other tiles show, and the spans they may be resized to, may hang on this one's (TileTemplate).
                _tilesVersion++;
                await OnResize.InvokeAsync(new()
                {
                    Item = item,
                    OldColumnSpan = oldColumns,
                    OldRowSpan = oldRows,
                    NewColumnSpan = newColumns,
                    NewRowSpan = newRows,
                    Input = InputOf(input),
                });
            }
        }

        // Said whether it changed or not, so a step past a limit is heard as the size the tile keeps.
        _announceTick = _announceTick is false;
        _announcement = Words.Size(LabelOf(item), ColumnSpanOf(item), RowSpanOf(item)) + (_announceTick ? "\u00A0" : "");
        StateHasChanged();
        return FormattableString.Invariant($"{ColumnSpanOf(item)},{RowSpanOf(item)}");
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        if (_resizing is not null)
        {
            try
            {
                await _resizing.InvokeVoidAsync("dispose");
                await _resizing.DisposeAsync();
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
            _resizing = null;
        }
        _dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }

    // A drag ended: the sortable reordered Items, which the page hears of.
    private async Task HandleEndAsync(BitSortableEventArgs<TItem> e)
    {
        if (e.Canceled || e.IsClone || Items is null || e.OldIndex == e.NewIndex)
        {
            SkipEventRender();
            return;
        }

        _tilesVersion++;

        await OnMove.InvokeAsync(new() { Item = e.Item, OldIndex = e.OldIndex, NewIndex = e.NewIndex, Input = e.Input });
        await ItemsChanged.InvokeAsync(Items);
    }
}