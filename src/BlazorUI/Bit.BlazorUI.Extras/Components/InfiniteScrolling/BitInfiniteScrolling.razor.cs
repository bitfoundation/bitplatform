using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// BitInfiniteScrolling is a container that enables scrolling through a list of items infinitely as long as
/// there are items to fetch and render. It loads the next page through an items provider as soon as the
/// sentinel element at the end of the list enters the scroll viewport, and it ships with loading, empty, end
/// and error states, a manual (Load more) mode that can also take over after a few automatic pages, a reversed
/// (chat) mode that keeps the scroll position stable while older items get prepended, and a horizontal mode.
/// The loaded items can be capped, keyed, driven from code and reset from a key.
/// </summary>
/// <remarks>
/// A list that is not given a height does not clip anything, so it loads as the page scrolls rather than all at
/// once. The Feed mode renders it as a WAI-ARIA feed of focusable articles.
/// <br />
/// What its states look like is set through the public <c>--bit-InfiniteScrolling-*</c> CSS variables, which
/// inherit: the status blocks (<c>--bit-InfiniteScrolling-status-color</c>, <c>-status-font-size</c>,
/// <c>-status-padding</c>, <c>-status-gap</c>, <c>-status-text-align</c>), the error
/// (<c>--bit-InfiniteScrolling-error-color</c>), the loading spinner (<c>--bit-InfiniteScrolling-spinner-size</c>,
/// <c>-spinner-color</c>, <c>-spinner-track-color</c>), the Load more / Retry button
/// (<c>--bit-InfiniteScrolling-button-color</c>, <c>-button-hover-color</c>, <c>-button-background</c>,
/// <c>-button-hover-background</c>, <c>-button-radius</c>, <c>-button-padding</c>) and the focus indicator of a
/// feed's articles (<c>--bit-InfiniteScrolling-item-focus-color</c>).
/// </remarks>
public partial class BitInfiniteScrolling<TItem> : BitComponentBase
{
    // How long a load waits for the provider call it replaced to end. A provider that passes the token on ends within it,
    // so the two never overlap (a DbContext they share takes one query at a time); one that ignores the token must not
    // hold the new page back for as long as the old one takes.
    private const int CanceledCallGraceMs = 250;

    // How many resets a changed key may bring before the dispatcher is given back (see IsResetLoop).
    private const int MaxResetsPerTurn = 10;

    private List<TItem> _items = [];

    // Bumped whenever what the items' template shows may have changed: the page gave the list its parameters again, or
    // the items were replaced. The renders of the list's own - a page that starts loading or has arrived - leave the items
    // already drawn alone where they are gated (see ItemFragment).
    private int _itemsVersion;
    private bool? _gatesItems;

    private Exception? _error;
    private bool _hasMore = true;
    private bool _endedByCap;
    private bool _retrying;
    private int? _totalCount;
    private bool _initialized;
    private bool _awaitsTakeOver;
    private int _loadVersion;
    private object? _resetKey;
    private readonly BitItemKeys _itemKeys = new();
    // The parameter pass that belongs to the initialization has not run yet (see OnParametersSetAsync).
    private bool _awaitsFirstPass;
    private int _resetsInTurn;
    private bool _resetLoopReported;
    // Bumped by each refresh, which is what tells the list a load was started on from the one it returns to.
    private int _refreshes;
    // The end of the data was reached and OnEnd has not been told yet.
    private bool _endPending;
    // A load was asked for while the list was disabled, so nothing will ask for it again once it is enabled.
    private bool _loadDeclined;
    private bool _pendingScrollAdjust;
    // A page that landed watches the sentinel again only once it is on the screen (see OnAfterRenderAsync).
    private bool _pendingReobserve;
    private bool _pendingScrollToEnd;
    // The scroll correction the sentinel must stay unobserved for, from the page that needs it until it is done; zero for
    // none. A number rather than a flag, so the end of one is not taken for the end of a later one.
    private int _awaitedScroll;
    private int _scrollCorrections;
    private bool _initialScrollDone;
    private int _lastLoadedCount;
    private int _loadedPages;
    private int? _pendingFocusIndex;
    private string? _jsSetupKey;
    private CancellationTokenSource? _cts;
    // Completes with the running load: true once it is over, false when it was dropped for another one (or for none).
    private TaskCompletionSource<bool>? _landing;
    // The last call of the items provider, which outlives its load when that was dropped.
    private Task? _providerCall;
    // Set for the code that runs as part of a call of the items provider, the renders it asks for included.
    private readonly AsyncLocal<ProviderCall?> _callScope = new();
    private ElementReference _lastElementRef = default!;
    private BitInfiniteScrollingItemsProvider<TItem>? _itemsProvider;
    private DotNetObjectReference<BitInfiniteScrolling<TItem>>? _dotnetObj;



    private bool _isLoading => _cts is not null;

    private bool _isInsideProvider => _callScope.Value is { Ended: false };

    // The cap never goes below zero: a negative one means the very same thing as a cap of zero - nothing may
    // be loaded - while the surplus computed from it would come out positive over an empty list and hand
    // RemoveRange a range that does not exist.
    private int? _maxItems => MaxItems is null ? null : Math.Max(0, MaxItems.Value);

    // The sentinel is only worth observing while another page can actually arrive: a failed load waits for a
    // retry, the manual mode waits for the button, and a disabled component (or one with no provider) loads
    // nothing at all. Observing it in any of those states would make the browser ask for a page that the
    // component immediately declines, over and over.
    private bool _canAutoLoad => Disabled is false && ItemsProvider is not null && _isManual is false && _hasMore && _error is null;

    // The manual mode, or the automatic one that has used up the pages it may load on its own.
    private bool _isManual => Manual || (AutoLoadLimit is int limit && _loadedPages >= Math.Max(0, limit));

    // The first page is fetched once the list is interactive (by the observer, or by the first render of the manual
    // mode), which a prerender or a static SSR page never gets to, and Preload is the one opt-in for fetching it on the
    // server. Until it is under way such a list is shown as loading it, rather than as a blank box that flashes into
    // the loading state as soon as the page turns interactive - and so is the interactive render that replaces it, so
    // nothing on screen changes. A list that was never prerendered is left as it was: its observer may well not fire
    // yet (a list below the fold), and a loader shown until it does would announce a load that is not happening.
    private bool _awaitsFirstLoad => _awaitsTakeOver && _initialized is false && _isLoading is false && _error is null
                                     && _items.Count == 0 && Disabled is false && ItemsProvider is not null;

    private bool _showLoading => _isLoading || _awaitsFirstLoad;

    private bool _showEmpty => _initialized && _isLoading is false && _error is null && _items.Count == 0;

    private bool _showEnd => _initialized && _isLoading is false && _error is null && _hasMore is false && _items.Count > 0
                             && (EndTemplate is not null || EndMessage.HasValue());

    // The button loads the next page in manual mode and retries the page that failed in any mode. It stays in
    // the DOM (marked aria-disabled) while the load it started runs, rather than vanishing under the keyboard
    // focus that pressed it and dropping that focus back to the top of the page.
    private bool _showButton => Disabled is false && (_error is not null || _retrying || (_isManual && _hasMore && _initialized));

    // The label of that button, which keeps saying "retry" for as long as the retry it started is running.
    private string? _buttonText => (_error is not null || _retrying) ? RetryText : LoadMoreText;

    // A root that is given a name becomes the group the name is for, since ARIA prohibits naming an element of no
    // role of its own (a generic) and the name would go unannounced. The AriaLabel of a feed names the box of the
    // feed role inside the root instead, so only a name written as a plain attribute makes a feed's root a group.
    private string? _Role => (AriaLabel.HasValue() && Feed is false)
                             || GetSplattedAttribute("aria-label").HasValue()
                             || GetSplattedAttribute("aria-labelledby").HasValue() ? "group" : null;

    // The tab index the page gave the list - its TabIndex, or a tabindex written as a plain attribute, which the one
    // written after the splatted attributes would otherwise replace - and none otherwise.
    private string? _TabIndex => TabIndex ?? GetSplattedAttribute("tabindex");

    // Who decides whether the root is a tab stop. A list that scrolls its own content is one of its own while that
    // content overflows it, unless the page says otherwise: a keyboard can scroll a box only once it is in it
    // (WCAG 2.1.1), and items of plain text bring no focusable element in for it to start from. Whether it overflows
    // is a measurement, so the script makes it a tab stop ("auto") - a list of no height grows with its items, the
    // page scrolls it, and it would be a silent stop that scrolls nothing. A tab index of the page's own is the
    // page's ("page"). A feed is reached through its articles, each a tab stop already, and a list that hands its
    // scrolling to another element (ScrollerSelector) has nothing of its own to scroll ("none").
    private string _tabStopMode => TabIndex is not null || HasSplattedAttribute("tabindex") ? "page"
                                   : ScrollerSelector.HasNoValue() && Feed is false ? "auto"
                                   : "none";

    // The size of the set the articles of a feed belong to: what the provider reported, the loaded items once
    // nothing more can arrive, and -1 (unknown) until then.
    private int _feedSetSize => _totalCount ?? (_hasMore ? -1 : _items.Count);

    // A reversed list holds the newest items of its source, so once its size is known the first loaded item is
    // that many positions into it rather than the first one.
    private int _feedPositionOffset => Reversed && _totalCount is int total ? Math.Max(0, total - _items.Count) : 0;



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private IServiceProvider _services { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the infinite scrolling component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings (the texts of a localized app, above all)
    /// to be applied to multiple infinite scrolling components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitInfiniteScrollingParams.ParamName)]
    public BitInfiniteScrollingParams? CascadingParameters { get; set; }



    /// <summary>
    /// The number of the pages the list loads on its own, as its end comes into view, before it switches to the
    /// Load more button of the manual mode. Leaving it null keeps the loading automatic for good.
    /// </summary>
    /// <remarks>
    /// An endless list keeps whatever follows it (the footer of a page, above all) out of reach, so a few automatic
    /// pages followed by an explicit button is the usual compromise. The count starts over with every refresh.
    /// </remarks>
    [Parameter] public int? AutoLoadLimit { get; set; }

    /// <summary>
    /// The custom template to render each item.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the component.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitInfiniteScrollingClassStyles? Classes { get; set; }

    /// <summary>
    /// The custom template to render when there is no item available.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// The message to render when there is no item available and no EmptyTemplate is provided. Default:
    /// <see cref="BitStrings.NoItemsFound"/>.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// The message to render after the last page, when there is no more item to fetch.
    /// Nothing is rendered while both this parameter and the EndTemplate are empty.
    /// </summary>
    [Parameter] public string? EndMessage { get; set; }

    /// <summary>
    /// The custom template to render after the last page, when there is no more item to fetch.
    /// </summary>
    [Parameter] public RenderFragment? EndTemplate { get; set; }

    /// <summary>
    /// The message to render when the items provider throws and no ErrorTemplate is provided.
    /// With an ErrorTemplate it is what screen readers are told instead.
    /// </summary>
    [Parameter] public string ErrorMessage { get; set; } = "Failed to load the items.";

    /// <summary>
    /// The custom template to render when the items provider throws, receiving the thrown exception as its context.
    /// Providing this template replaces the default error message and its retry button, so the template itself
    /// should offer a way to call the RefreshDataAsync or LoadMoreAsync methods of the component.
    /// </summary>
    [Parameter] public RenderFragment<Exception>? ErrorTemplate { get; set; }

    /// <summary>
    /// Renders the list as a WAI-ARIA feed: every item is wrapped in a focusable article that carries its position in
    /// the set (aria-posinset / aria-setsize), inside a box of the feed role that the AriaLabel names. Page Down and
    /// Page Up move the focus to the next and the previous article, and Ctrl+End / Ctrl+Home move it out of the feed,
    /// to the first focusable element after or before it.
    /// </summary>
    /// <remarks>
    /// A feed owns nothing but its articles, so the box of the feed role holds them alone and the status blocks and
    /// the button stay beside it, inside the root. The articles are laid out as blocks (flex items of a row in the
    /// horizontal mode), so each one is a box of its own: style it through Classes.Item / Styles.Item. A page loaded
    /// from the built-in button moves the focus to its first article, so a keyboard user carries on reading where the
    /// new items start.
    /// </remarks>
    [Parameter] public bool Feed { get; set; }

    /// <summary>
    /// Lays the list out along the horizontal axis, so the pages are fetched while scrolling sideways and
    /// every scroll operation of the component works on the horizontal axis of its scroll container.
    /// </summary>
    /// <remarks>
    /// The root element becomes a flex row in this mode and the sentinel element is given a width instead of
    /// a height, which is what the LastElementWidth parameter sizes.
    /// </remarks>
    [Parameter, ResetClassBuilder] public bool Horizontal { get; set; }

    /// <summary>
    /// The function that returns the accessible name of the article of each item in the Feed mode, which is what
    /// a screen reader announces as the focus lands on it (the title of a post, the name of a product).
    /// </summary>
    /// <remarks>
    /// Without one an article is announced by its whole content. It has no effect outside the Feed mode.
    /// </remarks>
    [Parameter] public Func<TItem, string?>? ItemAriaLabel { get; set; }

    /// <summary>
    /// The function that returns a stable key for each item, which is rendered as the @key of that item.
    /// A keyed item is matched by its key instead of by its position, so a page prepended above the rendered
    /// items inserts new nodes rather than rewriting the content of every node below it.
    /// </summary>
    /// <remarks>
    /// Each item gets a wrapper element to carry the key, which is laid out with display:contents so it adds
    /// nothing to the layout. The keys should be unique among the loaded items; an item that comes twice is
    /// rendered twice.
    /// </remarks>
    [Parameter] public Func<TItem, object>? ItemKey { get; set; }

    /// <summary>
    /// The item provider function that will be called when scrolling ends.
    /// </summary>
    [Parameter] public BitInfiniteScrollingItemsProvider<TItem>? ItemsProvider { get; set; }

    /// <summary>
    /// Alias for ChildContent.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// The CSS class of the last element that triggers the loading.
    /// </summary>
    [Parameter] public string? LastElementClass { get; set; }

    /// <summary>
    /// The height of the last element that triggers the loading.
    /// </summary>
    [Parameter] public string? LastElementHeight { get; set; }

    /// <summary>
    /// The CSS style of the last element that triggers the loading.
    /// </summary>
    [Parameter] public string? LastElementStyle { get; set; }

    /// <summary>
    /// The width of the last element that triggers the loading, which is the size along the scroll axis in
    /// the horizontal mode.
    /// </summary>
    [Parameter] public string? LastElementWidth { get; set; }

    /// <summary>
    /// The message the live region announces to screen readers after each page is loaded, formatted with the
    /// number of the items that page brought ({0}) and the number of all the loaded items ({1}), such as
    /// "{0} more items loaded". Nothing is announced for a loaded page while it is empty.
    /// </summary>
    [Parameter] public string? LoadedMessage { get; set; }

    /// <summary>
    /// The message to render while loading the new items and no LoadingTemplate is provided.
    /// </summary>
    [Parameter] public string LoadingMessage { get; set; } = "Loading...";

    /// <summary>
    /// The custom template to render while loading the new items, and until the first page is fetched.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// The custom template of the button that loads the next page in the manual mode and retries a failed load.
    /// </summary>
    [Parameter] public RenderFragment? LoadMoreTemplate { get; set; }

    /// <summary>
    /// The text of the button that loads the next page in the manual mode.
    /// </summary>
    [Parameter] public string LoadMoreText { get; set; } = "Load more";

    /// <summary>
    /// Replaces the automatic loading with an explicit button, so each page is fetched only when the user asks for it.
    /// This is the accessible fallback of an infinite list, and it also keeps the footer of a page reachable.
    /// </summary>
    [Parameter] public bool Manual { get; set; }

    /// <summary>
    /// The maximum number of items to load. The component stops fetching new pages as soon as the number of
    /// the loaded items reaches this value, and the last page it requests is narrowed down to what is still
    /// missing, so the list never grows beyond the cap.
    /// </summary>
    /// <remarks>
    /// Every item that is loaded stays in the page, so a list that can go on for thousands of them gets heavier with each
    /// page: give it a cap, or show the items with a BitVirtualize instead.
    /// </remarks>
    [Parameter] public int? MaxItems { get; set; }

    /// <summary>
    /// The callback that is invoked when the last page is loaded and there is no more item to fetch.
    /// </summary>
    [Parameter] public EventCallback OnEnd { get; set; }

    /// <summary>
    /// The callback that is invoked when the items provider throws, receiving the thrown exception.
    /// </summary>
    [Parameter] public EventCallback<Exception> OnError { get; set; }

    /// <summary>
    /// The callback that is invoked after each successful load, receiving the newly loaded items of that page.
    /// </summary>
    [Parameter] public EventCallback<IReadOnlyList<TItem>> OnItemsLoaded { get; set; }

    /// <summary>
    /// The number of the items to request in each page, which is sent to the items provider as the Count of its request.
    /// A provider returning fewer items than this value is considered the last page, which saves the extra
    /// round trip an empty page would otherwise cost.
    /// </summary>
    [Parameter] public int PageSize { get; set; }

    /// <summary>
    /// Pre-loads the data at the initialization of the component. Useful in prerendering mode: the first page is then in
    /// the HTML of a prerendered (or statically rendered) page, which otherwise shows the loading state, since the items
    /// provider is not called on the server without it.
    /// </summary>
    [Parameter] public bool Preload { get; set; }

    /// <summary>
    /// An arbitrary value that resets the component whenever it changes: the loaded items are thrown away and
    /// the first page is fetched again from the items provider.
    /// </summary>
    /// <remarks>
    /// A provider written as a lambda that captures a filter hands over the same method on every render, so a
    /// changed filter cannot be detected from the delegate itself. Passing the filter (or anything derived
    /// from it) as this key is what tells the component that its data source now answers differently, so there is
    /// no need to call RefreshDataAsync as well.
    /// <br />
    /// The key is compared with Equals, and an array, a list or a tuple by its elements. Any other object that has no
    /// equality of its own is a changed key whenever it is another instance, so it must not be created anew on each
    /// render. A collection that is changed in place is still the same key.
    /// </remarks>
    [Parameter] public object? ResetKey { get; set; }

    /// <summary>
    /// The text of the button that retries the failed load.
    /// </summary>
    [Parameter] public string RetryText { get; set; } = "Retry";

    /// <summary>
    /// Prepends each loaded page before the already rendered items and moves the sentinel element to the top of
    /// the list, so scrolling up loads the older items of a chat or a log while the scroll position stays put.
    /// </summary>
    /// <remarks>
    /// The list starts out scrolled to its newest items, and the root element becomes a flex column in this
    /// mode, which is how the status blocks are moved above the items without a second copy of the markup.
    /// </remarks>
    [Parameter, ResetClassBuilder] public bool Reversed { get; set; }

    /// <summary>
    /// The rootMargin parameter of the IntersectionObserver, which grows (or shrinks) the area around the scroll
    /// viewport that the last element is checked against. A value like "200px" starts loading the next page 200
    /// pixels before the end of the list becomes visible.
    /// </summary>
    [Parameter] public string? RootMargin { get; set; }

    /// <summary>
    /// The CSS selector of the scroll container, by default the root element of the component is selected for this purpose.
    /// The "window", "document", "body" and "html" values all select the viewport of the page itself.
    /// </summary>
    [Parameter, ResetClassBuilder] public string? ScrollerSelector { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the component.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitInfiniteScrollingClassStyles? Styles { get; set; }

    /// <summary>
    /// The threshold parameter for the IntersectionObserver that specifies a ratio of intersection area to total bounding box area of the last element.
    /// It defaults to 0, which fires as soon as a single pixel of the last element shows up; a ratio only means
    /// something for a last element that was given a real size along the scroll axis.
    /// </summary>
    [Parameter] public decimal? Threshold { get; set; }



    /// <summary>
    /// The exception of the last failed load, or null while the last load succeeded.
    /// </summary>
    public Exception? Error => _error;

    /// <summary>
    /// Determines whether another page can still be fetched from the items provider.
    /// </summary>
    public bool HasMore => _hasMore;

    /// <summary>
    /// Determines whether a page is currently being fetched from the items provider.
    /// </summary>
    public bool IsLoading => _isLoading;

    /// <summary>
    /// The items loaded so far, in the order they are rendered.
    /// </summary>
    public IReadOnlyList<TItem> Items => _items;

    /// <summary>
    /// The total number of the items of the data source, as it was last reported by a
    /// <see cref="BitInfiniteScrollingItemsProviderResult{T}"/> returned from the items provider,
    /// or null while no provider result carried one.
    /// </summary>
    public int? TotalCount => _totalCount;



    /// <summary>
    /// Refreshes the items and re-renders them from scratch. It completes once the first page is there, even when that
    /// is the page of a later refresh (a changed ResetKey, for one) that took the place of this one.
    /// </summary>
    public async Task RefreshDataAsync()
    {
        if (await RefreshItemsAsync())
        {
            await JoinLoadAsync();
        }
    }

    // Reports what LoadMoreItemsAsync does.
    private async Task<bool> RefreshItemsAsync()
    {
        // The first page of a reversed list is drawn with the sentinel in view, ahead of the scroll that moves it out,
        // so a sentinel still observed then would ask for a second page nobody scrolled to. Not awaited before the
        // load: the calls reach the browser in order, so it is ahead of the render of the new page anyway.
        var unobserved = Reversed && _canAutoLoad ? UnobserveAsync() : Task.CompletedTask;

        var dropped = DetachLoad();

        _refreshes++;
        _items = [];
        _itemsVersion++;
        _error = null;
        _retrying = false;
        _hasMore = true;
        _endPending = false;
        _endedByCap = false;
        _totalCount = null;
        _lastLoadedCount = 0;
        _loadedPages = 0;
        _pendingFocusIndex = null;
        _initialized = false;
        _initialScrollDone = false;
        _pendingScrollAdjust = false;
        _pendingScrollToEnd = false;

        StateHasChanged();

        var replaced = await LoadMoreItemsAsync(dropped);

        await unobserved;

        return replaced;
    }

    /// <summary>
    /// Loads the next page of the items, the same way reaching the end of the list does.
    /// It is the way to load the next page in the manual mode, and to retry a failed load.
    /// </summary>
    /// <remarks>
    /// While a page is already being loaded it starts no other one, and completes once that page is there.
    /// </remarks>
    public async Task LoadMoreAsync()
    {
        if (await LoadMoreItemsAsync())
        {
            await JoinLoadAsync();
        }
    }

    /// <summary>
    /// Appends the provided items to the end of the already loaded items, without calling the items provider.
    /// Useful for pushing newly arrived items into the list.
    /// </summary>
    /// <remarks>
    /// The Skip of the next provider request is the number of the loaded items, so it grows along with what
    /// is pushed in here.
    /// </remarks>
    // A page may call it from anywhere - a timer, a hub's handler - so what it changes and renders runs on the
    // renderer's dispatcher; called from it (an event handler of the page), it runs inline.
    public Task AppendItemsAsync(IEnumerable<TItem> items) => InvokeAsync(() => AppendItemsCoreAsync(items));

    private async Task AppendItemsCoreAsync(IEnumerable<TItem> items)
    {
        if (items is null)
        {
            BitDiagnostics.ReportMisuse(_services, GetType(), $"{nameof(AppendItemsAsync)} was given no items; the list is left as it is.");
            return;
        }

        _items.AddRange(items);

        // The cap counts everything the list holds, whoever put it there, so the surplus is dropped from the
        // end that was just written and the items that were already on screen keep their place.
        TrimToMaxItems(fromStart: false);

        ResetLoadStateAfterEdit();

        var ended = CapHasMore();

        _initialized = true;

        StateHasChanged();

        await ReobserveAsync();

        if (ended)
        {
            await OnEnd.InvokeAsync();
        }
    }

    /// <summary>
    /// Prepends the provided items to the beginning of the already loaded items, without calling the items provider.
    /// The scroll position is kept stable, so the visible items do not jump away.
    /// </summary>
    /// <remarks>
    /// The Skip of the next provider request is the number of the loaded items, so it grows along with what
    /// is pushed in here.
    /// </remarks>
    // On the renderer's dispatcher, as AppendItemsAsync.
    public Task PrependItemsAsync(IEnumerable<TItem> items) => InvokeAsync(() => PrependItemsCoreAsync(items));

    private async Task PrependItemsCoreAsync(IEnumerable<TItem> items)
    {
        if (items is null)
        {
            BitDiagnostics.ReportMisuse(_services, GetType(), $"{nameof(PrependItemsAsync)} was given no items; the list is left as it is.");
            return;
        }

        var current = _items;

        await PrepareScrollAsync();

        // The list was refreshed or replaced in the meantime, and these items belong to what it held before.
        if (ReferenceEquals(current, _items) is false) return;

        _items.InsertRange(0, items);

        TrimToMaxItems(fromStart: true);

        ResetLoadStateAfterEdit();

        var ended = CapHasMore();

        _initialized = true;
        _pendingScrollAdjust = true;
        _awaitedScroll = ++_scrollCorrections;

        StateHasChanged();

        if (ended)
        {
            await OnEnd.InvokeAsync();
        }
    }

    /// <summary>
    /// Replaces every loaded item with the provided ones, without calling the items provider. It is the way to
    /// filter, sort, deduplicate or patch the loaded items in place, and to seed the list with items that were
    /// fetched elsewhere.
    /// </summary>
    /// <remarks>
    /// The Skip of the next provider request is the number of the loaded items, so a set that is shorter (or
    /// longer) than what was loaded moves the paging window along with it.
    /// </remarks>
    // On the renderer's dispatcher, as AppendItemsAsync.
    public Task SetItemsAsync(IEnumerable<TItem> items) => InvokeAsync(() => SetItemsCoreAsync(items));

    private async Task SetItemsCoreAsync(IEnumerable<TItem> items)
    {
        if (items is null)
        {
            BitDiagnostics.ReportMisuse(_services, GetType(), $"{nameof(SetItemsAsync)} was given no items; the list is left as it is.");
            return;
        }

        // Everything the list held is being replaced, so a page that is still on its way would land on top of
        // a set it knows nothing about.
        var dropped = DetachLoad();

        _items = [.. items];
        _itemsVersion++;

        TrimToMaxItems(fromStart: false);

        ResetLoadStateAfterEdit();

        var ended = CapHasMore();

        _initialized = true;

        StateHasChanged();

        dropped?.Cancel();

        await ReobserveAsync();

        if (ended)
        {
            await OnEnd.InvokeAsync();
        }
    }

    /// <summary>
    /// Removes the first occurrence of the provided item from the loaded items, and reports whether it was
    /// found. The list keeps loading from where it stopped.
    /// </summary>
    /// <remarks>
    /// The Skip of the next provider request is the number of the loaded items, so removing an item moves the
    /// paging window back by one. A data source that is paged by an index rather than by a cursor may hand
    /// over an item twice because of it.
    /// </remarks>
    public async Task<bool> RemoveItemAsync(TItem item)
    {
        if (_items.Remove(item) is false) return false;

        ResetLoadStateAfterEdit();

        StateHasChanged();

        await ReobserveAsync();

        return true;
    }

    /// <summary>
    /// Scrolls the scroll container to its top.
    /// </summary>
    public async Task ScrollToTopAsync(bool smooth = false)
    {
        if (IsRendered is false || IsDisposed) return;

        await _js.BitInfiniteScrollingScrollTo(UniqueId, false, smooth);
    }

    /// <summary>
    /// Scrolls the scroll container to its bottom. Useful in the reversed (chat) mode.
    /// </summary>
    public async Task ScrollToBottomAsync(bool smooth = false)
    {
        if (IsRendered is false || IsDisposed) return;

        await _js.BitInfiniteScrollingScrollTo(UniqueId, true, smooth);
    }

    /// <summary>
    /// Scrolls the scroll container to the provided offset, in pixels, along the scroll axis of the component.
    /// Together with GetScrollOffsetAsync it is what restores the position of a list the user is coming back to.
    /// </summary>
    public async Task ScrollToOffsetAsync(double offset, bool smooth = false)
    {
        if (IsRendered is false || IsDisposed) return;

        await _js.BitInfiniteScrollingScrollToOffset(UniqueId, offset, smooth);
    }

    /// <summary>
    /// Returns the current offset of the scroll container, in pixels, along the scroll axis of the component.
    /// </summary>
    public async Task<double> GetScrollOffsetAsync()
    {
        if (IsRendered is false || IsDisposed) return 0;

        return await _js.BitInfiniteScrollingGetScrollOffset(UniqueId);
    }



    // The built-in button is the one control the user operates, so a load it starts is remembered: that is
    // what keeps the button (and the focus on it) in place, and its label from flipping mid-flight.
    private async Task HandleLoadMoreClick()
    {
        // The button stays focusable (aria-disabled) while its page loads, so a click can still land on it then;
        // it must not flip the label of the retry in flight back to the load-more one.
        if (_isLoading) return;

        _retrying = _error is not null;

        var countBefore = _items.Count;
        var refreshesBefore = _refreshes;

        await LoadMoreItemsAsync();

        // The button sits after the items it loaded (before them in the reversed mode), so in a feed the focus is
        // moved onto the first of them: that is where the reading carries on. Not after a refresh in the meantime: the
        // items are then not what the click asked for, and the focus is wherever the user went on to (a filter box).
        if (Feed && _isLoading is false && _refreshes == refreshesBefore && _items.Count > countBefore)
        {
            _pendingFocusIndex = Reversed ? 0 : countBefore;
            StateHasChanged();
        }

        // A click that found nothing left to load leaves nothing to keep the button in place for either.
        if (_retrying && _isLoading is false)
        {
            _retrying = false;
            StateHasChanged();
        }
    }



    [JSInvokable("Load")]
    public async Task _LoadMoreItems()
    {
        // A page that still waits for its scroll correction may have been drawn with the sentinel in view, which is not
        // the user reaching the end of the list; the sentinel is observed again once the correction is done.
        if (IsDisposing || _awaitedScroll != 0) return;

        await LoadMoreItemsAsync();
    }



    protected override async Task OnInitializedAsync()
    {
        // Preload below reads the page size and the cap, which a BitParams may be the one to set.
        CascadingParameters?.UpdateParameters(this);

        // What the first load answers to, recorded before it starts: OnParametersSetAsync runs for the first time only
        // once the Preload below is over, so a change that comes in the meantime would have nothing to be compared with.
        _itemsProvider = ItemsProvider;
        _resetKey = ResetKey;

        _awaitsTakeOver = BitPrerender.IsHandOver(_services, IsStaticRender(_js));

        if (Preload)
        {
            await LoadMoreItemsAsync();
        }

        await base.OnInitializedAsync();

        _awaitsFirstPass = true;
    }

    protected override async Task OnParametersSetAsync()
    {
        // Before anything below reads the parameters it may fill in. A BitParams that has gone away takes what it
        // had cascaded with it, which the base class has already put back by now.
        CascadingParameters?.UpdateParameters(this);

        _itemsVersion++;

        // A parent that writes its provider as a lambda hands over a new delegate instance on every render,
        // so only a change of the underlying method counts as a new data source. Comparing the delegates
        // themselves would otherwise wipe the loaded items on every single render of the parent.
        var providerChanged = ReferenceEquals(ItemsProvider, _itemsProvider) is false
                              && ItemsProvider?.Method != _itemsProvider?.Method;

        // That same lambda keeps its method when what it captured changes, which is exactly the case the
        // reset key is for: the data source is the same delegate but it now answers differently.
        // The pass of the initialization itself brings no change - one that came while the Preload ran had a pass of its
        // own - but it is the first one to see a key that a derived list sets in its OnParametersSet.
        var keyChanged = _awaitsFirstPass is false && IsSameKey(ResetKey, _resetKey) is false;

        _awaitsFirstPass = false;
        _itemsProvider = ItemsProvider;
        _resetKey = ResetKey;

        // A provider that renders the page (a busy flag of its own) brings this pass itself. A key that is created anew on
        // each render would then drop the load it comes from, and so would the next one, without an item ever shown.
        if ((providerChanged || keyChanged) && _isInsideProvider is false && IsResetLoop() is false)
        {
            // A first load that is still running is one of the previous data source, so it is dropped the same way.
            if (_initialized || _isLoading || _items.Count > 0)
            {
                await RefreshItemsAsync();
            }
            else if (_isManual)
            {
                // Nothing was loaded yet and there is no observer to fire in the manual mode, so the first
                // page of the provider that just arrived is fetched the way the first render would have. Before
                // that render it is left to it, since a prerender must not call the provider without Preload.
                if (IsRendered)
                {
                    await LoadMoreItemsAsync();
                }
            }
            else
            {
                // A provider that arrives after the first render finds the sentinel unobserved, since there
                // was nothing to load it for.
                await ReobserveAsync();
            }
        }

        // The render that follows may not notice that the list was disabled at all, when it was only for a moment, so
        // the load that was turned down meanwhile is made up for here.
        if (_loadDeclined && Disabled is false && ItemsProvider is not null)
        {
            _loadDeclined = false;

            if (_isManual is false)
            {
                _pendingReobserve = true;
            }
            else if (IsRendered)
            {
                await LoadFirstManualPageAsync();
            }
        }

        await base.OnParametersSetAsync();
    }

    // A render that the provider asks for while another one is running is only queued, and runs outside of the provider's
    // call, so the check above does not see where it comes from. It runs before the dispatcher is given back though, and
    // nothing the user does can change the key more than once or twice in that time: many resets in one turn are a loop,
    // which would never end and take the whole app down.
    private bool IsResetLoop()
    {
        if (_resetsInTurn++ == 0)
        {
            _ = EndTurnAsync();
        }

        if (_resetsInTurn <= MaxResetsPerTurn) return false;

        if (_resetLoopReported is false)
        {
            _resetLoopReported = true;
            BitDiagnostics.ReportMisuse(_services, GetType(), $"{nameof(ResetKey)} (or {nameof(ItemsProvider)}) is a different one on each render, which reloads the list every time; pass a value that is equal to the previous one while nothing has changed.");
        }

        return true;

        async Task EndTurnAsync()
        {
            await Task.Yield();
            _resetsInTurn = 0;
        }
    }

    // A key put together in the markup (new[] { category, sort }) is another instance on each render, so the collections
    // are compared by what they hold. Only those that hold it: enumerating a query runs it, and a lazy one answers for the
    // previous key with what it would return now.
    private static bool IsSameKey(object? key, object? previous)
    {
        if (Equals(key, previous)) return true;

        if (key is null || previous is null || key.GetType() != previous.GetType()) return false;

        if (key is ITuple tuple && previous is ITuple previousTuple)
        {
            if (tuple.Length != previousTuple.Length) return false;

            for (var i = 0; i < tuple.Length; i++)
            {
                if (IsSameKey(tuple[i], previousTuple[i]) is false) return false;
            }

            return true;
        }

        if (key is not ICollection items || previous is not ICollection previousItems || items.Count != previousItems.Count) return false;

        var others = previousItems.GetEnumerator();

        foreach (var item in items)
        {
            if (others.MoveNext() is false || IsSameKey(item, others.Current) is false) return false;
        }

        return true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The observer is created once with its scroller, threshold and margin baked in, so a change of any of
        // them has to rebuild it rather than silently keep observing with the previous options.
        var setupKey = BuildJsSetupKey();
        var rebuild = firstRender is false && setupKey != _jsSetupKey;

        // Taken before anything is awaited: a page that lands during the interop calls below asks for a watch of its own,
        // which is for the render of that page to answer.
        var reobserve = _pendingReobserve;
        _pendingReobserve = false;

        if (firstRender)
        {
            _dotnetObj = DotNetObjectReference.Create(this);
            _jsSetupKey = setupKey;
            await SetupJsAsync();
            await LoadFirstManualPageAsync();
        }

        // A reversed list corrects its scroll position after the render that inserted the items, and only then
        // starts watching the sentinel again: the sentinel sits at the top, so observing it before the
        // correction would ask for the next page while it is still in view. The correction runs before a
        // rebuild, since the geometry recorded before the insertion lives in the instance a rebuild replaces -
        // and the page that uses up the AutoLoadLimit is one that both inserts items and rebuilds it. A rebuild
        // observes the sentinel itself, so it is not observed twice.
        if (_pendingScrollToEnd || _pendingScrollAdjust)
        {
            var toEnd = _pendingScrollToEnd;
            var correction = _awaitedScroll;

            _pendingScrollToEnd = false;
            _pendingScrollAdjust = false;

            await (toEnd ? ScrollToBottomAsync() : RestoreScrollAsync());

            // A later page may have brought a correction of its own by now, which is then the one to wait for.
            if (_awaitedScroll == correction)
            {
                _awaitedScroll = 0;
            }

            if (rebuild is false) await ReobserveAsync();
        }
        else if (reobserve && rebuild is false)
        {
            await ReobserveAsync();
        }

        if (rebuild)
        {
            _jsSetupKey = setupKey;
            await SetupJsAsync();
            await LoadFirstManualPageAsync();
        }

        if (_pendingFocusIndex is int focusIndex)
        {
            _pendingFocusIndex = null;

            if (IsDisposed is false)
            {
                // Focus is a courtesy: a circuit or runtime going away mid-call must not fail the render.
                try
                {
                    await _js.BitInfiniteScrollingFocusItem(UniqueId, focusIndex);
                }
                catch (JSDisconnectedException) { } // the circuit is gone along with the element to focus
                catch (OperationCanceledException) { } // the renderer is being torn down along with the component
                catch (ObjectDisposedException) { } // the JS runtime of a WebAssembly host may go first
            }
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
        parts.Add(Reversed, "bit-isc-rev");
        parts.Add(Horizontal, "bit-isc-hor");
        // A component that scrolls with something else must not clip (and scroll) its own content on top of it.
        parts.Add(ScrollerSelector.HasValue(), "bit-isc-ext");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }



    protected override string RootElementClass => "bit-isc";



    // Reports whether another load has taken the place of the one this call was made for - the one that was already
    // running, or the one that dropped it - which is what a caller who needs the page goes on to wait for.
    // The load a refresh has detached is canceled here, once the state is reset and the new load is in place: the code
    // that awaits it may resume right inside the cancellation, and has to find the list as it is from now on.
    private async Task<bool> LoadMoreItemsAsync(CancellationTokenSource? dropped = null)
    {
        // A load that is already running re-observes the sentinel when it finishes, so this call has nothing
        // left to arrange. IsDisposing rather than IsDisposed: the disposal cancels the running load as it starts, so
        // one that began while the script is being disposed would have nobody left to cancel it.
        if (IsDisposing || _isLoading)
        {
            dropped?.Cancel();
            return true;
        }

        if (ItemsProvider is null || Disabled)
        {
            _loadDeclined = true;
            dropped?.Cancel();
            return false;
        }

        if (_hasMore is false || IsMaxItemsReached())
        {
            // A list that can never load anything (a cap of zero, say) is still a list that has been through
            // its loading: leaving it uninitialized would hide the empty state along with the loading one.
            _endedByCap = _endedByCap || IsMaxItemsReached();
            _hasMore = false;
            _initialized = true;

            // The caller may well be the JS callback, which renders nothing of its own: without this the
            // empty state of a list that never gets to load anything would never reach the DOM.
            StateHasChanged();

            dropped?.Cancel();

            await UnobserveAsync();
            return false;
        }

        // Each load carries a version so that a refresh (or a disposal) that happens while the provider is
        // still running can tell the stale completion apart from the current one, instead of letting it
        // clear the state the newer load has already installed.
        var version = ++_loadVersion;
        var cts = new CancellationTokenSource();
        // Its awaiters go on after the page is rendered, not in the middle of what follows the load here.
        var landing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _cts = cts;
        _landing = landing;
        _loadDeclined = false;
        _error = null;
        _lastLoadedCount = 0;

        StateHasChanged();

        TItem[]? newItems = null;
        Exception? error = null;
        Task<IEnumerable<TItem>>? call = null;
        var scope = new ProviderCall();

        try
        {
            dropped?.Cancel();

            if (_providerCall is { IsCompleted: false } previousCall)
            {
                await Task.WhenAny(previousCall, Task.Delay(CanceledCallGraceMs, cts.Token));
            }

            if (version != _loadVersion || cts.IsCancellationRequested || IsDisposed) return true;

            // MaxItems narrows the page down to what is still allowed, so the provider is never asked for items
            // the component would have to throw away.
            var pageSize = Math.Max(0, PageSize);
            var requestCount = pageSize;
            if (_maxItems is int max)
            {
                var allowed = max - _items.Count;
                requestCount = requestCount == 0 ? allowed : Math.Min(requestCount, allowed);
            }

            var request = new BitInfiniteScrollingItemsProviderRequest(_items.Count, requestCount, cts.Token);

            _callScope.Value = scope;
            try
            {
                call = ItemsProvider(request).AsTask();
            }
            finally
            {
                _callScope.Value = null;
            }

            _providerCall = call;

            // A dropped load is over at once, even when its provider ignores the token: the script asks for no other page
            // until the one it asked for is answered.
            var result = await call.WaitAsync(cts.Token);

            if (version != _loadVersion || cts.IsCancellationRequested || IsDisposed) return true;

            // A provider that answers with a BitInfiniteScrollingItemsProviderResult says for itself where the
            // data ends and how much of it there is, which is what a cursor-paged source cannot express
            // through the size of the page it returns.
            var providerResult = result as BitInfiniteScrollingItemsProviderResult<TItem>;

            newItems = result as TItem[] ?? [.. result ?? []];

            if (providerResult?.TotalCount is not null)
            {
                _totalCount = providerResult.TotalCount;
            }

            if (newItems.Length == 0)
            {
                // The Skip of the next request is the number of the loaded items, so a page that carries none
                // cannot move the paging window along: a provider that still reports more would be asked for
                // the very same page as soon as the sentinel is observed again, and again after that.
                _hasMore = false;
            }
            else if (providerResult?.HasMore is bool providerHasMore)
            {
                _hasMore = providerHasMore;
            }
            else if (pageSize > 0 && newItems.Length < requestCount)
            {
                _hasMore = false;
            }

            if (newItems.Length > 0)
            {
                _lastLoadedCount = newItems.Length;
                _loadedPages++;

                if (Reversed && _initialScrollDone is false)
                {
                    // The sentinel of a reversed list sits at its top, which is exactly where a fresh scroll
                    // container starts out. Landing on the newest items (the way a chat opens) both shows the
                    // right end of the data and moves the sentinel out of view, so the next page waits for
                    // the user to scroll up instead of being requested immediately.
                    _initialScrollDone = true;
                    _pendingScrollToEnd = true;
                    _awaitedScroll = ++_scrollCorrections;
                    _items.InsertRange(0, newItems);
                }
                else if (Reversed)
                {
                    // Record the scroll geometry before the DOM grows at the top, so the correction that runs
                    // after the render can put the viewport back on the item the user was looking at.
                    await PrepareScrollAsync();

                    // The list may have been refreshed during that call, and the page is one of what it held before.
                    if (version != _loadVersion || IsDisposed) return true;

                    _pendingScrollAdjust = true;
                    _awaitedScroll = ++_scrollCorrections;
                    _items.InsertRange(0, newItems);
                }
                else
                {
                    _items.AddRange(newItems);
                }
            }

            // A provider that ignores the requested count can still overshoot the cap; the surplus is
            // dropped from the far end of the page that was just inserted, so the items that were already
            // on screen keep their place.
            TrimToMaxItems(fromStart: Reversed);

            if (IsMaxItemsReached())
            {
                _hasMore = false;
                _endedByCap = true;
            }

            _endPending = _hasMore is false;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            // The load was superseded by a refresh or by the disposal of the component.
        }
        catch (Exception ex)
        {
            if (version == _loadVersion)
            {
                _error = error = ex;
            }
        }
        finally
        {
            var landed = version == _loadVersion;

            if (landed)
            {
                _cts = null;
                _landing = null;
                _retrying = false;
                _initialized = true;
            }

            landing.SetResult(landed);

            _ = EndCallAsync(call, scope, cts);
        }

        if (version != _loadVersion || IsDisposed) return true;

        // Decided before the callbacks below: a page that lands while they run speaks for itself.
        var ended = _hasMore is false;

        if (error is null && _pendingScrollToEnd is false && _pendingScrollAdjust is false)
        {
            // Not from here: the interop call would reach the browser ahead of the render that puts the page on
            // the screen, and the observer would measure the list as it was - empty right after a refresh, with
            // its sentinel in view - and ask for a page the reader never scrolled to. It is asked for before the
            // render is: a WebAssembly renderer runs that render, and its OnAfterRenderAsync, inside the call.
            _pendingReobserve = true;
        }

        StateHasChanged();

        if (error is not null)
        {
            // A failed page keeps the sentinel unobserved, otherwise a server that is down turns the list
            // into a retry storm; the retry button (or LoadMoreAsync) is what resumes the loading.
            await UnobserveAsync();
            await OnError.InvokeAsync(error);
            return false;
        }

        if (newItems is { Length: > 0 })
        {
            await OnItemsLoaded.InvokeAsync(newItems);
        }

        // Not when the list was refreshed or reopened during the callback above, which took the end back.
        if (ended && _endPending)
        {
            _endPending = false;
            await OnEnd.InvokeAsync();
        }

        return false;
    }

    // Waits for the running load, and for the one that takes its place when it is dropped.
    private async Task JoinLoadAsync()
    {
        // Called from within the provider, it would wait for a page that only the return of this call can bring.
        if (_isInsideProvider) return;

        while (_landing is { } landing)
        {
            if (await landing.Task) return;
        }
    }

    // The token of a dropped load may still be in use inside the provider, and one whose source is disposed throws instead
    // of reporting the cancellation, so the source goes with the call. What the call of a dropped load ends with is
    // nobody's concern any more.
    private static async Task EndCallAsync(Task? call, ProviderCall scope, CancellationTokenSource cts)
    {
        try
        {
            if (call is not null) await call;
        }
        catch { }
        finally
        {
            // What the provider has started and left behind (a timer, a connection) still runs in its scope.
            scope.Ended = true;
            cts.Dispose();
        }
    }

    // What draws an item. Items the app's template puts components in are each drawn behind a gate: again only when it is
    // another item or what it shows may have changed (see _itemsVersion), not with each page that starts loading or has
    // arrived. The gate is a component per item, which costs far more than it saves on an item of elements and text, so
    // such an item is drawn in the list. Decided once, by the first item drawn: a gate added or taken away later would make
    // the components of every item anew.
    private RenderFragment ItemFragment(TItem item, RenderFragment<TItem> template)
    {
        _gatesItems ??= BitRenderFragments.RendersComponent(template(item));

        return _gatesItems is true ? GatedItem(item, template) : template(item);
    }

    // Apart from ItemFragment, which would otherwise allocate what this lambda captures for the items without a gate too.
    private RenderFragment GatedItem(TItem item, RenderFragment<TItem> template)
        => BitItemGate.Render(new BitItemState<TItem>(item, _itemsVersion), state => template(state.Item));

    private bool IsMaxItemsReached() => _maxItems is int max && _items.Count >= max;

    // The items were edited from the outside, so what the last provider call left behind no longer describes
    // the list: the announcement of its page must not be repeated when the end message comes or goes with the
    // edit, a stale error block (and the retry button with it) must not survive on top of items that are
    // already there, and a list that had stopped only because it was full has room for another page again as
    // soon as it is not. One that had reached the end of its data stays ended: what was edited here is not
    // what the provider still has.
    private void ResetLoadStateAfterEdit()
    {
        _error = null;
        _lastLoadedCount = 0;

        if (_endedByCap is false || IsMaxItemsReached()) return;

        _hasMore = true;
        _endPending = false;
        _endedByCap = false;
    }

    // A list that is full stops loading, and remembers that the cap - rather than the data - is what stopped
    // it. It reports whether this call is what ended it, which is what the OnEnd callback is told about.
    private bool CapHasMore()
    {
        if (_hasMore is false || IsMaxItemsReached() is false) return false;

        _hasMore = false;
        _endedByCap = true;

        return true;
    }

    // Takes the running load off the list and hands over its source, for the caller to cancel once the list is in its new
    // state (see LoadMoreItemsAsync). The load that owns the source is what disposes it.
    private CancellationTokenSource? DetachLoad()
    {
        var cts = _cts;

        _loadVersion++;
        _cts = null;
        _landing = null;
        _awaitedScroll = 0;

        return cts;
    }

    private void TrimToMaxItems(bool fromStart)
    {
        if (_maxItems is not int max || _items.Count <= max) return;

        var surplus = _items.Count - max;

        _items.RemoveRange(fromStart ? 0 : _items.Count - surplus, surplus);
    }

    private string BuildJsSetupKey() => $"{ScrollerSelector}|{Threshold}|{RootMargin}|{Reversed}|{Horizontal}|{_isManual}|{Disabled}|{Feed}|{_tabStopMode}";

    private async Task SetupJsAsync()
    {
        // IsDisposing rather than IsDisposed: the reference stays alive until the script is disposed, and a render
        // still finishing then must not set the observer up again behind the disposal's back.
        if (IsDisposing || _dotnetObj is null) return;

        // A pending scroll correction observes the sentinel itself once the scroll is where it belongs, so the
        // observer must not start out watching a sentinel that is still sitting in the viewport.
        // Neither must it while a page is on its way, which observes the sentinel once it has landed.
        var autoLoad = _canAutoLoad && _isLoading is false && _awaitedScroll == 0;

        await _js.BitInfiniteScrollingSetup(UniqueId, ScrollerSelector, RootElement, _lastElementRef,
                                            Threshold, RootMargin, Horizontal, autoLoad, Feed, _tabStopMode, _dotnetObj);
    }

    // In the automatic mode the first page arrives because the sentinel starts out visible; the manual mode has
    // no observer to fire, so its first page is fetched here and every next one by the button.
    private async Task LoadFirstManualPageAsync()
    {
        if (_isManual is false || _initialized || _isLoading || ItemsProvider is null) return;

        await LoadMoreItemsAsync();
    }

    private async Task ReobserveAsync()
    {
        if (IsRendered is false || IsDisposed) return;

        if (_canAutoLoad is false)
        {
            await UnobserveAsync();
            return;
        }

        // A running load, or a scroll correction that is still to come, observes the sentinel itself when it is done.
        if (_isLoading || _awaitedScroll != 0) return;

        await _js.BitInfiniteScrollingReobserve(UniqueId, _lastElementRef);
    }

    private async Task UnobserveAsync()
    {
        if (IsRendered is false || IsDisposed) return;

        await _js.BitInfiniteScrollingUnobserve(UniqueId);
    }

    private async Task PrepareScrollAsync()
    {
        if (IsRendered is false || IsDisposed) return;

        await _js.BitInfiniteScrollingPrepareScroll(UniqueId);
    }

    private async Task RestoreScrollAsync()
    {
        if (IsRendered is false || IsDisposed) return;

        await _js.BitInfiniteScrollingRestoreScroll(UniqueId);
    }

    private string GetLastElementStyle()
    {
        // The sentinel only exists to be watched: while it cannot trigger anything (loading, manual mode,
        // an error, or the end of the data) it is taken out of the layout so it neither adds height nor
        // keeps intersecting the viewport.
        if (_canAutoLoad is false || _isLoading) return "display:none";

        // The sentinel spans the cross axis of the list and is one pixel thick along the scroll axis, which
        // is the axis LastElementHeight (or, in the horizontal mode, LastElementWidth) thickens. Across a
        // horizontal row that cross size is left to the flex line to stretch: a percentage of the row, whose
        // own height is its content, would resolve to nothing and leave the observer an element with no area.
        var style = Horizontal
            ? $"width:{LastElementWidth ?? "1px"};height:{LastElementHeight ?? "auto"}"
            : $"height:{LastElementHeight ?? "1px"};width:{LastElementWidth ?? "100%"}";

        return JoinStyles(JoinStyles(style, LastElementStyle), Styles?.LastElement)!;
    }

    private string? GetLastElementClass() => JoinClasses(JoinClasses("bit-isc-lst", LastElementClass), Classes?.LastElement);

    private string? GetItemClass() => JoinClasses("bit-isc-art", Classes?.Item);

    private string? GetKeyedItemClass() => JoinClasses("bit-isc-itm", Classes?.Item);

    // What the live region announces. The default error has its own alert element, which is announced by being
    // inserted, so it is deliberately not repeated here; an ErrorTemplate replaces that element with markup of
    // its own, so the failure is announced from here instead. A page that just landed is announced along with
    // the end it may have reached, so neither one hides the other.
    private string? GetStatusMessage()
    {
        if (_isLoading) return LoadingMessage;

        if (_error is not null) return ErrorTemplate is null ? null : ErrorMessage;

        if (_showEmpty) return EmptyText ?? BitStrings.Current.NoItemsFound;

        var loaded = _lastLoadedCount > 0 && LoadedMessage.HasValue()
            ? FormatLoadedMessage(LoadedMessage!)
            : null;

        var end = _showEnd ? EndMessage : null;

        if (loaded is null) return end;

        return end.HasValue() ? $"{loaded} {end}" : loaded;
    }



    // A message that is not a valid format string (a stray brace, a third placeholder) is announced as written
    // rather than thrown out of the render.
    private string FormatLoadedMessage(string message)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, message, _lastLoadedCount, _items.Count);
        }
        catch (FormatException)
        {
            return message;
        }
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        DetachLoad()?.Cancel();

        // The observer still asks for the next page through the reference until it is disconnected.
        await _dotnetObj.DisposeAfterAsync(() => _js.BitInfiniteScrollingDispose(UniqueId));
        _dotnetObj = null;

        await base.DisposeAsync(disposing);
    }



    private sealed class ProviderCall
    {
        public bool Ended { get; set; }
    }
}
