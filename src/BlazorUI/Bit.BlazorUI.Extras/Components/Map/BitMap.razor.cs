using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// BitMap is a generic, provider-pluggable map component. Pick a backend by setting the
/// <typeparamref name="TMapProvider"/> type argument and pass an instance via <see cref="Provider"/>.
/// Built-in providers: <see cref="BitLeafletMapProvider"/>, <see cref="BitMapLibreMapProvider"/>,
/// <see cref="BitMapboxMapProvider"/>, <see cref="BitOpenLayersMapProvider"/>,
/// <see cref="BitArcGisMapProvider"/>, <see cref="BitAzureMapsMapProvider"/>, <see cref="BitCesiumMapProvider"/>.
/// </summary>
public partial class BitMap<TMapProvider> : BitComponentBase
    where TMapProvider : class, IBitMapProvider, new()
{
    private bool _initialized;
    // The id the map is known by, to its script and the providers (which find the root by it) and in its markup: the Id or
    // the unique id it had when it was first read, kept for the life of the map. The script holds the map under it, so a
    // later change of Id would otherwise leave every call - and the teardown - addressed to a map nothing is registered
    // under; the root renders it too, so the providers always find the element the script was set up on.
    private string _MapId => field ??= _Id;

    private string _CanvasId => field ??= $"{_MapId}-canvas";
    private string _HelpId => field ??= $"{_MapId}-help";
    private string _HintId => field ??= $"{_MapId}-hint";
    private string _HintTextId => field ??= $"{_MapId}-hint-text";
    private TMapProvider? _activeProvider;
    private ElementReference _mapElement;
    private DotNetObjectReference<BitMap<TMapProvider>>? _dotnetObj;

    private BitMapLoadState _loadState = BitMapLoadState.Idle;
    private Exception? _loadError;
    private string? _announcement;
    private DateTimeOffset _lastAnnouncementAt = DateTimeOffset.MinValue;

    // Resolved once after init and cached: matchMedia is a DOM read, and FlyTo consults
    // this on every call.
    private bool _prefersReducedMotion;

    private bool _isFullscreen;
    private string _PopupAnchorId => field ??= $"{_MapId}-popup-anchor";
    private BitMapMarker? _openPopupMarker;
    private ElementReference _popupElement;

    // Snapshot of the options the chrome was last attached with, so a re-render that changed
    // none of them doesn't pay an interop round-trip.
    private (string?, bool, bool, string, string, bool, bool, bool, bool?, bool)? _chromeSignature;

    // What the provider was last told about a marker's double-click (see ApplyMarkerDoubleClickAsync). A map is built
    // with it off, so this starts false and goes back to false whenever the map is.
    private bool _markerDoubleClick;

    // Last viewport the map reported. Two-way camera binding is diffed against it, which is what
    // stops the parameter -> map -> callback -> parameter round trip from looping forever.
    private BitMapViewState? _lastView;

    // Raised while pushing a map-reported camera back into Center/Zoom, so the resulting
    // parameter write is not mistaken for the consumer asking to move the map.
    private bool _applyingCameraFromMap;

    // Set when Center or Zoom changed this render. Both are applied together in
    // OnParametersSetAsync so a render that moved both costs one interop call, not two.
    private bool _cameraParametersDirty;

    // Set once a marker of Markers that cannot be drawn (a null one, or one with a blank id) has been reported, so a
    // list re-rendered with the same bad entry does not log it again on every render.
    private bool _invalidMarkerReported;

    // The provider configuration last rejected on a live map (its JS object name and what was wrong with it), so a parent
    // that hands over a new provider instance with the same bad options on every render is told once - by the log and by
    // OnInteropError alike - rather than re-rendered by its own error handler without end. Cleared once a provider is
    // applied.
    private string? _rejectedProviderConfiguration;

    // The out-of-range value last reported for each bound zoom parameter (Zoom, MarkerListZoom), so the same bad value
    // is told once - by the log and by OnInteropError alike - rather than on every render or every marker-row click.
    // An entry is cleared once its parameter holds a valid zoom again.
    private readonly Dictionary<string, double> _rejectedBoundZooms = new(StringComparer.Ordinal);

    // Serialises lifecycle transitions (init from first-render, sync, swap, dispose). Without
    // this guard, a rapid Provider change can interleave a dispose-then-init swap with a sync
    // call, leaving the JS side either double-initialized or unable to find its map id.
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    // True once teardown has begun, whether or not the base class has finished it. IsDisposed only
    // flips once the base class has finished tearing down, so everything that can resume after an
    // await - the visibility wait, the asset load, the init interop - and every callback the script
    // sends before the teardown reaches it would otherwise see a live component while teardown is
    // already disposing the gate underneath it.
    private bool Gone => IsDisposing || IsDisposed;

    // Snapshot of imperatively-added state. We replay it after a destructive provider swap when
    // ReplayStateOnProviderSwap is true. Plain dictionaries - all access is serialised by
    // _lifecycleGate or by the calling thread (the Blazor renderer is single-threaded per circuit).
    private readonly Dictionary<string, BitMapMarker> _markerState = new(StringComparer.Ordinal);
    private readonly Dictionary<string, VectorLayerSnapshot> _vectorState = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BitMapTileOverlay> _tileOverlayState = new(StringComparer.Ordinal);

    // Layers and overlays the caller hid. Their definitions stay in the snapshots above - only
    // their presence on the map is toggled - so showing one again needs no re-declaration, and a
    // provider swap replays them in whatever visibility they were left in.
    private readonly HashSet<string> _hiddenLayers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _hiddenTileOverlays = new(StringComparer.Ordinal);

    private abstract record VectorLayerSnapshot(string LayerId, BitMapVectorPathStyle? Style)
    {
        /// <summary>
        /// Returns this layer's definition carrying a different style. Declared on the base so
        /// restyling does not have to switch over every geometry kind at the call site.
        /// </summary>
        public VectorLayerSnapshot WithStyle(BitMapVectorPathStyle? style) => this switch
        {
            PolylineSnapshot p => p with { Style = style },
            PolygonSnapshot p => p with { Style = style },
            CircleSnapshot c => c with { Style = style },
            RectangleSnapshot r => r with { Style = style },
            GeoJsonSnapshot g => g with { Style = style },
            _ => this,
        };
    }
    private sealed record PolylineSnapshot(string LayerId, IReadOnlyList<BitMapLatLng> Path, BitMapVectorPathStyle? Style)
        : VectorLayerSnapshot(LayerId, Style);
    private sealed record PolygonSnapshot(string LayerId, IReadOnlyList<BitMapLatLng> Ring, BitMapVectorPathStyle? Style)
        : VectorLayerSnapshot(LayerId, Style);
    private sealed record CircleSnapshot(string LayerId, BitMapLatLng Center, double RadiusMeters, BitMapVectorPathStyle? Style)
        : VectorLayerSnapshot(LayerId, Style);
    private sealed record RectangleSnapshot(string LayerId, BitMapLatLngBounds Bounds, BitMapVectorPathStyle? Style)
        : VectorLayerSnapshot(LayerId, Style);
    private sealed record GeoJsonSnapshot(string LayerId, string GeoJson, BitMapVectorPathStyle? Style)
        : VectorLayerSnapshot(LayerId, Style);



    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the map component.
    /// </summary>
    /// <remarks>
    /// The intended use is to allow shared configuration or settings to be applied to multiple maps - whatever their
    /// provider is - through the <see cref="BitParams"/> component. A parameter the map's own markup sets always wins.
    /// </remarks>
    [CascadingParameter(Name = BitMapParams.ParamName)]
    public BitMapParams? CascadingParameters { get; set; }



    /// <summary>
    /// Announce the new centre and zoom through a polite live region after the user pans or
    /// zooms. Announcements are throttled (see <see cref="ViewAnnouncementThrottle"/>) so a drag
    /// cannot flood the screen reader.
    /// </summary>
    [Parameter] public bool AnnounceViewChanges { get; set; }

    /// <summary>
    /// Keep the map sized to its container automatically (via a <c>ResizeObserver</c>) instead of
    /// requiring a manual <see cref="InvalidateSize"/> call.
    /// <para>
    /// This also covers the classic "map inside a hidden tab renders grey" case: a container that
    /// starts at zero size and later becomes visible is re-measured as soon as it has a size.
    /// </para>
    /// </summary>
    [Parameter] public bool AutoResize { get; set; } = true;

    /// <summary>
    /// Two-way bindable centre of the map.
    /// <para>
    /// Bound with <c>@bind-Center</c> it works in both directions: assigning it moves the map, and
    /// panning the map writes the new centre back. Leave it unset to let the provider's
    /// <see cref="BitMapProviderBase.Center"/> own the camera.
    /// </para>
    /// </summary>
    [Parameter, TwoWayBound, CallOnSetAsync(nameof(OnCameraParameterSet))]
    public BitMapLatLng? Center { get; set; }

    /// <summary>
    /// Optional content rendered above the map canvas (overlays, custom controls, etc.).
    /// Each direct child is sized to its content from the top-start corner, unless positioned
    /// absolutely, and only the children take the pointer, so the map stays draggable around them.
    /// <para>
    /// The provider's controls and attribution draw above this content, on every provider, so the
    /// children start below the controls the provider draws in the top-start corner - its zoom
    /// buttons, on most providers - measured as they come and go. A child taken anywhere else (to
    /// the end side with margin-inline-start: auto, or by absolute insets) is placed where it is
    /// put: which corners hold a provider's controls and attribution differs by provider and by
    /// direction, and they draw over a child left in one, so keep it clear of them or turn the
    /// control it would meet off (<see cref="BitMapProviderBase.ZoomControl"/>).
    /// </para>
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the map.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitMapClassStyles? Classes { get; set; }

    /// <summary>
    /// Groups nearby markers into a single bubble showing how many they stand for, and expands it
    /// on click. Leave null to draw every marker individually.
    /// <para>
    /// The clustering runs inside BitMap rather than in the provider, so it behaves identically on
    /// all seven backends. While it is on, this component owns what the provider draws: the markers
    /// you add are the source set, and what reaches the map is whatever the current viewport calls
    /// for.
    /// </para>
    /// </summary>
    [Parameter, CallOnSetAsync(nameof(OnClusteringSet))]
    public BitMapClustering? Clustering { get; set; }

    /// <summary>
    /// Require a modifier before the map takes over the gesture: ctrl/⌘ + wheel to zoom on
    /// desktop, two fingers to pan on touch. A bare wheel or one-finger drag scrolls the page
    /// instead and shows a short hint.
    /// <para>
    /// Recommended for any map embedded in a scrolling page - without it the map traps the
    /// scroll and the reader cannot get past it.
    /// </para>
    /// </summary>
    [Parameter] public bool CooperativeGestures { get; set; }

    /// <summary>Hint shown when a one-finger drag is blocked by <see cref="CooperativeGestures"/>.</summary>
    [Parameter] public string CooperativeGesturesTouchHint { get; set; } = "Use two fingers to move the map";

    /// <summary>Hint shown when a bare wheel gesture is blocked by <see cref="CooperativeGestures"/>.</summary>
    [Parameter] public string CooperativeGesturesWheelHint { get; set; } = "Use ctrl + scroll to zoom the map";

    /// <summary>Text of the built-in failure message.</summary>
    [Parameter] public string ErrorLabel { get; set; } = "The map could not be loaded.";

    /// <summary>Replaces the built-in failure message. Receives the exception that caused the failure, when there is one.</summary>
    [Parameter] public RenderFragment<Exception?>? ErrorTemplate { get; set; }

    /// <summary>
    /// Move focus out of the map canvas when Escape is pressed. A focused map consumes the arrow
    /// keys, so leaving it has to be possible without tabbing past every marker
    /// (WCAG 2.1.2, No Keyboard Trap).
    /// <para>
    /// While a provider's marker popup is open, Escape closes it first, on every provider and
    /// whatever this is set to; the next press leaves the map.
    /// </para>
    /// </summary>
    [Parameter] public bool EscapeToExit { get; set; } = true;

    /// <summary>
    /// Description of the keyboard model, associated with the canvas through
    /// <c>aria-describedby</c> and shown to sighted users while the map has keyboard focus.
    /// </summary>
    [Parameter] public string KeyboardInstructions { get; set; } =
        "Use the arrow keys to pan the map, plus and minus to zoom, and Escape to leave the map.";

    /// <summary>
    /// Defer creating the map until its container is at (or near) the viewport.
    /// <para>
    /// A map costs a few hundred KB of library plus a burst of tile requests, all competing with
    /// the page's own first paint - worth avoiding for a map that is below the fold. While the
    /// component is waiting, <see cref="LoadState"/> stays <see cref="BitMapLoadState.Idle"/>.
    /// </para>
    /// </summary>
    [Parameter] public bool LazyLoad { get; set; }

    /// <summary>
    /// How far outside the viewport the container may be and still count as visible for
    /// <see cref="LazyLoad"/>. Any CSS margin syntax accepted by <c>IntersectionObserver</c>.
    /// </summary>
    [Parameter] public string LazyLoadRootMargin { get; set; } = "200px";

    /// <summary>Text of the built-in loading indicator.</summary>
    [Parameter] public string LoadingLabel { get; set; } = "Loading map…";

    /// <summary>Replaces the built-in loading indicator.</summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>Label of the button that brings a marker into view. Also the hidden column heading.</summary>
    [Parameter] public string MarkerListActionHeader { get; set; } = "Show on map";

    /// <summary>Caption of the built-in marker table. Say what the markers are, not that they are markers.</summary>
    [Parameter] public string MarkerListCaption { get; set; } = "Map markers";

    /// <summary>Column heading for the marker's latitude.</summary>
    [Parameter] public string MarkerListLatitudeHeader { get; set; } = "Latitude";

    /// <summary>Column heading for the marker's longitude.</summary>
    [Parameter] public string MarkerListLongitudeHeader { get; set; } = "Longitude";

    /// <summary>
    /// Renders a text alternative to the markers - a table of names and coordinates, each row able
    /// to bring its marker into view.
    /// <para>
    /// A map is a picture, so its markers are unreachable to a screen reader no matter how well the
    /// canvas is labelled. <see cref="BitMapMarkerListMode.ScreenReaderOnly"/> is the usual choice:
    /// the map looks unchanged, and the same data becomes reachable.
    /// </para>
    /// </summary>
    [Parameter] public BitMapMarkerListMode MarkerListMode { get; set; }

    /// <summary>Column heading for the marker's name.</summary>
    [Parameter] public string MarkerListNameHeader { get; set; } = "Name";

    /// <summary>
    /// Replaces the built-in marker table. Receives the markers in no guaranteed order.
    /// </summary>
    [Parameter] public RenderFragment<IReadOnlyList<BitMapMarker>>? MarkerListTemplate { get; set; }

    /// <summary>
    /// Zoom applied when a marker-list row brings its marker into view. Null keeps the current zoom, and so does a
    /// value outside 0-30, which is reported once through the log and <see cref="OnInteropError"/>.
    /// </summary>
    [Parameter] public double? MarkerListZoom { get; set; } = 15;

    /// <summary>
    /// Content of the popup that opens when a marker is clicked, as live Blazor markup rather than
    /// an HTML string.
    /// <para>
    /// This is worth preferring over <see cref="BitMapMarker.PopupHtml"/> for two reasons. Blazor
    /// escapes what it renders, so a popup built from user-supplied data cannot become an
    /// injection point - the whole class of bug that <c>PopupHtml</c> puts on you. And the content
    /// is ordinary markup: components, event handlers, bindings and validation all work inside it,
    /// where an HTML string is inert.
    /// </para>
    /// <para>
    /// The popup is rendered by this component and pinned to its marker, so it looks and behaves
    /// the same on all seven backends instead of inheriting each vendor's popup. It closes on
    /// Escape, on a click elsewhere on the map, and through its own close button.
    /// </para>
    /// </summary>
    [Parameter] public RenderFragment<BitMapMarker>? MarkerPopupTemplate { get; set; }

    /// <summary>
    /// The markers the map should show, as a collection rather than a sequence of imperative
    /// calls. Assign a new collection to change them.
    /// <para>
    /// Only what actually changed is sent: the incoming markers are compared by value against the
    /// ones already rendered, so a render that moved one pin does not tear down and rebuild the
    /// rest. When most of the set changed, it is replaced in a single batched call instead.
    /// </para>
    /// <para>
    /// This parameter owns the marker set. Mixing it with <see cref="AddMarker"/> /
    /// <see cref="RemoveMarker"/> means the next change to the collection reconciles those
    /// imperative additions away.
    /// </para>
    /// </summary>
    [Parameter, CallOnSetAsync(nameof(OnMarkersSet))]
    public IEnumerable<BitMapMarker>? Markers { get; set; }

    /// <summary>
    /// Fired when the user clicks the map canvas (not on a marker or vector layer).
    /// </summary>
    [Parameter] public EventCallback<BitMapLatLng> OnClick { get; set; }

    /// <summary>
    /// Fired when the user clicks a cluster bubble. Fires instead of
    /// <see cref="OnMarkerClick"/> - a cluster is not one of your markers.
    /// <para>
    /// A double-click on a bubble is one click of it on every provider: it fires this once and expands the bubble once,
    /// and the map neither raises <see cref="OnDoubleClick"/> for it nor zooms in on it.
    /// </para>
    /// </summary>
    [Parameter] public EventCallback<BitMapClusterClickArgs> OnClusterClick { get; set; }

    /// <summary>
    /// Fired when the user right-clicks (or long-presses on touch) the map, with the coordinate
    /// under the pointer - the usual way to offer "add a marker here" or "what is this place".
    /// <para>
    /// The browser's own menu still opens unless
    /// <see cref="BitMapProviderBase.SuppressBrowserContextMenu"/> is set. Only suppress it when
    /// you replace it with a menu of your own: taking it away costs the user "open in new tab",
    /// "copy image" and their assistive-technology equivalents.
    /// </para>
    /// </summary>
    [Parameter] public EventCallback<BitMapLatLng> OnContextMenu { get; set; }

    /// <summary>
    /// Fired when the user double-clicks the map - over a marker too, unless <see cref="OnMarkerDoubleClick"/> has a
    /// handler, which makes that double-click the marker's. A double-click on a cluster bubble is always the bubble's
    /// (see <see cref="OnClusterClick"/>).
    /// </summary>
    [Parameter] public EventCallback<BitMapLatLng> OnDoubleClick { get; set; }

    /// <summary>
    /// Fired when the map enters or leaves fullscreen, including when the user leaves it with
    /// Escape or the browser's own control rather than through <see cref="ExitFullscreen"/>.
    /// </summary>
    [Parameter] public EventCallback<bool> OnFullscreenChanged { get; set; }

    /// <summary>
    /// Fired when the user clicks a feature inside a GeoJSON layer.
    /// </summary>
    [Parameter] public EventCallback<BitMapGeoJsonFeatureClickArgs> OnGeoJsonFeatureClick { get; set; }

    /// <summary>
    /// Fired when an interop call into the underlying provider fails. Consumers can subscribe to
    /// surface errors to telemetry/log channels - by default the component swallows interop
    /// failures so a misbehaving provider can't tear down the host page.
    /// </summary>
    [Parameter] public EventCallback<BitMapInteropErrorArgs> OnInteropError { get; set; }

    /// <summary>Fired whenever <see cref="LoadState"/> changes.</summary>
    [Parameter] public EventCallback<BitMapLoadState> OnLoadStateChanged { get; set; }

    /// <summary>
    /// Fired when the user clicks a marker. The argument is the marker id.
    /// </summary>
    [Parameter] public EventCallback<string> OnMarkerClick { get; set; }

    /// <summary>
    /// Fired when the user double-clicks a marker. The argument is the marker id.
    /// <para>
    /// While this has a handler, the double-click belongs to the marker on every provider: the map does not raise
    /// <see cref="OnDoubleClick"/> for it, nor zoom in (or, on Cesium, fly to the marker) the way a double-click
    /// elsewhere on the map would. A double tap on a touch screen is the exception on MapLibre, Mapbox and Azure Maps,
    /// whose touch zoom works off the taps themselves rather than the double-click, so the map may still zoom in there.
    /// Without a handler a marker's double-click stays the map's, so a map that does not listen for this keeps its
    /// double-click zoom and <see cref="OnDoubleClick"/> over its markers.
    /// </para>
    /// <para>
    /// The two clicks of a double-click are still clicks, as they are on the map. Leaflet, MapLibre, Mapbox, Azure
    /// Maps and Cesium report each click as it lands, so <see cref="OnMarkerClick"/> fires for both as well - the way
    /// <see cref="OnClick"/> fires for the clicks of a double-click on the map - and a handler that opens something on a
    /// click should expect to run then too. OpenLayers and ArcGIS hold a click back until it cannot be the start of a
    /// double-click, so on them only this fires.
    /// </para>
    /// </summary>
    [Parameter] public EventCallback<string> OnMarkerDoubleClick { get; set; }

    /// <summary>
    /// Fired when a draggable marker has been dropped at a new position.
    /// </summary>
    [Parameter] public EventCallback<BitMapMarkerDragEndArgs> OnMarkerDragEnd { get; set; }

    /// <summary>Fired when a <see cref="MarkerPopupTemplate"/> popup closes.</summary>
    [Parameter] public EventCallback OnPopupClosed { get; set; }

    /// <summary>Fired when a <see cref="MarkerPopupTemplate"/> popup opens, with the marker it belongs to.</summary>
    [Parameter] public EventCallback<BitMapMarker> OnPopupOpened { get; set; }

    /// <summary>
    /// Fired once after the map is ready and imperative methods can be called safely.
    /// A method called before then does nothing (and returns null or false where it returns a value) rather than
    /// throwing, since the map loads on its own schedule and a click or a lifecycle method of the page can always
    /// run ahead of it. Build the imperative state of the map here.
    /// Also fires again if the active provider is swapped to one with a different JS backend
    /// (which destructively re-initializes the map); consumers can use this to rebuild any
    /// imperatively-added markers/layers/overlays on the new provider.
    /// </summary>
    [Parameter] public EventCallback OnReady { get; set; }

    /// <summary>
    /// Fired when the browser drops the WebGL context the map renders into. Browsers cap how many
    /// contexts may be live at once (roughly 8-16), and the least-recently-used one is dropped
    /// silently - so without this a map simply turns black with no error.
    /// </summary>
    [Parameter] public EventCallback OnRenderContextLost { get; set; }

    /// <summary>Fired when a lost WebGL context is restored.</summary>
    [Parameter] public EventCallback OnRenderContextRestored { get; set; }

    /// <summary>
    /// Fired when the user clicks a vector layer (polyline, polygon, circle, rectangle).
    /// </summary>
    [Parameter] public EventCallback<BitMapVectorClickArgs> OnVectorClick { get; set; }



    /// <summary>
    /// Fired whenever the map view (center/zoom/bounds) changes.
    /// <para>
    /// The providers coalesce the burst of move/zoom events a single drag produces into one
    /// notification per idle window, so this is safe to subscribe to over a Blazor Server circuit.
    /// </para>
    /// </summary>
    [Parameter] public EventCallback<BitMapViewState> OnViewChanged { get; set; }

    /// <summary>
    /// Pans the map as a <see cref="MarkerPopupTemplate"/> popup opens, just enough to bring the whole popup inside the
    /// map - a marker near an edge would otherwise open a popup the map's own bounds cut off.
    /// </summary>
    [Parameter] public bool PopupAutoPan { get; set; } = true;

    /// <summary>Accessible name of the popup's close button.</summary>
    [Parameter] public string PopupCloseLabel { get; set; } = "Close";

    /// <summary>Accessible name of the popup when its marker has neither an <c>Alt</c> nor a <c>Title</c>.</summary>
    [Parameter] public string PopupLabel { get; set; } = "Marker details";

    /// <summary>
    /// The provider configuration (basemap, tokens, options). When null on first render, a
    /// default <typeparamref name="TMapProvider"/> instance is created. Setting <c>Provider</c>
    /// to <c>null</c> on a live component is a no-op (use a different non-null instance to
    /// reconfigure).
    /// <para>
    /// The parameter is compared by reference, so mutating the instance you already passed in
    /// does not trigger a sync - assign a new instance to push changed options to the map.
    /// </para>
    /// </summary>
    [Parameter, CallOnSetAsync(nameof(OnProviderSet))]
    public TMapProvider? Provider { get; set; }

    /// <summary>
    /// When true, markers, vector layers, and tile overlays added imperatively are replayed
    /// after a destructive provider swap (i.e. when the new provider has a different
    /// <see cref="IBitMapProvider.JsObjectName"/>). Default is false to preserve the existing
    /// "consumer reapplies on OnReady" behavior.
    /// </summary>
    [Parameter] public bool ReplayStateOnProviderSwap { get; set; }

    /// <summary>
    /// Honour the operating system's reduced-motion preference: <see cref="FlyTo"/>, an animated
    /// <see cref="SetView"/>, <see cref="FitBounds"/>, the zoom into a cluster bubble and the keyboard's
    /// pan and zoom jump straight to the destination instead of animating.
    /// <para>
    /// The camera methods take an <c>essential</c> argument to opt a specific move back into animating
    /// (a "locate me" recentre, say, where the motion carries the meaning), and
    /// <see cref="BitComponentBase.ForceAnimation"/> opts every move of the map back in.
    /// </para>
    /// </summary>
    [Parameter] public bool RespectReducedMotion { get; set; } = true;

    /// <summary>
    /// What a screen reader calls the map canvas in place of "region", through <c>aria-roledescription</c>.
    /// Translate it with the rest of the texts; the canvas is named by <see cref="BitComponentBase.AriaLabel"/>.
    /// </summary>
    [Parameter] public string RoleDescription { get; set; } = "interactive map";

    /// <summary>Show the built-in loading indicator while the provider's assets and map instance are being created.</summary>
    [Parameter] public bool ShowLoading { get; set; } = true;

    /// <summary>
    /// Custom CSS styles for different parts of the map.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitMapClassStyles? Styles { get; set; }

    /// <summary>Text of the built-in unsupported-browser message.</summary>
    [Parameter] public string UnsupportedLabel { get; set; } = "This browser cannot display the map (WebGL is unavailable).";

    /// <summary>Replaces the built-in "this browser cannot render the map" message.</summary>
    [Parameter] public RenderFragment? UnsupportedTemplate { get; set; }

    /// <summary>
    /// Builds the text announced when <see cref="AnnounceViewChanges"/> is on. Supply one to
    /// announce a place name instead of coordinates - a reverse-geocoded "Central London,
    /// zoom 13" is far more useful than a pair of decimals.
    /// </summary>
    [Parameter] public Func<BitMapViewState, string>? ViewAnnouncementFormatter { get; set; }

    /// <summary>Minimum interval between two view announcements. Defaults to 2 seconds.</summary>
    [Parameter] public TimeSpan ViewAnnouncementThrottle { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Two-way bindable zoom level. Behaves like <see cref="Center"/>: assigning it zooms the map,
    /// and zooming the map writes the new level back. A value outside 0-30 leaves the zoom as it is (a bound
    /// <see cref="Center"/> still applies) and is reported once through the log and <see cref="OnInteropError"/>.
    /// </summary>
    [Parameter, TwoWayBound, CallOnSetAsync(nameof(OnCameraParameterSet))]
    public double? Zoom { get; set; }



    /// <summary>
    /// True after the underlying map instance has been created and is ready for interop calls. Until then the
    /// imperative methods do nothing (see <see cref="OnReady"/>).
    /// </summary>
    public bool IsReady => _initialized;

    /// <summary>Where the map is in its lifecycle. See <see cref="BitMapLoadState"/>.</summary>
    public BitMapLoadState LoadState => _loadState;

    /// <summary>The exception behind <see cref="BitMapLoadState.Failed"/>, when one was captured.</summary>
    public Exception? LoadError => _loadError;

    // Whether the loading indicator is up and the canvas busy. Idle counts: it is what a prerendered or static page
    // renders, where the map has not been created yet and is about to be, and showing the loader there - rather than
    // an empty box - is what lets the interactive render carry straight on into Loading with nothing on screen
    // changing. A lazy map is left out: it stays Idle for as long as it waits to scroll into view, possibly for good,
    // and a status region announced (and a canvas kept busy) for all that time would tell assistive technology about
    // a load that is not happening; it shows the loader once it actually starts loading.
    private bool IsLoading => _loadState is BitMapLoadState.Loading || (_loadState is BitMapLoadState.Idle && LazyLoad is false);

    /// <summary>
    /// Ids of the markers currently on the map. Read from the component's own snapshot, so it
    /// costs no interop round-trip. The order is the snapshot dictionary's own and is not
    /// guaranteed - a removal makes a later addition reuse the freed slot.
    /// </summary>
    public IReadOnlyCollection<string> MarkerIds => [.. _markerState.Keys];

    /// <summary>Ids of the vector layers currently on the map, in no guaranteed order. Costs no interop round-trip.</summary>
    public IReadOnlyCollection<string> LayerIds => [.. _vectorState.Keys];

    /// <summary>Ids of the tile overlays currently on the map, in no guaranteed order. Costs no interop round-trip.</summary>
    public IReadOnlyCollection<string> TileOverlayIds => [.. _tileOverlayState.Keys];

    /// <summary>Whether the map is currently displayed fullscreen.</summary>
    public bool IsFullscreen => _isFullscreen;

    /// <summary>The marker whose <see cref="MarkerPopupTemplate"/> popup is open, or null when none is.</summary>
    public BitMapMarker? OpenPopupMarker => _openPopupMarker;

    /// <summary>The markers currently on the map, in no guaranteed order.</summary>
    public IReadOnlyList<BitMapMarker> OrderedMarkers => [.. _markerState.Values];



    /// <summary>
    /// Takes the map's container fullscreen - not the page - so overlay content and custom
    /// controls go with it.
    /// </summary>
    /// <returns><c>true</c> when the browser granted the request.</returns>
    /// <remarks>
    /// Call this from a user gesture. Browsers only honour a fullscreen request inside the short
    /// activation window a click opens; a slow Blazor Server circuit can miss it, and the browser
    /// then refuses without raising an error.
    /// </remarks>
    public async ValueTask<bool> RequestFullscreen()
    {
        if (_initialized is false) return false;
        try { return await _js.BitMapChromeRequestFullscreen(_MapId); }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(RequestFullscreen));
            return false;
        }
    }

    /// <summary>Leaves fullscreen, if this map is the element currently displayed fullscreen.</summary>
    public async ValueTask<bool> ExitFullscreen()
    {
        if (_initialized is false) return false;
        try { return await _js.BitMapChromeExitFullscreen(_MapId); }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(ExitFullscreen));
            return false;
        }
    }

    /// <summary>Enters fullscreen, or leaves it if the map is already fullscreen.</summary>
    public ValueTask<bool> ToggleFullscreen() => _isFullscreen ? ExitFullscreen() : RequestFullscreen();

    /// <summary>Recalculate map size after a container resize.</summary>
    /// <remarks>Rarely needed while <see cref="AutoResize"/> is on, which observes the container for you.</remarks>
    public async ValueTask InvalidateSize()
    {
        if (_initialized is false) return;
        await SafeInvokeAsync(_js.BitMapInvalidateSize(JsObject, _MapId), nameof(InvalidateSize));
    }

    /// <summary>Returns a snapshot of the current viewport.</summary>
    /// <returns>
    /// The viewport, or null before the map is ready (see <see cref="IsReady"/>) - there is no viewport to read yet -
    /// and when the provider's getView fails, which is reported through <see cref="OnInteropError"/>.
    /// </returns>
    public async ValueTask<BitMapViewState?> GetView()
    {
        if (_initialized is false) return null;
        try
        {
            var el = await _js.BitMapGetView(JsObject, _MapId);
            return ParseViewState(el);
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(GetView));
            return null;
        }
    }

    /// <summary>Pan and (optionally) zoom the map to the given center.</summary>
    /// <param name="center">Destination centre.</param>
    /// <param name="zoom">Destination zoom, or null to keep the current one.</param>
    /// <param name="animate">Animate the move. Ignored when the user prefers reduced motion, unless <paramref name="essential"/> is true.</param>
    /// <param name="essential">
    /// Marks the movement as essential to the task, so it animates even under a reduced-motion
    /// preference. Use it sparingly - for a move whose motion is what conveys the meaning.
    /// </param>
    public async ValueTask SetView(BitMapLatLng center, double? zoom = null, bool animate = true, bool essential = false)
    {
        if (Rejects(BitMapValidation.CheckOptionalZoom(zoom, nameof(zoom)), nameof(SetView))) return;
        if (_initialized is false) return;

        await SafeInvokeAsync(_js.BitMapSetView(JsObject, _MapId, center.Latitude, center.Longitude, zoom, ShouldAnimate(animate, essential)), nameof(SetView));
    }

    /// <summary>Animated pan/zoom to the given center.</summary>
    /// <param name="center">Destination centre.</param>
    /// <param name="zoom">Destination zoom, or null to keep the current one.</param>
    /// <param name="essential">
    /// Marks the flight as essential to the task, so it animates even under a reduced-motion
    /// preference. Otherwise a reduced-motion user gets an instant jump to the same place.
    /// </param>
    public async ValueTask FlyTo(BitMapLatLng center, double? zoom = null, bool essential = false)
    {
        if (Rejects(BitMapValidation.CheckOptionalZoom(zoom, nameof(zoom)), nameof(FlyTo))) return;
        if (_initialized is false) return;

        if (ShouldAnimate(true, essential) is false)
        {
            // Under reduced motion the destination matters, the journey does not - jump.
            await SafeInvokeAsync(_js.BitMapSetView(JsObject, _MapId, center.Latitude, center.Longitude, zoom, false), nameof(FlyTo));
            return;
        }

        await SafeInvokeAsync(_js.BitMapFlyTo(JsObject, _MapId, center.Latitude, center.Longitude, zoom), nameof(FlyTo));
    }

    /// <summary>Set an absolute zoom level, keeping the current centre.</summary>
    public async ValueTask SetZoom(double zoom, bool animate = true, bool essential = false)
    {
        if (Rejects(BitMapValidation.CheckZoom(zoom, nameof(zoom)), nameof(SetZoom))) return;
        if (_initialized is false) return;

        // The centre comes from the last reported viewport when there is one. Reading it back over
        // interop would double the cost of what is meant to be a single camera command.
        var center = _lastView?.Center;
        if (center is null)
        {
            // Read back the way every camera command on this component reads the map: a provider
            // failure is reported through OnInteropError rather than escaping as a JSException.
            var view = await SafeInvokeAsync(_js.BitMapGetView(JsObject, _MapId), nameof(SetZoom));
            if (view is null) return;
            try { center = ParseViewState(view.Value).Center; }
            catch (Exception ex)
            {
                await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(SetZoom));
                return;
            }
        }

        await SafeInvokeAsync(_js.BitMapSetView(JsObject, _MapId, center.Value.Latitude, center.Value.Longitude, zoom, ShouldAnimate(animate, essential)), nameof(SetZoom));
    }

    /// <summary>Zoom in by <paramref name="delta"/> levels around the current centre.</summary>
    public ValueTask ZoomIn(double delta = 1, bool animate = true, bool essential = false) => ZoomBy(delta, animate, essential);

    /// <summary>Zoom out by <paramref name="delta"/> levels around the current centre.</summary>
    public ValueTask ZoomOut(double delta = 1, bool animate = true, bool essential = false) => ZoomBy(-delta, animate, essential);

    /// <summary>Change the zoom by a relative number of levels. Negative values zoom out.</summary>
    public async ValueTask ZoomBy(double delta, bool animate = true, bool essential = false)
    {
        if (Rejects(BitMapValidation.CheckFinite(delta, nameof(delta)), nameof(ZoomBy))) return;
        if (_initialized is false) return;

        await SafeInvokeAsync(_js.BitMapZoomBy(JsObject, _MapId, delta, ShouldAnimate(animate, essential)), nameof(ZoomBy));
    }

    /// <summary>
    /// Pan by a pixel offset. Positive <paramref name="offsetX"/> moves the map content left
    /// (the viewport moves east); positive <paramref name="offsetY"/> moves it up.
    /// <para>
    /// This is what pan buttons are built from - and shipping those matters: WCAG 2.2 SC 2.5.7
    /// requires a single-pointer alternative to dragging the map.
    /// </para>
    /// </summary>
    public async ValueTask PanBy(double offsetX, double offsetY, bool animate = true, bool essential = false)
    {
        if (Rejects(BitMapValidation.CheckFinite(offsetX, nameof(offsetX)) ?? BitMapValidation.CheckFinite(offsetY, nameof(offsetY)), nameof(PanBy))) return;
        if (_initialized is false) return;

        await SafeInvokeAsync(_js.BitMapPanBy(JsObject, _MapId, offsetX, offsetY, ShouldAnimate(animate, essential)), nameof(PanBy));
    }

    /// <summary>
    /// Pan to a new centre, keeping the current zoom. Shorthand for
    /// <see cref="SetView"/> with no zoom.
    /// </summary>
    public ValueTask PanTo(BitMapLatLng center, bool animate = true, bool essential = false)
        => SetView(center, null, animate, essential);

    /// <summary>
    /// Where a geographic coordinate currently sits inside the map's container, in CSS pixels
    /// measured from its top-left corner. Returns null when the coordinate is not on screen - or,
    /// on the 3D backend, when it is behind the globe.
    /// <para>
    /// This is what a custom overlay of your own is positioned from, the same way the built-in
    /// <see cref="MarkerPopupTemplate"/> popup is. The answer is only valid for the viewport it was
    /// read at, so recompute it whenever <see cref="OnViewChanged"/> fires.
    /// </para>
    /// </summary>
    public async ValueTask<BitMapPoint?> Project(BitMapLatLng position)
    {
        if (_initialized is false) return null;
        try
        {
            var point = await _js.BitMapProject(JsObject, _MapId, position.Latitude, position.Longitude);
            if (point.ValueKind is not JsonValueKind.Object) return null;
            return new BitMapPoint(point.GetProperty("x").GetDouble(), point.GetProperty("y").GetDouble());
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(Project));
            return null;
        }
    }

    /// <summary>Fit the view to the given bounding box.</summary>
    /// <param name="bounds">The box to frame.</param>
    /// <param name="paddingPixels">Breathing room, in screen pixels, left on every side.</param>
    /// <param name="maxZoom">
    /// Ceiling on how far the fit may zoom in. Without one, framing a box that encloses a single
    /// place drops the view to street level; the default of 18 is what every backend that honours
    /// a ceiling has always used here.
    /// <para><b>Provider support:</b> Leaflet, MapLibre, Mapbox, OpenLayers and Azure Maps.
    /// ArcGIS and Cesium have no equivalent and ignore it.</para>
    /// </param>
    /// <param name="animate">Animate the move. Ignored when the user prefers reduced motion, unless <paramref name="essential"/> is true.</param>
    /// <param name="essential">Marks the move as essential, so it animates even under a reduced-motion preference.</param>
    public async ValueTask FitBounds(BitMapLatLngBounds bounds, int paddingPixels = 48, double maxZoom = 18, bool animate = true, bool essential = false)
    {
        if (Rejects(BitMapValidation.CheckPadding(paddingPixels, nameof(paddingPixels)) ?? BitMapValidation.CheckZoom(maxZoom, nameof(maxZoom)), nameof(FitBounds))) return;
        if (_initialized is false) return;

        await SafeInvokeAsync(_js.BitMapFitBounds(JsObject, _MapId,
            bounds.SouthWest.Latitude, bounds.SouthWest.Longitude,
            bounds.NorthEast.Latitude, bounds.NorthEast.Longitude,
            paddingPixels, maxZoom, ShouldAnimate(animate, essential)), nameof(FitBounds));
    }

    /// <summary>Fit the view to include all currently rendered markers.</summary>
    /// <param name="paddingPixels">Breathing room, in screen pixels, left on every side.</param>
    /// <param name="maxZoom">Ceiling on how far the fit may zoom in. See <see cref="FitBounds"/>.</param>
    /// <param name="animate">Animate the move. Ignored when the user prefers reduced motion, unless <paramref name="essential"/> is true.</param>
    /// <param name="essential">Marks the move as essential, so it animates even under a reduced-motion preference.</param>
    /// <remarks>
    /// While <see cref="Clustering"/> is on this fits what is drawn - the cluster bubbles - rather
    /// than every source marker, so a marker culled as offscreen is not accounted for. Fit the box
    /// from <see cref="BitMapLatLngBounds.FromMarkers"/> over <see cref="OrderedMarkers"/> when you
    /// need every source marker framed regardless.
    /// </remarks>
    public async ValueTask FitBoundsToMarkers(int paddingPixels = 48, double maxZoom = 18, bool animate = true, bool essential = false)
    {
        if (Rejects(BitMapValidation.CheckPadding(paddingPixels, nameof(paddingPixels)) ?? BitMapValidation.CheckZoom(maxZoom, nameof(maxZoom)), nameof(FitBoundsToMarkers))) return;
        if (_initialized is false) return;

        await SafeInvokeAsync(_js.BitMapFitBoundsToMarkers(JsObject, _MapId, paddingPixels, maxZoom, ShouldAnimate(animate, essential)), nameof(FitBoundsToMarkers));
    }

    /// <summary>
    /// Asks the browser for the user's current position and, unless
    /// <see cref="BitMapGeolocationOptions.SetView"/> is turned off, pans there.
    /// </summary>
    /// <returns>The reported position, or null when the browser refused or timed out.</returns>
    /// <remarks>
    /// The browser shows its own permission prompt; a denial arrives here as a null result rather
    /// than an exception, and is reported through <see cref="OnInteropError"/>.
    /// </remarks>
    public async ValueTask<BitMapGeolocationResult?> Locate(BitMapGeolocationOptions? options = null)
    {
        if (_initialized is false) return null;

        var opts = options ?? new BitMapGeolocationOptions();

        JsonElement payload;
        try
        {
            payload = await _js.BitMapChromeLocate(opts.EnableHighAccuracy, opts.TimeoutMilliseconds, opts.MaximumAgeMilliseconds);
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(Locate));
            return null;
        }

        BitMapGeolocationResult result;
        try
        {
            result = new BitMapGeolocationResult
            {
                Position = ReadLatLng(payload),
                AccuracyMeters = payload.TryGetProperty("accuracy", out var accuracy) ? accuracy.GetDouble() : 0,
            };
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(Locate));
            return null;
        }

        if (opts.SetView)
        {
            // A "locate me" recentre is essential motion: the movement is what tells the user
            // where they were taken, so it animates even under a reduced-motion preference.
            await SetView(result.Position, opts.Zoom, animate: true, essential: true);
        }

        return result;
    }

    /// <summary>Add a marker to the map.</summary>
    /// <remarks>
    /// A marker whose <see cref="BitMapMarker.Id"/> is already on the map is updated where it stands rather than
    /// replaced, so it keeps its element - and with it the keyboard focus, an open popup or tooltip, and the second
    /// click of a double-click. That is what lets a marker be restyled as it is selected.
    /// </remarks>
    public async ValueTask AddMarker(BitMapMarker marker)
    {
        if (Rejects(CheckMarker(marker), nameof(AddMarker))) return;
        if (_initialized is false) return;

        if (IsClustering)
        {
            // With clustering on, the snapshot IS the source of truth the clustering layer works
            // from, so it is updated first and pushed as a whole - the provider never sees this
            // marker individually.
            _markerState[marker.Id] = marker;
            await PushClusteredMarkersAsync(nameof(AddMarker));
            await NotifyMarkerListChanged();
            return;
        }

        // Snapshot mutation is deferred until the interop call succeeds so that a failed
        // BitMapAddMarker doesn't leave the replay dictionary referencing a marker the JS
        // side never created (which would re-add a phantom on the next provider swap).
        if (await SafeInvokeAsync(_js.BitMapAddMarker(JsObject, _MapId, marker.Id, ToMarkerPayload(marker)), nameof(AddMarker)))
        {
            _markerState[marker.Id] = marker;
            await NotifyMarkerListChanged();
        }
    }

    /// <summary>Remove a single marker by its id.</summary>
    public async ValueTask RemoveMarker(string markerId)
    {
        if (Rejects(CheckKey(markerId, nameof(markerId)), nameof(RemoveMarker))) return;
        if (_initialized is false) return;

        if (IsClustering)
        {
            if (_markerState.Remove(markerId))
            {
                await PushClusteredMarkersAsync(nameof(RemoveMarker));
                await NotifyMarkerListChanged();
            }
            // A popup for a marker that is no longer on the map would hang in space - true
            // whether the marker went through the clustering layer or straight to the provider.
            if (_openPopupMarker?.Id == markerId) await ClosePopup();
            return;
        }

        if (await SafeInvokeAsync(_js.BitMapRemoveMarker(JsObject, _MapId, markerId), nameof(RemoveMarker)))
        {
            _markerState.Remove(markerId);
            await NotifyMarkerListChanged();
        }

        if (_openPopupMarker?.Id == markerId) await ClosePopup();
    }

    /// <summary>Remove all markers from the map.</summary>
    public async ValueTask ClearMarkers()
    {
        if (_initialized is false) return;

        if (IsClustering)
        {
            _markerState.Clear();
            await PushClusteredMarkersAsync(nameof(ClearMarkers));
            await NotifyMarkerListChanged();
            await ClosePopup();
            return;
        }

        if (await SafeInvokeAsync(_js.BitMapClearMarkers(JsObject, _MapId), nameof(ClearMarkers)))
        {
            _markerState.Clear();
            await NotifyMarkerListChanged();
        }

        await ClosePopup();
    }

    /// <summary>Move an existing marker to a new position.</summary>
    public async ValueTask SetMarkerPosition(string markerId, BitMapLatLng position)
    {
        if (Rejects(CheckKey(markerId, nameof(markerId)), nameof(SetMarkerPosition))) return;
        if (_initialized is false) return;

        if (IsClustering)
        {
            if (_markerState.TryGetValue(markerId, out var clustered))
            {
                _markerState[markerId] = CloneWithPosition(clustered, position);
                await PushClusteredMarkersAsync(nameof(SetMarkerPosition));
                await NotifyMarkerListChanged();
            }
            return;
        }

        // Keep the snapshot in sync so a later replay places the marker at its current
        // position. We only commit the position update after the JS side accepted it,
        // otherwise a replay would relocate the marker even though the live map didn't.
        if (await SafeInvokeAsync(_js.BitMapSetMarkerPosition(JsObject, _MapId, markerId, position.Latitude, position.Longitude), nameof(SetMarkerPosition)))
        {
            if (_markerState.TryGetValue(markerId, out var prev))
            {
                _markerState[markerId] = CloneWithPosition(prev, position);
                await NotifyMarkerListChanged();
            }
        }
    }

    /// <summary>
    /// Opens the <see cref="MarkerPopupTemplate"/> popup for a marker. Does nothing when no
    /// template is set - use <see cref="OpenMarkerPopup"/> for the provider's own popup.
    /// </summary>
    public async ValueTask OpenPopup(string markerId)
    {
        if (Rejects(CheckKey(markerId, nameof(markerId)), nameof(OpenPopup))) return;
        if (_initialized is false) return;

        if (MarkerPopupTemplate is null) return;
        if (_markerState.TryGetValue(markerId, out var marker) is false) return;

        _openPopupMarker = marker;
        await InvokeAsync(StateHasChanged);

        // The element only exists after the render above, so the anchor is attached afterwards. The pan
        // that brings the popup into view is not essential motion, so reduced motion makes it a jump.
        await SafeInvokeAsync(
            _js.BitMapChromeTrackAnchor(_MapId, _PopupAnchorId, marker.Position.Latitude, marker.Position.Longitude,
                                        PopupAutoPan, ShouldAnimate(true, false)),
            nameof(OpenPopup));

        // A dialog nobody is standing in is a dialog whose Escape handler never fires and whose
        // content a screen reader never reaches - the WAI-ARIA pattern puts focus inside it on
        // open, and returns it to the opener on close.
        if (_popupElement.Id is not null)
        {
            try { await _popupElement.FocusAsync(preventScroll: true); }
            catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(OpenPopup)); }
        }

        if (OnPopupOpened.HasDelegate is false) return;
        try { await OnPopupOpened.InvokeAsync(marker); }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnPopupOpened)); }
    }

    /// <summary>Closes the <see cref="MarkerPopupTemplate"/> popup, if one is open.</summary>
    /// <param name="restoreFocus">
    /// Return keyboard focus to the map canvas. On by default when the popup is dismissed from the
    /// keyboard; a close triggered by something other than the popup itself passes false so focus
    /// is not yanked away from wherever the user actually is.
    /// </param>
    public async ValueTask ClosePopup(bool restoreFocus = false)
    {
        if (_openPopupMarker is null) return;

        _openPopupMarker = null;
        await SafeInvokeAsync(_js.BitMapChromeUntrackAnchor(_MapId), nameof(ClosePopup));
        await InvokeAsync(StateHasChanged);

        if (restoreFocus)
        {
            // Blazor's own focus call rather than an interop helper of ours - the canvas is an
            // element this component already holds a reference to.
            try { await _mapElement.FocusAsync(); }
            catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(ClosePopup)); }
        }

        if (OnPopupClosed.HasDelegate is false) return;
        try { await OnPopupClosed.InvokeAsync(); }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnPopupClosed)); }
    }

    /// <summary>Open the popup of the marker with the given id.</summary>
    /// <remarks>
    /// Does nothing while <see cref="Clustering"/> has that marker grouped into a bubble - it is
    /// not on the map to open. Zoom past <see cref="BitMapClustering.MaxZoom"/>, or expand its
    /// cluster, first.
    /// </remarks>
    public async ValueTask OpenMarkerPopup(string markerId)
    {
        if (Rejects(CheckKey(markerId, nameof(markerId)), nameof(OpenMarkerPopup))) return;
        if (_initialized is false) return;

        await SafeInvokeAsync(_js.BitMapOpenMarkerPopup(JsObject, _MapId, markerId), nameof(OpenMarkerPopup));
    }

    /// <summary>
    /// Closes the provider's own marker popup - the counterpart of <see cref="OpenMarkerPopup"/>. Use
    /// <see cref="ClosePopup"/> for the <see cref="MarkerPopupTemplate"/> one.
    /// </summary>
    /// <returns><c>true</c> when a popup was open and has been closed.</returns>
    public async ValueTask<bool> CloseMarkerPopup()
    {
        if (_initialized is false) return false;

        return await SafeInvokeAsync(_js.BitMapCloseMarkerPopup(JsObject, _MapId), nameof(CloseMarkerPopup)) ?? false;
    }

    /// <summary>Replace all markers in a single batch operation.</summary>
    /// <remarks>
    /// One interop call regardless of how many markers there are, so prefer it over a loop of
    /// <see cref="AddMarker"/> - each of those is its own round-trip (a SignalR message under
    /// Blazor Server). Only the markers missing from the new set are removed; one that keeps its
    /// id is updated in place, as <see cref="AddMarker"/> does. The markers are then put in the
    /// order of the new set, as a set built from scratch would be: the order a keyboard tabs
    /// through them in, and the one a provider that draws them in the order they were added
    /// stacks them in. A null marker, or one with a blank id, is left out and reported rather than failing the whole set.
    /// </remarks>
    public async ValueTask SyncMarkers(IEnumerable<BitMapMarker> markers)
    {
        if (Rejects(markers is null ? $"{nameof(markers)} is null." : null, nameof(SyncMarkers))) return;
        if (_initialized is false) return;

        var list = ValidMarkers(markers, nameof(SyncMarkers));

        // A wholesale replace can drop or move the marker an open popup belongs to, so the id is
        // taken before the snapshot is rewritten and the popup reconciled against it afterwards -
        // the same contract RemoveMarker and ClearMarkers already honour.
        var openId = _openPopupMarker?.Id;

        if (IsClustering)
        {
            // The clustering layer builds its own payloads from the snapshot, so no per-marker
            // payload is built here.
            _markerState.Clear();
            foreach (var m in list) _markerState[m.Id] = m;
            await PushClusteredMarkersAsync(nameof(SyncMarkers));
            await NotifyMarkerListChanged();
            await ReconcileOpenPopupAsync(openId);
            return;
        }

        var payload = new object[list.Count];
        var ids = new string[list.Count];
        var i = 0;
        foreach (var m in list)
        {
            ids[i] = m.Id;
            payload[i] = ToMarkerPayload(m);
            i++;
        }

        // Defer the snapshot rewrite until the JS-side bulk replace succeeds. If interop
        // failed we keep the previous _markerState so a provider swap still replays the
        // last state the JS layer actually rendered.
        if (await SafeInvokeAsync(_js.BitMapSyncMarkers(JsObject, _MapId, ids, payload), nameof(SyncMarkers)))
        {
            _markerState.Clear();
            foreach (var m in list)
            {
                _markerState[m.Id] = m;
            }
            await NotifyMarkerListChanged();
            await ReconcileOpenPopupAsync(openId);
        }
    }

    /// <summary>Add a polyline vector layer.</summary>
    public async ValueTask AddPolyline(string layerId, IReadOnlyList<BitMapLatLng> path, BitMapVectorPathStyle? style = null)
    {
        if (Rejects(CheckKey(layerId, nameof(layerId))
                    ?? (path is null ? $"{nameof(path)} is null." : BitMapValidation.CheckPointCount(path.Count, 2, nameof(path), "polyline")),
                    nameof(AddPolyline))) return;
        if (_initialized is false) return;

        var snapshot = new PolylineSnapshot(layerId, [.. path], style);
        if (await SafeInvokeAsync(_js.BitMapAddPolyline(JsObject, _MapId, layerId, ToLatLngArray(path), ToStylePayload(style)), nameof(AddPolyline)))
        {
            _vectorState[layerId] = snapshot;
            // Adding under an id that was hidden draws it, so the hidden flag has to go with it -
            // otherwise IsLayerVisible would report false for a layer that is plainly on screen.
            _hiddenLayers.Remove(layerId);
        }
    }

    /// <summary>Add a polygon vector layer.</summary>
    public async ValueTask AddPolygon(string layerId, IReadOnlyList<BitMapLatLng> ring, BitMapVectorPathStyle? style = null)
    {
        if (Rejects(CheckKey(layerId, nameof(layerId))
                    ?? (ring is null ? $"{nameof(ring)} is null." : BitMapValidation.CheckPointCount(ring.Count, 3, nameof(ring), "polygon")),
                    nameof(AddPolygon))) return;
        if (_initialized is false) return;

        var snapshot = new PolygonSnapshot(layerId, [.. ring], style);
        if (await SafeInvokeAsync(_js.BitMapAddPolygon(JsObject, _MapId, layerId, ToLatLngArray(ring), ToStylePayload(style)), nameof(AddPolygon)))
        {
            _vectorState[layerId] = snapshot;
            _hiddenLayers.Remove(layerId);
        }
    }

    /// <summary>Add a circle vector layer (radius in meters).</summary>
    public async ValueTask AddCircle(string layerId, BitMapLatLng center, double radiusMeters, BitMapVectorPathStyle? style = null)
    {
        if (Rejects(CheckKey(layerId, nameof(layerId)) ?? BitMapValidation.CheckRadius(radiusMeters, nameof(radiusMeters)), nameof(AddCircle))) return;
        if (_initialized is false) return;

        if (await SafeInvokeAsync(_js.BitMapAddCircle(JsObject, _MapId, layerId, center.Latitude, center.Longitude, radiusMeters, ToStylePayload(style)), nameof(AddCircle)))
        {
            _vectorState[layerId] = new CircleSnapshot(layerId, center, radiusMeters, style);
            _hiddenLayers.Remove(layerId);
        }
    }

    /// <summary>Add a rectangle vector layer.</summary>
    public async ValueTask AddRectangle(string layerId, BitMapLatLngBounds bounds, BitMapVectorPathStyle? style = null)
    {
        if (Rejects(CheckKey(layerId, nameof(layerId)), nameof(AddRectangle))) return;
        if (_initialized is false) return;

        if (await SafeInvokeAsync(_js.BitMapAddRectangle(JsObject, _MapId, layerId,
            bounds.SouthWest.Latitude, bounds.SouthWest.Longitude,
            bounds.NorthEast.Latitude, bounds.NorthEast.Longitude,
            ToStylePayload(style)), nameof(AddRectangle)))
        {
            _vectorState[layerId] = new RectangleSnapshot(layerId, bounds, style);
            _hiddenLayers.Remove(layerId);
        }
    }

    /// <summary>Add a GeoJSON layer rendered with the given style.</summary>
    /// <remarks>
    /// The GeoJSON is passed through as a string rather than a modelled object graph: it is
    /// already the wire format, so serializing it twice would be pure overhead on large payloads.
    /// </remarks>
    public async ValueTask AddGeoJson(string layerId, string geoJson, BitMapVectorPathStyle? style = null)
    {
        if (Rejects(CheckKey(layerId, nameof(layerId)) ?? CheckKey(geoJson, nameof(geoJson)), nameof(AddGeoJson))) return;
        if (_initialized is false) return;

        if (await SafeInvokeAsync(_js.BitMapAddGeoJson(JsObject, _MapId, layerId, geoJson, ToStylePayload(style)), nameof(AddGeoJson)))
        {
            _vectorState[layerId] = new GeoJsonSnapshot(layerId, geoJson, style);
            _hiddenLayers.Remove(layerId);
        }
    }

    /// <summary>
    /// Shows or hides a vector layer without discarding it.
    /// <para>
    /// The layer's definition is kept, so hiding and showing again costs no re-declaration - and
    /// unlike a zero opacity, a hidden layer stops hit-testing, so it cannot swallow clicks meant
    /// for what is underneath it.
    /// </para>
    /// Does nothing for an id no layer has been added under.
    /// </summary>
    public async ValueTask SetLayerVisible(string layerId, bool visible)
    {
        if (Rejects(CheckKey(layerId, nameof(layerId)), nameof(SetLayerVisible))) return;
        if (_initialized is false) return;

        if (_vectorState.TryGetValue(layerId, out var snapshot) is false)
        {
            Rejects($"BitMap has no vector layer with id '{layerId}'.", nameof(SetLayerVisible));
            return;
        }

        if (visible)
        {
            if (_hiddenLayers.Remove(layerId) is false) return;
            await AddVectorLayerAsync(snapshot, nameof(SetLayerVisible));
        }
        else
        {
            if (_hiddenLayers.Add(layerId) is false) return;
            await SafeInvokeAsync(_js.BitMapRemoveLayer(JsObject, _MapId, layerId), nameof(SetLayerVisible));
        }
    }

    /// <summary>Whether a vector layer is currently drawn. Unknown ids report false.</summary>
    public bool IsLayerVisible(string layerId)
        => layerId is not null && _vectorState.ContainsKey(layerId) && _hiddenLayers.Contains(layerId) is false;

    /// <summary>
    /// Restyles an existing vector layer, keeping its geometry.
    /// <para>
    /// The layer is redrawn with the new style; a layer that is currently hidden keeps the style
    /// for whenever it is shown again.
    /// </para>
    /// Does nothing for an id no layer has been added under.
    /// </summary>
    public async ValueTask SetLayerStyle(string layerId, BitMapVectorPathStyle? style)
    {
        if (Rejects(CheckKey(layerId, nameof(layerId)), nameof(SetLayerStyle))) return;
        if (_initialized is false) return;

        if (_vectorState.TryGetValue(layerId, out var snapshot) is false)
        {
            Rejects($"BitMap has no vector layer with id '{layerId}'.", nameof(SetLayerStyle));
            return;
        }

        var restyled = snapshot.WithStyle(style);
        _vectorState[layerId] = restyled;

        if (_hiddenLayers.Contains(layerId)) return;
        await AddVectorLayerAsync(restyled, nameof(SetLayerStyle));
    }

    /// <summary>Remove a vector layer by id.</summary>
    public async ValueTask RemoveLayer(string layerId)
    {
        if (Rejects(CheckKey(layerId, nameof(layerId)), nameof(RemoveLayer))) return;
        if (_initialized is false) return;

        if (await SafeInvokeAsync(_js.BitMapRemoveLayer(JsObject, _MapId, layerId), nameof(RemoveLayer)))
        {
            _vectorState.Remove(layerId);
            _hiddenLayers.Remove(layerId);
        }
    }

    /// <summary>Remove all vector layers.</summary>
    public async ValueTask ClearVectorLayers()
    {
        if (_initialized is false) return;

        if (await SafeInvokeAsync(_js.BitMapClearVectorLayers(JsObject, _MapId), nameof(ClearVectorLayers)))
        {
            _vectorState.Clear();
            _hiddenLayers.Clear();
        }
    }

    /// <summary>Add a tile overlay (raster XYZ layer) above the base map.</summary>
    /// <remarks>An overlay that does not validate (see <see cref="BitMapTileOverlay.Validate"/>) is not added, and is reported.</remarks>
    public async ValueTask AddTileOverlay(BitMapTileOverlay overlay)
    {
        if (Rejects(overlay is null ? $"{nameof(overlay)} is null." : null, nameof(AddTileOverlay))) return;

        // The overlay is a plain C# type and validates the .NET way; the component never throws, so what it says is
        // wrong is reported instead and the overlay left off the map.
        try { overlay.Validate(); }
        catch (ArgumentException ex)
        {
            Rejects(ex.Message, nameof(AddTileOverlay));
            return;
        }

        if (_initialized is false) return;

        if (await SafeInvokeAsync(_js.BitMapAddTileOverlay(JsObject, _MapId, ToTileOverlayPayload(overlay)), nameof(AddTileOverlay)))
        {
            _tileOverlayState[overlay.Id] = overlay;
            _hiddenTileOverlays.Remove(overlay.Id);
        }
    }

    /// <summary>
    /// Shows or hides a tile overlay without discarding it. Its definition is kept, so showing it
    /// again needs no re-declaration.
    /// Does nothing for an id no overlay has been added under.
    /// </summary>
    public async ValueTask SetTileOverlayVisible(string overlayId, bool visible)
    {
        if (Rejects(CheckKey(overlayId, nameof(overlayId)), nameof(SetTileOverlayVisible))) return;
        if (_initialized is false) return;

        if (_tileOverlayState.TryGetValue(overlayId, out var overlay) is false)
        {
            Rejects($"BitMap has no tile overlay with id '{overlayId}'.", nameof(SetTileOverlayVisible));
            return;
        }

        if (visible)
        {
            if (_hiddenTileOverlays.Remove(overlayId) is false) return;
            await SafeInvokeAsync(_js.BitMapAddTileOverlay(JsObject, _MapId, ToTileOverlayPayload(overlay)), nameof(SetTileOverlayVisible));
        }
        else
        {
            if (_hiddenTileOverlays.Add(overlayId) is false) return;
            await SafeInvokeAsync(_js.BitMapRemoveTileOverlay(JsObject, _MapId, overlayId), nameof(SetTileOverlayVisible));
        }
    }

    /// <summary>Whether a tile overlay is currently drawn. Unknown ids report false.</summary>
    public bool IsTileOverlayVisible(string overlayId)
        => overlayId is not null && _tileOverlayState.ContainsKey(overlayId) && _hiddenTileOverlays.Contains(overlayId) is false;

    /// <summary>
    /// Changes a tile overlay's opacity, which is how a raster overlay is usually blended against
    /// the basemap underneath it.
    /// Does nothing for an id no overlay has been added under.
    /// </summary>
    public async ValueTask SetTileOverlayOpacity(string overlayId, double opacity)
    {
        if (Rejects(CheckKey(overlayId, nameof(overlayId)), nameof(SetTileOverlayOpacity))) return;
        if (_initialized is false) return;

        if (_tileOverlayState.TryGetValue(overlayId, out var overlay) is false)
        {
            Rejects($"BitMap has no tile overlay with id '{overlayId}'.", nameof(SetTileOverlayOpacity));
            return;
        }

        // Opacity clamps itself on the way in, so a non-finite or out-of-range value here is
        // corrected rather than rejected.
        var updated = overlay with { Opacity = opacity };
        _tileOverlayState[overlayId] = updated;

        if (_hiddenTileOverlays.Contains(overlayId)) return;
        await SafeInvokeAsync(_js.BitMapAddTileOverlay(JsObject, _MapId, ToTileOverlayPayload(updated)), nameof(SetTileOverlayOpacity));
    }

    /// <summary>Remove a tile overlay by id.</summary>
    public async ValueTask RemoveTileOverlay(string overlayId)
    {
        if (Rejects(CheckKey(overlayId, nameof(overlayId)), nameof(RemoveTileOverlay))) return;
        if (_initialized is false) return;

        if (await SafeInvokeAsync(_js.BitMapRemoveTileOverlay(JsObject, _MapId, overlayId), nameof(RemoveTileOverlay)))
        {
            _tileOverlayState.Remove(overlayId);
            _hiddenTileOverlays.Remove(overlayId);
        }
    }

    /// <summary>
    /// Remove every tile overlay, leaving the base map alone. The counterpart of
    /// <see cref="ClearMarkers"/> and <see cref="ClearVectorLayers"/>.
    /// </summary>
    public async ValueTask ClearTileOverlays()
    {
        if (_initialized is false) return;

        // Removed one at a time rather than through a bulk call: the overlays are keyed on the JS
        // side too, and a per-id remove is the one operation every backend already implements.
        foreach (var overlayId in _tileOverlayState.Keys.ToList())
        {
            if (_hiddenTileOverlays.Contains(overlayId)) continue;
            await SafeInvokeAsync(_js.BitMapRemoveTileOverlay(JsObject, _MapId, overlayId), nameof(ClearTileOverlays));
        }

        _tileOverlayState.Clear();
        _hiddenTileOverlays.Clear();
    }



    // The script goes on reporting until the teardown has detached it, so every callback below returns
    // once the teardown has begun: what it reports on is a map that is going away.
    [JSInvokable("OnClick")]
    public async Task _OnClick(JsonElement e)
    {
        if (Gone) return;

        // A click on the map is a click outside the popup - the usual way to dismiss one. The
        // popup itself never reaches here: it is a sibling of the canvas, not a part of it.
        if (_openPopupMarker is not null) await ClosePopup();

        await InvokeUserCallback(OnClick, ReadLatLng, e, nameof(OnClick));
    }

    [JSInvokable("OnDoubleClick")]
    public Task _OnDoubleClick(JsonElement e) =>
        Gone ? Task.CompletedTask : InvokeUserCallback(OnDoubleClick, ReadLatLng, e, nameof(OnDoubleClick));

    [JSInvokable("OnContextMenu")]
    public Task _OnContextMenu(JsonElement e) =>
        Gone ? Task.CompletedTask : InvokeUserCallback(OnContextMenu, ReadLatLng, e, nameof(OnContextMenu));

    [JSInvokable("OnViewChanged")]
    public async Task _OnViewChanged(JsonElement e)
    {
        if (Gone) return;

        BitMapViewState view;
        try { view = ParseViewState(e); }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnViewChanged));
            return;
        }

        _lastView = view;

        // Clusters are computed in screen space, so they are only correct for the zoom they were
        // computed at - a settled pan or zoom has to recompute them. The providers already coalesce
        // this notification, so this is one extra call per settled view change, not per frame.
        if (IsClustering) await SafeInvokeAsync(_js.BitMapClusterRender(_MapId), nameof(Clustering));

        if (AnnounceViewChanges) await AnnounceView(view);

        await WriteCameraBackAsync(view);

        if (OnViewChanged.HasDelegate is false) return;
        try { await OnViewChanged.InvokeAsync(view); }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnViewChanged)); }
    }

    /// <summary>
    /// Publishes a map-reported viewport to the two-way <see cref="Center"/> / <see cref="Zoom"/>
    /// parameters, with the echo guard raised so the resulting parameter write does not read as a
    /// request to move the map again.
    /// </summary>
    private async Task WriteCameraBackAsync(BitMapViewState view)
    {
        if (CenterChanged.HasDelegate is false && ZoomChanged.HasDelegate is false) return;

        _applyingCameraFromMap = true;
        try
        {
            // Each half is written only when it is actually bound. Assigning an unbound one would
            // still set the backing parameter, quietly turning a null "the provider owns this"
            // into a value the component then treats as a requested camera.
            if (CenterChanged.HasDelegate) await AssignCenter(view.Center);
            if (ZoomChanged.HasDelegate) await AssignZoom(view.Zoom);
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnViewChanged));
        }
        finally
        {
            _applyingCameraFromMap = false;
        }
    }

    [JSInvokable("OnMarkerClick")]
    public async Task _OnMarkerClick(string markerId)
    {
        if (Gone) return;

        // A cluster bubble is drawn as a marker, so it arrives here - but it is not one of the
        // caller's markers and must not be reported as one.
        if (IsClusterBubble(markerId))
        {
            await HandleClusterClick(markerId);
            return;
        }

        // A template popup opens on the same click that reports the marker, so a consumer who
        // wants both gets both.
        if (MarkerPopupTemplate is not null) await OpenPopup(markerId);

        await InvokeMarkerCallback(OnMarkerClick, markerId, nameof(OnMarkerClick));
    }

    [JSInvokable("OnMarkerDoubleClick")]
    public async Task _OnMarkerDoubleClick(string markerId)
    {
        if (Gone) return;

        // The built-in providers keep a bubble's double-click to themselves - the click of the pair
        // that expands it has been reported already - so this only guards against a provider that
        // does not.
        if (IsClusterBubble(markerId)) return;

        await InvokeMarkerCallback(OnMarkerDoubleClick, markerId, nameof(OnMarkerDoubleClick));
    }

    /// <summary>
    /// Prefix the clustering layer stamps on a generated bubble's id. Kept in step with
    /// <c>BitMapCluster.clusterIdPrefix</c> in BitMapCluster.ts.
    /// </summary>
    private const string ClusterIdPrefix = "__bitmap_cluster_";

    /// <summary>
    /// Whether an id the provider reported is a cluster bubble's rather than one of the caller's markers.
    /// </summary>
    private bool IsClusterBubble(string markerId) => IsClustering && markerId.StartsWith(ClusterIdPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Raises a callback that takes a marker's id. A consumer-thrown exception in their handler must not
    /// propagate back into JS as an unhandled exception (which would surface as a circuit-breaking error
    /// in Blazor Server / WASM), so it surfaces through <see cref="OnInteropError"/> instead.
    /// </summary>
    private async Task InvokeMarkerCallback(EventCallback<string> callback, string markerId, string callbackName)
    {
        if (callback.HasDelegate is false) return;
        try
        {
            await callback.InvokeAsync(markerId);
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, callbackName);
        }
    }

    private async Task HandleClusterClick(string clusterId)
    {
        var count = 0;
        try
        {
            // expand() reports how many markers the bubble stood for either way, and only zooms
            // when asked to - so the count costs no second round-trip, and a consumer who handles
            // the click themselves still learns how big the bubble was.
            // The zoom into a bubble is a camera move like any other, so it honours reduced motion too.
            count = await _js.BitMapClusterExpand(_MapId, clusterId,
                Clustering!.ExpandPaddingPixels, Clustering!.ZoomOnClick, ShouldAnimate(true, false));
        }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(OnClusterClick)); }

        if (OnClusterClick.HasDelegate is false) return;
        try { await OnClusterClick.InvokeAsync(new BitMapClusterClickArgs { ClusterId = clusterId, Count = count }); }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnClusterClick)); }
    }

    [JSInvokable("OnMarkerDragEnd")]
    public async Task _OnMarkerDragEnd(string markerId, JsonElement position)
    {
        if (Gone) return;
        if (OnMarkerDragEnd.HasDelegate is false && _markerState.Count == 0) return;

        // Keep the snapshot fresh so a replay after a provider swap drops the marker at its
        // current dragged-to position rather than its original definition.
        BitMapLatLng pos;
        try { pos = ReadLatLng(position); }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnMarkerDragEnd));
            return;
        }

        if (_markerState.TryGetValue(markerId, out var prev))
        {
            _markerState[markerId] = CloneWithPosition(prev, pos);
            await NotifyMarkerListChanged();
        }

        if (OnMarkerDragEnd.HasDelegate is false) return;
        try
        {
            await OnMarkerDragEnd.InvokeAsync(new BitMapMarkerDragEndArgs { Id = markerId, Position = pos });
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnMarkerDragEnd));
        }
    }

    [JSInvokable("OnVectorClick")]
    public async Task _OnVectorClick(string layerId, string kind, JsonElement position)
    {
        if (Gone || OnVectorClick.HasDelegate is false) return;
        try
        {
            await OnVectorClick.InvokeAsync(new BitMapVectorClickArgs { LayerId = layerId, Kind = kind, Position = ReadLatLng(position) });
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnVectorClick));
        }
    }

    [JSInvokable("OnGeoJsonFeatureClick")]
    public async Task _OnGeoJsonFeatureClick(string layerId, JsonElement properties)
    {
        if (Gone || OnGeoJsonFeatureClick.HasDelegate is false) return;
        try
        {
            await OnGeoJsonFeatureClick.InvokeAsync(new BitMapGeoJsonFeatureClickArgs { LayerId = layerId, Properties = properties });
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnGeoJsonFeatureClick));
        }
    }

    [JSInvokable("OnFullscreenChanged")]
    public async Task _OnFullscreenChanged(bool isFullscreen)
    {
        if (Gone || _isFullscreen == isFullscreen) return;
        _isFullscreen = isFullscreen;
        await InvokeAsync(StateHasChanged);

        if (OnFullscreenChanged.HasDelegate is false) return;
        try { await OnFullscreenChanged.InvokeAsync(isFullscreen); }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnFullscreenChanged)); }
    }

    [JSInvokable("OnRenderContextLost")]
    public async Task _OnRenderContextLost()
    {
        if (Gone) return;

        // The map is still "initialized" from the component's point of view - the instance and
        // its state are intact, only the GPU surface is gone - so IsReady stays true and the
        // consumer decides whether to tear down or wait for a restore.
        await SetLoadState(BitMapLoadState.Failed);
        try
        {
            await OnRenderContextLost.InvokeAsync();
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnRenderContextLost));
        }
    }

    [JSInvokable("OnRenderContextRestored")]
    public async Task _OnRenderContextRestored()
    {
        if (Gone) return;

        if (_initialized) await SetLoadState(BitMapLoadState.Ready);
        try
        {
            await OnRenderContextRestored.InvokeAsync();
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnRenderContextRestored));
        }
    }

    /// <summary>
    /// The theme or the color scheme changed the colors the map paints its own images and shapes in. The
    /// providers resolve a color once, as a pin or a shape is added, so each one that follows the theme -
    /// its color left to the theme, or written as a variable of it - is drawn again.
    /// </summary>
    [JSInvokable("OnThemeChanged")]
    public async Task _OnThemeChanged()
    {
        try { await _lifecycleGate.WaitAsync(); }
        catch (ObjectDisposedException) { return; /* disposed mid-flight */ }

        try
        {
            if (Gone || _initialized is false || _activeProvider is null) return;

            if (IsClustering)
            {
                // A new set always re-renders, and the bubbles and the pins alike are drawn afresh from it.
                await PushClusteredMarkersAsync(nameof(_OnThemeChanged));
            }
            else
            {
                await ApplyMarkerDeltaAsync([], [.. _markerState.Values.Where(m => m.IconUrl is null && FollowsTheme(m.Color))], _ => nameof(_OnThemeChanged));
            }

            foreach (var snap in _vectorState.Values)
            {
                if (_hiddenLayers.Contains(snap.LayerId)) continue;
                if (snap.Style is { } style && FollowsTheme(style.Color) is false && (style.FillColor is null || FollowsTheme(style.FillColor) is false)) continue;
                await AddVectorLayerAsync(snap, nameof(_OnThemeChanged));
            }
        }
        finally
        {
            try { _lifecycleGate.Release(); } catch (ObjectDisposedException) { }
        }

        // Unset, or written in terms of something a theme or a scheme decides.
        static bool FollowsTheme(string? color) => color is null
            || color.Contains("var(", StringComparison.OrdinalIgnoreCase)
            || color.Contains("light-dark(", StringComparison.OrdinalIgnoreCase)
            || color.Contains("currentcolor", StringComparison.OrdinalIgnoreCase);
    }



    protected override string RootElementClass => "bit-map";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender is false) return;

        // Prerender / static SSR: there is no browser yet, so leave the component in Idle and
        // let the interactive render pass do the work.
        if (_js.IsRuntimeInvalid()) return;

        // Wait for visibility BEFORE taking the lifecycle gate: this can block for as long as it
        // takes the user to scroll, and holding the gate would stall a Provider change or a
        // dispose behind it.
        if (LazyLoad)
        {
            try
            {
                await _js.BitMapChromeWaitForVisible(_CanvasId, _mapElement, LazyLoadRootMargin);
            }
            catch (Exception ex)
            {
                // A failed observer must not mean "no map ever" - fall through and initialize now.
                await RaiseInteropError(BitMapInteropErrorSource.Init, ex, nameof(LazyLoad));
            }
            if (Gone) return;
        }

        await SetLoadState(BitMapLoadState.Loading);

        // Teardown disposes the gate, and cancelling the visibility wait above resumes this
        // method inside DisposeAsync - so both the wait and the release have to tolerate a
        // gate that is already gone.
        try { await _lifecycleGate.WaitAsync(); }
        catch (ObjectDisposedException) { return; /* disposed mid-flight */ }

        try
        {
            if (Gone) return;

            var initial = Provider ?? new TMapProvider();
            if (BitMapValidation.CheckJsObjectName(initial.JsObjectName) is { } nameError)
            {
                // A name that breaks out of the JS identifier shape would be an injection vector, so the map is never
                // built from it - it shows its error state, and the developer is told why.
                await FailMisconfiguredInit(new InvalidOperationException(nameError));
                return;
            }

            // A WebGL-backed provider on a browser that cannot give out the context version it
            // needs renders a permanently blank canvas. Check first so the consumer sees a message
            // instead of an empty box.
            if (await HasWebGlSupport(initial.WebGlRequirement) is false)
            {
                await SetLoadState(BitMapLoadState.Unsupported);
                return;
            }

            // A failed script load leaves the map unbuildable, but it must not escape as an
            // unhandled exception - on Blazor Server that tears down the circuit, so a CDN
            // outage would take the whole page with it instead of showing the error state.
            if (await LoadAssetsAsync(initial) is false) return;
            if (Gone) return;

            // Build the options payload apart from the interop call so that a provider
            // configuration error (a missing token, an invalid URL, etc.) shows as the error state
            // it is, and reaches the developer, rather than being mistaken for an interop failure.
            // Built before creating the DotNetObjectReference so a payload exception
            // doesn't leak a live interop handle for a map that never initializes.
            object initOptions;
            try { initOptions = initial.BuildOptionsPayload(); }
            catch (Exception ex)
            {
                await FailMisconfiguredInit(ex);
                return;
            }

            _activeProvider = initial;
            _dotnetObj = DotNetObjectReference.Create(this);

            try
            {
                await _js.BitMapInit(initial.JsObjectName, _MapId, _CanvasId, _mapElement, _dotnetObj, initOptions);
            }
            catch (JSDisconnectedException ex)
            {
                CleanupFailedInit();
                await SetLoadState(BitMapLoadState.Failed, ex);
                await RaiseInteropError(BitMapInteropErrorSource.Init, ex, "first render");
                return;
            }
            catch (Exception ex)
            {
                // Most common cause: the canvas div was removed from the DOM before JS init ran
                // (parent component re-render or page navigation). Tear down rather than leaking
                // an interop handle.
                CleanupFailedInit();
                await SetLoadState(BitMapLoadState.Failed, ex);
                await RaiseInteropError(BitMapInteropErrorSource.Init, ex, "first render");
                return;
            }

            _initialized = true;
            await AttachChromeAsync();
            await ApplyMarkerDoubleClickAsync();
            _prefersReducedMotion = await ReadReducedMotionPreference();
        }
        finally
        {
            try { _lifecycleGate.Release(); } catch (ObjectDisposedException) { }
        }

        if (_initialized && Gone is false)
        {
            await SetLoadState(BitMapLoadState.Ready);

            // Bound parameters were assigned before the map existed, so apply them now. The camera
            // goes first: markers added against the pre-move viewport would otherwise be placed
            // and then immediately panned away from.
            _cameraParametersDirty = false;
            await PushCameraParametersAsync();
            // Clustering is configured before the markers land so the first set is grouped on the
            // way in rather than drawn individually and then regrouped.
            if (IsClustering) await ApplyClusteringAsync();
            if (Markers is not null) await ApplyMarkersAsync();
        }

        try
        {
            await OnReady.InvokeAsync();
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnReady));
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        CascadingParameters?.UpdateParameters(this);

        await base.OnParametersSetAsync();

        if (_cameraParametersDirty)
        {
            _cameraParametersDirty = false;
            await PushCameraParametersAsync();
        }

        // Re-install the chrome only when one of the options that shapes it actually changed.
        // Attaching rebuilds observers and listeners on the JS side, so doing it on every
        // re-render of a live map would be a wasted interop round-trip per render.
        if (_initialized && _chromeSignature != BuildChromeSignature())
        {
            await AttachChromeAsync();
        }

        if (_initialized) await ApplyMarkerDoubleClickAsync();
    }



    /// <summary>
    /// Records that <see cref="Center"/> or <see cref="Zoom"/> changed. The move itself is
    /// deferred to <c>OnParametersSetAsync</c> so a render that changed both pays one interop
    /// call rather than two.
    /// </summary>
    private ValueTask OnCameraParameterSet()
    {
        // A write that came from the map itself is an echo, not a request to move.
        if (_applyingCameraFromMap is false) _cameraParametersDirty = true;
        return ValueTask.CompletedTask;
    }

    private async ValueTask PushCameraParametersAsync()
    {
        if (_initialized is false) return;
        if (Center is null && Zoom is null) return;

        // A bound Zoom no backend accepts is reported once (log and OnInteropError) and left out of
        // the move; a valid bound Center beside it is still applied rather than dropped with it.
        var zoom = await ValidBoundZoom(Zoom, nameof(Zoom));
        if (Center is null && zoom is null) return;

        // Skip when the map is already there. Without this the loop never settles: moving the map
        // writes Center back, the parent re-renders, and that write would move the map again.
        if (_lastView is not null
            && (Center is null || AreCoordinatesEquivalent(Center.Value, _lastView.Center))
            && (zoom is null || Math.Abs(zoom.Value - _lastView.Zoom) < ZoomEpsilon))
        {
            return;
        }

        var center = Center ?? _lastView?.Center;

        // A camera the consumer asked for is not a gesture the user is watching, so it jumps
        // rather than animating - the same call with animate:true would fight a rapid @bind write.
        // SetZoom and SetView validate and report their own arguments, and report a failing
        // provider call through OnInteropError. The catches below are the last-resort net for
        // anything else an interop call can throw, since this runs inside OnParametersSetAsync and
        // must not escape a render as an unhandled exception.
        if (center is null)
        {
            // Zoom is bound but Center is not, and the map has not reported a viewport yet - so
            // there is no centre to restate. Push the zoom on its own rather than dropping it,
            // which is what an initial `@bind-Zoom` with no `@bind-Center` would otherwise do.
            // (Center is null here, so zoom is not.)
            try { await SetZoom(zoom!.Value, animate: false); }
            catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(Zoom)); }
            return;
        }

        try { await SetView(center.Value, zoom, animate: false); }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, nameof(Center)); }
    }

    /// <summary>
    /// The zoom a bound zoom parameter (<see cref="Zoom"/>, <see cref="MarkerListZoom"/>) asks for, or null - keep the
    /// current zoom - when it asks for none or for one no backend accepts. An out-of-range value is reported the way a
    /// rejected provider configuration is (<see cref="RejectProviderOptions"/>): through the log and through
    /// <see cref="OnInteropError"/>, once per bad value rather than on every render or every click.
    /// </summary>
    private async ValueTask<double?> ValidBoundZoom(double? zoom, string parameter)
    {
        if (BitMapValidation.CheckOptionalZoom(zoom, parameter) is not { } error)
        {
            _rejectedBoundZooms.Remove(parameter);
            return zoom;
        }

        // double.Equals, unlike ==, holds for NaN, so a bound NaN is reported once too.
        var value = zoom!.Value;
        if (_rejectedBoundZooms.TryGetValue(parameter, out var reported) && reported.Equals(value)) return null;
        _rejectedBoundZooms[parameter] = value;

        Rejects(error, parameter);
        await RaiseInteropError(BitMapInteropErrorSource.Imperative, new ArgumentOutOfRangeException(parameter, value, error), parameter);
        return null;
    }

    /// <summary>
    /// Two coordinates that differ below this are the same place for binding purposes. A map
    /// reports its centre as a float, so an exact comparison against a bound value would treat
    /// every echo as a change.
    /// </summary>
    private const double CoordinateEpsilon = 1e-9;
    private const double ZoomEpsilon = 1e-9;

    private static bool AreCoordinatesEquivalent(BitMapLatLng a, BitMapLatLng b)
        => Math.Abs(a.Latitude - b.Latitude) < CoordinateEpsilon
        && Math.Abs(a.Longitude - b.Longitude) < CoordinateEpsilon;

    /// <summary>
    /// True while the clustering layer, rather than the provider, decides which markers are drawn.
    /// </summary>
    private bool IsClustering => Clustering is not null;

    private async ValueTask OnClusteringSet()
    {
        if (_initialized is false) return;
        await ApplyClusteringAsync();
    }

    /// <summary>
    /// Enables, reconfigures or disables the clustering layer, then hands it the current marker set.
    /// Disabling gives the full set straight back to the provider, so turning it off leaves the map
    /// exactly as it would have been without it.
    /// </summary>
    private async ValueTask ApplyClusteringAsync()
    {
        if (IsClustering is false)
        {
            await SafeInvokeAsync(_js.BitMapClusterDisable(_MapId), nameof(Clustering));
            return;
        }

        var options = Clustering!;
        if (await SafeInvokeAsync(_js.BitMapClusterConfigure(_MapId, JsObject, new Dictionary<string, object?>
        {
            ["radius"] = options.RadiusPixels,
            ["maxZoom"] = options.MaxZoom,
            ["minPoints"] = options.MinPoints,
            ["color"] = options.Color,
            ["textColor"] = options.TextColor,
            ["cullOffscreen"] = options.CullOffscreen,
            ["maxRenderedMarkers"] = options.MaxRenderedMarkers,
            ["ariaLabelFormat"] = options.AriaLabelFormat,
        }), nameof(Clustering)) is false) return;

        await PushClusteredMarkersAsync(nameof(Clustering));
    }

    /// <summary>
    /// Hands the whole marker snapshot to the clustering layer, which decides what the provider
    /// actually draws. One call regardless of how many markers changed - the layer needs the full
    /// set anyway to recompute the grouping.
    /// </summary>
    private async ValueTask<bool> PushClusteredMarkersAsync(string callSite)
    {
        var ids = new string[_markerState.Count];
        var payloads = new object[_markerState.Count];
        var i = 0;
        foreach (var (id, marker) in _markerState)
        {
            ids[i] = id;
            payloads[i] = ToMarkerPayload(marker);
            i++;
        }

        return await SafeInvokeAsync(_js.BitMapClusterSetMarkers(_MapId, ids, payloads), callSite);
    }

    private async ValueTask OnMarkersSet()
    {
        // Before the map exists there is nothing to reconcile against; OnAfterRenderAsync applies
        // the initial collection once the provider is ready.
        if (_initialized is false) return;
        await ApplyMarkersAsync();
    }

    /// <summary>
    /// Reconciles the live marker set with <see cref="Markers"/>.
    /// <para>
    /// Markers compare by value, so this can tell an unchanged pin from a moved one and leave the
    /// unchanged ones alone. A changed one is updated in place by the provider, which keeps its
    /// element, its keyboard focus and an open popup or tooltip.
    /// </para>
    /// </summary>
    private async ValueTask ApplyMarkersAsync()
    {
        var openId = _openPopupMarker?.Id;

        var desired = Markers as IReadOnlyList<BitMapMarker> ?? Markers?.ToList() ?? [];

        // A marker that cannot be drawn is left out - and reported once, not on every render of the same list - so
        // the rest of the set still lands.
        if (desired.Any(m => CheckMarker(m) is not null))
        {
            if (_invalidMarkerReported is false)
            {
                _invalidMarkerReported = true;
                Rejects($"{nameof(Markers)} holds a null marker or one with a blank {nameof(BitMapMarker.Id)}; it is left off the map.", nameof(Markers));
            }

            desired = [.. desired.Where(m => CheckMarker(m) is null)];
        }

        var desiredById = new Dictionary<string, BitMapMarker>(desired.Count, StringComparer.Ordinal);
        foreach (var marker in desired)
        {
            // Last one wins, matching what the JS layer does with a duplicate id.
            desiredById[marker.Id] = marker;
        }

        var stale = _markerState.Keys.Where(id => desiredById.ContainsKey(id) is false).ToList();
        var changed = desiredById.Values.Where(m => _markerState.TryGetValue(m.Id, out var live) is false || live != m).ToList();

        if (stale.Count == 0 && changed.Count == 0) return;

        // Past roughly half the set the whole of it is replaced, which also puts the markers back in the order of the
        // list; a smaller change sends only what changed. Either is one interop call.
        // The clustering layer is handed the whole set whatever changed, so it is handed it once.
        if (IsClustering || desired.Count > 0 && stale.Count + changed.Count >= Math.Max(2, (desired.Count + 1) / 2))
        {
            await SyncMarkers(desired);
        }
        else
        {
            // An addMarker of a marker already on the map updates it in place, so an update needs no separate remove.
            var applied = await ApplyMarkerDeltaAsync(stale, changed, id => stale.Contains(id) ? nameof(RemoveMarker) : nameof(AddMarker));
            foreach (var id in applied)
            {
                if (desiredById.TryGetValue(id, out var marker)) _markerState[id] = marker;
                else _markerState.Remove(id);
            }

            if (applied.Count > 0) await NotifyMarkerListChanged();
        }

        // Reached on both paths: a wholesale replace is exactly the case where an open popup is
        // most likely to be pointing at a marker that is gone or has moved.
        await ReconcileOpenPopupAsync(openId);
    }

    /// <summary>
    /// Takes the stale markers off the live map and adds or updates the changed ones in one interop call, whatever
    /// their number: a call each is a round-trip each, a SignalR message and its answer under Blazor Server. Returns
    /// the ids the provider took; one it refused is reported through <see cref="OnInteropError"/> under the call site
    /// <paramref name="callSite"/> gives its id, and leaves the rest applied. The snapshot is the caller's to update.
    /// </summary>
    private async ValueTask<IReadOnlyCollection<string>> ApplyMarkerDeltaAsync(IReadOnlyList<string> stale, IReadOnlyList<BitMapMarker> changed, Func<string, string> callSite)
    {
        if (stale.Count + changed.Count == 0) return [];

        // One marker is the provider's own call, with no batch around it.
        if (stale.Count + changed.Count == 1)
        {
            var only = stale.Count == 1 ? stale[0] : changed[0].Id;
            return await SafeInvokeAsync(stale.Count == 1
                ? _js.BitMapRemoveMarker(JsObject, _MapId, only)
                : _js.BitMapAddMarker(JsObject, _MapId, only, ToMarkerPayload(changed[0])), callSite(only)) ? [only] : [];
        }

        var ids = new string[changed.Count];
        var payloads = new object[changed.Count];
        for (var i = 0; i < changed.Count; i++)
        {
            ids[i] = changed[i].Id;
            payloads[i] = ToMarkerPayload(changed[i]);
        }

        // The ids refused, each followed by why.
        string[]? refused = null;
        if (await SafeInvokeAsync(Apply(), callSite(stale.Count > 0 ? stale[0] : ids[0])) is false) return [];

        HashSet<string> applied = [.. stale, .. ids];
        for (var i = 0; i + 1 < (refused?.Length ?? 0); i += 2)
        {
            applied.Remove(refused![i]);
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, new JSException(refused[i + 1]), callSite(refused[i]));
        }

        return applied;

        async ValueTask Apply() => refused = await _js.BitMapChromeApplyMarkers(JsObject, _MapId, [.. stale], ids, payloads);
    }

    /// <summary>
    /// Keeps an open popup in step with the marker it belongs to: closed if that marker is gone,
    /// re-anchored and re-rendered if it moved or its data changed.
    /// </summary>
    private async ValueTask ReconcileOpenPopupAsync(string? openId)
    {
        if (openId is null || _openPopupMarker is null) return;

        if (_markerState.TryGetValue(openId, out var current) is false)
        {
            await ClosePopup();
            return;
        }

        if (current == _openPopupMarker) return;

        _openPopupMarker = current;
        await InvokeAsync(StateHasChanged);
        // No auto-pan: it is spent as the popup opens, and re-arming it on every update of a marker that
        // moves would pan the map back to the popup each time, fighting a user who has dragged elsewhere.
        // A pan still pending from the open is carried over by the script.
        await SafeInvokeAsync(
            _js.BitMapChromeTrackAnchor(_MapId, _PopupAnchorId, current.Position.Latitude, current.Position.Longitude,
                                        false, ShouldAnimate(true, false)),
            nameof(OpenPopup));
    }

    private async ValueTask OnProviderSet()
    {
        if (_js.IsRuntimeInvalid()) return;

        try { await _lifecycleGate.WaitAsync(); }
        catch (ObjectDisposedException) { return; /* disposed mid-flight */ }

        try
        {
            // First render hasn't run yet, or a previous init failed - nothing to sync.
            if (_initialized is false || _activeProvider is null) return;

            // When Provider is reset to null on a live component, treat it as "no change". The
            // alternative (silently swap to a default-constructed provider) would surprise
            // callers who simply un-set the parameter during a parent-component re-render.
            if (Provider is null) return;

            var effective = Provider;
            if (BitMapValidation.CheckJsObjectName(effective.JsObjectName) is { } nameError)
            {
                // The working map is left as it is rather than swapped to a backend it must never be built from.
                await RejectProviderOptions(effective, new InvalidOperationException(nameError));
                return;
            }

            var jsObjectChanged = !string.Equals(_activeProvider.JsObjectName, effective.JsObjectName, StringComparison.Ordinal);

            // A failed asset load leaves the current map alone - still shown, not covered by the
            // error overlay - rather than propagating out of SetParametersAsync, where it would
            // surface as an unhandled exception. It is reported through OnInteropError.
            if (await LoadAssetsAsync(effective, liveMap: true) is false) return;
            if (Gone) return;

            if (jsObjectChanged)
            {
                await SwapProviderAsync(effective);
                return;
            }

            // Same JS object - just sync the updated options. A configuration error in them leaves the
            // live map on the options it has, and is reported rather than mistaken for an interop failure.
            object syncOptions;
            try { syncOptions = effective.BuildOptionsPayload(); }
            catch (Exception ex)
            {
                await RejectProviderOptions(effective, ex);
                return;
            }

            try
            {
                await _js.BitMapSync(effective.JsObjectName, _MapId, syncOptions);
            }
            catch (JSDisconnectedException ex)
            {
                await RaiseInteropError(BitMapInteropErrorSource.Sync, ex);
                return;
            }
            catch (Exception ex)
            {
                await RaiseInteropError(BitMapInteropErrorSource.Sync, ex);
                return;
            }

            _activeProvider = effective;
            _rejectedProviderConfiguration = null;
        }
        finally
        {
            try { _lifecycleGate.Release(); } catch (ObjectDisposedException) { }
        }
    }

    private async ValueTask SwapProviderAsync(TMapProvider effective)
    {
        // Build (and implicitly validate) the new provider's options payload BEFORE
        // disposing the active map. If BuildOptionsPayload throws (missing token, invalid
        // URL, out-of-range zoom, etc.) the current map stays intact and the configuration
        // error is reported instead of leaving a torn-down backend that reports IsReady=true.
        object swapInitOptions;
        try { swapInitOptions = effective.BuildOptionsPayload(); }
        catch (Exception ex)
        {
            await RejectProviderOptions(effective, ex);
            return;
        }

        if (Gone) return;

        // The new backend may need WebGL - or a newer WebGL - than the old one did. Check before
        // tearing the working map down, so an unsupported swap leaves the existing map alone - still
        // shown, not covered by the Unsupported overlay, which is for a map that has nothing to show -
        // and is reported like any other provider the live map cannot take.
        if (await HasWebGlSupport(effective.WebGlRequirement) is false)
        {
            await RejectProviderOptions(effective, new NotSupportedException(
                $"This browser cannot give the provider the {effective.WebGlRequirement} context it needs; the map keeps its current provider."));
            return;
        }

        try { await _js.BitMapChromeDetach(_MapId); } catch { /* best effort */ }

        try
        {
            await _js.BitMapDispose(_activeProvider!.JsObjectName, _MapId);
        }
        catch (JSDisconnectedException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Dispose, ex, "provider swap");
            return;
        }
        catch (Exception ex)
        {
            // Best-effort dispose. Continue with re-init regardless.
            await RaiseInteropError(BitMapInteropErrorSource.Dispose, ex, "provider swap");
        }

        // The old JS instance is gone (or could not be disposed cleanly). Clear the
        // ready/active state up front so a failed re-init below cannot leave the
        // component reporting IsReady=true while pointing at a disposed backend.
        _initialized = false;
        _activeProvider = null;
        _markerDoubleClick = false;
        await SetLoadState(BitMapLoadState.Loading);

        if (Gone) return;

        // The old DotNetObjectReference is still bound to the disposed JS instance. Recycle it
        // for the new init: dispose it so we don't leak the GC handle and create a fresh one.
        _dotnetObj?.Dispose();
        _dotnetObj = DotNetObjectReference.Create(this);

        try
        {
            await _js.BitMapInit(effective.JsObjectName, _MapId, _CanvasId, _mapElement, _dotnetObj, swapInitOptions);
        }
        catch (JSDisconnectedException ex)
        {
            CleanupFailedInit();
            await SetLoadState(BitMapLoadState.Failed, ex);
            await RaiseInteropError(BitMapInteropErrorSource.Init, ex, "provider swap");
            return;
        }
        catch (Exception ex)
        {
            CleanupFailedInit();
            await SetLoadState(BitMapLoadState.Failed, ex);
            await RaiseInteropError(BitMapInteropErrorSource.Init, ex, "provider swap");
            return;
        }

        _activeProvider = effective;
        _rejectedProviderConfiguration = null;
        _initialized = true;
        await AttachChromeAsync();
        await ApplyMarkerDoubleClickAsync();
        // The camera goes back first: the new map was built from the provider's own Center/Zoom,
        // which is not necessarily where the user had panned to.
        _cameraParametersDirty = false;
        await PushCameraParametersAsync();
        // The clustering layer holds the name of the JS object it renders through, so a swap to a
        // different backend has to re-point it or it would keep syncing markers to the old one.
        // This also hands it the whole marker set again, which is why the replay below skips
        // markers while it is on.
        if (IsClustering) await ApplyClusteringAsync();
        await SetLoadState(BitMapLoadState.Ready);

        if (ReplayStateOnProviderSwap)
        {
            await ReplayImperativeStateAsync();
        }
        else if (Markers is not null && IsClustering is false)
        {
            // The declarative collection is this component's own state, not something the consumer
            // applied imperatively - so it is restored whether or not the replay opt-in is set.
            // Without this a provider swap silently empties a `Markers`-driven map.
            _markerState.Clear();
            await ApplyMarkersAsync();
        }

        // Fire OnReady again so consumers can rebuild their map state on the new provider.
        try
        {
            await OnReady.InvokeAsync();
        }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnReady));
        }
    }

    /// <summary>
    /// Loads the provider's stylesheets and scripts.
    /// Returns false when the scripts could not be loaded, which means the map cannot be built.
    /// <paramref name="liveMap"/> says a working map is already shown: a failure then leaves it shown,
    /// rather than covering it with the error state while the old map still runs underneath.
    /// </summary>
    private async ValueTask<bool> LoadAssetsAsync(TMapProvider provider, bool liveMap = false)
    {
        // Every mount asks, and the dedup lives on the JS side on purpose: it caches per
        // document - by the in-flight promise and by scanning what the document already
        // holds - which is the only scope that is right in every render mode. A .NET-side
        // cache would have to be per document too, and on Blazor Server a process serves
        // many of them: the first document to mount a map would mark the URLs loaded and
        // every later one would be told there is nothing to inject and fail on a provider
        // global that was never defined. What the round-trip costs is serialising the URL
        // list and awaiting a promise that resolves at once.
        if (provider.Stylesheets.Count > 0)
        {
            try
            {
                await _js.BitExtrasInitStylesheets(provider.Stylesheets);
            }
            catch (Exception ex)
            {
                // A failed CDN stylesheet load shouldn't prevent the map from initializing -
                // the providers degrade gracefully (e.g., OpenLayers will still work, just
                // with unstyled controls if its CSS failed to load).
                await RaiseInteropError(BitMapInteropErrorSource.StylesheetLoad, ex);
            }
        }

        if (Gone) return false;

        if (provider.Scripts.Count > 0)
        {
            try
            {
                await _js.BitExtrasInitScripts(provider.Scripts, provider.ScriptsAreModules);
            }
            catch (Exception ex)
            {
                await RaiseInteropError(BitMapInteropErrorSource.ScriptLoad, ex);
                if (liveMap is false) await SetLoadState(BitMapLoadState.Failed, ex);
                return false; // without scripts the map cannot initialize
            }
        }

        return true;
    }

    private async ValueTask ReplayImperativeStateAsync()
    {
        // Replay everything that was added imperatively, in whatever order the snapshot
        // dictionaries enumerate. We tolerate individual failures per item so a single bad payload
        // doesn't abort the rest of the restore.
        //
        // Markers are skipped while clustering is on: the clustering layer was just re-pointed at
        // the new backend and handed the whole set, so adding each one again here would draw every
        // marker a second time, on top of the bubbles that stand for them.
        if (IsClustering is false)
        {
            await ApplyMarkerDeltaAsync([], [.. _markerState.Values], id => $"replay marker '{id}'");
        }

        foreach (var snap in _vectorState.Values)
        {
            // A layer the caller hid stays hidden across the swap - replaying it visible would
            // silently undo their choice.
            if (_hiddenLayers.Contains(snap.LayerId)) continue;
            await AddVectorLayerAsync(snap, $"replay layer '{snap.LayerId}'");
        }

        foreach (var overlay in _tileOverlayState.Values)
        {
            if (_hiddenTileOverlays.Contains(overlay.Id)) continue;
            await SafeInvokeAsync(_js.BitMapAddTileOverlay(JsObject, _MapId, ToTileOverlayPayload(overlay)), $"replay tile overlay '{overlay.Id}'");
        }
    }

    /// <summary>
    /// Draws a vector layer from its stored definition. Adding under an id that already exists
    /// replaces it, so this doubles as the restyle and re-show path.
    /// </summary>
    private ValueTask<bool> AddVectorLayerAsync(VectorLayerSnapshot snapshot, string callSite) => snapshot switch
    {
        PolylineSnapshot p => SafeInvokeAsync(_js.BitMapAddPolyline(JsObject, _MapId, p.LayerId, ToLatLngArray(p.Path), ToStylePayload(p.Style)), callSite),
        PolygonSnapshot p => SafeInvokeAsync(_js.BitMapAddPolygon(JsObject, _MapId, p.LayerId, ToLatLngArray(p.Ring), ToStylePayload(p.Style)), callSite),
        CircleSnapshot c => SafeInvokeAsync(_js.BitMapAddCircle(JsObject, _MapId, c.LayerId, c.Center.Latitude, c.Center.Longitude, c.RadiusMeters, ToStylePayload(c.Style)), callSite),
        RectangleSnapshot r => SafeInvokeAsync(_js.BitMapAddRectangle(JsObject, _MapId, r.LayerId,
            r.Bounds.SouthWest.Latitude, r.Bounds.SouthWest.Longitude,
            r.Bounds.NorthEast.Latitude, r.Bounds.NorthEast.Longitude,
            ToStylePayload(r.Style)), callSite),
        GeoJsonSnapshot g => SafeInvokeAsync(_js.BitMapAddGeoJson(JsObject, _MapId, g.LayerId, g.GeoJson, ToStylePayload(g.Style)), callSite),
        _ => ValueTask.FromResult(false),
    };



    /// <summary>
    /// Installs (or re-installs) the provider-agnostic chrome: container resize observation,
    /// cooperative gestures, keyboard pan/zoom and escape, and WebGL context-loss reporting. Kept out of the
    /// provider implementations so all seven backends behave identically.
    /// </summary>
    private async ValueTask AttachChromeAsync()
    {
        if (_initialized is false || _activeProvider is null || _dotnetObj is null) return;

        _chromeSignature = BuildChromeSignature();

        try
        {
            await _js.BitMapChromeAttach(_MapId, _CanvasId, _mapElement, _dotnetObj, new Dictionary<string, object?>
            {
                ["jsObjectName"] = _activeProvider.JsObjectName,
                ["autoResize"] = AutoResize,
                ["cooperativeGestures"] = CooperativeGestures,
                ["hintId"] = CooperativeGestures ? _HintId : null,
                ["hintTextId"] = CooperativeGestures ? _HintTextId : null,
                ["wheelHint"] = CooperativeGesturesWheelHint,
                ["touchHint"] = CooperativeGesturesTouchHint,
                ["escapeToExit"] = EscapeToExit,
                ["keyboardNavigation"] = ProviderKeyboardNavigation,
                ["respectReducedMotion"] = RespectReducedMotion && ForceAnimation is false,
                ["explicitRtl"] = ExplicitRtl,
                ["overlay"] = ChildContent is not null,
            });
        }
        catch (Exception ex)
        {
            // The chrome is an enhancement; a failure here must not take the map down with it.
            await RaiseInteropError(BitMapInteropErrorSource.Init, ex, nameof(AttachChromeAsync));
            return;
        }

        // Attaching starts from a clean slate, which drops the anchor of an open popup with the rest, so
        // the popup would stay frozen where it was last drawn. No auto-pan: a re-attach follows an option
        // change, not the user opening the popup.
        if (_openPopupMarker is { } marker)
        {
            await SafeInvokeAsync(
                _js.BitMapChromeTrackAnchor(_MapId, _PopupAnchorId, marker.Position.Latitude, marker.Position.Longitude,
                                            false, ShouldAnimate(true, false)),
                nameof(AttachChromeAsync));
        }
    }

    /// <summary>
    /// Tells the provider whether a marker's double-click is the marker's, which it is only while
    /// <see cref="OnMarkerDoubleClick"/> has a handler. Taking the gesture costs the map its
    /// <see cref="OnDoubleClick"/> and its double-click zoom over every marker, which a map that does not
    /// listen for the marker's has no reason to give up.
    /// <para>
    /// Only a change is sent, and a map is built with it off - so a map without the handler never pays
    /// the round trip.
    /// </para>
    /// </summary>
    private async ValueTask ApplyMarkerDoubleClickAsync()
    {
        var enabled = OnMarkerDoubleClick.HasDelegate;
        if (enabled == _markerDoubleClick) return;

        // Recorded before the call, so a provider that cannot take it fails once rather than on every render.
        _markerDoubleClick = enabled;
        await SafeInvokeAsync(_js.BitMapSetMarkerDoubleClick(JsObject, _MapId, enabled), nameof(OnMarkerDoubleClick));
    }

    /// <summary>
    /// Everything the chrome is configured from, as one comparable value. Used to skip a
    /// re-attach when a re-render did not actually change any of it.
    /// </summary>
    private (string?, bool, bool, string, string, bool, bool, bool, bool?, bool) BuildChromeSignature() => (
        _activeProvider?.JsObjectName,
        AutoResize,
        CooperativeGestures,
        CooperativeGesturesWheelHint,
        CooperativeGesturesTouchHint,
        EscapeToExit,
        ProviderKeyboardNavigation,
        RespectReducedMotion && ForceAnimation is false,
        ExplicitRtl,
        ChildContent is not null);

    /// <summary>
    /// Whether the active provider lets the keyboard pan and zoom. A provider that is not built on
    /// <see cref="BitMapProviderBase"/> has no such switch, so it gets the keyboard.
    /// </summary>
    private bool ProviderKeyboardNavigation => _activeProvider is not BitMapProviderBase provider || provider.KeyboardNavigation;

    private async ValueTask<bool> HasWebGlSupport(BitMapWebGlRequirement requirement)
    {
        if (requirement == BitMapWebGlRequirement.None) return true;

        try { return await _js.BitMapChromeHasWebGl((int)requirement); }
        catch { return true; /* can't tell - assume yes rather than block a working browser */ }
    }

    private async ValueTask<bool> ReadReducedMotionPreference()
    {
        // Read whatever RespectReducedMotion is now: it is consulted on every camera move, so a map
        // that turns it on after the first render has to know the answer already.
        try { return await _js.BitMapChromePrefersReducedMotion(); }
        catch { return false; }
    }

    /// <summary>
    /// Decides whether a camera move animates. Reduced motion wins over the caller's
    /// <paramref name="animate"/>, except for a move the caller marked essential or a map whose
    /// <see cref="BitComponentBase.ForceAnimation"/> opts it out of the reduction altogether.
    /// </summary>
    private bool ShouldAnimate(bool animate, bool essential)
    {
        if (animate is false) return false;
        if (essential || ForceAnimation) return true;
        return (RespectReducedMotion && _prefersReducedMotion) is false;
    }

    private async Task AnnounceView(BitMapViewState view)
    {
        var now = DateTimeOffset.UtcNow;
        if (now - _lastAnnouncementAt < ViewAnnouncementThrottle)
        {
            // Inside the throttle window. Dropping this outright would lose the announcement the
            // user actually cares about - the one for where the map came to rest - so it is held
            // and spoken when the window closes instead.
            _pendingAnnouncementView = view;
            ScheduleTrailingAnnouncement();
            return;
        }

        _pendingAnnouncementView = null;
        _lastAnnouncementAt = now;
        await PublishAnnouncement(view);
    }

    /// <summary>
    /// Writes the announcement text into the live region. A screen reader ignores a live region
    /// whose text did not change, so an identical announcement is nudged with a trailing
    /// zero-width space rather than being silently swallowed.
    /// </summary>
    private async Task PublishAnnouncement(BitMapViewState view)
    {
        var text = DefaultAnnouncement(view);

        if (ViewAnnouncementFormatter is not null)
        {
            // Reached from a [JSInvokable] callback and from the trailing-announcement timer.
            // A throwing formatter would escape the first as an unhandled interop exception and
            // the second as an unobserved task exception, so it is treated like any other
            // consumer callback: reported, and the built-in wording used instead.
            try { text = ViewAnnouncementFormatter(view) ?? text; }
            catch (Exception ex)
            {
                await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(ViewAnnouncementFormatter));
            }
        }

        _announcement = string.Equals(_announcement, text, StringComparison.Ordinal)
            ? text + AnnouncementNudge
            : text;

        // Reached from a JS callback, which does not necessarily arrive on the renderer's
        // dispatcher - so the re-render is marshalled onto it rather than assumed.
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Zero-width space appended to an announcement identical to the one already in the live
    /// region. It changes the text - which is what makes the region announce again - without
    /// changing a single spoken character.
    /// </summary>
    private const string AnnouncementNudge = "\u200b";

    private static string DefaultAnnouncement(BitMapViewState view)
        => $"Map centred at {view.Center.Latitude:F4}, {view.Center.Longitude:F4}, zoom level {view.Zoom:F0}.";

    private BitMapViewState? _pendingAnnouncementView;
    private CancellationTokenSource? _announcementCts;

    /// <summary>
    /// Arms a single timer to speak the most recent held-back view once the throttle window has
    /// passed. Re-arming replaces the previous timer, so a continuous drag produces exactly one
    /// trailing announcement rather than one per event.
    /// </summary>
    private void ScheduleTrailingAnnouncement()
    {
        _announcementCts?.Cancel();
        _announcementCts?.Dispose();
        var cts = new CancellationTokenSource();
        _announcementCts = cts;

        var due = ViewAnnouncementThrottle - (DateTimeOffset.UtcNow - _lastAnnouncementAt);
        if (due < TimeSpan.Zero) due = TimeSpan.Zero;

        // Run on the renderer's dispatcher rather than the thread pool: the wait ends in fields the renderer reads,
        // the consumer's ViewAnnouncementFormatter and its OnInteropError handler, which may render.
        _ = InvokeAsync(async () =>
        {
            try
            {
                await Task.Delay(due, cts.Token);
                if (cts.IsCancellationRequested || Gone) return;

                var view = _pendingAnnouncementView;
                if (view is null || AnnounceViewChanges is false) return;

                _pendingAnnouncementView = null;
                _lastAnnouncementAt = DateTimeOffset.UtcNow;
                await PublishAnnouncement(view);
            }
            catch (OperationCanceledException) { /* superseded by a newer view */ }
            catch (ObjectDisposedException) { /* the component went away mid-wait */ }
            catch (Exception ex)
            {
                // Nothing awaits this task, so anything escaping it would surface as an
                // unobserved exception on the finalizer thread rather than at the consumer.
                await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(AnnounceViewChanges));
            }
        });
    }

    private async ValueTask SetLoadState(BitMapLoadState state, Exception? error = null)
    {
        if (_loadState == state && ReferenceEquals(_loadError, error)) return;

        _loadState = state;
        _loadError = error;
        // Also reached from the WebGL context-loss callback, so marshal rather than assume.
        await InvokeAsync(StateHasChanged);

        if (OnLoadStateChanged.HasDelegate is false) return;
        try { await OnLoadStateChanged.InvokeAsync(state); }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, nameof(OnLoadStateChanged)); }
    }



    /// <summary>
    /// Close button handler. A separate Task-returning wrapper because Blazor's event binding
    /// cannot take a ValueTask-returning method group.
    /// </summary>
    private async Task ClosePopupFromUi() => await ClosePopup(restoreFocus: true);

    /// <summary>
    /// Escape closes the popup and returns focus to the map, which is where the user was before
    /// it opened. Without this the popup is a keyboard trap the WAI-ARIA dialog pattern warns about.
    /// </summary>
    private async Task HandlePopupKeyDown(KeyboardEventArgs e)
    {
        // Only the plain key, the one the popup claims: an Escape with a modifier is the surrounding surface's.
        if (e.IsPlainEscape() is false) return;
        await ClosePopup(restoreFocus: true);
    }

    private Task NotifyMarkerListChanged()
        => MarkerListMode == BitMapMarkerListMode.None ? Task.CompletedTask : InvokeAsync(StateHasChanged);

    private string MarkerListClass => MarkerListMode == BitMapMarkerListMode.ScreenReaderOnly
        ? "bit-map-marker-list bit-map-help"
        : "bit-map-marker-list";

    /// <summary>
    /// What a marker is called in the list. Falls back through the fields most likely to be
    /// meaningful, and only reaches the id - which is usually a database key - as a last resort.
    /// </summary>
    private static string DescribeMarker(BitMapMarker marker)
        => marker.Alt ?? marker.Title ?? marker.PopupText ?? marker.Id;

    /// <summary>
    /// Brings a marker into view from its row in the list, and reports the same click the marker
    /// itself would have - so a keyboard user reaches the behaviour a mouse user gets by clicking
    /// the pin.
    /// </summary>
    private async Task ShowMarker(string markerId)
    {
        if (_initialized is false || Disabled) return;
        if (_markerState.TryGetValue(markerId, out var marker) is false) return;

        // Essential motion: the movement is what tells the user where they were taken. A
        // MarkerListZoom no backend accepts is reported once and the row still pans, at the
        // current zoom.
        var zoom = await ValidBoundZoom(MarkerListZoom, nameof(MarkerListZoom));
        await SetView(marker.Position, zoom, animate: true, essential: true);

        // Whichever popup this map actually uses - the Blazor-rendered one when a template is set,
        // the provider's otherwise.
        if (MarkerPopupTemplate is not null) await OpenPopup(markerId);
        else await OpenMarkerPopup(markerId);

        await InvokeMarkerCallback(OnMarkerClick, markerId, nameof(OnMarkerClick));
    }

    private string JsObject => _activeProvider!.JsObjectName;

    private static object ToMarkerPayload(BitMapMarker m) => new Dictionary<string, object?>
    {
        ["lat"] = m.Position.Latitude,
        ["lng"] = m.Position.Longitude,
        ["title"] = m.Title,
        ["alt"] = m.Alt,
        ["popupHtml"] = m.PopupHtml?.Value,
        ["popupText"] = m.PopupText,
        ["tooltipHtml"] = m.TooltipHtml?.Value,
        ["tooltipText"] = m.TooltipText,
        ["tooltipPermanent"] = m.TooltipPermanent,
        // The providers' own direction names; anything BitPlacement can say that they cannot leaves it to auto.
        ["tooltipDirection"] = m.TooltipPlacement switch
        {
            BitPlacement.Top => "top",
            BitPlacement.Bottom => "bottom",
            BitPlacement.Left => "left",
            BitPlacement.Right => "right",
            BitPlacement.Center => "center",
            _ => "auto"
        },
        ["focusable"] = m.Focusable,
        ["draggable"] = m.Draggable,
        ["color"] = m.Color,
        ["iconUrl"] = m.IconUrl,
        ["iconWidth"] = m.IconWidth,
        ["iconHeight"] = m.IconHeight,
        ["iconAnchorX"] = m.IconAnchorX,
        ["iconAnchorY"] = m.IconAnchorY,
        ["opacity"] = m.Opacity,
        ["riseOnHover"] = m.RiseOnHover,
        ["zIndexOffset"] = m.ZIndexOffset,
    };

    private static object ToTileOverlayPayload(BitMapTileOverlay o) => new Dictionary<string, object?>
    {
        ["id"] = o.Id,
        ["urlTemplate"] = o.UrlTemplate,
        ["attribution"] = o.Attribution,
        ["opacity"] = o.Opacity,
        ["zIndex"] = o.ZIndex,
        ["maxZoom"] = o.MaxZoom,
        ["minZoom"] = o.MinZoom,
        ["subdomains"] = o.Subdomains,
    };

    private static BitMapMarker CloneWithPosition(BitMapMarker prev, BitMapLatLng position)
        => prev with { Position = position };

    private static object[] ToLatLngArray(IReadOnlyList<BitMapLatLng> pts)
    {
        var arr = new object[pts.Count];
        for (var i = 0; i < pts.Count; i++)
        {
            arr[i] = new Dictionary<string, object?> { ["lat"] = pts[i].Latitude, ["lng"] = pts[i].Longitude };
        }
        return arr;
    }

    private static object? ToStylePayload(BitMapVectorPathStyle? s) => s is null
        ? null
        : new Dictionary<string, object?>
        {
            ["color"] = s.Color,
            ["weight"] = s.Weight,
            ["opacity"] = s.Opacity,
            ["fillColor"] = s.FillColor,
            ["fillOpacity"] = s.FillOpacity,
            ["dashArray"] = s.DashArray,
            ["dashOffset"] = s.DashOffset,
            ["lineCap"] = s.LineCap.ToString().ToLowerInvariant(),
            ["lineJoin"] = s.LineJoin.ToString().ToLowerInvariant(),
            ["fill"] = s.Fill,
        };

    private static BitMapLatLng ReadLatLng(JsonElement e) =>
        new(e.GetProperty("lat").GetDouble(), e.GetProperty("lng").GetDouble());

    private static BitMapViewState ParseViewState(JsonElement e)
    {
        var center = ReadLatLng(e.GetProperty("center"));
        var zoom = e.GetProperty("zoom").GetDouble();
        var b = e.GetProperty("bounds");
        var sw = ReadLatLng(b.GetProperty("southWest"));
        var ne = ReadLatLng(b.GetProperty("northEast"));
        return new BitMapViewState
        {
            Center = center,
            Zoom = zoom,
            Bounds = new BitMapLatLngBounds(sw, ne),
        };
    }

    /// <summary>
    /// Reports a call the map cannot act on, when <paramref name="error"/> says what is wrong with it, and tells the
    /// caller to leave it undone: a component never throws (see "A component never throws" in src/BlazorUI/CLAUDE.md).
    /// </summary>
    private bool Rejects(string? error, string member)
    {
        if (error is null) return false;

        BitDiagnostics.ReportMisuse(_serviceProvider, GetType(), $"{member}: {error}");
        return true;
    }

    /// <summary>What is wrong with a marker id, layer id or other key the imperative API is given, or null.</summary>
    private static string? CheckKey(string? key, string name)
        => string.IsNullOrEmpty(key) ? $"{name} is null or empty." : null;

    /// <summary>What keeps a marker off the map - null, or a blank id - or null when it can be drawn.</summary>
    private static string? CheckMarker(BitMapMarker? marker)
        => marker is null
            ? "The marker is null."
            : BitMapValidation.CheckId(marker.Id, $"{nameof(BitMapMarker)}.{nameof(BitMapMarker.Id)}");

    /// <summary>The markers of <paramref name="markers"/> that can be drawn; the rest are reported and left out.</summary>
    private List<BitMapMarker> ValidMarkers(IEnumerable<BitMapMarker> markers, string member)
    {
        var list = new List<BitMapMarker>();
        foreach (var marker in markers)
        {
            if (Rejects(CheckMarker(marker), member)) continue;
            list.Add(marker);
        }
        return list;
    }

    /// <summary>
    /// Fails the first initialization over a provider the map cannot be built from (an unsafe
    /// <see cref="IBitMapProvider.JsObjectName"/>, or options its <see cref="IBitMapProvider.BuildOptionsPayload"/>
    /// rejects): the map shows its error state with the reason in <see cref="LoadError"/>, and the developer is told.
    /// </summary>
    private async ValueTask FailMisconfiguredInit(Exception error)
    {
        Rejects(error.Message, nameof(Provider));
        CleanupFailedInit();
        await SetLoadState(BitMapLoadState.Failed, error);
        await RaiseInteropError(BitMapInteropErrorSource.Init, error, "provider configuration");
    }

    /// <summary>
    /// Leaves the live map as it is when the provider it was given cannot be applied (an unsafe
    /// <see cref="IBitMapProvider.JsObjectName"/>, options its <see cref="IBitMapProvider.BuildOptionsPayload"/>
    /// rejects, or a WebGL requirement the browser cannot meet), and tells the developer.
    /// </summary>
    private async ValueTask RejectProviderOptions(TMapProvider provider, Exception error)
    {
        // The same configuration failing again is not news: reporting it again would only feed a parent that re-renders
        // on OnInteropError a new instance of the same provider, and so on without end.
        var configuration = $"{provider.JsObjectName}\u001f{error.GetType().FullName}\u001f{error.Message}";
        if (string.Equals(_rejectedProviderConfiguration, configuration, StringComparison.Ordinal)) return;

        _rejectedProviderConfiguration = configuration;

        Rejects(error.Message, nameof(Provider));
        await RaiseInteropError(BitMapInteropErrorSource.Sync, error, "provider configuration");
    }

    private void CleanupFailedInit()
    {
        // The DotNetObjectReference we created for this failed init still owns a GC handle to
        // this component. Release it so we don't keep a live interop reference around for a map
        // that never wired up.
        _dotnetObj?.Dispose();
        _dotnetObj = null;
        _activeProvider = null;
        _initialized = false;
    }

    private async Task InvokeUserCallback<T>(EventCallback<T> callback, Func<JsonElement, T> reader, JsonElement payload, string source)
    {
        if (callback.HasDelegate is false) return;
        T value;
        try { value = reader(payload); }
        catch (Exception ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, source);
            return;
        }

        try { await callback.InvokeAsync(value); }
        catch (Exception ex) { await RaiseInteropError(BitMapInteropErrorSource.Callback, ex, source); }
    }

    private async ValueTask RaiseInteropError(BitMapInteropErrorSource source, Exception exception, string? context = null)
    {
        if (OnInteropError.HasDelegate is false) return;
        try
        {
            await OnInteropError.InvokeAsync(new BitMapInteropErrorArgs { Source = source, Exception = exception, Context = context });
        }
        catch
        {
            // Last-resort safety net: if the consumer's error handler also throws, swallow. We
            // cannot do anything more useful here without risking a JS-side circuit break.
        }
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // Acquire the lifecycle gate so we don't race with an in-flight provider swap.
        try { await _lifecycleGate.WaitAsync(); }
        catch (ObjectDisposedException) { /* already gone */ }

        try
        {
            _announcementCts?.Cancel();
            _announcementCts?.Dispose();
            _announcementCts = null;

            // Released only once the chrome, the clustering layer and the provider are gone: until
            // then their listeners still call back through it.
            await _dotnetObj.DisposeAfterAsync(async () =>
            {
                try
                {
                    // A map disposed while still below the fold is still being watched by the
                    // visibility observer that would have started it. Stop that first: nothing else
                    // holds a reference to it, so nothing else would ever take it down.
                    if (LazyLoad) await _js.BitMapChromeCancelWaitForVisible(_CanvasId);
                    // Detach the chrome next: its observers and listeners are ours, and the
                    // provider's dispose is free to remove the container out from under them.
                    await _js.BitMapChromeDetach(_MapId);
                    // The clustering layer keeps the whole marker set alive; drop it with the map.
                    // Discard rather than disable: disabling hands the full unclustered set back to
                    // the provider, and the provider is being destroyed on the next line.
                    await _js.BitMapClusterDiscard(_MapId);
                }
                catch (JSDisconnectedException) { }
                catch (JSException) { }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { /* runtime unavailable during prerender teardown */ }

                try
                {
                    if (_initialized && _activeProvider is not null)
                    {
                        await _js.BitMapDispose(_activeProvider.JsObjectName, _MapId);
                    }
                }
                catch (JSDisconnectedException) { }
                catch (JSException) { /* a misbehaving provider's dispose must not crash teardown */ }
                catch (ObjectDisposedException) { }
            });
            _dotnetObj = null;

            _initialized = false;
            _activeProvider = null;
        }
        finally
        {
            // Release before disposing so anything already waiting on the gate observes an
            // ObjectDisposedException from WaitAsync rather than deadlocking - OnProviderSet
            // catches exactly that and bails out.
            try { _lifecycleGate.Release(); } catch (ObjectDisposedException) { }
            _lifecycleGate.Dispose();
        }

        await base.DisposeAsync(disposing);
    }

    /// <summary>
    /// Awaits a JS interop call and surfaces common transport / provider failures via
    /// <see cref="OnInteropError"/> instead of letting them propagate as unhandled exceptions
    /// that would tear down the host app. Returns <c>true</c> when the call completed without
    /// a known interop failure, so callers that mirror state in managed snapshots can decide
    /// whether to commit or skip the mutation.
    /// </summary>
    private async ValueTask<bool> SafeInvokeAsync(ValueTask task, string callSite)
    {
        try
        {
            await task;
            return true;
        }
        catch (JSDisconnectedException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, callSite);
        }
        catch (JSException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, callSite);
        }
        catch (ObjectDisposedException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, callSite);
        }
        catch (TaskCanceledException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, callSite);
        }
        return false;
    }

    /// <summary>
    /// The value-returning counterpart of <see cref="SafeInvokeAsync(ValueTask, string)"/>: the
    /// same interop failures reach <see cref="OnInteropError"/>, and the caller is handed null
    /// instead of a value the call never produced.
    /// </summary>
    private async ValueTask<T?> SafeInvokeAsync<T>(ValueTask<T> task, string callSite) where T : struct
    {
        try
        {
            return await task;
        }
        catch (JSDisconnectedException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, callSite);
        }
        catch (JSException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, callSite);
        }
        catch (ObjectDisposedException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, callSite);
        }
        catch (TaskCanceledException ex)
        {
            await RaiseInteropError(BitMapInteropErrorSource.Imperative, ex, callSite);
        }
        return null;
    }
}
