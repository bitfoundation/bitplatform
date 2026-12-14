namespace Bit.BlazorUI;

/// <summary>
/// BitDashboard is a dashboard a person puts together from widgets - charts, lists, figures - on a grid, moving and
/// resizing them while they customize it, by the mouse, a finger, a pen or the keyboard.
/// </summary>
/// <remarks>
/// The dashboard shows the app's list of widgets (<see cref="Widgets"/>, each a <see cref="BitDashboardWidget"/>) in its
/// order, each drawn by the template of its kind in the registry (<see cref="Kinds"/>), which the app supplies with the
/// widget's content and data. The widgets are the tiles of a <see cref="BitTileLayout{TItem}"/>, so moving, resizing and
/// what screen readers hear work as the layout's do; they move and resize only while the dashboard is being edited
/// (<see cref="Editing"/>).
/// </remarks>
public partial class BitDashboard : BitComponentBase
{
    // The widgets the layout shows, in the order of Widgets: the same list for as long as the dashboard is there, refilled
    // only when the widgets it should show change, so a render in the middle of a drag leaves the layout the order it has.
    private readonly List<BitDashboardWidget> _view = [];
    private readonly List<BitDashboardWidget> _given = [];
    private Dictionary<string, BitDashboardWidgetKind> _kinds = new(StringComparer.Ordinal);
    private BitTileLayoutClassStyles? _layoutClasses;
    private BitTileLayoutClassStyles? _layoutStyles;

    // The buttons the focus goes to once the one pressed is gone with its widget (a hide, a remove, a show).
    private BitButton? _catalogButton;
    private ElementReference _catalogElement;
    private readonly Dictionary<BitDashboardWidget, BitButton> _hideButtons = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<BitDashboardWidget, BitButton> _showButtons = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<BitDashboardWidgetKind, BitButton> _addButtons = new(ReferenceEqualityComparer.Instance);
    private Func<ValueTask>? _focusAfterRender;

    // What the live regions say: the dashboard's (a widget hidden, removed) and the catalog's (shown, added).
    private string? _announcement;
    private string? _catalogAnnouncement;
    private bool _announceTick;
    private bool _catalogAnnounceTick;

    // Whether the catalog was opened by its button in the toolbar, which the focus goes back to as it closes.
    private bool _catalogFromButton;



    /// <summary>
    /// Whether the catalog is open: a panel of the hidden widgets to show again and the kinds of the registry to add a
    /// widget of. It is open only while the dashboard is customized (<see cref="Editing"/>), and closes when that ends.
    /// The edit toggle's toolbar (<see cref="EditToggle"/>) has a button that opens it; bind it with
    /// <c>@bind-CatalogOpen</c> to open it from a button of the app's own.
    /// </summary>
    [Parameter, TwoWayBound] public bool CatalogOpen { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the dashboard.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitDashboardClassStyles? Classes { get; set; }

    /// <summary>
    /// How many columns the grid has; a widget spans some of them. Defaults to 4.
    /// </summary>
    [Parameter] public int Columns { get; set; } = 4;

    /// <summary>
    /// Whether a widget fills the first hole it fits in, even one before the widget ahead of it in the order: fewer holes,
    /// but the widgets are no longer shown in their order (see <see cref="BitTileLayout{TItem}.Dense"/>).
    /// </summary>
    [Parameter] public bool Dense { get; set; }

    /// <summary>
    /// Whether the dashboard is being customized: its widgets move by their headers and resize by their handles, by the
    /// mouse, a finger, a pen or the keyboard. Still while it is not. Bind it with <c>@bind-Editing</c>, or let
    /// <see cref="EditToggle"/> switch it.
    /// </summary>
    [Parameter, ResetClassBuilder, TwoWayBound] public bool Editing { get; set; }

    /// <summary>
    /// Whether the dashboard has a button above its widgets that switches <see cref="Editing"/> on and off.
    /// </summary>
    [Parameter] public bool EditToggle { get; set; }

    /// <summary>
    /// What an empty dashboard shows, in place of <see cref="EmptyText"/>.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What an empty dashboard says. Defaults to BitStrings' NoItemsFound.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// What the header of every widget shows, in place of its title. The widget is moved by its header.
    /// </summary>
    [Parameter] public RenderFragment<BitDashboardWidget>? HeaderTemplate { get; set; }

    /// <summary>
    /// The level of the heading that is a widget's title (h1 to h6), so screen readers move between widgets by their
    /// headings. Defaults to 3.
    /// </summary>
    [Parameter] public int HeadingLevel { get; set; } = 3;

    /// <summary>
    /// The registry: the kinds of widget the dashboard offers, each drawing its widgets with its template.
    /// </summary>
    [Parameter] public IEnumerable<BitDashboardWidgetKind>? Kinds { get; set; }

    /// <summary>
    /// The id of a widget added from the catalog, from its kind. Without it, or when the id it gives is one a widget has
    /// already, a new Guid.
    /// </summary>
    [Parameter] public Func<BitDashboardWidgetKind, string>? NewWidgetId { get; set; }

    /// <summary>
    /// The callback for when a widget is about to be added from the catalog, at the end of the widgets: change it before it
    /// is added, or cancel it. Raised before <see cref="WidgetsChanged"/>.
    /// </summary>
    [Parameter] public EventCallback<BitDashboardWidgetAddEventArgs> OnWidgetAdd { get; set; }

    /// <summary>
    /// The callback for when a widget was moved to another place in the order, raised before <see cref="WidgetsChanged"/>.
    /// </summary>
    [Parameter] public EventCallback<BitTileLayoutMoveEventArgs<BitDashboardWidget>> OnWidgetMove { get; set; }

    /// <summary>
    /// The callback for when a widget is about to be removed by its remove button: cancel it to keep the widget. Raised
    /// before <see cref="WidgetsChanged"/>.
    /// </summary>
    [Parameter] public EventCallback<BitDashboardWidgetRemoveEventArgs> OnWidgetRemove { get; set; }

    /// <summary>
    /// The callback for when a widget was resized (its <see cref="BitDashboardWidget.Columns"/> and
    /// <see cref="BitDashboardWidget.Rows"/> are set already), raised before <see cref="WidgetsChanged"/>.
    /// </summary>
    [Parameter] public EventCallback<BitTileLayoutResizeEventArgs<BitDashboardWidget>> OnWidgetResize { get; set; }

    /// <summary>
    /// The dashboard's own words, to translate or reword them.
    /// </summary>
    [Parameter] public BitDashboardStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the dashboard.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitDashboardClassStyles? Styles { get; set; }

    /// <summary>
    /// What a widget whose kind the registry does not have shows under its header. Without it, such a widget is not shown,
    /// and is kept in <see cref="Widgets"/> where it is.
    /// </summary>
    [Parameter] public RenderFragment<BitDashboardWidget>? UnknownTemplate { get; set; }

    /// <summary>
    /// The app's own actions of every widget, shown in its header after its title (a menu, a refresh button).
    /// </summary>
    [Parameter] public RenderFragment<BitDashboardWidget>? WidgetActionsTemplate { get; set; }

    /// <summary>
    /// The widgets of the dashboard, in their order, the hidden ones among them. Customizing the dashboard changes them
    /// (a move, a resize, a widget hidden, shown, added or removed), so the list is not a read-only one; bind it with
    /// <c>@bind-Widgets</c> to hear about the change.
    /// </summary>
    [Parameter] public IList<BitDashboardWidget>? Widgets { get; set; }

    /// <summary>
    /// The callback for when customizing the dashboard changed <see cref="Widgets"/>: a move, a resize, a widget hidden,
    /// shown, added or removed.
    /// </summary>
    [Parameter] public EventCallback<IList<BitDashboardWidget>> WidgetsChanged { get; set; }



    protected override string RootElementClass => "bit-dsb";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Editing, "bit-dsb-edg");

        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        _kinds = new(StringComparer.Ordinal);
        foreach (var kind in Kinds ?? [])
        {
            if (kind is not null) _kinds.TryAdd(kind.Key, kind);
        }
        foreach (var gone in _addButtons.Keys.Where(k => _kinds.Values.Contains(k, ReferenceEqualityComparer.Instance) is false).ToList()) _addButtons.Remove(gone);
        _layoutClasses = new()
        {
            Tile = $"bit-dsb-wdg {Classes?.Widget}",
            Header = Classes?.Header,
            Content = $"bit-dsb-cnt {Classes?.Content}",
            Empty = Classes?.Empty,
        };
        _layoutStyles = Styles is null ? null : new() { Tile = Styles.Widget, Header = Styles.Header, Content = Styles.Content, Empty = Styles.Empty };
        Distribute();
        if (CatalogOpen is false) _catalogFromButton = false;
    }

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        // Editing ended from outside (a @bind-Editing of the app's own): the catalog closes with it, and the binding of
        // CatalogOpen hears so, as it does when the edit toggle ends it.
        if (Editing is false && CatalogOpen)
        {
            _catalogFromButton = false;
            await AssignCatalogOpen(false);
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (_focusAfterRender is { } focus)
        {
            _focusAfterRender = null;
            await focus();
        }
    }



    private string LayoutId => $"{_Id}-layout";

    private BitDashboardStrings Words => Strings ?? BitDashboardStrings.Default;

    // Moving and resizing change Widgets, so neither while it is read-only.
    private bool CanEdit => Editing && Disabled is false && Widgets is not null && Widgets.IsReadOnly is false;

    private BitDashboardWidgetKind? KindOf(BitDashboardWidget widget) => _kinds.GetValueOrDefault(widget.Kind);

    private string TitleOf(BitDashboardWidget widget) => widget.Title ?? KindOf(widget)?.Title ?? KindOf(widget)?.Key ?? widget.Id;

    private int ColumnsOf(BitDashboardWidget widget) => widget.Columns ?? KindOf(widget)?.Columns ?? 1;

    private int RowsOf(BitDashboardWidget widget) => widget.Rows ?? KindOf(widget)?.Rows ?? 1;

    private BitTileLayoutSpanLimits? LimitsOf(BitDashboardWidget widget) => KindOf(widget)?.Limits;

    private static void SetSpans(BitDashboardWidget widget, int columns, int rows)
    {
        widget.Columns = columns;
        widget.Rows = rows;
    }

    // Whether a widget can be drawn: its kind is in the registry, or the unknown template draws it.
    private bool Drawable(BitDashboardWidget widget) => _kinds.ContainsKey(widget.Kind) || UnknownTemplate is not null;

    // Whether a widget is shown: it can be drawn and is not hidden.
    private bool Shows(BitDashboardWidget widget) => widget.Hidden is false && Drawable(widget);

    private bool CatalogShown => CatalogOpen && CanEdit;

    // The hidden widgets the catalog offers to show again: the ones that can be drawn.
    private List<BitDashboardWidget> HiddenWidgets => (Widgets ?? []).Where(w => w is not null && w.Hidden && Drawable(w)).ToList();

    private static string Format(string format, string title) => string.Format(System.Globalization.CultureInfo.CurrentCulture, format, title);

    // A widget's title, as a heading of HeadingLevel.
    private RenderFragment TitleFragment(BitDashboardWidget widget) => builder =>
    {
        builder.OpenElement(0, FormattableString.Invariant($"h{Math.Clamp(HeadingLevel, 1, 6)}"));
        builder.AddAttribute(1, "style", Styles?.Title);
        builder.AddAttribute(2, "class", $"bit-dsb-ttl {Classes?.Title}");
        builder.AddContent(3, TitleOf(widget));
        builder.CloseElement();
    };

    // Puts the widgets shown in the layout's list, refilling it only when they change.
    private void Distribute()
    {
        var wanted = (Widgets ?? []).Where(w => w is not null && Shows(w)).ToList();
        if (wanted.SequenceEqual(_given, ReferenceEqualityComparer.Instance)) return;

        _given.Clear();
        _given.AddRange(wanted);
        _view.Clear();
        _view.AddRange(wanted);

        // The buttons of widgets no longer shown, or no longer hidden, are gone.
        foreach (var gone in _hideButtons.Keys.Where(w => wanted.Contains(w, ReferenceEqualityComparer.Instance) is false).ToList()) _hideButtons.Remove(gone);
        foreach (var gone in _showButtons.Keys.Where(w => w.Hidden is false || (Widgets?.Contains(w, ReferenceEqualityComparer.Instance) ?? false) is false).ToList()) _showButtons.Remove(gone);
    }

    // A drag ended: the layout's list is refilled from Widgets whatever the drag left in it, so the two never disagree
    // until the next change of the parameters (the guard of Distribute would otherwise keep a list the drag reordered).
    // A canceled drag never gets here: the sortable puts the list back as it was itself.
    private void Resync()
    {
        _given.Clear();
        Distribute();
    }

    private async Task SetEditingAsync(bool editing)
    {
        if (Disabled) return;
        await AssignEditing(editing);
        if (editing is false && CatalogOpen) await AssignCatalogOpen(false);
    }

    private async Task OpenCatalogAsync()
    {
        if (CanEdit is false) return;
        _catalogAnnouncement = null;
        _catalogFromButton = true;
        await AssignCatalogOpen(true);
    }

    // Closed: the focus goes back to the catalog's button when that opened it. The panel hands the focus back to where it
    // was as it opened, which is not the button after a click in Safari (which focuses no button it clicks); the panel
    // hands it back only when it is lost, so the two never pull it apart.
    private async Task SetCatalogOpenAsync(bool open)
    {
        if (open is false && _catalogFromButton && CanEdit)
        {
            _focusAfterRender = () => _catalogButton?.RootElement.FocusSafelyAsync() ?? ValueTask.CompletedTask;
        }
        if (open is false) _catalogFromButton = false;
        await AssignCatalogOpen(open);
    }

    // Hides a widget: it stays in Widgets, with its size and its place, and the catalog shows it again.
    private async Task HideAsync(BitDashboardWidget widget)
    {
        if (CanEdit is false || widget.Hidden) return;

        var neighbor = NeighborOf(_view, widget);
        widget.Hidden = true;
        _hideButtons.Remove(widget);
        Distribute();
        Announce(Format(Words.WidgetHidden, TitleOf(widget)));
        FocusAfterHeaderAction(neighbor);
        await WidgetsChanged.InvokeAsync(Widgets);
    }

    // Removes a widget from Widgets, unless OnWidgetRemove cancels it.
    private async Task RemoveAsync(BitDashboardWidget widget)
    {
        if (CanEdit is false) return;

        var args = new BitDashboardWidgetRemoveEventArgs(widget);
        await OnWidgetRemove.InvokeAsync(args);
        if (args.Cancel || CanEdit is false) return;

        var at = IndexIn(Widgets!, widget);
        if (at < 0) return;

        var neighbor = NeighborOf(_view, widget);
        Widgets!.RemoveAt(at);
        _hideButtons.Remove(widget);
        Distribute();
        Announce(Format(Words.WidgetRemoved, TitleOf(widget)));
        FocusAfterHeaderAction(neighbor);
        await WidgetsChanged.InvokeAsync(Widgets);
    }

    // Shows a hidden widget again, where it was.
    private async Task ShowAsync(BitDashboardWidget widget)
    {
        if (CanEdit is false || widget.Hidden is false) return;

        var neighbor = NeighborOf(HiddenWidgets, widget);
        widget.Hidden = false;
        _showButtons.Remove(widget);
        Distribute();
        AnnounceInCatalog(Format(Words.WidgetShown, TitleOf(widget)));
        // The button pressed is gone: the focus goes to the next hidden widget's, else the first kind's, else the catalog
        // itself while it is still open, so it is never lost out of the panel.
        _focusAfterRender = () =>
            neighbor is not null && _showButtons.TryGetValue(neighbor, out var show) ? show.RootElement.FocusSafelyAsync()
            : _addButtons.Values.FirstOrDefault() is { } add ? add.RootElement.FocusSafelyAsync()
            : CatalogShown ? _catalogElement.FocusSafelyAsync()
            : ValueTask.CompletedTask;
        await WidgetsChanged.InvokeAsync(Widgets);
    }

    // Adds a widget of a kind at the end of Widgets, unless OnWidgetAdd cancels it.
    private async Task AddAsync(BitDashboardWidgetKind kind)
    {
        if (CanEdit is false) return;

        var id = NewWidgetId?.Invoke(kind);
        if (string.IsNullOrEmpty(id) || Widgets!.Any(w => w is not null && w.Id == id)) id = Guid.NewGuid().ToString("N");
        var widget = new BitDashboardWidget { Id = id, Kind = kind.Key };

        var args = new BitDashboardWidgetAddEventArgs(widget, kind);
        await OnWidgetAdd.InvokeAsync(args);
        if (args.Cancel || CanEdit is false) return;

        // Another add may have finished while OnWidgetAdd ran: an id taken by then is replaced as one taken before.
        if (string.IsNullOrEmpty(widget.Id) || Widgets!.Any(w => w is not null && w.Id == widget.Id)) widget.Id = Guid.NewGuid().ToString("N");
        Widgets!.Add(widget);
        Distribute();
        AnnounceInCatalog(Format(Words.WidgetAdded, TitleOf(widget)));
        await WidgetsChanged.InvokeAsync(Widgets);
    }

    // The header's button pressed is gone with its widget: the focus goes to the same button of the next widget shown
    // (the one before it, at the end), else to the catalog's button.
    private void FocusAfterHeaderAction(BitDashboardWidget? neighbor)
    {
        _focusAfterRender = () =>
            neighbor is not null && _hideButtons.TryGetValue(neighbor, out var hide) ? hide.RootElement.FocusSafelyAsync()
            : _catalogButton is not null && CanEdit && EditToggle ? _catalogButton.RootElement.FocusSafelyAsync()
            : ValueTask.CompletedTask;
    }

    private static BitDashboardWidget? NeighborOf(List<BitDashboardWidget> list, BitDashboardWidget widget)
    {
        var at = list.FindIndex(w => ReferenceEquals(w, widget));
        if (at < 0) return null;
        return at + 1 < list.Count ? list[at + 1] : at > 0 ? list[at - 1] : null;
    }

    // A text said again is changed by a no-break space, so the live region says it again.
    private void Announce(string text)
    {
        _announceTick = !_announceTick;
        _announcement = text + (_announceTick ? " " : "");
    }

    private void AnnounceInCatalog(string text)
    {
        _catalogAnnounceTick = !_catalogAnnounceTick;
        _catalogAnnouncement = text + (_catalogAnnounceTick ? " " : "");
    }

    // A widget was moved among the widgets shown: it goes before the shown one after it in Widgets (after the shown one
    // before it, at the end), so a widget not shown between them keeps its place.
    private async Task HandleMoveAsync(BitTileLayoutMoveEventArgs<BitDashboardWidget> e)
    {
        var widget = e.Item;
        var from = Widgets is null || Widgets.IsReadOnly ? -1 : IndexIn(Widgets, widget);
        if (from < 0)
        {
            // The drop cannot be kept in Widgets: the layout goes back to what Widgets holds.
            Resync();
            return;
        }
        Widgets!.RemoveAt(from);

        var at = _view.IndexOf(widget);
        var next = at + 1 < _view.Count ? IndexIn(Widgets, _view[at + 1]) : -1;
        var previous = at > 0 ? IndexIn(Widgets, _view[at - 1]) : -1;
        var index = next >= 0 ? next : previous >= 0 ? previous + 1 : from;
        Widgets.Insert(Math.Clamp(index, 0, Widgets.Count), widget);

        Resync();
        await OnWidgetMove.InvokeAsync(e);
        await WidgetsChanged.InvokeAsync(Widgets);
    }

    private async Task HandleResizeAsync(BitTileLayoutResizeEventArgs<BitDashboardWidget> e)
    {
        await OnWidgetResize.InvokeAsync(e);
        if (Widgets is not null) await WidgetsChanged.InvokeAsync(Widgets);
    }

    private static int IndexIn(IList<BitDashboardWidget> list, BitDashboardWidget widget)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (ReferenceEquals(list[i], widget)) return i;
        }
        return -1;
    }
}