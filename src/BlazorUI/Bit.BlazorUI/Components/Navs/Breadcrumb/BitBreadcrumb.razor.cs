using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// Breadcrumbs should be used as a navigational aid in your app or site. They indicate the current page’s location within a hierarchy and help the user understand where they are in relation to the rest of that hierarchy.
/// </summary>
public partial class BitBreadcrumb<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : BitComponentBase where TItem : class
{
    private bool _isCalloutOpen;
    private BitInPageHref? _inPageHref;
    private bool _optionsOrderDirty;
    private bool _focusFirstItemOnOpen;
    private bool _isOverflowExpanded;
    private bool _preventKeysRegistered;
    private bool _lastWrap;
    private bool _lastAutoCollapse;
    private bool _lastExpandOverflow;
    private bool _resizeObserverRegistered;
    private bool _measureRequested;
    private bool _focusRevealedItems;
    private bool _lastScrolls;
    private bool _scrollToEndRequested;
    private uint _revealedOverflowIndex;
    private int _measurePasses;
    private uint _autoMaxDisplayedItems;
    private uint _internalOverflowIndex;
    private uint _internalMaxDisplayedItems;
    private uint _lastOverflowIndex;
    private uint _lastMaxDisplayedItems;
    // The width each collapsed item took while it was still in the trail, newest first, so an item is
    // only brought back when the room that freed up is at least the room it needs again.
    private readonly Stack<double> _collapsedWidths = new();
    private readonly BitTypeahead _typeahead = new();
    private List<TItem> _items = [];
    private List<TItem> _internalItems = [];
    private readonly List<TItem> _displayItems = [];
    private readonly List<TItem> _overflowItems = [];
    private ElementReference _calloutRef;
    private ElementReference _overflowButtonRef;
    private ElementReference _itemContainerRef;
    private DotNetObjectReference<BitBreadcrumb<TItem>> _dotnetObj = default!;
    // The resize observer gets a reference of its own: its unregistering disposes the reference it was handed, and
    // the one above still has to answer the overflow callout (and a later observer) after collapsing is turned off.
    private DotNetObjectReference<BitBreadcrumb<TItem>>? _resizeDotnetObj;

    private string _CalloutId => field ??= $"BitBreadcrumb-{UniqueId}-callout";
    private string _OverlayId => field ??= $"BitBreadcrumb-{UniqueId}-overlay";
    private string _OverflowAnchorId => field ??= $"BitBreadcrumb-{UniqueId}-overflow-anchor";
    private string _ScrollContainerId => field ??= $"BitBreadcrumb-{UniqueId}-scroll-container";
    private string _OptionsContainerId => field ??= $"BitBreadcrumb-{UniqueId}-options-container";



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private NavigationManager _navigationManager { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the breadcrumb component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple breadcrumb components through the <see cref="BitParams"/> component.
    /// <br />
    /// The cascaded values carry nothing about the item type, so one <see cref="BitBreadcrumbParams"/> fits every
    /// breadcrumb under it whatever each of them is generic over.
    /// </remarks>
    [CascadingParameter(Name = BitBreadcrumbParams.ParamName)]
    public BitBreadcrumbParams? CascadingParameters { get; set; }



    // The automatic collapsing is what keeps the trail on a single line, which is the very thing a wrapping
    // breadcrumb is asked not to do: a trail that may flow onto another line has no items that do not fit.
    private bool IsAutoCollapsing => AutoCollapse && Wrap is false;

    // The same goes for the sideways scrolling, which a trail that may flow onto another line never needs.
    private bool IsScrolling => Scrollable && Wrap is false;

    // The collapsing alone cannot keep that single line once it is down to the one item it may not drop and
    // that item is still wider than the room it has, so the last step gives up width and truncates instead.
    private bool IsTruncatingLastItem => IsAutoCollapsing && _internalMaxDisplayedItems <= 1;



    /// <summary>
    /// Collapses the items that do not fit the width of the breadcrumb into the overflow menu, and brings
    /// them back as the room for them returns, so the trail always stays on a single line. Once only the last
    /// item is left and it still does not fit, its text is truncated with an ellipsis and becomes its tooltip.
    /// <br />
    /// It measures the rendered items through JS interop and follows the size of the component with a
    /// resize observer, and it is off by default. MaxDisplayedItems, when it is set, still caps how many
    /// items the automatic collapsing may leave in the trail, and OverflowIndex still decides where the
    /// overflow button sits. It is turned off entirely by Wrap, since a trail that may flow onto another
    /// line has no items that do not fit, and nothing is measured or observed while that is the case.
    /// </summary>
    [Parameter] public bool AutoCollapse { get; set; }

    /// <summary>
    /// Keeps the rendered order of the items in sync with the markup order of the options even when
    /// existing options are only reordered (not added or removed) - for example when the options are
    /// produced by a keyed loop whose source collection gets re-sorted. This is achieved by reading the
    /// DOM order of the options after each render, so it adds a JS interop call per render and is opt-in.
    /// It only affects the options API (ChildContent/Options); the items API already follows the order
    /// of the Items collection. Adding or removing options is always kept in order regardless of this flag.
    /// </summary>
    [Parameter] public bool AutoReorderOptions { get; set; }

    /// <summary>
    /// The content of the BitBreadcrumb, that are BitBreadcrumbOption components.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the breadcrumb.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitBreadcrumbClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the breadcrumb items.
    /// <br />
    /// The default value is <strong>null</strong>, which keeps the default foreground color of the theme.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Breadcrumb-*</c> color variables of the trail (text, selected, hover,
    /// divider and focus colors); left unset, the trail keeps the theme's foreground colors unless those variables
    /// say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// Render a custom divider icon in place of the default chevron.
    /// </summary>
    [Parameter] public BitIconInfo? DividerIcon { get; set; }

    /// <summary>
    /// Name of the icon to render as the divider in place of the default chevron.
    /// </summary>
    [Parameter] public string? DividerIconName { get; set; }

    /// <summary>
    /// The custom template content to render divider icon.
    /// </summary>
    [Parameter, Outranks(nameof(DividerText))] public RenderFragment? DividerIconTemplate { get; set; }

    /// <summary>
    /// A plain text divider (for example "/" or "›") to render in place of the default chevron icon.
    /// <br />
    /// It is ignored when the DividerIconTemplate is provided.
    /// </summary>
    [Parameter, Outranks(nameof(DividerIcon))] public string? DividerText { get; set; }

    /// <summary>
    /// Makes the overflow button put the collapsed items back into the trail instead of opening them in a menu.
    /// <br />
    /// The whole trail is revealed at once and the button is gone with the collapsing it undid, which is what a
    /// breadcrumb whose steps are all worth reading at a glance wants, rather than a menu to walk through. The trail
    /// may then be wider than the room it has, so pairing it with Wrap (or with a scrolling container) keeps it
    /// readable. The next change of the items or of the collapsing settings starts the breadcrumb over as collapsed.
    /// </summary>
    [Parameter] public bool ExpandOverflow { get; set; }

    /// <summary>
    /// Where the icon of each item is rendered relative to its text: before it (the default) or after it.
    /// <br />
    /// An item that sets an IconPlacement of its own keeps it.
    /// </summary>
    [Parameter] public BitPlacement? IconPlacement { get; set; }

    /// <summary>
    /// Collection of the items to render in the breadcrumb.
    /// </summary>
    [Parameter] public IList<TItem> Items { get; set; } = [];

    /// <summary>
    /// The custom template content to render each item.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// The maximum number of items to display before coalescing.
    /// If not specified, all of the items will be rendered.
    /// </summary>
    [Parameter] public uint MaxDisplayedItems { get; set; }

    /// <summary>
    /// The maximum width of the text of each item as a CSS length (for example "8rem").
    /// <br />
    /// The text of a longer item is truncated with an ellipsis, and the text of an item that carries no Title
    /// of its own becomes its tooltip, so the full text of a truncated step always stays reachable.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? MaxItemWidth { get; set; }

    /// <summary>
    /// Names and selectors of the custom input type properties.
    /// </summary>
    [Parameter] public BitBreadcrumbNameSelectors<TItem>? NameSelectors { get; set; }

    /// <summary>
    /// Replaces the text the items opening a new tab are announced with, for translating it or for saying it
    /// another way.
    /// </summary>
    /// <remarks>
    /// A link opening a new tab takes the reader somewhere the back button no longer returns from, so one whose
    /// target is <c>_blank</c> carries the sentence saying so - "<c>(opens in a new tab)</c>" unless this
    /// replaces it - as visually hidden text after its content, or appended to its aria-label when it has one,
    /// since an aria-label replaces the content rather than adding to it.
    /// <br />
    /// An empty value takes the announcement off, the same as <see cref="NoNewTabHint"/> does.
    /// </remarks>
    [Parameter] public string? NewTabHint { get; set; }

    /// <summary>
    /// Stops the items opening a new tab from announcing that they do.
    /// </summary>
    /// <remarks>
    /// Only set this where the announcement would be made twice - on items whose own labels already say they open
    /// a new tab, or under a heading that already says every one of them does. See <see cref="NewTabHint"/> for
    /// what is being taken off.
    /// </remarks>
    [Parameter] public bool NoNewTabHint { get; set; }

    /// <summary>
    /// Callback for when a breadcrumb item is clicked.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnItemClick { get; set; }

    /// <summary>
    /// Alias of the ChildContent.
    /// </summary>
    [Parameter] public RenderFragment? Options { get; set; }

    /// <summary>
    /// Aria label for the overflow button.
    /// <br />
    /// The default value is <strong>"More items"</strong>.
    /// </summary>
    [Parameter] public string? OverflowAriaLabel { get; set; }

    /// <summary>
    /// Render a custom overflow icon in place of the default icon.
    /// </summary>
    [Parameter] public BitIconInfo? OverflowIcon { get; set; }

    /// <summary>
    /// Name of the icon to render in the overflow button in place of the default icon.
    /// </summary>
    [Parameter] public string? OverflowIconName { get; set; }

    /// <summary>
    /// The custom template content to render the overflow icon.
    /// </summary>
    [Parameter] public RenderFragment? OverflowIconTemplate { get; set; }

    /// <summary>
    /// Optional index where overflow items will be collapsed.
    /// <br />
    /// It is the position the overflow button takes among the displayed items, and the items that collapse are the
    /// ones that start there. The default of 0 therefore collapses the trail from its root; setting it to 1 keeps the
    /// root visible and collapses the middle of the trail instead, which is what a hierarchy is usually read by.
    /// </summary>
    [Parameter] public uint OverflowIndex { get; set; }

    /// <summary>
    /// The custom template content to render each item in overflow list.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? OverflowTemplate { get; set; }

    /// <summary>
    /// Shows the overflow menu as a sheet that slides up from the bottom edge of the screen on small screens,
    /// instead of the callout under the overflow button.
    /// </summary>
    /// <remarks>
    /// The sheet is shown below the small breakpoint (600px wide): it runs the full width of the screen and grows
    /// with the collapsed steps up to the height of the screen, where the steps that do not fit scroll inside it. It
    /// closes the ways the callout does: a step, a tap outside it, Escape. On wider screens the menu is the callout it
    /// always is. It has nothing to do with <see cref="ExpandOverflow"/>, which opens no menu.
    /// </remarks>
    [Parameter] public bool Responsive { get; set; }

    /// <summary>
    /// Lets a long breadcrumb trail scroll sideways inside its container instead of overflowing it.
    /// <br />
    /// It is what a trail whose every step is worth keeping in place asks for, rather than collapsing the
    /// steps that do not fit or letting them flow onto another line. The trail is scrolled to its end whenever
    /// its items change, so the current page (its last step) is the one in view. It has nothing to do while Wrap
    /// is on, since a trail that may flow onto another line never runs out of room on one.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Scrollable { get; set; }

    /// <summary>
    /// Renders the selected item as plain text instead of as a link or a button.
    /// <br />
    /// The current page is where the user already is, so the breadcrumb pattern asks for it to be a step to read
    /// rather than one to follow. It keeps its aria-current either way, and the items around it stay actionable.
    /// </summary>
    [Parameter] public bool SelectedItemAsText { get; set; }

    /// <summary>
    /// The size of the items of the breadcrumb.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Breadcrumb-*</c> size variables (font size, item height, divider
    /// size, overflow row height and font size); left unset, the breadcrumb is medium unless those variables say
    /// otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Renders the trail as a schema.org BreadcrumbList in a JSON-LD script next to it, which is what
    /// search engines read to show the hierarchy of the page in their results.
    /// <br />
    /// The whole hierarchy is written, including the items the overflow menu holds, and the Href of each
    /// item is resolved against the base address of the app - an in-page one (<c>#section</c>) against the page the
    /// breadcrumb is on, without its query string. It is off by default.
    /// </summary>
    [Parameter] public bool StructuredData { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the breadcrumb.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitBreadcrumbClassStyles? Styles { get; set; }

    /// <summary>
    /// Lets a long breadcrumb trail wrap into multiple lines instead of overflowing its container in a single line.
    /// <br />
    /// It turns AutoCollapse and Scrollable off while it is on, since a trail that may flow onto another line has
    /// no items that do not fit. A fixed MaxDisplayedItems still collapses what it is told to, wrapping or not.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Wrap { get; set; }



    [JSInvokable("CloseCallout")]
    public void CloseCalloutBeforeAnotherCalloutIsOpened()
    {
        _isCalloutOpen = false;
        StateHasChanged();
    }

    /// <summary>
    /// Called by the resize observer of the automatic collapsing, which starts a new round of
    /// measurements since the room the trail has just changed.
    /// <br />
    /// <strong>This method is intended for internal use and should not be called directly.</strong>
    /// </summary>
    [JSInvokable("OnResize")]
    public void _OnResize(ContentRect _)
    {
        if (IsDisposing || IsAutoCollapsing is false) return;

        _measurePasses = 0;
        _measureRequested = true;

        // The observer reports from the frame after its callback rather than from inside it (Observers.registerResize),
        // so the height a collapse changes here is observed like any other rather than looping the observer.
        StateHasChanged();
    }



    internal void RegisterOptions(BitBreadcrumbOption option)
    {
        _items.Add((option as TItem)!);
        _optionsOrderDirty = true;
        RefreshItems();
        StateHasChanged();
    }

    // The breadcrumb renders the visible items itself from the registered options (they only render a
    // hidden marker), reading each option's data during its own render. So when an option's parameters
    // change, the breadcrumb must re-render to pick up the new values.
    internal void NotifyOptionParametersChanged()
    {
        if (IsDisposed) return;

        StateHasChanged();
    }

    internal void UnregisterOptions(BitBreadcrumbOption option)
    {
        if (IsDisposing) return;

        _items.Remove((option as TItem)!);
        _optionsOrderDirty = true;
        RefreshItems();
        StateHasChanged();
    }

    // Reorders the registered options based on the DOM order of their rendered markers, since an
    // option that gets conditionally rendered after the first render registers itself at the end of
    // the items list, no matter where in the markup it is located.
    internal void ReorderOptions(string[] orderedOptionIds)
    {
        if (orderedOptionIds.Length == 0) return;

        List<TItem> ordered = new(_items.Count);

        foreach (var optionId in orderedOptionIds)
        {
            var item = _items.FirstOrDefault(i => (i as BitBreadcrumbOption)?._OptionId == optionId);
            if (item is null || ordered.Contains(item)) continue;

            ordered.Add(item);
        }

        if (ordered.Count == 0) return;

        ordered.AddRange(_items.Except(ordered));

        if (ordered.SequenceEqual(_items)) return;

        _items = ordered;
        RefreshItems();
        StateHasChanged();
    }



    // How many times the breadcrumb has rendered and has been handed its parameters (see BitBreadcrumbOption).
    internal int _RenderPass;
    internal int _ParametersPass;

    protected override string RootElementClass => "bit-brc";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-Breadcrumb-* variables restyle the default and never an explicit value.
        parts.Add(GetColorClass());

        parts.Add(GetSizeClass());

        parts.Add(Wrap, "bit-brc-wrp");

        parts.Add(IsScrolling, "bit-brc-scr");

        parts.Add(IsTruncatingLastItem, "bit-brc-trc");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        parts.Add(GetMaxItemWidthStyle());
    }

    protected override Task OnInitializedAsync()
    {
        return base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        // The cascaded defaults go in first, so everything below (the collapsing settings above all) reads
        // the values the breadcrumb actually ends up with.
        CascadingParameters?.UpdateParameters(this);

        _ParametersPass++;

        if (ChildContent is null && Options is null)
        {
            _items = Items is not null ? [.. Items] : [];
        }
        else if (AutoReorderOptions)
        {
            // Opt-in: re-read the DOM order of the options after this render so a pure reorder of
            // existing options (which registers/unregisters nothing) is picked up. ReorderOptions
            // only mutates when the order actually changed, so a stable order costs one DOM read.
            _optionsOrderDirty = true;
        }

        // The comparison is order sensitive so that re-sorting the Items collection re-splits the
        // display and the overflow items, and it runs against the raw parameter values so that a
        // clamped MaxDisplayedItems/OverflowIndex does not look like a change on every render.
        var isDirty = _internalItems.SequenceEqual(_items) is false ||
                      _lastOverflowIndex != OverflowIndex ||
                      _lastMaxDisplayedItems != MaxDisplayedItems ||
                      _lastAutoCollapse != AutoCollapse ||
                      _lastWrap != Wrap ||
                      _lastExpandOverflow != ExpandOverflow;

        _lastOverflowIndex = OverflowIndex;
        _lastMaxDisplayedItems = MaxDisplayedItems;
        _lastAutoCollapse = AutoCollapse;
        _lastWrap = Wrap;
        _lastExpandOverflow = ExpandOverflow;

        if (isDirty)
        {
            RefreshItems();
        }

        // A trail that just started to scroll starts at its end as well, the way it does when its items change.
        if (IsScrolling && _lastScrolls is false)
        {
            _scrollToEndRequested = true;
        }

        _lastScrolls = IsScrolling;

        base.OnParametersSet();
    }

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            _dotnetObj = DotNetObjectReference.Create(this);
        }

        base.OnAfterRender(firstRender);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // An open menu whose button is gone would leave the callout and its click-catching overlay behind,
        // which happens as soon as everything fits the trail again (the items changed, the room grew, the
        // cap was raised, ...), the whole component gets disabled while the menu is open, or the button it
        // belongs to is turned into one that reveals the items in place instead.
        if (_isCalloutOpen && (_overflowItems.Count == 0 || Disabled || ExpandOverflow))
        {
            await CloseCallout();

            StateHasChanged();
        }

        // The navigation keys of the overflow menu scroll the page by default, which has to be stopped
        // on the DOM side since a Blazor keydown handler cannot preventDefault per key. The overflow
        // button only exists while there are overflow items, so the registration follows its lifetime.
        if (_overflowItems.Count == 0)
        {
            _preventKeysRegistered = false;
        }
        else if (_preventKeysRegistered is false)
        {
            _preventKeysRegistered = true;

            try
            {
                await _js.BitUtilsRegisterPreventKeys(_calloutRef, ["ArrowUp", "ArrowDown", "Home", "End", "Tab"]);
                await _js.BitUtilsRegisterPreventKeys(_overflowButtonRef, ["ArrowUp", "ArrowDown"]);
            }
            catch (JSDisconnectedException) { } // the circuit is gone, nothing to register
            catch (JSException) { } // a JS-side failure here only costs the page-scroll prevention
        }

        if (IsAutoCollapsing)
        {
            if (_resizeObserverRegistered is false)
            {
                _resizeObserverRegistered = true;
                _measureRequested = true;

                try
                {
                    _resizeDotnetObj = DotNetObjectReference.Create(this);
                    await _js.BitObserversRegisterResize(UniqueId, RootElement, _resizeDotnetObj);
                }
                catch (JSDisconnectedException) { } // the circuit is gone, nothing to observe
                catch (JSException) { } // without the observer the trail is measured on renders only
            }

            if (_measureRequested)
            {
                _measureRequested = false;

                await MeasureAndCollapse();
            }
        }
        else if (_resizeObserverRegistered)
        {
            // The automatic collapsing was turned off (or the trail was told to wrap) after the observer
            // was put in place, so the observer goes away with what it was there for and the trail is
            // handed back to it if the collapsing comes back.
            _resizeObserverRegistered = false;

            try
            {
                await _js.BitObserversUnregisterResize(UniqueId, RootElement, _resizeDotnetObj!); // created along with the registration
            }
            catch (JSDisconnectedException) { } // the circuit is gone, the observer went with it
            catch (JSException) { } // the element of the observer may already be gone with its parent

            // Released here too, for the unregistering that never reached the script; releasing it twice is harmless.
            _resizeDotnetObj?.Dispose();
            _resizeDotnetObj = null;
        }

        // The overflow button is gone with the collapsing it undid, taking the focus it held with it, so a
        // disclosure that reveals its steps in place hands the focus over to the first of them, the way the
        // menu of the other overflow button hands it over to its first item.
        if (_focusRevealedItems)
        {
            _focusRevealedItems = false;

            await FocusRevealedItem();
        }

        // A scrolling trail opened at its start would show the root and hide the page the user is on, so it is
        // scrolled to its end instead: the current page is where a breadcrumb is read from.
        if (_scrollToEndRequested)
        {
            _scrollToEndRequested = false;

            if (IsScrolling)
            {
                try
                {
                    await _js.BitUtilsScrollToEnd(_itemContainerRef, horizontal: true, smooth: false);
                }
                catch (JSDisconnectedException) { } // the circuit is gone, nothing to scroll
                catch (JSException) { } // a JS-side failure only leaves the trail where it is
            }
        }

        if (_optionsOrderDirty)
        {
            _optionsOrderDirty = false;

            try
            {
                var orderedOptionIds = await _js.BitUtilsGetChildrenAttributes(_OptionsContainerId, BitBreadcrumbOption._OPTION_ID_ATTRIBUTE);
                if (IsDisposed) return;
                if (orderedOptionIds is not null)
                {
                    ReorderOptions(orderedOptionIds);
                }
            }
            catch (JSDisconnectedException) { } // the circuit is gone (e.g. the user navigated away), nothing to reorder
            catch (JSException) { } // a JS-side failure while reading the marker order is not fatal, keep the current order
        }
    }



    private async Task HandleOnItemClick(TItem item)
    {
        if (Disabled) return;
        if (GetIsDisabled(item)) return;

        if (OnItemClick.HasDelegate)
        {
            await OnItemClick.InvokeAsync(item);
        }

        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            breadcrumbItem.OnClick?.Invoke(breadcrumbItem);
        }
        else if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            await bitBreadcrumbOption.OnClick.InvokeAsync(bitBreadcrumbOption);
        }
        else if (NameSelectors?.OnClick is not null)
        {
            NameSelectors.OnClick(item);
        }
    }

    // Clicking an overflow item both runs its click handler and dismisses the menu, the same way
    // clicking a link in it navigates away from the open menu. The focus goes back onto the button the
    // menu belongs to, since the element it was on is gone with the menu.
    private async Task HandleOnOverflowItemClick(TItem item)
    {
        await HandleOnItemClick(item);

        if (_isCalloutOpen is false) return;

        await CloseCallout();

        // A link to a place in the page has just scrolled there, which the focus must not scroll it back from.
        await FocusOverflowButton(preventScroll: BitNavUrlMatcher.LeadsInPage(GetRawItemHref(item), _navigationManager));
    }

    // The overflow button either reveals the collapsed items in place or opens them in a menu, and in the
    // latter case it toggles that menu: a mouse click on an open one is caught by the overlay, but a keyboard
    // activation reaches the button itself and has to close what it opened.
    private async Task HandleOnOverflowButtonClick()
    {
        if (Disabled) return;

        if (ExpandOverflow)
        {
            // The position the button holds is where the steps it reveals start, which is read before the
            // expansion since the settings it applies may move the position the button would have taken.
            _revealedOverflowIndex = _internalOverflowIndex;
            _focusRevealedItems = true;
            _isOverflowExpanded = true;

            ApplyDisplaySettings();

            return;
        }

        if (_isCalloutOpen)
        {
            await CloseCallout();

            return;
        }

        // A key that activated the button has asked for the focus to move onto the first item of the menu.
        var focusFirstItem = _focusFirstItemOnOpen;

        await OpenCallout();

        // Not every engine focuses a button it has just dispatched a click for - WebKit leaves the focus where
        // it was - and a menu whose button never took the focus is a menu without its Escape key, since the key
        // is answered on the button. Doing it here is what the engines that focus it have already done, so
        // nothing moves for them. The button was just clicked, so it is not scrolled to.
        if (focusFirstItem is false && _isCalloutOpen)
        {
            await _overflowButtonRef.FocusClickedSafelyAsync();
        }
    }

    // The current page is a step to read rather than one to follow, so it renders as plain text when the
    // consumer asks for it, no matter what it carries to navigate to or to run.
    private bool IsPlainText(TItem item)
    {
        return SelectedItemAsText && GetIsSelected(item);
    }

    // A disabled item that would have been a link stays one, without the address it cannot be followed to.
    // The current page rendered as text is not a link at all, disabled or not.
    private bool IsDisabledLink(TItem item)
    {
        return GetIsDisabled(item) && IsPlainText(item) is false && GetRawItemHref(item).HasValue();
    }

    // An item is rendered as a button when it has no Href but something to run on click, either the
    // component level OnItemClick or a click handler of its own.
    private bool HasClickHandler(TItem item)
    {
        if (IsPlainText(item)) return false;

        if (OnItemClick.HasDelegate) return true;

        if (item is BitBreadcrumbItem breadcrumbItem) return breadcrumbItem.OnClick is not null;

        if (item is BitBreadcrumbOption bitBreadcrumbOption) return bitBreadcrumbOption.OnClick.HasDelegate;

        return NameSelectors?.OnClick is not null;
    }

    private void RefreshItems()
    {
        _internalItems = [.. _items];

        // A trail the user expanded is a trail they expanded as it was: once its items (or the settings
        // around them) change it is a different one, which starts collapsed the way it would have.
        _isOverflowExpanded = false;

        _scrollToEndRequested = IsScrolling;

        if (IsAutoCollapsing)
        {
            // The automatic collapsing works its way down from the whole trail, so anything that changes
            // the items (or the settings around them) starts the measurements over from a clean slate.
            _autoMaxDisplayedItems = (uint)_internalItems.Count;
            _collapsedWidths.Clear();
            _measurePasses = 0;
            _measureRequested = true;
        }

        ApplyDisplaySettings();
    }

    private void ApplyDisplaySettings()
    {
        var max = MaxDisplayedItems == 0 ? (uint)_internalItems.Count : MaxDisplayedItems;

        if (_isOverflowExpanded)
        {
            // Undoing the collapsing means undoing all of it: what the button hid is the whole difference
            // between the trail and its hierarchy, whichever of the two settings put it there.
            max = (uint)_internalItems.Count;
        }
        else if (IsAutoCollapsing)
        {
            max = Math.Min(max, _autoMaxDisplayedItems);
        }

        _internalMaxDisplayedItems = max;
        _internalOverflowIndex = OverflowIndex >= _internalMaxDisplayedItems ? 0 : OverflowIndex;

        // The measurements change the number of items the trail shows between renders, and whether its last
        // step may truncate goes with that number.
        ClassBuilder.Reset();

        SetItemsToShow();
    }

    // Compares what the trail needs against the room it has and moves one item into (or out of) the
    // overflow menu, then asks for another measurement so it settles one item at a time.
    private async Task MeasureAndCollapse()
    {
        // A trail the user expanded stays expanded: the measurements would collapse right back what the
        // overflow button was pressed to reveal.
        if (IsDisposed || _isOverflowExpanded || _internalItems.Count < 2) return;

        // Each pass changes the trail by a single item, so the passes of a settling round are bounded
        // by the number of items; the guard is there so a layout that never settles cannot loop on.
        if (_measurePasses > _internalItems.Count + 2) return;

        BitOverflowMetrics? metrics;

        try
        {
            metrics = await _js.BitUtilsGetOverflowMetrics(_Id, ".bit-brc-icn > li");
        }
        catch (JSDisconnectedException) { return; } // the circuit is gone, nothing to measure
        catch (JSException) { return; } // a JS-side failure only costs the automatic collapsing

        if (IsDisposed || metrics is null || metrics.Available <= 0) return;

        var slack = metrics.Available - metrics.Content;

        if (slack < 0)
        {
            // The trail does not fit: the last item of it that may leave goes into the overflow menu.
            if (_autoMaxDisplayedItems <= 1)
            {
                _measurePasses = 0;
                return;
            }

            _collapsedWidths.Push(GetNextCollapsibleWidth(metrics));
            _autoMaxDisplayedItems--;
        }
        else
        {
            // The trail fits: the item that left last comes back once the room it took is free again.
            if (_autoMaxDisplayedItems >= _internalItems.Count ||
                _collapsedWidths.Count == 0 ||
                slack < _collapsedWidths.Peek())
            {
                _measurePasses = 0;
                return;
            }

            _collapsedWidths.Pop();
            _autoMaxDisplayedItems++;
        }

        _measurePasses++;
        _measureRequested = true;

        ApplyDisplaySettings();
        StateHasChanged();
    }

    // The room the next collapse frees: the item that is about to leave the trail plus the divider
    // that goes with it. The list items alternate between an item and a divider, and the item that
    // leaves next is the one at the overflow position (right after the overflow button once it is there).
    private double GetNextCollapsibleWidth(BitOverflowMetrics metrics)
    {
        var position = (int)_internalOverflowIndex + (_overflowItems.Count > 0 ? 1 : 0);

        var itemIndex = position * 2;
        if (itemIndex >= metrics.Widths.Length) return 0;

        var dividerIndex = itemIndex + 1;

        return metrics.Widths[itemIndex] + (dividerIndex < metrics.Widths.Length ? metrics.Widths[dividerIndex] : 0);
    }

    private void SetItemsToShow()
    {
        _displayItems.Clear();
        _overflowItems.Clear();

        if (_internalMaxDisplayedItems >= _internalItems.Count)
        {
            _displayItems.AddRange(_internalItems);
            return;
        }

        var overflowItemsCount = _internalItems.Count - _internalMaxDisplayedItems;

        foreach ((TItem item, int index) in _internalItems.Select((item, index) => (item, index)))
        {
            if (_internalOverflowIndex <= index && index < (overflowItemsCount + _internalOverflowIndex))
            {
                if (index == _internalOverflowIndex)
                {
                    _displayItems.Add(item);
                }

                _overflowItems.Add(item);
            }
            else
            {
                _displayItems.Add(item);
            }
        }
    }

    private string? GetColorClass() => Color switch
    {
        BitColor.Primary => "bit-brc-pri",
        BitColor.Secondary => "bit-brc-sec",
        BitColor.Tertiary => "bit-brc-ter",
        BitColor.Info => "bit-brc-inf",
        BitColor.Success => "bit-brc-suc",
        BitColor.Warning => "bit-brc-wrn",
        BitColor.SevereWarning => "bit-brc-swr",
        BitColor.Error => "bit-brc-err",
        BitColor.PrimaryBackground => "bit-brc-pbg",
        BitColor.SecondaryBackground => "bit-brc-sbg",
        BitColor.TertiaryBackground => "bit-brc-tbg",
        BitColor.PrimaryForeground => "bit-brc-pfg",
        BitColor.SecondaryForeground => "bit-brc-sfg",
        BitColor.TertiaryForeground => "bit-brc-tfg",
        BitColor.PrimaryBorder => "bit-brc-pbr",
        BitColor.SecondaryBorder => "bit-brc-sbr",
        BitColor.TertiaryBorder => "bit-brc-tbr",
        _ => null
    };

    private string? GetSizeClass() => Size switch
    {
        BitSize.Small => "bit-brc-sm",
        BitSize.Medium => "bit-brc-md",
        BitSize.Large => "bit-brc-lg",
        _ => null
    };

    private string? GetMaxItemWidthStyle()
    {
        return MaxItemWidth.HasValue() ? $"--bit-brc-itm-max-width:{MaxItemWidth}" : null;
    }

    // The callout is rendered beside the root element rather than inside it, and while it is open it is
    // relocated to the body. Callouts.ts carries what the consumer declared on the root into it, but never
    // the component's own bit-brc-* classes, so the color and size classes that drive the look of the
    // items are repeated on it.
    private string GetCalloutClasses()
    {
        return BitStringJoin.Join(' ', "bit-brc-cal", Responsive ? "bit-brc-res" : null, GetColorClass(), GetSizeClass(), Classes?.Callout)!;
    }

    // The public --bit-Breadcrumb-* variables need nothing here: whether they are set on an ancestor, through
    // a class, in Style or in Styles.Root, Callouts.ts carries them into the relocated callout, so they reach
    // it like any inherited value and ONE Style on the component restyles the trail and the menu it opens
    // together. The callout only writes the max item width of its rows, then Styles.Callout.
    private string GetCalloutStyles()
    {
        return BitStringJoin.Join(';', GetMaxItemWidthStyle()?.Trim(';'), Styles?.Callout?.Trim(';')) ?? string.Empty;
    }

    private string? GetKey(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Key;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Key;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Key.Selector is not null)
        {
            return NameSelectors.Key.Selector!(item);
        }

        return NameSelectors.Key.GetValue(item);
    }

    private string GetClasses(TItem item, bool isOverflowItem)
    {
        var classes = new List<string>();

        if (GetItemClass(item).HasValue())
        {
            classes.Add(GetItemClass(item)!);
        }

        if (GetIsSelected(item))
        {
            classes.Add("bit-brc-sel");
        }

        if (isOverflowItem)
        {
            if (Classes?.OverflowItem.HasValue() ?? false)
            {
                classes.Add(Classes.OverflowItem!);
            }

            if (GetIsSelected(item) && (Classes?.OverflowSelectedItem.HasValue() ?? false))
            {
                classes.Add(Classes.OverflowSelectedItem!);
            }
        }
        else
        {
            if (Classes?.Item.HasValue() ?? false)
            {
                classes.Add(Classes.Item!);
            }

            if (GetIsSelected(item) && (Classes?.SelectedItem.HasValue() ?? false))
            {
                classes.Add(Classes.SelectedItem!);
            }
        }

        if (GetIsDisabled(item))
        {
            classes.Add("bit-brc-dis");
        }

        if (GetIconPosition(item) is BitPlacement.End)
        {
            classes.Add("bit-brc-eni");
        }

        return string.Join(" ", classes);
    }

    private string GetStyles(TItem item, bool isOverflowItem)
    {
        var styles = new List<string>();

        if (GetItemStyle(item).HasValue())
        {
            styles.Add(GetItemStyle(item)!.Trim(';'));
        }

        if (isOverflowItem)
        {
            if (Styles?.OverflowItem.HasValue() ?? false)
            {
                styles.Add(Styles.OverflowItem!.Trim(';'));
            }

            if (GetIsSelected(item) && (Styles?.OverflowSelectedItem.HasValue() ?? false))
            {
                styles.Add(Styles.OverflowSelectedItem!.Trim(';'));
            }
        }
        else
        {
            if (Styles?.Item.HasValue() ?? false)
            {
                styles.Add(Styles.Item!.Trim(';'));
            }

            if (GetIsSelected(item) && (Styles?.SelectedItem.HasValue() ?? false))
            {
                styles.Add(Styles.SelectedItem!.Trim(';'));
            }
        }

        return string.Join(';', styles);
    }

    // A disabled item is not a place to navigate to, and neither is the page the user is already on, so
    // either one keeps its address but renders none.
    private string? GetItemHref(TItem item)
    {
        return GetIsDisabled(item) is false && IsPlainText(item) is false ? ResolveHref(GetRawItemHref(item)) : null;
    }

    // An in-page href names the page it is on (see BitInPageHref), any other one is rendered as it is.
    private string? ResolveHref(string? href)
        => BitInPageHref.IsInPage(href) ? (_inPageHref ??= new(_navigationManager, () => InvokeAsync(StateHasChanged))).Resolve(href!) : href;

    // Opening a link in another browsing context hands the opener over to it unless it is turned down,
    // which the rel of the link does, by the rule every anchor of the library shares (BitNewTabUtils).
    private string? GetItemRel(TItem item)
    {
        return BitNewTabUtils.AddNoOpener(GetRawItemRel(item), GetItemTarget(item));
    }

    // The new-tab sentence lands wherever the name of the link comes from - see BitNewTabUtils.PlaceHint. Only
    // a link that can be followed is rendered as an anchor, so every one asking here opens what it says.
    private BitNewTabHintPlacement GetItemNewTabHint(TItem item)
    {
        var hint = BitNewTabUtils.GetHint(GetItemTarget(item), NewTabHint, NoNewTabHint);

        return BitNewTabUtils.PlaceHint(hint, GetItemAriaLabel(item), null, string.Empty);
    }

    private BitLinkRels? GetRawItemRel(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Rel;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Rel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Rel.Selector is not null)
        {
            return NameSelectors.Rel.Selector!(item);
        }

        return NameSelectors.Rel.GetValue(item);
    }

    private string? GetRawItemHref(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Href;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Href;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Href.Selector is not null)
        {
            return NameSelectors.Href.Selector!(item);
        }

        return NameSelectors.Href.GetValue(item);
    }

    private string? GetItemClass(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Class;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Class;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Class.Selector is not null)
        {
            return NameSelectors.Class.Selector!(item);
        }

        return NameSelectors.Class.GetValue(item);
    }

    private string? GetItemStyle(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Style;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Style;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Style.Selector is not null)
        {
            return NameSelectors.Style.Selector!(item);
        }

        return NameSelectors.Style.GetValue(item);
    }

    private string? GetItemText(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Text;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Text;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Text.Selector is not null)
        {
            return NameSelectors.Text.Selector!(item);
        }

        return NameSelectors.Text.GetValue(item);
    }

    // An item whose text a max width, or the room of a trail that collapsed all it could, may be cutting off
    // is unreadable unless the full text is somewhere, so the text becomes the tooltip of an item that carries
    // none of its own. The rows of the overflow menu are only cut off by the max width.
    private string? GetItemTitle(TItem item, bool isOverflowItem = false)
    {
        var title = GetRawItemTitle(item);

        if (title.HasValue()) return title;

        if (MaxItemWidth.HasValue() || (isOverflowItem is false && IsTruncatingLastItem)) return GetItemText(item);

        return title;
    }

    private string? GetRawItemTitle(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Title;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Title;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Title.Selector is not null)
        {
            return NameSelectors.Title.Selector!(item);
        }

        return NameSelectors.Title.GetValue(item);
    }

    private string? GetItemTarget(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Target;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Target;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Target.Selector is not null)
        {
            return NameSelectors.Target.Selector!(item);
        }

        return NameSelectors.Target.GetValue(item);
    }

    private string? GetItemAriaLabel(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.AriaLabel;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.AriaLabel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.AriaLabel.Selector is not null)
        {
            return NameSelectors.AriaLabel.Selector!(item);
        }

        return NameSelectors.AriaLabel.GetValue(item);
    }

    private BitIconInfo? GetIcon(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return BitIconInfo.From(breadcrumbItem.Icon, breadcrumbItem.IconName);
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return BitIconInfo.From(bitBreadcrumbOption.Icon, bitBreadcrumbOption.IconName);
        }

        if (NameSelectors is null) return null;

        BitIconInfo? icon = null;
        if (NameSelectors.Icon.Selector is not null)
        {
            icon = NameSelectors.Icon.Selector!(item);
        }
        else
        {
            icon = NameSelectors.Icon.GetValue(item);
        }

        string? iconName = null;
        if (NameSelectors.IconName.Selector is not null)
        {
            iconName = NameSelectors.IconName.Selector!(item);
        }
        else
        {
            iconName = NameSelectors.IconName.GetValue(item);
        }

        return BitIconInfo.From(icon, iconName);
    }

    private BitPlacement? GetIconPosition(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.IconPlacement ?? IconPlacement;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.IconPlacement ?? IconPlacement;
        }

        if (NameSelectors is null) return IconPlacement;

        if (NameSelectors.IconPlacement.Selector is not null)
        {
            return NameSelectors.IconPlacement.Selector!(item) ?? IconPlacement;
        }

        return NameSelectors.IconPlacement.GetValue(item) ?? IconPlacement;
    }

    private bool GetIsSelected(TItem item)
    {
        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.IsSelected;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.IsSelected;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.IsSelected.Selector is not null)
        {
            return NameSelectors.IsSelected.Selector!(item);
        }

        return NameSelectors.IsSelected.GetValue(item, false);
    }

    private bool GetIsDisabled(TItem item)
    {
        if (Disabled) return true;

        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.IsDisabled;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.IsDisabled;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.IsDisabled.Selector is not null)
        {
            return NameSelectors.IsDisabled.Selector!(item);
        }

        return NameSelectors.IsDisabled.GetValue(item, false);
    }

    private RenderFragment<TItem>? GetOverflowTemplate(TItem? item)
    {
        if (item is null) return null;

        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.OverflowTemplate as RenderFragment<TItem>;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.OverflowTemplate as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OverflowTemplate.Selector is not null)
        {
            return NameSelectors.OverflowTemplate.Selector!(item);
        }

        return NameSelectors.OverflowTemplate.GetValue(item);
    }

    private RenderFragment<TItem>? GetTemplate(TItem? item)
    {
        if (item is null) return null;

        if (item is BitBreadcrumbItem breadcrumbItem)
        {
            return breadcrumbItem.Template as RenderFragment<TItem>;
        }

        if (item is BitBreadcrumbOption bitBreadcrumbOption)
        {
            return bitBreadcrumbOption.Template as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Template.Selector is not null)
        {
            return NameSelectors.Template.Selector!(item);
        }

        return NameSelectors.Template.GetValue(item);
    }

    private async Task OpenCallout()
    {
        if (_isCalloutOpen || Disabled) return;

        _isCalloutOpen = true;
        // A menu opened again is a fresh one, so nothing typed into it before carries over.
        _typeahead.Reset();
        await ToggleCallout();

        if (_focusFirstItemOnOpen)
        {
            _focusFirstItemOnOpen = false;
            await FocusOverflowItem("first");
        }
    }

    private async Task CloseCallout()
    {
        if (_isCalloutOpen is false) return;

        _isCalloutOpen = false;
        // The pending move onto the first item belongs to the opening it was marked for, not to the next one.
        _focusFirstItemOnOpen = false;

        await ToggleCallout();
    }

    // Closing has to work even on a breadcrumb that got disabled while its menu was open, so only a
    // disposed component (whose JS side is gone) turns the toggle away; opening is guarded on its own.
    private async Task ToggleCallout()
    {
        if (IsDisposed) return;

        try
        {
            await _js.BitCalloutToggleCallout(
                dotnetObj: _dotnetObj,
                componentId: _OverflowAnchorId,
                component: null,
                calloutId: _CalloutId,
                callout: null,
                overlayId: _OverlayId,
                isCalloutOpen: _isCalloutOpen,
                // A sheet coming up from the bottom edge, the way BitMenuButton's does: the menu is a short list
                // of steps within reach of the thumb.
                responsiveMode: Responsive ? BitResponsiveMode.Bottom : BitResponsiveMode.None,
                dropDirection: BitDropDirection.TopAndBottom,
                isRtl: ExplicitRtl,
                scrollContainerId: _ScrollContainerId,
                scrollOffset: 0,
                headerId: "",
                footerId: "",
                setCalloutWidth: false,
                fixedCalloutWidth: false,
                maxWindowWidth: 0,
                // The anchor of the callout is the overflow button, but what the consumer declared is on the
                // nav, which is the element carried into the callout while it is relocated.
                rootId: _Id);
        }
        catch (JSDisconnectedException) { } // the circuit is gone, there is no callout left to move
        catch (JSException) { } // a JS-side failure must not escape into the render lifecycle
    }

    private async Task HandleOnOverflowButtonKeyDown(KeyboardEventArgs e)
    {
        // Nothing of the menu applies to a button that reveals the items in place: it is activated the way
        // any other button is, and the trail it expands is walked with the Tab key like the rest of it.
        if (Disabled || ExpandOverflow) return;

        if (e.Key is "Escape")
        {
            if (_isCalloutOpen is false) return;

            await CloseCallout();
            return;
        }

        if (e.Key is "ArrowDown" or "ArrowUp")
        {
            await OpenCallout();
            await FocusOverflowItem(e.Key is "ArrowDown" ? "first" : "last");
        }
        else if (e.Key is "Enter" or " ")
        {
            // The native click that follows this keydown opens the menu, so mark it to move the
            // focus onto the first overflow item as the APG disclosure pattern requires.
            _focusFirstItemOnOpen = true;
        }
    }

    private async Task HandleOnCalloutKeyDown(KeyboardEventArgs e)
    {
        if (Disabled || _isCalloutOpen is false) return;

        switch (e.Key)
        {
            case "ArrowDown":
                await FocusOverflowItem("next");
                break;
            case "ArrowUp":
                await FocusOverflowItem("prev");
                break;
            case "Home":
                await FocusOverflowItem("first");
                break;
            case "End":
                await FocusOverflowItem("last");
                break;
            case "Escape":
            case "Tab":
                await CloseCallout();
                await FocusOverflowButton();
                break;
            default:
                // The typeahead of the menu pattern, with the rules every typeahead of the library shares (BitTypeahead):
                // the keys typed in quick succession are one search string, and the same character typed again
                // cycles through the items starting with it. A space is left alone since it activates the focused item.
                if (e.Key.Length == 1 && char.IsControl(e.Key[0]) is false && char.IsWhiteSpace(e.Key[0]) is false)
                {
                    var search = _typeahead.Type(e.Key);
                    await FocusOverflowItem("char", search.Text, fromCurrent: search.FromNext is false);
                }
                break;
        }
    }

    // The items that are not actionable are part of the rotation too, they are steps of the trail the
    // arrow keys have to reach; the script leaves the disabled ones out on its own. A search is matched in the
    // current culture, by the script, against the labels the items render.
    private async Task FocusOverflowItem(string mode, string? character = null, bool fromCurrent = false)
    {
        try
        {
            await _js.BitUtilsFocusItem(_CalloutId, ".bit-brc-ofi, .bit-brc-ofn", mode, character, fromCurrent,
                                        mode == "char" ? CultureInfo.CurrentCulture.Name : null);
        }
        catch (JSDisconnectedException) { } // the circuit is gone, nothing to focus
        catch (JSException) { } // the callout may already be gone with the items it held
    }

    // The first of the steps the overflow button just revealed that can take the focus. The list items
    // alternate between an item and the divider that goes with it, so the revealed ones start at the list
    // item of the position the button held, and the search runs from there to the end of the trail since
    // a step that is neither a link nor a button is nothing to hand the focus to.
    private async Task FocusRevealedItem()
    {
        var position = _revealedOverflowIndex * 2 + 1;

        try
        {
            await _js.BitUtilsFocusItem(_Id, $".bit-brc-icn > li:nth-child(n+{position}) .bit-brc-itm", "first", null);
        }
        catch (JSDisconnectedException) { } // the circuit is gone, nothing to focus
        catch (JSException) { } // the trail may already be gone with the items it revealed
    }

    private async Task FocusOverflowButton(bool preventScroll = false)
    {
        await _overflowButtonRef.FocusSafelyAsync(preventScroll);
    }

    private string GetItemKey(TItem item, string defaultKey)
    {
        return GetKey(item) ?? $"{UniqueId}-{defaultKey}";
    }

    // The whole hierarchy as a schema.org BreadcrumbList, the items the overflow menu holds included,
    // since what the search engines are told about the page must not depend on how much of the trail
    // happens to fit the screen. The JSON is written rather than serialized so the output stays free of
    // reflection (the library is trimmable) and so every value goes through the escaping of the writer.
    private string? GetStructuredData()
    {
        var items = _internalItems.Where(i => GetStructuredDataName(i).HasValue()).ToArray();

        if (items.Length == 0) return null;

        using var buffer = new MemoryStream();

        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("@context", "https://schema.org");
            writer.WriteString("@type", "BreadcrumbList");
            writer.WriteStartArray("itemListElement");

            for (var i = 0; i < items.Length; i++)
            {
                writer.WriteStartObject();
                writer.WriteString("@type", "ListItem");
                writer.WriteNumber("position", i + 1);
                writer.WriteString("name", GetStructuredDataName(items[i]));

                var url = GetStructuredDataUrl(items[i]);
                if (url.HasValue())
                {
                    writer.WriteString("item", url);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private string? GetStructuredDataName(TItem item)
    {
        var text = GetItemText(item);

        return text.HasValue() ? text : GetItemAriaLabel(item);
    }

    // The address of a step of the hierarchy is an absolute one for a search engine, which the base
    // address of the app is what turns the relative addresses of the items into (an in-page one names its page first).
    private string? GetStructuredDataUrl(TItem item)
    {
        var rawHref = GetRawItemHref(item);
        var href = ResolveHref(rawHref);

        if (href.HasValue() is false) return null;

        // The query string belongs to the visit (a campaign, a session), so it is not published as a part of the
        // address of the page, while the link the reader follows keeps it.
        if (BitInPageHref.IsInPage(rawHref))
        {
            var page = href![..^rawHref!.Length];
            var queryIndex = page.IndexOf('?');

            href = $"{(queryIndex < 0 ? page : page[..queryIndex])}{rawHref}";
        }

        try
        {
            return _navigationManager.ToAbsoluteUri(href).ToString();
        }
        catch (Exception) { return href; } // an address that is none to build upon is written as it is
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _inPageHref?.Dispose();

        await base.DisposeAsync(disposing);

        if (_dotnetObj is not null)
        {
            try
            {
                if (_resizeObserverRegistered)
                {
                    await _js.BitObserversUnregisterResize(UniqueId, RootElement, _resizeDotnetObj!); // created along with the registration
                }

                await _js.BitCalloutClearCallout(_CalloutId);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
            catch (JSException) { } // the element of the observer may already be gone with its parent

            _dotnetObj.Dispose();
        }

        _resizeDotnetObj?.Dispose();
    }



    // The overflow is measured, and the focus moved, through the root found by its id, and the callout finds it too (rootId).
    internal override bool _NeedsRootId => true;
}
