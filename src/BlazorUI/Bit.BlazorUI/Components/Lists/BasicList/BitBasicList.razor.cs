using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// BitBasicList provides a base component for rendering large sets of items. It’s agnostic of layout, the tile component used, and selection management.
/// </summary>
public partial class BitBasicList<TItem> : BitComponentBase
{
    private int _loadMoreSkip = 0;
    private long _lastFetchTime;
    private bool _isLoadingMore;
    private int _loadingKey;
    private bool _focusRootPending;
    private bool _focusHandedToRoot;
    private bool _loadMoreFinished;
    private bool _autoLoadRegistered;
    private bool _internalLoadMore;
    private bool _internalVirtualize;
    private bool _virtualizeTookOver;
    private int _internalLoadMoreSize = 20;
    private readonly BitItemKeys _itemKeys = new();
    private ICollection<TItem> _viewItems = [];
    private List<TItem>? _loadedItems;
    private CancellationTokenSource? _globalCts;
    private ICollection<TItem>? _internalItems = null;
    private ElementReference _itemsElement = default!;
    private ElementReference _loadMoreElement = default!;
    private string? _buttonKeysElementId;
    private ElementReference _sentinelElement = default!;
    private RenderFragment<TItem>? _defaultRowTemplate = null;
    private DotNetObjectReference<BitBasicList<TItem>>? _dotnetObj = null;
    private _BitBasicListVirtualize<TItem>? _bitBasicListVirtualizeRef;
    private BitBasicListItemsProvider<TItem>? _internalItemsProvider = null;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the basic list component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple basic list components through the <see cref="BitParams"/> component.
    /// <br />
    /// None of the parameters it carries depends on the type of the items, so one <see cref="BitBasicListParams"/>
    /// reaches every list under it, whatever the type of its items.
    /// </remarks>
    [CascadingParameter(Name = BitBasicListParams.ParamName)]
    public BitBasicListParams? CascadingParameters { get; set; }



    /// <summary>
    /// Renders each item as its own text when no <see cref="RowTemplate"/> is provided, so a list of
    /// plain values shows up without a template of its own.
    /// </summary>
    /// <remarks>
    /// The text is wrapped in an element of its own so that each item stays a single element child of the
    /// list, which is what <see cref="ScrollToIndexAsync"/> counts the items of the list by. That element is
    /// a list item wherever the list keeps its default role, since a list is only announced with its count
    /// where its children are list items.
    /// </remarks>
    private RenderFragment<TItem> _EffectiveRowTemplate => RowTemplate
        ?? (_defaultRowTemplate ??= item => builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "role", Role == "list" ? "listitem" : null);
            builder.AddContent(2, item?.ToString());
            builder.CloseElement();
        });

    private bool _ShowLoading => Loading || (_isLoadingMore && _viewItems.Count == 0);

    // The role belongs to the element holding the rows, not to the root. A list is required to own list
    // items, so the role is left off while that element shows the EmptyTemplate instead: an empty "list" is
    // reported as an error by accessibility checkers and announced as an empty list before the content that
    // explains why. The virtualized provider mode renders straight off the provider and never knows its
    // count here, so it keeps the role.
    private string? _EffectiveRole => _ShowLoading is false
                                      && _viewItems.Count == 0
                                      && (Virtualize && _VirtualizeProvider) is false
                                      ? null
                                      : Role;

    // The AriaLabel names the element holding the rows wherever that element carries a role a name is allowed
    // on. Everywhere else - the loading content standing in for the rows, the role left off while empty or by
    // a null Role, a role of none or presentation - the name goes to the root instead, which takes the group
    // role for it, so a list never loses its name to the state it happens to be in.
    private bool _LabelOnItems => _ShowLoading is false && IsNameableRole(_EffectiveRole);

    private bool _LabelOnRoot => AriaLabel.HasValue() && _LabelOnItems is false;

    // A name the page splatted onto the root names the root whatever the AriaLabel does, and a name on a generic div is
    // dropped by a screen reader - so a root carrying one takes the group role as well.
    private bool _RootNamed => _LabelOnRoot
                               || GetSplattedAttribute("aria-label").HasValue()
                               || GetSplattedAttribute("aria-labelledby").HasValue();

    private string _LoadMoreId => $"{_Id}-lmb";

    private bool _ShowSentinel => LoadMore && AutoLoad && Disabled is false && _loadMoreFinished is false;

    // The AutoLoadThreshold is the length of the sentinel: a strip that long, laid back over the end of the loaded items by
    // a negative margin of the same length (so it takes no room), enters the visible region as soon as the end is that
    // many pixels away from it. Drawn into the content rather than handed to the observer as a rootMargin, it is clipped
    // by whichever box scrolls the list - the list itself, which is overflow:auto, a pane around it or the page - where a
    // rootMargin would only ever grow the viewport, and so did nothing for a list scrolling its own content.
    private string? _SentinelStyle
    {
        get
        {
            var threshold = Math.Max(0, AutoLoadThreshold);

            if (threshold == 0) return null;

            var length = threshold.ToString(CultureInfo.InvariantCulture);

            return _IsHorizontal
                ? $"width:{length}px;margin-inline-start:-{length}px"
                : $"height:{length}px;margin-block-start:-{length}px";
        }
    }

    // Whether the virtualized items come straight off the provider rather than out of the items the list holds.
    private bool _VirtualizeProvider => ItemsProvider is not null && LoadMore is false;

    // How many rows the list renders itself until Virtualize takes over (see BitVirtualizeWindow). That
    // is what is on screen before the page is interactive, so a list holding its items shows them right away
    // rather than an empty region, and one reading a provider reserves their room with its placeholders.
    private int _VirtualizeWindowCount
    {
        get
        {
            if (Virtualize is false || _virtualizeTookOver || ItemSize <= 0) return 0;

            var count = BitVirtualizeWindow.Estimate(ItemSize, OverscanCount);

            return _VirtualizeProvider ? count : Math.Min(count, _viewItems.Count);
        }
    }

    // While the window is on screen, the spacer Virtualize renders after its (still missing) rows is laid over
    // it rather than pushing it down, and a provider list keeps the spacer before them in view, so the spacers
    // its JS watches report the region the user is looking at whichever way the list was scrolled meanwhile.
    private string? _VirtualizeWindowClass => _VirtualizeWindowCount > 0
                                              ? (_VirtualizeProvider ? " bit-bsl-vwn bit-bsl-vwp" : " bit-bsl-vwn")
                                              : null;



    /// <summary>
    /// Loads the next page as soon as the end of the loaded items scrolls into view, turning the
    /// LoadMore button into an infinite scrolling list.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// This parameter only has an effect while <see cref="LoadMore"/> is enabled, since the pages it
    /// loads are the pages of the LoadMore mode. The LoadMore button keeps being rendered so the list
    /// stays usable where the browser has no IntersectionObserver and so a page that failed to load
    /// can still be asked for by hand; render a <see cref="LoadMoreTemplate"/> of a loading indicator
    /// to show a spinner in its place instead.
    /// </remarks>
    [Parameter] public bool AutoLoad { get; set; }

    /// <summary>
    /// How many pixels before the end of the loaded items the next page starts loading in <see cref="AutoLoad"/> mode.
    /// <br />
    /// The default value is <strong>0</strong>.
    /// </summary>
    /// <remarks>
    /// A positive value asks for the next page while the end is still that many pixels away, which is
    /// what keeps a fast scroll from reaching an empty region before the page arrives. A value of zero
    /// only loads once the end is actually reached. The distance is measured to the visible end of
    /// whichever box scrolls the list - the list itself, a pane around it or the page - so a list that
    /// is out of the view loads nothing until it comes into it.
    /// </remarks>
    [Parameter] public int AutoLoadThreshold { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the list.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitBasicListClassStyles? Classes { get; set; }

    /// <summary>
    /// The custom content that will be rendered when there is no item to show, which takes the place of
    /// <see cref="EmptyText"/>.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// The text that will be rendered when there is no item to show. Default: <see cref="BitStrings.NoItemsFound"/>.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// Sets the height of the list to fit its content.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public bool FitHeight { get; set; }

    /// <summary>
    /// Sets the width and height of the list to fit its content.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public bool FitSize { get; set; }

    /// <summary>
    /// Sets the width of the list to fit its content.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public bool FitWidth { get; set; }

    /// <summary>
    /// The content rendered below the items of the list, inside its scrolling region.
    /// </summary>
    [Parameter] public RenderFragment? FooterTemplate { get; set; }

    /// <summary>
    /// Sets the height of the list to 100%.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public bool FullHeight { get; set; }

    /// <summary>
    /// Sets the width and height of the list to 100%.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public bool FullSize { get; set; }

    /// <summary>
    /// Sets the width of the list to 100%.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The content rendered above the items of the list, inside its scrolling region.
    /// </summary>
    [Parameter] public RenderFragment? HeaderTemplate { get; set; }

    /// <summary>
    /// Lays the items of the list out in a row and scrolls it sideways instead of down.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// Virtualization is vertical only, so this parameter is ignored while <see cref="Virtualize"/> is enabled.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Horizontal { get; set; }

    /// <summary>
    /// The function that returns a stable key for each item, which is rendered as the @key of its row.
    /// A keyed row is matched by its key instead of by its position, so an item inserted, removed or moved
    /// takes its row with it - along with whatever state the row holds - rather than rewriting every row below it.
    /// </summary>
    /// <remarks>
    /// The key adds nothing to the markup. The keys should be unique among the items of the list; an item that comes
    /// twice is rendered twice, except in <see cref="Virtualize"/> mode, where the keys have to be unique.
    /// </remarks>
    [Parameter] public Func<TItem, object>? ItemKey { get; set; }

    /// <summary>
    /// The list of items to render.
    /// </summary>
    [Parameter] public ICollection<TItem>? Items { get; set; }

    /// <summary>
    /// Size of each item in pixels. Defaults to 50px.
    /// </summary>
    [Parameter] public float ItemSize { get; set; } = 50f;

    /// <summary>
    /// The function providing items to the list.
    /// </summary>
    /// <remarks>
    /// The provider always takes priority over <see cref="Items"/>. In <see cref="Virtualize"/> mode it is
    /// called for the region that is about to become visible, in <see cref="LoadMore"/> mode for one page at
    /// a time, and in the plain mode it is called once for the whole set (with a Count of
    /// <see cref="int.MaxValue"/>), since there is nothing there to page or window the request.
    /// </remarks>
    [Parameter] public BitBasicListItemsProvider<TItem>? ItemsProvider { get; set; }

    /// <summary>
    /// The number of milliseconds the list waits before calling the <see cref="ItemsProvider"/> in <see cref="Virtualize"/> mode.
    /// <br />
    /// The default value is <strong>100</strong>.
    /// </summary>
    /// <remarks>
    /// Scrolling asks for a new region far more often than the regions actually differ, so the requests are
    /// debounced by this delay: a request that is superseded before the delay elapses is dropped instead of
    /// being sent. Scrolling that never settles would drop every one of them, so the delay is skipped once
    /// the provider has been left unasked for longer than twice this value, which keeps items arriving even
    /// then. A value of zero turns the debouncing off, which suits an in-memory provider that answers
    /// instantly. This delay never applies to the pages of the <see cref="LoadMore"/> mode, since those are
    /// asked for one deliberate click at a time.
    /// </remarks>
    [Parameter] public int ItemsProviderDelay { get; set; } = 100;

    /// <summary>
    /// Shows the loading content of the list in place of its items.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// The list also shows this content on its own while the first page of a <see cref="LoadMore"/> list or
    /// the items of a plain <see cref="ItemsProvider"/> list are still being fetched, so this parameter is
    /// only needed for the loading the surrounding page does itself.
    /// </remarks>
    [Parameter] public bool Loading { get; set; }

    /// <summary>
    /// The text shown next to the spinner of the default loading content and of the default LoadMore button
    /// while a page loads, and announced to screen readers as the list starts loading.
    /// <br />
    /// The default value is <strong>Loading...</strong>.
    /// </summary>
    /// <remarks>
    /// The loading content is rendered inside the status region of the list, so it announces itself: a
    /// <see cref="LoadingTemplate"/> is read out with its own text, and this label only where it is the one
    /// shown. A page of the <see cref="LoadMore"/> mode loaded while the items stay on screen is announced
    /// with this label whatever the LoadMore element shows.
    /// </remarks>
    [Parameter] public string? LoadingLabel { get; set; } = "Loading...";

    /// <summary>
    /// The template rendered while the list is loading its items.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// Enables the LoadMore mode for the list.
    /// </summary>
    [Parameter] public bool LoadMore { get; set; }

    /// <summary>
    /// The number of items to be loaded and rendered after the LoadMore button is clicked. Defaults to 20.
    /// </summary>
    [Parameter] public int LoadMoreSize { get; set; } = 20;

    /// <summary>
    /// The template of the LoadMore button.
    /// </summary>
    /// <remarks>
    /// The context of the template is whether a page is being loaded at that moment, which is what a template
    /// showing a spinner in place of its label reads. A template is rendered inside a plain clickable element
    /// rather than inside a button, so it is free to bring a button (or any other control) of its own along.
    /// </remarks>
    [Parameter] public RenderFragment<bool>? LoadMoreTemplate { get; set; }

    /// <summary>
    /// The custom text of the default LoadMore button. Defaults to "Load more".
    /// </summary>
    [Parameter] public string? LoadMoreText { get; set; } = "Load more";

    /// <summary>
    /// The callback that is invoked when the list starts and stops loading its items.
    /// </summary>
    [Parameter] public EventCallback<bool> OnLoadingChange { get; set; }

    /// <summary>
    /// The callback that is invoked after each page of the LoadMore mode has been appended, with the number
    /// of items the list holds at that point.
    /// </summary>
    [Parameter] public EventCallback<int> OnLoadMore { get; set; }

    /// <summary>
    /// A value that determines how many additional items will be rendered before and after the visible region in Virtualize mode.
    /// </summary>
    [Parameter] public int OverscanCount { get; set; } = 3;

    /// <summary>
    /// The role attribute of the element holding the rows of the list. Defaults to "list".
    /// </summary>
    /// <remarks>
    /// The role, the <see cref="BitComponentBase.AriaLabel"/> and the busy state are rendered on the element
    /// that holds the rows rather than on the root, since the root also holds the header, the footer and the
    /// LoadMore button, none of which may be owned by a list. The root is the scrolling region around them.
    /// <br />
    /// The rows of the list are the markup of the <see cref="RowTemplate"/>, so a role of "list" only describes
    /// the element correctly where that template renders a row of role "listitem" (an <c>li</c> element, for
    /// one). Set this to null to leave the role off altogether where the rows carry a structure of their own.
    /// <br />
    /// The role is also left off while the list shows its <see cref="EmptyTemplate"/>, since a list is required
    /// to own list items. Wherever the element holding the rows has no role a name is allowed on (that case,
    /// the loading content standing in for the rows, a null role, or a role of none or presentation), the
    /// AriaLabel names the root instead, which takes the group role for it.
    /// </remarks>
    [Parameter] public string? Role { get; set; } = "list";

    /// <summary>
    /// The template to render each row.
    /// </summary>
    /// <remarks>
    /// Without a template each item is rendered as its own text.
    /// </remarks>
    [Parameter] public RenderFragment<TItem>? RowTemplate { get; set; }

    /// <summary>
    /// Keeps the footer in view at the end of the list while its rows scroll past it.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// The <see cref="FooterTemplate"/> is rendered into a wrapper of exactly its own size, so a sticky position given to
    /// an element inside the template has no room to stick in; this pins the wrapper itself to the bottom of the list
    /// (to its inline end in a <see cref="Horizontal"/> one). The wrapper has no background of its own: paint one in the
    /// template or through <c>Styles.Footer</c> / <c>Classes.Footer</c>, so the rows passing underneath it do not show
    /// through.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool StickyFooter { get; set; }

    /// <summary>
    /// Keeps the header in view at the start of the list while its rows scroll past it.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// The <see cref="HeaderTemplate"/> is rendered into a wrapper of exactly its own size, so a sticky position given to
    /// an element inside the template has no room to stick in and scrolls away with the rows; this pins the wrapper
    /// itself to the top of the list (to its inline start in a <see cref="Horizontal"/> one). The wrapper has no
    /// background of its own: paint one in the template or through <c>Styles.Header</c> / <c>Classes.Header</c>, so the
    /// rows passing underneath it do not show through.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool StickyHeader { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the list.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitBasicListClassStyles? Styles { get; set; }

    /// <summary>
    /// Enables virtualization in rendering the list.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Virtualize { get; set; }

    /// <summary>
    /// The template for items that have not yet rendered.
    /// </summary>
    [Parameter] public RenderFragment<PlaceholderContext>? VirtualizePlaceholder { get; set; }



    /// <summary>
    /// Reloads the items of the list.
    /// </summary>
    /// <remarks>
    /// What that means depends on the mode of the list: a LoadMore list drops the pages it has loaded and loads
    /// the first one again, a virtualized list re-requests the region it currently shows from its
    /// <see cref="ItemsProvider"/>, a plain provider list fetches the whole set again, and a plain list of
    /// <see cref="Items"/> simply picks up the current contents of that collection, which is what a list bound
    /// to a collection that is mutated in place (rather than replaced) needs in order to notice.
    /// </remarks>
    // The rendering the reload ends in belongs to the renderer, so the whole of it is dispatched there:
    // the method is public, so the call can just as well come from a thread of the caller's own.
    public Task RefreshDataAsync() => InvokeAsync(async () =>
    {
        if (IsDisposed) return;

        if (LoadMore)
        {
            await LoadMoreItems(true);
            return;
        }

        if (ItemsProvider is not null)
        {
            if (Virtualize)
            {
                if (_bitBasicListVirtualizeRef is null) return;

                await _bitBasicListVirtualizeRef.RefreshDataAsync();
            }
            else
            {
                await LoadAllItems();
            }

            StateHasChanged();
            return;
        }

        _viewItems = Items ?? [];
        StateHasChanged();
    });

    /// <summary>
    /// Loads the next page of the LoadMore mode, the same way clicking the LoadMore button does.
    /// </summary>
    /// <remarks>
    /// The call is a no-op where the list is not in LoadMore mode, where every page has already been loaded,
    /// or where a page is being loaded at that moment.
    /// </remarks>
    public Task LoadMoreAsync() => InvokeAsync(() => LoadMoreItems(false));

    /// <summary>
    /// Scrolls the list to its start.
    /// </summary>
    /// <param name="smooth">Animates the scrolling instead of jumping to the offset.</param>
    public async Task ScrollToStartAsync(bool smooth = false) => await ScrollToOffsetAsync(0, smooth);

    /// <summary>
    /// Scrolls the list to its end.
    /// </summary>
    /// <param name="smooth">Animates the scrolling instead of jumping to the offset.</param>
    public async Task ScrollToEndAsync(bool smooth = false)
    {
        if (IsRendered is false || IsDisposed) return;

        await _js.BitUtilsScrollToEnd(RootElement, _IsHorizontal, smooth);
    }

    /// <summary>
    /// Scrolls the list to an absolute offset in pixels on its scrolling axis.
    /// </summary>
    /// <param name="offset">The offset in pixels to scroll to.</param>
    /// <param name="smooth">Animates the scrolling instead of jumping to the offset.</param>
    public async Task ScrollToOffsetAsync(double offset, bool smooth = false)
    {
        if (IsRendered is false || IsDisposed) return;

        await _js.BitUtilsScrollToOffset(RootElement, offset, _IsHorizontal, smooth);
    }

    /// <summary>
    /// Scrolls the list so that the item at the given index sits at its start edge.
    /// </summary>
    /// <param name="index">The zero based index of the item to scroll to.</param>
    /// <param name="smooth">Animates the scrolling instead of jumping to the offset.</param>
    /// <remarks>
    /// A virtualized list only holds the items around the visible region in the DOM, so the offset of the item
    /// is calculated from <see cref="ItemSize"/> there. Everywhere else the offset is measured off the rendered
    /// item itself, so items of differing sizes land accurately.
    /// </remarks>
    public async Task ScrollToIndexAsync(int index, bool smooth = false)
    {
        if (IsRendered is false || IsDisposed) return;
        if (index < 0) return;
        // The loading content stands in for the rows, so there is no row to scroll to until they are back.
        if (_ShowLoading) return;

        // The rows are the children of the element holding them, so the header (whose height is its own
        // content's business) stays out of the calculation: the offset is measured off a row, never added up.
        if (Virtualize)
        {
            // The rows start after the spacer the virtualization renders in place of those scrolled away,
            // so that is the child the offset of the item is measured from.
            await _js.BitUtilsScrollToChild(RootElement, _itemsElement, 0, index * ItemSize, _IsHorizontal, smooth);
        }
        else
        {
            await _js.BitUtilsScrollToChild(RootElement, _itemsElement, index, 0, _IsHorizontal, smooth);
        }
    }



    [JSInvokable("OnIntersect")]
    public async Task _OnIntersect()
    {
        if (IsDisposing) return;
        if (_ShowSentinel is false) return;

        await InvokeAsync(async () => await LoadMoreItems(false));
    }



    protected override string RootElementClass => "bit-bsl";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(_IsHorizontal, "bit-bsl-hrz");

        parts.Add(StickyHeader, "bit-bsl-shd");
        parts.Add(StickyFooter, "bit-bsl-sft");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        parts.Add(FullSize || FullWidth, "width:100%");
        parts.Add(FullSize || FullHeight, "height:100%");

        parts.Add(FitSize || FitWidth, "width:fit-content");
        parts.Add(FitSize || FitHeight, "height:fit-content");
    }

    protected override async Task OnParametersSetAsync()
    {
        // The cascade is applied first, since every parameter it may fill in (LoadMore, LoadMoreSize and
        // Virtualize among them) is read right below to decide where the rendered items come from.
        CascadingParameters?.UpdateParameters(this);

        // Every one of these decides where the rendered items come from, so a change in any of them has
        // to start the loading over rather than leave the list showing what the previous mode had loaded.
        var sourceChanged = _internalItems != Items
                         || _internalItemsProvider != ItemsProvider
                         || _internalLoadMore != LoadMore
                         || _internalLoadMoreSize != LoadMoreSize
                         || _internalVirtualize != Virtualize;

        if (sourceChanged)
        {
            // A change of mode renders a Virtualize of its own, which has measured nothing yet.
            if (_internalVirtualize != Virtualize
                || _internalLoadMore != LoadMore
                || (_internalItemsProvider is null) != (ItemsProvider is null))
            {
                _virtualizeTookOver = false;
            }

            _internalItems = Items;
            _internalLoadMore = LoadMore;
            _internalVirtualize = Virtualize;
            _internalLoadMoreSize = LoadMoreSize;
            _internalItemsProvider = ItemsProvider;

            if (LoadMore)
            {
                await LoadMoreItems(true);
            }
            else if (ItemsProvider is null) // ItemsProvider always has priority over Items
            {
                _viewItems = Items ?? [];
            }
            else if (Virtualize is false)
            {
                // Neither mode windows the request, so the whole set is fetched at once. Without this the
                // list would silently stay empty, since nothing else ever calls the provider here.
                await LoadAllItems();
            }
            else
            {
                // The virtualized provider mode renders straight off the provider, so nothing is held here.
                _viewItems = [];
            }
        }

        ResetVirtualizeWindowWhileLoading();

        await base.OnParametersSetAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (IsDisposed) return;

        // A live region only announces what is added to it after it was rendered, so loading content that was
        // already in it on the first render would go unannounced. It is put in afresh once (a new key replaces
        // the element rather than updating it), which is what has a list that starts out loading read out.
        if (firstRender && _ShowLoading)
        {
            _loadingKey++;
            StateHasChanged();
        }

        if (_focusRootPending)
        {
            _focusRootPending = false;

            await RootElement.FocusSafelyAsync();
        }

        // The wrapper of a LoadMoreTemplate is not a real button, so the keys a button is activated by are
        // wired up in the browser, where a key pressed on the wrapper can be told apart from one pressed on
        // a control inside it. The wrapper is a new element each time it comes back, so it is registered
        // again whenever the element it holds changes.
        if (LoadMore && LoadMoreTemplate is not null && _loadMoreFinished is false)
        {
            if (_loadMoreElement.Id is { } id && id != _buttonKeysElementId)
            {
                _buttonKeysElementId = id;

                await _js.BitUtilsRegisterButtonKeys(_loadMoreElement);
            }
        }

        // The threshold is drawn into the sentinel itself (see _SentinelStyle), and an observer follows the geometry of
        // the element it watches, so a changed threshold needs no new registration.
        if (_ShowSentinel)
        {
            if (_autoLoadRegistered is false)
            {
                _autoLoadRegistered = true;
                _dotnetObj ??= DotNetObjectReference.Create(this);

                await _js.BitObserversRegisterIntersection(UniqueId, _sentinelElement, _dotnetObj);
            }
        }
        else if (_autoLoadRegistered)
        {
            _autoLoadRegistered = false;

            await _js.BitObserversUnregisterIntersection(UniqueId);
        }

        await base.OnAfterRenderAsync(firstRender);
    }



    private bool _IsHorizontal => Horizontal && Virtualize is false;

    // The pages go into one list of the component's own: a copy of everything loaded so far per page is the square of the
    // feed's length. The first page is what makes it, since until then the view can be the collection of the app itself.
    private void AppendToView(IEnumerable<TItem> page)
    {
        if (_loadedItems is null || ReferenceEquals(_viewItems, _loadedItems) is false)
        {
            _viewItems = _loadedItems = [.. _viewItems];
        }

        _loadedItems.AddRange(page);
    }

    private async Task LoadMoreItems(bool reset)
    {
        // Whether the LoadMore element is on the page right now, which is the only case it can hold the focus in.
        var loadMoreShown = IsRendered && _loadMoreFinished is false;

        if (reset)
        {
            // A load that is still in flight would append its page on top of the reset one, so it is
            // cancelled here and its result discarded by the cancellation checks below.
            _globalCts?.Cancel();
            _globalCts = null;

            _viewItems = [];
            _loadMoreSkip = 0;
            _loadMoreFinished = false;
        }

        if (LoadMore is false) return;
        if (_loadMoreFinished) return;
        if (_globalCts is not null) return;
        // A reset always loads the first page, since that is what the list would have shown anyway; only
        // the loading a disabled list would have been asked for by the user is turned down here.
        if (reset is false && Disabled) return;
        if (IsDisposed) return;

        var localCts = new CancellationTokenSource();

        _globalCts = localCts;

        var loaded = false;
        var loadMoreHadFocus = false;

        try
        {
            await SetLoading(true);

            try
            {
                if (ItemsProvider is null)
                {
                    var items = Items ?? [];
                    var page = items.Skip(_loadMoreSkip).Take(LoadMoreSize).ToArray();
                    var finished = _viewItems.Count + page.Length >= items.Count;

                    loadMoreHadFocus = finished && loadMoreShown && await LoadMoreHasFocus();

                    if (localCts.IsCancellationRequested is false)
                    {
                        AppendToView(page);

                        // The skip advances by what was actually appended, so a provider (or a collection)
                        // that returns a short page does not leave a hole in the next one.
                        _loadMoreSkip += page.Length;
                        _loadMoreFinished = finished;
                        loaded = true;
                    }
                }
                else
                {
                    var result = await FetchItems(_loadMoreSkip, LoadMoreSize, localCts.Token, false);
                    var page = result.Items ?? [];

                    //var finished = _viewItems.Count + page.Count >= result.TotalItemCount; // for performance purposes we won't use TotalItemCount here!
                    // A page shorter than the one asked for is the last one, which saves the extra
                    // round trip an empty page would have cost to discover the same thing.
                    var finished = page.Count < LoadMoreSize;

                    loadMoreHadFocus = finished && loadMoreShown && await LoadMoreHasFocus();

                    if (localCts.IsCancellationRequested is false)
                    {
                        AppendToView(page);

                        _loadMoreSkip += page.Count;
                        _loadMoreFinished = finished;
                        loaded = true;
                    }
                }
            }
            catch (OperationCanceledException) when (localCts.IsCancellationRequested) { }
        }
        finally
        {
            // A load that was superseded no longer owns the loading state, so it leaves the flag (and the
            // cancellation source) to the load that replaced it rather than clearing what that one set.
            var owned = _globalCts == localCts;

            if (owned)
            {
                _globalCts = null;
            }

            localCts.Dispose();

            if (owned)
            {
                await SetLoading(false);
            }
        }

        if (IsDisposed) return;

        // The last page takes the LoadMore element away, and the keyboard focus it held would fall back to
        // the start of the page with it. The focus is handed to the list itself instead, so the user stays
        // on the items that were just loaded: the arrow keys scroll them and the next Tab moves on from there.
        // Whether the element held it is asked of the browser before the element goes, rather than tracked
        // with focus events: those would re-render the whole list on every focus move, and a focusout the
        // browser never fires (for an element taken away while focused) would leave a stale answer behind.
        if (loaded && loadMoreHadFocus && _loadMoreFinished)
        {
            _focusHandedToRoot = true;
            _focusRootPending = true;
        }

        StateHasChanged();

        if (loaded)
        {
            await OnLoadMore.InvokeAsync(_viewItems.Count);
        }
    }

    private async Task<bool> LoadMoreHasFocus()
    {
        if (IsDisposed) return false;

        try
        {
            return await _js.BitUtilsContainsActiveElement(_LoadMoreId);
        }
        catch (JSDisconnectedException) { return false; } // we can ignore this exception here
    }

    private static bool IsNameableRole(string? role)
    {
        if (role.HasNoValue()) return false;

        role = role!.Trim();

        return role.Equals("none", StringComparison.OrdinalIgnoreCase) is false
            && role.Equals("presentation", StringComparison.OrdinalIgnoreCase) is false
            && role.Equals("generic", StringComparison.OrdinalIgnoreCase) is false;
    }

    private async Task LoadAllItems()
    {
        if (ItemsProvider is null) return;
        if (IsDisposed) return;

        _globalCts?.Cancel();

        var localCts = new CancellationTokenSource();

        _globalCts = localCts;

        try
        {
            await SetLoading(true);

            try
            {
                var result = await FetchItems(0, int.MaxValue, localCts.Token, false);

                if (localCts.IsCancellationRequested is false)
                {
                    _viewItems = result.Items ?? [];
                }
            }
            catch (OperationCanceledException) when (localCts.IsCancellationRequested) { }
        }
        finally
        {
            var owned = _globalCts == localCts;

            if (owned)
            {
                _globalCts = null;
            }

            localCts.Dispose();

            if (owned)
            {
                await SetLoading(false);
            }
        }

        if (IsDisposed) return;

        StateHasChanged();
    }

    private async Task SetLoading(bool value)
    {
        if (_isLoadingMore == value) return;

        _isLoadingMore = value;

        ResetVirtualizeWindowWhileLoading();

        if (IsDisposed) return;

        StateHasChanged();

        await OnLoadingChange.InvokeAsync(value);
    }

    // Virtualize renders a row only once its JS has measured the list, so the first row it renders is what says
    // it has taken over from the window the list rendered itself. The list is re-rendered right away, which puts
    // that render in the same batch as the row: the browser never paints the two windows together, nor a frame
    // with neither of them.
    private RenderFragment VirtualizedRow(TItem item)
    {
        if (_virtualizeTookOver is false)
        {
            TakeOverVirtualizeWindow();
        }

        return _EffectiveRowTemplate(item);
    }

    private void TakeOverVirtualizeWindow()
    {
        _virtualizeTookOver = true;

        if (IsDisposed) return;

        StateHasChanged();
    }

    // The loading content takes the place of the element holding the rows, so the Virtualize inside it is a new
    // one once the rows are back, which has to be stood in for again until it has measured the list.
    private void ResetVirtualizeWindowWhileLoading()
    {
        if (_ShowLoading)
        {
            _virtualizeTookOver = false;
        }
    }

    // The same spacer Virtualize reserves the room of the items it does not render with.
    private string GetVirtualizeSpacerStyle(int itemCount)
    {
        return $"height: {(itemCount * ItemSize).ToString(CultureInfo.InvariantCulture)}px; flex-shrink: 0;";
    }

    private async ValueTask<BitBasicListItemsProviderResult<TItem>> FetchItems(
        int startIndex, int count, CancellationToken cancellationToken, bool debounce)
    {
        if (ItemsProvider is null) return new([], 0);

        // Scrolling that keeps asking for a new region faster than the delay elapses would have every
        // request cancelled before it was ever sent, which leaves the list on its placeholders for as
        // long as it goes on. So the delay is skipped once the provider has been left unasked for longer
        // than twice the window: the debouncing turns into a throttling there, and items keep arriving
        // no matter how the scrolling goes.
        var starved = Environment.TickCount64 - _lastFetchTime > ItemsProviderDelay * 2L;

        if (debounce && ItemsProviderDelay > 0 && starved is false)
        {
            // Debounces the requests. This eliminates a lot of redundant queries at the cost of slight lag
            // after interactions: a request superseded within the delay is dropped before it is ever sent.
            try
            {
                await Task.Delay(ItemsProviderDelay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return new([], 0);
            }
        }

        if (cancellationToken.IsCancellationRequested) return new([], 0);

        _lastFetchTime = Environment.TickCount64;

        return await ItemsProvider(new BitBasicListItemsProviderRequest<TItem>(startIndex, count, cancellationToken));
    }

    private async ValueTask<ItemsProviderResult<TItem>> ProvideVirtualizedItems(ItemsProviderRequest request)
    {
        if (ItemsProvider is null) return new([], 0);

        var result = await FetchItems(request.StartIndex, request.Count, request.CancellationToken, true);

        if (request.CancellationToken.IsCancellationRequested) return new([], 0);

        // A provider with nothing to show has Virtualize render its EmptyContent rather than a row, which would
        // otherwise leave the placeholders of the first window on screen beside it.
        if (_virtualizeTookOver is false && (result.Items is null || result.Items.Count == 0))
        {
            TakeOverVirtualizeWindow();
        }

        return new ItemsProviderResult<TItem>(result.Items ?? [], result.TotalItemCount);
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        if (_globalCts is not null)
        {
            _globalCts.Cancel();
            _globalCts.Dispose();
            _globalCts = null;
        }

        if (_autoLoadRegistered)
        {
            _autoLoadRegistered = false;

            try
            {
                await _js.BitObserversUnregisterIntersection(UniqueId);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        _dotnetObj?.Dispose();
        _dotnetObj = null;

        await base.DisposeAsync(disposing);
    }
}
