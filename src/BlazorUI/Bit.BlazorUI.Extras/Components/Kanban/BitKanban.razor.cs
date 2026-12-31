namespace Bit.BlazorUI;

/// <summary>
/// BitKanban is a board of cards in columns that work moves through - To do, Doing, Done - which people drag a card
/// across, by the mouse, a finger, a pen or the keyboard.
/// </summary>
/// <remarks>
/// The board shows the app's own list of cards (<see cref="Items"/>) in the columns their <see cref="ColumnKey"/>
/// names, in the list's order. A move changes that list - the card is put among the cards of its new column - and the
/// card's column is the app's to change, in <see cref="OnMove"/> or through <see cref="SetColumnKey"/>: a card whose key
/// still names the old column goes back to it at the next render. Each column is a <see cref="BitSortable{TItem}"/>,
/// so dragging, the keyboard and what screen readers hear work as the sortable's do.
/// </remarks>
/// <typeparam name="TItem">The type of the cards.</typeparam>
public partial class BitKanban<TItem> : BitComponentBase
{
    // A cell of the board: the cards of a column in a swimlane, each a sortable of its own. A board without swimlanes has
    // one implicit lane, whose key is empty, and a cell per column.
    private readonly record struct Cell(string Lane, string Column);

    // The cards of each cell as its sortable holds them: the same list for as long as the cell is there, refilled only
    // when the cards it should hold change.
    private readonly Dictionary<Cell, List<TItem>> _lists = [];
    // The cards each cell was last given from Items, apart from its list: a sortable reorders its list live during a
    // drag, so a render meanwhile refills a list only when what the page hands the board has changed.
    private readonly Dictionary<Cell, List<TItem>> _given = [];
    // The swimlanes drawn, one per key; none on a board without swimlanes.
    private readonly List<BitKanbanSwimlane> _lanes = [];
    // The columns drawn, in their order, one per key: the same list for the life of the board (the sortable of the columns
    // reorders it), refilled only when the page hands other columns; and the columns the page last handed.
    private readonly List<BitKanbanColumn> _columns = [];
    private List<BitKanbanColumn> _givenColumns = [];
    // The generation of the sortable of the columns (its @key), and the one a column drag in progress started on: a column
    // set replaced during the drag starts a new generation, which takes the drag's list - and the drag - away.
    private int _columnsList;
    private int? _columnDragOn;
    // The id of each cell's list, kept while the cell is there, wherever its column moves.
    private readonly Dictionary<Cell, string> _listIds = [];
    // The Id (or unique id) the ids in _listIds were made with.
    private string? _listIdsPrefix;
    private int _nextList;
    private BitSortableClassStyles? _columnSortableClasses;
    private BitSortableClassStyles? _sortableClasses;
    private BitSortableClassStyles? _sortableStyles;
    private BitSortableStrings? _sortableStrings;
    // The selection of each cell, as its sortable last published it (the same collection, so a render does not hand
    // the sortable a selection it takes for a new one), and the board's selection as the page was last handed it.
    private readonly Dictionary<Cell, IReadOnlyCollection<TItem>> _selected = [];
    private IReadOnlyCollection<TItem>? _publishedSelection;
    // How many cards of each cell the filter or the search hides: they count towards the cell's column and lane, and
    // stay where they are in Items.
    private readonly Dictionary<Cell, int> _hidden = [];
    private BitSortableClassStyles? _noResultsClasses;
    private BitSortableClassStyles? _noResultsStyles;
    // The text searched for (null for none), and the SearchText parameter last seen, so a page that does not bind it
    // does not clear the search box at its next render.
    private string? _search;
    private string? _lastSearchParameter;
    // With ItemsPerColumn: how many cards each cell draws (its page, grown by Show more and by a drop into it), how many
    // more it has to show, the page size they were counted for, and the card to focus once the next ones are drawn.
    private readonly Dictionary<Cell, int> _pages = [];
    private readonly Dictionary<Cell, int> _more = [];
    private int? _pageSize;
    private (string ListId, int Index)? _focusAfterRender;
    // The templates of the cards' sortables, each made once, whether the cards are drawn behind gates, and the version of
    // what the cards show (see CardTemplate).
    private RenderFragment<TItem>? _labelTemplate;
    private RenderFragment<TItem>? _focusTargetTemplate;
    private RenderFragment<TItem>? _gatedTemplate;
    private bool? _gatesCards;
    private int _cardsVersion;

    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The default values of the parameters of the board, cascaded through a <see cref="BitParams"/>. A value set
    /// on the board itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitKanbanParams.ParamName)]
    public BitKanbanParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the board.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitKanbanClassStyles? Classes { get; set; }

    /// <summary>
    /// Whether each column's header has a button that collapses the column to a narrow strip of its title and count, and
    /// expands it again (see <see cref="BitKanbanColumn.Collapsed"/>); and each swimlane's header one that collapses the
    /// swimlane to its header (see <see cref="BitKanbanSwimlane.Collapsed"/>).
    /// </summary>
    [Parameter] public bool Collapsible { get; set; }

    /// <summary>
    /// What is shown under the cards of every column, such as a button that adds a card to it.
    /// </summary>
    [Parameter] public RenderFragment<BitKanbanColumn>? ColumnFooterTemplate { get; set; }

    /// <summary>
    /// What the header of every column shows, in place of its title and its number of cards.
    /// </summary>
    [Parameter] public RenderFragment<BitKanbanColumn>? ColumnHeaderTemplate { get; set; }

    /// <summary>
    /// The key of the column a card is in, such as its status: the card is shown in the column of <see cref="Columns"/>
    /// with that key, and in none when no column has it.
    /// </summary>
    [Parameter] public Func<TItem, string>? ColumnKey { get; set; }

    /// <summary>
    /// The columns of the board, in their order.
    /// </summary>
    [Parameter] public IEnumerable<BitKanbanColumn>? Columns { get; set; }

    /// <summary>
    /// The callback for when the columns were reordered (see <see cref="ReorderColumns"/>), with the columns in their new
    /// order: bind <see cref="Columns"/> with <c>@bind-Columns</c> to keep it. The board keeps the order itself until it is
    /// handed other columns.
    /// </summary>
    [Parameter] public EventCallback<IEnumerable<BitKanbanColumn>> ColumnsChanged { get; set; }

    /// <summary>
    /// What an empty column shows, in place of <see cref="EmptyText"/>.
    /// </summary>
    [Parameter] public RenderFragment<BitKanbanColumn>? EmptyTemplate { get; set; }

    /// <summary>
    /// What an empty column says. Defaults to BitStrings' NoItemsFound.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// Which cards are shown: a card it returns false for is hidden, and stays where it is in <see cref="Items"/> - a card
    /// moved among the cards shown goes before the one shown after it. The columns' counts and WIP limits still count it.
    /// </summary>
    [Parameter] public Func<TItem, bool>? Filter { get; set; }

    /// <summary>
    /// How the board tells its cards apart, for cards that are not compared by reference (records, or cards made again
    /// from data): a value unique to each card, such as its id.
    /// </summary>
    [Parameter] public Func<TItem, object>? ItemKey { get; set; }

    /// <summary>
    /// What a card is called when screen readers hear it picked up, moved and dropped, and what the default card shows.
    /// Defaults to the card's ToString().
    /// </summary>
    [Parameter] public Func<TItem, string>? ItemLabel { get; set; }

    /// <summary>
    /// The cards of the board. A move changes the list, so it is not a read-only one; bind it with <c>@bind-Items</c>
    /// to hear about the change.
    /// </summary>
    [Parameter] public IList<TItem>? Items { get; set; }

    /// <summary>
    /// The callback for when a move changed <see cref="Items"/>, raised after <see cref="OnMove"/>.
    /// </summary>
    [Parameter] public EventCallback<IList<TItem>> ItemsChanged { get; set; }

    /// <summary>
    /// How many cards a column (with swimlanes, a column in a swimlane) shows at first, for a board too large to draw
    /// whole: a button under them shows as many more each time, and a card dropped past them lands after the last one
    /// shown. The column's count, and its WIP limit, count every card it holds. Unset, every card is shown.
    /// </summary>
    [Parameter] public int? ItemsPerColumn { get; set; }

    /// <summary>
    /// What a card shows. Defaults to its <see cref="ItemLabel"/>.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// Whether cards can be selected - a click, Shift+click for a run, Shift+Space from the keyboard - and dragged
    /// together: a card dragged takes the cards selected in its column with it.
    /// </summary>
    [Parameter] public bool MultiDrag { get; set; }

    /// <summary>
    /// What a column shows when the filter or the search hides every card it holds, in place of <see cref="NoResultsText"/>.
    /// </summary>
    [Parameter] public RenderFragment<BitKanbanColumn>? NoResultsTemplate { get; set; }

    /// <summary>
    /// What a column says when the filter or the search hides every card it holds. Defaults to BitStrings' NoResultsFound.
    /// </summary>
    [Parameter] public string? NoResultsText { get; set; }

    /// <summary>
    /// The callback for when a column was moved to another place among the columns (see <see cref="ReorderColumns"/>).
    /// </summary>
    [Parameter] public EventCallback<BitKanbanColumnMoveEventArgs> OnColumnMove { get; set; }

    /// <summary>
    /// The callback for when a column was collapsed or expanded (see <see cref="Collapsible"/>): the place to save it.
    /// </summary>
    [Parameter] public EventCallback<BitKanbanColumn> OnColumnToggle { get; set; }

    /// <summary>
    /// The callback for when a card was moved, within its column or into another one: the place to change its column,
    /// and to save the move.
    /// </summary>
    [Parameter] public EventCallback<BitKanbanMoveEventArgs<TItem>> OnMove { get; set; }

    /// <summary>
    /// The callback for when a swimlane was collapsed or expanded (see <see cref="Collapsible"/>): the place to save it.
    /// </summary>
    [Parameter] public EventCallback<BitKanbanSwimlane> OnSwimlaneToggle { get; set; }

    /// <summary>
    /// Whether the columns can be reordered: a column is dragged by its header, by the mouse, a finger or a pen, and moved
    /// from the keyboard as a card is (Space on the column, the arrows, Space).
    /// </summary>
    [Parameter] public bool ReorderColumns { get; set; }

    /// <summary>
    /// The text searched for: only the cards whose <see cref="ItemLabel"/> holds it are shown, case ignored. The board's
    /// search box (see <see cref="ShowSearchBox"/>) changes it; bind it with <c>@bind-SearchText</c>, or set it from a
    /// search field of the page's own.
    /// </summary>
    [Parameter] public string? SearchText { get; set; }

    /// <summary>
    /// The callback for when the text searched for changed in the board's search box.
    /// </summary>
    [Parameter] public EventCallback<string?> SearchTextChanged { get; set; }

    /// <summary>
    /// The cards selected (see <see cref="MultiDrag"/>), in every column, to read or set from the page: bind it with
    /// <c>@bind-SelectedItems</c>.
    /// </summary>
    [Parameter] public IReadOnlyCollection<TItem>? SelectedItems { get; set; }

    /// <summary>
    /// The callback for when the selection changed: a click, Shift+Space, or a drag that took the selected cards.
    /// </summary>
    [Parameter] public EventCallback<IReadOnlyCollection<TItem>> SelectedItemsChanged { get; set; }

    /// <summary>
    /// Changes the column of a card moved into another column, with the new column's key - the counterpart of
    /// <see cref="ColumnKey"/>, which the board calls itself before <see cref="OnMove"/>.
    /// </summary>
    [Parameter] public Action<TItem, string>? SetColumnKey { get; set; }

    /// <summary>
    /// Changes the swimlane of a card moved into another swimlane, with the new swimlane's key - the counterpart of
    /// <see cref="SwimlaneKey"/>, which the board calls itself before <see cref="OnMove"/>.
    /// </summary>
    [Parameter] public Action<TItem, string>? SetSwimlaneKey { get; set; }

    /// <summary>
    /// Whether the board has a search box above its columns, which shows only the cards whose label holds what is typed
    /// into it (see <see cref="SearchText"/>).
    /// </summary>
    [Parameter, ResetClassBuilder] public bool ShowSearchBox { get; set; }

    /// <summary>
    /// Whether a column at its <see cref="BitKanbanColumn.WipLimit"/> takes no more cards, rather than taking them and
    /// showing that it is over its limit. With swimlanes the limit counts the column's cards in every swimlane.
    /// </summary>
    [Parameter] public bool StrictWipLimits { get; set; }

    /// <summary>
    /// The board's own words, to translate or reword them.
    /// </summary>
    [Parameter] public BitKanbanStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the board.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitKanbanClassStyles? Styles { get; set; }

    /// <summary>
    /// What the header of every swimlane shows, in place of its title and its number of cards.
    /// </summary>
    [Parameter] public RenderFragment<BitKanbanSwimlane>? SwimlaneHeaderTemplate { get; set; }

    /// <summary>
    /// The key of the swimlane a card is in, such as its team: with <see cref="Swimlanes"/>, the card is shown in the
    /// swimlane with that key, and in none when no swimlane has it.
    /// </summary>
    [Parameter, ResetClassBuilder] public Func<TItem, string>? SwimlaneKey { get; set; }

    /// <summary>
    /// The swimlanes of the board, in their order: rows across every column, a card in the one its
    /// <see cref="SwimlaneKey"/> names. A board given no swimlanes (or no SwimlaneKey) has none.
    /// </summary>
    [Parameter, ResetClassBuilder] public IEnumerable<BitKanbanSwimlane>? Swimlanes { get; set; }



    /// <summary>
    /// Takes what a person changed of the board - its column order, its collapsed columns and swimlanes, and its search
    /// text - as a snapshot to store, and restore later with <see cref="ApplyStateAsync"/>. The cards are not in it.
    /// </summary>
    public BitKanbanState GetState() => new()
    {
        ColumnOrder = _columns.Select(c => c.Key).ToList(),
        CollapsedColumns = _columns.Where(c => c.Collapsed).Select(c => c.Key).ToList(),
        CollapsedSwimlanes = _lanes.Where(l => l.Collapsed).Select(l => l.Key).ToList(),
        SearchText = _search,
    };

    /// <summary>
    /// Restores a snapshot <see cref="GetState"/> took: the columns it names take its order, the others keep theirs after
    /// them; the columns and swimlanes it names collapsed are, and the others are expanded; its search text is searched for.
    /// Keys the board no longer has are skipped. Restoring is silent - <see cref="ColumnsChanged"/>,
    /// <see cref="OnColumnToggle"/>, <see cref="OnSwimlaneToggle"/> and <see cref="SearchTextChanged"/> report what a
    /// person changes, and echoing a restore through them would hand a page that saves its state the state it just
    /// supplied. The board keeps the restored order until the page hands it other columns.
    /// </summary>
    // A page may restore from anywhere (a timer, a hub's handler, work it ran on the thread pool), so the
    // columns and lanes change and render on the renderer's dispatcher; called from it, it runs inline.
    public Task ApplyStateAsync(BitKanbanState state) => InvokeAsync(() => ApplyState(state));

    private void ApplyState(BitKanbanState state)
    {
        if (state is null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(), $"{nameof(ApplyStateAsync)} was given no state; the board is left as it is.");
            return;
        }

        var order = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var key in state.ColumnOrder ?? [])
        {
            if (key is not null) order.TryAdd(key, order.Count);
        }
        var reordered = _columns.Select((c, i) => (c, i)).OrderBy(x => order.TryGetValue(x.c.Key, out var at) ? at : int.MaxValue).ThenBy(x => x.i).Select(x => x.c).ToList();
        if (reordered.SequenceEqual(_columns) is false)
        {
            // As a column set handed during a column drag does, a restored order ends that drag with its list.
            if (_columnDragOn is not null)
            {
                _columnsList++;
                _columnDragOn = null;
            }
            _columns.Clear();
            _columns.AddRange(reordered);
        }

        var collapsedColumns = new HashSet<string>(state.CollapsedColumns ?? [], StringComparer.Ordinal);
        foreach (var column in _columns) column.Collapsed = collapsedColumns.Contains(column.Key);
        var collapsedLanes = new HashSet<string>(state.CollapsedSwimlanes ?? [], StringComparer.Ordinal);
        foreach (var lane in _lanes) lane.Collapsed = collapsedLanes.Contains(lane.Key);

        _search = NormalizeSearch(state.SearchText);
        Distribute();
        SyncSelection();
        StateHasChanged();
    }



    protected override string RootElementClass => "bit-kbn";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        // With a search box the board's rows go in a body of their own under it, which takes the lanes' layout.
        parts.Add(HasLanes && ShowSearchBox is false, "bit-kbn-swl");
        parts.Add(ShowSearchBox, "bit-kbn-sbx");

        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    // The board renders where an event changes what it shows (StateHasChanged) rather than after each of its sortables'
    // events, most of which - a card picked, a drag that moved nothing - change nothing of it.
    private protected override bool RendersAfterEvents => false;

    protected override void OnParametersSet()
    {
        // Before anything below reads the parameters a BitParams may fill in.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();

        _cardsVersion++;

        _sortableClasses = new() { Item = $"bit-kbn-itm {Classes?.Item}", Empty = $"bit-kbn-emp {Classes?.Empty}" };
        _sortableStyles = Styles is null ? null : new() { Item = Styles.Item, Empty = Styles.Empty };
        _noResultsClasses = new() { Item = _sortableClasses.Item, Empty = $"bit-kbn-nor {Classes?.NoResults}" };
        _noResultsStyles = Styles is null ? null : new() { Item = Styles.Item, Empty = Styles.NoResults };
        _columnSortableClasses = new() { Item = "bit-kbn-cwr" };
        if (SearchText != _lastSearchParameter)
        {
            _lastSearchParameter = SearchText;
            _search = NormalizeSearch(SearchText);
        }
        if (PageSize != _pageSize)
        {
            _pageSize = PageSize;
            _pages.Clear();
        }
        Distribute();
        SyncSelection();
        _sortableStrings = SortableStrings();
    }



    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The first of the cards Show more drew takes the focus, so it is not left on a button that may be gone.
        if (_focusAfterRender is not { } focus) return;
        _focusAfterRender = null;
        // A read-only board's cards are no tab stops of their sortable, so the focus goes to the focus target each holds.
        var card = FormattableString.Invariant($":scope > [data-bit-srt-item]:nth-child({focus.Index + 1})");
        await _js.BitUtilsFocusFirstElement(focus.ListId, HasFocusTargets ? $"{card} > .bit-kbn-fcs" : card);
    }



    // Whether the board is cut into swimlanes: it is given them, and the key that puts a card in one.
    private bool HasLanes => SwimlaneKey is not null && Swimlanes is not null;

    // The keys of the lanes the cells are in: the board's swimlanes, or the one implicit lane of a board without them.
    private IEnumerable<string> LaneKeys => HasLanes ? _lanes.Select(l => l.Key) : [""];

    // A read-only list (an array) can be shown, but no card of it moved.
    private bool IsReadOnly => Items is null || Items.IsReadOnly;

    // The sortables of a disabled or read-only board make their cards no focus targets (see BitKanban.razor).
    private bool CardsAreNoTabStops => Disabled || IsReadOnly;

    // What draws the cards. Cards the app's template puts components in are each drawn behind a gate: again only when
    // it is another card or what it shows may have changed (the page gave the board its parameters again, a drop
    // changed the card), not with each render of the board or step of a drag. The gate is a component per card, which costs
    // more than it saves on a card of elements and text, so such a card is drawn in its list. Decided once for every
    // list, by the first card shown: a gate added or taken away later would make the components of every card anew.
    private RenderFragment<TItem> CardTemplate
    {
        get
        {
            if (ItemTemplate is not null)
            {
                if (_gatesCards is null && _lists.Values.FirstOrDefault(l => l.Count > 0) is { } cards)
                {
                    _gatesCards = BitRenderFragments.RendersComponent(ItemTemplate(cards[0]));
                }

                if (_gatesCards is true) return _gatedTemplate ??= item => BitItemGate.Render(new BitItemState<TItem>(item, _cardsVersion), card => CardFragment(card.Item));
            }

            if (HasFocusTargets) return _focusTargetTemplate ??= CardFragment;

            return ItemTemplate ?? (_labelTemplate ??= item => builder => builder.AddContent(0, LabelOf(item)));
        }
    }

    // A disabled sortable makes none of its cards focusable, so on a read-only board with ItemsPerColumn each card's
    // content sits in a target the focus can be moved to (out of the tab order, and no handle of a drag) when Show more
    // draws it.
    private bool HasFocusTargets => IsReadOnly && PageSize is not null;

    private RenderFragment CardFragment(TItem item)
    {
        var content = ItemTemplate?.Invoke(item) ?? (builder => builder.AddContent(0, LabelOf(item)));
        if (HasFocusTargets is false) return content;

        return builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "class", "bit-kbn-fcs");
            builder.AddAttribute(2, "tabindex", "-1");
            builder.AddContent(3, content);
            builder.CloseElement();
        };
    }

    private string LabelOf(TItem item) => ItemLabel?.Invoke(item) ?? item?.ToString() ?? "";

    private static string TitleOf(BitKanbanColumn column) => column.Title ?? column.Key;

    private static string TitleOf(BitKanbanSwimlane lane) => lane.Title ?? lane.Key;

    private BitKanbanStrings Words => Strings ?? BitKanbanStrings.Default;

    private static string? NormalizeSearch(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    // Whether a card is shown: the filter lets it through, and its label holds the text searched for, case ignored.
    private bool Shows(TItem item)
    {
        if (Filter is not null && Filter(item) is false) return false;
        if (_search is null) return true;
        return System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(LabelOf(item), _search,
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
    }

    private int HiddenIn(Cell cell) => _hidden.TryGetValue(cell, out var n) ? n : 0;

    // How many cards a cell draws at most (null for all), and how many it draws now.
    private int? PageSize => ItemsPerColumn is int n ? Math.Max(1, n) : null;

    private int PageOf(Cell cell) => _pages.TryGetValue(cell, out var page) ? page : PageSize ?? int.MaxValue;

    private int DrawnIn(Cell cell) => _lists.TryGetValue(cell, out var l) ? l.Count : 0;

    // The cards of a cell not drawn yet (ItemsPerColumn), which the filter and the search show.
    private int MoreIn(Cell cell) => _more.TryGetValue(cell, out var n) ? n : 0;

    // The cards of a cell the filter and the search show, drawn or not yet.
    private int ShownIn(Cell cell) => DrawnIn(cell) + MoreIn(cell);

    private string ShowMoreText(Cell cell)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture, Words.ShowMore, Math.Min(PageSize ?? 0, MoreIn(cell)));

    private string ShowMoreLabel(Cell cell, string label)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture, Words.ShowMoreLabel, Math.Min(PageSize ?? 0, MoreIn(cell)), label);

    // The cards of a column in every lane shown, as the cells' lists hold them now; and the cards it holds, hidden ones
    // included, which its WIP limit counts.
    private int CountOf(BitKanbanColumn column) => LaneKeys.Sum(lane => ShownIn(new(lane, column.Key)));

    private int TotalOf(BitKanbanColumn column) => LaneKeys.Sum(lane => ShownIn(new(lane, column.Key)) + HiddenIn(new(lane, column.Key)));

    // The cards of a lane in every column, shown and held.
    private int CountOf(BitKanbanSwimlane lane) => _columns.Sum(c => ShownIn(new(lane.Key, c.Key)));

    private int TotalOf(BitKanbanSwimlane lane) => _columns.Sum(c => ShownIn(new(lane.Key, c.Key)) + HiddenIn(new(lane.Key, c.Key)));

    // Whether a column holds more cards than its WIP limit.
    private static bool IsOver(BitKanbanColumn column, int count) => column.WipLimit is int limit && count > limit;

    // The count of a column: the cards it holds (with its limit), or, while some are hidden, how many of them are shown.
    private string CountText(BitKanbanColumn column) => CountText(CountOf(column), TotalOf(column), column.WipLimit);

    private string CountText(BitKanbanSwimlane lane) => CountText(CountOf(lane), TotalOf(lane), null);

    private string CountText(int shown, int total, int? limit)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        if (shown < total) return string.Format(culture, Words.FilteredCount, shown, total);
        return limit is int l ? string.Format(culture, Words.CountWithLimit, total, l) : total.ToString(culture);
    }

    // What a column is called for screen readers: its title, and that it is over its limit when it is.
    private string LabelOfColumn(BitKanbanColumn column, int count) => IsOver(column, count)
        ? $"{TitleOf(column)}. {OverLimitText(column)}"
        : TitleOf(column);

    // What the cards of a column in a lane are called: the column's title, and the lane's when there are lanes.
    private string LabelOfCell(BitKanbanColumn column, BitKanbanSwimlane? lane) => lane is null
        ? TitleOf(column)
        : string.Format(System.Globalization.CultureInfo.CurrentCulture, Words.Cell, TitleOf(column), TitleOf(lane));

    private string OverLimitText(BitKanbanColumn column)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture, Words.OverLimit, TitleOf(column), column.WipLimit);

    // What the cells' sortables say: their own words, a drop into a column over its WIP limit followed by that. The column
    // the drop went into is found by the id of its list, since two columns may share a title; its count is the list's
    // after the drop, with the column's cards in the other lanes.
    private BitSortableStrings? SortableStrings()
    {
        if (_columns.All(c => c.WipLimit is null)) return null;

        var dropped = BitSortableStrings.Default.Dropped;
        return new BitSortableStrings
        {
            Dropped = a =>
            {
                var text = dropped(a);
                var cell = a.ListId is null ? null : CellOfList(a.ListId);
                var column = cell is null ? null : _columns.FirstOrDefault(c => c.Key == cell.Value.Column);
                if (column is null) return text;
                var others = HiddenIn(cell!.Value) + MoreIn(cell.Value) + LaneKeys.Where(l => l != cell.Value.Lane).Sum(l => ShownIn(new(l, column.Key)) + HiddenIn(new(l, column.Key)));
                return IsOver(column, a.Count + others) ? $"{text} {OverLimitText(column)}" : text;
            }
        };
    }

    // The most cards a cell's sortable takes under a strict WIP limit on a board without swimlanes: the limit, less the
    // cards of the column the filter or the search hides.
    private int? MaxItemsOf(Cell cell, BitKanbanColumn column)
        => StrictWipLimits && HasLanes is false && column.WipLimit is int limit ? Math.Max(0, limit - HiddenIn(cell) - MoreIn(cell)) : null;

    // With swimlanes, a strict WIP limit counts the column's cards in every lane, which no one cell's MaxItems can: a card
    // from another column is taken while the column, as Items has it, still has room for every card the drag takes. A card
    // moved within its column, between its lanes, changes no count.
    private bool CanDropInto(BitKanbanColumn column, BitSortableEventArgs<TItem> e)
    {
        if (column.WipLimit is not int limit) return true;
        if (CellOfList(e.FromId) is Cell from && from.Column == column.Key) return true;

        var held = LaneKeys.Sum(l => (_given.TryGetValue(new(l, column.Key), out var g) ? g.Count : 0) + HiddenIn(new(l, column.Key)) + MoreIn(new(l, column.Key)));
        return held + Math.Max(1, e.Items.Count) <= limit;
    }

    // The selection each cell's sortable is handed: the board's - as the page set it, else the cells' own put together -
    // cut to the cards of the cell. A cell keeps the collection its sortable published until the page sets another or a
    // selected card changes cell, so its sortable is handed a new one only when it should change.
    private void SyncSelection()
    {
        if (MultiDrag is false)
        {
            _selected.Clear();
            _publishedSelection = null;
            return;
        }

        var identity = new SameKey(ItemKey);
        var fromPage = SelectedItems is not null && ReferenceEquals(SelectedItems, _publishedSelection) is false;
        // The board's whole selection, the cards the filter or the search hides included, so a selected card hidden and
        // shown again is still selected.
        var wanted = new HashSet<TItem>(fromPage ? SelectedItems! : _publishedSelection ?? _selected.Values.SelectMany(s => s), identity);
        if (fromPage) _publishedSelection = SelectedItems;

        foreach (var key in _selected.Keys.Where(k => _lists.ContainsKey(k) is false).ToList()) _selected.Remove(key);
        foreach (var (key, list) in _lists)
        {
            var want = list.Where(wanted.Contains).ToArray();
            if (fromPage || _selected.TryGetValue(key, out var had) is false || new HashSet<TItem>(had, identity).SetEquals(want) is false)
            {
                _selected[key] = want;
            }
        }
    }

    // A cell's sortable changed its selection: the board's is the selections of every cell, in the order of Items.
    private async Task HandleSelectionAsync(Cell cell, IReadOnlyCollection<TItem> selection)
    {
        _selected[cell] = selection;
        var identity = new SameKey(ItemKey);
        var all = new HashSet<TItem>(_selected.Values.SelectMany(s => s), identity);
        // A selected card no cell draws - hidden by the filter or the search, or past its cell's page - stays selected; a
        // drawn one is its cell's to deselect.
        var drawn = new HashSet<TItem>(_lists.Values.SelectMany(l => l), identity);
        foreach (var card in _publishedSelection ?? []) { if (drawn.Contains(card) is false) all.Add(card); }
        IReadOnlyCollection<TItem> ordered = Items?.Where(all.Contains).ToArray() ?? [];
        _publishedSelection = ordered;
        await SelectedItemsChanged.InvokeAsync(ordered);
    }

    private static int IndexIn(IList<TItem> list, TItem item)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (SameCard.Instance.Equals(list[i], item)) return i;
        }
        return -1;
    }

    // The id of the list of a cell's cards: unique on the page whatever the keys are, and the cell's for as long as it is
    // on the board, so a reorder of the columns leaves each sortable its id.
    private string ListId(Cell cell)
    {
        // The board was given another Id since the ids were made: every list keeps its number under the new one, so each
        // cell keeps its list, and no list goes on carrying an id the board no longer has.
        if (_listIdsPrefix != _Id)
        {
            if (_listIdsPrefix is { } oldPrefix)
            {
                foreach (var key in _listIds.Keys.ToList()) _listIds[key] = _Id + _listIds[key][oldPrefix.Length..];
            }

            _listIdsPrefix = _Id;
        }

        if (_listIds.TryGetValue(cell, out var id) is false) _listIds[cell] = id = $"{_Id}-c{_nextList++}";
        return id;
    }

    // The id of the sortable of the columns themselves.
    private string ColumnsListId => $"{_Id}-cols";

    // What a column is dragged by: its header, or with Collapsible the header's content alone, so the collapse button keeps
    // its own press, Space and Enter rather than picking the column up.
    private string ColumnHandle => Collapsible ? ".bit-kbn-hdc" : ".bit-kbn-hdr";

    private string ToggleLabel(BitKanbanColumn column)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture, column.Collapsed ? Words.ExpandColumn : Words.CollapseColumn, TitleOf(column));

    private string ToggleLabel(BitKanbanSwimlane lane)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture, lane.Collapsed ? Words.ExpandSwimlane : Words.CollapseSwimlane, TitleOf(lane));

    // Puts every card in the list of its cell. A cell whose cards from Items are the same instances as last time keeps its
    // list untouched, so a render in the middle of a drag leaves the sortable the order it has; reconcile (after a move)
    // brings every list back to what Items says. The columns are refilled only when the page hands other columns (or the
    // same ones in another order), so the order a reorder left stays until then.
    private void Distribute(bool reconcile = false)
    {
        var columns = new List<BitKanbanColumn>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in Columns ?? [])
        {
            if (column is not null && keys.Add(column.Key)) columns.Add(column);
        }
        if (columns.SequenceEqual(_givenColumns) is false)
        {
            // A column drag in progress would put the column it moved back into the new set when it is cancelled, a removed
            // one included: its list is replaced instead, whose disposal ends the drag where it is, unreported.
            if (_columnDragOn is not null)
            {
                _columnsList++;
                _columnDragOn = null;
            }
            _givenColumns = columns;
            _columns.Clear();
            _columns.AddRange(columns);
        }

        _lanes.Clear();
        if (HasLanes)
        {
            var laneKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var lane in Swimlanes!)
            {
                if (lane is not null && laneKeys.Add(lane.Key)) _lanes.Add(lane);
            }
        }

        var cards = new Dictionary<Cell, List<TItem>>();
        foreach (var lane in LaneKeys)
        {
            foreach (var column in columns) cards[new(lane, column.Key)] = [];
        }
        foreach (var cell in cards.Keys) ListId(cell);
        foreach (var cell in _listIds.Keys.Where(c => cards.ContainsKey(c) is false).ToList()) _listIds.Remove(cell);

        if (Items is not null && ColumnKey is not null)
        {
            foreach (var item in Items)
            {
                var lane = HasLanes ? SwimlaneKey!(item) ?? "" : "";
                if (cards.TryGetValue(new(lane, ColumnKey(item) ?? ""), out var list)) list.Add(item);
            }
        }

        _hidden.Clear();
        _more.Clear();
        foreach (var cell in _pages.Keys.Where(c => cards.ContainsKey(c) is false).ToList()) _pages.Remove(cell);
        foreach (var (cell, list) in cards)
        {
            var hidden = list.RemoveAll(c => Shows(c) is false);
            if (hidden > 0) _hidden[cell] = hidden;

            // Past its page, a cell draws none of its cards yet; they keep their places in Items.
            var page = PageOf(cell);
            if (list.Count <= page) continue;
            _more[cell] = list.Count - page;
            list.RemoveRange(page, list.Count - page);
        }

        foreach (var cell in _lists.Keys.Where(c => cards.ContainsKey(c) is false).ToList())
        {
            _lists.Remove(cell);
            _given.Remove(cell);
        }
        foreach (var (cell, want) in cards)
        {
            if (_lists.TryGetValue(cell, out var list) is false) _lists[cell] = list = [];
            var changed = _given.TryGetValue(cell, out var given) is false || given.SequenceEqual(want, SameCard.Instance) is false;
            _given[cell] = want;
            // Compared by instance: a card loaded again (an equal record, the same id) replaces the one the list holds.
            if ((changed || reconcile) is false || list.SequenceEqual(want, SameCard.Instance)) continue;
            list.Clear();
            list.AddRange(want);
        }
    }

    // The same card: the same instance for a reference type, an equal value for a value type.
    private sealed class SameCard : IEqualityComparer<TItem>
    {
        public static readonly SameCard Instance = new();

        public bool Equals(TItem? x, TItem? y)
            => typeof(TItem).IsValueType ? EqualityComparer<TItem>.Default.Equals(x, y) : ReferenceEquals(x, y);

        public int GetHashCode(TItem obj)
            => typeof(TItem).IsValueType ? EqualityComparer<TItem>.Default.GetHashCode(obj!) : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }

    // The same card as the board's selection tells cards apart: by ItemKey when there is one, so a card made again
    // matches the one selected before, else as SameCard does.
    private sealed class SameKey(Func<TItem, object>? key) : IEqualityComparer<TItem>
    {
        public bool Equals(TItem? x, TItem? y)
        {
            if (key is null) return SameCard.Instance.Equals(x, y);
            if (x is null || y is null) return x is null && y is null;
            return object.Equals(key(x), key(y));
        }

        public int GetHashCode(TItem obj)
        {
            if (obj is null) return 0;
            return key is null ? SameCard.Instance.GetHashCode(obj) : key(obj)?.GetHashCode() ?? 0;
        }
    }

    // A drag ended on the list of a cell (the one it started in): a move puts the cards it took - one, or a selection -
    // among the cards of their new cell in Items, together and in their new order: before the first card of the cell
    // after them, else after the last one before them. Then their column, and their lane, are changed.
    private async Task HandleEndAsync(Cell from, BitSortableEventArgs<TItem> e)
    {
        // A canceled drag puts its card back into its list even when a render meanwhile refilled that list without it
        // (a search or a filter that hides it now): the lists are brought back to Items and what is shown of it.
        if (e.Canceled)
        {
            Distribute(reconcile: true);
            StateHasChanged();
            return;
        }

        if (e.IsClone || Items is null || IsReadOnly) return;

        if (CellOfList(e.ToId) is not Cell to || (to == from && e.OldIndex == e.NewIndex && e.Items.Count <= 1)) return;

        var target = _lists[to];
        var item = e.Item;
        var taken = new HashSet<TItem>(e.Items.Count > 0 ? e.Items : [item], SameCard.Instance);
        var block = target.Where(taken.Contains).ToList();
        var at = IndexIn(target, item);
        if (block.Count == 0 || at < 0) return;

        var first = IndexIn(target, block[0]);
        var old = block.Select(c => IndexIn(Items, c)).Where(i => i >= 0).DefaultIfEmpty(Items.Count).Min();
        foreach (var card in block)
        {
            var i = IndexIn(Items, card);
            if (i >= 0) Items.RemoveAt(i);
        }

        var next = target.Skip(first).Where(c => taken.Contains(c) is false).Select(c => IndexIn(Items, c)).FirstOrDefault(-1);
        var previous = -1;
        for (int i = first - 1; next < 0 && i >= 0; i--)
        {
            if (taken.Contains(target[i])) continue;
            previous = IndexIn(Items, target[i]);
            break;
        }
        var index = next >= 0 ? next : previous >= 0 ? previous + 1 : old;
        if (index < 0 || index > Items.Count) index = Items.Count;
        for (int i = 0; i < block.Count; i++) Items.Insert(index + i, block[i]);

        // The cards the cell draws with the drop in it, taken now: a render of the page while the callbacks run refills the
        // list from Items and the page the cell had, which would leave the dropped cards out of it again.
        var landed = target.Count;

        // The card's column and lane are changed (SetColumnKey and SetSwimlaneKey, then OnMove) before the page hears that
        // Items changed, since a page that renders again from it puts every card in the cell its keys name.
        // The board is brought back to Items whatever a callback throws, so no card is left in two cells.
        try
        {
            if (to.Column != from.Column && SetColumnKey is not null)
            {
                foreach (var card in block) SetColumnKey(card, to.Column);
            }
            if (HasLanes && to.Lane != from.Lane && SetSwimlaneKey is not null)
            {
                foreach (var card in block) SetSwimlaneKey(card, to.Lane);
            }
            await OnMove.InvokeAsync(new()
            {
                Item = item,
                Items = block,
                FromColumn = from.Column,
                ToColumn = to.Column,
                FromSwimlane = HasLanes ? from.Lane : null,
                ToSwimlane = HasLanes ? to.Lane : null,
                OldIndex = e.OldIndex,
                NewIndex = at,
                Input = e.Input,
            });
            await ItemsChanged.InvokeAsync(Items);
        }
        finally
        {
            // A cell a card was dropped into draws it, wherever in the cell it landed.
            if (PageSize is not null) _pages[to] = Math.Max(PageOf(to), landed);
            // The keys the drop changed may be shown on the cards.
            _cardsVersion++;
            Distribute(reconcile: true);
            StateHasChanged();
        }
    }

    private Cell? CellOfList(string listId)
    {
        foreach (var (cell, id) in _listIds)
        {
            if (id == listId) return cell;
        }
        return null;
    }

    // A drag of the columns started, on the sortable of this generation.
    private void HandleColumnStart(BitSortableEventArgs<BitKanbanColumn> e) => _columnDragOn = _columnsList;

    // A drag of the columns ended: the sortable reordered the board's columns, which the page hears of. A drag whose list
    // a new column set took away (Distribute) is over, and moved nothing of the columns there are now.
    private async Task HandleColumnEndAsync(BitSortableEventArgs<BitKanbanColumn> e)
    {
        var startedOn = _columnDragOn;
        _columnDragOn = null;
        // The order the drag left the columns in, or put back, is that of every swimlane's cells as well.
        StateHasChanged();
        if (startedOn != _columnsList || e.Canceled || e.OldIndex == e.NewIndex) return;

        // The columns the page last handed stay what they were: a page that does not bind them hands the same ones again,
        // which leaves the board its order, and one that does hands this order, which the board takes as it is.
        await OnColumnMove.InvokeAsync(new() { Column = e.Item, OldIndex = e.OldIndex, NewIndex = e.NewIndex, Input = e.Input });
        await ColumnsChanged.InvokeAsync(_columns.ToArray());
    }

    // The collapse button of a column: the column is collapsed or expanded, which the page hears of.
    private async Task ToggleAsync(BitKanbanColumn column)
    {
        if (Disabled) return;
        column.Collapsed = column.Collapsed is false;
        StateHasChanged();
        await OnColumnToggle.InvokeAsync(column);
    }

    // A cell's Show more button: the cell draws as many more cards as its page has.
    private void ShowMore(Cell cell)
    {
        if (Disabled || PageSize is not int size || MoreIn(cell) == 0) return;

        var drawn = DrawnIn(cell);
        _pages[cell] = PageOf(cell) + size;
        Distribute();
        SyncSelection();
        _focusAfterRender = (ListId(cell), drawn);
        StateHasChanged();
    }

    // The board's search box: what is typed is searched for at once, and the page hears of it.
    private async Task HandleSearchAsync(string? text)
    {
        var search = NormalizeSearch(text);
        if (search == _search) return;
        _search = search;
        Distribute();
        SyncSelection();
        StateHasChanged();
        await SearchTextChanged.InvokeAsync(_search);
    }

    // The collapse button of a swimlane: the swimlane is collapsed or expanded, which the page hears of.
    private async Task ToggleAsync(BitKanbanSwimlane lane)
    {
        if (Disabled) return;
        lane.Collapsed = lane.Collapsed is false;
        StateHasChanged();
        await OnSwimlaneToggle.InvokeAsync(lane);
    }
}
