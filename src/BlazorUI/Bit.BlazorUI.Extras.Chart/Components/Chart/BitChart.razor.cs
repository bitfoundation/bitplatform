using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Bit.BlazorUI;

/// <summary>
/// A native Blazor chart component rendered entirely with SVG (no JavaScript or canvas).
/// Configure it either via a single <see cref="Config"/> object or the convenience
/// <see cref="Type"/>/<see cref="Data"/>/<see cref="Options"/> parameters, mirroring Chart.js.
/// </summary>
public partial class BitChart : BitComponentBase
{
    /// <summary>
    /// The default values of the parameters of the chart, cascaded from a <see cref="BitParams"/> ancestor. A value
    /// set on the chart itself always wins over the cascaded one.
    /// </summary>
    [CascadingParameter(Name = BitChartParams.ParamName)]
    public BitChartParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the chart.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitChartClassStyles? Classes { get; set; }

    /// <summary>Full configuration (type + data + options). Takes precedence when set.</summary>
    [Parameter] public BitChartConfig? Config { get; set; }

    /// <summary>The chart data: labels and datasets.</summary>
    [Parameter] public BitChartData? Data { get; set; }

    /// <summary>
    /// A visually hidden summary of what the chart shows - its trend, its outlier, its takeaway - that the plot is
    /// described by. The accessible name says what the chart is and the data table holds every value; this is the
    /// long description WCAG asks of a complex image, which neither of them is.
    /// </summary>
    [Parameter] public string? Description { get; set; }

    /// <summary>Custom content shown in place of the plot when there is nothing to draw, which takes the place of <see cref="EmptyText"/>.</summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>Message shown in place of the plot when there is nothing to draw. Default: <see cref="BitStrings.NoItemsFound"/>.</summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>Render a visually-hidden data table for screen readers (default true).</summary>
    [Parameter] public bool GenerateTable { get; set; } = true;

    /// <summary>Optional CSS height. When null the height follows the aspect ratio.</summary>
    [Parameter, ResetStyleBuilder]
    public string? Height { get; set; }

    /// <summary>
    /// Shows the loading state over the plot - a spinner and the <see cref="LoadingLabel"/>, or the
    /// <see cref="LoadingTemplate"/> - marks the chart <c>aria-busy</c>, and holds back the empty state, so a chart
    /// still waiting for its data does not claim it has none.
    /// </summary>
    [Parameter] public bool Loading { get; set; }

    /// <summary>The text shown under the spinner, and announced, while <see cref="Loading"/> is set.</summary>
    [Parameter] public string? LoadingLabel { get; set; } = "Loading";

    /// <summary>Custom content shown in place of the default spinner while <see cref="Loading"/> is set.</summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// Upper bound on the columns the screen-reader table renders. A value series is one table row with
    /// a cell per category, so a long series is wide rather than tall and the row cap alone would not
    /// stop it; past this limit the table shows the first columns and its caption says how many were
    /// left out. Ignored for point (scatter/bubble) data, whose table is three fixed columns.
    /// </summary>
    [Parameter] public int MaxTableColumns { get; set; } = 100;

    /// <summary>
    /// Upper bound on the rows the screen-reader table renders. A long series would otherwise put tens
    /// of thousands of hidden nodes in the DOM for no one's benefit; past the limit the table shows the
    /// first rows and its caption says how many were left out.
    /// </summary>
    [Parameter] public int MaxTableRows { get; set; } = 500;

    /// <summary>
    /// A visually hidden sentence telling a screen-reader user how to walk the data, pointed at by the
    /// chart's <c>aria-describedby</c> alongside the data table. Without it the chart announces itself
    /// as a picture and nothing says the arrow keys do anything. Set it to null or an empty string to
    /// leave it out; it is only rendered when there is data to navigate.
    /// </summary>
    [Parameter] public string? NavigationHint { get; set; } =
        "Interactive chart. Use the left and right arrow keys to move through a series, "
        + "the up and down arrow keys to move between series, Home and End for the first and last value, "
        + "Enter to select, and Escape to leave.";

    /// <summary>Raised when a data element is clicked: (datasetIndex, dataIndex).</summary>
    [Parameter] public EventCallback<(int DatasetIndex, int DataIndex)> OnElementClick { get; set; }

    /// <summary>Raised when the active (hovered or keyboard-focused) element set changes. The context
    /// is null when nothing is active any more.</summary>
    [Parameter] public EventCallback<BitChartTooltipContext?> OnElementHover { get; set; }

    /// <summary>Raised when a legend item is clicked, before the default visibility toggle runs.</summary>
    [Parameter] public EventCallback<BitChartLegendItemModel> OnLegendItemClick { get; set; }

    /// <summary>Raised after zoom or pan changes the visible axis ranges.</summary>
    [Parameter] public EventCallback OnZoomChange { get; set; }

    /// <summary>The chart options: scales, plugins, interaction, animation, culture and zoom.</summary>
    [Parameter] public BitChartOptions? Options { get; set; }

    /// <summary>
    /// The strings the chart writes for assistive technologies and into its CSV export: the default accessible name,
    /// the legend's name, the keyboard announcements, the screen-reader table's headers and captions, and the name
    /// of an unlabeled dataset. Defaults to English; assign a <see cref="BitChartStrings"/> with the properties you
    /// want to override to localize them.
    /// </summary>
    [Parameter] public BitChartStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the chart.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitChartClassStyles? Styles { get; set; }

    /// <summary>Optional custom tooltip template. When set it replaces the default tooltip body.</summary>
    [Parameter] public RenderFragment<BitChartTooltipContext>? TooltipTemplate { get; set; }

    /// <summary>The chart type. Ignored when <see cref="Config"/> is set.</summary>
    [Parameter] public BitChartType Type { get; set; } = BitChartType.Line;

    /// <summary>CSS width of the chart container.</summary>
    [Parameter, ResetStyleBuilder]
    public string Width { get; set; } = "100%";

    /// <summary>
    /// The sentence added to the <see cref="NavigationHint"/> while zoom is enabled, telling a keyboard user that the
    /// plus and minus keys zoom and 0 resets it - the keyboard's way to everything the wheel, the drag and the pinch
    /// do. Set it to null or an empty string to leave it out.
    /// </summary>
    [Parameter] public string? ZoomHint { get; set; } = "Press plus or minus to zoom, and 0 to reset the zoom.";

    private readonly BitChartRenderState _state = new();
    private readonly BitChartCallbackWidths _callbackWidths = new();
    private BitChartConfig _config = new();
    private BitChartScene _scene = new();

    // Virtual SVG coordinate space.
    private double _vw = 600;
    private double _vh = 300;

    // Measured container size (real device pixels) reported by the ResizeObserver.
    private double? _measuredWidth;
    private double? _measuredHeight;
    // The direction the plot is laid out in, reported along with its size: what an unset or Auto Dir leaves to the page.
    private bool _measuredRtl;
    private bool _sizeRegistered;
    private IJSObjectReference? _sizeHandle;
    private bool _suppressTransition;

    // Interaction state (does not trigger a scene rebuild).
    private readonly HashSet<BitChartDataElement> _active = new();
    private BitChartTooltipInfo? _activeTooltip;
    private BitChartTooltipContext? _tooltipContext;
    private readonly List<BitChartSvgNode> _hoverNodes = new();

    // What the plugins say they drew, for the hidden note the plot is described by.
    private List<string> _notes = [];

    // Keyboard navigation.
    private int _focusIndex = -1;
    private string? _liveMessage;

    // What the current hover/focus points at, in data coordinates rather than by element identity.
    // A rebuild replaces every element object, so this is what lets an active tooltip - or the
    // keyboard position - survive a re-render driven by the parent, a resize, or a zoom.
    private (int Ds, int Di)? _hoverAnchor;
    private bool _hoverForceIndex;
    private (int Ds, int Di)? _focusKey;

    // Increments to (re)play entry animations: on data change and after the first size measurement.
    private int _animKey;
    private long _lastSig = long.MinValue;
    private bool _initialized;

    // Zoom/pan interop.
    [Inject] private IJSRuntime JS { get; set; } = default!;
    private ElementReference _plotEl;
    private IJSObjectReference? _zoomHandle;
    private DotNetObjectReference<BitChart>? _dotRef;
    /// <summary>How many registrations with the script are still out (see <see cref="AttachAsync"/>).</summary>
    private int _attaching;
    /// <summary>What the gesture bridge is currently registered for; null until the first attempt.</summary>
    private string? _zoomSignature;
    /// <summary>Whether a render is already bringing the gesture bridge in line (see <see cref="SyncGesturesAsync"/>).</summary>
    private bool _syncingGestures;

    // Drag-zoom selection box in viewBox coordinates (x, y, w, h).
    private (double X, double Y, double W, double H)? _dragBox;

    // Unique id for this instance's SVG defs (clip paths, gradients, patterns) and the a11y table.
    private readonly string _instanceId = "bc" + BitShortId.NewId();

    protected override string RootElementClass => "bit-cht";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add($"width:{Width}");

        if (Height.HasValue())
        {
            parts.Add($"height:{Height}");
        }

        parts.Add(Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        bool rebuild = TakeInputs();
        if (rebuild)
        {
            _config = Config ?? new BitChartConfig(Type, Data ?? new BitChartData(), Options ?? new BitChartOptions());
            _callbackWidths.Clear();
        }

        // A disabled or loading chart takes no input, so whatever was hovered or walked by the keyboard is let go of.
        if ((Disabled || Loading) && (_hoverAnchor is not null || _focusKey is not null || _legendHighlight is not null))
        {
            _focusIndex = -1;
            _focusKey = null;
            _liveMessage = null;
            // A disabled legend button does not reliably fire mouseleave, so the fade is let go of here too.
            _legendHighlight = null;
            ClearHover();
        }

        if (rebuild) Recompute();

        base.OnParametersSet();
    }

    // What the scene was last built from: the references a parameters pass hands in, and of the data every list the
    // renderer walks, with its count. A page rendering for its own reasons - the hover it is told of through
    // OnElementHover, above all - handed the same back and had the whole scene built and drawn again; now it builds
    // nothing. Data changed in place with its lists and counts kept is drawn by Refresh, as its documentation says.
    private List<(object? Ref, int Value)> _builtFrom = [];
    private List<(object? Ref, int Value)> _inputs = [];

    private bool TakeInputs()
    {
        var inputs = _inputs;
        inputs.Clear();
        // The type, the data and the options drawn are the Config's own once there is one, and can be replaced on it.
        inputs.Add((Config, (int)(Config?.Type ?? Type)));
        inputs.Add((Config is null ? Data : Config.Data, 0));
        inputs.Add((Config is null ? Options : Config.Options, 0));
        inputs.Add((Strings, 0));
        inputs.Add((null, ExplicitRtl switch { true => 1, false => 0, _ => -1 }));
        if ((Config?.Data ?? Data) is { } data)
        {
            inputs.Add((data.Labels, data.Labels?.Count ?? 0));
            inputs.Add((data.Datasets, data.Datasets?.Count ?? 0));
            foreach (var ds in data.Datasets ?? [])
            {
                inputs.Add((ds, ds is { Hidden: true } ? 1 : 0));
                if (ds is null) continue;
                inputs.Add((ds.Data, ds.Data?.Count ?? 0));
                inputs.Add((ds.RangeData, ds.RangeData?.Count ?? 0));
                inputs.Add((ds.Points, ds.Points?.Count ?? 0));
                inputs.Add((ds.ErrorData, ds.ErrorData?.Count ?? 0));
            }
        }

        bool same = inputs.Count == _builtFrom.Count;
        for (int i = 0; same && i < inputs.Count; i++)
        {
            same = ReferenceEquals(inputs[i].Ref, _builtFrom[i].Ref) && inputs[i].Value == _builtFrom[i].Value;
        }

        (_builtFrom, _inputs) = (inputs, _builtFrom);
        return same is false;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // A resize-triggered render suppresses geometry transitions; re-enable for later updates.
        if (_suppressTransition) _suppressTransition = false;

        // The pointer/keyboard bridge is attached for every chart - it is what stops the arrow keys
        // scrolling the page while the chart has focus - and additionally observes the container size
        // when the chart is responsive, so it can render at real device pixels.
        if (!_sizeRegistered)
        {
            _sizeRegistered = true;
            try
            {
                _sizeHandle = await AttachAsync(dotRef => JS.BitChartObserve(_plotEl, dotRef, _config.Options.Responsive));
            }
            catch
            {
                // Interop unavailable (e.g. during prerender) - stay at the fixed virtual size.
                _sizeRegistered = false;
            }
        }

        await SyncGesturesAsync();
    }

    /// <summary>
    /// Brings the gesture bridge in line with what the chart offers now. The bridge is keyed by what it was asked to
    /// listen for, so turning zoom off (or switching between panning and drag-to-zoom) at runtime tears the old listeners
    /// down instead of leaving the chart reacting to gestures it no longer offers.
    /// One render does this at a time, reading what is wanted again after every wait: a chart rendered again meanwhile
    /// leaves no listeners behind that nothing detaches, and one removed meanwhile has no plot left to attach them to.
    /// </summary>
    private async Task SyncGesturesAsync()
    {
        if (_syncingGestures) return;

        _syncingGestures = true;
        try
        {
            while (IsDisposing is false)
            {
                var z = _config.Options.Zoom;
                bool wantZoom = TakesGestures;
                bool pan = z.Pan && !z.DragZoom;
                string signature = wantZoom ? $"{z.Wheel}|{pan}|{z.DragZoom}" : "";
                if (_zoomSignature == signature) return;

                if (_zoomHandle is not null)
                {
                    await DetachAsync(_zoomHandle);
                    _zoomHandle = null;
                    _zoomSignature = "";
                    continue;
                }

                _zoomSignature = signature;
                if (!wantZoom) return;

                // A concrete class is required here (not an anonymous type): the trimmer strips
                // anonymous type members in release builds, which breaks System.Text.Json
                // serialization during the JS interop call.
                _zoomHandle = await AttachAsync(dotRef => JS.BitChartRegister(_plotEl, dotRef,
                    new BitChartZoomPayload { Wheel = z.Wheel, Pan = pan, Drag = z.DragZoom }));
            }
        }
        catch
        {
            // Interop unavailable (e.g. during prerender) - zoom stays inert until the next render.
            _zoomSignature = null;
        }
        finally
        {
            _syncingGestures = false;
        }
    }

    /// <summary>
    /// Registers with the script and returns the handle that detaches it again, or null for a chart removed meanwhile.
    /// The disposal of such a chart had no handle to detach yet, so it is done here, and the script reports to the
    /// reference as it registers (the first size), so the reference is released only once the registration is back.
    /// </summary>
    private async Task<IJSObjectReference?> AttachAsync(Func<DotNetObjectReference<BitChart>, ValueTask<IJSObjectReference>> attach)
    {
        _attaching++;
        try
        {
            var handle = await attach(_dotRef ??= DotNetObjectReference.Create(this));
            if (IsDisposing is false) return handle;

            await DetachAsync(handle);
            return null;
        }
        finally
        {
            _attaching--;
            ReleaseReference();
        }
    }

    private static async ValueTask DetachAsync(IJSObjectReference? handle)
    {
        if (handle is null) return;

        try
        {
            await handle.InvokeVoidAsync("dispose");
            await handle.DisposeAsync();
        }
        catch (Exception) { } // The page is gone, and its listeners with it.
    }

    // Whichever ends last, the disposal or a registration it did not wait for, releases the reference.
    private void ReleaseReference()
    {
        if (IsDisposed && _attaching == 0) _dotRef?.Dispose();
    }

    /// <summary>Whether the script listens for the zoom and pan gestures over the plot.</summary>
    private bool TakesGestures => _config.Options.Zoom.Enabled && Disabled is false && !Loading && !_scene.IsRadialOrCircular;

    // Keeps the browser's own pan and zoom off a plot whose gestures are the chart's. Rendered with the plot rather than
    // set by the script after it: the value reaches everything inside the plot, so changing it once the chart was drawn
    // had the browser restyle every marker a second time.
    private string? GestureClass => TakesGestures && _config.Options.Zoom is { Wheel: true } or { Pan: true } or { DragZoom: true } ? "bit-cht-ges" : null;

    /// <summary>Invoked by the ResizeObserver when the container's pixel size changes.</summary>
    [JSInvokable]
    public void OnResize(double width, double height)
    {
        if (IsDisposing) return;
        if (width <= 0 || height <= 0) return;
        if (_measuredWidth is { } w && _measuredHeight is { } h
            && Math.Abs(w - width) < 1 && Math.Abs(h - height) < 1) return;

        _measuredWidth = width;
        _measuredHeight = height;
        _suppressTransition = true;   // resizing must not animate/transition element geometry
        Recompute();
        StateHasChanged();
    }

    /// <summary>
    /// Invoked by the script when the direction the plot is laid out in changes, a left-to-right one being assumed until
    /// then. Only the room of an aligned tick label is computed from it, and only where <see cref="BitComponentBase.Dir"/>
    /// names no direction itself.
    /// </summary>
    [JSInvokable]
    public void OnDirectionChange(bool rtl)
    {
        if (_measuredRtl == rtl) return;

        _measuredRtl = rtl;
        if (ExplicitRtl is not null) return;

        _suppressTransition = true;
        Recompute();
        StateHasChanged();
    }

    [JSInvokable]
    public void OnWheelZoom(double fracX, double fracY, double deltaY) => OnWheelZoomSteps(fracX, fracY, deltaY < 0 ? -1 : 1);

    /// <summary>
    /// Invoked by the script once a frame with the wheel's notches since the last call, summed: negative ones zoom in,
    /// positive ones out, each by <see cref="BitChartZoomOptions.Speed"/>, around the point last under the pointer.
    /// </summary>
    [JSInvokable]
    public void OnWheelZoomSteps(double fracX, double fracY, int steps)
    {
        if (IsDisposing || steps == 0) return;
        var z = _config.Options.Zoom;
        double factor = Math.Pow(steps < 0 ? 1 - z.Speed : 1 + z.Speed, Math.Abs(steps));
        foreach (var id in AxesForMode())
        {
            double t = AxisFraction(id, fracX, fracY);
            var (min, max) = CurrentRange(id);
            double cursor = min + t * (max - min);
            double nMin = cursor - (cursor - min) * factor;
            double nMax = cursor + (max - cursor) * factor;
            ApplyRange(id, nMin, nMax);
        }
        AfterZoom();
    }

    /// <summary>
    /// Invoked while two fingers pinch the chart. Unlike the wheel, which arrives in notches and steps by
    /// a fixed fraction, a pinch reports how far apart the fingers have moved, so the zoom follows it
    /// continuously: spreading them (a scale above 1) zooms in around the point between them.
    /// </summary>
    [JSInvokable]
    public void OnPinchZoom(double fracX, double fracY, double scale)
    {
        if (IsDisposing || !double.IsFinite(scale) || scale <= 0) return;
        double factor = 1 / scale;
        foreach (var id in AxesForMode())
        {
            double t = AxisFraction(id, fracX, fracY);
            var (min, max) = CurrentRange(id);
            double cursor = min + t * (max - min);
            ApplyRange(id, cursor - (cursor - min) * factor, cursor + (max - cursor) * factor);
        }
        AfterZoom();
    }

    [JSInvokable]
    public void OnDragMove(double x0, double y0, double x1, double y1)
    {
        if (IsDisposing) return;

        _dragBox = (Math.Min(x0, x1) * _vw, Math.Min(y0, y1) * _vh,
                    Math.Abs(x1 - x0) * _vw, Math.Abs(y1 - y0) * _vh);
        StateHasChanged();
    }

    [JSInvokable]
    public void OnDragEnd(double x0, double y0, double x1, double y1)
    {
        if (IsDisposing) return;

        _dragBox = null;
        // Ignore tiny drags (treated as a click).
        if (Math.Abs(x1 - x0) < 0.01 && Math.Abs(y1 - y0) < 0.01) { StateHasChanged(); return; }

        foreach (var id in AxesForMode())
        {
            double ta = AxisFraction(id, x0, y0);
            double tb = AxisFraction(id, x1, y1);
            double lo = Math.Min(ta, tb), hi = Math.Max(ta, tb);
            var (min, max) = CurrentRange(id);
            double span = max - min;
            ApplyRange(id, min + lo * span, min + hi * span);
        }
        AfterZoom();
    }

    /// <summary>
    /// How an axis is laid out. Which axis runs across the plot follows the chart's index axis, not the
    /// axis' name: the value axes of a horizontal-bar chart are the horizontal ones. The fallback covers
    /// a scene with no cartesian layout, where nothing will be zoomed anyway.
    /// </summary>
    private (bool Horizontal, bool MinAtFar) Orientation(string id)
        => _scene.AxisOrientations.TryGetValue(id, out var o) ? o : (id == "x", id != "x");

    /// <summary>
    /// Converts an element fraction (0..1) to a 0..1 position along an axis, via the plot area. A
    /// reversed axis runs the other way, so the fraction is flipped with it - otherwise wheel zoom and
    /// pan would move away from the pointer.
    /// </summary>
    private double AxisFraction(string id, double fracX, double fracY)
    {
        var (horizontal, minAtFar) = Orientation(id);
        double t;
        if (_scene.PlotArea is not { } p)
        {
            t = horizontal ? fracX : minAtFar ? 1 - fracY : fracY;
        }
        else if (horizontal)
        {
            double x = fracX * _vw;
            t = p.Width <= 0 ? 0 : Math.Clamp((x - p.Left) / p.Width, 0, 1);
        }
        else
        {
            double y = fracY * _vh;
            double along = p.Height <= 0 ? 0 : Math.Clamp((y - p.Top) / p.Height, 0, 1);
            t = minAtFar ? 1 - along : along;
        }
        return _scene.ReversedAxes.Contains(id) ? 1 - t : t;
    }

    [JSInvokable]
    public void OnPan(double dx, double dy)
    {
        if (IsDisposing) return;

        foreach (var id in AxesForMode())
        {
            var (min, max) = CurrentRange(id);
            double span = max - min;
            var (horizontal, minAtFar) = Orientation(id);
            // Dragging moves the data with the pointer, so the range moves against it.
            double delta = horizontal ? -dx * span : (minAtFar ? dy : -dy) * span;
            if (_scene.ReversedAxes.Contains(id)) delta = -delta;
            ApplyRange(id, min + delta, max + delta);
        }
        AfterZoom();
    }

    [JSInvokable]
    public void OnResetZoom()
    {
        if (IsDisposing) return;

        ResetZoom();
    }

    /// <summary>
    /// Invoked when Escape is pressed anywhere on the page while a tooltip the pointer opened is showing. WCAG 1.4.13
    /// asks that content appearing on hover can be dismissed without moving the pointer; the keyboard position, when
    /// the plot has focus, is let go of by the plot's own Escape handler instead.
    /// </summary>
    [JSInvokable]
    public void OnDismissTooltip()
    {
        if (IsDisposing || _hoverAnchor is null || _focusKey is not null) return;
        ClearHover();
        NotifyHover();
        StateHasChanged();
    }

    /// <summary>Clears every zoom/pan override and returns the chart to the full data range.</summary>
    public void ResetZoom()
    {
        if (_state.AxisRanges.Count == 0) return;
        _state.AxisRanges.Clear();
        AfterZoom();
    }

    /// <summary>Zooms an axis to an explicit value range. Pass null to clear that axis's override.</summary>
    public void ZoomTo(string axisId, double? min, double? max)
    {
        if (min is { } lo && max is { } hi && hi > lo) ApplyRange(axisId, lo, hi);
        else _state.AxisRanges.Remove(axisId);
        AfterZoom();
    }

    /// <summary>The visible range of an axis (its zoomed range when zoomed, else the full data range).</summary>
    public (double Min, double Max)? GetAxisRange(string axisId)
        => _scene.AxisRanges.TryGetValue(axisId, out var r) ? r : null;

    // ---- imperative API ----

    /// <summary>
    /// Rebuilds and redraws the chart from its current data and options. The chart builds its scene again when a
    /// render of the page hands it another object, list or count to draw from, so changing the <see cref="Data"/> or
    /// the <see cref="Options"/> in place - editing a value or a color, turning an option on - leaves the chart showing
    /// the old scene until this is called. Appending a point to a live series changes a count, and shows with the
    /// page's next render. Mirrors Chart.js's <c>chart.update()</c>.
    /// </summary>
    public void Refresh()
    {
        _callbackWidths.Clear();
        Recompute();
        StateHasChanged();
    }

    /// <summary>Whether a dataset is currently drawn (neither hidden through the legend nor by
    /// <see cref="BitChartDataset.Hidden"/>).</summary>
    public bool IsDatasetVisible(int datasetIndex)
    {
        if (datasetIndex < 0 || datasetIndex >= _config.Data.Datasets.Count) return false;
        return !_config.Data.Datasets[datasetIndex].Hidden && !_state.IsDatasetHidden(datasetIndex);
    }

    /// <summary>
    /// Shows or hides a dataset, exactly as clicking its legend entry would. A dataset whose
    /// <see cref="BitChartDataset.Hidden"/> is set stays hidden: that is the data's own answer, and
    /// this only drives the chart's own visibility state.
    /// </summary>
    public void SetDatasetVisible(int datasetIndex, bool visible)
    {
        if (datasetIndex < 0 || datasetIndex >= _config.Data.Datasets.Count) return;
        bool changed = visible ? _state.HiddenDatasets.Remove(datasetIndex) : _state.HiddenDatasets.Add(datasetIndex);
        if (!changed) return;
        Refresh();
    }

    /// <summary>Flips a dataset between shown and hidden. Mirrors Chart.js's <c>hide</c>/<c>show</c> pair.</summary>
    public void ToggleDataset(int datasetIndex) => SetDatasetVisible(datasetIndex, !IsDatasetVisible(datasetIndex));

    /// <summary>Whether a data index (a pie/doughnut/polar-area slice) is currently drawn.</summary>
    public bool IsDataIndexVisible(int dataIndex) => !_state.IsIndexHidden(dataIndex);

    /// <summary>
    /// Shows or hides one data index across the chart - the slice-level counterpart of
    /// <see cref="SetDatasetVisible"/>, used by the pie/doughnut/polar-area legend. Mirrors Chart.js's
    /// <c>toggleDataVisibility</c>.
    /// </summary>
    public void SetDataIndexVisible(int dataIndex, bool visible)
    {
        if (dataIndex < 0) return;
        bool changed = visible ? _state.HiddenIndices.Remove(dataIndex) : _state.HiddenIndices.Add(dataIndex);
        if (!changed) return;
        Refresh();
    }

    /// <summary>Flips one data index between shown and hidden.</summary>
    public void ToggleDataIndex(int dataIndex) => SetDataIndexVisible(dataIndex, IsDataIndexVisible(dataIndex) is false);

    /// <summary>Brings back every dataset and data index hidden through the legend or the API.</summary>
    public void ResetVisibility()
    {
        if (_state.HiddenDatasets.Count == 0 && _state.HiddenIndices.Count == 0) return;
        _state.HiddenDatasets.Clear();
        _state.HiddenIndices.Clear();
        Refresh();
    }

    /// <summary>
    /// Stores a new range for an axis, honoring the configured zoom limits so the chart can neither be
    /// zoomed in past <see cref="BitChartZoomOptions.MinRangeFraction"/> nor dragged outside the data.
    /// </summary>
    private void ApplyRange(string id, double min, double max)
    {
        if (double.IsNaN(min) || double.IsNaN(max) || max - min <= 1e-9) return;
        var z = _config.Options.Zoom;
        if (_scene.DataRanges.TryGetValue(id, out var full))
        {
            double fullSpan = full.Max - full.Min;
            if (fullSpan > 0)
            {
                double minSpan = fullSpan * Math.Clamp(z.MinRangeFraction, 0, 1);
                if (minSpan > 0 && max - min < minSpan)
                {
                    double c = (min + max) / 2;
                    min = c - minSpan / 2;
                    max = c + minSpan / 2;
                }
                if (z.LimitToData)
                {
                    double span = Math.Min(max - min, fullSpan);
                    if (min < full.Min) { min = full.Min; max = min + span; }
                    if (max > full.Max) { max = full.Max; min = max - span; }
                    min = Math.Max(min, full.Min);
                    max = Math.Min(max, full.Max);
                    if (max - min <= 1e-9) return;
                }
            }
        }
        _state.AxisRanges[id] = (min, max);
    }

    private void AfterZoom()
    {
        _suppressTransition = true;
        Recompute();
        StateHasChanged();
        if (OnZoomChange.HasDelegate) _ = OnZoomChange.InvokeAsync();
    }

    /// <summary>
    /// The axes a gesture moves. The mode names a direction on screen, not an axis id: X is whatever
    /// runs across the plot, which on a horizontal-bar chart is the value axis and not the one called
    /// "x", and which includes a secondary x axis rather than only the primary one.
    /// </summary>
    private IEnumerable<string> AxesForMode()
    {
        var mode = _config.Options.Zoom.Mode;
        foreach (var id in _scene.ZoomableAxes)
        {
            bool horizontal = Orientation(id).Horizontal;
            if (mode == BitChartZoomMode.X && !horizontal) continue;
            if (mode == BitChartZoomMode.Y && horizontal) continue;
            yield return id;
        }
    }

    private (double Min, double Max) CurrentRange(string id)
    {
        if (_state.AxisRanges.TryGetValue(id, out var r)) return r;
        if (_scene.AxisRanges.TryGetValue(id, out var s)) return s;
        return (0, 1);
    }

    private void Recompute()
    {
        bool circular = _config.Type is BitChartType.Pie or BitChartType.Doughnut
            or BitChartType.PolarArea or BitChartType.Radar;
        double aspect = _config.Options.AspectRatio ?? (circular ? 1 : 2);
        if (aspect <= 0) aspect = 2;

        // Use the measured container width (real pixels → constant font sizes) when responsive,
        // otherwise fall back to a fixed 600-unit virtual space (e.g. during prerender).
        bool responsive = _config.Options.Responsive;
        double basis = responsive && _measuredWidth is { } mw && mw > 0 ? mw : 600;
        _vw = basis;
        if (_config.Options.MaintainAspectRatio)
            _vh = _vw / aspect;
        else
            _vh = responsive && _measuredHeight is { } mh && mh > 0 ? mh : basis / aspect;

        _scene = new BitChartRenderer(_config, _state, _vw, _vh, _instanceId, ActiveStrings) { Rtl = ExplicitRtl ?? _measuredRtl, CallbackWidths = _callbackWidths }.Render();
        _notes = _scene.PluginContext is { } pctx
            ? _config.Options.Plugins.Custom.SelectMany(p => p.Describe(pctx)).Where(n => n.HasValue()).ToList()
            : [];
        RestoreInteraction();

        // Decide whether to (re)play the entry animation. We key off a signature of the data
        // values (not pixel positions), so data changes replay the animation while resize/zoom/pan
        // - which leave the values unchanged - do not.
        long sig = ComputeSignature();
        bool dataChanged = _initialized && sig != _lastSig;
        _lastSig = sig;

        // Entry animation plays on first mount automatically (CSS). On later data changes we bump the
        // key to recreate the group so the animation replays. Resize/zoom/pan keep values unchanged
        // (same signature) so they don't replay.
        if (AnimationEnabled && dataChanged && !_suppressTransition)
            _animKey++;

        _initialized = true;
    }

    /// <summary>
    /// Re-points the hover and keyboard position at the freshly built scene. Every element object is
    /// new after a render, so an active tooltip would otherwise blink out on any re-render the reader
    /// did not ask for - a parent's <c>StateHasChanged</c>, a container resize, a zoom step. The
    /// position is re-found by (dataset, index); when the data it pointed at is gone (hidden through
    /// the legend, say) the interaction is simply dropped. Nothing is raised: no one interacted.
    /// </summary>
    private void RestoreInteraction()
    {
        var anchor = _hoverAnchor;
        bool forceIndex = _hoverForceIndex;
        var focusKey = _focusKey;

        ClearHover();
        _focusIndex = -1;

        if (focusKey is { } fk)
        {
            int at = _scene.Elements.FindIndex(e => e.DatasetIndex == fk.Ds && e.DataIndex == fk.Di);
            if (at >= 0)
            {
                _focusIndex = at;
                var el = _scene.Elements[at];
                BuildHover(el);
                _hoverNodes.Add(FocusOutline(el));
                _liveMessage = Describe(el);
                return;
            }
            _focusKey = null;
            _liveMessage = null;
            // The data being walked is gone - hidden through the legend, or removed. Anyone tracking the
            // active element has to be told, or they keep showing a reading the chart no longer has.
            NotifyHover();
            return;
        }

        if (anchor is not { } a) return;

        if (_scene.Elements.FirstOrDefault(e => e.DatasetIndex == a.Ds && e.DataIndex == a.Di) is { } hovered)
            BuildHover(hovered, forceIndex);
        else
            NotifyHover();
    }

    /// <summary>A cheap signature of the data values driving the chart (changes when data changes).
    /// Animation settings are folded in so that changing duration/easing/stagger replays the entry
    /// animation, giving immediate visual feedback when those options are tweaked.</summary>
    private long ComputeSignature()
    {
        unchecked
        {
            long h = 17;
            h = h * 31 + (int)_config.Type;
            var anim = _config.Options.Animation;
            h = h * 31 + anim.Duration;
            h = h * 31 + (anim.Easing?.GetHashCode() ?? 0);
            h = h * 31 + BitConverter.DoubleToInt64Bits(anim.DelayBetween);
            foreach (var el in _scene.Elements)
            {
                h = h * 31 + el.DatasetIndex;
                h = h * 31 + el.DataIndex;
                h = h * 31 + BitConverter.DoubleToInt64Bits(Math.Round(el.Value, 6));
            }
            return h;
        }
    }

    // ---- hover / interaction (no scene rebuild) ----

    // The handlers of every element and hit band, made once per scene. A lambda written in the markup is a new delegate
    // on every render, which the renderer takes for a new handler: every hover re-registered all of them, ten thousand
    // on a long line, and sent each one to the browser.
    private BitChartScene? _handlersFor;
    private ChartHandlers[] _elementHandlers = [];
    private ChartHandlers[] _bandHandlers = [];

    private sealed class ChartHandlers(Action enter, Action<PointerEventArgs> pointerDown, Func<Task> click)
    {
        public Action Enter { get; } = enter;
        public Action<PointerEventArgs> PointerDown { get; } = pointerDown;
        public Func<Task> Click { get; } = click;
    }

    private void EnsureHandlers()
    {
        if (ReferenceEquals(_handlersFor, _scene)) return;

        _handlersFor = _scene;
        var elements = _scene.Elements;
        _elementHandlers = new ChartHandlers[elements.Count];
        for (int i = 0; i < elements.Count; i++)
        {
            var el = elements[i];
            el.Index = i;
            _elementHandlers[i] = new(() => OnEnter(el), args => OnPointerDownElement(args, el), () => OnClickElement(el));
        }

        var bands = _scene.HitBands;
        _bandHandlers = new ChartHandlers[bands.Count];
        for (int i = 0; i < bands.Count; i++)
        {
            var band = bands[i];
            _bandHandlers[i] = new(() => OnEnterBand(band), args => OnPointerDownBand(args, band), () => OnClickBand(band));
        }
    }

    // ---- layers ----

    // Each layer of the drawing sits behind a gate, which draws it again only when what it shows changed: a hover, a
    // focus, a tooltip or a page rendering with the same inputs draws none of them, where it used to write every hit
    // band, every element and the whole data table again for a tooltip that moved. A scene is a new object each time it
    // is built, so it stands in a state for everything drawn from it; the rest of a state is what a layer reads beside it.
    internal readonly record struct LayerState(BitChartScene Scene, (bool IsDataIndex, int Index)? Highlight);

    internal readonly record struct BandsState(BitChartScene Scene, bool Clickable);

    internal readonly record struct ElementsState(BitChartScene Scene, int Start, (bool IsDataIndex, int Index)? Highlight, bool Clickable, int ActiveVersion);

    internal readonly record struct TableState(BitChartScene Scene, BitChartStrings Strings, string Caption, int MaxRows, int MaxColumns);

    // The elements are gated in runs, since the ones a hover activates carry a class of their own: only the runs they are
    // in are drawn again. A gate per element would cost a component for each, which is more than it saves.
    private const int ELEMENTS_PER_GATE = 64;

    private RenderFragment BackgroundLayer => BitItemGate.Render(new LayerState(_scene, null), RenderBackground);

    private RenderFragment BandsLayer => BitItemGate.Render(new BandsState(_scene, IsClickable), RenderBands);

    private RenderFragment SeriesLayer => BitItemGate.Render(new LayerState(_scene, _legendHighlight), RenderSeries);

    private RenderFragment ForegroundLayer => BitItemGate.Render(new LayerState(_scene, _legendHighlight), RenderForeground);

    private RenderFragment DataTableLayer => BitItemGate.Render(new TableState(_scene, ActiveStrings, TableCaption, MaxTableRows, MaxTableColumns), RenderDataTable);

    private RenderFragment ElementsLayer(int start)
        => BitItemGate.Render(new ElementsState(_scene, start, _legendHighlight, IsClickable, _activeVersions[start / ELEMENTS_PER_GATE]), RenderElements);

    // How many times the active elements of each run changed, and the elements the runs were last drawn with as active.
    private int[] _activeVersions = [];
    private BitChartScene? _activeVersionsFor;
    private readonly HashSet<BitChartDataElement> _drawnActive = [];

    // Called as the chart renders, ahead of its elements.
    private void UpdateActiveVersions()
    {
        if (ReferenceEquals(_activeVersionsFor, _scene) is false)
        {
            // Another scene draws every run again as it is.
            _activeVersionsFor = _scene;
            _activeVersions = new int[(_scene.Elements.Count + ELEMENTS_PER_GATE - 1) / ELEMENTS_PER_GATE];
        }
        else
        {
            foreach (var el in _drawnActive)
            {
                if (_active.Contains(el) is false) _activeVersions[el.Index / ELEMENTS_PER_GATE]++;
            }
            if (_active.Count > 0)
            {
                foreach (var el in _active)
                {
                    if (_drawnActive.Contains(el) is false) _activeVersions[el.Index / ELEMENTS_PER_GATE]++;
                }
            }
        }

        _drawnActive.Clear();
        _drawnActive.UnionWith(_active);
    }

    private void OnEnter(BitChartDataElement e)
    {
        if (Disabled || Loading) return;
        BuildHover(e);
        NotifyHover();
    }

    /// <summary>
    /// Hovering the empty part of the plot activates the whole index under the pointer, which is what
    /// makes lines drawn without markers - and thin bars - reachable.
    /// </summary>
    private void OnEnterBand(BitChartHitBand band)
    {
        if (Disabled || Loading || RepresentativeOf(band) is not { } rep) return;
        BuildHover(rep, forceIndexGroup: true);
        NotifyHover();
    }

    /// <summary>The element a band stands for: the first one at that index.</summary>
    private BitChartDataElement? RepresentativeOf(BitChartHitBand band)
        => _scene.Elements.FirstOrDefault(el => el.DataIndex == band.DataIndex);

    /// <summary>
    /// Clicking the plate between the elements reports the index under the pointer, matching what
    /// hovering there already does - with non-intersecting interaction the whole plot is the target,
    /// so a click that lands beside a thin line should not be silently dropped.
    /// </summary>
    private async Task OnClickBand(BitChartHitBand band)
    {
        if (RepresentativeOf(band) is { } rep) await OnClickElement(rep);
    }

    private void OnLeave()
    {
        ClearHover();
        NotifyHover();
    }

    /// <summary>
    /// A touch screen never hovers, so a tap has to do the work <c>mouseenter</c> does with a mouse.
    /// Only non-mouse pointers are handled: a mouse has already hovered by the time it presses, and
    /// re-running the hover there would rebuild the tooltip twice for one click.
    /// </summary>
    private void OnPointerDownElement(PointerEventArgs args, BitChartDataElement e)
    {
        if (IsMouse(args)) return;
        OnEnter(e);
    }

    private void OnPointerDownBand(PointerEventArgs args, BitChartHitBand band)
    {
        if (IsMouse(args)) return;
        OnEnterBand(band);
    }

    private static bool IsMouse(PointerEventArgs args)
        => string.IsNullOrEmpty(args.PointerType) || args.PointerType == "mouse";

    private void OnBlur()
    {
        if (_focusIndex < 0) return;
        _focusIndex = -1;
        _focusKey = null;
        ClearHover();
        _liveMessage = null;
        NotifyHover();
    }

    private void NotifyHover()
    {
        if (OnElementHover.HasDelegate) _ = OnElementHover.InvokeAsync(_tooltipContext);
    }

    private void ClearHover()
    {
        _active.Clear();
        _activeTooltip = null;
        _tooltipContext = null;
        _hoverNodes.Clear();
        _hoverAnchor = null;
    }

    private void BuildHover(BitChartDataElement e, bool forceIndexGroup = false)
    {
        _active.Clear();
        _hoverNodes.Clear();
        _hoverAnchor = (e.DatasetIndex, e.DataIndex);
        _hoverForceIndex = forceIndexGroup;
        var tip = _config.Options.Plugins.Tooltip;
        var mode = tip.Mode ?? _config.Options.Interaction.Mode;

        // Whether the active elements are the ones of the hovered index.
        bool byIndex = !_scene.IsRadialOrCircular && mode != BitChartInteractionMode.Dataset
            && (forceIndexGroup || mode is BitChartInteractionMode.Index or BitChartInteractionMode.X or BitChartInteractionMode.Y);
        IEnumerable<BitChartDataElement> group = byIndex
            ? _scene.Elements.Where(x => x.DataIndex == e.DataIndex)
            : mode == BitChartInteractionMode.Dataset
                ? _scene.Elements.Where(x => x.DatasetIndex == e.DatasetIndex)
                : new[] { e };

        foreach (var el in group) _active.Add(el);

        // Combined tooltip.
        var combined = new BitChartTooltipInfo
        {
            Title = e.Tooltip.Title,
            AnchorX = e.Tooltip.AnchorX,
            AnchorY = e.Tooltip.AnchorY
        };
        var ordered = _active.OrderBy(a => a.DatasetIndex).ToList();

        // ---- Tooltip callbacks (title / body extras / footer / label color) + filter/sort ----
        var cb = tip.Callbacks;
        var items = ordered.Select(a => new BitChartTooltipItemContext
        {
            DatasetIndex = a.DatasetIndex,
            DataIndex = a.DataIndex,
            DatasetLabel = a.SeriesLabel,
            Label = a.Tooltip.Title,
            Value = a.Value,
            Color = a.Tooltip.Items.FirstOrDefault()?.Color ?? "#000",
            FormattedValue = a.Tooltip.Items.FirstOrDefault()?.Text ?? ""
        }).ToList();

        if (tip.Filter is { } filter)
        {
            for (int i = items.Count - 1; i >= 0; i--)
                if (!filter(items[i])) { items.RemoveAt(i); ordered.RemoveAt(i); }

            // A filtered-out item is not part of the hover any more: the active set is what the
            // Average positioner reads and what paints the active class, so it is trimmed too.
            if (ordered.Count != _active.Count)
            {
                _active.Clear();
                foreach (var el in ordered) _active.Add(el);
            }
        }

        if (tip.ItemSort is { } sort)
        {
            var pairs = items.Zip(ordered).ToList();
            pairs.Sort((a, b) => sort(a.First, b.First));
            items = pairs.Select(p => p.First).ToList();
            ordered = pairs.Select(p => p.Second).ToList();
        }

        foreach (var el in ordered)
            combined.Items.AddRange(el.Tooltip.Items);

        if (cb.Title?.Invoke(items) is { } titleText) combined.Title = titleText;
        if (cb.BeforeBody?.Invoke(items) is { } bb) combined.BeforeBody.AddRange(bb.Split('\n'));
        if (cb.AfterBody?.Invoke(items) is { } ab) combined.AfterBody.AddRange(ab.Split('\n'));
        if (cb.Footer?.Invoke(items) is { } ft) combined.Footer.AddRange(ft.Split('\n'));
        if (cb.LabelColor is not null)
            for (int i = 0; i < combined.Items.Count && i < items.Count; i++)
                if (cb.LabelColor(items[i]) is { } lc) combined.Items[i].Color = lc;

        // Where the hovered element stands along the index axis (IndexPosition): the place of its index's tick, which
        // every element of the index shares however it is drawn - a bar in its slot beside it - or, for a point placed
        // by its own x, that x. It is kept inside the plot: a zoomed or panned axis can put the place of an index outside
        // it while some of the index's bars still show.
        bool horizontalIndex = _config.Options.IndexAxis == BitChartIndexAxis.Y && !_scene.IsRadialOrCircular;
        double? indexAt = null;
        if (!_scene.IsRadialOrCircular && _scene.PlotArea is { } plot)
            indexAt = horizontalIndex
                ? Math.Clamp(e.IndexPosition, plot.Top, plot.Bottom)
                : Math.Clamp(e.IndexPosition, plot.Left, plot.Right);

        // Positioner. Averaging runs along the axis the active items share - the index axis - so on a
        // horizontal-bar chart that is the vertical one, and the tooltip is put beside the group rather
        // than in the middle of it. The elements of one index share its place there, so the tooltip points
        // at it - at the crosshair - rather than at the average of their slots, which uneven stacks or
        // skipped nulls pull to one side.
        if (tip.Position == BitChartTooltipPositioner.Average && _active.Count > 0)
        {
            double? along = byIndex ? indexAt : null;
            if (horizontalIndex)
            {
                combined.AnchorX = _active.Max(a => a.Tooltip.AnchorX);
                combined.AnchorY = along ?? _active.Average(a => a.CenterY);
            }
            else
            {
                combined.AnchorX = along ?? _active.Average(a => a.CenterX);
                combined.AnchorY = _active.Min(a => a.Tooltip.AnchorY);
            }
        }
        _activeTooltip = combined;

        // Context for a custom template.
        _tooltipContext = new BitChartTooltipContext
        {
            Title = combined.Title,
            Points = ordered.Select(a => new BitChartTooltipPoint
            {
                DatasetIndex = a.DatasetIndex,
                DataIndex = a.DataIndex,
                Label = a.SeriesLabel,
                Value = a.Value,
                Color = a.Tooltip.Items.FirstOrDefault()?.Color ?? "#000",
                FormattedValue = a.Tooltip.Items.FirstOrDefault()?.Text ?? ""
            }).ToList()
        };

        // Crosshair for index-style highlighting, which marks the hovered index rather than the hovered element: a bar
        // of a group sits beside its index, so following the bar would move the line and its chip from bar to bar while
        // the active index stays the same. Only the interaction along the index axis - X on a vertical chart, Y on a
        // horizontal one - is index-style; the other runs across the values.
        var interaction = _config.Options.Interaction;
        var alongIndex = horizontalIndex ? BitChartInteractionMode.Y : BitChartInteractionMode.X;
        bool indexMode = forceIndexGroup || mode == BitChartInteractionMode.Index || mode == alongIndex;
        if (indexMode && indexAt is { } at && interaction.Crosshair && _scene.PlotArea is { } pa)
        {
            _hoverNodes.Add(horizontalIndex
                ? new BitChartSvgLine
                {
                    X1 = pa.Left, Y1 = at, X2 = pa.Right, Y2 = at,
                    Stroke = interaction.CrosshairColor, StrokeWidth = 1, Dash = "4,3"
                }
                : new BitChartSvgLine
                {
                    X1 = at, Y1 = pa.Top, X2 = at, Y2 = pa.Bottom,
                    Stroke = interaction.CrosshairColor, StrokeWidth = 1, Dash = "4,3"
                });

            // The chip reads the index axis where the line meets it - a category, or an x value - which is not always
            // the tooltip's title: a scatter point is titled with its series.
            if (interaction.CrosshairLabel && e.IndexLabel is { Length: > 0 } indexLabel)
                AddCrosshairLabel(indexLabel, at, pa, horizontalIndex);
        }

        // The renderer precomputed each element's hover appearance, so highlighting costs no re-layout.
        foreach (var el in ordered)
            if (el.HoverShape is { } hs)
                _hoverNodes.Add(hs);
    }

    /// <summary>
    /// Draws the active index in a chip where the crosshair meets the index axis. It reuses the tooltip
    /// colors so the two read as one piece of chrome, and is clamped into the plot so it cannot spill
    /// out at either end. <paramref name="at"/> is the crosshair's position along the index axis.
    /// </summary>
    private void AddCrosshairLabel(string text, double at, BitChartArea pa, bool horizontalIndex)
    {
        var t = _config.Options.Plugins.Tooltip;
        double fontSize = t.BodyFont.Size;
        double w = BitChartTextMeasure.Width(text, fontSize) + 10;
        double h = fontSize + 6;

        double cx, cy;
        if (horizontalIndex)
        {
            // A chip wider or taller than the room it is clamped into would leave Math.Clamp with a
            // minimum above its maximum, so each upper bound is held at or above its lower one.
            cx = Math.Clamp(pa.Left - w / 2 - 4, w / 2, Math.Max(w / 2, _vw - w / 2));
            cy = Math.Clamp(at, pa.Top + h / 2, Math.Max(pa.Top + h / 2, pa.Bottom - h / 2));
        }
        else
        {
            cx = Math.Clamp(at, pa.Left + w / 2, Math.Max(pa.Left + w / 2, pa.Right - w / 2));
            cy = Math.Min(pa.Bottom + h / 2 + 3, _vh - h / 2);
        }

        _hoverNodes.Add(new BitChartSvgRect
        {
            X = cx - w / 2, Y = cy - h / 2, Width = w, Height = h,
            Rx = 3, Fill = t.BackgroundColor
        });
        _hoverNodes.Add(new BitChartSvgText
        {
            X = cx, Y = cy, Text = text, Fill = t.TitleColor,
            FontFamily = t.BodyFont.Family, FontSize = fontSize,
            Anchor = "middle", Baseline = "central"
        });
    }

    private async Task OnClickElement(BitChartDataElement e)
    {
        if (Disabled is false && OnElementClick.HasDelegate)
            await OnElementClick.InvokeAsync((e.DatasetIndex, e.DataIndex));
    }

    // ---- keyboard navigation ----

    private async Task OnKeyDown(KeyboardEventArgs e)
    {
        // IsNavigable holds an empty chart back as well, so EscapeClaim, which goes by it too, never claims a key
        // this handler then ignores.
        if (IsNavigable is false) return;
        int n = _scene.Elements.Count;
        switch (e.Key)
        {
            // Left/right walk the series the reader is on; up/down step between the series at the same
            // category, which is how a multi-series chart is actually compared.
            case "ArrowRight":
                MoveWithinSeries(1);
                break;
            case "ArrowLeft":
                MoveWithinSeries(-1);
                break;
            case "ArrowDown":
                MoveAcrossSeries(1);
                break;
            case "ArrowUp":
                MoveAcrossSeries(-1);
                break;
            case "Home":
                SetFocus(0);
                break;
            case "End":
                SetFocus(n - 1);
                break;
            case "Enter":
            case " ":
                if (_focusIndex >= 0) await OnClickElement(_scene.Elements[_focusIndex]);
                break;
            // Zoom is otherwise a pointer gesture only, so the keyboard gets its own way in: plus and minus zoom
            // around the element the reader is on (the middle of the plot before they are on one), 0 resets.
            // Ctrl/Meta/Alt with these keys is the browser's own page zoom, which is left to the browser alone;
            // Shift is not checked, since it is how "+" and "_" are typed on most layouts.
            case "+" or "=" when IsKeyboardZoomable && IsPlainKey(e):
                ZoomFromKeyboard(zoomIn: true);
                break;
            case "-" or "_" when IsKeyboardZoomable && IsPlainKey(e):
                ZoomFromKeyboard(zoomIn: false);
                break;
            case "0" when IsKeyboardZoomable && IsPlainKey(e):
                ResetZoom();
                break;
            // Only the plain key, the one the plot claims (EscapeClaim): an Escape with a modifier is the
            // surrounding surface's.
            case "Escape" when e.IsPlainEscape() && ReleasesOnEscape:
                _focusIndex = -1;
                _focusKey = null;
                ClearHover();
                _liveMessage = null;
                NotifyHover();
                break;
        }
    }

    private bool IsKeyboardZoomable => _config.Options.Zoom.Enabled && Disabled is false && _scene.IsRadialOrCircular is false;

    // Whether Escape on the plot has anything to let go of, the one rule OnKeyDown and EscapeClaim both go by: the
    // keyboard position (with the live message describing it), or a tooltip the pointer opened. With neither there
    // is nothing for the press to do, and it is left to whatever the chart sits in.
    private bool ReleasesOnEscape => _focusIndex >= 0 || _hoverAnchor is not null;

    // When OnKeyDown acts on Escape, written onto the plot's svg for Utils.claimEscape: read off the same state it
    // decides on, so the press that lets go of the keyboard position or the tooltip is the chart's alone, and a
    // dialog the chart sits in closes on the next one.
    private string? EscapeClaim => IsNavigable && ReleasesOnEscape ? "claim" : null;

    private static bool IsPlainKey(KeyboardEventArgs e) => e.CtrlKey is false && e.MetaKey is false && e.AltKey is false;

    private void ZoomFromKeyboard(bool zoomIn)
    {
        double fx = 0.5, fy = 0.5;
        if (_focusIndex >= 0 && _focusIndex < _scene.Elements.Count && _vw > 0 && _vh > 0)
        {
            var el = _scene.Elements[_focusIndex];
            fx = el.CenterX / _vw;
            fy = el.CenterY / _vh;
        }
        OnWheelZoom(fx, fy, zoomIn ? -1 : 1);
    }

    /// <summary>Steps to the next/previous element of the series the reader is currently on, wrapping
    /// within it. With nothing focused yet it enters the chart at the appropriate end.</summary>
    private void MoveWithinSeries(int dir)
    {
        int n = _scene.Elements.Count;
        if (_focusIndex < 0 || _focusIndex >= n) { SetFocus(dir > 0 ? 0 : n - 1); return; }

        int current = _scene.Elements[_focusIndex].DatasetIndex;
        var series = new List<int>();
        for (int i = 0; i < n; i++)
            if (_scene.Elements[i].DatasetIndex == current) series.Add(i);

        int at = series.IndexOf(_focusIndex);
        if (at < 0) { SetFocus((_focusIndex + dir + n) % n); return; }
        SetFocus(series[(at + dir + series.Count) % series.Count]);
    }

    /// <summary>
    /// Steps to the neighbouring series at the same category. When that series has nothing at this
    /// category - a null, or a shorter series - the nearest category it does have is taken, so the keys
    /// never dead-end. A chart of one series has nothing to step between, so the vertical keys keep
    /// walking the data instead of doing nothing.
    /// </summary>
    private void MoveAcrossSeries(int dir)
    {
        int n = _scene.Elements.Count;
        if (_focusIndex < 0 || _focusIndex >= n) { SetFocus(dir > 0 ? 0 : n - 1); return; }

        var current = _scene.Elements[_focusIndex];
        var datasets = _scene.Elements.Select(x => x.DatasetIndex).Distinct().OrderBy(i => i).ToList();
        if (datasets.Count < 2) { MoveWithinSeries(dir); return; }

        int at = datasets.IndexOf(current.DatasetIndex);
        int target = datasets[(at + dir + datasets.Count) % datasets.Count];

        int best = -1, bestDistance = int.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var el = _scene.Elements[i];
            if (el.DatasetIndex != target) continue;
            int distance = Math.Abs(el.DataIndex - current.DataIndex);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = i;
        }

        if (best >= 0) SetFocus(best);
    }

    private void SetFocus(int i)
    {
        _focusIndex = i;
        var el = _scene.Elements[i];
        _focusKey = (el.DatasetIndex, el.DataIndex);
        BuildHover(el);
        _hoverNodes.Add(FocusOutline(el));
        _liveMessage = Describe(el);
        NotifyHover();
    }

    /// <summary>
    /// The ring drawn around the keyboard position. It traces the element's own outline rather than a
    /// stand-in shape: a rounded bar and an arc are both paths, and a circle around an arc's centroid
    /// would sit inside the ring it is supposed to be marking. Its color is the stylesheet's (.bit-cht-focus-ring).
    /// </summary>
    private static BitChartSvgNode FocusOutline(BitChartDataElement el) => el.Shape switch
    {
        BitChartSvgRect r => new BitChartSvgRect { X = r.X - 2, Y = r.Y - 2, Width = r.Width + 4, Height = r.Height + 4, Fill = "none", StrokeWidth = 2, CssClass = "bit-cht-focus-ring" },
        BitChartSvgCircle c => new BitChartSvgCircle { Cx = c.Cx, Cy = c.Cy, R = c.R + 5, Fill = "none", StrokeWidth = 2, CssClass = "bit-cht-focus-ring" },
        BitChartSvgPath p => new BitChartSvgPath { D = p.D, Fill = "none", StrokeWidth = 2, CssClass = "bit-cht-focus-ring" },
        BitChartSvgPolygon poly => new BitChartSvgPolygon { Points = [.. poly.Points], Closed = poly.Closed, Fill = "none", StrokeWidth = 2, CssClass = "bit-cht-focus-ring" },
        _ => new BitChartSvgCircle { Cx = el.CenterX, Cy = el.CenterY, R = 8, Fill = "none", StrokeWidth = 2, CssClass = "bit-cht-focus-ring" }
    };

    /// <summary>
    /// What the live region says about the focused element. The position is included because a reader
    /// stepping through the data has no other way to tell how far along they are, and it is counted
    /// within the series - the run the left/right keys actually walk. Which series they are on is
    /// announced only when there is more than one to be on.
    /// </summary>
    private string Describe(BitChartDataElement el)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(el.Tooltip.Title)) parts.Add(el.Tooltip.Title!);
        foreach (var item in el.Tooltip.Items) parts.Add(item.Text);

        var series = _scene.Elements.Where(x => x.DatasetIndex == el.DatasetIndex).ToList();
        int at = series.IndexOf(el);
        parts.Add(BitChartStrings.Format(Culture, ActiveStrings.PositionFormat, at < 0 ? 1 : at + 1, series.Count));

        var datasets = _scene.Elements.Select(x => x.DatasetIndex).Distinct().OrderBy(i => i).ToList();
        if (datasets.Count > 1)
            parts.Add(BitChartStrings.Format(Culture, ActiveStrings.SeriesPositionFormat, datasets.IndexOf(el.DatasetIndex) + 1, datasets.Count));

        return string.Join(", ", parts);
    }

    private async Task ToggleLegend(BitChartLegendItemModel item)
    {
        if (Disabled) return;
        if (OnLegendItemClick.HasDelegate) await OnLegendItemClick.InvokeAsync(item);
        if (_scene.Legend is null || !_scene.Legend.OnClickToggle) return;
        if (item.IsDataIndex)
        {
            if (!_state.HiddenIndices.Add(item.Index)) _state.HiddenIndices.Remove(item.Index);
        }
        else
        {
            if (!_state.HiddenDatasets.Add(item.Index)) _state.HiddenDatasets.Remove(item.Index);
        }
        Recompute();
    }

    // ---- view helpers ----

    private string ViewBox => $"0 0 {BitChartSvg.N(_vw)} {BitChartSvg.N(_vh)}";

    private string TableId => $"{_instanceId}-table";

    private string HintId => $"{_instanceId}-hint";

    private string DescriptionId => $"{_instanceId}-desc";

    private string NotesId => $"{_instanceId}-notes";

    /// <summary>The hidden sentence naming what the plugins drew: annotations, labeled trend lines, a center text.</summary>
    private string? NotesText => _notes.Count == 0 ? null : BitChartStrings.Format(Culture, ActiveStrings.NotesFormat, string.Join("; ", _notes));

    /// <summary>True when the keyboard hint is worth rendering: there is data to walk and text to say it with.</summary>
    private bool ShowNavigationHint => !string.IsNullOrWhiteSpace(NavigationHint) && IsNavigable;

    /// <summary>The navigation hint, with the zoom keys named while zooming is something the keyboard can do.</summary>
    private string? NavigationHintText => IsKeyboardZoomable && ZoomHint.HasValue() ? $"{NavigationHint} {ZoomHint}" : NavigationHint;

    /// <summary>
    /// What the chart points its <c>aria-describedby</c> at: the <see cref="Description"/>, what the plugins drew, and
    /// the how-to-navigate sentence, in that order - what the chart says before how to walk it - and null with none
    /// of them. The data table is deliberately not part of it - a description is read as one flat string every time
    /// the chart takes focus, which turns a table of hundreds of cells into minutes of speech - and is instead a real
    /// table right after the chart, which a screen reader can browse cell by cell, or skip.
    /// </summary>
    private string? DescribedBy
    {
        get
        {
            var ids = new List<string>(3);
            if (Description.HasValue()) ids.Add(DescriptionId);
            if (NotesText is not null) ids.Add(NotesId);
            if (ShowNavigationHint) ids.Add(HintId);
            return ids.Count == 0 ? null : string.Join(' ', ids);
        }
    }

    /// <summary>
    /// The plot is an application while the keyboard can walk it: that is what makes a screen reader in browse mode
    /// hand the arrow keys to the chart instead of keeping them for its own reading cursor. With nothing to walk it
    /// is the picture it looks like.
    /// </summary>
    private string SvgRole => IsNavigable ? "application" : "img";

    /// <summary>Whether the plot is a tab stop the arrow keys can walk: it has data and it takes input.</summary>
    private bool IsNavigable => _scene.Elements.Count > 0 && Disabled is false && Loading is false;

    /// <summary>The strings in use: the ones given, or the English defaults.</summary>
    private BitChartStrings ActiveStrings => Strings ?? BitChartStrings.Default;

    /// <summary>Whether the empty state is shown: there is nothing to draw and nothing is still on its way.</summary>
    private bool ShowEmpty => _scene.IsEmpty && Loading is false;

    private string? ClipId => _scene.PlotArea is null ? null : $"{_instanceId}-clip";
    private string? ClipRef => ClipId is null ? null : $"url(#{ClipId})";

    private CultureInfo Culture => _config.Options.Culture ?? CultureInfo.InvariantCulture;

    private string Fmt(double v) => v.ToString(Culture);

    /// <summary>
    /// One cell of the screen-reader table. The tooltip names an error interval beside the value, so the
    /// table - which is what a reader has instead of the tooltip - has to name it too.
    /// </summary>
    private string CellText(BitChartDataset ds, int dataIndex)
    {
        if (dataIndex >= ds.Data.Count || ds.Data[dataIndex] is not { } value) return "";
        string text = Fmt(value);
        if (ds.ErrorData is not { } errors || dataIndex >= errors.Count || errors[dataIndex] is not { } e) return text;

        double minus = Math.Abs(e.Minus), plus = Math.Abs(e.Plus);
        if (minus <= 0 && plus <= 0) return text;
        return e.IsSymmetric ? $"{text} ±{Fmt(plus)}" : $"{text} +{Fmt(plus)}/-{Fmt(minus)}";
    }

    private bool AnimationEnabled => _config.Options.Animation.Animate;

    /// <summary>
    /// Entry animations run on first mount (pure CSS, no JS dependency) and replay on data change.
    /// </summary>
    private bool CanAnimate => AnimationEnabled;

    /// <summary>
    /// True when a positive per-element delay is configured: each data element animates in sequence
    /// rather than the whole data group animating as one unit. Not used for radial/circular charts.
    /// </summary>
    private bool Staggered => CanAnimate && _config.Options.Animation.DelayBetween > 0 && !_scene.IsRadialOrCircular;

    /// <summary>
    /// True when the line/area series should draw on progressively (stroke reveal left to right)
    /// with points appearing in sequence. Driven by <see cref="BitChartAnimationOptions.Progressive"/>
    /// and only set by the renderer for line/area charts.
    /// </summary>
    private bool ProgressiveDraw => CanAnimate && _scene.ProgressiveDraw;

    private string DataGroupClass
    {
        get
        {
            if (!CanAnimate) return "bit-cht-data";
            // Progressive draw: points reveal individually (per-element delay tied to x position),
            // so the group itself carries no animation.
            if (ProgressiveDraw) return "bit-cht-data";
            // When staggering, the individual elements animate (with per-element delays) instead of
            // the whole group, so the group itself carries no animation.
            if (Staggered) return "bit-cht-data";
            if (_scene.IsRadialOrCircular)
                return "bit-cht-data bit-cht-anim bit-cht-anim-grow";
            // Bars grow from the baseline as a size change, in the correct direction for the orientation.
            if (_scene.HasBars)
                return _scene.HorizontalBars ? "bit-cht-data bit-cht-anim bit-cht-anim-bars-h" : "bit-cht-data bit-cht-anim bit-cht-anim-bars-v";
            // Line/scatter points rise in.
            return "bit-cht-data bit-cht-anim bit-cht-anim-rise";
        }
    }

    /// <summary>
    /// Inline transform-origin for the data group's entry animation. For bars we pin the origin to the
    /// value-axis baseline (in view-box pixels) so the group scales out of the axis line instead of the
    /// bottom/left edge of the SVG. The animation itself stays on the keyed group, which is what makes
    /// it replay reliably on both reload and SPA navigation.
    /// </summary>
    private string? DataGroupStyle
    {
        get
        {
            if (!CanAnimate || Staggered || !_scene.HasBars) return null;
            // scaleY uses only the y-origin (vertical bars); scaleX only the x-origin (horizontal bars).
            return _scene.HorizontalBars
                ? $"transform-origin:{BitChartSvg.N(_scene.BarBaseline)}px 0px"
                : $"transform-origin:0px {BitChartSvg.N(_scene.BarBaseline)}px";
        }
    }

    /// <summary>Class for the series (line/area) group - animates with the same proven group mechanism.
    /// Radial/circular charts (e.g. radar) grow from the center so the web matches its joint points.</summary>
    private string SeriesGroupClass =>
        CanAnimate
            ? ProgressiveDraw
                // The stroke draws itself on (bit-cht-draw) and fills fade in, both at the path level,
                // so the group must not also rise.
                ? "bit-cht-series"
                : _scene.IsRadialOrCircular
                    ? "bit-cht-series bit-cht-anim bit-cht-anim-grow"
                    : "bit-cht-series bit-cht-anim bit-cht-anim-rise"
            : "bit-cht-series";

    /// <summary>
    /// The legend item the pointer or the keyboard is on, whose series the chart brings forward. Kept as what the item
    /// stands for rather than the item itself, since a rebuild replaces every legend item object.
    /// </summary>
    private (bool IsDataIndex, int Index)? _legendHighlight;

    // An entry the pointer or the focus enters or leaves renders the chart only when the highlight changes: a legend that
    // does not highlight on hover drew the whole chart again for every pass of the pointer over it.
    private void HighlightLegendItem(BitChartLegendItemModel item)
    {
        (bool, int)? highlight = Disabled || Loading || _scene.Legend is not { HighlightOnHover: true } || item.Hidden
            ? _legendHighlight
            : (item.IsDataIndex, item.Index);
        if (highlight == _legendHighlight)
        {
            SkipEventRender();
            return;
        }
        _legendHighlight = highlight;
    }

    private void ClearLegendHighlight()
    {
        if (_legendHighlight is null)
        {
            SkipEventRender();
            return;
        }
        _legendHighlight = null;
    }

    /// <summary>
    /// Whether a part of the drawing is faded behind the highlighted legend item: it belongs to another dataset - or,
    /// for a legend of slices, to another data index. Nothing fades while the highlighted one is not drawn.
    /// </summary>
    private bool IsDimmed(int? datasetIndex, int? dataIndex)
    {
        if (_legendHighlight is not { } h) return false;
        if (h.IsDataIndex)
            return dataIndex is { } di && di != h.Index && IsDataIndexVisible(h.Index);
        return datasetIndex is { } ds && ds != h.Index && IsDatasetVisible(h.Index);
    }

    private string? SeriesNodeClass(BitChartSvgNode node) => IsDimmed(node.DatasetIndex, node.DataIndex) ? "bit-cht-dim" : null;

    private string ElementClass(BitChartDataElement el)
    {
        string c = "bit-cht-el";
        if (IsDimmed(el.DatasetIndex, el.DataIndex)) c += " bit-cht-dim";
        // A state hook only: the active look itself is the precomputed hover shape drawn over the
        // element, so the class carries no rule of its own and is there for consumers to style.
        if (IsActive(el)) c += " bit-cht-active";
        if (ProgressiveDraw)
        {
            // Each point pops in as the drawing stroke reaches it (delay set in ElementStyle).
            c += " bit-cht-el-anim bit-cht-el-rise";
        }
        else if (Staggered)
        {
            // Bars reuse the proven view-box scaling classes (with an explicit per-element pixel
            // transform-origin set in ElementStyle); points/markers rise in via the fill-box class.
            c += _scene.HasBars
                ? _scene.HorizontalBars ? " bit-cht-anim bit-cht-anim-bars-h" : " bit-cht-anim bit-cht-anim-bars-v"
                : " bit-cht-el-anim bit-cht-el-rise";
        }
        return c;
    }

    private string ElementStyle(int index)
    {
        string cursor = IsClickable ? "cursor:pointer" : "cursor:default";
        if (ProgressiveDraw)
        {
            // Reveal each point in time with the stroke as it sweeps left to right. The delay is tied
            // to the point's horizontal position within the plot area so points and line stay in sync.
            double dur = _config.Options.Animation.Duration;
            double elDur = Math.Min(250, dur * 0.4);
            double frac = 0;
            if (_scene.PlotArea is { Width: > 0 } pa)
                frac = Math.Clamp((_scene.Elements[index].CenterX - pa.Left) / pa.Width, 0, 1);
            double pDelay = frac * Math.Max(0, dur - elDur);
            // Handed to the stylesheet as tokens rather than written into the animation, so it can scale them by
            // the shared motion factor and the reduced motion preference collapse them along with the rest.
            return $"{cursor};--bit-cht-el-del-full:{BitChartSvg.N(pDelay)}ms;--bit-cht-el-dur-full:{BitChartSvg.N(elDur)}ms";
        }

        if (!Staggered) return cursor;
        double delay = index * _config.Options.Animation.DelayBetween;
        string s = $"{cursor};--bit-cht-el-del-full:{BitChartSvg.N(delay)}ms";
        if (_scene.HasBars)
        {
            // bit-cht-anim-bars-* use transform-box: view-box, so the origin must be given in view-box
            // pixels pinned to the value-axis baseline (matching the non-staggered group behaviour).
            var el = _scene.Elements[index];
            s += _scene.HorizontalBars
                ? $";transform-origin:{BitChartSvg.N(_scene.BarBaseline)}px {BitChartSvg.N(el.CenterY)}px"
                : $";transform-origin:{BitChartSvg.N(el.CenterX)}px {BitChartSvg.N(_scene.BarBaseline)}px";
        }
        return s;
    }

    // The duration is handed to the stylesheet as the -full token rather than written into the animations directly,
    // so the stylesheet can still scale it by the shared motion factor and the reduced motion preference collapse it
    // (an inline duration would be out of reach of the motion tokens).
    private string AnimStyle => _config.Options.Animation.Easing.HasValue()
        ? $"--bit-cht-dur-full:{_config.Options.Animation.Duration}ms;--bit-cht-ease:{_config.Options.Animation.Easing}"
        : $"--bit-cht-dur-full:{_config.Options.Animation.Duration}ms";

    /// <summary>Whether a click on the data does anything, which is what the pointer cursor promises.</summary>
    private bool IsClickable => Disabled is false && OnElementClick.HasDelegate;

    /// <summary>
    /// The tab stop of the plot: present while there is data to walk and the chart takes input, and then
    /// at the position <see cref="BitComponentBase.TabIndex"/> asks for.
    /// </summary>
    private string SvgTabIndex => IsNavigable ? TabIndex ?? "0" : "-1";

    /// <summary>
    /// Whether the legend items are buttons. They are while clicking one does something - the default
    /// toggle or a handler of the page's own - and plain labels otherwise, so a reader is not offered a
    /// control that does nothing.
    /// </summary>
    private bool IsLegendInteractive(BitChartLegendModel legend) => legend.OnClickToggle || OnLegendItemClick.HasDelegate;

    private bool IsActive(BitChartDataElement e) => _active.Count > 0 && _active.Contains(e);

    /// <summary>
    /// Places the tooltip above its anchor and keeps the whole box inside the plot: it flips below when
    /// there is no room above, and slides horizontally so it never spills out of (and gets clipped by)
    /// the chart container. The caret follows the anchor so it keeps pointing at the data.
    /// </summary>
    private (string Style, string CaretStyle) TooltipPlacement(BitChartTooltipInfo tt)
    {
        var t = _config.Options.Plugins.Tooltip;
        double caret = t.Caret ? t.CaretSize : 0;
        double gap = caret + 4;

        // Estimated box size: the tooltip is measured from its own text because the browser layout is
        // not available on the server, and this only needs to be good enough to pick a side.
        double fontW = t.BodyFont.Size;
        double width = 0;
        if (!string.IsNullOrEmpty(tt.Title))
            width = BitChartTextMeasure.Width(tt.Title, t.TitleFont.Size, t.TitleFont.Weight);
        foreach (var item in tt.Items)
            width = Math.Max(width, BitChartTextMeasure.Width(item.Text, fontW) + (t.DisplayColors ? 16 : 0));
        foreach (var line in tt.BeforeBody.Concat(tt.AfterBody).Concat(tt.Footer))
            width = Math.Max(width, BitChartTextMeasure.Width(line, fontW));
        width += t.Padding * 3;

        int lines = (string.IsNullOrEmpty(tt.Title) ? 0 : 1) + tt.Items.Count
            + tt.BeforeBody.Count + tt.AfterBody.Count + tt.Footer.Count;
        double height = Math.Max(1, lines) * (fontW * 1.5) + t.Padding * 2 + (tt.Footer.Count > 0 ? 8 : 0);

        // Anchor in view-box units, then clamp the box into the plot box.
        double ax = tt.AnchorX, ay = tt.AnchorY;
        bool below = ay - height - gap < 0;
        double top = below ? ay + gap : ay - height - gap;
        double left = ax - width / 2;
        left = Math.Clamp(left, 2, Math.Max(2, _vw - width - 2));
        top = Math.Clamp(top, 2, Math.Max(2, _vh - height - 2));

        // Percentages keep the tooltip aligned with the SVG, which scales with the container. An
        // explicit MaxWidth also lets the text wrap, which is what makes a prose tooltip readable.
        double maxWidth = t.MaxWidth ?? Math.Max(80, _vw - 8);
        string style =
            $"left:{BitChartSvg.N(Pct(left, _vw))}%;top:{BitChartSvg.N(Pct(top, _vh))}%;" +
            $"transform:translateZ(0);max-width:{BitChartSvg.N(maxWidth)}px" +
            (t.MaxWidth is null ? "" : ";white-space:normal");

        // The caret sits on the edge facing the anchor, at the anchor's horizontal position.
        double caretLeft = Math.Clamp(ax - left, caret + 2, Math.Max(caret + 2, width - caret - 2));
        string caretStyle = caret <= 0
            ? "display:none"
            : below
                ? $"left:{BitChartSvg.N(caretLeft - caret)}px;top:{BitChartSvg.N(-caret * 2)}px;border-width:{BitChartSvg.N(caret)}px;border-bottom-color:{t.BackgroundColor}"
                : $"left:{BitChartSvg.N(caretLeft - caret)}px;bottom:{BitChartSvg.N(-caret * 2)}px;border-width:{BitChartSvg.N(caret)}px;border-top-color:{t.BackgroundColor}";

        return (style, caretStyle);
    }

    /// <summary>
    /// The inline style of the default tooltip box: its placement, then what the options set on it. The corner
    /// radius is only written when the options name one, so the theme's popup radius applies otherwise.
    /// </summary>
    private string TooltipBoxStyle(BitChartTooltipOptions t, string placement)
    {
        var style = $"{placement};background:{t.BackgroundColor};";
        if (t.CornerRadius is { } radius) style += $"border-radius:{BitChartSvg.N(radius)}px;";
        style += $"padding:{BitChartSvg.N(t.Padding)}px {BitChartSvg.N(t.Padding * 1.5)}px;";
        if (t.BorderWidth > 0) style += $"border:{BitChartSvg.N(t.BorderWidth)}px solid {t.BorderColor ?? "currentColor"};";
        return style + Styles?.Tooltip;
    }

    private static double Pct(double v, double total) => total <= 0 ? 0 : v / total * 100;

    private string ChartAriaLabel
    {
        get
        {
            if (!string.IsNullOrEmpty(AriaLabel)) return AriaLabel;
            if (_config.Options.Plugins.Title is { Display: true, Text.Length: > 0 } t) return t.Text;
            return BitChartStrings.Format(Culture, ActiveStrings.DefaultAriaLabelFormat, ActiveStrings.TypeName(_config.Type), _config.Data.Datasets.Count);
        }
    }

    private bool HasPointData => _config.Data.Datasets.Any(d => d.Points is { Count: > 0 });

    /// <summary>Whether any point carries a radius - bubble data, whose third value the table has to show too.</summary>
    private bool HasRadiusData => _config.Data.Datasets.Any(d => d.Points?.Any(p => p.R is not null) is true);

    /// <summary>The name of a dataset: its label, or the localized "Dataset N" the legend shows for it.</summary>
    private string DatasetName(BitChartDataset ds, int index) => ds.Label ?? ActiveStrings.DatasetLabel(index, Culture);

    /// <summary>
    /// The header of a point column: the title of the axis every point dataset is plotted on, which says what the
    /// values are, or the generic name when that axis shows none - or when the datasets sit on different axes, whose
    /// titles one header cannot all be.
    /// </summary>
    private string PointHeader(bool x, string fallback)
    {
        var ids = _config.Data.Datasets.Where(d => d.Points is { Count: > 0 }).Select(d => x ? d.XAxisID : d.YAxisID).Distinct().ToList();
        return ids.Count == 1
            && _config.Options.Scales.TryGetValue(ids[0], out var scale)
            && scale.Title is { Display: true, Text.Length: > 0 } title
                ? title.Text
                : fallback;
    }

    /// <summary>Total rows the data table would render without a cap.</summary>
    private int TableRowCount => HasPointData
        ? _config.Data.Datasets.Sum(d => d.Points?.Count ?? 0)
        : _config.Data.Datasets.Count;

    private bool TableTruncated => MaxTableRows > 0 && TableRowCount > MaxTableRows;

    /// <summary>Total columns the value table would render without a cap (one per category).</summary>
    private int TableColumnCount => HasPointData
        ? 3
        : Math.Max(_config.Data.Labels.Count, _config.Data.Datasets.Count == 0 ? 0 : _config.Data.Datasets.Max(d => d.Count));

    /// <summary>The number of category columns actually rendered.</summary>
    private int TableColumnLimit => HasPointData || MaxTableColumns <= 0
        ? int.MaxValue
        : MaxTableColumns;

    private bool TableColumnsTruncated => !HasPointData && MaxTableColumns > 0 && TableColumnCount > MaxTableColumns;

    /// <summary>Caption of the screen-reader table, which also carries the truncation notice.</summary>
    private string TableCaption
    {
        get
        {
            var caption = ChartAriaLabel;
            if (TableTruncated)
                caption += " " + BitChartStrings.Format(Culture, ActiveStrings.RowsTruncatedFormat, MaxTableRows.ToString("N0", Culture), TableRowCount.ToString("N0", Culture));
            if (TableColumnsTruncated)
                caption += " " + BitChartStrings.Format(Culture, ActiveStrings.ColumnsTruncatedFormat, MaxTableColumns.ToString("N0", Culture), TableColumnCount.ToString("N0", Culture));
            return caption;
        }
    }

    /// <summary>
    /// The side a title or subtitle actually renders on. Left, Right, Start and End ones run down the side of the
    /// plot (rotated), Bottom ones across its foot; every other value falls back to the top.
    /// </summary>
    private static BitPlacement TitleSide(BitChartTitleModel title) => title.Placement switch
    {
        BitPlacement.Bottom => BitPlacement.Bottom,
        BitPlacement.Left => BitPlacement.Left,
        BitPlacement.Right => BitPlacement.Right,
        BitPlacement.Start => BitPlacement.Start,
        BitPlacement.End => BitPlacement.End,
        _ => BitPlacement.Top
    };

    /// <summary>
    /// The class naming which side of the plot a title, subtitle or legend beside it sits on, which places it in the
    /// row around the plot and turns a title or subtitle over where it is on the left (see BitChart.scss). Start and End
    /// are named apart from Left and Right, since only they follow the reading direction. A value with no side of its
    /// own beside the plot has no class, so it is never placed there by mistake.
    /// </summary>
    private static string SideClass(BitPlacement side) => side switch
    {
        BitPlacement.Left => "bit-cht-lft",
        BitPlacement.Right => "bit-cht-rgt",
        BitPlacement.Start => "bit-cht-sta",
        BitPlacement.End => "bit-cht-end",
        _ => string.Empty
    };

    // Each value is written as the CSS keyword that means what it says: the logical pair as the keywords that
    // follow the reading direction, the physical pair as the ones that never move. Every value without an edge
    // of its own centers.
    private static string AlignToFlex(BitPlacement a) => a switch
    {
        BitPlacement.Start => "flex-start",
        BitPlacement.End => "flex-end",
        BitPlacement.Left => "left",
        BitPlacement.Right => "right",
        _ => "center"
    };

    /// <summary>The logical keywords, so Start is the right-hand side of a right-to-left chart as flex-start already is.</summary>
    private static string TextAlign(BitPlacement a) => a switch
    {
        BitPlacement.Start => "start",
        BitPlacement.End => "end",
        BitPlacement.Left => "left",
        BitPlacement.Right => "right",
        _ => "center"
    };

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await DetachAsync(_sizeHandle);
        await DetachAsync(_zoomHandle);

        await base.DisposeAsync(disposing);

        ReleaseReference();
    }
}
