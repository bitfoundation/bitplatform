using System.Globalization;
using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// BitVirtualize is a high-performance virtualization (windowing) component that renders only the items
/// currently visible in its scroll viewport (plus a configurable overscan buffer). It supports fixed and
/// dynamically measured item sizes, vertical and horizontal orientation, grids of lanes (fixed or responsive),
/// in-memory or lazy-loaded data, scrolling by itself or by an ancestor (or the page), placeholders, header and
/// footer content, sticky group headers, keyboard navigation, and a bottom-anchored (chat) mode with scroll
/// anchoring that prevents content from jumping as dynamic items get measured.
/// </summary>
public partial class BitVirtualize<TItem> : BitComponentBase
{
    // Browsers cap the maximum pixel size of a single element (~33.5M px in Chrome, ~17.8M in older Firefox).
    // When the virtual extent exceeds this, the spacer gets capped and the scroll position is mapped
    // proportionally between the real (capped) and the virtual (full) extent so the whole range stays reachable.
    private const double MaxCssSize = 10_000_000d;
    private const int ProviderCacheCap = 600;
    private const int MaxRenderedItems = 1000;
    private const int SizeCacheCap = 20_000;
    // How many measurement batches a dynamic ScrollToIndex keeps re-aligning its target for.
    private const int MaxScrollRealignBatches = 10;

    private int _loadedStart;
    private int _itemCount;
    private int _lanes = 1;                     // the lanes the size tree and the measurements were built for
    private double _gap;                        // the gap the size tree was built for
    private bool _initialized;
    private bool _loading;
    private bool _fetching;
    private bool _refreshPending;
    private bool _usingProvider;
    private bool _lastHorizontal;
    private Func<TItem, bool>? _lastIsStickyItem;

    private IList<TItem>? _itemList;            // materialized view of Items
    private ICollection<TItem>? _lastItems;     // the Items reference of the last recompute
    private int _lastItemsCount = -1;           // the Items count of the last recompute (detects same-instance mutations)
    private IReadOnlyList<TItem>? _loadedItems; // current provider window
    private Dictionary<int, TItem>? _providerCache; // previously loaded provider items, keyed by absolute index

    private BitVirtualizePrefixSumTree? _tree;  // dynamic mode only: one entry per track (a row, or a column when horizontal), its size plus the gap after it
    private Dictionary<object, double>? _sizeByKey; // dynamic + ItemKey (single lane): measured sizes keyed by item identity
    private readonly BitItemKeys _itemKeys = new(); // the @key of each rendered item with an ItemKey
    private Dictionary<int, double>? _laneSizes; // dynamic + Lanes: the measured size of each item, of which its track takes the largest
    private double _realTotal;                  // the rendered (capped) size of the spacer (px)
    private double _ratio = 1d;                 // virtual px per real px of scrolling (1 unless the extent exceeds MaxCssSize)
    private double _scrollOffset;               // virtual scroll offset (item-coordinate space)
    private double _realScrollOffset;           // real scroll offset of the viewport, relative to the start of the spacer (px)
    private double _viewportSize;               // viewport size (px)
    private double _crossSize;                  // size of the list across the scroll axis (px), which MinLaneSize divides into lanes
    private double _renderStartOffset;          // virtual offset of the first rendered item
    private double _blockOffset;                // real offset of the rendered block within the spacer (px)
    private int _visibleStart;
    private int _visibleEnd;   // exclusive
    private int _renderStart;
    private int _renderEnd;    // exclusive
    private int _paramsPrevRenderStart; // the rendered window before the last OnParametersSet, to load what it moved onto
    private int _paramsPrevRenderEnd;

    private CancellationTokenSource? _loadCts;

    // Infinite-scroll edge tracking.
    private int _lastEndReachedCount = -1;
    private int _lastStartReachedCount = -1;
    private object? _startReachedItem;   // the identity of the first item when OnStartReached last fired
    private bool _wasAtStart;            // within ReachedThreshold items of either edge, for OnStartReached / OnEndReached
    private bool _wasAtEnd;
    // The scroll edges last reported through OnAtStartChanged / OnAtEndChanged (null while there is no handler to report
    // to), unlike _wasAtStart / _wasAtEnd: the positions ScrollToStartAsync / ScrollToEndAsync take the viewport to.
    private bool? _reportedAtStart;
    private bool? _reportedAtEnd;
    private double _edgeHead;            // how far (real px) the start of the scroll range lies before the items (a header)
    private double _edgeTail;            // how far (real px) the end of the scroll range lies past the items (a footer)

    // Sticky (grouped) header tracking.
    private List<int>? _stickyIndices;   // sorted indices flagged by IsStickyItem
    private int _stickyActiveIndex = -1;
    private double _stickyNextOffset = -1;

    // Scroll position preservation across data changes.
    private object? _anchorKey;          // the ItemKey of the first visible item (in-memory Items only)
    private int _anchorIndex;
    private bool _pendingScrollToEnd;
    private double _pendingScrollOffset = -1;
    // A scroll the render carries to the browser, which performs it as the render lands, before painting it: the
    // browser would otherwise paint the rendered items once at the old scroll position (a visible jump) before the
    // scroll sent after the render arrives. "o:{offset}:{seq}" scrolls to an offset, "d:{delta}:{seq}" by a delta.
    private string? _renderedScroll;
    private bool _initialScrollDone;
    private bool _stickToEnd;
    private Func<Task>? _queuedScroll;   // a scroll requested before the component was ready to perform it
    // Numbers the scroll positions decided here that the browser has yet to reach. The browser sends back the
    // number of the latest one it performed, so a report sent before it got there is told apart as stale.
    private int _scrollSeq;
    // Counts the times the viewport was sent somewhere else: a scroll an app or a key asked for, or the user's scroll back
    // from the end. A scroll toward the end that has to go on to the end of a count its load answered with does so only
    // while this has not moved (see FollowsCount), so it never takes the viewport back from where it was sent since.
    private int _scrollMoves;

    // Keyboard navigation.
    private int _activeIndex = -1;
    private int _pendingFocusIndex = -1;
    // Numbers the key navigations: the latest one owns the navigation, so one that went on after an await (End following
    // the count its load answered with) stops once another has taken over.
    private int _navigationSeq;

    // Dynamic ScrollToIndex precision: re-align once the target region is measured.
    private int _pendingScrollIndex = -1;
    private int _pendingScrollBatches;
    private BitScrollAlignment _pendingScrollAlignment = BitScrollAlignment.Nearest;

    // The options last sent to the browser, to only send them again when they change.
    private bool _sentHorizontal;
    private bool _sentDynamic;
    private BitDir? _sentDir;
    private double _sentThreshold;
    private string? _sentScroller;
    private bool _syncedSpacer;

    private DotNetObjectReference<BitVirtualize<TItem>>? _dotnetObj;



    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;

    // Set once the list has reported being given both Items and ItemsProvider, so a page that keeps passing both does not
    // log it again on every render.
    private bool _bothSourcesReported;



    /// <summary>
    /// Gets or sets the cascading parameters for the virtualize component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple virtualize components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitVirtualizeParams.ParamName)]
    public BitVirtualizeParams? CascadingParameters { get; set; }



    /// <summary>
    /// Pushes the items to the end (bottom, or the right in horizontal mode) of the viewport while they are too
    /// few to fill it, the way a chat conversation starts at the bottom. Pairs naturally with Reversed.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool AlignToEnd { get; set; }

    /// <summary>
    /// The custom template to render each item.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitVirtualize.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVirtualizeClassStyles? Classes { get; set; }

    /// <summary>
    /// Enables dynamic item sizing in which each rendered item gets measured in the browser and its real
    /// size gets cached, using the EstimatedItemSize for the items that have not been measured yet.
    /// </summary>
    [Parameter] public bool Dynamic { get; set; }

    /// <summary>
    /// The custom template to render when there is no item available, which takes the place of <see cref="EmptyText"/>.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// The text to render when there is no item available. Default: <see cref="BitStrings.NoItemsFound"/>.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// The assumed size in pixels of the items that have not been measured yet in dynamic mode.
    /// </summary>
    [Parameter] public float EstimatedItemSize { get; set; } = 50f;

    /// <summary>
    /// The custom template to render after the last item, inside the scroll container
    /// (for example, a loading indicator at the end of an infinite list).
    /// </summary>
    [Parameter] public RenderFragment? FooterTemplate { get; set; }

    /// <summary>
    /// The space in pixels between consecutive items along the scroll axis, and between the lanes of a grid.
    /// </summary>
    [Parameter] public float Gap { get; set; }

    /// <summary>
    /// The custom template to render before the first item, inside the scroll container.
    /// </summary>
    [Parameter] public RenderFragment? HeaderTemplate { get; set; }

    /// <summary>
    /// Renders the items horizontally so the viewport scrolls along the x-axis.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Horizontal { get; set; }

    /// <summary>
    /// The custom template to render each item, which also receives the index of the item in the whole list
    /// (for example, for numbering or striping the rows). Takes precedence over ItemTemplate and ChildContent.
    /// </summary>
    [Parameter] public RenderFragment<BitVirtualizeItemContext<TItem>>? IndexedItemTemplate { get; set; }

    /// <summary>
    /// The index of the item to scroll to on the first render. Ignored when Reversed is set.
    /// </summary>
    [Parameter] public int? InitialIndex { get; set; }

    /// <summary>
    /// A predicate that marks certain items (for example, group headers) as sticky. The active sticky item
    /// gets pinned to the leading edge of the viewport while its group scrolls. Fully supported with in-memory
    /// Items; in provider mode it is applied on a best-effort basis to the currently loaded window. A change in
    /// the state the predicate reads, rather than in the predicate itself, gets applied by RefreshDataAsync.
    /// </summary>
    [Parameter] public Func<TItem, bool>? IsStickyItem { get; set; }

    /// <summary>
    /// A function that returns extra HTML attributes for the element of an item, which is the one that takes the
    /// keyboard focus: an aria-selected, aria-labelledby or aria-describedby for assistive technologies, a class or a
    /// style for the whole slot of the item. A role or an aria attribute it returns overrides the default one, while a
    /// class or a style is appended to the ones of the component.
    /// </summary>
    [Parameter] public Func<TItem, IReadOnlyDictionary<string, object>?>? ItemAttributes { get; set; }

    /// <summary>
    /// A function that returns a stable and unique identity key for an item. When provided, rendered rows are keyed by
    /// identity (instead of by index) so per-item DOM/component state survives insertions, removals and
    /// reordering, dynamic measurements follow their item across those mutations, and the item in view stays
    /// in place when items get inserted or removed before it.
    /// </summary>
    /// <remarks>
    /// An item that comes twice is rendered twice, but its two rows share one measured size, and the state of one may
    /// move to the other as the list changes.
    /// </remarks>
    [Parameter] public Func<TItem, object>? ItemKey { get; set; }

    /// <summary>
    /// The ARIA role of each item element. An item of a role ARIA gives a place in a set (listitem, option, article,
    /// treeitem, a row of a treegrid, ...) says where it is in the whole set (aria-setsize, aria-posinset); the row of a
    /// grid or a table does not, and says it through an aria-rowindex the ItemAttributes write.
    /// </summary>
    [Parameter] public string? ItemRole { get; set; } = "listitem";

    /// <summary>
    /// The in-memory collection of items to virtualize. Mutually exclusive with ItemsProvider; given both, the list
    /// virtualizes these and leaves ItemsProvider unused.
    /// </summary>
    [Parameter] public ICollection<TItem>? Items { get; set; }

    /// <summary>
    /// The size in pixels of each item (each row of items with Lanes) along the scroll axis when the Dynamic mode is off.
    /// </summary>
    [Parameter] public float ItemSize { get; set; } = 50f;

    /// <summary>
    /// The item provider function that lazily supplies windows of items on demand. Mutually exclusive with Items.
    /// </summary>
    [Parameter] public BitVirtualizeItemsProvider<TItem>? ItemsProvider { get; set; }

    /// <summary>
    /// Alias for ChildContent.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// The number of items laid side by side across the scroll axis, which turns the list into a virtualized grid:
    /// the items fill each row (each column in horizontal mode) from the start, every one as wide as an equal share
    /// of the row, and the arrow keys move across the lanes as well as along them. In dynamic mode a row is as tall
    /// as its tallest item.
    /// </summary>
    [Parameter] public int Lanes { get; set; } = 1;

    /// <summary>
    /// The custom template to render until the component has performed its first load.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// The smallest size in pixels of a lane across the scroll axis, which makes the grid responsive: the list has as many
    /// lanes as fit in its width (its height in horizontal mode), at least one. Takes precedence over Lanes once the list
    /// has been measured.
    /// </summary>
    [Parameter] public float? MinLaneSize { get; set; }

    /// <summary>
    /// The callback to be called when the viewport arrives at the end of the list (true) or leaves it (false), for example
    /// to show a "Jump to latest" button only while the newest items are out of view. Also called with the initial state
    /// once the list has taken its initial position.
    /// The end is the one ScrollToEndAsync goes to, the FooterTemplate included; an emptied list is at both edges.
    /// </summary>
    [Parameter] public EventCallback<bool> OnAtEndChanged { get; set; }

    /// <summary>
    /// The callback to be called when the viewport arrives at the start of the list (true) or leaves it (false), for
    /// example to show a "Back to top" button only once the user has scrolled away. Also called with the initial state
    /// once the list has taken its initial position.
    /// The start is the one ScrollToStartAsync goes to, the HeaderTemplate included; an emptied list is at both edges.
    /// </summary>
    [Parameter] public EventCallback<bool> OnAtStartChanged { get; set; }

    /// <summary>
    /// The callback to be called when the last item comes within ReachedThreshold items of the visible window,
    /// useful for appending more data in infinite scrolling scenarios. Fires once per item-count value.
    /// </summary>
    [Parameter] public EventCallback OnEndReached { get; set; }

    /// <summary>
    /// The callback to be called when the first item comes within ReachedThreshold items of the visible window,
    /// useful for prepending older data (for example, loading chat history when scrolling up). Fires again when
    /// items get prepended while the start is still within reach.
    /// </summary>
    [Parameter] public EventCallback OnStartReached { get; set; }

    /// <summary>
    /// The callback to be called whenever the visible index range changes.
    /// </summary>
    [Parameter] public EventCallback<(int Start, int End)> OnVisibleRangeChanged { get; set; }

    /// <summary>
    /// The number of extra items to render on each side of the visible window for smoother scrolling.
    /// </summary>
    [Parameter] public int OverscanCount { get; set; } = 3;

    /// <summary>
    /// The custom template to render an item whose data has not been loaded yet in provider mode, the first window too:
    /// before the provider tells the count of the items (and so in a prerendered or statically rendered page) the window it
    /// is first asked for is rendered as placeholders, unless a LoadingTemplate is provided. A placeholder is hidden from
    /// assistive technologies, which the aria-busy of the list tells about the load.
    /// </summary>
    [Parameter] public RenderFragment<BitVirtualizePlaceholderContext>? PlaceholderTemplate { get; set; }

    /// <summary>
    /// The number of items away from an edge the visible window must be before OnEndReached/OnStartReached fire.
    /// </summary>
    [Parameter] public int ReachedThreshold { get; set; }

    /// <summary>
    /// Enables the bottom-anchored mode in which the list starts scrolled to the end and automatically keeps
    /// the newest items in view when data gets appended while the user is at the bottom. Ideal for chat and log views.
    /// </summary>
    [Parameter] public bool Reversed { get; set; }

    /// <summary>
    /// The ARIA role of the root element, which is a group instead while the loading or the empty content takes the place of the items.
    /// </summary>
    [Parameter] public string? Role { get; set; } = "list";

    /// <summary>
    /// The CSS selector of an ancestor that scrolls the list instead of the list itself, which then grows to the full size
    /// of its items and only virtualizes them; the "window", "document", "body" and "html" values select the page itself.
    /// The list then has no height of its own to give.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? ScrollerSelector { get; set; }

    /// <summary>
    /// The custom template to render the pinned sticky item. Falls back to the item template when not provided.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? StickyTemplate { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitVirtualize.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitVirtualizeClassStyles? Styles { get; set; }




    /// <summary>
    /// Re-requests the data from the ItemsProvider (or re-reads the Items) and refreshes the view.
    /// </summary>
    public async Task RefreshDataAsync()
    {
        if (_initialized is false)
        {
            _refreshPending = true;
            return;
        }

        if (Items is not null)
        {
            ApplyItems();
            StateHasChanged();
            await TryApplyInitialScrollAsync();
        }
        else if (ItemsProvider is not null)
        {
            _providerCache?.Clear();
            await LoadProviderWindowAsync(forceCount: true);
            await TryApplyInitialScrollAsync();
        }
    }

    /// <summary>
    /// Scrolls the viewport so that the item at the provided index becomes visible.
    /// A call made before the component is ready (for example, before its data arrives) gets applied once it is, instantly
    /// as the initial position of the list.
    /// </summary>
    /// <param name="index">The zero-based index of the target item.</param>
    /// <param name="alignment">Where the item should be positioned within the viewport.</param>
    /// <param name="smooth">Whether to animate the scroll.</param>
    public Task ScrollToIndexAsync(int index, BitScrollAlignment alignment = BitScrollAlignment.Start, bool smooth = false)
    {
        _scrollMoves++;
        return ScrollToIndexCoreAsync(index, alignment, smooth, markPending: Dynamic);
    }

    /// <summary>
    /// Scrolls to an absolute pixel offset along the scroll axis, measured from the start of the first item.
    /// </summary>
    public Task ScrollToOffsetAsync(double offset, bool smooth = false)
    {
        _scrollMoves++;
        return ScrollToOffsetCoreAsync(offset, smooth);
    }

    private async Task ScrollToOffsetCoreAsync(double offset, bool smooth)
    {
        if (_initialized is false)
        {
            // Performed instantly, like the initial position it takes the place of (see TryApplyInitialScrollAsync).
            _queuedScroll = () => ScrollToOffsetCoreAsync(offset, smooth: false);
            return;
        }

        var seq = NextScrollSeq();
        var virtualTarget = Math.Clamp(offset, 0, MaxScrollOffset);
        var realTarget = Math.Clamp(RealFromVirtual(virtualTarget), 0, Math.Max(0, _realTotal - _viewportSize));

        var rangeChanged = smooth is false && MoveTo(virtualTarget, realTarget);
        if (rangeChanged)
        {
            StateHasChanged();
        }
        else if (smooth && Reversed && RealFromVirtual(MaxScrollOffset - virtualTarget) > 4d)
        {
            // Unpinned as it leaves the end, so the measurements settling meanwhile do not pull it back there.
            _stickToEnd = false;
        }

        await _js.BitVirtualizeScrollToOffset(UniqueId, realTarget, smooth, seq);

        if (rangeChanged && ItemsProvider is not null)
        {
            await LoadProviderWindowAsync(forceCount: false);
        }
    }

    /// <summary>
    /// Scrolls the viewport by the provided number of pixels along the scroll axis (negative values scroll back).
    /// </summary>
    public Task ScrollByAsync(double delta, bool smooth = false) => ScrollToOffsetAsync(_scrollOffset + delta, smooth);

    /// <summary>
    /// Scrolls to the very start (top/left) of the list, including the HeaderTemplate.
    /// </summary>
    public Task ScrollToStartAsync(bool smooth = false)
    {
        _scrollMoves++;
        return ScrollToEdgeAsync(end: false, smooth);
    }

    /// <summary>
    /// Scrolls to the very end (bottom/right) of the list, including the FooterTemplate. Useful for chat and log views.
    /// With an ItemsProvider, it goes on to the end of the item count the provider answers with.
    /// </summary>
    public Task ScrollToEndAsync(bool smooth = false)
    {
        _scrollMoves++;
        return ScrollToEdgeAsync(end: true, smooth);
    }

    /// <summary>
    /// Makes the item at the provided index the active one - the one item of the list in the tab order, which the arrow
    /// keys move on from - and scrolls it into view; with <paramref name="focus"/>, the focus moves to it too, once it is
    /// drawn. A component built on the list uses it to send the keyboard somewhere of its own (the next search hit, the
    /// next change).
    /// </summary>
    /// <param name="index">The zero-based index of the item; one past either end is taken as that end.</param>
    /// <param name="focus">Whether the focus moves to the item, or stays where it is (on a button that asked for the move).</param>
    /// <param name="alignment">Where the item is left in the viewport.</param>
    public async Task ActivateIndexAsync(int index, bool focus = true, BitScrollAlignment alignment = BitScrollAlignment.Nearest)
    {
        if (_itemCount == 0) return;

        index = Math.Clamp(index, 0, _itemCount - 1);
        _activeIndex = index;
        _pendingFocusIndex = -1;
        // Takes the navigation over from a key whose End may still be following the count its load answered with.
        _navigationSeq++;

        // The list may hold the focus for an item that is still loading, to hand it over once it is drawn: a move that leaves
        // the focus where it is calls that off, ahead of any render that could draw the item.
        var release = focus || _initialized is false ? Task.CompletedTask : _js.BitVirtualizeReleaseFocus(UniqueId).AsTask();

        // The scroll moves the drawn window to the item before its round trip, and only then is the focus asked for: a
        // render made before the window moved would find the item not drawn and drop the focus.
        var scroll = ScrollToIndexAsync(index, alignment);

        _pendingFocusIndex = focus ? index : -1;
        // The roving tabindex moves with this render, whether or not the scroll moved the drawn window.
        StateHasChanged();

        await Task.WhenAll(release, scroll);
    }



    /// <param name="scrollOffset">The scroll position along the scroll axis, relative to the start of the items.</param>
    /// <param name="viewportSize">The size of the viewport along the scroll axis.</param>
    /// <param name="seq">The number of the latest scroll requested from here that the browser had performed when it
    /// sent this report; -1 when unknown.</param>
    /// <param name="crossSize">The size of the list across the scroll axis; -1 when unknown.</param>
    /// <param name="headSize">How far the start of the scroll range lies before the start of the items; NaN when unknown.</param>
    /// <param name="tailSize">How far the end of the scroll range lies past the end of the items; NaN when unknown.</param>
    [JSInvokable("Scroll")]
    public async Task _Scroll(double scrollOffset, double viewportSize, int seq = -1, double crossSize = -1,
                              double headSize = double.NaN, double tailSize = double.NaN)
    {
        if (IsDisposing) return;
        if (double.IsFinite(scrollOffset) is false || double.IsFinite(viewportSize) is false || viewportSize < 0) return;

        var viewportChanged = Math.Abs(viewportSize - _viewportSize) > 0.5;
        int prevRenderStart = _renderStart, prevRenderEnd = _renderEnd;

        // Independent of the scroll position, so a stale report still has them right.
        ApplyEdges(headSize, tailSize);

        if (IsCrossSize(crossSize) && Math.Abs(crossSize - _crossSize) > 0.5)
        {
            _crossSize = crossSize;
            if (ComputeLanes() != _lanes)
            {
                // A resized responsive grid lays its items out again, keeping the item in view where it was; the scroll
                // that takes there makes the rest of this report stale.
                UpdateLayout();
                RecomputeRange();
                StateHasChanged();
            }
        }

        var restick = false;
        if (seq >= 0 && seq < _scrollSeq)
        {
            // Sent before the browser performed a scroll decided since (e.g. keeping the items in view in place after
            // a prepend), so its offset no longer holds: acting on it would render the wrong window and could fire an
            // edge callback for an edge the viewport has already left. Its viewport size still holds.
            if (viewportChanged is false)
            {
                // A responsive grid laid out again above may still have moved the window onto items not loaded yet.
                await LoadProviderWindowIfMovedAsync(prevRenderStart, prevRenderEnd);
                return;
            }

            _viewportSize = viewportSize;
            UpdateScale();
        }
        else
        {
            var back = scrollOffset < _realScrollOffset - 1;
            _viewportSize = viewportSize;
            _realScrollOffset = scrollOffset;
            UpdateScale();
            _scrollOffset = VirtualFromReal(scrollOffset);

            // A scroll back that leaves the end is the user's moving away; one that stays there is a shrunk list
            // clamping the offset to its new end, which a scroll toward the end still follows.
            if (back && IsNearEnd() is false)
            {
                _scrollMoves++;
            }

            if (Reversed)
            {
                // A resize (e.g. a soft keyboard opening) must not unpin a list that was pinned to the end.
                var wasStuck = _stickToEnd;
                _stickToEnd = IsNearEnd() || (viewportChanged && wasStuck && _initialScrollDone);
                restick = _stickToEnd && IsNearEnd() is false;
            }
        }

        RecomputeRange();

        if (_renderStart != prevRenderStart || _renderEnd != prevRenderEnd)
        {
            // Render right away (placeholders included) rather than after the provider responds.
            StateHasChanged();

            if (ItemsProvider is not null)
            {
                await LoadProviderWindowAsync(forceCount: false);
            }
        }

        if (restick)
        {
            await ScrollToEdgeAsync(end: true, smooth: false);
        }
    }

    [JSInvokable("ItemsMeasured")]
    public async Task _ItemsMeasured(JsonElement measuredIndices, JsonElement measuredSizes)
    {
        int[] indices = measuredIndices.ReadArray(index => index.GetInt32()) ?? [];
        // JSON has no NaN: JS writes one as null.
        double[] sizes = measuredSizes.ReadArray(size => size.ValueKind is JsonValueKind.Number ? size.GetDouble() : double.NaN) ?? [];

        if (IsDisposing || Dynamic is false || _tree is null || indices.Length == 0 || indices.Length != sizes.Length) return;

        // The first track that starts in view: the resize of an item cut by the leading edge then moves only its hidden
        // part, rather than everything in view below it.
        var anchor = TrackOf(_visibleStart);
        if (anchor + 1 < _tree.Count && _tree.PrefixSum(anchor) < _scrollOffset - 0.01)
        {
            anchor++;
        }
        var oldAnchorOffset = _tree.PrefixSum(anchor);

        var changed = false;
        if (_lanes == 1)
        {
            for (var i = 0; i < indices.Length; i++)
            {
                var idx = indices[i];
                var size = sizes[i];
                if (idx < 0 || idx >= _itemCount || size < 0 || double.IsFinite(size) is false) continue;

                if (_tree.SetSize(idx, size + _gap) != 0d)
                {
                    changed = true;
                }

                CacheMeasuredSize(idx, size);
            }
        }
        else
        {
            changed = ApplyLaneMeasurements(indices, sizes);
        }

        var realign = _pendingScrollIndex >= 0 && _initialized;
        if (changed is false && realign is false) return;

        if (changed)
        {
            // Scroll anchoring: keep the first visible item visually stable when the
            // cumulative size of the items above it changes.
            var newAnchorOffset = _tree.PrefixSum(anchor);
            var diff = newAnchorOffset - oldAnchorOffset;
            if (Math.Abs(diff) > 0.01 && _initialized && _scrollOffset > 0)
            {
                var realDiff = diff / _ratio;
                _scrollOffset += diff;
                _realScrollOffset += realDiff;
                _renderedScroll = $"d:{FormatCssValue(realDiff)}:{NextScrollSeq()}";
            }

            int prevRenderStart = _renderStart, prevRenderEnd = _renderEnd;
            RecomputeRange();
            StateHasChanged();
            await LoadProviderWindowIfMovedAsync(prevRenderStart, prevRenderEnd);
        }

        // Re-align a pending ScrollToIndex once its target is rendered and measured, since its offset
        // was first derived from the estimates of the items before it.
        if (realign)
        {
            var target = _pendingScrollIndex;
            var alignment = _pendingScrollAlignment;
            var targetMeasured = Array.IndexOf(indices, target) >= 0;

            if (targetMeasured || ++_pendingScrollBatches >= MaxScrollRealignBatches)
            {
                _pendingScrollIndex = -1;
            }

            if (changed && target >= _renderStart && target < _renderEnd)
            {
                await ScrollToIndexCoreAsync(target, alignment, smooth: false, markPending: false);
            }
        }

        // In reversed (chat) mode, keep the newest items pinned as measurements settle.
        if (changed && Reversed && _stickToEnd && _initialized)
        {
            await ScrollToEdgeAsync(end: true, smooth: false);
        }
    }

    [JSInvokable("KeyNavigate")]
    public Task _KeyNavigate(string key, int focusedIndex = -1) => KeyNavigateAsync(key, focusedIndex, followCount: true);

    private async Task KeyNavigateAsync(string key, int focusedIndex, bool followCount)
    {
        if (IsDisposing || _initialized is false || _itemCount == 0) return;

        // The item the user focused (e.g. by clicking it) is where navigation continues from.
        if (focusedIndex >= 0 && focusedIndex < _itemCount)
        {
            _activeIndex = focusedIndex;
        }

        var target = KeyTarget(key, _activeIndex);
        if (target == _activeIndex && _renderStart <= target && target < _renderEnd && focusedIndex == target) return;

        _activeIndex = target;
        _pendingFocusIndex = target;
        var navigation = ++_navigationSeq;
        if (followCount)
        {
            _scrollMoves++;
        }

        // Dynamic offsets are estimates until measured: keep the target in view once its real size is known.
        _pendingScrollIndex = Dynamic ? target : -1;
        _pendingScrollAlignment = BitScrollAlignment.Nearest;
        _pendingScrollBatches = 0;

        // Bring the target into view (and into the rendered window) before focusing it.
        var virtualTarget = Math.Clamp(ResolveAutoAlignment(target), 0, MaxScrollOffset);
        var realTarget = Math.Clamp(RealFromVirtual(virtualTarget), 0, Math.Max(0, _realTotal - _viewportSize));
        var rangeChanged = MoveTo(virtualTarget, realTarget);

        var seq = NextScrollSeq();
        StateHasChanged();
        await _js.BitVirtualizeScrollToOffset(UniqueId, realTarget, false, seq);

        if (rangeChanged && ItemsProvider is not null)
        {
            var count = _itemCount;
            var moves = _scrollMoves;
            await LoadProviderWindowAsync(forceCount: false);

            // End goes on to the last item of the count the provider answered with, unless the user has moved on since:
            // another key took over the navigation, a scroll took the viewport elsewhere, or the focus left the list. Asked
            // again after the focus is, since a key or a scroll may arrive while that round trip is out.
            if (followCount && key == "End" && _itemCount > 0 && OwnsNavigation(navigation, count, moves) &&
                await _js.BitVirtualizeHasFocus(UniqueId) && OwnsNavigation(navigation, count, moves))
            {
                await KeyNavigateAsync(key, -1, followCount: false);
            }
        }
    }

    /// <summary>
    /// The index a navigation key (an arrow, Home, End, Page Up or Page Down) takes the active item to from the given one,
    /// as the list's own keys do; -1 for a list with no items. A component built on the list that decides what else a key
    /// does (a selection that follows the focus) asks it here, and then moves there with <see cref="ActivateIndexAsync"/>.
    /// </summary>
    /// <param name="key">The key, as a KeyboardEvent names it; another key stays where it is.</param>
    /// <param name="from">The item it goes from; one that is not there takes it to the first item in view.</param>
    internal int KeyTarget(string key, int from)
    {
        if (_itemCount == 0) return -1;

        var hasActive = from >= 0 && from < _itemCount;
        var current = hasActive ? from : _visibleStart;
        // A page is the tracks in view less one, so the item that was last in view is still there to keep the reader's place.
        var page = Math.Max(1, TrackOf(Math.Max(_visibleStart, _visibleEnd - 1)) - TrackOf(_visibleStart)) * _lanes;
        // With lanes, the arrows along the scroll axis move to the next track and the arrows across it to the next lane;
        // a single lane takes either pair to its next item. A right-to-left list has its arrows swapped by the browser side.
        var (forward, back) = Horizontal ? ("ArrowRight", "ArrowLeft") : ("ArrowDown", "ArrowUp");
        var step = key == forward || key == back ? _lanes : 1;
        var target = key switch
        {
            // With nothing active yet, the first arrow press activates the first visible item.
            "ArrowDown" or "ArrowRight" => hasActive ? current + step : current,
            "ArrowUp" or "ArrowLeft" => hasActive ? current - step : current,
            "PageDown" => current + page,
            "PageUp" => current - page,
            "Home" => 0,
            "End" => _itemCount - 1,
            _ => current
        };

        // A step along the scroll axis that would leave the grid stays on the item it was on, rather than jumping to
        // the end of a lane the user did not ask for; the last, partly filled track is still reached by it.
        if (step > 1 && hasActive && (target < 0 || TrackOf(target) >= TrackCount(_itemCount)))
        {
            target = current;
        }

        return Math.Clamp(target, 0, _itemCount - 1);
    }



    protected override void OnParametersSet()
    {
        // The cascade is applied before anything reads the parameters it may fill in.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();

        if (Items is not null && ItemsProvider is not null)
        {
            // Never thrown on (see "A component never throws" in src/BlazorUI/CLAUDE.md): the items in hand are shown, and
            // the provider is left unused for this parameter set, as if it had not been given.
            if (_bothSourcesReported is false)
            {
                _bothSourcesReported = true;
                BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                    $"BitVirtualize takes either {nameof(Items)} or {nameof(ItemsProvider)}, but not both; it shows {nameof(Items)} and leaves {nameof(ItemsProvider)} unused.");
            }

            ItemsProvider = null;
        }

        _paramsPrevRenderStart = _renderStart;
        _paramsPrevRenderEnd = _renderEnd;

        UpdateLayout();

        // Switching Dynamic on/off creates or drops the size tree.
        if (Dynamic != (_tree is not null))
        {
            SetItemCount(_itemCount);
        }

        if (Items is not null)
        {
            // Recompute when the Items reference changes, or when the same instance's count changed
            // (a common in-place add/remove); deeper in-place mutations are picked up via RefreshDataAsync.
            if (ReferenceEquals(Items, _lastItems) is false || Items.Count != _lastItemsCount)
            {
                ApplyItems();
            }
            else
            {
                // Sizing parameters (ItemSize, OverscanCount, ...) may have changed.
                RecomputeRange();
            }
        }
        else if (_itemList is not null)
        {
            // The Items got removed: drop everything derived from them.
            _itemList = null;
            _lastItems = null;
            _lastItemsCount = -1;
            _anchorKey = null;
            SetItemCount(0);
            ComputeStickyIndices();
            RecomputeRange();
        }
        else
        {
            RecomputeRange();
        }

        // A different sticky predicate. Delegates compare by method and target, so a lambda the parent re-creates on
        // every render does not rescan the items each time, while the same lambda over other captured values does.
        if (Equals(IsStickyItem, _lastIsStickyItem) is false)
        {
            ComputeStickyIndices();
            UpdateSticky();
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (ItemsProvider is not null && _usingProvider is false)
        {
            // Switched to (or started with) a provider; the very first load happens after the first render.
            _usingProvider = true;
            if (_initialized)
            {
                await LoadProviderWindowAsync(forceCount: true);
                await TryApplyInitialScrollAsync();
            }
        }
        else if (ItemsProvider is null && _usingProvider)
        {
            _usingProvider = false;
            _loadCts?.Cancel();
            _fetching = false;
            _loadedItems = null;
            _providerCache = null;
            if (Items is null)
            {
                SetItemCount(0);
                ComputeStickyIndices();
                RecomputeRange();
            }
        }
        else
        {
            // Sizing parameters (ItemSize, Lanes, OverscanCount, ...) may have moved the window.
            await LoadProviderWindowIfMovedAsync(_paramsPrevRenderStart, _paramsPrevRenderEnd);
        }

        await base.OnParametersSetAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                _dotnetObj = DotNetObjectReference.Create(this);
                _sentHorizontal = Horizontal;
                _sentDynamic = Dynamic;
                _sentDir = Dir;
                _sentThreshold = ScrollThreshold;
                _sentScroller = ScrollerSelector;
                var metrics = await _js.BitVirtualizeSetup(UniqueId, RootElement, Horizontal, Dynamic, _sentThreshold, ScrollerSelector, _dotnetObj);

                // The page may be left while the setup is on its way.
                if (IsDisposing) return;

                // metrics is null when the js runtime is not available (e.g. prerendering).
                if (metrics is not null)
                {
                    _syncedSpacer = ShowsSpacer();
                    ApplyMetrics(metrics);
                    _initialized = true;
                }

                await InitialLoadAsync();

                if (_initialized && _refreshPending)
                {
                    _refreshPending = false;
                    await RefreshDataAsync();
                }

                await TryApplyInitialScrollAsync();
            }
            else if (_initialized)
            {
                // Another scroller is another viewport, so the browser side starts over with it.
                if (ScrollerSelector != _sentScroller)
                {
                    _sentHorizontal = Horizontal;
                    _sentDynamic = Dynamic;
                    _sentDir = Dir;
                    _sentThreshold = ScrollThreshold;
                    _sentScroller = ScrollerSelector;
                    var metrics = await _js.BitVirtualizeSetup(UniqueId, RootElement, Horizontal, Dynamic, _sentThreshold, ScrollerSelector, _dotnetObj!);

                    if (IsDisposing) return;

                    if (metrics is not null)
                    {
                        int prevRenderStart = _renderStart, prevRenderEnd = _renderEnd;
                        ApplyMetrics(metrics);
                        RecomputeRange();
                        StateHasChanged();
                        await LoadProviderWindowIfMovedAsync(prevRenderStart, prevRenderEnd);
                    }
                }

                var threshold = ScrollThreshold;
                // A changed direction is picked up by the update too: it re-reads the computed direction.
                if (Horizontal != _sentHorizontal || Dynamic != _sentDynamic || Dir != _sentDir || Math.Abs(threshold - _sentThreshold) > 0.01)
                {
                    _sentHorizontal = Horizontal;
                    _sentDynamic = Dynamic;
                    _sentDir = Dir;
                    _sentThreshold = threshold;
                    await _js.BitVirtualizeUpdate(UniqueId, Horizontal, Dynamic, threshold);
                }

                // Reconciles the ResizeObserver subscriptions of the rendered items (dynamic mode), the size of
                // the content before the items (header / AlignToEnd) and the sticky header's push-out transform.
                // Also once whenever the spacer appears or goes (e.g. after the first load of a provider).
                var showsSpacer = ShowsSpacer();
                if (Dynamic || _stickyIndices is not null || HeaderTemplate is not null || AlignToEnd || showsSpacer != _syncedSpacer)
                {
                    _syncedSpacer = showsSpacer;
                    await _js.BitVirtualizeSync(UniqueId);
                }

                await TryApplyInitialScrollAsync();
                await ApplyPendingScrollAsync();
                await ApplyPendingFocusAsync();
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        await base.OnAfterRenderAsync(firstRender);
    }



    protected override string RootElementClass => "bit-vir";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Horizontal, "bit-vir-hor");
        parts.Add(AlignToEnd, "bit-vir-ate");
        // A list that an ancestor scrolls must not clip (and scroll) its own content on top of it.
        parts.Add(ScrollerSelector.HasValue(), "bit-vir-ext");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }



    // Whether the items spacer (rather than the loading or the empty content) is rendered.
    private bool ShowsSpacer() => ShowsLoading() is false && ShowsEmpty() is false;

    // While the loading or the empty content takes the place of the items, the root holds none of the items its role
    // asks for (a list of no list items, but of a "No items" text): it is then a group, still named by the AriaLabel.
    private string? GetRootRole() => ShowsSpacer() || Role.HasNoValue() ? Role : "group";

    private bool ShowsLoading() => _itemCount == 0 && LoadingTemplate is not null && (_initialized is false || _loading);

    private bool ShowsEmpty() => _itemCount == 0 && _loading is false && (Items is not null || _initialized);

    // The count of a provider is unknown until its first window arrives, which a prerender or a static SSR page (where
    // the provider is not called) never sees, and an interactive list waits a round trip for. Meanwhile the window the
    // provider is first asked for (see LoadProviderWindowAsync) is laid out as placeholders: the list keeps the room its
    // items are going to take, and they land in the very slots (and the keys) the placeholders held.
    private bool AwaitsFirstWindow() => _itemCount == 0 && ItemsProvider is not null && PlaceholderTemplate is not null
                                        && _loadedItems is null && (_initialized is false || _loading);

    // Whether an item says where it is in the set (aria-setsize, aria-posinset): only the roles ARIA takes them on do, and a
    // row only in a treegrid. A grid's or a table's row says it with aria-rowindex instead, which its ItemAttributes write,
    // as the size of the set is the container's aria-rowcount. The role is the item's own: one its ItemAttributes write
    // (where the first of its tokens is the one taken) replaces the ItemRole, as it does in the markup; an aria-setsize or
    // aria-posinset they write is written after these and stays.
    private bool TakesSetPosition(IReadOnlyDictionary<string, object>? attributes)
    {
        var role = attributes is not null && attributes.TryGetValue("role", out var value) ? value?.ToString() : ItemRole;
        if (string.IsNullOrWhiteSpace(role)) return false;

        var first = role.AsSpan().Trim();
        var space = first.IndexOfAny(' ', '\t', '\n');
        if (space >= 0) first = first[..space];

        static bool Is(ReadOnlySpan<char> role, string name) => role.Equals(name, StringComparison.OrdinalIgnoreCase);

        return Is(first, "listitem") || Is(first, "option") || Is(first, "article") || Is(first, "treeitem") ||
               Is(first, "menuitem") || Is(first, "menuitemcheckbox") || Is(first, "menuitemradio") || Is(first, "radio") ||
               Is(first, "tab") || Is(first, "comment") || (Is(first, "row") && Role is "treegrid");
    }

    private float FixedSize => ItemSize >= 1 ? ItemSize : 1f;

    private float EstimatedSize => EstimatedItemSize >= 1 ? EstimatedItemSize : 1f;

    private int Overscan => Math.Max(0, OverscanCount);

    private int Threshold => Math.Max(0, ReachedThreshold);

    private double MaxScrollOffset => Math.Max(0, GetTotalSize() - _viewportSize);

    private double GapSize => Gap > 0 ? Gap : 0d;

    // The scroll movement (real px) the browser may coalesce before reporting it: one fixed item, since the overscan
    // covers it. Dynamic mode and a zero overscan need every movement.
    private double ScrollThreshold => Dynamic || Overscan == 0 ? 0d : (FixedSize + GapSize) / _ratio;

    private double RealFromVirtual(double value) => value / _ratio;

    private double VirtualFromReal(double value) => value * _ratio;

    // Every call is followed by a scroll that takes the returned number to the browser (sent to it, or carried by the
    // next render in _renderedScroll), or the browser's reports would stay stale for good.
    private int NextScrollSeq() => ++_scrollSeq;

    private void ApplyMetrics(BitVirtualizeMetrics metrics)
    {
        if (IsCrossSize(metrics.CrossSize))
        {
            _crossSize = metrics.CrossSize;
        }
        UpdateLayout();
        _viewportSize = metrics.ViewportSize;
        _realScrollOffset = metrics.ScrollOffset;
        UpdateScale();
        _scrollOffset = VirtualFromReal(metrics.ScrollOffset);
        ApplyEdges(metrics.HeadSize, metrics.TailSize);
    }

    private void ApplyEdges(double headSize, double tailSize)
    {
        if (double.IsFinite(headSize))
        {
            _edgeHead = headSize;
        }

        if (double.IsFinite(tailSize))
        {
            _edgeTail = tailSize;
        }
    }

    // A cross size the script reports is taken only when it is a number of pixels; any other (negative when unknown, or
    // not finite) leaves the last one in place, whichever report it came in.
    private static bool IsCrossSize(double value) => value >= 0 && double.IsFinite(value);

    // n lanes of MinLaneSize take n * MinLaneSize plus the n - 1 gaps between them. Either way the count is kept within
    // one rendered window: a row wider than that could never be drawn whole, and the track arithmetic would overflow.
    private int ComputeLanes() =>
        MinLaneSize is > 0f && _crossSize > 0
            ? Math.Max(1, (int)Math.Min(Math.Floor((_crossSize + GapSize) / (MinLaneSize.Value + GapSize)), MaxRenderedItems))
            : Math.Clamp(Lanes, 1, MaxRenderedItems);

    // A change of the orientation invalidates the sizes measured along the old axis, one of the lanes the sizes of the
    // tracks, which then hold other items, and one of the gap the strides the tracks are kept with. Another number of
    // lanes (or another gap) moves every item to another offset, so the item that was first in view is kept there rather
    // than leaving the reader somewhere else in the list.
    private void UpdateLayout()
    {
        var lanes = ComputeLanes();
        var gap = GapSize;
        if (Horizontal == _lastHorizontal && lanes == _lanes && gap == _gap) return;

        var anchor = _initialized && _initialScrollDone && _scrollOffset > 0 && (lanes != _lanes || gap != _gap) && _visibleStart < _itemCount ? _visibleStart : -1;

        _lastHorizontal = Horizontal;
        _lanes = lanes;
        _gap = gap;
        _laneSizes = null;
        if (_tree is not null)
        {
            _tree = null;
            _sizeByKey = null;
            SetItemCount(_itemCount);
        }

        if (anchor >= 0)
        {
            _scrollOffset = Math.Clamp(GetItemOffset(anchor), 0, MaxScrollOffset);
            ScrollInRender();
        }
    }

    // Has the next render carry the browser to the current (virtual) scroll offset, which it performs before painting
    // the window rendered for it.
    private void ScrollInRender()
    {
        UpdateScale();
        _realScrollOffset = Math.Clamp(RealFromVirtual(_scrollOffset), 0, Math.Max(0, _realTotal - _viewportSize));
        _pendingScrollOffset = _scrollOffset;
        _renderedScroll = $"o:{FormatCssValue(_realScrollOffset)}:{NextScrollSeq()}";
    }

    private void UpdateScale()
    {
        var total = GetTotalSize();
        if (total <= MaxCssSize)
        {
            _realTotal = total;
            _ratio = 1d;
            return;
        }

        // Map the scrollable ranges onto each other, so the real end of the capped spacer is the virtual end.
        _realTotal = MaxCssSize;
        var realRange = MaxCssSize - _viewportSize;
        _ratio = realRange > 0 ? Math.Max(1d, (total - _viewportSize) / realRange) : 1d;
    }

    // Moves the virtual scroll position without waiting for the browser to report it; returns whether the
    // rendered range changed.
    private bool MoveTo(double virtualOffset, double realOffset)
    {
        int prevRenderStart = _renderStart, prevRenderEnd = _renderEnd;

        _scrollOffset = virtualOffset;
        _realScrollOffset = realOffset;
        if (Reversed)
        {
            // A scroll decided here pins or unpins the list as a scroll of the user's would, rather than leaving that to
            // the browser's report: until it arrives, the measurements settling would pull the list back to its end.
            _stickToEnd = IsNearEnd();
        }
        RecomputeRange();

        return _renderStart != prevRenderStart || _renderEnd != prevRenderEnd;
    }

    private async Task ScrollToIndexCoreAsync(int index, BitScrollAlignment alignment, bool smooth, bool markPending)
    {
        if (_initialized is false || _itemCount == 0)
        {
            // Performed instantly, like the initial position it takes the place of (see TryApplyInitialScrollAsync).
            _queuedScroll = () => ScrollToIndexCoreAsync(index, alignment, smooth: false, markPending);
            return;
        }

        index = Math.Clamp(index, 0, _itemCount - 1);
        var offset = GetItemOffset(index);
        var size = GetItemSize(index);
        var target = alignment switch
        {
            BitScrollAlignment.Start => offset - GetStickyInset(index),
            BitScrollAlignment.Center => offset - (_viewportSize - size) / 2d,
            BitScrollAlignment.End => offset - (_viewportSize - size),
            _ => ResolveAutoAlignment(index)
        };

        // In dynamic mode the offset is derived from estimates for unmeasured items, so remember the
        // request and re-align once the target region reports its real sizes (see _ItemsMeasured).
        if (markPending)
        {
            _pendingScrollIndex = index;
            _pendingScrollAlignment = alignment;
            _pendingScrollBatches = 0;
        }

        await ScrollToOffsetCoreAsync(target, smooth);
    }

    private async Task ScrollToEdgeAsync(bool end, bool smooth, bool followCount = true)
    {
        if (_initialized is false)
        {
            // Performed instantly, like the initial position it takes the place of (see TryApplyInitialScrollAsync).
            _queuedScroll = () => ScrollToEdgeAsync(end, smooth: false);
            return;
        }

        var seq = NextScrollSeq();
        // The browser scrolls to its real edge, so the header / footer come into view as well: past the items by them,
        // which is where its report will have the list (and where the edge states are measured from).
        var realTarget = end ? Math.Max(-_edgeHead, _realTotal - _viewportSize + _edgeTail) : -_edgeHead;
        if (smooth is false && MoveTo(VirtualFromReal(realTarget), realTarget))
        {
            StateHasChanged();
        }
        else if (smooth && end is false && Reversed)
        {
            // Unpinned as it leaves the end, so the measurements settling meanwhile do not pull it back there.
            _stickToEnd = false;
        }

        await _js.BitVirtualizeScrollToEdge(UniqueId, end, smooth, seq);

        if (ItemsProvider is not null)
        {
            var count = _itemCount;
            var moves = _scrollMoves;
            await LoadProviderWindowAsync(forceCount: false);

            // The end moves with the count the provider answered with (a message that arrived in a chat): go on to it,
            // unless the viewport has been sent elsewhere since.
            if (end && followCount && FollowsCount(count, moves))
            {
                await ScrollToEdgeAsync(end, smooth, followCount: false);
            }
        }
    }

    // Whether a scroll toward the end, which saw the item count at `count` and the scroll moves at `moves` before its load,
    // goes on to the end of the count that load answered with: the count changed, and the viewport has not been sent
    // anywhere else meanwhile.
    private bool FollowsCount(int count, int moves) => IsDisposing is false && _itemCount != count && _scrollMoves == moves;

    // Whether the key navigation numbered `navigation` still owns the navigation and may go on to the end of a changed count.
    private bool OwnsNavigation(int navigation, int count, int moves) => _navigationSeq == navigation && FollowsCount(count, moves);

    private async Task TryApplyInitialScrollAsync()
    {
        if (_initialized is false || _itemCount == 0) return;

        if (_queuedScroll is { } queued)
        {
            // An explicit scroll request takes precedence over the initial position. Like it, it is performed instantly (a
            // smooth one would leave the offset behind until the browser reports it), so the edge states it reports
            // through RecomputeRange are those of where it lands.
            _queuedScroll = null;
            _initialScrollDone = true;
            await queued();
            return;
        }

        if (_initialScrollDone) return;

        _initialScrollDone = true;

        if (Reversed)
        {
            _stickToEnd = true;
            await ScrollToEdgeAsync(end: true, smooth: false);
        }
        else if (InitialIndex is { } idx)
        {
            await ScrollToIndexAsync(idx);
        }
        else
        {
            // The list stays where it started, which no scroll then reports; the two scrolls above report through
            // RecomputeRange where they land.
            NotifyEdgeStates();
        }
    }

    private async Task ApplyPendingScrollAsync()
    {
        if (_initialized is false) return;

        if (_pendingScrollToEnd)
        {
            _pendingScrollToEnd = false;
            _pendingScrollOffset = -1;
            await ScrollToEdgeAsync(end: true, smooth: false);
        }
        else if (_pendingScrollOffset >= 0)
        {
            // The render has carried this scroll already (see _renderedScroll); it is sent again for a browser that
            // had no items element to read it from.
            var target = _pendingScrollOffset;
            _pendingScrollOffset = -1;
            await ScrollToOffsetCoreAsync(target, false);
        }
    }

    private async Task ApplyPendingFocusAsync()
    {
        if (_initialized is false || _pendingFocusIndex < 0) return;

        var index = _pendingFocusIndex;
        if (index < _renderStart || index >= _renderEnd)
        {
            // The window has moved off the item (a scroll took the viewport elsewhere): the request is dropped.
            _pendingFocusIndex = -1;
            return;
        }

        // An item of a provider not loaded yet is not drawn (or drawn as a placeholder its item may replace), so the
        // request waits for the load that brings it, made after the scroll that moved the window here. A newer request
        // takes its place, and one with no focus drops it (ActivateIndexAsync, KeyNavigateAsync); a load that answered
        // without the item drops it too (LoadProviderWindowAsync).
        if (ItemsProvider is not null && TryGetItem(index, out _) is false) return;

        _pendingFocusIndex = -1;
        await _js.BitVirtualizeFocusIndex(UniqueId, index);
    }

    // Re-reads Items and everything derived from them, keeping the viewport where the user expects it: pinned
    // to the end in a Reversed list that was at the bottom; otherwise on the item that was first in view
    // (tracked by ItemKey), or, without an ItemKey, at the same distance from the end in a Reversed list.
    private void ApplyItems()
    {
        var hadItems = _initialized && _initialScrollDone && _itemCount > 0 && _viewportSize > 0;
        var atEnd = Reversed && (_stickToEnd || IsNearEnd());
        var prevTotal = GetTotalSize();
        var prevCount = _itemCount;
        var anchorKey = _anchorKey;
        var anchorIndex = _anchorIndex;
        var anchorDelta = anchorKey is not null && anchorIndex < _itemCount ? _scrollOffset - GetItemOffset(anchorIndex) : 0;

        _lastItems = Items;
        _itemList = Items as IList<TItem> ?? [.. Items!];
        _lastItemsCount = _itemList.Count;
        _loadedItems = null;
        SetItemCount(_itemList.Count);
        ComputeStickyIndices();

        var anchored = false;
        if (hadItems && _itemCount > 0)
        {
            if (atEnd)
            {
                // The user was at the bottom: keep the newest items in view.
                if (GetTotalSize() > prevTotal)
                {
                    _pendingScrollToEnd = true;
                    NextScrollSeq();
                }
            }
            else if (anchorKey is not null && (Reversed || _scrollOffset > 0))
            {
                var index = FindIndexByKey(anchorKey, anchorIndex, _itemCount - prevCount);
                if (index >= 0)
                {
                    // Negative while the content before the items (a header) is in view; an anchor that has not
                    // moved then compares equal to the offset instead of being clamped into a scroll past it.
                    var target = GetItemOffset(index) + anchorDelta;
                    if (Math.Abs(target - _scrollOffset) > 0.5)
                    {
                        _scrollOffset = Math.Max(0, target);
                        anchored = true;
                    }
                }
            }
            else if (Reversed && GetTotalSize() > prevTotal)
            {
                // Content grew (likely prepended history): keep the viewport anchored
                // to the same distance from the end so it does not jump.
                var endDistance = prevTotal - (_scrollOffset + _viewportSize);
                _scrollOffset = Math.Max(0, GetTotalSize() - _viewportSize - endDistance);
                anchored = true;
            }
        }

        if (anchored)
        {
            // The window gets rendered at the new offset, and the render carries the scroll that takes the browser there.
            ScrollInRender();
        }

        RecomputeRange();
    }

    private int FindIndexByKey(object key, int oldIndex, int countDelta)
    {
        if (_itemList is null || ItemKey is null) return -1;

        // The likely spots first: shifted by a prepend, or unmoved by an append.
        if (IsKeyAt(oldIndex + countDelta)) return oldIndex + countDelta;
        if (IsKeyAt(oldIndex)) return oldIndex;

        for (var i = 0; i < _itemList.Count; i++)
        {
            if (IsKeyAt(i)) return i;
        }

        return -1;

        bool IsKeyAt(int index) => (uint)index < (uint)_itemList.Count && Equals(ItemKey(_itemList[index]), key);
    }

    private void ComputeStickyIndices()
    {
        _lastIsStickyItem = IsStickyItem;

        if (IsStickyItem is null)
        {
            _stickyIndices = null;
            return;
        }

        var list = new List<int>();

        if (_itemList is not null)
        {
            for (var i = 0; i < _itemList.Count; i++)
            {
                if (IsStickyItem(_itemList[i]))
                {
                    list.Add(i);
                }
            }
        }
        else if (_loadedItems is not null)
        {
            // Provider mode: best-effort over the currently loaded window.
            for (var local = 0; local < _loadedItems.Count; local++)
            {
                if (IsStickyItem(_loadedItems[local]))
                {
                    list.Add(_loadedStart + local);
                }
            }
        }

        _stickyIndices = list;
    }

    private void SetItemCount(int count)
    {
        if (_activeIndex >= count)
        {
            _activeIndex = count - 1;
        }

        if (count == _itemCount && (_tree is not null) == Dynamic)
        {
            ReseedTreeFromKeys();
            return;
        }

        _itemCount = count;

        if (Dynamic)
        {
            var tracks = TrackCount(count);
            if (_tree is null)
            {
                _tree = new BitVirtualizePrefixSumTree(tracks, EstimatedSize + _gap);
            }
            else
            {
                // Keep the already measured sizes of the surviving indices so a count change
                // (e.g. infinite-scroll append) does not throw away the measurements.
                _tree.Resize(tracks, EstimatedSize + _gap);
            }

            // Re-apply identity-keyed measurements so sizes follow their items across
            // insertions/removals/reordering (index-based Resize alone assumes append-at-end).
            ReseedTreeFromKeys();
        }
        else
        {
            _tree = null;
        }
    }

    private async Task InitialLoadAsync()
    {
        RecomputeRange();

        if (ItemsProvider is not null)
        {
            await LoadProviderWindowAsync(forceCount: true);
        }

        StateHasChanged();
    }

    // A window moved by a change of layout (lanes, measured sizes, sizing parameters, another scroller) may reach items
    // the provider has not been asked for; the availability check skips the request when they are cached already.
    private async Task LoadProviderWindowIfMovedAsync(int prevRenderStart, int prevRenderEnd)
    {
        if (ItemsProvider is null || _initialized is false) return;
        if (_renderStart == prevRenderStart && _renderEnd == prevRenderEnd) return;

        await LoadProviderWindowAsync(forceCount: false);
    }

    private async Task LoadProviderWindowAsync(bool forceCount, bool followCount = true)
    {
        // The page may be left while the js setup ahead of the first load is on its way.
        if (ItemsProvider is null || IsDisposing) return;

        var start = Math.Max(0, _renderStart);
        // When the count is still unknown, fetch a screen-sized window from the top.
        var count = _initialized && _itemCount > 0
            ? Math.Max(1, _renderEnd - start)
            : Math.Max(1, EstimateInitialCount());

        // Skip the load if the requested window is already fully available (current window or cache).
        if (forceCount is false && IsRangeAvailable(_renderStart, _renderEnd))
        {
            return;
        }

        if (_loadCts is not null)
        {
            _loadCts.Cancel();
            _loadCts.Dispose();
        }
        _loadCts = new CancellationTokenSource();
        var token = _loadCts.Token;

        _loading = _loadedItems is null;
        if (_fetching is false)
        {
            // Announce the load (aria-busy) while it is in flight.
            _fetching = true;
            StateHasChanged();
        }

        try
        {
            var result = await ItemsProvider(new BitVirtualizeItemsProviderRequest(start, count, token));

            if (token.IsCancellationRequested || IsDisposed) return;

            var totalCount = Math.Max(0, result.TotalItemCount);
            var countChanged = totalCount != _itemCount;
            if (countChanged)
            {
                SetItemCount(totalCount);

                // Another count means the data changed: the rows loaded before it may have moved to other indexes or
                // gone, so none of them is shown again without being asked for anew.
                _providerCache?.Clear();
            }

            var items = result.Items ?? [];
            _loadedItems = items;
            _loadedStart = start;
            _loading = false;

            CacheProviderWindow(start, items);
            ComputeStickyIndices();
            RecomputeRange();

            // An item the focus waits for (ApplyPendingFocusAsync) that this load asked for and did not get, or that the
            // count no longer has, is not coming: the request is dropped rather than left to take the focus later.
            if (_pendingFocusIndex >= _itemCount ||
                (_pendingFocusIndex >= start && _pendingFocusIndex < start + count && TryGetItem(_pendingFocusIndex, out _) is false))
            {
                _pendingFocusIndex = -1;
            }

            // Another count moves the window onto rows the request did not ask for: load them once. The rows it asked for
            // and did not get (a provider capping its pages) would only come back missing again, so they ask nothing.
            var leftOut = countChanged &&
                          (IsRangeAvailable(_renderStart, Math.Min(_renderEnd, start)) is false ||
                           IsRangeAvailable(Math.Max(_renderStart, start + count), _renderEnd) is false);
            var followUp = leftOut && followCount;
            // A follow-up whose own answer changed the count again leaves the window it moved to for another pass, which
            // checks it once this one is over: each pass stays bounded, and the checks go on while the count keeps moving.
            var recheck = leftOut && followCount is false;

            // The list stays busy through the follow-up, rather than announcing the end of a load and then another one.
            _fetching = followUp || recheck;
            StateHasChanged();

            if (followUp)
            {
                await LoadProviderWindowAsync(forceCount: false, followCount: false);
            }
            else if (recheck)
            {
                _ = RecheckProviderWindowAsync(_loadCts);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Superseded by a newer request; ignore.
        }
        catch (Exception ex) when (ex is not JSDisconnectedException)
        {
            // Surface provider failures through the renderer (e.g. to an ErrorBoundary) instead of
            // leaving them to die as an unobserved rejection of a browser-initiated call.
            _loading = false;
            _fetching = false;
            // The item a focus waits for did not come either.
            _pendingFocusIndex = -1;
            // The renderer throws an exception of its own over a component it no longer has.
            if (IsDisposing is false) await DispatchExceptionAsync(ex);
        }
    }

    // Checks the window after the pass that scheduled it is over, loading what is still missing; a load started meanwhile
    // (a scroll, a refresh) is newer and covers the window itself.
    private async Task RecheckProviderWindowAsync(CancellationTokenSource? scheduledBy)
    {
        await Task.Yield();

        if (IsDisposed || ItemsProvider is null || ReferenceEquals(_loadCts, scheduledBy) is false) return;

        if (IsRangeAvailable(_renderStart, _renderEnd))
        {
            _fetching = false;
            StateHasChanged();
            return;
        }

        await LoadProviderWindowAsync(forceCount: false);
    }

    private void CacheProviderWindow(int start, IReadOnlyList<TItem> items)
    {
        _providerCache ??= [];
        for (var i = 0; i < items.Count; i++)
        {
            _providerCache[start + i] = items[i];
        }

        // Evict the entries farthest from the current window when the cache grows too large.
        if (_providerCache.Count > ProviderCacheCap)
        {
            var center = (_renderStart + _renderEnd) / 2;
            var farthest = _providerCache.Keys
                .OrderByDescending(k => Math.Abs(k - center))
                .Take(_providerCache.Count - ProviderCacheCap)
                .ToArray();
            foreach (var key in farthest)
            {
                _providerCache.Remove(key);
            }
        }
    }

    private bool IsRangeAvailable(int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (TryGetItem(i, out _) is false) return false;
        }
        return true;
    }

    private int EstimateInitialCount()
    {
        var size = (Dynamic ? EstimatedSize : FixedSize) + _gap;
        var viewport = _viewportSize > 0 ? _viewportSize : BitVirtualizeWindow.AssumedViewportSize;
        return (int)Math.Min((long)BitVirtualizeWindow.Estimate(size, Overscan, viewport) * _lanes, MaxRenderedItems);
    }

    private bool TryGetItem(int index, out TItem item)
    {
        if (_itemList is not null)
        {
            // Guarded: the same Items instance may have shrunk in place since the last recompute.
            if ((uint)index < (uint)_itemList.Count)
            {
                item = _itemList[index];
                return true;
            }

            item = default!;
            return false;
        }

        if (_loadedItems is not null)
        {
            var local = index - _loadedStart;
            if (local >= 0 && local < _loadedItems.Count)
            {
                item = _loadedItems[local];
                return true;
            }
        }

        if (_providerCache is not null && _providerCache.TryGetValue(index, out var cached))
        {
            item = cached;
            return true;
        }

        item = default!;
        return false;
    }

    private object GetItemKeyAt(int index, bool hasItem, TItem item)
    {
        if (ItemKey is null) return index;

        // Rows without an identity get a key of their own type so they can never collide with an item's key.
        return (hasItem ? _itemKeys.Next(ItemKey(item)) : null) ?? new IndexKey(index);
    }

    private void CacheMeasuredSize(int index, double size)
    {
        if (ItemKey is null || _lanes > 1) return;
        if (TryGetItem(index, out var item) is false) return;

        var key = ItemKey(item);
        if (key is null) return;

        _sizeByKey ??= [];
        if (_sizeByKey.ContainsKey(key) is false && _sizeByKey.Count >= SizeCacheCap) return;
        _sizeByKey[key] = size;
    }

    // With lanes a size belongs to a track rather than to an item, so there is no identity for it to follow.
    private void ReseedTreeFromKeys()
    {
        if (Dynamic is false || _tree is null || ItemKey is null || _lanes > 1 || _sizeByKey is null || _sizeByKey.Count == 0) return;

        if (_itemList is not null)
        {
            // Every item's size follows its key. A key with no known size is a new item (e.g. a just inserted one) that
            // gets the estimate rather than the stale size of whichever item held its index before, unless the cache is
            // full, when it may as well be a measured item the cache had no room for. An item without a key keeps the
            // size of its index.
            var estimateUnknown = _sizeByKey.Count < SizeCacheCap;
            var estimate = EstimatedSize + _gap;
            var count = Math.Min(_itemList.Count, _tree.Count);
            for (var i = 0; i < count; i++)
            {
                var key = ItemKey(_itemList[i]);
                if (key is null) continue;

                if (_sizeByKey.TryGetValue(key, out var size))
                {
                    _tree.SetSize(i, size + _gap);
                }
                else if (estimateUnknown)
                {
                    _tree.SetSize(i, estimate);
                }
            }
        }
        else if (_loadedItems is not null)
        {
            for (var local = 0; local < _loadedItems.Count; local++)
            {
                var idx = _loadedStart + local;
                if (idx >= _tree.Count) break;

                var key = ItemKey(_loadedItems[local]);
                if (key is not null && _sizeByKey.TryGetValue(key, out var size))
                {
                    _tree.SetSize(idx, size + _gap);
                }
            }
        }
    }

    // The items are laid out in tracks (rows, or columns when horizontal) of Lanes items each: the scroll axis is
    // made of tracks, so every offset and size along it is that of the track an item is in. A track takes its size
    // plus the gap after it (its stride), except the last, which has nothing after it to keep apart from.
    private int TrackOf(int index) => index / _lanes;

    private int TrackCount(int count) => (count + _lanes - 1) / _lanes;

    // A track past the ones the size tree holds (the placeholders of a provider whose count is not known yet) takes the
    // estimate, like every track that has not been measured.
    private double GetTrackOffset(int track) =>
        _tree is null ? track * (FixedSize + _gap)
        : track <= _tree.Count ? _tree.PrefixSum(track)
        : _tree.Total + (track - _tree.Count) * (EstimatedSize + _gap);

    private double GetItemOffset(int index) => GetTrackOffset(TrackOf(index));

    private double GetItemSize(int index) =>
        _tree is null ? FixedSize
        : TrackOf(index) < _tree.Count ? _tree.GetSize(TrackOf(index)) - _gap
        : EstimatedSize;

    private double GetTotalSize()
    {
        var tracks = TrackCount(_itemCount);
        if (tracks == 0) return 0;

        return (_tree is not null ? _tree.Total : tracks * (FixedSize + _gap)) - _gap;
    }

    private int FindTrackAtOffset(double offset)
    {
        var tracks = TrackCount(_itemCount);
        if (tracks == 0) return 0;

        if (_tree is not null) return _tree.FindIndex(offset);

        var track = (int)Math.Floor(offset / (FixedSize + _gap));
        return Math.Clamp(track, 0, tracks - 1);
    }

    // Takes the size of every track measured items are in from the largest of its items. The sizes of the items are
    // kept as long as they are rendered, so the track of an item that shrinks is not held at the size it had before.
    private bool ApplyLaneMeasurements(int[] indices, double[] sizes)
    {
        _laneSizes ??= [];

        var tracks = new HashSet<int>();
        for (var i = 0; i < indices.Length; i++)
        {
            var idx = indices[i];
            var size = sizes[i];
            if (idx < 0 || idx >= _itemCount || size < 0 || double.IsFinite(size) is false) continue;

            _laneSizes[idx] = size;
            tracks.Add(TrackOf(idx));
        }

        var changed = false;
        foreach (var track in tracks)
        {
            var largest = 0d;
            var end = Math.Min(_itemCount, (track + 1) * _lanes);
            for (var idx = track * _lanes; idx < end; idx++)
            {
                if (_laneSizes.TryGetValue(idx, out var size) && size > largest)
                {
                    largest = size;
                }
            }

            if (_tree!.SetSize(track, largest + _gap) != 0d)
            {
                changed = true;
            }
        }

        // The sizes of the items far from the rendered window are dropped; their tracks keep the size they got.
        if (_laneSizes.Count > SizeCacheCap)
        {
            foreach (var idx in _laneSizes.Keys.Where(k => k < _renderStart || k >= _renderEnd).ToArray())
            {
                _laneSizes.Remove(idx);
            }
        }

        return changed;
    }

    private void RecomputeRange()
    {
        if (_itemCount == 0 || _viewportSize <= 0)
        {
            _ratio = 1d;
            _realTotal = Math.Min(GetTotalSize(), MaxCssSize);
            int prevStart = _visibleStart, prevEnd = _visibleEnd;
            _visibleStart = _renderStart = 0;
            _visibleEnd = _renderEnd = Math.Min(_itemCount, _initialized ? 0 : EstimateInitialCount());
            _renderStartOffset = 0;
            _blockOffset = 0;
            // The first window, rendered before anything has been measured (and so all a prerendered or a static page
            // shows), pins the header of its first group the way the measured list does at the top, so the hand-over
            // moves nothing. A list that renders no item has no header to pin.
            if (_visibleEnd > 0)
            {
                UpdateSticky();
            }
            else
            {
                _stickyActiveIndex = -1;
            }
            NotifyEdgeStates();
            if (prevStart != _visibleStart || prevEnd != _visibleEnd)
            {
                NotifyRangeChanged();
            }
            return;
        }

        UpdateScale();

        var viewport = _viewportSize;
        var offset = Math.Clamp(_scrollOffset, 0, MaxScrollOffset);

        // The part of the viewport the items can take: less what comes before them (a header, or the page above a list
        // that scrolls with the page) while that is in view, so a list mostly out of view renders only what shows.
        var end = Math.Max(offset, Math.Min(offset + viewport, _scrollOffset + viewport));

        var startTrack = FindTrackAtOffset(offset);
        // A track starting exactly at the far edge of the viewport is not in view.
        var endTrack = FindTrackAtOffset(Math.Max(offset, end - 0.01)) + 1;

        var newVisibleStart = Math.Min(startTrack * _lanes, _itemCount);
        var newRenderStart = Math.Max(0, startTrack - Math.Min(Overscan, MaxRenderedItems / _lanes)) * _lanes;
        var newRenderEnd = (int)Math.Min(_itemCount, Math.Min(((long)endTrack + Overscan) * _lanes, (long)newVisibleStart + MaxRenderedItems));
        var newVisibleEnd = Math.Min(Math.Min(endTrack * _lanes, _itemCount), newRenderEnd);

        var rangeChanged = newVisibleStart != _visibleStart || newVisibleEnd != _visibleEnd;

        _visibleStart = newVisibleStart;
        _visibleEnd = newVisibleEnd;
        _renderStart = newRenderStart;
        _renderEnd = newRenderEnd;
        _renderStartOffset = GetItemOffset(_renderStart);

        // Unscaled, the block sits at the exact offset of its first item. Scaled, the items keep their real
        // sizes, so the block is placed where the item at the virtual scroll offset meets the real one.
        _blockOffset = _ratio <= 1d
            ? _renderStartOffset
            : Math.Clamp(_realScrollOffset, 0, Math.Max(0, _realTotal - viewport)) + (_renderStartOffset - offset);

        if (ItemKey is not null && _itemList is not null && (uint)_visibleStart < (uint)_itemList.Count)
        {
            _anchorIndex = _visibleStart;
            _anchorKey = ItemKey(_itemList[_visibleStart]);
        }

        UpdateSticky();
        CheckEdgesReached();
        NotifyEdgeStates();

        if (rangeChanged)
        {
            NotifyRangeChanged();
        }
    }

    private void UpdateSticky()
    {
        if (_stickyIndices is null || _stickyIndices.Count == 0)
        {
            _stickyActiveIndex = -1;
            return;
        }

        // Greatest sticky index that starts at or before the first visible item.
        var active = -1;
        int lo = 0, hi = _stickyIndices.Count - 1;
        while (lo <= hi)
        {
            var mid = (lo + hi) >> 1;
            if (_stickyIndices[mid] <= _visibleStart)
            {
                active = _stickyIndices[mid];
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        _stickyActiveIndex = active;
        if (active < 0) return;

        // The smallest sticky index after the active one; the browser uses its offset
        // to push the pinned header out as the next group header approaches.
        int l = 0, h = _stickyIndices.Count - 1, next = -1;
        while (l <= h)
        {
            var mid = (l + h) >> 1;
            if (_stickyIndices[mid] > active)
            {
                next = _stickyIndices[mid];
                h = mid - 1;
            }
            else
            {
                l = mid + 1;
            }
        }

        // The real position of the next header within the spacer, the way the rendered block places it.
        _stickyNextOffset = next >= 0 ? _blockOffset + (GetItemOffset(next) - _renderStartOffset) : -1;
    }

    // In real px, since a scaled list (_ratio > 1) turns one real pixel of the browser's rounding into _ratio virtual ones.
    private bool IsNearEnd() => RealFromVirtual(GetTotalSize() - (_scrollOffset + _viewportSize)) <= 4d;

    private void CheckEdgesReached()
    {
        if (IsDisposing || _itemCount == 0) return;

        var threshold = Threshold;

        var atEnd = _visibleEnd >= _itemCount - threshold;
        if (OnEndReached.HasDelegate && atEnd && (_wasAtEnd is false || _lastEndReachedCount != _itemCount))
        {
            _lastEndReachedCount = _itemCount;
            _ = ObserveCallbackAsync(OnEndReached.InvokeAsync());
        }
        _wasAtEnd = atEnd;

        // Not fired for the initial position; fired again when items get prepended while still at the start (so a
        // batch too small to leave the threshold does not stall the history loading). An append changes the count
        // too, so a prepend is told apart by the first item no longer being the one it was.
        var atStart = _visibleStart <= threshold;
        if (atStart && (_initialScrollDone is false || OnStartReached.HasDelegate))
        {
            var first = GetItemIdentityAt(0);
            // An unknown identity (an item not loaded yet, or one without a key) never counts as a prepend.
            var prepended = _lastStartReachedCount != _itemCount && first is not null && _startReachedItem is not null && Equals(first, _startReachedItem) is false;
            if (_initialScrollDone is false || _wasAtStart is false || prepended)
            {
                _lastStartReachedCount = _itemCount;
                _startReachedItem = first;
                if (_initialScrollDone)
                {
                    _ = ObserveCallbackAsync(OnStartReached.InvokeAsync());
                }
            }
            else
            {
                _startReachedItem ??= first; // the first item may have only got loaded since
            }
        }
        _wasAtStart = atStart;
    }

    // Reports the viewport arriving at or leaving either edge, once the list has taken its initial position: before it, a
    // Reversed list (or one opened at InitialIndex) would report the start it is about to leave. The edges are the ones
    // ScrollToStartAsync / ScrollToEndAsync go to, the HeaderTemplate and FooterTemplate included; a list an ancestor
    // scrolls counts as at its start while the viewport is still before it, and at its end once past it.
    private void NotifyEdgeStates()
    {
        if (IsDisposing || _initialized is false || _initialScrollDone is false) return;

        bool atStart, atEnd;
        if (_itemCount == 0)
        {
            // A list that has emptied has nothing left to scroll to.
            atStart = atEnd = true;
        }
        else
        {
            if (_viewportSize <= 0) return;

            // In real px, like the edges: the virtual offset is negative while the content before the items is in view.
            atStart = RealFromVirtual(_scrollOffset) <= 0.5 - _edgeHead;
            // A Reversed list pinned to its end stays there while the measurements of its newest items settle.
            atEnd = (Reversed && _stickToEnd) || RealFromVirtual(GetTotalSize() - (_scrollOffset + _viewportSize)) <= 4d - _edgeTail;
        }

        // A state is only taken as reported once a handler got it, so one attached later still learns where the list is.
        if (OnAtStartChanged.HasDelegate is false)
        {
            _reportedAtStart = null;
        }
        else if (atStart != _reportedAtStart)
        {
            _reportedAtStart = atStart;
            _ = ObserveCallbackAsync(OnAtStartChanged.InvokeAsync(atStart));
        }

        if (OnAtEndChanged.HasDelegate is false)
        {
            _reportedAtEnd = null;
        }
        else if (atEnd != _reportedAtEnd)
        {
            _reportedAtEnd = atEnd;
            _ = ObserveCallbackAsync(OnAtEndChanged.InvokeAsync(atEnd));
        }
    }

    // What tells the item at an index apart from others: its ItemKey or, without one, the item itself; null while it is not loaded.
    private object? GetItemIdentityAt(int index) => TryGetItem(index, out var item) ? (ItemKey is null ? item : ItemKey(item)) : null;

    private void NotifyRangeChanged()
    {
        if (IsDisposing || OnVisibleRangeChanged.HasDelegate is false) return;

        _ = ObserveCallbackAsync(OnVisibleRangeChanged.InvokeAsync((_visibleStart, _visibleEnd)));
    }

    // These callbacks fire from synchronous recompute paths, so their tasks cannot be awaited
    // in place; observing them surfaces consumer handler failures through the renderer instead
    // of silently swallowing them.
    private async Task ObserveCallbackAsync(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception ex)
        {
            // The renderer throws an exception of its own over a component it no longer has.
            if (IsDisposing is false) await DispatchExceptionAsync(ex);
        }
    }

    private double ResolveAutoAlignment(int index)
    {
        var offset = GetItemOffset(index);
        var size = GetItemSize(index);
        var inset = GetStickyInset(index);

        if (offset - inset < _scrollOffset)
        {
            return offset - inset; // above the viewport (or under the pinned sticky item) -> align to start
        }

        if (offset + size > _scrollOffset + _viewportSize)
        {
            return offset - (_viewportSize - size); // below the viewport -> align to end
        }

        return _scrollOffset; // already visible -> no change
    }

    // The room the pinned sticky item takes at the leading edge while the item at the index is the first in view: the
    // size of the sticky item of its group, unless it is a sticky item itself (which is then the one pinned, in its place).
    // An item scrolled to the start is placed below it, rather than under it where it (and its focus) would be hidden.
    private double GetStickyInset(int index)
    {
        if (_stickyIndices is null || _stickyIndices.Count == 0) return 0;

        var position = _stickyIndices.BinarySearch(index);
        if (position >= 0) return 0;

        var group = ~position - 1;
        return group >= 0 ? GetItemSize(_stickyIndices[group]) : 0;
    }

    private string GetSpacerStyle()
    {
        var total = FormatCssValue(AwaitsFirstWindow() ? GetTrackOffset(TrackCount(EstimateInitialCount())) - _gap : _realTotal);
        return Horizontal ? $"width:{total}px" : $"height:{total}px";
    }

    // The rendered items live inside a block placed at the (real) offset of the first rendered item; the items
    // themselves are positioned relative to the block in exact (unscaled) pixels. Horizontal lists use the
    // logical inline-start inset so they lay out from the right in RTL.
    private string GetBlockStyle()
    {
        var offset = FormatCssValue(_blockOffset);
        return Horizontal ? $"inset-inline-start:{offset}px" : $"transform:translateY({offset}px)";
    }

    private string GetItemStyle(int index)
    {
        var relative = GetItemOffset(index) - _renderStartOffset;
        if (_ratio > 1d && (index < _renderStart || index >= _renderEnd))
        {
            // A scaled spacer is shorter than the items it stands for, so the kept focused item (see GetRenderedIndices)
            // is held inside it, where it cannot stretch the scroll range.
            relative = Math.Clamp(relative, -_blockOffset, Math.Max(-_blockOffset, _realTotal - _blockOffset - GetItemSize(index)));
        }

        var offset = FormatCssValue(relative);
        // In fixed mode pin the size so each item exactly fills its slot.
        var style = Horizontal
            ? (Dynamic ? $"inset-inline-start:{offset}px" : $"inset-inline-start:{offset}px;width:{FormatCssValue(FixedSize)}px")
            : (Dynamic ? $"transform:translateY({offset}px)" : $"transform:translateY({offset}px);height:{FormatCssValue(FixedSize)}px");

        if (_lanes == 1) return style;

        // Each lane is an equal share of the cross axis (less the gaps between the lanes), taken by calc so the shares
        // add up to the whole exactly.
        var lane = index % _lanes;
        string share, start;
        if (_gap > 0)
        {
            var lanesSpace = $"(100% - {FormatCssValue((_lanes - 1) * _gap)}px) / {_lanes}";
            share = $"calc({lanesSpace})";
            start = $"calc({lanesSpace} * {lane} + {FormatCssValue(lane * _gap)}px)";
        }
        else
        {
            share = $"calc(100% / {_lanes})";
            start = $"calc(100% / {_lanes} * {lane})";
        }

        return Horizontal
            ? $"{style};inset-block-start:{start};height:{share}"
            : $"{style};inset-inline-start:{start};width:{share}";
    }

    // The rendered window, plus the active (roving tabindex) item when it has scrolled out of it: removing the item
    // that has the focus would drop the focus to the page, and a list whose tab stop is gone would be entered at its
    // start rather than at the item the user left. Kept in index order, so the keyed diff never has to move it.
    private IEnumerable<int> GetRenderedIndices()
    {
        if (AwaitsFirstWindow())
        {
            var count = EstimateInitialCount();
            for (var i = 0; i < count; i++)
            {
                yield return i;
            }

            yield break;
        }

        var kept = _activeIndex >= 0 && _activeIndex < _itemCount && (_activeIndex < _renderStart || _activeIndex >= _renderEnd) && TryGetItem(_activeIndex, out _)
            ? _activeIndex
            : -1;

        if (kept >= 0 && kept < _renderStart) yield return kept;

        for (var i = _renderStart; i < _renderEnd; i++)
        {
            yield return i;
        }

        if (kept >= _renderEnd) yield return kept;
    }

    private RenderFragment? RenderItem(TItem item, int index)
    {
        if (IndexedItemTemplate is not null) return IndexedItemTemplate(new BitVirtualizeItemContext<TItem>(item, index));

        return (ItemTemplate ?? ChildContent)?.Invoke(item);
    }

    // The pinned header is positioned by CSS position:sticky (so it never lags behind the scroll);
    // this style only pins its size in fixed mode. The push-out transform is applied in the browser.
    private string GetStickyStyle() =>
        Dynamic ? string.Empty : Horizontal ? $"width:{FormatCssValue(FixedSize)}px" : $"height:{FormatCssValue(FixedSize)}px";

    // The root leaves the tab order only while the roving (tabindex=0) item is actually rendered (a loaded one always is, in
    // the window or kept outside it; a placeholder takes no focus), so the list always stays reachable with the Tab key.
    private string GetRootTabIndex() => IsActiveRendered() ? "-1" : (TabIndex ?? "0");

    private bool IsActiveRendered() =>
        _activeIndex >= 0 && _activeIndex < _itemCount && ShowsSpacer() && TryGetItem(_activeIndex, out _);

    private static string FormatCssValue(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string? GetAttributeText(IReadOnlyDictionary<string, object>? attributes, string name) =>
        attributes is not null && attributes.TryGetValue(name, out var value) ? value?.ToString() : null;



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;

        // Tear the browser side down first, so it cannot call into an already released reference.
        try
        {
            await _js.BitVirtualizeDispose(UniqueId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        _dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }



    // The @key of a row that has no identity of its own (a placeholder, or an item whose ItemKey is null).
    private readonly record struct IndexKey(int Index);
}
