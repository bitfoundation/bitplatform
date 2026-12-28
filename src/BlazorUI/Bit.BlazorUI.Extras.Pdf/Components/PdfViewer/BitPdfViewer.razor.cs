using System.Net.Http;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components.Forms;
using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// BitPdfViewer is a pure-C# PDF viewer component with a full toolbar (page navigation, zoom,
/// fit modes, rotation, search, download, print, fullscreen and optional thumbnail and bookmark sidebars).
/// The rendering pipeline emits plain HTML DOM per page (vector graphics as
/// &lt;div&gt; clip-paths, selectable text as &lt;span&gt;, rasters as &lt;img&gt;).
/// </summary>
public partial class BitPdfViewer : BitComponentBase
{
    private BitPdfSource? _source;
    // The last value the Source PARAMETER carried, kept apart from _source so a
    // document opened from the toolbar survives a host re-render.
    private BitPdfSource? _sourceParam;
    private BitPdfDocument? _document;
    private BitPdfFontStore? _fontStore;
    // The resolved bytes of the current document, kept after the load so Download
    // and the properties dialog work for URL sources too (not just in-memory ones).
    private byte[]? _bytes;
    private bool _correctWidthsPending; // run the JS text width-correction after render
    private string?[]? _pageText; // lazily-built per-page text index for search
    private int _loadVersion; // bumped per load; guards against a superseded load committing
    private int _loadedVersion; // the last load that published its document (OnDocumentLoaded is owed to it)
    private int _renderEpoch; // bumped whenever page slots are rebuilt (load, rotation, mode change)
    private string _status = string.Empty;
    private bool _loading;
    // Set when a URL source could not be fetched before the viewer ever rendered - a prerender, or a static SSR
    // page, where the server has no HttpClient or none that can resolve a URL meant for the browser. Such a
    // failure is not the document's: the viewer stays in its loading state and tries again on its first render.
    private bool _loadDeferred;
    // How far the work behind the loading bar has got, from 0 to 1, when that is known (a
    // download that declared its length, a print catching up on its pages); null leaves
    // the bar indeterminate.
    private double? _progress;
    // The failure of the last load, as OnError reported it; null while there is none.
    private string? _errorMessage;

    // Serializes page/thumbnail renders so a BackgroundRendering build (which may run
    // on a worker thread) never runs concurrently with another render against the
    // shared document and font store.
    private readonly SemaphoreSlim _renderGate = new(1, 1);

    // A UI-thread snapshot of the document-wide @font-face CSS. Rendering mutates the
    // font store's builder (possibly on a worker thread); the UI reads only this
    // snapshot, refreshed after each render, so it never reads the builder while a
    // background render is mutating it.
    private string _fontFaceStyle = string.Empty;

    // One slot per page. A null slot is a not-yet-rendered page shown as a
    // light placeholder; it is rendered on demand when it nears the viewport.
    private readonly List<MarkupString?> _pages = [];
    // Pages whose build threw. Their slots stay empty, so without this set the
    // scroll-driven pump would ask for them again on every pass - re-running a failing
    // render and re-raising OnError forever. Cleared whenever the slots are rebuilt.
    private readonly HashSet<int> _failedPages = [];
    private readonly HashSet<int> _failedThumbs = [];
    private readonly List<double> _pageWidths = [];  // points, display orientation
    private readonly List<double> _pageHeights = [];

    // Pages waiting to be lazily rendered, drained one page per event-loop turn
    // by the pump in EnsurePagesRendered so scrolling stays responsive on WASM.
    // A linked list (not a Queue) so each incoming viewport batch can be inserted
    // ahead of older pending work: the newest batch reflects where the viewport is
    // NOW and must not wait behind pages queued for a viewport already scrolled past.
    private readonly LinkedList<int> _renderQueue = new();
    // Maps a queued index to its list node so a page re-appearing in a newer viewport
    // batch can be promoted (removed from its stale position and re-inserted at the
    // front) in O(1), not just deduplicated in place.
    private readonly Dictionary<int, LinkedListNode<int>> _renderQueued = new();
    private bool _renderPumpActive;
    private bool _printing; // suspends page eviction while Print() catches up all pages
    private bool _printBusy; // a Print() call is running, OnPrinting included; a second one is ignored
    private bool _downloading; // a Download() call is running, OnDownloading included; a second one is ignored

    // The thumbnail sidebar's counterpart of the render queue/pump.
    private readonly LinkedList<int> _thumbQueue = new();
    private readonly Dictionary<int, LinkedListNode<int>> _thumbQueued = new(); // index -> node, as _renderQueued
    private bool _thumbPumpActive;

    // The thumbnail sidebar owns its own render slots, decoupled from _pages, so
    // it can lazy-render only the thumbnails scrolled into the sidebar viewport
    // instead of mirroring whatever the main surface happens to have rendered.
    // A null slot is a not-yet-rendered thumbnail placeholder.
    private readonly List<MarkupString?> _thumbs = [];

    private BitPdfZoomMode _zoomMode = BitPdfZoomMode.FitWidth;
    private BitPdfTextCoalescing _textCoalescing; // last applied; changes re-render pages
    private BitPdfRenderMode _renderMode;         // last applied; changes re-render pages
    // Layout state. These start from their parameters but the toolbar (and the
    // public API) can move them afterwards, so they are held rather than read.
    private BitPdfScrollMode _scrollMode;
    private BitPdfSpreadMode _spreadMode;
    private BitPdfCursorTool _cursorTool;
    // The last values the PARAMETERS carried, so a host re-render that does not
    // change them cannot undo a choice the reader made in the toolbar.
    private BitPdfScrollMode _scrollModeParam;
    private BitPdfSpreadMode _spreadModeParam;
    private BitPdfCursorTool _cursorToolParam;
    // The last values the viewer itself put into the two-way parameters, so a set
    // that did NOT come from the viewer is recognized as the host driving it.
    private int _appliedPage = 1;
    private double _appliedZoom = 1;
    private int _appliedRotation;

    // Canvas mode: per-page display lists, and the pages whose freshly (re)created
    // canvases still need a JS replay after the current render.
    private readonly Dictionary<int, string> _canvasOps = [];
    private readonly List<int> _canvasDirty = [];
    // The zoom the canvases on screen were rasterized at, null while none has been painted since the slots were
    // (re)built. A paint at another zoom leaves it alone, so the canvases painted before it are re-zoomed too.
    private double? _paintedZoom;
    // A canvas-mode print parks here until OnAfterRenderAsync has actually painted the
    // freshly rendered canvases, so the print dialog never opens over blank pages. Also
    // completed on disposal so a parked print can't hang.
    private TaskCompletionSource? _canvasPaintSignal;
    // Generation of canvas-paint work: CommitPage bumps _canvasDirtyGen when a canvas is
    // dirtied; OnAfterRenderAsync advances _canvasPaintedGen to the generation it
    // snapshotted only after that paint's interop completes. The parked print records the
    // generation it needs in _canvasPaintSignalGen, so an earlier or empty render pass
    // (which never advances _canvasPaintedGen) can't release it before its canvases land.
    private int _canvasDirtyGen;
    private int _canvasPaintedGen;
    private int _canvasPaintSignalGen;
    private bool _showThumbnails;
    private bool _showOutline;
    private bool _showAttachments;
    private bool _showLayers;
    private IReadOnlyList<BitPdfOutlineItem> _outline = [];
    private IReadOnlyList<BitPdfAttachment> _attachments = [];
    private IReadOnlyList<BitPdfLayer> _layers = [];
    // The layers the reader has switched off. Non-null once a document declares any,
    // so the renderer knows to consult it rather than the document's own default.
    private HashSet<string>? _hiddenLayers;
    // A frozen copy of the above, replaced (never mutated) on every change, so a
    // background page build can read it without racing the UI thread.
    private IReadOnlySet<string>? _hiddenLayersView;

    private bool _showSearch;
    private string _searchQuery = "";
    // What the find box is RENDERED with, which follows the query only when code sets
    // it. Rendering the query itself would write each keystroke's value back into the
    // box while the reader is already further on, and every character typed during
    // that round trip would be lost ("trace" arriving as "tace").
    private string _searchBoxValue = "";
    private bool _searchBoxSyncPending;
    private bool _matchCase;  // find option: case-sensitive matching
    private bool _wholeWord;  // find option: match whole words only
    // find option: when off, a letter and its accented form match each other. Off by
    // default, which is what a reader typing on a plain keyboard expects.
    private bool _matchDiacritics;
    // find option: paint every match, not just the one being walked to. On by default,
    // as in every desktop viewer's find bar.
    private bool _highlightAll = true;
    private int _searchTotal;
    private int _searchIndex = -1;
    private int _searchGeneration; // bumped per query so an in-flight search abandons when a newer query starts
    private int[]? _matchCounts;   // matches per page for the current query, counted in C#
    private bool _highlightPending; // re-paint the highlights after a page render brought new text in

    private bool _showProperties; // the document-properties dialog
    private ElementReference _propertiesRef;
    private bool _focusPropertiesPending; // move focus into the dialog once it is in the DOM
    private bool _propertiesTrapped;      // focus is inside the dialog and owed back to its opener

    // Whether the viewer currently fills the screen, mirrored from the browser's own
    // fullscreenchange event so the toolbar button can report its state.
    private bool _fullscreen;

    // The polite live region's text. Screen readers announce page moves from here:
    // the page box is an <input>, and changing its value announces nothing.
    private string _announcement = string.Empty;
    private string? _documentTitle; // the title the document's own metadata declares, read once per load

    // Presentation mode, and the layout it replaced so leaving restores it.
    private bool _presenting;
    private BitPdfScrollMode _presentingScrollMode;
    private BitPdfZoomMode _presentingZoomMode;
    private double _presentingZoom;
    private BitPdfSidebar _presentingSidebar;

    // The built-in password dialog. The load parks on this completion source while
    // the reader types; submitting or cancelling completes it.
    private TaskCompletionSource<string?>? _passwordRequest;
    private TaskCompletionSource<string?>? _passwordDialogRenderedFor; // the request the dialog on the page was drawn for
    private string _passwordInput = "";
    private bool _passwordRejected; // a password was supplied and turned out wrong
    private ElementReference _passwordInputRef;
    private ElementReference _passwordDialogRef;
    private bool _focusPasswordPending;
    private bool _passwordTrapped;        // the dialog is trapped: its opener is owed the focus back if the dialog took it, or the reader lost it there

    private DotNetObjectReference<BitPdfViewer>? _dotnetObj;
    private ElementReference _containerRef;
    private ElementReference _thumbsRef;
    private ElementReference _searchInputRef;
    private bool _spyPending;
    // A zoom or rotation stashed the reading position (or a wheel/pinch its anchor
    // point) in JS; put it back after the pages have been laid out at the new scale.
    private bool _zoomAnchorPending;
    private bool _refitInFlight;
    private bool _thumbSpyPending; // (re)attach the sidebar's lazy-render spy after render
    private bool _keyboardPending = true; // (re)attach the keyboard-shortcut listener after render
    private bool _keyboardAttached;
    private bool _dropZonePending = true; // (re)attach the drag-and-drop listeners after render
    private bool _dropZoneAttached;
    private bool _focusSearchPending; // focus the find box once it is in the DOM
    private bool _focusSurfacePending; // a side panel closed; the surface takes focus if the panel held it



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private IServiceProvider _services { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the pdf viewer component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings (the strings of a localized app, its toolbar and
    /// its size, above all) to be applied to multiple viewers through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitPdfViewerParams.ParamName)]
    public BitPdfViewerParams? CascadingParameters { get; set; }



    /// <summary>
    /// Whether a pdf dropped onto the viewer opens in it. The dropped file goes
    /// through the same path as the toolbar's open-file button, so
    /// <see cref="OnFileOpened"/> and <see cref="MaxOpenFileSize"/> apply to it too.
    /// Default is <c>false</c>.
    /// </summary>
    [Parameter] public bool AllowDropFile { get; set; }

    /// <summary>
    /// Offloads document parsing and page rendering to a background thread instead of
    /// running them on the UI thread, so scrolling and navigation stay responsive
    /// while a complex page is being rendered. This only has an effect when the
    /// runtime actually provides a spare thread - Blazor Server, or a Blazor
    /// WebAssembly app built with multi-threading enabled
    /// (<c>&lt;WasmEnableThreads&gt;true&lt;/WasmEnableThreads&gt;</c>). On the default
    /// single-threaded WebAssembly runtime it is a safe no-op: the work still runs on
    /// the one available thread (renders are serialized, so results stay correct).
    /// Default is <c>false</c>. Seekable stream sources always perform server
    /// parsing, page/thumbnail builds, search and print work off the circuit.
    /// </summary>
    [Parameter] public bool BackgroundRendering { get; set; }

    /// <summary>
    /// Custom CSS classes for the different parts of the viewer.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitPdfViewerClassStyles? Classes { get; set; }

    /// <summary>
    /// The focused page (1-based), two-way bindable. Reading it gives the page the
    /// reader is on; assigning it navigates there.
    /// <br />
    /// Bound one way (without <c>CurrentPageChanged</c>) the page becomes the host's
    /// to control: the viewer then reports scroll and toolbar navigation through
    /// <see cref="OnPageChanged"/> but does not move the value itself.
    /// </summary>
    [Parameter, TwoWayBound] public int CurrentPage { get; set; } = 1;

    /// <summary>
    /// What dragging on the document surface does: select text (the default) or pan
    /// the document, as the hand tool of a desktop viewer does.
    /// </summary>
    [Parameter] public BitPdfCursorTool CursorTool { get; set; } = BitPdfCursorTool.Select;

    /// <summary>
    /// The side panel open when a document first loads. Default is
    /// <see cref="BitPdfSidebar.None"/>. The panel can be changed afterwards from
    /// the toolbar or through <see cref="ShowSidebar"/>.
    /// </summary>
    [Parameter] public BitPdfSidebar DefaultSidebar { get; set; } = BitPdfSidebar.None;

    /// <summary>
    /// Custom content shown in place of the pages while no document is loaded - a hint that a file can be
    /// dropped or picked, say. Defaults to the <see cref="BitPdfViewerStrings.NoDocument"/> text.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// Whether the viewer handles keyboard shortcuts while it has focus:
    /// page navigation (<c>n</c>/<c>j</c>, <c>p</c>/<c>k</c>, Home/End), zoom
    /// (<c>Ctrl +</c>, <c>Ctrl -</c>, <c>Ctrl 0</c>), rotation (<c>r</c>,
    /// <c>Shift+r</c>), find (<c>Ctrl+F</c>, <c>Ctrl+G</c>, <c>Shift+Ctrl+G</c>),
    /// print (<c>Ctrl+P</c>), download (<c>Ctrl+S</c>), presentation mode (<c>Ctrl+Alt+P</c>)
    /// and the sidebar (<c>F4</c>). Find, print and download follow <see cref="ToolbarItems"/>: leaving
    /// their control out of the toolbar leaves their shortcut out too.
    /// Default is <c>true</c>.
    /// </summary>
    [Parameter] public bool EnableKeyboardShortcuts { get; set; } = true;

    /// <summary>
    /// Custom content shown in place of the pages when a document fails to load, with the same message
    /// <see cref="OnError"/> receives. It is announced to assistive technology as an alert, as the default
    /// message is.
    /// </summary>
    [Parameter] public RenderFragment<string>? ErrorTemplate { get; set; }

    /// <summary>
    /// The CSS height of the viewer container. When not set, the viewer height is
    /// responsive: capped at 780px and shrinking to fit the viewport on small screens.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? Height { get; set; }

    /// <summary>
    /// The initial zoom behavior.
    /// </summary>
    [Parameter] public BitPdfZoomMode InitialZoomMode { get; set; } = BitPdfZoomMode.FitWidth;

    /// <summary>
    /// Custom content shown in place of the pages while a document is being fetched and parsed, before its first page
    /// is laid out. Defaults to a page-shaped placeholder; the loading bar above it shows either way.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// The largest file the toolbar's open-file button - and a drop, when
    /// <see cref="AllowDropFile"/> allows one - accepts, in bytes. Default is
    /// <c>64</c> MB; the whole file is read into memory, and on Blazor Server it also
    /// travels the circuit.
    /// </summary>
    [Parameter] public long MaxOpenFileSize { get; set; } = 64L * 1024 * 1024;

    /// <summary>
    /// How many pages stay materialized in the DOM at once. Pages outside the window
    /// centered on the current one revert to placeholders and are re-rendered when
    /// scrolled back to, which is what keeps a long document from growing the DOM
    /// (and a Blazor Server circuit's memory) without bound. Raise it to keep more
    /// pages warm at the cost of memory. Default is <c>24</c>.
    /// </summary>
    [Parameter] public int MaxRenderedPageCount { get; set; } = 24;

    /// <summary>
    /// How many thumbnails stay materialized in the sidebar at once. A thumbnail
    /// fragment is as heavy as a full page, so this bounds the sidebar the way
    /// <see cref="MaxRenderedPageCount"/> bounds the document surface.
    /// Default is <c>40</c>.
    /// </summary>
    [Parameter] public int MaxRenderedThumbnailCount { get; set; } = 40;

    /// <summary>
    /// The largest zoom factor the viewer allows (1 means 100%). Default is <c>8</c>.
    /// </summary>
    [Parameter] public double MaxZoom { get; set; } = 8;

    /// <summary>
    /// The smallest zoom factor the viewer allows (1 means 100%). Default is <c>0.1</c>.
    /// </summary>
    [Parameter] public double MinZoom { get; set; } = 0.1;

    /// <summary>
    /// The callback for when a document has finished loading.
    /// </summary>
    /// <remarks>Loading has cleared and the document is open. A page that cannot render
    /// reports <see cref="OnError"/> separately. In Range mode optional details can remain
    /// deferred. Await <see cref="LoadDocumentDetailsAsync"/> when those are required.</remarks>
    [Parameter] public EventCallback OnDocumentLoaded { get; set; }

    /// <summary>
    /// The callback raised before the document is downloaded - from the toolbar, the <c>Ctrl+S</c> shortcut or
    /// <see cref="Download"/> - to rename the file or cancel the download.
    /// </summary>
    [Parameter] public EventCallback<BitPdfDownloadArgs> OnDownloading { get; set; }

    /// <summary>
    /// The callback for when loading or rendering fails, with the error message.
    /// </summary>
    /// <remarks>Not every failure ends the document. Besides a load that fails, it is raised for a page that
    /// cannot render and for a source that cannot be read while the document is open - a stream that fails, a
    /// Range server that stops answering - whether the viewer itself was reading it (a page, a thumbnail, the find
    /// box, a download) or a helper was: <see cref="GetBytesAsync"/>, <see cref="ExtractTextAsync"/>,
    /// <see cref="ExtractPageTextAsync"/>, <see cref="RenderPageHtmlAsync"/>, <see cref="LoadDocumentDetailsAsync"/>
    /// and <see cref="GoToNamedDestination"/> report it here and return their empty result rather than throw. The
    /// document stays open after such a failure (<see cref="Document"/> is still set) and a later read may succeed;
    /// only a Range source whose content changed on the server retires the load. A damaged page is no failure of
    /// a helper: it reads as empty, as it does in the find box.</remarks>
    [Parameter] public EventCallback<string> OnError { get; set; }

    /// <summary>
    /// The callback for when the reader picks a file with the toolbar's open-file
    /// button, with the source built from it. Handle it to drive <see cref="Source"/>
    /// yourself; when unset the viewer opens the file on its own.
    /// </summary>
    [Parameter] public EventCallback<BitPdfSource> OnFileOpened { get; set; }

    /// <summary>
    /// The callback for when the focused page changes (with the 1-based page number).
    /// </summary>
    [Parameter] public EventCallback<int> OnPageChanged { get; set; }

    /// <summary>
    /// The callback for when a page has been rendered into the document surface,
    /// with its 1-based page number. Lazy rendering means this is raised as the
    /// reader reaches a page, not once per page up front.
    /// </summary>
    [Parameter] public EventCallback<int> OnPageRendered { get; set; }

    /// <summary>
    /// Invoked when an encrypted document needs a password. Return the password to
    /// retry, or <c>null</c>/empty to cancel. When unset, the viewer's own password
    /// dialog asks instead (see <see cref="ShowPasswordPrompt"/>).
    /// </summary>
    [Parameter] public Func<Task<string?>>? OnPasswordRequested { get; set; }

    /// <summary>
    /// The callback raised before the document is printed - from the toolbar, the <c>Ctrl+P</c> shortcut or one of
    /// the Print methods - with the page range, to cancel the print.
    /// </summary>
    [Parameter] public EventCallback<BitPdfPrintArgs> OnPrinting { get; set; }

    /// <summary>
    /// The callback for the download progress of a URL source, as a fraction from
    /// <c>0</c> to <c>1</c>. Only raised when the server declares a content length;
    /// a chunked response has no total to report against.
    /// </summary>
    /// <remarks>Range mode uses an indeterminate loading bar and raises this event only
    /// when falling back to the existing full download.</remarks>
    [Parameter] public EventCallback<double> OnProgress { get; set; }

    /// <summary>
    /// The callback for when the page rotation changes, with the new angle in
    /// degrees (0, 90, 180 or 270).
    /// </summary>
    [Parameter] public EventCallback<int> OnRotationChanged { get; set; }

    /// <summary>
    /// The callback for when the open side panel changes.
    /// </summary>
    [Parameter] public EventCallback<BitPdfSidebar> OnSidebarChanged { get; set; }

    /// <summary>
    /// The callback raised after a document loads with any non-fatal diagnostics (e.g. the
    /// file was damaged and its cross-reference table had to be rebuilt).
    /// </summary>
    [Parameter] public EventCallback<IReadOnlyList<string>> OnWarnings { get; set; }

    /// <summary>
    /// The callback for when the zoom factor changes (1 means 100%), whatever
    /// caused it: the toolbar, a fit mode, Ctrl+wheel or the public API.
    /// </summary>
    [Parameter] public EventCallback<double> OnZoomChanged { get; set; }

    /// <summary>
    /// How page content is painted. <see cref="BitPdfRenderMode.Canvas"/> replays a
    /// display list onto a per-page <c>&lt;canvas&gt;</c> (far fewer DOM nodes;
    /// selection/search/links stay DOM), while <see cref="BitPdfRenderMode.Html"/>
    /// (the default) renders prerenderable positioned DOM.
    /// </summary>
    [Parameter] public BitPdfRenderMode RenderMode { get; set; } = BitPdfRenderMode.Html;

    /// <summary>
    /// Whether the document's own user access permissions are enforced. With it set,
    /// a document that forbids printing or copying has the corresponding toolbar
    /// control disabled, <see cref="Print()"/> and <see cref="Download"/> refuse, and
    /// its text cannot be selected. Off by default, as in every browser pdf viewer:
    /// the flags are advisory, not a security boundary, and a reader who can open the
    /// file can always read it.
    /// </summary>
    [Parameter] public bool RespectPermissions { get; set; }

    /// <summary>
    /// The rotation applied to every page, in degrees, two-way bindable. Assigned
    /// values are normalized to the nearest quarter turn (0, 90, 180 or 270).
    /// </summary>
    [Parameter, TwoWayBound] public int Rotation { get; set; }

    /// <summary>
    /// How the pages are laid out on the scrollable surface: stacked vertically
    /// (the default), side by side on one horizontally scrolling row, wrapped into
    /// rows that fill the width, or one page (or spread) at a time.
    /// </summary>
    [Parameter] public BitPdfScrollMode ScrollMode { get; set; } = BitPdfScrollMode.Vertical;

    /// <summary>
    /// Whether the viewer asks for the password of an encrypted document with a
    /// dialog of its own. Ignored when <see cref="OnPasswordRequested"/> is set,
    /// which takes over the asking. Set to <c>false</c> to let a password failure
    /// surface through <see cref="OnError"/> instead. Default is <c>true</c>.
    /// </summary>
    [Parameter] public bool ShowPasswordPrompt { get; set; } = true;

    /// <summary>
    /// Whether the toolbar is shown.
    /// </summary>
    [Parameter] public bool ShowToolbar { get; set; } = true;

    /// <summary>
    /// The document to display.
    /// </summary>
    [Parameter] public BitPdfSource? Source { get; set; }

    /// <summary>
    /// How pages are paired into spreads, the way a printed book falls open.
    /// Default is <see cref="BitPdfSpreadMode.None"/>.
    /// </summary>
    [Parameter] public BitPdfSpreadMode SpreadMode { get; set; } = BitPdfSpreadMode.None;

    /// <summary>
    /// The strings of the viewer UI. Defaults to English; assign a
    /// <see cref="BitPdfViewerStrings"/> with the properties you want to override
    /// to localize the toolbar, the sidebars and the status messages.
    /// </summary>
    [Parameter] public BitPdfViewerStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for the different parts of the viewer.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitPdfViewerClassStyles? Styles { get; set; }

    /// <summary>
    /// How painted text is emitted. <see cref="BitPdfTextCoalescing.Compact"/> merges
    /// same-line, same-style runs into one span per visual line - far fewer DOM
    /// nodes on per-glyph PDFs, with small intra-line position drift (explicit
    /// kerning between runs is approximated). Rotated text always stays exact.
    /// Default is <see cref="BitPdfTextCoalescing.Exact"/>.
    /// </summary>
    [Parameter] public BitPdfTextCoalescing TextCoalescing { get; set; } = BitPdfTextCoalescing.Exact;

    /// <summary>
    /// Custom content rendered at the end of the toolbar, after the built-in controls. The context is the
    /// viewer itself, so the content can drive it through its public API.
    /// </summary>
    [Parameter] public RenderFragment<BitPdfViewer>? ToolbarEndTemplate { get; set; }

    /// <summary>
    /// Which controls the toolbar offers. Combine the flags to build a reduced
    /// toolbar (e.g. navigation and zoom only). Default is
    /// <see cref="BitPdfToolbarItems.All"/>.
    /// </summary>
    [Parameter] public BitPdfToolbarItems ToolbarItems { get; set; } = BitPdfToolbarItems.All;

    /// <summary>
    /// Custom content rendered at the start of the toolbar, before the built-in controls - an app's own
    /// actions (share, annotate, sign) beside the viewer's. The context is the viewer itself, so the content
    /// can drive it through its public API.
    /// </summary>
    [Parameter] public RenderFragment<BitPdfViewer>? ToolbarStartTemplate { get; set; }

    /// <summary>
    /// The CSS width of the viewer container. When not set, the viewer fills the
    /// width its host gives it.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? Width { get; set; }

    /// <summary>
    /// The zoom factor (1 means 100%), two-way bindable. Assigning it switches the
    /// viewer to <see cref="BitPdfZoomMode.Custom"/> and clamps the value to
    /// <see cref="MinZoom"/>..<see cref="MaxZoom"/>.
    /// </summary>
    [Parameter, TwoWayBound] public double Zoom { get; set; } = 1;

    /// <summary>
    /// The explicit zoom factors the toolbar's zoom dropdown offers (1 means 100%).
    /// Values outside <see cref="MinZoom"/>..<see cref="MaxZoom"/> are dropped.
    /// Defaults to 50%, 75%, 100%, 125%, 150%, 200%, 300% and 400%.
    /// </summary>
    [Parameter] public IEnumerable<double>? ZoomPresets { get; set; }

    /// <summary>
    /// The multiplier applied by <see cref="ZoomIn"/> and <see cref="ZoomOut"/>
    /// (and by the toolbar's zoom buttons). Default is <c>1.2</c>, i.e. 20% a step.
    /// </summary>
    [Parameter] public double ZoomStep { get; set; } = 1.2;



    /// <summary>
    /// The largest factor <see cref="BitPdfZoomMode.Automatic"/> magnifies a page to.
    /// Fit-width below it, capped at it above - so a narrow page stays readable on a
    /// wide screen instead of filling it.
    /// </summary>
    public const double AutomaticZoomCap = 1.25;

    /// <summary>
    /// The number of pages of the current document.
    /// </summary>
    public int PageCount => _pages.Count;

    /// <summary>
    /// The current zoom behavior (fit-width, fit-page, actual size or custom).
    /// </summary>
    public BitPdfZoomMode ZoomMode => _zoomMode;

    /// <summary>
    /// The current page layout on the scrollable surface.
    /// </summary>
    public BitPdfScrollMode CurrentScrollMode => _scrollMode;

    /// <summary>
    /// The current spread pairing.
    /// </summary>
    public BitPdfSpreadMode CurrentSpreadMode => _spreadMode;

    /// <summary>
    /// What dragging on the document surface currently does.
    /// </summary>
    public BitPdfCursorTool CurrentCursorTool => _cursorTool;

    /// <summary>
    /// Which side panel is currently open.
    /// </summary>
    public BitPdfSidebar Sidebar => _showThumbnails ? BitPdfSidebar.Thumbnails
        : _showOutline ? BitPdfSidebar.Bookmarks
        : _showAttachments ? BitPdfSidebar.Attachments
        : _showLayers ? BitPdfSidebar.Layers
        : BitPdfSidebar.None;

    /// <summary>
    /// Whether the document exposes any bookmarks.
    /// </summary>
    /// <remarks>Deferred Range information returns its empty/null value until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public bool HasOutline => _outline.Count > 0;

    /// <summary>
    /// The document outline (bookmarks) as a tree, empty when the document has none.
    /// </summary>
    /// <remarks>Deferred Range information returns its empty/null value until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public IReadOnlyList<BitPdfOutlineItem> Outline => _outline;

    /// <summary>
    /// Whether the document carries any embedded file.
    /// </summary>
    /// <remarks>Deferred Range information returns its empty/null value until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public bool HasAttachments => _attachments.Count > 0;

    /// <summary>
    /// The files embedded in the document (the <c>/EmbeddedFiles</c> name tree plus
    /// any <c>/FileAttachment</c> annotation), empty when it carries none.
    /// In Range mode, a file whose raw body exceeds the cache budget is omitted
    /// so other attachments remain available.
    /// </summary>
    /// <remarks>Deferred Range information returns its empty/null value until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public IReadOnlyList<BitPdfAttachment> Attachments => _attachments;

    /// <summary>
    /// Whether the document declares any optional-content group (layer).
    /// </summary>
    /// <remarks>Deferred Range information returns its empty/null value until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public bool HasLayers => _layers.Count > 0;

    /// <summary>
    /// The optional-content groups (layers) the document declares, empty when it
    /// declares none.
    /// </summary>
    /// <remarks>Deferred Range information returns its empty/null value until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public IReadOnlyList<BitPdfLayer> Layers => _layers;

    /// <summary>
    /// Whether the layer is currently painted.
    /// </summary>
    public bool IsLayerVisible(BitPdfLayer layer)
        => layer is not null && _hiddenLayers?.Contains(layer.Id) is not true;

    /// <summary>
    /// Shows or hides an optional-content group and re-renders the pages, the way a
    /// desktop viewer's layers panel does.
    /// </summary>
    public async Task SetLayerVisible(BitPdfLayer layer, bool visible)
    {
        if (layer is null || _hiddenLayers is null) return;

        bool changed = visible ? _hiddenLayers.Remove(layer.Id) : _hiddenLayers.Add(layer.Id);
        if (changed is false) return;

        _hiddenLayersView = new HashSet<string>(_hiddenLayers);

        // Layer visibility is baked into the page fragments, so switching one is a
        // re-render - the same path a rotation takes.
        PreparePages();
        await RenderCurrentPageEagerlyAsync();
        if (IsDisposed) return;

        _spyPending = true;
        Repaint();
    }

    private Task ToggleLayer(BitPdfLayer layer) => SetLayerVisible(layer, IsLayerVisible(layer) is false);

    /// <summary>
    /// Saves an embedded file to the reader's machine.
    /// </summary>
    public async Task DownloadAttachment(BitPdfAttachment attachment)
    {
        if (attachment is null || attachment.Content.Length == 0) return;

        using var stream = new MemoryStream(attachment.Content, writable: false);
        using var streamRef = new DotNetStreamReference(stream, leaveOpen: true);
        // An attachment is whatever file it is, not a pdf: offer it under its declared
        // type, or as opaque bytes, so the browser keeps the name the document gave it.
        string mimeType = attachment.MimeType is { } declared && declared.Contains('/')
            ? declared
            : "application/octet-stream";
        string? failure = null;
        try
        {
            await _js.BitPdfViewerDownload(attachment.Name, streamRef, mimeType);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Reported as Download reports its own, never thrown at the caller.
            failure = ex.Message;
        }
        if (failure is not null && IsDisposed is false) await OnError.InvokeAsync(failure);
    }

    /// <summary>
    /// The parsed document model, or <c>null</c> when nothing is loaded. Exposes the
    /// full engine surface (catalog, pages, cross-reference table) for callers that
    /// need more than the viewer's own API.
    /// </summary>
    /// <remarks>For a stream source, the model, XRef and raw-file streams are valid only
    /// during this viewer load. Released access throws ObjectDisposedException. Use
    /// the asynchronous viewer helpers for rendering and text extraction on a server.
    /// For Range sources, cached synchronous members work; uncached reads throw
    /// <see cref="BitPdfMissingDataException"/> without starting HTTP. Use async viewer helpers.
    /// Retained document/raw-stream references expire with this load. The engine
    /// model is not thread-safe; do not overlap direct access with viewer work.</remarks>
    public BitPdfDocument? Document => _document;

    /// <summary>
    /// The document metadata (<c>/Info</c> fields plus the raw XMP packet), or
    /// <c>null</c> when nothing is loaded.
    /// </summary>
    /// <remarks>Deferred Range information returns its empty/null value until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public BitPdfMetadata? Metadata => _rangeSource is not null ? _rangeMetadata : _streamPreparation is { } stream ? stream.Metadata : ReadDocumentDetail(d => d.Metadata, null);

    /// <summary>
    /// The user access permissions of the loaded document. Every permission is
    /// granted for an unencrypted document, and for no document at all.
    /// </summary>
    public BitPdfPermissions Permissions => ReadDocumentDetail<BitPdfPermissions?>(d => d.Permissions, null) ?? new BitPdfPermissions(-1, false);

    /// <summary>
    /// The document-defined page labels (e.g. "i", "ii", "1", "A-1"), one per page
    /// in document order, or an empty list when nothing is loaded.
    /// </summary>
    /// <remarks>Deferred Range information returns its empty/null value until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public IReadOnlyList<string> PageLabels => _rangeSource is not null ? _rangeLabels : _streamPreparation is { } stream ? stream.PageLabels : ReadDocumentDetail(d => d.PageLabels, null) ?? [];

    /// <summary>
    /// The interactive form fields (<c>/AcroForm</c>) of the loaded document as a
    /// flat list of name/type/value, or an empty list when there is no form.
    /// </summary>
    /// <remarks>Deferred stream or Range form fields return an empty list until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public IReadOnlyList<BitPdfFormField> FormFields => _rangeSource is not null ? _rangeForms : _streamPreparation is { } stream ? stream.FormFields : ReadDocumentDetail(d => d.FormFields, null) ?? [];

    /// <summary>
    /// The tagged-PDF logical structure tree of the loaded document, or an empty
    /// list when the document is untagged.
    /// </summary>
    /// <remarks>Deferred stream or Range structure returns an empty list until loaded.
    /// Use <see cref="LoadDocumentDetailsAsync"/> to await all document details.</remarks>
    public IReadOnlyList<BitPdfStructElement> StructureTree => _rangeSource is not null ? _rangeStructure : _streamPreparation is { } stream ? stream.StructureTree : ReadDocumentDetail(d => d.StructureTree, null) ?? [];

    /// <summary>Reads a detail of the loaded document for a getter of the viewer: a damaged part of the file (or a
    /// document whose source has gone away) reads as the getter's empty value, never as an exception out of the
    /// viewer - a component never throws (see "A component never throws" in src/BlazorUI/CLAUDE.md).</summary>
    private T? ReadDocumentDetail<T>(Func<BitPdfDocument, T> read, T? empty)
    {
        if (_document is not { } document) return empty;
        try { return read(document); }
        catch (Exception ex) when (ex is not OperationCanceledException) { return empty; }
    }

    /// <summary>
    /// The PDF version the loaded document declares (e.g. "1.7"), or <c>null</c>.
    /// </summary>
    public string? PdfVersion => _document?.Version;

    /// <summary>
    /// Whether the loaded document declares an encryption dictionary.
    /// </summary>
    public bool IsEncrypted => _document?.IsEncrypted ?? false;

    /// <summary>
    /// The size in bytes of the loaded document, or <c>0</c> when nothing is loaded.
    /// </summary>
    public long FileSize => _document is not null && _rangeSource is not null ? _rangeSource.Length
        : _document is not null && _streamSource is not null ? _streamSource.Length : _bytes?.LongLength ?? 0;

    /// <summary>
    /// The non-fatal diagnostics collected while the current document was parsed
    /// (e.g. a damaged cross-reference table that had to be rebuilt), empty when
    /// there were none or nothing is loaded.
    /// </summary>
    public IReadOnlyList<string> Warnings => _document?.Warnings ?? [];

    /// <summary>
    /// Whether the viewer currently fills the screen.
    /// </summary>
    public bool IsFullscreen => _fullscreen;

    /// <summary>
    /// The 1-based numbers of the pages whose rendering failed, in ascending order.
    /// Such a page shows an error note in place of its content and is not retried
    /// (retrying a build that already threw only repeats the failure); a reload,
    /// rotation or render-mode change gives every page a fresh attempt.
    /// </summary>
    public IReadOnlyList<int> FailedPages => [.. _failedPages.Order().Select(i => i + 1)];

    /// <summary>
    /// Whether the find box is open.
    /// </summary>
    public bool IsSearchOpen => _showSearch;

    /// <summary>
    /// The current find query, or an empty string when nothing is being searched for.
    /// </summary>
    public string SearchQuery => _searchQuery;

    /// <summary>
    /// The 1-based ordinal of the find match the reader is on, or <c>0</c> when
    /// there is no match.
    /// </summary>
    public int SearchMatchIndex => _searchIndex + 1;

    /// <summary>
    /// The number of matches of the current find query, counted over the whole
    /// document (<c>0</c> when there is no query, or no match).
    /// </summary>
    public int SearchMatchCount => _searchTotal;

    /// <summary>
    /// The raw bytes of the loaded document (fetched ones included), or <c>null</c>
    /// when nothing is loaded.
    /// </summary>
    /// <remarks>Returns null for non-buffered stream or Range documents. Use <see cref="GetBytesAsync"/> for an explicit, unretained copy.</remarks>
    public byte[]? GetBytes() => _bytes;

    // The conditions the toolbar's controls are disabled by, each read by both the disabled and the aria-disabled
    // attribute of every control it disables.
    private bool NoPages => _pages.Count == 0;

    private bool OnFirstPage => CurrentPage <= 1;

    private bool OnLastPage => CurrentPage >= _pages.Count;

    private bool NoSearchMatches => _searchTotal <= 0;

    private bool AttachmentsDisabled => !HasAttachments && !HasDeferredAttachments;

    private bool DownloadDisabled => (_bytes is null && (_document is null || !IsNonBuffered)) || CanDownload is false;

    private bool PrintDisabled => _pages.Count == 0 || CanPrint is false;

    /// <summary>
    /// Navigates to the next page.
    /// </summary>
    public Task NextPage() => GoToPage(CurrentPage + 1);

    /// <summary>
    /// Navigates to the previous page.
    /// </summary>
    public Task PrevPage() => GoToPage(CurrentPage - 1);

    /// <summary>
    /// Navigates to the first page.
    /// </summary>
    public Task FirstPage() => GoToPage(1);

    /// <summary>
    /// Navigates to the last page.
    /// </summary>
    public Task LastPage() => GoToPage(_pages.Count);

    /// <summary>
    /// Navigates to the provided page number (1-based).
    /// </summary>
    public async Task GoToPage(int pageNumber)
    {
        if (_pages.Count == 0) return;

        // While a navigation is on its way to its scroll, whatever the spy reports is
        // where the surface WAS - acting on it would cancel this navigation.
        _navigationsInFlight++;
        try
        {
            await GoToPageCoreAsync(pageNumber);
        }
        finally
        {
            _navigationsInFlight--;
        }
    }

    // Navigations between their start and the scroll they end with (see OnPageVisible).
    private int _navigationsInFlight;

    private async Task GoToPageCoreAsync(int pageNumber)
    {
        // Going somewhere else replaces keeping the old spot: a zoom that preceded this
        // jump (a destination's own scale, say) must not pull the reader back to where
        // they were once its render lands.
        _zoomAnchorPending = false;

        int version = _loadVersion; // a reload during the awaits below supersedes this navigation
        int target = Math.Clamp(pageNumber, 1, _pages.Count);
        if (target != CurrentPage)
        {
            // A host that bound the page one way owns it: the assignment is refused
            // and this navigation stops rather than desynchronizing the two.
            if (await AssignPageFromViewer(target) is false) return;
            AnnouncePage();
            await OnPageChanged.InvokeAsync(CurrentPage);
            // OnPageChanged is user code: a reload (or new Source) during it makes
            // this navigation stale, and a newer GoToPage or a scroll-spy update
            // (OnPageVisible) may have moved CurrentPage on - either way this
            // navigation is superseded, so don't render or scroll for it.
            if (version != _loadVersion || CurrentPage != target) return;
        }

        // Render the destination before scrolling so jumps (toolbar, thumbnails,
        // outline) land on content instead of a placeholder.
        if (await RenderPageAsync(target - 1) && version == _loadVersion && CurrentPage == target)
        {
            EvictDistantPages();
            StateHasChanged();
        }

        // A fit mode follows the page in front of the reader, so a jump onto a page of
        // another size re-fits before the scroll lands on it.
        if (IsDisposed is false && version == _loadVersion && CurrentPage == target)
        {
            await RefitForCurrentPageAsync();
        }

        // RenderPageAsync may have yielded; if the component was disposed, this load
        // was superseded, or a newer navigation moved on in that window, don't drive
        // JS for this stale target. Scroll to the captured target, not the mutable
        // CurrentPage, so a concurrent update can't redirect this call's scroll.
        if (IsDisposed || version != _loadVersion || CurrentPage != target) return;

        await _js.BitPdfViewerScrollToPage(_containerRef, target);
        if (_showThumbnails)
        {
            await ScrollActiveThumbIntoViewAsync();
        }
    }

    /// <summary>Moves <see cref="CurrentPage"/> on the viewer's own account (a toolbar
    /// jump, a scroll) and keeps the applied snapshot in step. The snapshot is taken
    /// BEFORE the assignment: a bound host re-renders with the new value while
    /// <c>CurrentPageChanged</c> runs, and that echo must not read as the host
    /// navigating - it would restart the scroll, cutting a smooth jump off halfway.</summary>
    private async Task<bool> AssignPageFromViewer(int page)
    {
        int previous = _appliedPage;
        _appliedPage = page;
        if (await AssignCurrentPage(page) is false)
        {
            _appliedPage = previous;
            return false;
        }
        _appliedPage = CurrentPage;
        return true;
    }

    /// <summary>
    /// Navigates to a destination: its page, and - when the destination names a
    /// vertical position - that position within the page, so a bookmark pointing at
    /// the middle of a long page lands there instead of at its top.
    /// <br />
    /// The offset follows the page's own <c>/Rotate</c> and <see cref="Rotation"/>:
    /// on a page turned a quarter the screen's vertical runs along the PDF's x axis,
    /// so it is read from the destination's left coordinate, and navigation falls
    /// back to the page itself when the destination does not name that one.
    /// </summary>
    public async Task GoToDestination(BitPdfDestination? destination)
    {
        if (destination?.PageNumber is not int pageNo) return;

        // An XYZ destination may also name the scale to read it at; 0 (or no value)
        // is the spec's "retain the current zoom", which is what most files carry.
        if (destination.Zoom is > 0.01 and var wanted && Math.Abs(wanted - Zoom) > 0.0001)
        {
            await SetZoom(wanted);
        }

        await GoToPage(pageNo);
        if (IsDisposed) return;

        int index = pageNo - 1;
        if (_document is null || index < 0 || index >= _document.PageCount) return;

        // The page's box is read off the file: a damaged page (or one of a non-buffered source whose bytes cannot be
        // read now) leaves the reader at the page's top rather than failing the navigation.
        double? offsetPoints;
        try { offsetPoints = DestinationOffset(_document.Pages[index], destination); }
        catch (Exception ex) when (ex is not OperationCanceledException) { return; }
        if (offsetPoints is not double points) return;

        double offset = points * Zoom;
        if (offset <= 0.5) return;

        try
        {
            await _js.BitPdfViewerScrollToPageOffset(_containerRef, pageNo, offset);
        }
        catch (JSDisconnectedException) { }
    }

    /// <summary>
    /// How far down the displayed page, in points, a destination sits - or <c>null</c>
    /// when it does not name the coordinate the screen's vertical is read from. It
    /// mirrors the renderer's viewport: the page box need not start at the origin, and
    /// the page's own rotation adds to the viewer's.
    /// </summary>
    private double? DestinationOffset(BitPdfPage page, BitPdfDestination destination)
    {
        double[] box = page.MediaBox;
        double x0 = Math.Min(box[0], box[2]), x1 = Math.Max(box[0], box[2]);
        double y0 = Math.Min(box[1], box[3]), y1 = Math.Max(box[1], box[3]);

        int rotation = ((page.Rotate + Rotation) % 360 + 360) % 360;

        // PDF coordinates run up from the bottom-left, CSS ones down from the top.
        return rotation switch
        {
            90 => destination.Left - x0,
            180 => destination.Top - y0,
            270 => x1 - destination.Left,
            _ => y1 - destination.Top,
        };
    }

    /// <summary>
    /// Navigates to a named destination (the <c>/Dests</c> entry a link or an
    /// external anchor refers to). Does nothing when the document does not declare it.
    /// </summary>
    /// <remarks>A damaged name tree declares nothing. A source that cannot be read is reported through
    /// <see cref="OnError"/> (the document stays open) and navigates nowhere; nothing is thrown.</remarks>
    public async Task GoToNamedDestination(string name)
    {
        if (_document is null || string.IsNullOrEmpty(name)) return;

        int version = _loadVersion;
        BitPdfDestination? destination = null;
        try
        {
            destination = IsNonBuffered
                ? await RunDocumentWorkAsync(document => document.ResolveDestination(name), default)
                : _document.ResolveDestination(name);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) when (BitPdfByteSourceErrors.IsContentError(ex)) { /* a damaged name tree is not a navigation failure */ }
        catch (Exception ex)
        {
            // A source that cannot be read is reported, never thrown at the caller.
            await ReportHelperFailureAsync(ex, version);
            return;
        }

        await GoToDestination(destination);
    }

    /// <summary>
    /// Zooms in by one <see cref="ZoomStep"/> (20% by default).
    /// </summary>
    public Task ZoomIn() => SetZoom(Zoom * EffectiveZoomStep);

    /// <summary>
    /// Zooms out by one <see cref="ZoomStep"/> (20% by default).
    /// </summary>
    public Task ZoomOut() => SetZoom(Zoom / EffectiveZoomStep);

    /// <summary>
    /// Sets an explicit zoom factor (1 means 100%), switching the viewer to
    /// <see cref="BitPdfZoomMode.Custom"/>. The value is clamped to
    /// <see cref="MinZoom"/>..<see cref="MaxZoom"/>.
    /// </summary>
    public async Task SetZoom(double zoom)
    {
        _zoomMode = BitPdfZoomMode.Custom;
        await KeepReadingPositionAsync();
        await SetZoomValueAsync(zoom);
        Repaint();
    }

    /// <summary>
    /// Sets the zoom mode (fit-width, fit-page, actual size or custom).
    /// </summary>
    public async Task SetZoomMode(BitPdfZoomMode mode)
    {
        _zoomMode = mode;
        await KeepReadingPositionAsync();
        if (mode == BitPdfZoomMode.ActualSize)
        {
            await SetZoomValueAsync(1.0);
        }
        else
        {
            await ApplyFitAsync();
        }
        Repaint();
    }

    /// <summary>Records where the reader is before a zoom re-sizes the pages, so the
    /// render that follows puts that spot back at the viewport's edge. Without it the
    /// scroll offset stays put in pixels while everything above it grows or shrinks,
    /// and zooming on page 5 of a long document lands the reader on page 3.</summary>
    private async Task KeepReadingPositionAsync()
    {
        // Only once the surface is live: there is nothing to keep before the first
        // interactive render, and no JS to call while prerendering.
        if (_dotnetObj is null || _pages.Count == 0) return;

        try
        {
            await _js.BitPdfViewerStashViewAnchor(_containerRef);
            _zoomAnchorPending = true;
        }
        catch (JSDisconnectedException) { }
        catch (OperationCanceledException) when (IsDisposed) { } // a circuit going down cancels the calls in flight
    }

    /// <summary>
    /// Changes how the pages are laid out on the scrollable surface.
    /// </summary>
    public async Task SetScrollMode(BitPdfScrollMode mode)
    {
        if (mode == _scrollMode) return;

        _scrollMode = mode;
        // The layout axis changed under the scroll spy: re-register it (and re-fit)
        // so lazy rendering measures against the new geometry.
        _spyPending = true;
        Repaint();
        await GoToPage(CurrentPage);
    }

    /// <summary>
    /// Changes how pages are paired into spreads.
    /// </summary>
    public async Task SetSpreadMode(BitPdfSpreadMode mode)
    {
        if (mode == _spreadMode) return;

        _spreadMode = mode;
        _spyPending = true;
        Repaint();
        await GoToPage(CurrentPage);
    }

    /// <summary>
    /// Changes what dragging on the document surface does.
    /// </summary>
    public void SetCursorTool(BitPdfCursorTool tool)
    {
        if (tool == _cursorTool) return;

        _cursorTool = tool;
        Repaint();
    }

    /// <summary>
    /// Rotates all pages 90 degrees clockwise.
    /// </summary>
    public Task RotateClockwise() => SetRotation(Rotation + 90);

    /// <summary>
    /// Rotates all pages 90 degrees counter-clockwise.
    /// </summary>
    public Task RotateCounterClockwise() => SetRotation(Rotation - 90);

    /// <summary>
    /// Rotates all pages to the given absolute angle in degrees. The value is
    /// normalized to the nearest quarter turn (0, 90, 180 or 270).
    /// </summary>
    public async Task SetRotation(int degrees)
    {
        int normalized = NormalizeRotation(degrees);
        if (normalized == Rotation) return;

        // Snapshot first, as for the page: the host's echo of the new angle arrives
        // during the assignment and must not re-apply the rotation a second time.
        int previous = _appliedRotation;
        _appliedRotation = normalized;
        if (await AssignRotation(normalized) is false)
        {
            _appliedRotation = previous;
            return;
        }
        await OnRotationChanged.InvokeAsync(Rotation);
        if (IsDisposed) return;

        await ApplyRotationAsync();
    }

    // Nearest quarter turn, so an off-axis angle lands on the turn it is closest to
    // rather than being truncated toward zero.
    private static int NormalizeRotation(int degrees) => (((int)Math.Round(degrees / 90.0) * 90) % 360 + 360) % 360;

    /// <summary>Re-prepares and re-renders the pages for the angle <see cref="Rotation"/>
    /// ALREADY holds. This is the host-driven half of <see cref="SetRotation"/>, which has
    /// nothing to assign when the parameter arrived carrying the new angle itself.</summary>
    private async Task ApplyRotationAsync()
    {
        // Taken before the await below, so a re-render caused by the assignment does not
        // come back through here for the same angle.
        _appliedRotation = Rotation;

        // Best effort: an off-axis angle from the host is normalized in place when the
        // parameter is two-way bound, and rendered as given when the host owns it.
        int normalized = NormalizeRotation(Rotation);
        if (normalized != Rotation && await AssignRotation(normalized)) _appliedRotation = Rotation;
        if (IsDisposed) return;

        // A turned page has another height, so the pixel offset alone would land the
        // reader pages away from where they were: keep the spot, as a zoom does.
        await KeepReadingPositionAsync();
        PreparePages();
        // Flagged before the eager render yields: the render it lets through re-fits the
        // turned pages, and the kept spot must wait for that fit, not land before it.
        _spyPending = true;
        await RenderCurrentPageEagerlyAsync();
        Repaint();
    }

    /// <summary>
    /// Loads a document without going through the <see cref="Source"/> parameter -
    /// what the toolbar's open-file button uses, and what host code can call to swap
    /// the document imperatively. Passing <c>null</c> closes the current one.
    /// <br />
    /// The <see cref="Source"/> parameter still wins: a later host render that changes
    /// it replaces whatever was opened this way.
    /// </summary>
    public async Task OpenAsync(BitPdfSource? source)
    {
        await OpenCoreAsync(source);
        Repaint();
    }

    /// <summary>The shared load path of the <see cref="Source"/> parameter and
    /// <see cref="OpenAsync"/>.</summary>
    private async Task OpenCoreAsync(BitPdfSource? source)
    {
        // REPLACING a document starts it unrotated on page one - a page number
        // belonging to the file just closed means nothing in the new one. The
        // FIRST document is different: a host that opened the viewer at page 12
        // asked for page 12, and resetting it would throw that away.
        bool replacing = _pages.Count > 0;
        _source = source;
        if (replacing)
        {
            // Through the two-way setters, so a bound host sees the reset. The snapshots
            // go first: the host's echo of these values arrives DURING the assignment,
            // and must not read as the host rotating or navigating the old document.
            _appliedRotation = 0;
            _appliedPage = 1;
            await AssignRotation(0);
            await AssignCurrentPage(1);
        }
        int wanted = Math.Max(1, CurrentPage);
        _appliedRotation = Rotation;
        _appliedPage = CurrentPage;
        _textCoalescing = TextCoalescing;
        _renderMode = RenderMode;
        int version = _loadVersion + 1; // the version LoadAsync claims as it starts
        await LoadAsync();
        if (IsDisposed) return;

        // The load renders around whatever CurrentPage says, but the requested
        // page may be past the end of a shorter document; land on a real one.
        if (wanted > 1 && _pages.Count > 0)
        {
            await GoToPage(wanted);
            _appliedPage = CurrentPage;
        }
        AnnouncePage();

        // The loading state is cleared and the initial render was attempted. A page
        // that could not build reports OnError separately; the opened document and
        // its toolbar remain available to the host.
        // Owed only by the load that published its document and has not been superseded
        // (by a newer Source, possibly one the GoToPage above awaited long enough for).
        if (IsDisposed || _loadedVersion != version || _loadVersion != version) return;
        await OnDocumentLoaded.InvokeAsync();
    }

    /// <summary>Reads the file the reader picked with the toolbar's open-file button.
    /// A host that handles <see cref="OnFileOpened"/> drives <see cref="Source"/>
    /// itself; otherwise the viewer opens it.</summary>
    // Bumped after every pick. An <input type="file"> keeps the file it holds, so
    // choosing the SAME file again raises no change event; keying the element on this
    // counter gives each pick a fresh input, which is what makes a re-pick work.
    private int _filePickerGeneration;

    private async Task OnFilePicked(InputFileChangeEventArgs e)
    {
        _filePickerGeneration++;
        var file = e.FileCount > 0 ? e.File : null;
        if (file is null) return;

        try
        {
            // OpenReadStream caps the size it will hand over, so the cap is the
            // parameter rather than the framework's 512 KB default.
            using var stream = file.OpenReadStream(MaxOpenFileSize);
            var source = await BitPdfSource.FromStreamAsync(stream, file.Name);
            if (IsDisposed) return;

            if (OnFileOpened.HasDelegate)
            {
                await OnFileOpened.InvokeAsync(source);
                return;
            }
            await OpenCoreAsync(source);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;

            _status = string.Format(ActiveStrings.ErrorFormat, ex.Message);
            // With no document on screen the failure takes its place, as a load's does. With
            // one - or with a load still on its way (a URL Source downloading, say), which owns
            // the surface and its progress bar - only the live region says the pick went wrong.
            if (_pages.Count == 0 && _loading is false)
            {
                _errorMessage = ex.Message;
            }
            else
            {
                Announce(_status);
            }
            await OnError.InvokeAsync(ex.Message);
        }
    }

    /// <summary>
    /// Requests a re-render after a state change made through the public API. The
    /// toolbar's own handlers repaint on their own; a call from host code does not,
    /// so every public mutator ends here.
    /// </summary>
    private void Repaint()
    {
        if (IsDisposed) return;

        StateHasChanged();
    }

    /// <summary>
    /// Downloads the original document bytes. Works for URL sources too: the bytes
    /// fetched for the current document are reused. Stream sources copy directly
    /// from their captured origin, without retaining a complete server buffer.
    /// <see cref="OnDownloading"/> runs first and may rename or cancel it.
    /// Active download failures are reported through <see cref="OnError"/>, never thrown;
    /// <see cref="OnDownloading"/> exceptions are the host's and propagate.
    /// </summary>
    public async Task Download()
    {
        // A Ctrl+S (or a toolbar click) while the host's OnDownloading is still deciding
        // - an async rename prompt, say - is not a second download.
        if (_rangeSource is not null) { await DownloadRangeAsync(); return; }
        if (CanDownload is false || _downloading) return;

        // _bytes holds whatever the current document was parsed from, whether it
        // came in as a buffer or was fetched from a URL.
        int version = _loadVersion;
        var source = _document is null ? null : _streamSource;
        var loadToken = _streamLoadCancellation?.Token ?? default;
        byte[]? bytes = _bytes ?? _source?.Bytes;
        if (bytes is null && source is null) return;

        _downloading = true;
        bool gateHeld = false;
        string? failure = null;
        try
        {
            string fileName = DownloadFileName;
            if (OnDownloading.HasDelegate)
            {
                var args = new BitPdfDownloadArgs(fileName);
                await OnDownloading.InvokeAsync(args);
                // A document replaced while the handler ran is not the one it agreed to save.
                if (args.Cancel || IsDisposed || version != _loadVersion) return;

                if (string.IsNullOrWhiteSpace(args.FileName) is false)
                {
                    fileName = args.FileName;
                }
            }

            if (source is not null)
            {
                // A yielding browser copy must not overlap synchronous reads from
                // the page/thumbnail pumps. Host callbacks run before taking the gate.
                await _renderGate.WaitAsync(loadToken);
                gateHeld = true;
                loadToken.ThrowIfCancellationRequested();
                if (IsDisposed || version != _loadVersion) return;
            }

            // Stream the bytes as a Blob rather than pushing a base64 data: URI (which
            // on Blazor Server would traverse SignalR as one huge string).
            try
            {
                using Stream stream = source is not null ? source.OpenReadStream() : new MemoryStream(bytes!, writable: false);
                using var streamRef = new DotNetStreamReference(stream, leaveOpen: true);
                var download = _js.BitPdfViewerDownload(fileName, streamRef);
                if (source is null) await download;
                else await download.AsTask().WaitAsync(loadToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The browser refusing the download is reported like any other failure of the viewer: a component
                // never throws (see "A component never throws" in src/BlazorUI/CLAUDE.md).
                failure = ex.Message;
            }
        }
        catch (Exception) when (IsDisposed || version != _loadVersion) { }
        finally
        {
            if (gateHeld) _renderGate.Release();
            _downloading = false;
        }
        // Host error handlers may reload or retry: release the gate and busy flag first.
        if (failure is not null && !IsDisposed && version == _loadVersion)
        {
            await OnError.InvokeAsync(failure);
        }
    }

    /// <summary>The file name a download is offered under: the source's own name,
    /// then the document title, then a generic fallback.</summary>
    private string DownloadFileName => SourceFileName
        ?? (_documentTitle is { } title ? $"{title}.pdf" : "document.pdf");

    /// <summary>
    /// Opens the browser print dialog with all pages of the document.
    /// </summary>
    public Task Print() => Print(1, _pages.Count);

    /// <summary>
    /// Opens the browser print dialog with just the page the reader is on.
    /// </summary>
    public Task PrintCurrentPage() => Print(CurrentPage, CurrentPage);

    /// <summary>
    /// Opens the browser print dialog with the pages from <paramref name="from"/> to
    /// <paramref name="to"/> inclusive (1-based). The range is clamped to the
    /// document and reordered if it arrives backwards. <see cref="OnPrinting"/> runs
    /// first and may cancel it.
    /// </summary>
    public async Task Print(int from, int to)
    {
        if (_document is null || _pages.Count == 0 || CanPrint is false) return;

        if (from > to)
        {
            (from, to) = (to, from);
        }
        from = Math.Clamp(from, 1, _pages.Count);
        to = Math.Clamp(to, 1, _pages.Count);
        // A print is already running - catching up pages (its yields let this reentrant
        // call in) or waiting on the host's OnPrinting; a second one would race it and
        // clear _printing while it still runs.
        if (_printBusy) return;

        // Render every page before printing so the output includes all pages, not
        // just the ones scrolled into view. Show progress while catching up. A new
        // Source arriving while this pass yields supersedes it: bail at every yield
        // so a stale print never renders against, or prints, the newer document.
        int version = _loadVersion;
        // A rotation or render-mode change rebuilds the page slots (bumping _renderEpoch)
        // without changing _loadVersion; capture the epoch too so such a change aborts
        // the print rather than letting it render into - or print - cleared slots.
        int epoch = _renderEpoch;
        bool rendered = false;
        _printBusy = true;
        try
        {
            // Asked before any page is rendered for it, and inside the busy guard so a
            // second Ctrl+P while the host decides is not a second print. Eviction stays
            // on meanwhile: a handler awaiting a confirm dialog must not leave every page
            // the reader scrolls past in the DOM.
            if (OnPrinting.HasDelegate)
            {
                var args = new BitPdfPrintArgs(from, to);
                await OnPrinting.InvokeAsync(args);
                if (args.Cancel || IsDisposed || version != _loadVersion || epoch != _renderEpoch) return;
            }

            // Suspend eviction while catching up: the lazy-render pump can run during
            // the yields below and would otherwise evict pages this pass has already
            // rendered (the loop only moves forward), printing placeholders.
            _printing = true;

            for (int i = from - 1; i < to; i++)
            {
                if (_pages[i] is null)
                {
                    if (!rendered)
                    {
                        _loading = true;
                        _progress = 0;
                        Announce(ActiveStrings.PreparingPrint);
                        StateHasChanged();
                        await Task.Delay(1);
                        if (IsDisposed || version != _loadVersion || epoch != _renderEpoch) return;
                        rendered = true;
                    }
                    bool ok = await RenderPageAsync(i);
                    // Yield between page renders so the browser can paint the progress
                    // bar and stay responsive while a large document is prepared on the
                    // single WASM thread (mirrors the lazy-render pumps).
                    await Task.Delay(1);
                    if (IsDisposed || version != _loadVersion || epoch != _renderEpoch) return;
                    // A page that failed to build (e.g. malformed) leaves its slot empty
                    // and RenderPageAsync returns false; the failure is surfaced via
                    // OnError. Abort rather than open the print dialog with a blank page
                    // mid-document. A false result whose slot was meanwhile filled by the
                    // lazy pump is fine - only a still-empty slot means a real failure.
                    if (!ok && _pages[i] is null)
                    {
                        Announce(ActiveStrings.PrintAborted);
                        return;
                    }
                    _progress = (i - from + 2) / (double)(to - from + 1);
                    StateHasChanged();
                }
            }
            if (rendered)
            {
                _loading = false;
                _progress = null;
                int paintTarget = _canvasDirtyGen;
                if (RenderMode == BitPdfRenderMode.Canvas && _canvasPaintedGen < paintTarget)
                {
                    // Canvas pixels are painted by JS in OnAfterRenderAsync, which a
                    // fixed delay cannot reliably outwait while a large document paints.
                    // Park until the paint pass for this exact generation completes, so
                    // no page prints blank (and an earlier/empty pass can't release us).
                    _canvasPaintSignalGen = paintTarget;
                    _canvasPaintSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    StateHasChanged();
                    await _canvasPaintSignal.Task;
                }
                else
                {
                    StateHasChanged();
                    await Task.Delay(1); // let the DOM paint the freshly rendered pages
                }
                if (IsDisposed || version != _loadVersion || epoch != _renderEpoch) return;
            }

            // Re-validate immediately before printing: a rotation or mode change during
            // the canvas-paint wait above (which has no other checkpoint) must not print
            // cleared slots.
            if (IsDisposed || version != _loadVersion || epoch != _renderEpoch) return;
            await _js.BitPdfViewerPrint(_containerRef, from, to);
        }
        finally
        {
            _printBusy = false;
            // Resume eviction even for superseded or failed prints.
            _printing = false;
            // Print rendered ALL pages with eviction suspended; trim them back to the
            // normal window now that the snapshot is built (EvictDistantPages no-ops
            // until _printing is cleared above). Runs for superseded and failed prints
            // too, so a large document doesn't stay fully materialized in the DOM.
            EvictDistantPages();
            // Only the print that still owns _loadVersion may clear the progress bar
            // and request the trim render; a superseded one must not touch the newer
            // load's state (it repaints on its own).
            if (version == _loadVersion)
            {
                _loading = false;
                _progress = null;
                StateHasChanged();
            }
        }
    }

    /// <summary>
    /// Toggles the fullscreen mode of the viewer.
    /// </summary>
    public async Task ToggleFullscreen()
    {
        await _js.BitPdfViewerToggleFullscreen(RootElement);
    }

    /// <summary>
    /// Whether the viewer is in presentation mode: fullscreen, one page at a time,
    /// scaled to fit, with the chrome out of the way.
    /// </summary>
    public bool IsPresenting => _presenting;

    /// <summary>
    /// Enters or leaves presentation mode. Entering remembers the layout the reader
    /// had, so leaving - however it happens, including the browser's own Escape -
    /// puts it back.
    /// </summary>
    public Task TogglePresentationMode()
        => _presenting ? ExitPresentationMode() : EnterPresentationMode();

    /// <summary>
    /// Shows the document fullscreen, one page at a time, scaled to fit the screen.
    /// </summary>
    public async Task EnterPresentationMode()
    {
        if (_presenting || _pages.Count == 0) return;

        _presentingScrollMode = _scrollMode;
        _presentingZoomMode = _zoomMode;
        _presentingZoom = Zoom;
        _presentingSidebar = Sidebar;
        _presenting = true;
        ClassBuilder.Reset(); // the presenting modifier is on the root class

        await ShowSidebar(BitPdfSidebar.None);
        await SetScrollMode(BitPdfScrollMode.Page);
        await SetZoomMode(BitPdfZoomMode.FitPage);
        if (IsDisposed) return;

        Repaint();
        // Toggle, not request: asking for fullscreen while the viewer is ALREADY
        // fullscreen would leave it, which is the opposite of entering presentation.
        if (_fullscreen is false)
        {
            await _js.BitPdfViewerToggleFullscreen(RootElement);
        }

        // Presenting hides the toolbar, so the button (or anything else in it) that
        // started the presentation loses focus to the body - outside the root, where
        // the shortcut listener never sees the arrow keys, Space or Escape. The
        // surface is the one part left on screen, so focus goes there.
        try
        {
            await _js.BitPdfViewerFocus(_containerRef, preventScroll: true);
        }
        catch (JSDisconnectedException) { }
    }

    /// <summary>
    /// Leaves presentation mode and restores the layout it replaced.
    /// </summary>
    public async Task ExitPresentationMode()
    {
        if (_presenting is false) return;

        _presenting = false;
        ClassBuilder.Reset();
        await SetScrollMode(_presentingScrollMode);
        // A custom zoom is a value, not a mode: re-fitting would drop a reader who
        // was at 200% back to whatever fit-page worked out to.
        if (_presentingZoomMode == BitPdfZoomMode.Custom)
        {
            await SetZoom(_presentingZoom);
        }
        else
        {
            await SetZoomMode(_presentingZoomMode);
        }
        await ShowSidebar(_presentingSidebar);
        if (IsDisposed) return;

        Repaint();
        // Only leave fullscreen when we are still in it: an Escape (or the browser's
        // own exit) already did, and this call is the notification's aftermath.
        try
        {
            await _js.BitPdfViewerExitFullscreen();
        }
        catch (JSDisconnectedException) { }
    }

    /// <summary>
    /// Renders a single page (1-based) to self-contained HTML, or an
    /// empty string when no document is loaded, the number is out of range or the page cannot be rendered.
    /// </summary>
    /// <remarks>An active non-buffered source returns an empty string: use <see cref="RenderPageHtmlAsync"/> for it.</remarks>
    public string RenderPageHtml(int pageNumber)
    {
        if (IsBufferedHelperUnavailable(nameof(RenderPageHtml), nameof(RenderPageHtmlAsync))) return string.Empty;
        if (_document is null || pageNumber < 1 || pageNumber > _document.PageCount)
        {
            return string.Empty;
        }
        try
        {
            return new BitPdfHtmlRenderer(_document.Pages[pageNumber - 1], _document.XRef, Rotation)
            {
                TextCoalescing = TextCoalescing,
                // The rendered fragment matches what the viewer is showing, layers included.
                HiddenLayers = _hiddenLayersView,
            }.Render();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return string.Empty; // a page that cannot be built renders nothing, as it does in the viewer
        }
    }

    /// <summary>
    /// The text the reader currently has selected in the document, or an empty string
    /// when nothing inside the viewer is selected. Reads the live DOM selection over
    /// the page's text layer, so it is the words the reader sees - in reading order,
    /// and only the ones they actually highlighted.
    /// </summary>
    public async Task<string> GetSelectedText()
    {
        try
        {
            return await _js.BitPdfViewerGetSelectedText(_containerRef) ?? string.Empty;
        }
        catch (JSDisconnectedException)
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Drops the reader's selection inside the document. A selection made elsewhere on
    /// the hosting page is left alone.
    /// </summary>
    public async Task ClearSelection()
    {
        try
        {
            await _js.BitPdfViewerClearSelection(_containerRef);
        }
        catch (JSDisconnectedException) { }
    }

    /// <summary>
    /// Extracts the visible text of a single page (1-based) for search or
    /// copy, or an empty string when unavailable.
    /// </summary>
    /// <remarks>An active non-buffered source returns an empty string: use <see cref="ExtractPageTextAsync"/> for it.</remarks>
    public string ExtractPageText(int pageNumber)
    {
        if (IsBufferedHelperUnavailable(nameof(ExtractPageText), nameof(ExtractPageTextAsync))) return string.Empty;
        if (_document is null || pageNumber < 1 || pageNumber > _document.PageCount)
        {
            return string.Empty;
        }
        return ExtractPageTextOrEmpty(_document, pageNumber - 1);
    }

    /// <summary>The text of one page of a buffered document, or an empty string for a page whose content cannot
    /// be read - the text a damaged page shows the reader.</summary>
    private static string ExtractPageTextOrEmpty(BitPdfDocument document, int index)
    {
        try { return document.Pages[index].ExtractText(); }
        catch (Exception ex) when (ex is not OperationCanceledException) { return string.Empty; }
    }

    /// <summary>
    /// Extracts the visible text of the whole document, one page per entry of the
    /// returned sequence joined by <paramref name="pageSeparator"/>. Reuses the
    /// index the find box builds, so a second call after a search is free.
    /// </summary>
    /// <remarks>An active non-buffered source returns an empty string: use <see cref="ExtractTextAsync"/> for it.</remarks>
    public string ExtractText(string pageSeparator = "\n\n")
    {
        if (IsBufferedHelperUnavailable(nameof(ExtractText), nameof(ExtractTextAsync))) return string.Empty;
        if (_document is null) return string.Empty;

        _pageText ??= new string?[_document.PageCount];
        var builder = new System.Text.StringBuilder();
        for (int i = 0; i < _document.PageCount; i++)
        {
            _pageText[i] ??= ExtractPageTextOrEmpty(_document, i);
            if (i > 0)
            {
                builder.Append(pageSeparator);
            }
            builder.Append(_pageText[i]);
        }
        return builder.ToString();
    }

    /// <summary>
    /// Opens the given side panel, or closes the open one when
    /// <see cref="BitPdfSidebar.None"/> is passed. Opening the bookmarks panel of a
    /// document without an outline closes the sidebar instead.
    /// </summary>
    public async Task ShowSidebar(BitPdfSidebar sidebar)
    {
        // A panel with nothing to show closes the sidebar rather than opening empty.
        if ((sidebar == BitPdfSidebar.Bookmarks && HasOutline is false && !HasDeferredEssentials)
            || (sidebar == BitPdfSidebar.Attachments && HasAttachments is false && !HasDeferredAttachments)
            || (sidebar == BitPdfSidebar.Layers && HasLayers is false && !HasDeferredEssentials))
        {
            sidebar = BitPdfSidebar.None;
        }
        if (sidebar == Sidebar) return;

        // The open panel leaves the DOM with this change. A reader inside it (F4 from a
        // thumbnail, say) would be dropped onto the body - outside the viewer and its
        // shortcuts - so once the panel is gone the script, which knows where focus was,
        // moves it to the surface.
        if (Sidebar != BitPdfSidebar.None)
        {
            _focusSurfacePending = true;
        }

        bool wasThumbnails = _showThumbnails;
        _showThumbnails = sidebar == BitPdfSidebar.Thumbnails;
        _showOutline = sidebar == BitPdfSidebar.Bookmarks;
        _showAttachments = sidebar == BitPdfSidebar.Attachments;
        _showLayers = sidebar == BitPdfSidebar.Layers;

        if (_showThumbnails)
        {
            // Attach the sidebar spy after its element renders; it fills the
            // visible thumbnails on its own.
            _thumbSpyPending = true;
        }
        else if (wasThumbnails)
        {
            // The sidebar element is leaving the DOM; drop its scroll listener.
            try
            {
                await _js.BitPdfViewerDisposeThumbSpy(_thumbsRef);
            }
            catch (JSDisconnectedException) { }
        }

        Repaint();
        await OnSidebarChanged.InvokeAsync(sidebar);
        if (_showAttachments && HasDeferredAttachments) await LoadRangeAttachmentsForPanelAsync();
    }

    /// <summary>
    /// Opens the find box (when it is closed) and searches the document for
    /// <paramref name="query"/>. An empty query just clears the current matches.
    /// </summary>
    public async Task Search(string? query)
    {
        _showSearch = true;
        SetSearchQueryFromCode(query ?? "");
        Repaint(); // the find box may not be in the DOM yet
        await RunSearchAsync();
    }

    /// <summary>
    /// Sets the find options and re-runs the current query against them. A
    /// <c>null</c> leaves that option as it is.
    /// </summary>
    public async Task SetSearchOptions(bool? matchCase = null, bool? wholeWord = null,
        bool? matchDiacritics = null, bool? highlightAll = null)
    {
        bool recount = false;
        if (matchCase is bool mc && mc != _matchCase) { _matchCase = mc; recount = true; }
        if (wholeWord is bool ww && ww != _wholeWord) { _wholeWord = ww; recount = true; }
        if (matchDiacritics is bool md && md != _matchDiacritics)
        {
            _matchDiacritics = md;
            _pageSearch = null; // the canonical index belongs to the previous setting
            recount = true;
        }
        bool repaint = highlightAll is bool ha && ha != _highlightAll;
        if (repaint) _highlightAll = highlightAll!.Value;

        if (recount)
        {
            await RunSearchAsync();
        }
        else if (repaint)
        {
            // Only the decoration changed; the matches are the ones already counted.
            await ApplyHighlightsAsync(scrollToCurrent: false);
        }
        Repaint();
    }

    /// <summary>Whether the find box compares case-sensitively.</summary>
    public bool SearchMatchCase => _matchCase;

    /// <summary>Whether the find box matches whole words only.</summary>
    public bool SearchWholeWord => _wholeWord;

    /// <summary>Whether the find box tells an accented letter apart from its bare form.</summary>
    public bool SearchMatchDiacritics => _matchDiacritics;

    /// <summary>Whether the find box paints every match, not just the current one.</summary>
    public bool SearchHighlightAll => _highlightAll;

    /// <summary>
    /// Moves to the next find match, wrapping around at the end.
    /// </summary>
    public Task FindNext() => GotoMatch(_searchIndex + 1);

    /// <summary>
    /// Moves to the previous find match, wrapping around at the start.
    /// </summary>
    public Task FindPrevious() => GotoMatch(_searchIndex - 1);

    /// <summary>
    /// Clears the current find query and its highlights.
    /// </summary>
    public async Task ClearSearch()
    {
        SetSearchQueryFromCode("");
        await ClearSearchAsync();
        Repaint();
    }

    // ----- Built-in password prompt -----

    /// <summary>Parks the load until the reader submits a password or cancels. The
    /// progress bar is hidden while waiting - the viewer is not working, it is
    /// asking - and restored by the caller for the retry parse.</summary>
    private Task<string?> PromptForPasswordAsync(bool rejected)
    {
        _passwordRejected = rejected;
        _passwordInput = "";
        _loading = false;
        _focusPasswordPending = true;
        // One dialog at a time: an unanswered request would otherwise be dropped on
        // the floor, leaving whoever awaits it parked forever.
        CompletePasswordRequest(null);
        _passwordRequest = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        StateHasChanged();
        return _passwordRequest.Task;
    }

    private void SubmitPassword() => CompletePasswordRequest(_passwordInput);

    private void CancelPassword() => CompletePasswordRequest(null);

    private void CompletePasswordRequest(string? password)
    {
        var request = _passwordRequest;
        _passwordRequest = null;
        _passwordInput = "";
        request?.TrySetResult(password);
    }

    /// <summary>Closes the password dialog on Escape from anywhere inside it - the
    /// input's own handler only sees the keys typed into the box, and the global
    /// shortcut listener is off whenever <see cref="EnableKeyboardShortcuts"/> is.</summary>
    private void OnPasswordDialogKeyDown(KeyboardEventArgs e)
    {
        // Only the plain key, the one the dialog claims: an Escape with a modifier is the surrounding surface's.
        if (e.IsPlainEscape())
        {
            CancelPassword();
        }
    }

    /// <summary>Closes the properties dialog on Escape. The global shortcut listener
    /// does the same, but it is off whenever <see cref="EnableKeyboardShortcuts"/> is,
    /// and a modal must always be closable from the keyboard.</summary>
    private void OnPropertiesKeyDown(KeyboardEventArgs e)
    {
        // Only the plain key, the one the dialog claims: an Escape with a modifier is the surrounding surface's.
        if (e.IsPlainEscape())
        {
            _showProperties = false;
        }
    }

    private void OnPasswordInput(string? text) => _passwordInput = text ?? "";

    private void OnPasswordKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            SubmitPassword();
        }
        // Only the plain key, the one the dialog around the box claims: an Escape with a modifier is the
        // surrounding surface's.
        else if (e.IsPlainEscape())
        {
            CancelPassword();
        }
    }

    /// <summary>
    /// Opens or closes the document-properties dialog.
    /// </summary>
    public void ToggleProperties()
    {
        _showProperties = !_showProperties;
        // A dialog opens with focus inside it, or a keyboard reader is left behind in
        // the toolbar with a modal they cannot reach (and Escape cannot close).
        _focusPropertiesPending = _showProperties;
        if (_showProperties && IsNonBuffered) _ = LoadDetailsForPropertiesAsync();
        Repaint();
    }



    /// <summary>
    /// Invoked from JavaScript as pages approach the viewport. Renders any of
    /// the requested pages that have not been rendered yet, one page per
    /// event-loop turn: on single-threaded WASM rendering a whole batch in one
    /// go would block scrolling and painting for the entire batch, which shows
    /// up as freezes while scrolling through the document.
    /// </summary>
    [JSInvokable]
    public async Task EnsurePagesRendered(JsonElement pages)
    {
        var pageNumbers = pages.ReadArray(page => page.GetInt32());

        if (IsDisposing || _document is null || pageNumbers is null) return;

        // Insert this batch ahead of older pending work (preserving its own order):
        // it reflects what is near the viewport now, so it must not wait behind
        // pages queued for a viewport the user has already scrolled away from. A page
        // already queued from an older batch is promoted (moved to this front group),
        // not skipped, so a still-visible page never stays stuck behind off-screen work.
        LinkedListNode<int>? tail = null;
        foreach (int n in pageNumbers)
        {
            int idx = n - 1;
            if (idx < 0 || idx >= _pages.Count || _pages[idx] is not null || _failedPages.Contains(idx)) continue;
            if (_renderQueued.TryGetValue(idx, out var existing))
            {
                if (existing == tail) continue; // already placed at this batch's front tip
                _renderQueue.Remove(existing);
            }
            tail = tail is null ? _renderQueue.AddFirst(idx) : _renderQueue.AddAfter(tail, idx);
            _renderQueued[idx] = tail;
        }

        // A pump is already draining the queue (scroll events keep arriving
        // while it yields); the pages just enqueued are picked up by it.
        if (_renderPumpActive) return;

        _renderPumpActive = true;
        int version = _loadVersion; // a reload while yielding invalidates the queue
        try
        {
            while (_renderQueue.Count > 0)
            {
                // Disposal tears the component down: stop and drop the queue.
                if (IsDisposed)
                {
                    _renderQueue.Clear();
                    _renderQueued.Clear();
                    return;
                }
                // A reload replaced the document while this pump yielded. LoadAsync
                // already cleared the queue, so any entries here were enqueued by the
                // new load (whose EnsurePagesRendered saw this pump still active and
                // returned without starting its own). Adopt the current version and
                // keep draining rather than discarding the replacement's pending work.
                if (version != _loadVersion) version = _loadVersion;

                int idx = _renderQueue.First!.Value;
                _renderQueue.RemoveFirst();
                _renderQueued.Remove(idx);
                if (await RenderPageAsync(idx))
                {
                    // RenderPageAsync may have yielded (background build / gate wait); a
                    // reload or disposal in that window means the slots are torn down -
                    // don't evict or re-render against them.
                    if (IsDisposed)
                    {
                        _renderQueue.Clear();
                        _renderQueued.Clear();
                        return;
                    }
                    if (version != _loadVersion) version = _loadVersion;

                    EvictDistantPages();
                    StateHasChanged();
                }
                // Let the browser apply the diff, paint and process scroll input
                // before the next (expensive) page render. Task.Delay (unlike
                // Task.Yield, whose continuation may run before the browser gets
                // control back) guarantees a real event-loop turn on WASM. Runs after a
                // failed render too, so a run of unbuildable pages can't monopolize the
                // UI thread without ever yielding.
                await Task.Delay(1);
            }
        }
        finally
        {
            _renderPumpActive = false;
        }
    }

    /// <summary>
    /// Invoked from JavaScript as thumbnails approach the sidebar viewport.
    /// Renders any requested thumbnails that are still placeholders, one per
    /// event-loop turn (a thumbnail fragment is as heavy as a full page). This is
    /// the sidebar's counterpart to <see cref="EnsurePagesRendered"/> and runs on
    /// the sidebar's own scroll, so opening the panel on a 500-page document
    /// renders only the handful of thumbnails on screen.
    /// </summary>
    [JSInvokable]
    public async Task EnsureThumbsRendered(JsonElement pages)
    {
        var pageNumbers = pages.ReadArray(page => page.GetInt32());

        if (IsDisposing || _document is null || pageNumbers is null) return;

        // Newest sidebar batch first, promoting already-queued thumbnails, mirroring
        // EnsurePagesRendered's prioritization.
        LinkedListNode<int>? tail = null;
        foreach (int n in pageNumbers)
        {
            int idx = n - 1;
            if (idx < 0 || idx >= _thumbs.Count || _thumbs[idx] is not null || _failedThumbs.Contains(idx)) continue;
            if (_thumbQueued.TryGetValue(idx, out var existing))
            {
                if (existing == tail) continue; // already placed at this batch's front tip
                _thumbQueue.Remove(existing);
            }
            tail = tail is null ? _thumbQueue.AddFirst(idx) : _thumbQueue.AddAfter(tail, idx);
            _thumbQueued[idx] = tail;
        }

        if (_thumbPumpActive) return;

        _thumbPumpActive = true;
        int version = _loadVersion;
        try
        {
            while (_thumbQueue.Count > 0)
            {
                if (IsDisposed)
                {
                    _thumbQueue.Clear();
                    _thumbQueued.Clear();
                    return;
                }
                // A reload replaced the document while this pump yielded; the queue was
                // cleared and refilled by the new load. Adopt its version and keep
                // draining rather than discarding the replacement's pending thumbnails
                // (mirrors the page pump in EnsurePagesRendered).
                if (version != _loadVersion) version = _loadVersion;

                int idx = _thumbQueue.First!.Value;
                _thumbQueue.RemoveFirst();
                _thumbQueued.Remove(idx);
                if (await RenderThumbAsync(idx))
                {
                    // A reload or disposal during RenderThumbAsync's gate wait tears the
                    // slots down; stop before touching them.
                    if (IsDisposed)
                    {
                        _thumbQueue.Clear();
                        _thumbQueued.Clear();
                        return;
                    }
                    if (version != _loadVersion) version = _loadVersion;

                    // Evict around the thumbnail just rendered (what the sidebar is
                    // showing), not the current page - scrolling the sidebar leaves the
                    // current page put, so centering on it would blank the very
                    // thumbnails the user just scrolled to.
                    EvictDistantThumbs(idx, idx);
                    StateHasChanged();
                }
                // Yield a real event-loop turn even after a failed thumbnail build so a
                // run of unbuildable pages can't monopolize the UI thread (mirrors the
                // page pump).
                await Task.Delay(1);
            }
        }
        finally
        {
            _thumbPumpActive = false;
        }
    }

    /// <summary>
    /// Invoked from JavaScript when the most-visible page changes.
    /// </summary>
    [JSInvokable]
    public async Task OnPageVisible(int pageNumber)
    {
        // The scroll spy reports until its teardown reaches the script, and a report it sent before
        // that (or one already queued behind the disposal of the circuit) arrives at a viewer that is
        // going away: it moves no page, raises no event and measures nothing.
        if (IsDisposing || IsDisposed) return;

        // One page (or spread) at a time: what is on screen is the current page by
        // construction, so a report can only be late - the page just left, arriving
        // while the key that moves on from it is already navigating - and acting on it
        // would cancel that navigation.
        if (_scrollMode == BitPdfScrollMode.Page) return;

        // Likewise while a navigation is still heading for its scroll: the report is
        // from before it, and the navigation's own arrival is reported afterwards.
        if (_navigationsInFlight > 0) return;

        if (pageNumber != CurrentPage && pageNumber >= 1 && pageNumber <= _pages.Count)
        {
            // As GoToPage: a one-way-bound page belongs to the host, so a scroll must
            // not move it behind the host's back.
            if (await AssignPageFromViewer(pageNumber) is false) return;
            AnnouncePage();
            await OnPageChanged.InvokeAsync(pageNumber);
            if (IsDisposed) return;

            // Keep the sidebar's active thumbnail in view as the main surface
            // scrolls, so lazy-loaded thumbnails follow the reader.
            if (_showThumbnails)
            {
                await ScrollActiveThumbIntoViewAsync();
                // A round trip: a viewer disposed meanwhile has no viewport left to measure,
                // and over a circuit on its way down the measurement throws.
                if (IsDisposed) return;
            }
            // A document whose pages differ in size re-fits as the reader reaches one
            // of another size; a uniform document never pays for the check.
            await RefitForCurrentPageAsync();
            if (IsDisposed) return;

            StateHasChanged();
        }
    }

    /// <summary>
    /// Invoked from JavaScript when an internal link hotspot is clicked, with the
    /// target page and - when the link's destination named one - the vertical
    /// position within it, in PDF points from the page's bottom edge.
    /// </summary>
    [JSInvokable]
    public Task OnLinkNavigate(int pageNumber, double? top)
        => IsDisposing || IsDisposed ? Task.CompletedTask
            : GoToDestination(new BitPdfDestination { PageNumber = pageNumber, Top = top });

    /// <summary>
    /// Invoked from JavaScript when the viewport size changes.
    /// </summary>
    [JSInvokable]
    public async Task OnViewportResized()
    {
        // A box taken off the page resizes as well, and its report can reach a viewer that is going away.
        if (IsDisposing || IsDisposed) return;

        if (_zoomMode != BitPdfZoomMode.Custom)
        {
            // A fit re-sizes every page when the box changes (leaving fullscreen, a
            // sidebar opening, the window resizing), which moves the reader just as a
            // zoom does.
            await KeepReadingPositionAsync();
            // Measuring the box is the next round trip, which a viewer disposed during
            // this one (its circuit going down with it, say) has no business making.
            if (IsDisposed) return;
            await ApplyFitAsync();
            StateHasChanged();
        }
    }

    /// <summary>
    /// Zooms by one step: in for a negative delta of the wheel, out for any other.
    /// </summary>
    [JSInvokable]
    public Task OnWheelZoom(double deltaY)
        => IsDisposing || IsDisposed ? Task.CompletedTask : OnWheelZoomSteps(deltaY < 0 ? -1 : 1);

    /// <summary>
    /// Invoked from JavaScript on Ctrl+wheel / pinch to zoom, with the steps taken since the last call summed: negative
    /// ones zoom in, positive ones out.
    /// </summary>
    [JSInvokable]
    public async Task OnWheelZoomSteps(int steps)
    {
        if (IsDisposing || IsDisposed || steps == 0) return;

        // The point under the cursor is stashed on the JS side before this call; the
        // render pass below puts it back where it was once the pages have re-sized.
        _zoomAnchorPending = true;
        await SetZoom(Zoom * Math.Pow(1.1, -steps));
        StateHasChanged();
    }

    /// <summary>
    /// Invoked from JavaScript when the browser enters or leaves fullscreen. Leaving
    /// it - by the browser's own Escape, say - also leaves presentation mode, so the
    /// two never disagree.
    /// </summary>
    [JSInvokable]
    public async Task OnFullscreenChanged(bool isFullscreen)
    {
        if (IsDisposing) return;

        _fullscreen = isFullscreen;
        if (isFullscreen is false && _presenting)
        {
            await ExitPresentationMode();
            return;
        }
        StateHasChanged(); // the toolbar button reports the state it just entered/left
    }

    // Whether the shortcut listener's Escape does anything (see the "escape" case of OnShortcut): the script forwards
    // it from anywhere in the root without preventing its default, so the root claims it in its markup instead (see
    // Utils.claimEscape) - read off the same state OnShortcut decides on, and only while the listener is attached and
    // the viewer is enabled, so a dialog around the viewer stays open on the press that closes the properties or the
    // find box or leaves presentation mode, and closes on any other.
    private string? EscapeClaim => EnableKeyboardShortcuts && _keyboardAttached && Disabled is false
                                   && (_showProperties || _showSearch || _presenting)
                                   ? "claim"
                                   : null;

    /// <summary>
    /// Invoked from JavaScript for a keyboard shortcut. The key matching (and the
    /// preventDefault that stops the browser's own Ctrl+P / Ctrl+F / Ctrl+S) lives
    /// on the JS side, which is the only place that can see the event target and
    /// so tell a shortcut apart from typing into the find or page box.
    /// </summary>
    [JSInvokable]
    public async Task OnShortcut(string command)
    {
        if (IsDisposing || Disabled) return;

        switch (command)
        {
            case "next": await NextPage(); break;
            case "prev": await PrevPage(); break;
            case "first": await FirstPage(); break;
            case "last": await LastPage(); break;
            case "zoomIn": await ZoomIn(); break;
            case "zoomOut": await ZoomOut(); break;
            case "actualSize": await SetZoomMode(BitPdfZoomMode.ActualSize); break;
            case "rotateCw": await RotateClockwise(); break;
            case "rotateCcw": await RotateCounterClockwise(); break;
            case "find":
                if (HasToolbarItem(BitPdfToolbarItems.Search) is false) return;
                _showSearch = true;
                _focusSearchPending = true;
                break;
            case "findNext": await FindNext(); break;
            case "findPrev": await FindPrevious(); break;
            // Like find, the shortcuts that hand the document out stand in for a toolbar
            // control, so a host that left the control out has left the shortcut out too.
            case "print":
                if (HasToolbarItem(BitPdfToolbarItems.Print) is false) return;
                await Print();
                break;
            case "download":
                if (HasToolbarItem(BitPdfToolbarItems.Download) is false) return;
                await Download();
                break;
            case "sidebar":
                await ShowSidebar(Sidebar == BitPdfSidebar.None ? BitPdfSidebar.Thumbnails : BitPdfSidebar.None);
                break;
            case "fullscreen": await ToggleFullscreen(); break;
            case "presentation": await TogglePresentationMode(); break;
            case "escape":
                // One Escape closes whatever overlay is open, innermost first.
                if (_showProperties)
                {
                    _showProperties = false;
                }
                else if (_showSearch)
                {
                    await CloseSearch();
                }
                else if (_presenting)
                {
                    await ExitPresentationMode();
                }
                break;
            default: return;
        }

        if (IsDisposed is false)
        {
            StateHasChanged();
        }
    }



    protected override string RootElementClass => "bit-pdv";

    // One shared instance backs every viewer that does not localize, so the
    // default strings are not re-allocated per component.
    private static readonly BitPdfViewerStrings _defaultStrings = new();

    /// <summary>The strings in effect: the host's, or the shared English defaults.</summary>
    private BitPdfViewerStrings ActiveStrings => Strings ?? _defaultStrings;

    /// <summary>Puts the focused page into the polite live region. The page box is an
    /// <c>&lt;input&gt;</c>, and moving its value announces nothing, so scrolling or
    /// paging would otherwise be silent to a screen reader.</summary>
    private void AnnouncePage()
    {
        if (_pages.Count == 0)
        {
            _announcement = string.Empty;
            return;
        }
        _announcement = string.Format(ActiveStrings.PageAnnouncementFormat, CurrentPage, _pages.Count);
    }

    /// <summary>Puts a message into the polite live region. The region speaks only when its
    /// text changes, so the same message twice in a row (a second print, a second abort)
    /// toggles a trailing no-break space on to differ from the first.</summary>
    private void Announce(string message)
    {
        _announcement = message == _announcement ? message + "\u00A0" : message;
    }

    /// <summary>Whether this page's build threw, so its slot will stay empty.</summary>
    private bool HasPageFailed(int index) => _failedPages.Contains(index);

    /// <summary>Whether this thumbnail's build threw.</summary>
    private bool HasThumbFailed(int index) => _failedThumbs.Contains(index);

    /// <summary>Whether printing is offered: always, unless the document forbids it
    /// and <see cref="RespectPermissions"/> asks for that to be honoured.</summary>
    private bool CanPrint => RespectPermissions is false || Permissions.CanPrint;

    /// <summary>Whether the document may be saved, under the same rule. A pdf's
    /// "copy" permission covers extracting its content, which downloading it is.</summary>
    private bool CanDownload => RespectPermissions is false || Permissions.CanCopy;

    /// <summary>Whether the reader may select the text of the document.</summary>
    private bool CanCopy => RespectPermissions is false || Permissions.CanCopy;

    /// <summary>Whether the toolbar shows the given group of controls.</summary>
    private bool HasToolbarItem(BitPdfToolbarItems item) => (ToolbarItems & item) == item;

    /// <summary>The literal "true"/"false" an ARIA state attribute needs. A bool bound
    /// straight to an attribute is rendered as an HTML BOOLEAN attribute instead -
    /// present-but-empty when true, absent when false - which assistive technology
    /// reads as neither state.</summary>
    private static string AriaBool(bool value) => value ? "true" : "false";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(_presenting, "bit-pdv-presenting");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        // Through the public variables rather than the properties themselves, so the stylesheet's own rules - the
        // fullscreen one above all - still outrank a size the host gave.
        if (Height.HasValue())
        {
            parts.Add($"--bit-PdfViewer-height:{Height}");
        }

        if (Width.HasValue())
        {
            parts.Add($"--bit-PdfViewer-width:{Width}");
        }
    }

    protected override void OnInitialized()
    {
        // The initial layout is seeded below, and the parameters a BitParams fills in are already in place for it.
        CascadingParameters?.UpdateParameters(this);

        _zoomMode = InitialZoomMode;
        _scrollMode = ScrollMode;
        _spreadMode = SpreadMode;
        _cursorTool = CursorTool;
        _showThumbnails = DefaultSidebar == BitPdfSidebar.Thumbnails;
        _showOutline = DefaultSidebar == BitPdfSidebar.Bookmarks;
        _showAttachments = DefaultSidebar == BitPdfSidebar.Attachments;
        _showLayers = DefaultSidebar == BitPdfSidebar.Layers;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        // Before anything below reads the parameters it may fill in. A BitParams that has gone away takes what it
        // had cascaded with it, which the base class has already put back by now.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();
    }

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        // The shortcut listener is attached on the root element, so a flip of the
        // parameter has to (de)register it rather than just gate the handler.
        if (EnableKeyboardShortcuts != _keyboardAttached)
        {
            _keyboardPending = true;
        }

        if (AllowDropFile != _dropZoneAttached)
        {
            _dropZonePending = true;
        }

        // The layout parameters seed state the toolbar can move afterwards, so only a
        // change of the PARAMETER (not of the state) is adopted - otherwise every
        // re-render of the host would snap the user's choice back to the default.
        if (_scrollModeParam != ScrollMode)
        {
            _scrollModeParam = ScrollMode;
            await SetScrollMode(ScrollMode);
        }

        if (_spreadModeParam != SpreadMode)
        {
            _spreadModeParam = SpreadMode;
            await SetSpreadMode(SpreadMode);
        }

        if (_cursorToolParam != CursorTool)
        {
            _cursorToolParam = CursorTool;
            SetCursorTool(CursorTool);
        }

        // The PARAMETER is tracked separately from the source in effect: a document the
        // reader opened from the toolbar replaces the latter but not the former, so the
        // next host render (still carrying the old Source) does not close it again. A new source over the same in-memory
        // document is the same one (BitPdfSource.SameDocument).
        if (BitPdfSource.SameDocument(_sourceParam, Source) is false)
        {
            _sourceParam = Source;
            await OpenCoreAsync(Source);
            return;
        }

        // A host-driven change of a two-way value navigates, zooms or rotates. The
        // applied snapshots tell a host assignment apart from the viewer's own, which
        // already moved both the value and its snapshot. The zoom goes first: it keeps
        // the reading position, and a page change arriving in the same render then
        // moves on from there instead of being pulled back to it.
        if (Math.Abs(Zoom - _appliedZoom) > 0.0001)
        {
            _appliedZoom = Zoom;
            await SetZoom(Zoom);
        }
        if (CurrentPage != _appliedPage)
        {
            _appliedPage = CurrentPage;
            await GoToPage(CurrentPage);
        }
        if (Rotation != _appliedRotation)
        {
            // Not SetRotation: the parameter already holds the new angle, so it would
            // see the value it was asked to set in place and return without re-rendering.
            await ApplyRotationAsync();
        }

        // Same document but a rendering mode changed: invalidate and re-render
        // the page fragments (same mechanism as rotation) so the new mode takes
        // effect without reloading the document.
        if (_textCoalescing != TextCoalescing || _renderMode != RenderMode)
        {
            _textCoalescing = TextCoalescing;
            _renderMode = RenderMode;
            PreparePages();
            await RenderCurrentPageEagerlyAsync();
        }
    }

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitPdfViewerCanvasPage))]
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        int rangeRenderVersion = _loadVersion;
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            _dotnetObj = DotNetObjectReference.Create(this);
            try
            {
                await _js.BitPdfViewerRegisterFullscreenSpy(RootElement, _dotnetObj);
                await _js.BitPdfViewerRegisterFocusTracker(RootElement);
            }
            catch (JSDisconnectedException) { } // Circuit gone mid-render; ignore.

            // A URL the viewer could not fetch before it had ever rendered is fetched again now that it has, and
            // this time a failure is the document's own and is reported.
            if (_loadDeferred)
            {
                _loadDeferred = false;
                await OpenCoreAsync(_source);
                StateHasChanged();
            }
        }

        // Keyboard shortcuts live on the root element (so they work wherever focus
        // is inside the viewer) and are attached/detached as the parameter flips.
        if (_keyboardPending && _dotnetObj is not null)
        {
            _keyboardPending = false;
            try
            {
                if (EnableKeyboardShortcuts)
                {
                    await _js.BitPdfViewerRegisterKeyboard(RootElement, _dotnetObj);
                    _keyboardAttached = true;
                }
                else if (_keyboardAttached)
                {
                    await _js.BitPdfViewerDisposeKeyboard(RootElement);
                    _keyboardAttached = false;
                }
            }
            catch (JSDisconnectedException) { } // Circuit gone mid-render; ignore.
        }

        // The find box only exists in the DOM while it is open, so a shortcut that
        // opened it has to wait for this pass to move focus into it.
        if (_focusSearchPending && _showSearch)
        {
            _focusSearchPending = false;
            try
            {
                await _js.BitPdfViewerFocus(_searchInputRef);
            }
            catch (JSDisconnectedException) { }
        }

        if (_focusSurfacePending)
        {
            _focusSurfacePending = false;
            try
            {
                await _js.BitPdfViewerRestorePanelFocus(RootElement, _containerRef);
            }
            catch (JSDisconnectedException) { }
        }

        // Likewise the properties dialog: a modal that opens with focus still behind it
        // is one a keyboard reader cannot reach.
        if (_focusPropertiesPending && _showProperties)
        {
            _focusPropertiesPending = false;
            try
            {
                await _js.BitPdfViewerTrapFocus(_propertiesRef);
                _propertiesTrapped = true;
            }
            catch (JSDisconnectedException) { }
        }
        // A modal that closes leaving focus on <body> drops a keyboard reader out of
        // the viewer, so the control that opened it gets focus back.
        else if (_propertiesTrapped && _showProperties is false)
        {
            _propertiesTrapped = false;
            try
            {
                await _js.BitPdfViewerReleaseFocus(RootElement);
            }
            catch (JSDisconnectedException) { }
        }

        // Likewise the password box: a dialog the reader cannot type into without
        // first clicking it would be a poor way to ask.
        // Only once the dialog is on the page: a pass still running from a render before the request would otherwise
        // hand the trap an element reference that was never captured, which fails in the browser and ends the circuit.
        if (_focusPasswordPending && _passwordRequest is not null && ReferenceEquals(_passwordDialogRenderedFor, _passwordRequest))
        {
            _focusPasswordPending = false;
            try
            {
                // The dialog keeps Tab inside and starts on the password box, not on its
                // first control (Close). One call, so the trap still sees the opener as
                // the focused element and can hand focus back to it on close.
                // The document asks for its password as it loads, which the reader may not be looking at: the
                // box takes the focus only from the viewer or from nobody, never from another control of the page,
                // and when from nobody without moving the page to itself (taken from the viewer, the page may scroll to
                // it). Left on another control, the focus may never enter the dialog at all (trapFocus).
                await _js.BitPdfViewerTrapFocus(_passwordDialogRef, _passwordInputRef, unasked: true);
                _passwordTrapped = true;
            }
            catch (JSDisconnectedException) { }
        }
        else if (_passwordTrapped && _passwordRequest is null)
        {
            _passwordTrapped = false;
            try
            {
                await _js.BitPdfViewerReleaseFocus(RootElement);
            }
            catch (JSDisconnectedException) { }
        }

        // The drop zone is registered on the root, so a file can be dropped anywhere
        // on the viewer - and re-registered when the parameter flips.
        if (_dropZonePending)
        {
            _dropZonePending = false;
            try
            {
                if (AllowDropFile)
                {
                    await _js.BitPdfViewerRegisterDropZone(RootElement);
                    _dropZoneAttached = true;
                }
                else if (_dropZoneAttached)
                {
                    await _js.BitPdfViewerDisposeDropZone(RootElement);
                    _dropZoneAttached = false;
                }
            }
            catch (JSDisconnectedException) { }
        }

        // Set when this pass re-fitted the zoom: the pages are about to be re-sized
        // again, so a reading position waiting to be restored waits for that render.
        bool refitted = false;
        if (_spyPending && _dotnetObj is not null)
        {
            _spyPending = false;
            // Render passes overlap across these awaits; one that runs meanwhile must
            // not restore a kept position the fit is about to move again.
            _refitInFlight = true;
            try
            {
                await _js.BitPdfViewerRegisterScrollSpy(_containerRef, _dotnetObj);
                double zoomBefore = Zoom;
                await ApplyFitAsync();
                if (Math.Abs(Zoom - zoomBefore) > 0.0001)
                {
                    refitted = true;
                    StateHasChanged();
                }
            }
            finally
            {
                _refitInFlight = false;
            }
            if (string.IsNullOrEmpty(_searchQuery) is false)
            {
                await RunSearchAsync();
            }
        }

        // Attach the sidebar's own lazy-render spy once its element exists in the
        // DOM (it is only present while the thumbnail panel is open). The spy
        // fills the visible thumbnails on its own scroll, independent of the main
        // surface. Registration is idempotent, so re-running it after a reload or
        // rotation simply re-fills the freshly reset slots.
        if (_thumbSpyPending && _showThumbnails && _dotnetObj is not null)
        {
            _thumbSpyPending = false;
            try
            {
                await _js.BitPdfViewerRegisterThumbSpy(_thumbsRef, _dotnetObj);
                await _js.BitPdfViewerScrollThumbIntoView(_thumbsRef, CurrentPage);
            }
            catch (JSDisconnectedException) { } // Circuit gone mid-render; ignore.
        }

        // An entry the page box could not act on is written back over, so the box shows
        // the page that is actually in front of the reader.
        if (_pageBoxResetPending)
        {
            _pageBoxResetPending = false;
            try
            {
                await _js.BitPdfViewerSetValue(_pageInputRef,
                    CurrentPageLabel ?? CurrentPage.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            catch (JSDisconnectedException) { }
        }

        // A query set from code reaches a find box that is showing what the reader typed:
        // the rendered value may not have changed, so Blazor would leave the box alone.
        if (_searchBoxSyncPending && _showSearch)
        {
            _searchBoxSyncPending = false;
            try
            {
                await _js.BitPdfViewerSetValue(_searchInputRef, _searchQuery);
            }
            catch (JSDisconnectedException) { }
        }

        // A wheel or pinch zoom asked for the point under the cursor to stay put; the
        // pages have their new size now, so the stashed anchor can be restored.
        if (_zoomAnchorPending && refitted is false && _refitInFlight is false)
        {
            _zoomAnchorPending = false;
            try
            {
                await _js.BitPdfViewerRestoreZoomAnchor(_containerRef);
            }
            catch (JSDisconnectedException) { }
        }

        // After any render that produced new page content, correct each text run's
        // width to its PDF advance (fixes spacing when a substitute font is used).
        if (_correctWidthsPending)
        {
            _correctWidthsPending = false;
            try
            {
                await _js.BitPdfViewerCorrectTextWidths(_containerRef);
            }
            catch (JSDisconnectedException) { } // Circuit gone mid-render; ignore.
        }

        // Pages rendered since the last pass carry unhighlighted text; repaint the
        // query's highlights over them without moving the viewport.
        if (_highlightPending)
        {
            _highlightPending = false;
            if (_searchTotal > 0)
            {
                await ApplyHighlightsAsync(scrollToCurrent: false);
            }
        }

        // Canvas mode: replay the display lists of freshly (re)created page
        // canvases at the current zoom. Fragments re-render on demand, so this
        // runs after any render that added pages.
        if (_canvasDirty.Count > 0)
        {
            // Snapshot the generation this pass flushes before clearing the dirty set,
            // so _canvasPaintedGen only advances once *this* paint's interop completes.
            int paintGen = _canvasDirtyGen;
            var payload = _canvasDirty
                .Where(i => _canvasOps.ContainsKey(i) && i < _pageWidths.Count)
                .Select(i => new BitPdfViewerCanvasPage { Page = i + 1, W = _pageWidths[i], H = _pageHeights[i], Ops = _canvasOps[i] })
                .ToArray();
            _canvasDirty.Clear();
            if (payload.Length > 0)
            {
                // Only the first paint says what zoom the canvases are at. A later one at another zoom - the
                // fit-width zoom of a viewer that has just opened, applied after its first page was painted at 100%
                // - leaves the canvases painted before it at theirs, and the re-zoom below brings them along.
                _paintedZoom ??= Zoom;
                try
                {
                    await _js.BitPdfViewerPaintCanvasPages(_containerRef, payload, Zoom);
                }
                catch (JSDisconnectedException) { } // Circuit gone mid-render; ignore.
            }
            // Painted through paintGen (guard against out-of-order completion of an
            // overlapping pass that snapshotted a later generation).
            if (paintGen > _canvasPaintedGen) _canvasPaintedGen = paintGen;
        }

        // Canvas mode: when the zoom changed, re-rasterize the already-painted
        // canvases at the new scale. The CSS-scaled bitmap is visible immediately;
        // the sharp replay swaps in when zooming settles (debounced on the JS side).
        // Uses the ops cached on each canvas element, so no display lists cross
        // the interop boundary again.
        if (RenderMode == BitPdfRenderMode.Canvas
            && _paintedZoom is { } paintedZoom && Math.Abs(Zoom - paintedZoom) > 0.001 && _pages.Count > 0)
        {
            _paintedZoom = Zoom;
            try
            {
                await _js.BitPdfViewerRezoomCanvases(_containerRef, Zoom);
            }
            catch (JSDisconnectedException) { } // Circuit gone mid-render; ignore.
        }

        // Release a print parked on the barrier only once the generation it needs has
        // actually been painted (above). An empty pass never advances _canvasPaintedGen,
        // so it leaves the signal pending for the real paint to complete.
        if (_canvasPaintSignal is { } paintSignal && _canvasPaintedGen >= _canvasPaintSignalGen)
        {
            _canvasPaintSignal = null;
            paintSignal.TrySetResult();
        }
        if (rangeRenderVersion == _loadVersion && _rangeEssentialsPending && _rangePublished && !_loading
            && (RenderMode != BitPdfRenderMode.Canvas || _canvasPaintedGen >= _canvasDirtyGen))
        {
            _rangeEssentialsPending = false;
            _rangeBackgroundTask = LoadRangeBackgroundAsync();
        }

    }



    // Parse off the UI thread on Blazor Server so a large document doesn't freeze
    // the circuit; on single-threaded WASM this runs inline (Task.Run offers no
    // parallelism there, and the surrounding Task.Delay already lets the bar paint).
    // BackgroundRendering opts WASM into Task.Run too, for the multi-threaded runtime.
    private Task<BitPdfDocument> ParseAsync(byte[] bytes, string? password)
        => OperatingSystem.IsBrowser() && BackgroundRendering is false
            ? Task.FromResult(BitPdfDocument.Load(bytes, password))
            : Task.Run(() => BitPdfDocument.Load(bytes, password));

    /// <summary>
    /// Fetches a URL source, reporting progress as the bytes arrive when the server
    /// declares a length. Returns <c>null</c> when a newer load superseded this one
    /// mid-transfer, so the caller drops it rather than parsing a document nobody
    /// asked for any more.
    /// </summary>
    private async Task<byte[]?> FetchAsync(HttpClient http, BitPdfSource source, int version,
        HttpResponseMessage? initialResponse = null, long? maxSize = null, CancellationToken cancellationToken = default)
    {
        if (maxSize == 0)
        {
            initialResponse?.Dispose();
            throw new BitPdfByteSourceIOException("Buffered PDF fallback is disabled by MaxFallbackSize.");
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, source.Url);
        if (source.Headers is { Count: > 0 } headers)
        {
            // A source that carries headers (an Authorization one, typically) needs a
            // request of its own; GetByteArrayAsync cannot carry them.
            foreach (var header in headers)
            {
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        // ResponseHeadersRead lets the body be read in chunks, which is what makes a
        // progress report possible at all; without it the whole file arrives at once.
        using var response = initialResponse ?? await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        long? length = response.Content.Headers.ContentLength;
        if (maxSize is long limit && length > limit)
            throw new BitPdfByteSourceIOException("The buffered PDF fallback exceeds MaxFallbackSize.");
        bool reportProgress = length is > 0;
        if (!reportProgress && maxSize is null)
        {
            // Nothing to report against (a chunked response declares no length), so
            // take the simple path.
            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        // 64 KB is small enough that progress moves visibly on a slow link and large
        // enough that the reports don't become the cost of the download.
        const int chunk = 64 * 1024;
        const int initialCap = 1024 * 1024;

        // The declared length is what the progress fraction is reported against, but
        // NOT what is allocated: a server (or a proxy) is free to declare a gigabyte
        // it never sends, and taking that at its word would allocate it all before the
        // first byte arrives - fatal on WebAssembly. Grow with the bytes instead.
        long declared = Math.Min(length is > 0 ? length.Value : int.MaxValue, int.MaxValue);
        var buffer = new byte[(int)Math.Min(Math.Min(declared, initialCap), maxSize ?? long.MaxValue)];
        int read = 0;
        long lastPaint = 0;
        while (true)
        {
            if (maxSize is long cap && read == cap)
            {
                var extra = new byte[1];
                if (await body.ReadAsync(extra, cancellationToken) != 0)
                    throw new BitPdfByteSourceIOException("The buffered PDF fallback exceeds MaxFallbackSize.");
                break;
            }
            if (read == buffer.Length)
            {
                // Doubling, but never past the declared length while the body is still short
                // of it: an honest server's body then fills a buffer of exactly its size, with
                // no trimming copy at the end, and the last step stops at the declared size
                // rather than overshooting to twice the buffer. Only a body that runs past
                // what it declared doubles beyond it.
                long target = (long)buffer.Length * 2;
                if (read < declared)
                {
                    target = Math.Min(target, declared);
                }
                int grown = (int)Math.Min(Math.Min(Math.Max(target, chunk), Array.MaxLength), maxSize ?? long.MaxValue);
                if (grown <= buffer.Length) break; // a PDF that no array can hold

                Array.Resize(ref buffer, grown);
            }

            int got = await body.ReadAsync(buffer.AsMemory(read, Math.Min(chunk, buffer.Length - read)), cancellationToken);
            if (got <= 0) break; // the body ended; take what came

            read += got;
            if (IsDisposed || version != _loadVersion) return null;
            // A body longer than it declared must not report past 100%.
            if (!reportProgress) continue;
            double fraction = Math.Min(1d, read / (double)declared);
            // The bar moves a whole percent at a time, at most every 100 ms: a render per
            // chunk would cost more than the chunk did on a fast link, and on Blazor Server
            // each render is a diff of the whole viewer sent over the circuit.
            long now = Environment.TickCount64;
            if (_progress is not double shown
                || (now - lastPaint >= 100 && (int)(fraction * 100) != (int)(shown * 100)))
            {
                _progress = fraction;
                lastPaint = now;
                StateHasChanged();
            }
            if (OnProgress.HasDelegate)
            {
                await OnProgress.InvokeAsync(fraction);
            }
            if (IsDisposed || version != _loadVersion) return null;
        }
        return read == buffer.Length ? buffer : buffer[..read];
    }

    private async Task LoadAsync()
    {
        int version = ++_loadVersion; // supersedes any load still in flight
        var source = _source;
        _streamLoadCancellation?.Cancel();

        // Release a load parked on the password dialog: its answer belongs to a
        // document that is no longer the Source. It resumes only to see the bumped
        // version and bail, and the dialog leaves the DOM instead of asking for a
        // password nobody is waiting for.
        CompletePasswordRequest(null);

        // A new document is on its way: the viewer is busy from here on, not only once the gate
        // below is ours. A background page build holding the gate would otherwise leave the old
        // document's pages on show as a finished load until it lets go.
        if (source is not null)
        {
            _loading = true;
        }

        // Reset the shared state under the render gate so an in-flight background
        // build (which reads _document and lazily (re)creates _fontStore) cannot
        // repopulate these fields after we clear them.
        await _renderGate.WaitAsync();
        try
        {
            // A newer load superseded this one while we waited for the gate; let it
            // own the reset so we don't clobber its freshly parsed state.
            if (version != _loadVersion) return;

            _pages.Clear();
            _thumbs.Clear();       // sidebar fragments belong to the old document
            _canvasOps.Clear();    // canvas display lists (with their base64 images) too
            _canvasDirty.Clear();
            _paintedZoom = null;
            _failedPages.Clear();  // failures belonged to the old document
            _failedThumbs.Clear();
            _renderQueue.Clear(); // pending lazy renders belong to the old document
            _renderQueued.Clear();
            _thumbQueue.Clear();
            _thumbQueued.Clear();
            _pageWidths.Clear();
            _pageHeights.Clear();
            var previousDocument = _document;
            var previousStream = _streamSource;
            var previousCancellation = _streamLoadCancellation;
            _document = null;
            _streamSource = null;
            _streamPreparation = null;
            _streamLoadCancellation = null;
            previousDocument?.ReleaseByteWindows();
            await RetireRangeSourceAsync();
            if (previousStream is not null)
            {
                await previousStream.DisposeAsync();
            }
            previousCancellation?.Dispose();
            _bytes = null;    // the old document's bytes; Download must not offer them for the new one
            _fontStore = null; // fresh embedded-font store per document
            _fontFaceStyle = string.Empty; // its @font-face snapshot belongs to the old document
            _hasPageLabels = null; // the labels belonged to the old document
            _pageText = null;  // invalidate the search text index
            _pageSearch = null; // and its canonical search companion
            _searchTotal = 0;
            _searchIndex = -1;
            _outline = [];
            _attachments = []; // the old document's embedded files
            _layers = [];      // and its layers
            _hiddenLayers = null;
            _hiddenLayersView = null;
            _collapsedOutline.Clear(); // fold state belongs to the old document's bookmarks
            _focusedOutline = null;    // and so does the tree's tab stop
            _announcement = string.Empty;
            _documentTitle = null;     // the title named the old document
            _errorMessage = null;      // a failure belonged to the old load
            _progress = null;
            _showProperties = false;   // the dialog described the old document
            // A superseded load's finally won't clear the progress bar (it no longer
            // owns _loadVersion); reset it here so e.g. Source = null while a load is
            // in flight doesn't leave the bar up forever.
            _loading = false;
            _loadDeferred = false; // a retry owed to the old source is not owed to this one
        }
        finally
        {
            _renderGate.Release();
        }

        if (IsDisposed || version != _loadVersion) return;
        if (source is null)
        {
            _status = ActiveStrings.NoDocument;
            return;
        }

        // Show the progress bar and let it paint before the synchronous parse
        // work begins. The bar animates on the compositor so it keeps moving
        // even while the WASM thread is busy parsing. Task.Delay guarantees the
        // browser gets an event-loop turn to paint (Task.Yield does not on WASM).
        _loading = true;
        StateHasChanged();
        await Task.Delay(1);

        // A newer Source arrived while we yielded: abandon this stale load.
        if (version != _loadVersion) return;

        if (source.StreamFactory is not null)
        {
            await LoadStreamDocumentAsync(source, version);
            return;
        }

        // Resolve the bytes: an in-memory buffer, or a URL fetched via HttpClient.
        string? loadPassword = source.Password;
        byte[]? bytes = source.Bytes;
        if (bytes is null && source.Url is not null)
        {
            if (_services.GetService(typeof(HttpClient)) is not HttpClient http)
            {
                // A server prerendering a page commonly registers no HttpClient even when the browser does; the
                // loading state stays up for the first render to retry (see _loadDeferred).
                if (IsRendered is false)
                {
                    _loadDeferred = true;
                    return;
                }
                _status = ActiveStrings.HttpClientRequired;
                _errorMessage = _status;
                _loading = false;
                await OnError.InvokeAsync(_status);
                return;
            }
            try
            {
                if (source.RangeLoading is not null)
                {
                    var loaded = await TryLoadRangeDocumentAsync(http, source, version);
                    if (loaded.Handled) return;
                    bytes = loaded.Bytes;
                    loadPassword = loaded.Password; // reuse a password accepted before a load-time fallback
                }
                else bytes = await FetchAsync(http, source, version);
                if (bytes is null) return; // superseded while fetching
                _progress = null; // the parse that follows has no measure of its own
            }
            catch (Exception ex)
            {
                // A newer Source superseded this load while the fetch was in flight;
                // its failure is not the current document's, so don't publish a stale
                // error or hide the newer load's progress bar (mirrors the parse catch).
                if (version != _loadVersion) return;
                // Before the first render this is most likely the server failing on a URL the browser can fetch (a
                // relative one, against an HttpClient with no BaseAddress); the first render retries it, and only a
                // failure there is reported (see _loadDeferred).
                if (IsRendered is false)
                {
                    _loadDeferred = true;
                    _progress = null;
                    return;
                }
                _status = string.Format(ActiveStrings.FetchFailedFormat, ex.Message);
                _errorMessage = _status;
                _loading = false;
                _progress = null;
                await OnError.InvokeAsync(_status);
                return;
            }
            if (version != _loadVersion) return;
        }
        if (bytes is null)
        {
            _status = ActiveStrings.NoDocument;
            _loading = false;
            return;
        }

        try
        {
            BitPdfDocument document;
            string? password = loadPassword;
            // Retry as long as a password keeps arriving: a reader who mistypes gets
            // another try instead of one shot and an error. Cancelling (an empty
            // answer, or no prompt at all) rethrows into the outer catch, which is
            // what surfaces the failure through OnError.
            while (true)
            {
                try
                {
                    document = await ParseAsync(bytes, password);
                    break;
                }
                catch (BitPdfPasswordException ex)
                {
                    // The parse awaited (Task.Run / gate) long enough for a newer
                    // Source or a disposal; don't prompt on a load already superseded.
                    if (IsDisposed || version != _loadVersion) return;

                    // Before the first render (a prerender above all) nobody can answer the built-in dialog, and
                    // awaiting it would hold the server's response open for good. The loading state stays up for
                    // the first render, which opens the document again and asks then (see _loadDeferred).
                    if (OnPasswordRequested is null && ShowPasswordPrompt && IsRendered is false)
                    {
                        _loadDeferred = true;
                        return;
                    }

                    string? entered = OnPasswordRequested is not null
                        ? await OnPasswordRequested()
                        : ShowPasswordPrompt ? await PromptForPasswordAsync(ex.WasProvided) : null;
                    if (string.IsNullOrEmpty(entered))
                    {
                        throw;
                    }
                    // The prompt awaits a human (or user code) and may have outlived
                    // this load; don't parse - or later publish - a superseded document.
                    if (IsDisposed || version != _loadVersion) return;
                    password = entered;
                    _loading = true; // the prompt cleared the bar; the retry parse is work again
                    StateHasChanged();
                }
            }
            // A password prompt (or the parse itself) may have awaited long enough
            // for a newer Source; don't clobber the newer load's document.
            if (version != _loadVersion) return;
            // Read once, here, while nothing else holds the document: the toolbar and the
            // surface's accessible name ask for it on every render, and with background
            // rendering a page build may be fetching from the same xref at that moment.
            _documentTitle = ReadTitle(document);
            _document = document;
            // Keep the bytes this document was parsed from: Download and the
            // properties dialog then work for URL sources without re-fetching.
            _bytes = bytes;

            PreparePages();
            await RenderCurrentPageEagerlyAsync();

            // A newer Source may have superseded this load while the eager render
            // awaited (or the component was disposed); stop before touching _document
            // or publishing stale outline/status/callbacks.
            if (IsDisposed || version != _loadVersion) return;

            try
            {
                _outline = _document.Outline;
            }
            catch
            {
                _outline = [];
            }
            try
            {
                // Attachments are read up front (like the outline) so the toolbar can
                // enable its toggle without the reader having to open the panel first.
                _attachments = _document.Attachments;
            }
            catch
            {
                _attachments = [];
            }
            try
            {
                _layers = _document.Layers;
                // Seed the reader's set from the document's own default configuration.
                // A document with no layers leaves it null, so the renderer keeps
                // consulting the default rather than an empty override.
                _hiddenLayers = _layers.Count > 0
                    ? [.. _layers.Where(l => l.VisibleByDefault is false).Select(l => l.Id)]
                    : null;
                _hiddenLayersView = _hiddenLayers is null ? null : new HashSet<string>(_hiddenLayers);
            }
            catch
            {
                _layers = [];
                _hiddenLayers = null;
                _hiddenLayersView = null;
            }
            _status = string.Format(ActiveStrings.PageCountFormat, _document.PageCount);
            _spyPending = true;
            if (_document.Warnings.Count > 0 && OnWarnings.HasDelegate)
            {
                await OnWarnings.InvokeAsync(_document.Warnings);
                // The warnings callback is user code: it may have awaited long
                // enough for a newer Source (or even set one) or a disposal -
                // don't announce a superseded document as loaded.
                if (IsDisposed || version != _loadVersion) return;
            }
            // OnDocumentLoaded is raised by OpenCoreAsync once the load is over in every respect.
            _loadedVersion = version;
        }
        catch (Exception ex)
        {
            // A superseded load's failure is not this document's failure: don't
            // publish a stale error over the newer load's state.
            if (version != _loadVersion) return;
            _status = string.Format(ActiveStrings.ErrorFormat, ex.Message);
            _errorMessage = ex.Message;
            await OnError.InvokeAsync(ex.Message);
        }
        finally
        {
            // Only the load that still owns _loadVersion may clear the progress
            // bar; a superseded load finishing late must not hide the newer one's.
            // A load deferred to the first render keeps it up until that render retries.
            if (version == _loadVersion && _loadDeferred is false)
            {
                _loading = false;
                _progress = null;
            }
        }
    }

    /// <summary>
    /// Measures every page (cheap) and creates an empty render slot for each so
    /// the document surface, scrollbar and page count are correct immediately.
    /// Only the current page is rendered eagerly (by the caller); the rest are
    /// rendered later on demand by the lazy-render pump as they approach the viewport.
    /// </summary>
    private void PreparePages()
    {
        // Invalidate any in-flight background render committing into the old slots.
        _renderEpoch++;
        _pages.Clear();
        _thumbs.Clear();
        _renderQueue.Clear();
        _renderQueued.Clear();
        _thumbQueue.Clear();
        _thumbQueued.Clear();
        _pageWidths.Clear();
        _pageHeights.Clear();
        _canvasOps.Clear();
        _canvasDirty.Clear();
        _paintedZoom = null;
        _failedPages.Clear(); // a fresh set of slots deserves a fresh attempt at each
        _failedThumbs.Clear();
        _fitPageIndex = -1;   // the page the current fit was measured against is gone
        _hasPageLabels = null; // the page count changed under the label scan
        if (_document is null) return;
        if (_rangeSource is not null) { PrepareRangeSlots(); return; }

        bool swap = Rotation % 180 == 90;
        foreach (var page in _document.Pages)
        {
            _pages.Add(null);
            _thumbs.Add(null);
            _pageWidths.Add(swap ? page.Height : page.Width);
            _pageHeights.Add(swap ? page.Width : page.Height);
        }

        // The current page is rendered eagerly by the caller (RenderCurrentPageEagerlyAsync)
        // so something is visible instantly; neighbors follow through the lazy-render
        // pump, which yields to the browser between pages.

        // If the sidebar is open, its slots were just reset; let its spy re-fill
        // the visible thumbnails on the next render.
        if (_showThumbnails)
        {
            _thumbSpyPending = true;
        }
    }

    /// <summary>The document-wide embedded-font <c>@font-face</c> stylesheet,
    /// rendered in a persistent element so it survives page eviction. Reads a
    /// UI-thread snapshot, never the font store's live builder (which a background
    /// render may be mutating).</summary>
    private MarkupString FontFaceStyleMarkup => new(_fontFaceStyle);

    /// <summary>The result of the heavy, offloadable part of rendering a page.</summary>
    private readonly record struct BitPdfPageBuild(string Html, string? Ops);

    /// <summary>
    /// The heavy, offloadable half of rendering a page: runs the C# renderer and
    /// returns its HTML plus any canvas display list. May run on a worker thread
    /// (see <see cref="BackgroundRendering"/>); it touches the shared document and
    /// font store, so it is only ever called while holding <see cref="_renderGate"/>.
    /// The document reference is captured into a local so a concurrent reload (which
    /// nulls the field) cannot fault an in-flight build: if the field is already null
    /// when captured, it bails with a discardable result that <see cref="RenderPageAsync"/>'s
    /// version/epoch guard drops; if it is nulled after capture, the local keeps the
    /// old document alive and the result is likewise discarded. The render settings are
    /// passed in as a UI-thread snapshot so a background build reads a consistent set
    /// even if the component's state changes while it runs.
    /// </summary>
    private BitPdfPageBuild BuildPage(int index, int rotation, BitPdfTextCoalescing textCoalescing, BitPdfRenderMode renderMode, bool thumbnail = false, BitPdfFontStore? fontStore = null)
    {
        var doc = _document;
        if (doc is null || index < 0 || index >= doc.Pages.Count)
        {
            // A reload nulled _document before this (possibly background) build ran;
            // return an empty, discardable result - the caller's guard drops it.
            return new BitPdfPageBuild(string.Empty, null);
        }
        var store = fontStore ?? (_fontStore ??= new BitPdfFontStore());
        var page = doc.Pages[index];
        var renderer = new BitPdfHtmlRenderer(page, doc.XRef, store, rotation)
        {
            DestinationResolver = dest => doc.ResolveDestinationPage(dest),
            // Links resolve to the full destination, so one pointing into the middle of
            // a long page carries that position into the markup (see OnLinkNavigate).
            DestinationInfoResolver = dest => doc.ResolveDestination(dest),
            TextCoalescing = textCoalescing,
            EmitCanvasOps = renderMode == BitPdfRenderMode.Canvas,
            // A thumbnail is one option of a listbox: a link inside it would be a tab stop nobody can see.
            EmitLinks = thumbnail is false,
            InternalLinkLabelFormat = ActiveStrings.LinkAriaLabelFormat,
            // The frozen snapshot, never the live set: a background build must not read
            // it while the UI thread is switching a layer.
            HiddenLayers = _hiddenLayersView,
        };
        return new BitPdfPageBuild(renderer.Render(), renderer.CanvasOpsJson);
    }

    /// <summary>
    /// The UI-thread half of rendering a page: records the canvas display list,
    /// refreshes the font-face snapshot and schedules the post-render width
    /// correction. Runs on the UI thread so these shared collections and the
    /// snapshot are only ever written there.
    /// </summary>
    private MarkupString CommitPage(int index, BitPdfPageBuild build)
    {
        _correctWidthsPending = true; // measure/scale text runs after this render
        // A page arriving while a query is active brings unhighlighted text with it.
        if (_searchTotal > 0)
        {
            _highlightPending = true;
        }
        // Canvas mode: hold the display list until the fragment's <canvas> exists
        // in the DOM, then OnAfterRenderAsync replays it via JS.
        if (build.Ops is { } ops)
        {
            _canvasOps[index] = ops;
            if (_canvasDirty.Contains(index) is false)
            {
                _canvasDirty.Add(index);
            }
            _canvasDirtyGen++; // new paint work; a parked print waits for this generation
        }
        _fontFaceStyle = _fontStore?.FontFaceStyle ?? string.Empty;
        return new MarkupString(build.Html);
    }

    /// <summary>
    /// Renders one page into its slot if it is still a placeholder, serialized
    /// through <see cref="_renderGate"/> and - when <see cref="BackgroundRendering"/>
    /// is set and the runtime has a spare thread - with the heavy build hopped off
    /// the UI thread. Returns <c>true</c> if it actually rendered the page. In the
    /// default foreground mode the whole method completes synchronously, so callers
    /// keep their current instant behavior.
    /// </summary>
    private async Task<bool> RenderPageAsync(int index)
    {
        if (_rangeSource is not null) return await RenderRangePageAsync(index, thumbnail: false);
        if (index < 0 || index >= _pages.Count || _pages[index] is not null || IsDisposed) return false;

        try
        {
            await _renderGate.WaitAsync();
        }
        catch (ObjectDisposedException)
        {
            return false; // disposal disposed the gate while we waited for it
        }
        string? buildError = null;
        bool rendered = false;
        int version = 0, epoch = 0;
        try
        {
            if (IsDisposed || index >= _pages.Count || _pages[index] is not null) return false; // filled/disposed while waiting
            version = _loadVersion; epoch = _renderEpoch;

            // Snapshot the render settings on the UI thread so a background build reads
            // a consistent set even if Rotation/TextCoalescing/RenderMode change while
            // it runs; a change also bumps _renderEpoch, so the result is discarded below.
            int rotation = Rotation;
            var textCoalescing = TextCoalescing;
            var renderMode = RenderMode;

            BitPdfPageBuild build;
            try
            {
                build = UseDocumentWorker
                    ? await Task.Run(() => BuildPage(index, rotation, textCoalescing, renderMode))
                    : BuildPage(index, rotation, textCoalescing, renderMode);
            }
            catch (OperationCanceledException) { return false; }
            catch (Exception ex)
            {
                // A malformed page must not fault the JS-invokable render pump (an
                // unhandled exception there tears down the Blazor Server circuit).
                // Mark it failed so the scroll-driven pump stops asking for it (which
                // would re-run the same failing build on every pass), and surface the
                // failure via OnError once the gate is released (below).
                buildError = ex.Message;
                if (version == _loadVersion && epoch == _renderEpoch)
                {
                    _failedPages.Add(index);
                }
                return false;
            }

            // A reload, rotation, mode change or disposal while the build was in
            // flight invalidated these slots: drop the now-stale fragment.
            if (IsDisposed || version != _loadVersion || epoch != _renderEpoch || index >= _pages.Count || _pages[index] is not null)
            {
                return false;
            }
            _pages[index] = CommitPage(index, build);
            rendered = true;
            return true;
        }
        finally
        {
            _renderGate.Release();
            // OnPageRendered is user code (it may load, rotate or dispose); like
            // OnError it runs only after the gate is released, and only for a render
            // that still owns the current load/epoch on a live component.
            if (rendered && !IsDisposed && version == _loadVersion && epoch == _renderEpoch)
            {
                await OnPageRendered.InvokeAsync(index + 1);
            }
            // OnError is user code; invoke it only after releasing the gate so a
            // handler that triggers a reload or render cannot deadlock on it. And
            // only for a build that still owns the current load/epoch on a live
            // component: a build that threw because a reload superseded it (which
            // can null _document mid-build) is not this document's failure.
            if (buildError is not null && !IsDisposed && version == _loadVersion && epoch == _renderEpoch)
            {
                await OnError.InvokeAsync(buildError);
            }
        }
    }

    /// <summary>
    /// Renders one thumbnail into its slot, serialized through the same gate as page
    /// renders so it never overlaps a background page build against the shared font
    /// store. A thumbnail fragment is as heavy as a full page, so an uncached build
    /// follows the same <see cref="BackgroundRendering"/> path as page renders;
    /// stale results are dropped by the same version/epoch guard before committing.
    /// Returns <c>true</c> if it rendered.
    /// </summary>
    private async Task<bool> RenderThumbAsync(int index)
    {
        if (_rangeSource is not null) return await RenderRangePageAsync(index, thumbnail: true);
        if (index < 0 || index >= _thumbs.Count || _thumbs[index] is not null || IsDisposed) return false;

        try
        {
            await _renderGate.WaitAsync();
        }
        catch (ObjectDisposedException)
        {
            return false; // disposal disposed the gate while we waited for it
        }
        string? buildError = null;
        int version = 0, epoch = 0;
        try
        {
            if (IsDisposed || index >= _thumbs.Count || _thumbs[index] is not null) return false;

            // The markup is identical to the full page (only the enclosing
            // --bit-pdv-scale differs), so reuse the main surface's immutable
            // fragment when it is already rendered. Not in canvas mode: page
            // fragments there are placeholders whose pixels JS paints into the
            // MAIN surface only - a reused fragment would show a blank thumbnail.
            if (RenderMode != BitPdfRenderMode.Canvas && index < _pages.Count && _pages[index] is { } cached)
            {
                _thumbs[index] = cached;
                return true;
            }

            version = _loadVersion; epoch = _renderEpoch;
            int rotation = Rotation;
            var textCoalescing = TextCoalescing;
            var renderMode = RenderMode;

            BitPdfPageBuild build;
            try
            {
                build = UseDocumentWorker
                    ? await Task.Run(() => BuildThumb(index, rotation, textCoalescing, renderMode))
                    : BuildThumb(index, rotation, textCoalescing, renderMode);
            }
            catch (OperationCanceledException) { return false; }
            catch (Exception ex)
            {
                // As RenderPageAsync: a malformed page must not fault the JS-invokable
                // thumbnail pump. Skip it and surface via OnError after releasing the gate.
                buildError = ex.Message;
                if (version == _loadVersion && epoch == _renderEpoch)
                {
                    _failedThumbs.Add(index);
                }
                return false;
            }

            // A reload, rotation, mode change or disposal while the build was in
            // flight invalidated these slots: drop the now-stale fragment.
            if (IsDisposed || version != _loadVersion || epoch != _renderEpoch || index >= _thumbs.Count || _thumbs[index] is not null)
            {
                return false;
            }
            // Commit through the shared path so fonts the thumbnail discovered
            // land in the @font-face snapshot.
            _thumbs[index] = CommitPage(index, build);
            return true;
        }
        finally
        {
            _renderGate.Release();
            // As RenderPageAsync: report only an active build's failure, never one
            // from a build superseded by a reload/epoch change or a torn-down component.
            if (buildError is not null && !IsDisposed && version == _loadVersion && epoch == _renderEpoch)
            {
                await OnError.InvokeAsync(buildError);
            }
        }
    }

    /// <summary>Renders the current page up front so something is visible immediately
    /// after a load, rotation or mode change instead of a placeholder. Completes
    /// synchronously in the default foreground mode; with <see cref="BackgroundRendering"/>
    /// the loading shimmer covers the brief hop to a worker thread.</summary>
    private Task RenderCurrentPageEagerlyAsync(bool throwRangeFailures = false)
    {
        if (_pages.Count == 0) return Task.CompletedTask;
        int center = Math.Clamp(CurrentPage - 1, 0, _pages.Count - 1);
        return _rangeSource is not null ? RenderRangePageAsync(center, thumbnail: false, throwRangeFailures) : RenderPageAsync(center);
    }

    // Cap how many pages stay materialized so a large document does not grow the
    // DOM (and Blazor Server circuit memory) unbounded. Evicted pages revert to
    // placeholders and are re-rendered lazily when scrolled back into view.
    private int MaxRenderedPages => MaxRenderedPageCount > 0 ? MaxRenderedPageCount : 24;

    private void EvictDistantPages()
    {
        // Print() is rendering ALL pages for the print dialog; evicting any of
        // them now would print placeholders. Print resumes eviction when done.
        if (_printing) return;

        int rendered = 0;
        foreach (var p in _pages)
        {
            if (p is not null)
            {
                rendered++;
            }
        }
        if (rendered <= MaxRenderedPages) return;

        // Keep a window centered on the current page; drop everything outside it.
        int half = MaxRenderedPages / 2;
        int keepLo = Math.Max(0, CurrentPage - 1 - half);
        int keepHi = Math.Min(_pages.Count - 1, CurrentPage - 1 + half);
        for (int i = 0; i < _pages.Count; i++)
        {
            if ((i < keepLo || i > keepHi) && _pages[i] is not null)
            {
                _pages[i] = null;
                // Evicting is not a failure: a page dropped to save memory is asked for
                // again when it comes back into view.
                _failedPages.Remove(i);
                // The display list (with its base64 images) is regenerated when
                // the page re-renders; don't hold it for evicted pages.
                _canvasOps.Remove(i);
                _canvasDirty.Remove(i);
            }
        }
    }

    /// <summary>
    /// The heavy, offloadable half of rendering a thumbnail - <see cref="BuildPage"/>'s
    /// sidebar counterpart, with the same reload-safety contract (a null-document
    /// build returns an empty, discardable result the caller's guard drops).
    /// Canvas mode renders self-contained HTML instead of the page's canvas
    /// placeholder - the JS paint targets the MAIN surface only, so a placeholder
    /// would show a blank thumbnail (Compact text keeps the tiny fragments light).
    /// </summary>
    private BitPdfPageBuild BuildThumb(int index, int rotation, BitPdfTextCoalescing textCoalescing, BitPdfRenderMode renderMode, BitPdfFontStore? fontStore = null)
    {
        if (renderMode != BitPdfRenderMode.Canvas)
        {
            return BuildPage(index, rotation, textCoalescing, renderMode, thumbnail: true, fontStore);
        }

        var doc = _document;
        if (doc is null || index < 0 || index >= doc.Pages.Count)
        {
            return new BitPdfPageBuild(string.Empty, null);
        }
        var store = fontStore ?? (_fontStore ??= new BitPdfFontStore());
        var renderer = new BitPdfHtmlRenderer(doc.Pages[index], doc.XRef, store, rotation)
        {
            TextCoalescing = BitPdfTextCoalescing.Compact,
            EmitLinks = false,
            HiddenLayers = _hiddenLayersView,
        };
        return new BitPdfPageBuild(renderer.Render(), null);
    }

    // Bound how many thumbnails stay materialized. A thumbnail fragment is as
    // heavy as a full page, so a large document scrolled end-to-end in the
    // sidebar would otherwise pin every page's markup in memory.
    private int MaxRenderedThumbs => MaxRenderedThumbnailCount > 0 ? MaxRenderedThumbnailCount : 40;

    private void EvictDistantThumbs(int visibleLo, int visibleHi)
    {
        int rendered = 0;
        foreach (var t in _thumbs)
        {
            if (t is not null)
            {
                rendered++;
            }
        }
        if (rendered <= MaxRenderedThumbs) return;

        // Keep the visible range plus an equal margin on each side, so nearby
        // thumbnails are already warm when the user keeps scrolling.
        int margin = Math.Max(0, (MaxRenderedThumbs - (visibleHi - visibleLo + 1)) / 2);
        int keepLo = Math.Max(0, visibleLo - margin);
        int keepHi = Math.Min(_thumbs.Count - 1, visibleHi + margin);
        for (int i = 0; i < _thumbs.Count; i++)
        {
            if ((i < keepLo || i > keepHi) && _thumbs[i] is not null)
            {
                _thumbs[i] = null;
            }
        }
    }

    // ----- Document properties dialog -----

    /// <summary>One row of the properties dialog: a label and the value to show,
    /// already reduced to text (an absent value becomes the "unknown" placeholder).</summary>
    private IEnumerable<(string Label, string Value)> PropertyRows()
    {
        var strings = ActiveStrings;
        BitPdfMetadata? meta = null;
        try
        {
            meta = Metadata;
        }
        catch { /* a damaged /Info dictionary must not break the dialog */ }

        yield return (strings.PropertyFileName, Text(_source?.FileName));
        yield return (strings.PropertyFileSize, _document is null ? strings.PropertyUnknown : FormatFileSize(FileSize));
        yield return (strings.PropertyTitle, Text(meta?.Title));
        yield return (strings.PropertyAuthor, Text(meta?.Author));
        yield return (strings.PropertySubject, Text(meta?.Subject));
        yield return (strings.PropertyKeywords, Text(meta?.Keywords));
        yield return (strings.PropertyCreationDate, Text(FormatDate(meta?.CreationDate)));
        yield return (strings.PropertyModificationDate, Text(FormatDate(meta?.ModificationDate)));
        yield return (strings.PropertyCreator, Text(meta?.Creator));
        yield return (strings.PropertyProducer, Text(meta?.Producer));
        yield return (strings.PropertyVersion, Text(_document?.Version));
        yield return (strings.PropertyPageCount, _pages.Count > 0
            ? _pages.Count.ToString(System.Globalization.CultureInfo.CurrentCulture)
            : strings.PropertyUnknown);
        yield return (strings.PropertyPageSize, Text(CurrentPageSize));

        string Text(string? value) => string.IsNullOrWhiteSpace(value) ? strings.PropertyUnknown : value;
    }

    private static string? FormatDate(DateTimeOffset? value)
        => value?.LocalDateTime.ToString("g", System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>The size of the current page in points and millimetres, the two
    /// units every desktop viewer shows in its properties dialog.</summary>
    private string? CurrentPageSize
    {
        get
        {
            int i = CurrentPage - 1;
            if (i < 0 || i >= _pageWidths.Count) return null;

            double w = _pageWidths[i], h = _pageHeights[i];
            const double mmPerPoint = 25.4 / 72;
            return string.Create(System.Globalization.CultureInfo.CurrentCulture,
                $"{w:0.#} × {h:0.#} pt ({w * mmPerPoint:0} × {h * mmPerPoint:0} mm)");
        }
    }

    /// <summary>A human-readable byte count (the binary units file managers use).</summary>
    private static string FormatFileSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        return unit == 0
            ? string.Create(culture, $"{bytes} {units[0]}")
            : string.Create(culture, $"{value:0.##} {units[unit]}");
    }

    /// <summary>The document-defined label for the current page (e.g. "iv", "A-1")
    /// when it differs from the plain page number; otherwise <c>null</c>.</summary>
    private string? CurrentPageLabel
    {
        get
        {
            if (_document is null) return null;
            try
            {
                var labels = PageLabels;
                int i = CurrentPage - 1;
                if (i < 0 || i >= labels.Count) return null;

                string label = labels[i];
                return label == CurrentPage.ToString(System.Globalization.CultureInfo.InvariantCulture) ? null : label;
            }
            catch
            {
                return null;
            }
        }
    }

    // Keeps the sidebar's active thumbnail in view, tolerating a torn-down circuit
    // (degrades to no auto-follow).
    private async Task ScrollActiveThumbIntoViewAsync()
    {
        try
        {
            await _js.BitPdfViewerScrollThumbIntoView(_thumbsRef, CurrentPage);
        }
        catch (JSDisconnectedException) { }
        catch (OperationCanceledException) when (IsDisposed) { } // a circuit going down cancels the calls in flight
    }

    private ElementReference _pageInputRef;
    // An entry that moved nothing leaves the box showing what was typed: the value
    // Blazor would render is the one it rendered last time, so the attribute is not
    // re-emitted. Writing it back through the DOM is what puts the box right - and,
    // unlike re-creating the element, it does not take the reader's focus away.
    private bool _pageBoxResetPending;

    // Whether the document labels any page differently from its number. Worked out
    // once per document rather than per render: the answer cannot change while a
    // document is open, and the scan is one string comparison per page.
    private bool? _hasPageLabels;

    /// <summary>Whether the document labels any page differently from its number, which
    /// is what decides the page box's type and what may be typed into it.</summary>
    private bool HasPageLabels => _hasPageLabels ??= ComputeHasPageLabels();

    private bool ComputeHasPageLabels()
    {
        if (_document is null) return false;

        try
        {
            var labels = PageLabels;
            for (int i = 0; i < labels.Count && i < _pages.Count; i++)
            {
                if (labels[i] != (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))
                {
                    return true;
                }
            }
        }
        catch { /* a damaged /PageLabels tree labels nothing */ }
        return false;
    }

    private async Task OnPageInput(ChangeEventArgs e)
    {
        int before = CurrentPage;
        string value = e.Value?.ToString() ?? string.Empty;

        // A LABEL wins over the number it looks like. A document that restarts its
        // numbering labels some page "1" while another page is the first one, and the
        // box shows labels - so what the reader types is read the way the box reads.
        if (PageOfLabel(value) is int labelled)
        {
            await GoToPage(labelled);
            RestorePageBox(before);
            return;
        }

        if (int.TryParse(value, out int n))
        {
            await GoToPage(n);
            // A number outside the document clamps, so the box may still be showing
            // something the viewer did not go to.
            RestorePageBox(before);
            return;
        }

        // Nothing usable was typed: put the box back on the page the reader is on,
        // rather than leaving it showing something that was ignored.
        RestorePageBox(before);
    }

    /// <summary>Puts the page box back in step with the page actually shown. Only needed
    /// when the entry moved nothing: the value Blazor would render is then the one it
    /// rendered last time, so the attribute is not re-emitted and the box keeps showing
    /// what was typed. Re-creating the element is what replaces it.</summary>
    private void RestorePageBox(int pageBefore)
    {
        if (CurrentPage == pageBefore)
        {
            _pageBoxResetPending = true;
        }
        StateHasChanged();
    }

    /// <summary>The 1-based page carrying <paramref name="label"/>, or <c>null</c> when
    /// the document labels no page that way.</summary>
    private int? PageOfLabel(string label)
    {
        label = label.Trim();
        if (label.Length == 0 || _document is null) return null;

        try
        {
            var labels = PageLabels;
            for (int i = 0; i < labels.Count && i < _pages.Count; i++)
            {
                if (string.Equals(labels[i], label, StringComparison.OrdinalIgnoreCase))
                {
                    return i + 1;
                }
            }
        }
        catch { /* a damaged /PageLabels tree simply labels nothing */ }
        return null;
    }

    // The zoom bounds and step, sanitized: a host can pass anything, and an
    // inverted or degenerate range would otherwise clamp every zoom to nonsense.
    private double EffectiveMinZoom => Math.Min(MinZoom > 0 ? MinZoom : 0.1, EffectiveMaxZoom);

    private double EffectiveMaxZoom => MaxZoom > 0 ? MaxZoom : 8.0;

    private double EffectiveZoomStep => ZoomStep > 1 ? ZoomStep : 1.2;

    /// <summary>Applies a clamped zoom factor and raises <see cref="OnZoomChanged"/>
    /// when it actually changed. The zoom MODE is the caller's business.</summary>
    private async Task SetZoomValueAsync(double zoom)
    {
        double clamped = Math.Clamp(zoom, EffectiveMinZoom, EffectiveMaxZoom);
        if (Math.Abs(clamped - Zoom) < 0.0001) return;

        // Snapshot first: a bound host echoes the value back during the assignment,
        // and taken as a host zoom that echo would switch a fit mode to Custom.
        double previous = _appliedZoom;
        _appliedZoom = clamped;
        if (await AssignZoom(clamped) is false)
        {
            _appliedZoom = previous;
            return;
        }
        _appliedZoom = Zoom;
        await OnZoomChanged.InvokeAsync(Zoom);
    }

    // The page index the current fit was computed for, so a document whose pages
    // differ in size can be re-fitted when the reader reaches a different one.
    private int _fitPageIndex = -1;

    private async Task ApplyFitAsync()
    {
        var mode = _zoomMode;
        if (_pages.Count == 0 || mode is BitPdfZoomMode.Custom or BitPdfZoomMode.ActualSize) return;

        BitPdfViewerViewport vp;
        try
        {
            vp = await _js.BitPdfViewerGetViewport(_containerRef);
        }
        // A viewer disposed while it measures has nothing left to fit: a circuit going down cancels the
        // measurement in flight, and refuses it once gone.
        catch (Exception ex) when (IsDisposed && ex is (JSDisconnectedException or OperationCanceledException))
        {
            return;
        }
        // The measurement is a JS round-trip: a zoom the reader picked meanwhile (or a
        // newer fit) owns the value now, and this stale fit must not overwrite it.
        if (vp.Width <= 0 || IsDisposed || _zoomMode != mode) return;

        // Fit the page in front of the reader, not the biggest page anywhere in the
        // document: one oversized plate would otherwise shrink every other page.
        int index = Math.Clamp(CurrentPage - 1, 0, Math.Max(0, _pageWidths.Count - 1));
        double pw = index < _pageWidths.Count ? _pageWidths[index] : 612;
        double ph = index < _pageHeights.Count ? _pageHeights[index] : 792;
        // A spread puts two pages across the surface, so each gets half the width.
        double across = _spreadMode == BitPdfSpreadMode.None ? 1 : 2;
        const double padding = 32; // surface padding + page margin

        double fitWidth = (vp.Width - padding) / (pw * across);
        double fitHeight = (vp.Height - padding) / ph;
        _fitPageIndex = index;
        await SetZoomValueAsync(mode switch
        {
            BitPdfZoomMode.FitPage => Math.Min(fitWidth, fitHeight),
            BitPdfZoomMode.FitHeight => fitHeight,
            // Fit the width, but stop magnifying at the cap: a narrow page on a wide
            // screen reads better at 125% than blown up to the full width.
            BitPdfZoomMode.Automatic => Math.Min(fitWidth, AutomaticZoomCap),
            _ => fitWidth,
        });
    }

    /// <summary>Re-fits when the reader moved to a page of a different size while a
    /// fit mode is active. A same-sized page needs no interop round-trip, which is
    /// what keeps ordinary scrolling free of viewport measurements.</summary>
    private async Task RefitForCurrentPageAsync()
    {
        if (_zoomMode is BitPdfZoomMode.Custom or BitPdfZoomMode.ActualSize) return;

        int index = CurrentPage - 1;
        if (index < 0 || index >= _pageWidths.Count) return;
        if (_fitPageIndex >= 0 && _fitPageIndex < _pageWidths.Count
            && Math.Abs(_pageWidths[_fitPageIndex] - _pageWidths[index]) < 0.5
            && Math.Abs(_pageHeights[_fitPageIndex] - _pageHeights[index]) < 0.5)
        {
            return;
        }

        await ApplyFitAsync();
    }

    private Task ToggleThumbnails()
        => ShowSidebar(_showThumbnails ? BitPdfSidebar.None : BitPdfSidebar.Thumbnails);

    private Task ToggleOutline()
        => ShowSidebar(_showOutline ? BitPdfSidebar.None : BitPdfSidebar.Bookmarks);

    private Task ToggleAttachments()
        => ShowSidebar(_showAttachments ? BitPdfSidebar.None : BitPdfSidebar.Attachments);

    private Task ToggleLayers()
        => ShowSidebar(_showLayers ? BitPdfSidebar.None : BitPdfSidebar.Layers);

    private async Task OnOutlineClick(BitPdfOutlineItem item)
    {
        if (item.Destination is { } destination)
        {
            await GoToDestination(destination);
        }
        else if (item.PageNumber is int pageNo)
        {
            await GoToPage(pageNo);
        }
    }

    // ----- Search -----

    private string SearchLabel => _searchTotal switch
    {
        // A query that matches nothing says so in words: "0/0" reads as a counter
        // that has not run yet, which is exactly the wrong thing to tell a reader.
        <= 0 => string.IsNullOrEmpty(_searchQuery) ? "" : ActiveStrings.PhraseNotFound,
        _ => string.Format(ActiveStrings.MatchCountFormat, _searchIndex + 1, _searchTotal),
    };

    private async Task ToggleSearch()
    {
        _showSearch = !_showSearch;
        if (_showSearch)
        {
            // The box only enters the DOM with this render, so focus waits for it -
            // a find box the reader has to click before typing is half a find box.
            _focusSearchPending = true;
            return;
        }
        SetSearchQueryFromCode("");
        await ClearSearchAsync();
    }

    /// <summary>Sets the find query on the code's account (not the reader typing it),
    /// so the box is brought in line with it: through the rendered value when that
    /// changes, and directly after the render when the box shows something else the
    /// reader typed since.</summary>
    private void SetSearchQueryFromCode(string query)
    {
        _searchQuery = query;
        _searchBoxValue = query;
        _searchBoxSyncPending = true;
    }

    /// <summary>Closes the find box; a no-op when it is already closed, so a repeated
    /// Escape can never reopen it the way a toggle would.</summary>
    private async Task CloseSearch()
    {
        if (_showSearch is false) return;

        await ToggleSearch();
    }

    // Bumped per keystroke so a search only starts once typing pauses; without it
    // every character would run a full index sweep on the UI thread.
    private int _searchInputGeneration;

    private async Task OnSearchInput(ChangeEventArgs e)
    {
        _searchQuery = e.Value?.ToString() ?? "";

        // A key alone changes nothing that is drawn, and one typed over leaves its search to the next: the viewer, every
        // page of the document with it, is drawn for the search itself.
        SkipEventRender();

        int generation = ++_searchInputGeneration;
        await Task.Delay(SearchDebounceMilliseconds);
        if (IsDisposed || generation != _searchInputGeneration)
        {
            SkipEventRender();
            return;
        }

        await RunSearchAsync();
    }

    private const int SearchDebounceMilliseconds = 250;

    /// <summary>Toggles a find option and re-runs the current query against it, so
    /// the match count and highlights update without the user retyping.</summary>
    private async Task ToggleMatchCase()
    {
        _matchCase = !_matchCase;
        await RunSearchAsync();
    }

    private async Task ToggleWholeWord()
    {
        _wholeWord = !_wholeWord;
        await RunSearchAsync();
    }

    private async Task ToggleMatchDiacritics()
    {
        _matchDiacritics = !_matchDiacritics;
        // The canonical index is keyed to the previous setting; drop it so the next
        // count folds (or stops folding) the pages it re-reads.
        _pageSearch = null;
        await RunSearchAsync();
    }

    /// <summary>Toggles whether every match is painted or only the current one. No
    /// re-count is needed - the same matches are simply decorated differently.</summary>
    private async Task ToggleHighlightAll()
    {
        _highlightAll = !_highlightAll;
        await ApplyHighlightsAsync(scrollToCurrent: false);
    }

    /// <summary>Activates a control on Enter or Space, so keyboard users can
    /// operate the thumbnail list and outline tree like buttons.</summary>
    private static bool IsActivationKey(KeyboardEventArgs e) => e.Key is "Enter" or " " or "Spacebar";

    /// <summary>Keyboard handling for the thumbnail listbox: activation plus the
    /// arrow/Home/End roving the ARIA listbox pattern expects. The active option is
    /// the only one in the tab order, so arrowing moves both selection and focus.</summary>
    private async Task OnThumbKeyDown(KeyboardEventArgs e, int pageNo)
    {
        if (IsActivationKey(e))
        {
            await GoToPage(pageNo);
            return;
        }

        int target = e.Key switch
        {
            "ArrowDown" or "ArrowRight" => pageNo + 1,
            "ArrowUp" or "ArrowLeft" => pageNo - 1,
            "Home" => 1,
            "End" => _thumbs.Count,
            _ => 0,
        };
        if (target == 0) return;
        target = Math.Clamp(target, 1, _thumbs.Count);

        // The focused element leaves the tab order when the active thumbnail moves, so
        // focus follows the selection - and goes FIRST: the navigation below renders and
        // scrolls to the page, and a focus that waited for it trails the key by that long
        // (and sends the next key to the thumbnail just left).
        try
        {
            await _js.BitPdfViewerFocusThumb(_thumbsRef, target);
            await GoToPage(target);
            // A host that owns the page may have refused the move: focus goes back to
            // the thumbnail that is actually selected.
            if (CurrentPage != target)
            {
                await _js.BitPdfViewerFocusThumb(_thumbsRef, CurrentPage);
            }
        }
        catch (JSDisconnectedException) { }
    }

    /// <summary>Keyboard handling for the bookmarks tree: activation plus the
    /// left/right keys that fold and unfold a branch, as the ARIA tree pattern
    /// expects.</summary>
    private async Task OnOutlineKeyDown(KeyboardEventArgs e, BitPdfOutlineItem item)
    {
        if (IsActivationKey(e))
        {
            _focusedOutline = item;
            await OnOutlineClick(item);
            return;
        }

        bool hasChildren = item.Children.Count > 0;
        bool collapsed = IsOutlineCollapsed(item);

        // Right unfolds a folded branch and steps into an open one; left folds an open
        // branch and steps out of a leaf - the tree pattern every desktop viewer uses.
        if (e.Key == "ArrowRight" && hasChildren)
        {
            if (collapsed)
            {
                _collapsedOutline.Remove(item);
                await FocusOutlineItem(item);
            }
            else
            {
                await FocusOutlineItem(item.Children[0]);
            }
            return;
        }
        if (e.Key == "ArrowLeft")
        {
            if (hasChildren && collapsed is false)
            {
                _collapsedOutline.Add(item);
                await FocusOutlineItem(item);
            }
            else if (ParentOf(item) is { } parent)
            {
                await FocusOutlineItem(parent);
            }
            return;
        }

        var flat = VisibleOutlineItems();
        int index = flat.FindIndex(i => ReferenceEquals(i, item));
        if (index < 0) return;

        int target = e.Key switch
        {
            "ArrowDown" => index + 1,
            "ArrowUp" => index - 1,
            "Home" => 0,
            "End" => flat.Count - 1,
            _ => -1,
        };
        if (target < 0 || target >= flat.Count) return;

        await FocusOutlineItem(flat[target]);
    }

    /// <summary>The bookmark holding <paramref name="child"/>, or <c>null</c> for a
    /// top-level one.</summary>
    private BitPdfOutlineItem? ParentOf(BitPdfOutlineItem child)
    {
        return Search(_outline, null);

        BitPdfOutlineItem? Search(IReadOnlyList<BitPdfOutlineItem> items, BitPdfOutlineItem? parent)
        {
            foreach (var item in items)
            {
                if (ReferenceEquals(item, child)) return parent;

                if (Search(item.Children, item) is { } hit) return hit;
            }
            return null;
        }
    }

    private async Task OnSearchKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            if (_searchTotal > 0)
            {
                await (e.ShiftKey ? SearchPrev() : SearchNext());
            }
        }
        // Only the plain key, the one the box claims: an Escape with a modifier is the surrounding surface's.
        else if (e.IsPlainEscape())
        {
            await CloseSearch();
            // The box held the focus and is about to leave the DOM, which would drop
            // the reader onto the body - outside the viewer and its shortcuts. The
            // surface is what the find box was searching, so focus lands there - without
            // scrolling the hosting page, which already shows it.
            try
            {
                await _js.BitPdfViewerFocus(_containerRef, preventScroll: true);
            }
            catch (JSDisconnectedException) { }
        }
        else
        {
            // Any other key is only typed: what it changes is the input's to say (OnSearchInput).
            SkipEventRender();
        }
    }

    private async Task RunSearchAsync()
    {
        if (_document is null) return;

        // Supersede any search still in flight: OnSearchInput fires per change and an
        // earlier RunSearchAsync may still be mid-await. Bump the generation so that
        // older run abandons at its next checkpoint instead of publishing stale counts.
        int generation = ++_searchGeneration;

        if (string.IsNullOrEmpty(_searchQuery))
        {
            await ClearSearchAsync();
            return;
        }

        _loading = true;
        StateHasChanged();
        await Task.Delay(1);

        // A reload or disposal during the yield may have cleared _document; bail
        // before initializing the text index or reading the page count.
        if (IsDisposed || _document is null || generation != _searchGeneration) return;
        int version = _loadVersion; // captured only after confirming the component is still valid

        // Matches are COUNTED in C# over the per-page extracted-text index, never by
        // rendering pages and asking the DOM. A 500-page document with matches on 400
        // of them therefore costs 400 string scans, not 400 page fragments in the DOM
        // (which is what an earlier "render every hit" pass cost). Rendering happens
        // one page at a time, when the reader actually walks to a match.
        _pageText ??= new string?[_document.PageCount];
        int pageCount = _document.PageCount; // captured so the loop condition never reads a nulled _document
        if (_pageSearch is null || _pageSearch.Length != pageCount)
        {
            _pageSearch = new string?[pageCount];
        }
        // The needle is canonicalized once for the whole sweep, under the same rule the
        // haystack is, so the counter and the browser-side highlighter agree.
        string needle = CanonicalizeSearchText(_searchQuery);
        var counts = new int[pageCount];
        int total = 0;
        for (int i = 0; i < pageCount; i++)
        {
            // A reload, disposal or newer query during a yield supersedes this run;
            // stop before touching shared state (mirrors the render pumps' guard).
            if (IsDisposed || version != _loadVersion || generation != _searchGeneration) return;

            if (_pageText[i] is null)
            {
                string text;
                try
                {
                    text = IsNonBuffered
                        ? await ExtractPageTextCoreAsync(i + 1, default)
                        : ExtractPageTextOrEmpty(_document, i);
                }
                catch (OperationCanceledException) when (IsDisposed || version != _loadVersion) { return; }
                catch (BitPdfByteSourceIOException ex)
                {
                    if (IsDisposed || version != _loadVersion || generation != _searchGeneration) return;
                    // A provider failure is not malformed page content. Clear the
                    // incomplete search and its busy state before notifying host code.
                    // ClearSearchAsync advances the generation and may itself yield.
                    await ClearSearchAsync();
                    if (IsDisposed || version != _loadVersion || generation + 1 != _searchGeneration) return;
                    StateHasChanged();
                    await OnError.InvokeAsync(ex.Message);
                    return;
                }
                catch (Exception ex) when (BitPdfByteSourceErrors.IsContentError(ex))
                {
                    text = string.Empty; // a page whose content cannot be read has no text to match
                }
                catch (Exception)
                {
                    // Anything else (a source that went away under the search) abandons it, busy state included,
                    // rather than escaping the find box's handler.
                    if (IsDisposed || version != _loadVersion || generation != _searchGeneration) return;
                    await ClearSearchAsync();
                    // Re-render as the source-failure branch does: Search() and the refit after a render are no
                    // event handler, so nothing else would take the progress bar and aria-busy back off.
                    if (IsDisposed || version != _loadVersion || generation + 1 != _searchGeneration) return;
                    StateHasChanged();
                    return;
                }
                if (IsDisposed || version != _loadVersion || generation != _searchGeneration) return;
                _pageText[i] = text;
            }
            counts[i] = CountMatches(SearchTextOf(i), needle, _matchCase, _wholeWord);
            total += counts[i];

            if ((i & 31) == 31)
            {
                // The first search over a large document extracts text for every page
                // synchronously; yield every 32 pages so that sweep doesn't freeze the
                // UI thread.
                await Task.Delay(1);
                if (IsDisposed || version != _loadVersion || generation != _searchGeneration) return;
            }
        }

        _loading = false;
        _matchCounts = counts;
        _searchTotal = total;
        _searchIndex = total > 0 ? 0 : -1;
        StateHasChanged();

        if (total > 0)
        {
            await GotoMatch(0);
        }
        else
        {
            await ApplyHighlightsAsync(scrollToCurrent: false);
        }
    }

    // The per-page extracted text in the canonical form searches run over, built
    // lazily beside _pageText and dropped whenever the option (or the document)
    // changes.
    private string?[]? _pageSearch;

    /// <summary>The page text the current find options search over: the extracted
    /// text canonicalized by <see cref="CanonicalizeSearchText"/>.</summary>
    private string SearchTextOf(int index)
    {
        if (_pageSearch is null) return CanonicalizeSearchText(_pageText![index] ?? string.Empty);

        return _pageSearch[index] ??= CanonicalizeSearchText(_pageText![index] ?? string.Empty);
    }

    /// <summary>
    /// The one form both sides of the search compare over. The counter reads the
    /// extracted text (a content-stream replay, which marks a line with a newline and a
    /// word gap with a space) while the highlighter reads the rendered selection
    /// layer (one run per visual line, joined by a line break, its word gaps inferred
    /// from glyph positions). Collapsing every run of whitespace to a single space -
    /// on both sides - is what stops those two heuristics from disagreeing about how
    /// many matches a page holds, and so about which occurrence is the current one.
    /// Diacritic folding, when it applies, happens first so both rules compose.
    /// </summary>
    private string CanonicalizeSearchText(string text)
        => CollapseWhitespace(_matchDiacritics ? text : FoldDiacritics(text));

    /// <summary>Replaces every run of whitespace with a single space. The browser-side
    /// highlighter applies the identical rule (and keeps a map back to the original
    /// offsets), so a hit found here addresses the same characters there.</summary>
    private static string CollapseWhitespace(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var builder = new System.Text.StringBuilder(text.Length);
        bool pendingSpace = false;
        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }
            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(c);
        }
        // A trailing run counts too: dropping it would make "end " and "end" the same
        // haystack tail on one side only.
        if (pendingSpace)
        {
            builder.Append(' ');
        }
        return builder.ToString();
    }

    /// <summary>
    /// Strips the combining marks of <paramref name="text"/> so an accented letter and
    /// its bare form compare equal - the rule the find box applies while "match
    /// diacritics" is off. Decomposing first is what turns a precomposed "é" into
    /// "e" plus a mark to drop; the browser-side highlighter folds identically (and
    /// keeps a map back to the original offsets) so both agree on what matched.
    /// </summary>
    private static string FoldDiacritics(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        string decomposed = text.Normalize(System.Text.NormalizationForm.FormD);
        var builder = new System.Text.StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)
                is not System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }
        return builder.ToString();
    }

    /// <summary>
    /// Counts the occurrences of <paramref name="needle"/> in <paramref name="text"/>
    /// under the current find options. This is the same rule the browser-side
    /// highlighter applies, so the counter and the highlights agree.
    /// </summary>
    private static int CountMatches(string text, string needle, bool matchCase, bool wholeWord)
    {
        if (string.IsNullOrEmpty(needle) || string.IsNullOrEmpty(text)) return 0;

        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        int count = 0;
        int index = 0;
        while (index <= text.Length - needle.Length)
        {
            int hit = text.IndexOf(needle, index, comparison);
            if (hit < 0) break;

            int end = hit + needle.Length;
            if (wholeWord is false || (IsWordBoundary(text, hit - 1) && IsWordBoundary(text, end)))
            {
                count++;
                index = end;
            }
            else
            {
                // A rejected whole-word hit may still overlap a later accepted one.
                index = hit + 1;
            }
        }
        return count;
    }

    /// <summary>Whether the character at <paramref name="index"/> is absent or is not
    /// a word character, which is what makes the position a word boundary.</summary>
    private static bool IsWordBoundary(string text, int index)
    {
        if (index < 0 || index >= text.Length) return true;

        char c = text[index];
        // Letters, digits, combining marks and the underscore are word characters -
        // the same class the browser-side highlighter's \p{L}\p{N}\p{M}_ matches, so
        // an accented or non-Latin word behaves like an ASCII one.
        if (char.IsLetterOrDigit(c) || c == '_') return false;

        var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
        return category is not (System.Globalization.UnicodeCategory.NonSpacingMark
            or System.Globalization.UnicodeCategory.SpacingCombiningMark
            or System.Globalization.UnicodeCategory.EnclosingMark);
    }

    private Task SearchNext() => FindNext();

    private Task SearchPrev() => FindPrevious();

    private async Task GotoMatch(int index)
    {
        if (_searchTotal <= 0 || _matchCounts is null) return;

        _searchIndex = ((index % _searchTotal) + _searchTotal) % _searchTotal;

        // Resolve the flat match index to the page holding it and its ordinal within
        // that page, then bring that one page in - the rest of the document stays
        // unrendered however many matches it holds.
        int remaining = _searchIndex;
        int page = 0;
        while (page < _matchCounts.Length && remaining >= _matchCounts[page])
        {
            remaining -= _matchCounts[page];
            page++;
        }
        if (page >= _matchCounts.Length) return;

        _matchPage = page + 1;
        _matchOrdinal = remaining;
        await GoToPage(_matchPage);
        if (IsDisposed) return;

        await ApplyHighlightsAsync(scrollToCurrent: true);
    }

    // Where the current match sits: its 1-based page and its ordinal on that page.
    private int _matchPage;
    private int _matchOrdinal;

    /// <summary>
    /// Paints the query's matches across the pages that are currently in the DOM and
    /// marks the current one. Runs again after every lazy page render, so a match
    /// scrolled into view is highlighted the moment its page materializes.
    /// </summary>
    private async Task ApplyHighlightsAsync(bool scrollToCurrent)
    {
        try
        {
            await _js.BitPdfViewerHighlight(_containerRef, _searchQuery, _matchCase, _wholeWord,
                _matchDiacritics, _highlightAll,
                _searchTotal > 0 ? _matchPage : 0, _matchOrdinal, scrollToCurrent);
        }
        catch (JSDisconnectedException) { }
    }

    private async Task ClearSearchAsync()
    {
        // Shared invalidation for every "clear" path (empty query, closing the box):
        // bump the generation so any search still in flight abandons at its next
        // checkpoint, and clear its progress bar here - the abandoning run returns
        // early via the generation guard and so never runs its own `_loading = false`.
        _searchGeneration++;
        _loading = false;
        _searchTotal = 0;
        _searchIndex = -1;
        _matchCounts = null;
        _matchPage = 0;
        _matchOrdinal = 0;
        try
        {
            await _js.BitPdfViewerClearSearch(_containerRef);
        }
        catch (JSDisconnectedException) { }
    }

    private string PageStyle(int index)
    {
        double pw = index < _pageWidths.Count ? _pageWidths[index] : 612;
        double ph = index < _pageHeights.Count ? _pageHeights[index] : 792;
        string style = string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"width:{pw * Zoom:0.#}px;height:{ph * Zoom:0.#}px;--bit-pdv-scale:{Zoom:0.####}");
        // A page's size is computed, so a host style is appended to it rather than
        // replacing it - otherwise Styles.Page would strip the page's own geometry.
        return Styles?.Page is { Length: > 0 } custom ? $"{style};{custom}" : style;
    }

    // ----- Layout -----

    /// <summary>The layout modifier the pages container carries, so the whole surface
    /// re-flows from CSS rather than from a second rendering path.</summary>
    private string PagesLayoutClass
    {
        get
        {
            string axis = _scrollMode switch
            {
                BitPdfScrollMode.Horizontal => " bit-pdv-h",
                BitPdfScrollMode.Wrapped => " bit-pdv-w",
                _ => string.Empty,
            };
            // Page mode hides everything but the current page (or spread) instead of
            // rendering a second time, so the slots, the spy and eviction are untouched.
            return _scrollMode == BitPdfScrollMode.Page ? axis + " bit-pdv-single" : axis;
        }
    }

    /// <summary>The axis the JS lazy-render pass measures along. Only a horizontal
    /// run needs the other one: pages wrap downwards in every other mode, so their
    /// document order stays monotonic in <c>top</c>.</summary>
    private string? PagesAxis => _scrollMode == BitPdfScrollMode.Horizontal ? "h" : null;

    /// <summary>The pages of the document grouped into the rows the current spread
    /// mode asks for. Each row holds one page index, or the two of a spread.</summary>
    private List<List<int>> PageRows()
    {
        var made = (_spreadMode, _pages.Count);
        if (_pageRows is null || _pageRowsOf != made)
        {
            _pageRowsOf = made;
            _pageRows = BuildPageRows();
        }

        return _pageRows;
    }

    // The rows are the same for as long as the spread mode and the number of pages are.
    private List<List<int>>? _pageRows;
    private (BitPdfSpreadMode, int) _pageRowsOf;

    private List<List<int>> BuildPageRows()
    {
        var rows = new List<List<int>>();
        if (_spreadMode == BitPdfSpreadMode.None)
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                rows.Add([i]);
            }
            return rows;
        }

        int start = 0;
        // Even pages start a spread, so the first page falls outside the pairing and
        // stands alone - which is what makes page 1 read as a cover.
        if (_spreadMode == BitPdfSpreadMode.Even && _pages.Count > 0)
        {
            rows.Add([0]);
            start = 1;
        }
        for (int i = start; i < _pages.Count; i += 2)
        {
            rows.Add(i + 1 < _pages.Count ? [i, i + 1] : [i]);
        }
        return rows;
    }

    /// <summary>Whether a row holds the current page, which is the one row Page mode
    /// leaves visible.</summary>
    private bool IsCurrentRow(List<int> row) => row.Contains(CurrentPage - 1);

    private Task OnScrollModeChanged(ChangeEventArgs e)
        => Enum.TryParse<BitPdfScrollMode>(e.Value?.ToString(), out var mode)
            ? SetScrollMode(mode)
            : Task.CompletedTask;

    private Task OnSpreadModeChanged(ChangeEventArgs e)
        => Enum.TryParse<BitPdfSpreadMode>(e.Value?.ToString(), out var mode)
            ? SetSpreadMode(mode)
            : Task.CompletedTask;

    private void ToggleCursorTool()
        => SetCursorTool(_cursorTool == BitPdfCursorTool.Pan ? BitPdfCursorTool.Select : BitPdfCursorTool.Pan);

    // The percentages every desktop viewer offers in its zoom dropdown, so a
    // reader can jump straight to a known scale instead of stepping there.
    private static readonly double[] DefaultZoomPresets = [0.5, 0.75, 1, 1.25, 1.5, 2, 3, 4];

    /// <summary>The presets inside the configured zoom bounds, in ascending order and
    /// without duplicates - a host-supplied list is otherwise free to be neither.</summary>
    private IEnumerable<double> AvailableZoomPresets
        => (ZoomPresets ?? DefaultZoomPresets)
            .Where(z => z > 0 && z >= EffectiveMinZoom && z <= EffectiveMaxZoom)
            .Distinct()
            .OrderBy(z => z);

    private static string ZoomPresetLabel(double zoom)
        => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Math.Round(zoom * 100)}%");

    /// <summary>The caption of a thumbnail: the document's own page label when it
    /// differs from the page number, so a reader sees the same "iv" the pages show.</summary>
    private string ThumbLabel(int index)
    {
        int pageNo = index + 1;
        string number = pageNo.ToString(System.Globalization.CultureInfo.InvariantCulture);
        try
        {
            var labels = _document is null ? null : PageLabels;
            if (labels is not null && index < labels.Count && string.IsNullOrEmpty(labels[index]) is false)
            {
                return labels[index];
            }
        }
        catch { /* a damaged /PageLabels tree falls back to the plain number */ }
        return number;
    }

    // Bookmarks the reader has folded shut. Keyed by the item instance, which the
    // outline builder creates once per load, so a reload starts fully expanded.
    private readonly HashSet<BitPdfOutlineItem> _collapsedOutline = new(ReferenceEqualityComparer.Instance);

    private bool IsOutlineCollapsed(BitPdfOutlineItem item) => _collapsedOutline.Contains(item);

    private void ToggleOutlineItem(BitPdfOutlineItem item)
    {
        if (_collapsedOutline.Remove(item) is false)
        {
            _collapsedOutline.Add(item);
        }
    }

    // The bookmark the tree's single tab stop sits on. An ARIA tree is one tab stop
    // whose arrow keys move focus between items, so exactly one item may be tabbable.
    private BitPdfOutlineItem? _focusedOutline;

    /// <summary>The bookmarks currently visible in the tree, in the order they are
    /// painted - the order the arrow keys walk. A folded branch's children are not in
    /// it, because focus cannot land on something that is not on screen.</summary>
    private List<BitPdfOutlineItem> VisibleOutlineItems()
    {
        var flat = new List<BitPdfOutlineItem>();
        Walk(_outline);
        return flat;

        void Walk(IReadOnlyList<BitPdfOutlineItem> items)
        {
            foreach (var item in items)
            {
                flat.Add(item);
                if (item.Children.Count > 0 && IsOutlineCollapsed(item) is false)
                {
                    Walk(item.Children);
                }
            }
        }
    }

    /// <summary>Whether this bookmark is the tree's tab stop. Before anything has been
    /// focused the first one is, so Tab always reaches the tree.</summary>
    private bool IsOutlineTabStop(BitPdfOutlineItem item)
        => _focusedOutline is null
            ? ReferenceEquals(_outline.Count > 0 ? _outline[0] : null, item)
            : ReferenceEquals(_focusedOutline, item);

    /// <summary>Moves the tree's tab stop and the DOM focus with it, which is what the
    /// arrow keys of an ARIA tree do.</summary>
    private async Task FocusOutlineItem(BitPdfOutlineItem item)
    {
        var flat = VisibleOutlineItems();
        int index = flat.FindIndex(i => ReferenceEquals(i, item));
        if (index < 0) return;

        _focusedOutline = item;
        StateHasChanged();
        try
        {
            await _js.BitPdfViewerFocusOutlineItem(RootElement, index);
        }
        catch (JSDisconnectedException) { }
    }

    /// <summary>The accessible name of a thumbnail: "Page iv", not a bare "iv" a screen reader cannot place.</summary>
    private string ThumbAriaLabel(int index) => string.Format(ActiveStrings.ThumbnailAriaLabelFormat, ThumbLabel(index));

    /// <summary>The accessible name of a page on the surface: "Page iv", by the label the document gives it.</summary>
    private string PageAriaLabel(int index) => string.Format(ActiveStrings.PageAriaLabelFormat, ThumbLabel(index));

    /// <summary>The loading bar's position as a whole percent, or null while it is indeterminate.</summary>
    private string? ProgressPercent => _progress is double p
        ? ((int)Math.Round(Math.Clamp(p, 0, 1) * 100)).ToString(System.Globalization.CultureInfo.InvariantCulture)
        : null;

    /// <summary>A determinate bar is the track filled to the fraction; an indeterminate one has no style of its own.</summary>
    private string? ProgressBarStyle => _progress is double p
        ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"transform:scaleX({Math.Clamp(p, 0, 1):0.###})")
        : null;

    /// <summary>The accessible name of the document surface: the host's, then the document's, then a generic one.</summary>
    private string SurfaceAriaLabel => AriaLabel.HasValue() ? AriaLabel! : DocumentTitle ?? ActiveStrings.DocumentAriaLabel;

    /// <summary>What the document is called: its file name, or - for a source that carries none (a buffer,
    /// a stream) - the title its own metadata declares.</summary>
    private string? DocumentTitle => SourceFileName ?? _documentTitle;

    /// <summary>The file name the source carries, or null for one that names none.</summary>
    private string? SourceFileName => _source?.FileName is { } name && string.IsNullOrWhiteSpace(name) is false ? name : null;

    /// <summary>The title a freshly parsed document's metadata declares, or null.</summary>
    private static string? ReadTitle(BitPdfDocument document)
    {
        try
        {
            return document.Metadata.Title is { } title && string.IsNullOrWhiteSpace(title) is false ? title : null;
        }
        catch (Exception ex) when (BitPdfByteSourceErrors.IsContentError(ex))
        {
            return null; // a damaged /Info dictionary names nothing
        }
    }

    private string ThumbStyle(int index)
    {
        const double target = 130.0; // thumbnail content width in px
        double pw = index < _pageWidths.Count ? _pageWidths[index] : 612;
        double ph = index < _pageHeights.Count ? _pageHeights[index] : 792;
        double scale = pw > 0 ? target / pw : 0.2;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"position:relative;width:{pw * scale:0.#}px;height:{ph * scale:0.#}px;overflow:hidden;--bit-pdv-scale:{scale:0.####}");
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // Prevent any new render work from starting: the pumps and the render methods
        // all bail on IsDisposed. base.DisposeAsync sets this too, but only at the end
        // of this method - set it up front so those guards take effect during disposal.
        IsDisposed = true;

        // Supersede any load still in flight: several LoadAsync continuations resume
        // from an await and check only `version != _loadVersion` (not IsDisposed)
        // before publishing state or invoking callbacks. Bumping the version here
        // invalidates all of them at once, so none commits against a torn-down component.
        _loadVersion++;
        _streamLoadCancellation?.Cancel();

        // Stop the lazy-render pumps: clear pending work so a pump resuming from its
        // Task.Delay yield after disposal finds nothing left to render against the
        // torn-down component.
        _renderQueue.Clear();
        _renderQueued.Clear();
        _thumbQueue.Clear();
        _thumbQueued.Clear();

        // Release a print parked on the canvas-paint barrier: OnAfterRenderAsync won't
        // run again to complete it once disposal starts. The print resumes, sees the
        // bumped version / IsDisposed, and bails.
        _canvasPaintSignal?.TrySetResult();
        _canvasPaintSignal = null;

        // Release a load parked on the password dialog: nobody will answer it now,
        // and the load resumes only to see the bumped version and bail.
        CompletePasswordRequest(null);

        // Wait for any in-flight render to release the gate before disposing it, so a
        // background build that is mid-flight can run its finally (Release) without
        // faulting on a disposed semaphore. New renders are already blocked above.
        try
        {
            await _renderGate.WaitAsync();
        }
        catch (ObjectDisposedException) { } // Already disposed; nothing to drain.

        var previousDocument = _document;
        var previousStream = _streamSource;
        // Non-buffered models expire with their source; public getters must not
        // fall back to one whose bytes are retired while JS teardown is pending.
        if (previousStream is not null || _rangeSource is not null) _document = null;
        _streamSource = null;
        _streamPreparation = null;
        previousDocument?.ReleaseByteWindows();
        await RetireRangeSourceAsync();
        if (previousStream is not null) await previousStream.DisposeAsync();
        _streamLoadCancellation?.Dispose();
        _streamLoadCancellation = null;

        // The spies and listeners still call back through the reference until they are removed, so it is
        // released only once they are (every [JSInvokable] of the viewer ignores a call arriving meanwhile).
        // A circuit already gone, or a teardown that raced an in-flight interop call, has nothing to clean up.
        await _dotnetObj.DisposeAfterAsync(async () =>
        {
            await _js.BitPdfViewerDisposeScrollSpy(_containerRef);
            await _js.BitPdfViewerDisposeThumbSpy(_thumbsRef);
            await _js.BitPdfViewerDisposeKeyboard(RootElement);
            await _js.BitPdfViewerDisposeDropZone(RootElement);
            await _js.BitPdfViewerDisposeFullscreenSpy(RootElement);
            await _js.BitPdfViewerDisposeFocusTracker(RootElement);
        });

        _renderGate.Dispose();

        await base.DisposeAsync(disposing);
    }
}
