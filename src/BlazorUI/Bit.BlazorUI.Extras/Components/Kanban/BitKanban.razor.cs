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
    // The cards of each column, by its key, as the column's sortable holds them: the same list for as long as the column
    // is there, refilled only when the cards it should hold change.
    private readonly Dictionary<string, List<TItem>> _lists = new(StringComparer.Ordinal);
    // The cards each column was last given from Items, apart from its list: a sortable reorders its list live during a
    // drag, so a render meanwhile refills a list only when what the page hands the board has changed.
    private readonly Dictionary<string, List<TItem>> _given = new(StringComparer.Ordinal);
    // The columns drawn, in their order, one per key: the same list for the life of the board (the sortable of the columns
    // reorders it), refilled only when the page hands other columns; and the columns the page last handed.
    private readonly List<BitKanbanColumn> _columns = [];
    private List<BitKanbanColumn> _givenColumns = [];
    // The generation of the sortable of the columns (its @key), and the one a column drag in progress started on: a column
    // set replaced during the drag starts a new generation, which takes the drag's list - and the drag - away.
    private int _columnsList;
    private int? _columnDragOn;
    // The id of each column's list, by its key, kept while the column is there, wherever it moves.
    private readonly Dictionary<string, string> _listIds = new(StringComparer.Ordinal);
    private int _nextList;
    private BitSortableClassStyles? _columnSortableClasses;
    private BitSortableClassStyles? _sortableClasses;
    private BitSortableClassStyles? _sortableStyles;
    private BitSortableStrings? _sortableStrings;
    // The selection of each column, as its sortable last published it (the same collection, so a render does not hand
    // the sortable a selection it takes for a new one), and the board's selection as the page was last handed it.
    private readonly Dictionary<string, IReadOnlyCollection<TItem>> _selected = new(StringComparer.Ordinal);
    private IReadOnlyCollection<TItem>? _publishedSelection;



    /// <summary>
    /// Custom CSS classes for different parts of the board.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitKanbanClassStyles? Classes { get; set; }

    /// <summary>
    /// Whether each column's header has a button that collapses the column to a narrow strip of its title and count, and
    /// expands it again (see <see cref="BitKanbanColumn.Collapsed"/>).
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
    /// What a card shows. Defaults to its <see cref="ItemLabel"/>.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// Whether cards can be selected - a click, Shift+click for a run, Shift+Space from the keyboard - and dragged
    /// together: a card dragged takes the cards selected in its column with it.
    /// </summary>
    [Parameter] public bool MultiDrag { get; set; }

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
    /// Whether the columns can be reordered: a column is dragged by its header, by the mouse, a finger or a pen, and moved
    /// from the keyboard as a card is (Space on the column, the arrows, Space).
    /// </summary>
    [Parameter] public bool ReorderColumns { get; set; }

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
    /// Whether a column at its <see cref="BitKanbanColumn.WipLimit"/> takes no more cards, rather than taking them and
    /// showing that it is over its limit.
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



    protected override string RootElementClass => "bit-kbn";

    protected override void RegisterCssClasses()
    {
        ClassBuilder.Register(() => Classes?.Root);
    }

    protected override void RegisterCssStyles()
    {
        StyleBuilder.Register(() => Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        _sortableClasses = new() { Item = $"bit-kbn-itm {Classes?.Item}", Empty = $"bit-kbn-emp {Classes?.Empty}" };
        _sortableStyles = Styles is null ? null : new() { Item = Styles.Item, Empty = Styles.Empty };
        _columnSortableClasses = new() { Item = "bit-kbn-cwr" };
        Distribute();
        SyncSelection();
        _sortableStrings = SortableStrings();
    }



    // A read-only list (an array) can be shown, but no card of it moved.
    private bool IsReadOnly => Items is null || Items.IsReadOnly;

    private RenderFragment<TItem> EffectiveItemTemplate => ItemTemplate ?? (item => builder => builder.AddContent(0, LabelOf(item)));

    private string LabelOf(TItem item) => ItemLabel?.Invoke(item) ?? item?.ToString() ?? "";

    private static string TitleOf(BitKanbanColumn column) => column.Title ?? column.Key;

    private BitKanbanStrings Words => Strings ?? BitKanbanStrings.Default;

    // Whether a column holds more cards than its WIP limit.
    private static bool IsOver(BitKanbanColumn column, int count) => column.WipLimit is int limit && count > limit;

    private string CountOf(BitKanbanColumn column, int count) => column.WipLimit is int limit
        ? string.Format(System.Globalization.CultureInfo.CurrentCulture, Words.CountWithLimit, count, limit)
        : count.ToString(System.Globalization.CultureInfo.CurrentCulture);

    // What a column is called for screen readers: its title, and that it is over its limit when it is.
    private string LabelOfColumn(BitKanbanColumn column, int count) => IsOver(column, count)
        ? $"{TitleOf(column)}. {OverLimitText(column)}"
        : TitleOf(column);

    private string OverLimitText(BitKanbanColumn column)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture, Words.OverLimit, TitleOf(column), column.WipLimit);

    // What the columns' sortables say: their own words, a drop into a column over its WIP limit followed by that. The
    // column the drop went into is found by the id of its list, since two columns may share a title.
    private BitSortableStrings? SortableStrings()
    {
        if (_columns.All(c => c.WipLimit is null)) return null;

        var dropped = BitSortableStrings.Default.Dropped;
        return new BitSortableStrings
        {
            Dropped = a =>
            {
                var text = dropped(a);
                var key = a.ListId is null ? null : ColumnOfList(a.ListId);
                var column = key is null ? null : _columns.FirstOrDefault(c => c.Key == key);
                return column is not null && IsOver(column, a.Count) ? $"{text} {OverLimitText(column)}" : text;
            }
        };
    }

    // The selection each column's sortable is handed: the board's - as the page set it, else the columns' own put
    // together - cut to the cards of the column. A column keeps the collection its sortable published until the page
    // sets another or a selected card changes column, so its sortable is handed a new one only when it should change.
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
        var wanted = new HashSet<TItem>(fromPage ? SelectedItems! : _selected.Values.SelectMany(s => s), identity);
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

    // A column's sortable changed its selection: the board's is the selections of every column, in the order of Items.
    private async Task HandleSelectionAsync(string column, IReadOnlyCollection<TItem> selection)
    {
        _selected[column] = selection;
        var all = new HashSet<TItem>(_selected.Values.SelectMany(s => s), new SameKey(ItemKey));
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

    // The id of the list of a column's cards: unique on the page whatever the column's key is, and the column's for as long
    // as it is on the board, so a reorder of the columns leaves each sortable its id.
    private string ListId(string key)
    {
        if (_listIds.TryGetValue(key, out var id) is false) _listIds[key] = id = $"{_Id}-c{_nextList++}";
        return id;
    }

    // The id of the sortable of the columns themselves.
    private string ColumnsListId => $"{_Id}-cols";

    // What a column is dragged by: its header, or with Collapsible the header's content alone, so the collapse button keeps
    // its own press, Space and Enter rather than picking the column up.
    private string ColumnHandle => Collapsible ? ".bit-kbn-hdc" : ".bit-kbn-hdr";

    private string ToggleLabel(BitKanbanColumn column)
        => string.Format(System.Globalization.CultureInfo.CurrentCulture, column.Collapsed ? Words.ExpandColumn : Words.CollapseColumn, TitleOf(column));

    // Puts every card in the list of its column. A column whose cards from Items are the same instances as last time keeps
    // its list untouched, so a render in the middle of a drag leaves the sortable the order it has; reconcile (after a
    // move) brings every list back to what Items says. The columns are refilled only when the page hands other columns
    // (or the same ones in another order), so the order a reorder left stays until then.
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
        foreach (var column in columns) ListId(column.Key);
        foreach (var key in _listIds.Keys.Where(k => keys.Contains(k) is false).ToList()) _listIds.Remove(key);

        var cards = columns.ToDictionary(c => c.Key, _ => new List<TItem>(), StringComparer.Ordinal);
        if (Items is not null && ColumnKey is not null)
        {
            foreach (var item in Items)
            {
                if (cards.TryGetValue(ColumnKey(item) ?? "", out var list)) list.Add(item);
            }
        }

        foreach (var key in _lists.Keys.Where(k => keys.Contains(k) is false).ToList())
        {
            _lists.Remove(key);
            _given.Remove(key);
        }
        foreach (var (key, want) in cards)
        {
            if (_lists.TryGetValue(key, out var list) is false) _lists[key] = list = [];
            var changed = _given.TryGetValue(key, out var given) is false || given.SequenceEqual(want, SameCard.Instance) is false;
            _given[key] = want;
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

    // A drag ended on the list of a column (the one it started in): a move puts the cards it took - one, or a selection -
    // among the cards of their new column in Items, together and in their new order: before the first card of the column
    // after them, else after the last one before them. Then their column is changed.
    private async Task HandleEndAsync(string from, BitSortableEventArgs<TItem> e)
    {
        if (e.Canceled || e.IsClone || Items is null || IsReadOnly) return;

        var to = ColumnOfList(e.ToId);
        if (to is null || (to == from && e.OldIndex == e.NewIndex && e.Items.Count <= 1)) return;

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
        var previous = target.Take(first).Where(c => taken.Contains(c) is false).Select(c => IndexIn(Items, c)).LastOrDefault(-1);
        var index = next >= 0 ? next : previous >= 0 ? previous + 1 : old;
        if (index < 0 || index > Items.Count) index = Items.Count;
        for (int i = 0; i < block.Count; i++) Items.Insert(index + i, block[i]);

        // The card's column is changed (SetColumnKey, then OnMove) before the page hears that Items changed, since a page
        // that renders again from it puts every card in the column its key names.
        // The board is brought back to Items whatever a callback throws, so no card is left in two columns.
        try
        {
            if (to != from && SetColumnKey is not null)
            {
                foreach (var card in block) SetColumnKey(card, to);
            }
            await OnMove.InvokeAsync(new()
            {
                Item = item,
                Items = block,
                FromColumn = from,
                ToColumn = to,
                OldIndex = e.OldIndex,
                NewIndex = at,
                Input = e.Input,
            });
            await ItemsChanged.InvokeAsync(Items);
        }
        finally
        {
            Distribute(reconcile: true);
            StateHasChanged();
        }
    }

    private string? ColumnOfList(string listId)
    {
        foreach (var (key, id) in _listIds)
        {
            if (id == listId) return key;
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
        await OnColumnToggle.InvokeAsync(column);
    }
}
