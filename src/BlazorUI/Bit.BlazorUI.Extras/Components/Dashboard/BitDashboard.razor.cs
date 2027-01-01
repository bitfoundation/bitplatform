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

    // The versions of what every widget renders with, which let its parts render again (see _BitDashboardWidgetGate): of
    // its header and content, bumped by every pass of the page's parameters; of the dashboard's own buttons in its header,
    // bumped only when the words, classes or styles they are drawn with are others than the pass before.
    private long _renderKey;
    private long _buttonsRenderKey;
    private (BitDashboardStrings?, BitDashboardClassStyles?, BitDashboardClassStyles?) _buttonsDrawnWith;

    // What draws the parts of the widgets, each made once: the gate of a part asks it for the widget's only as it renders.
    private RenderFragment<BitDashboardWidget>? _headerContent;
    private RenderFragment<BitDashboardWidget>? _widgetContent;
    private RenderFragment<BitDashboardWidget>? _buttonsContent;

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

    // The columns that follow the dashboard's own width (BL-54 §6.8): the breakpoints in force (ascending by width), the
    // widths the script watches, the band the script last reported (-1 until it has: every column), and the script.
    private static readonly BitDashboardBreakpoint[] DefaultBreakpoints = [new() { Width = 600, Columns = 1 }, new() { Width = 900, Columns = 2 }];
    private BitDashboardBreakpoint[] _breakpoints = [];
    private int[]? _watchedWidths;
    private int _band = -1;
    private bool _watchStarted;
    // Raised by each setup of the script and each stop of it: a setup that finds it raised since it started was stopped
    // or replaced while it was out, so the handle it brings back is no one's and is disposed rather than kept.
    private int _watchSetup;
    private IJSObjectReference? _widthWatch;

    // Raised by each layout restored, so a removal OnWidgetRemove was still deciding on is dropped: the widget it was asked
    // about may since be another one (another kind, title or size) under the same id and reference.
    private int _restores;
    private DotNetObjectReference<BitDashboard>? _dotnetObj;

    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The default values of the parameters of the dashboard, cascaded through a <see cref="BitParams"/>. A value set
    /// on the dashboard itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitDashboardParams.ParamName)]
    public BitDashboardParams? CascadingParameters { get; set; }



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
    /// The widths of the dashboard below which its grid has fewer columns than <see cref="Columns"/>, so it reads on a
    /// narrow screen or in a narrow pane: the dashboard's own width, watched as it changes, not the viewport's. A widget
    /// wider than the grid spans every column of it, and keeps its own width for a wider grid. Without them, 1 column
    /// below 600px and 2 below 900px; empty, the grid always has <see cref="Columns"/>.
    /// </summary>
    [Parameter] public IEnumerable<BitDashboardBreakpoint>? ColumnBreakpoints { get; set; }

    /// <summary>
    /// How many columns the grid has at most (fewer below the <see cref="ColumnBreakpoints"/>); a widget spans some of
    /// them. Defaults to 4.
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
    /// The dashboard's own words, to translate or reword them. To change them on a dashboard already shown, give it another
    /// instance: the widgets' hide and remove buttons are drawn again for a new one, not for one changed in place.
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



    /// <summary>
    /// Takes the layout of the dashboard - its widgets, in their order, with their kinds, titles, sizes and whether they
    /// are hidden - as a snapshot to store, and restore later with <see cref="ApplyLayoutAsync"/>. The widgets in it are
    /// copies: changing them changes nothing on the dashboard. The widgets' own data is not in it.
    /// </summary>
    public BitDashboardLayout GetLayout() => new()
    {
        Widgets = [.. (Widgets ?? []).Where(w => w is not null).Select(Copy)],
    };

    /// <summary>
    /// Restores a layout <see cref="GetLayout"/> took: <see cref="Widgets"/> becomes its widgets, in its order, with its
    /// titles, sizes and hidden ones. A widget the dashboard has already (by its id) is kept and changed, so a reference
    /// the app holds stays good; the others are new. A widget of a kind the registry no longer has is skipped unless
    /// <see cref="UnknownTemplate"/> draws such widgets, as are a widget without an id and every one after the first of
    /// an id. Restoring is silent: <see cref="WidgetsChanged"/> and the widget callbacks report what a person changes,
    /// and echoing a restore through them would hand a page that saves its layout the layout it just supplied.
    /// <br />
    /// A layout it cannot restore leaves the widgets as they are, is reported through the app's logging, and makes the
    /// returned task answer <see langword="false"/>: a null one, one of a version newer than
    /// <see cref="BitDashboardLayout.CurrentVersion"/>, and any while the dashboard has no <see cref="Widgets"/> or a
    /// read-only list of them.
    /// </summary>
    /// <returns><see langword="true"/> when the layout was restored; <see langword="false"/> when the widgets were left as they are.</returns>
    public async Task<bool> ApplyLayoutAsync(BitDashboardLayout? layout)
    {
        if (layout is null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, typeof(BitDashboard), $"{nameof(ApplyLayoutAsync)} was given no layout; the widgets are left as they are.");
            return false;
        }
        if (layout.Version > BitDashboardLayout.CurrentVersion)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, typeof(BitDashboard), FormattableString.Invariant(
                $"The dashboard layout is of version {layout.Version}, newer than the version {BitDashboardLayout.CurrentVersion} this release reads; the widgets are left as they are."));
            return false;
        }
        var applied = false;
        // On the renderer's dispatcher as a whole, so a restore an app starts elsewhere (a timer, a load) never changes
        // the widgets under a render that is reading them - and reads Widgets there too, so a render that hands the
        // dashboard a new list just before is the list restored into.
        await InvokeAsync(() =>
        {
            if (Widgets is not { IsReadOnly: false } widgets)
            {
                BitDiagnostics.ReportMisuse(_serviceProvider, typeof(BitDashboard),
                    "A layout is applied to the dashboard's Widgets, which must be a list that is not read-only; the layout is not applied.");
                return;
            }

            var existing = new Dictionary<string, BitDashboardWidget>(StringComparer.Ordinal);
            foreach (var widget in widgets)
            {
                if (widget is not null && string.IsNullOrEmpty(widget.Id) is false) existing.TryAdd(widget.Id, widget);
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var restored = new List<BitDashboardWidget>();
            foreach (var entry in layout.Widgets ?? [])
            {
                if (entry is null || string.IsNullOrEmpty(entry.Id) || seen.Add(entry.Id) is false) continue;
                var kind = entry.Kind ?? "";
                if (_kinds.ContainsKey(kind) is false && UnknownTemplate is null) continue;

                // A stored layout may have been edited by hand: its sizes are kept within the kind's limits and the rows
                // a tile can span. Not within the dashboard's columns, which may be fewer here and now than where the
                // layout was taken: the tile layout fits a wider widget to the grid as it renders, and its own width is
                // kept for a wider grid and for the layout taken next.
                var limits = _kinds.GetValueOrDefault(kind)?.Limits;
                var widget = existing.GetValueOrDefault(entry.Id) ?? new BitDashboardWidget { Id = entry.Id };
                widget.Kind = kind;
                widget.Title = entry.Title;
                widget.Columns = FitSpan(entry.Columns, limits?.MinColumns ?? 1, limits?.MaxColumns, int.MaxValue);
                widget.Rows = FitSpan(entry.Rows, limits?.MinRows ?? 1, limits?.MaxRows, BitTileLayoutSpanLimits.MaxRowSpan);
                widget.Hidden = entry.Hidden;
                restored.Add(widget);
            }

            _restores++;
            widgets.Clear();
            foreach (var widget in restored) widgets.Add(widget);

            Resync();
            StateHasChanged();
            applied = true;
        });

        return applied;
    }

    /// <summary>
    /// Writes the layout of the dashboard as JSON (see <see cref="GetLayout"/> and <see cref="BitDashboardLayout.ToJson"/>),
    /// to store or to hand a person to keep, and read back with <see cref="ImportLayoutAsync"/>.
    /// </summary>
    public string ExportLayout() => GetLayout().ToJson();

    /// <summary>
    /// Restores a layout <see cref="ExportLayout"/> wrote (see <see cref="BitDashboardLayout.FromJson"/> and
    /// <see cref="ApplyLayoutAsync"/>). A string that is not JSON of a dashboard layout, or one it cannot restore (see
    /// <see cref="ApplyLayoutAsync"/>), leaves the widgets as they are, is reported through the app's logging, and makes the
    /// returned task answer <see langword="false"/>.
    /// </summary>
    /// <returns><see langword="true"/> when the layout was restored; <see langword="false"/> when the widgets were left as they are.</returns>
    public Task<bool> ImportLayoutAsync(string json)
    {
        BitDashboardLayout layout;
        try
        {
            // The reader is a plain C# API and refuses what it cannot read the .NET way; the dashboard never throws, so it
            // reports the refusal instead.
            layout = BitDashboardLayout.FromJson(json);
        }
        catch (Exception ex)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, typeof(BitDashboard), $"{nameof(ImportLayoutAsync)}: {ex.Message} The widgets are left as they are.");
            return Task.FromResult(false);
        }

        return ApplyLayoutAsync(layout);
    }

    /// <summary>The script reports the band of the dashboard's width: how many of the breakpoints' widths it has reached.</summary>
    [JSInvokable("OnColumnBand")]
    public async Task _OnColumnBand(int band)
    {
        if (band == _band || IsDisposed) return;

        _band = band;
        await InvokeAsync(StateHasChanged);
    }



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
        // Before anything below reads the parameters a BitParams may fill in.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();

        // A template, a word, a class or the data a widget's template reads may have changed.
        _renderKey++;
        if (ReferenceEquals(_buttonsDrawnWith.Item1, Strings) is false
            || ReferenceEquals(_buttonsDrawnWith.Item2, Classes) is false
            || ReferenceEquals(_buttonsDrawnWith.Item3, Styles) is false)
        {
            _buttonsDrawnWith = (Strings, Classes, Styles);
            _buttonsRenderKey++;
        }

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
        BitDashboardBreakpoint[] breakpoints = [.. (ColumnBreakpoints ?? DefaultBreakpoints).Where(b => b is not null && b.Width > 0 && b.Columns > 0)
                                                                                           .GroupBy(b => b.Width).Select(g => g.First())
                                                                                           .OrderBy(b => b.Width)];
        // The band the script reported counted the old widths: every column, until it reports against the new ones.
        if (breakpoints.Select(b => b.Width).SequenceEqual(_breakpoints.Select(b => b.Width)) is false) _band = -1;
        _breakpoints = breakpoints;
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

        await WatchWidthAsync();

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

    // The columns of the grid: Columns, or the fewer of the breakpoint the dashboard's width is below.
    private int GridColumns
    {
        get
        {
            var columns = Math.Max(1, Columns);
            return _band >= 0 && _band < _breakpoints.Length ? Math.Min(columns, _breakpoints[_band].Columns) : columns;
        }
    }

    private int RowsOf(BitDashboardWidget widget) => widget.Rows ?? KindOf(widget)?.Rows ?? 1;

    private BitTileLayoutSpanLimits? LimitsOf(BitDashboardWidget widget) => KindOf(widget)?.Limits;

    // A widget spanning every column of a grid narrower than it keeps its own width for a wider grid: only a width below
    // the grid's is one a person chose here. A width that did not change (only the rows were resized) leaves Columns as it
    // was, unset included, so the widget keeps following its kind's width.
    private void SetSpans(BitDashboardWidget widget, int columns, int rows)
    {
        var current = ColumnsOf(widget);
        widget.Columns = columns == current || (columns >= GridColumns && current > columns) ? widget.Columns : columns;
        widget.Rows = rows;
    }

    // A span read off a stored layout: unset when it is not a positive number, and otherwise within the fewest and the
    // most the kind allows, never past the ceiling.
    private static int? FitSpan(int? value, int min, int? max, int ceiling)
    {
        if (value is not > 0) return null;

        var most = Math.Clamp(max ?? ceiling, 1, ceiling);
        return Math.Clamp(value.Value, Math.Clamp(min, 1, most), most);
    }

    private static BitDashboardWidget Copy(BitDashboardWidget widget) => new()
    {
        Id = widget.Id,
        Kind = widget.Kind,
        Title = widget.Title,
        Columns = widget.Columns,
        Rows = widget.Rows,
        Hidden = widget.Hidden,
    };

    // Starts the script that watches the dashboard's width the first time there are breakpoints, hands it new widths when
    // they change, and stops it when there are none. Marked before each round trip, so a render while it is out does not
    // repeat it.
    private async Task WatchWidthAsync()
    {
        if (IsDisposed) return;

        int[] widths = [.. _breakpoints.Select(b => b.Width)];
        if (_watchedWidths is not null && widths.SequenceEqual(_watchedWidths)) return;
        _watchedWidths = widths;

        var setup = _watchSetup;
        try
        {
            if (widths.Length == 0)
            {
                if (_band != -1)
                {
                    _band = -1;
                    StateHasChanged();
                }
                await StopWatchingWidthAsync();
                return;
            }

            // The band the script reported counted the old widths: every column, until it reports again.
            _band = -1;
            if (_widthWatch is not null)
            {
                await _widthWatch.InvokeVoidAsync("update", widths.ToJsList());
                return;
            }
            if (_watchStarted) return;

            _watchStarted = true;
            setup = ++_watchSetup;
            _dotnetObj ??= DotNetObjectReference.Create(this);
            var watch = await _js.BitDashboardObserve(RootElement, _dotnetObj, widths);

            // Disposed, or stopped (the breakpoints gone, and maybe back with a setup of their own) while the setup was
            // out: nothing else will stop this script, so this does.
            if (IsDisposed || setup != _watchSetup)
            {
                await watch.InvokeVoidAsync("dispose");
                await watch.DisposeAsync();
                return;
            }
            _widthWatch = watch;

            // Widths changed while the setup was out: the script is handed them now.
            if (_watchedWidths is { } latest && latest.SequenceEqual(widths) is false)
            {
                await watch.InvokeVoidAsync("update", latest.ToJsList());
            }
        }
        catch (Exception ex) when (ex is JSDisconnectedException or OperationCanceledException)
        {
            // The connection dropped, or the call timed out, while it was out: the browser may or may not have done what
            // was asked. Unless a later setup or stop took over since, it is forgotten, so a later render asks again
            // rather than keep a script that never started or widths it never got. A setup asked again replaces a watch
            // the timed-out one did start on the same element (BitDashboard.ts), so none is left reporting old bands.
            if (setup == _watchSetup)
            {
                _watchedWidths = null;
                if (_widthWatch is null) _watchStarted = false;
            }
        }
        catch (JSException)
        {
            // The script failed (left out of the app, a platform without ResizeObserver): the grid keeps every column,
            // and these widths are not asked about again on every render.
        }
    }

    private async Task StopWatchingWidthAsync()
    {
        _watchSetup++;
        _watchStarted = false;
        if (_widthWatch is null) return;

        var watch = _widthWatch;
        _widthWatch = null;
        try
        {
            await watch.InvokeVoidAsync("dispose");
            await watch.DisposeAsync();
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        catch (Exception ex) when (ex is JSException or OperationCanceledException) { } // nor a script that failed to stop
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await StopWatchingWidthAsync();
        _dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }

    // Whether a widget can be drawn: its kind is in the registry, or the unknown template draws it.
    private bool Drawable(BitDashboardWidget widget) => _kinds.ContainsKey(widget.Kind) || UnknownTemplate is not null;

    // Whether a widget is shown: it can be drawn and is not hidden.
    private bool Shows(BitDashboardWidget widget) => widget.Hidden is false && Drawable(widget);

    private bool CatalogShown => CatalogOpen && CanEdit;

    // The hidden widgets the catalog offers to show again: the ones that can be drawn.
    private List<BitDashboardWidget> HiddenWidgets => (Widgets ?? []).Where(w => w is not null && w.Hidden && Drawable(w)).ToList();

    private static string Format(string format, string title) => string.Format(System.Globalization.CultureInfo.CurrentCulture, format, title);

    // A part of a widget behind its render gate (see _BitDashboardWidgetGate). Opened from here rather than written as a
    // tag in the markup: the gate is a bare IComponent, which the Razor compiler did not always take for a component in
    // the markup of its own assembly, writing it out as an HTML element instead, with nothing gated.
    private static RenderFragment Gated(BitDashboardWidget widget, long renderKey, RenderFragment<BitDashboardWidget> content, bool editing = false, string? title = null) => builder =>
    {
        builder.OpenComponent<_BitDashboardWidgetGate>(0);
        builder.AddComponentParameter(1, nameof(_BitDashboardWidgetGate.Widget), widget);
        builder.AddComponentParameter(2, nameof(_BitDashboardWidgetGate.RenderKey), renderKey);
        builder.AddComponentParameter(3, nameof(_BitDashboardWidgetGate.Editing), editing);
        builder.AddComponentParameter(4, nameof(_BitDashboardWidgetGate.Title), title);
        builder.AddComponentParameter(5, nameof(_BitDashboardWidgetGate.Content), content);
        builder.CloseComponent();
    };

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
        // Cleared as well: with no widget to show, Distribute finds the cleared list already right and leaves this one.
        _view.Clear();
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
        var restores = _restores;
        await OnWidgetRemove.InvokeAsync(args);
        if (args.Cancel || CanEdit is false || restores != _restores) return;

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