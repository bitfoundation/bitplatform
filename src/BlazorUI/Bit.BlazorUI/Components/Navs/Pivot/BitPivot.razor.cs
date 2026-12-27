using System.Text.Json;

namespace Bit.BlazorUI;

/// <summary>
/// The Pivot control and related tabs pattern are used for navigating frequently accessed, distinct content categories. Pivots allow for navigation between two or more content views and rely on text headers to articulate the different sections of content.
/// </summary>
public partial class BitPivot : BitComponentBase
{
    private bool _jsSetup;
    private bool _jsSetupRunning;
    private bool? _setupRtl;
    private bool _setupVertical;
    private bool _setupReorderable;
    private bool _isMenuOpen;
    private bool _slideAtEnd;
    private bool _slideAtStart = true;
    private bool _slideHasOverflow;
    // Whether the tabs written straight into the pivot have all registered (see _BitPivotItemsEnd).
    private bool _itemsDeclared;
    private bool _selectionStarted;
    private bool _focusAfterRender;
    private bool _keyCheckNeeded;
    private bool _orderCheckNeeded;
    private bool _focusMenuAfterRender;
    private bool _itemPositionsStale = true;
    private int _menuFocusIndex = -1;
    private readonly BitTypeahead _typeahead = new();
    private int _visibleItemCount;
    private (string?, bool, bool)? _preventedKeys;
    // The header as it was last measured (see GetHeaderLayout), so a render that leaves it alone measures nothing.
    private int? _measuredHeader;
    private ElementReference _moreRef;
    private ElementReference _menuRef;
    private ElementReference _headerRef;
    private BitPivotItem? _dragItem;
    private BitPivotItem? _dragOverItem;
    private BitPivotItem? _focusedItem;
    private BitPivotItem? _scrollTarget;
    private BitPivotItem? _selectedItem;
    // The tab OnChanging is being asked about, the one the last OnChange was about, and the one the key was moved to
    // while it could not be selected.
    private BitPivotItem? _changingItem;
    private BitPivotItem? _reportedItem;
    private BitPivotItem? _pendingKeyItem;
    // The tabs that were ahead of a removed selected one, while its successor waits for the order of the header.
    private BitPivotItem[]? _successorLeadingItems;
    private List<BitPivotItem> _allItems = [];
    // The tabs in the order they registered in, which is the one their panels are drawn in.
    private readonly List<BitPivotItem> _panelItems = [];
    private List<BitPivotItem> _overflowItems = [];
    private HashSet<BitPivotItem> _mountedItems = [];
    private HashSet<BitPivotItem> _overflowItemSet = [];
    private Dictionary<BitPivotItem, int> _itemPositions = [];
    private BitPivotOverflowBehavior? _setupBehavior;
    private (bool, bool, bool, bool, bool, bool, bool, bool, bool, bool, string?, string?, string?, string?) _lastItemsState;

    // What the tabs read off Classes and Styles for their own class and style strings, when they last built them.
    private (string?, string?, string?, string?) _lastItemClassStyles;
    private DotNetObjectReference<BitPivot>? _dotnetObj;

    // The default behavior (scrolling the page) of the keys the overflow menu and the button that
    // opens it navigate with is suppressed in the browser rather than with Blazor's preventDefault
    // directive: that directive is applied by the render that follows the key, so the first press of
    // each of them would scroll the page anyway, and the flag it left standing would then swallow the
    // Tab that takes the focus out of them. The tablist has a listener of its own for the same reason,
    // registered by UpdatePreventedKeys.
    // Space is deliberately left out of the button's own keys: preventing its default there is what
    // would keep it from raising the click that opens the menu.
    private static readonly string[] _menuScrollingKeys = ["ArrowUp", "ArrowDown", "Home", "End", " "];
    private static readonly string[] _moreScrollingKeys = ["ArrowUp", "ArrowDown"];



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the pivot component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple pivot components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitPivotParams.ParamName)]
    public BitPivotParams? CascadingParameters { get; set; }



    /// <summary>
    /// Renders a button at the end of the pivot items that reports a request for a new tab through the
    /// <see cref="OnAdd"/> callback. The pivot does not add an item itself, since the items belong to the
    /// markup that declares them, so the handler is what puts the new one into the list.
    /// </summary>
    [Parameter] public bool Addable { get; set; }

    /// <summary>
    /// The aria-label of the add button of the pivot (default: Add).
    /// </summary>
    [Parameter] public string? AddAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon of the add button of the pivot using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="AddIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? AddIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the add button of the pivot from the built-in Fluent UI icons (default: Add).
    /// </summary>
    [Parameter] public string? AddIconName { get; set; }

    /// <summary>
    /// The title (tooltip) of the add button of the pivot (default: Add).
    /// </summary>
    [Parameter] public string? AddTitle { get; set; }

    /// <summary>
    /// Determines the alignment of the header section of the pivot.
    /// </summary>
    /// <remarks>
    /// The distributions (Start, End, Center and the three Space ones) place the tabs along the header.
    /// <see cref="BitAlignment.Baseline"/> and <see cref="BitAlignment.Stretch"/> keep them at the start and align them
    /// across the header instead: Baseline lines the tabs up on the first line of their labels, Stretch draws each the
    /// full height (or, in a vertical header, the full width) of the header.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public BitAlignment? Alignment { get; set; }

    /// <summary>
    /// The id of the element that labels the header of the pivot (rendered into the aria-labelledby of the
    /// tablist), which is what names a pivot sitting under a heading of its own. It wins over the AriaLabel.
    /// </summary>
    [Parameter] public string? AriaLabelledBy { get; set; }

    /// <summary>
    /// Renders the next and previous buttons of the Slide overflow behavior only while there actually
    /// is something to slide to, instead of leaving them in place in their disabled state.
    /// </summary>
    [Parameter] public bool AutoHideSlideButtons { get; set; }

    /// <summary>
    /// The content of pivot: its <see cref="BitPivotItem"/>s, each rendered straight into the header rather than
    /// wrapped in an element of its own - the header lays its tabs out and styles them as its direct children, so a
    /// tab wrapped in a div still works but is no longer drawn like one.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the pivot.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitPivotClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the pivot.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Pivot-*</c> accent, focus, disabled and indicator color variables
    /// and the hover and selected colors of a Tab item; left unset, the pivot is primary unless those variables say
    /// otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// Default selected key for the pivot.
    /// </summary>
    [Parameter] public string? DefaultSelectedKey { get; set; }

    /// <summary>
    /// The format of the accessible text of the dismiss button of the pivot items (default: "Remove {0}"),
    /// where the placeholder is filled with the header text of the item.
    /// </summary>
    /// <remarks>
    /// A tab is one control whose content is presentational, so the dismiss button is drawn for the pointer alone and
    /// this text describes the tab itself (aria-describedby), next to the Delete key of its aria-keyshortcuts that
    /// dismisses it from the keyboard. It also names the out-of-sight button beside the tablist that dismisses the
    /// selected tab, which is how a screen reader without a keyboard (on a phone or a tablet) reaches the dismiss.
    /// </remarks>
    [Parameter] public string? DismissAriaLabelFormat { get; set; }

    /// <summary>
    /// Renders a dismiss button on every pivot item, which reports the item to dismiss through the
    /// <see cref="OnItemDismiss"/> callback. A single item opts in or out of it on its own using the
    /// Dismissible parameter of the BitPivotItem.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Dismissible { get; set; }

    /// <summary>
    /// Gets or sets the icon of the dismiss button of the pivot items using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="DismissIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? DismissIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the dismiss button of the pivot items from the built-in Fluent UI icons (default: Cancel).
    /// </summary>
    [Parameter] public string? DismissIconName { get; set; }

    /// <summary>
    /// The title (tooltip) of the dismiss button of the pivot items (default: Remove).
    /// </summary>
    [Parameter] public string? DismissTitle { get; set; }

    /// <summary>
    /// Stretches the pivot items to share the whole width (or the whole height in a vertical pivot) of the header.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The gap between the pivot items of the header.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? Gap { get; set; }

    /// <summary>
    /// The content rendered at the end of the header, after the pivot items and after the overflow
    /// or slide affordances, which is where the actions belonging to the whole pivot usually go.
    /// </summary>
    [Parameter] public RenderFragment? HeaderEnd { get; set; }

    /// <summary>
    /// Whether to skip rendering the tabpanel with the content of the selected tab.
    /// </summary>
    [Parameter] public bool HeaderOnly { get; set; }

    /// <summary>
    /// The content rendered at the start of the header, before the pivot items and before the
    /// overflow or slide affordances.
    /// </summary>
    [Parameter] public RenderFragment? HeaderStart { get; set; }

    /// <summary>
    /// The type of the pivot header items.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitPivotHeaderType? HeaderType { get; set; }

    /// <summary>
    /// Keeps the content of every tab that has been shown at least once mounted, so that leaving a tab
    /// and coming back to it finds the content in the state it was left in. Unlike <see cref="MountAll"/>,
    /// a tab that has never been selected is not rendered at all.
    /// </summary>
    [Parameter] public bool KeepMounted { get; set; }

    /// <summary>
    /// Wraps the keyboard navigation of the header around at both of its ends, so that the next key
    /// on the last item lands on the first one (default: true).
    /// </summary>
    [Parameter] public bool Loop { get; set; } = true;

    /// <summary>
    /// Mounts all tabs at render time and hide non-selected tabs with CSS styles instead of not-rendering them (useful for processing/extracting data).
    /// </summary>
    [Parameter] public bool MountAll { get; set; }

    /// <summary>
    /// Enables the roving tabindex behavior, which turns the whole header into a single tab stop
    /// that is navigable using the arrow, Home, and End keys.
    /// </summary>
    [Parameter] public bool Navigable { get; set; } = true;

    /// <summary>
    /// The aria-label of the next button in the Slide overflow behavior (default: Next).
    /// </summary>
    [Parameter] public string? NextAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon of the next button in the Slide overflow behavior using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="NextIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? NextIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the next button in the Slide overflow behavior from the built-in Fluent UI icons (default: ChevronRight).
    /// </summary>
    [Parameter] public string? NextIconName { get; set; }

    /// <summary>
    /// Callback for when the add button of an <see cref="Addable"/> pivot is clicked.
    /// </summary>
    [Parameter] public EventCallback OnAdd { get; set; }

    /// <summary>
    /// Callback for when the selected pivot item changes, whatever changed it: the user, the page, or a tab that was
    /// added or removed. The tab the pivot starts on is no change.
    /// </summary>
    [Parameter]
    public EventCallback<BitPivotItem> OnChange { get; set; }

    /// <summary>
    /// Callback for just before the selected pivot item changes, which can call the change off by setting
    /// the Cancel of its arguments, so that a tab holding unsaved work can refuse to be left.
    /// </summary>
    [Parameter] public EventCallback<BitPivotChangeArgs> OnChanging { get; set; }

    /// <summary>
    /// Callback for when a pivot header item is clicked.
    /// </summary>
    [Parameter] public EventCallback<BitPivotItem> OnItemClick { get; set; }

    /// <summary>
    /// Callback for when the dismiss button of a pivot item is clicked, or the Delete key is pressed
    /// while it holds the focus. The pivot does not remove the item itself, since the items belong to
    /// the markup that declares them, so the handler is what takes the item out of the list.
    /// </summary>
    [Parameter] public EventCallback<BitPivotItem> OnItemDismiss { get; set; }

    /// <summary>
    /// Callback for when a pivot item is dragged onto another one, or moved with the Ctrl+Arrow keys,
    /// in a <see cref="Reorderable"/> pivot. The pivot does not move the item itself, since the items
    /// belong to the markup that declares them, so the handler is what reorders the list.
    /// </summary>
    [Parameter] public EventCallback<BitPivotReorderEventArgs> OnItemReorder { get; set; }

    /// <summary>
    /// The aria-label of the overflow menu button in the Menu overflow behavior (default: More).
    /// </summary>
    [Parameter] public string? OverflowAriaLabel { get; set; }

    /// <summary>
    /// Overflow behavior when there is not enough room to display all of the links/tabs.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitPivotOverflowBehavior? OverflowBehavior { get; set; }

    /// <summary>
    /// Gets or sets the icon of the overflow menu button in the Menu overflow behavior using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="OverflowIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? OverflowIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the overflow menu button in the Menu overflow behavior from the built-in Fluent UI icons (default: More).
    /// </summary>
    [Parameter] public string? OverflowIconName { get; set; }

    /// <summary>
    /// Placement of the pivot header.
    /// </summary>
    /// <remarks>
    /// Only Top, Bottom, Start and End are meaningful here; the physical pair and the two combined values
    /// fall back to the default.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? Placement { get; set; }

    /// <summary>
    /// The aria-label of the previous button in the Slide overflow behavior (default: Previous).
    /// </summary>
    [Parameter] public string? PreviousAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon of the previous button in the Slide overflow behavior using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="PreviousIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PreviousIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the previous button in the Slide overflow behavior from the built-in Fluent UI icons (default: ChevronLeft).
    /// </summary>
    [Parameter] public string? PreviousIconName { get; set; }

    /// <summary>
    /// Lets the pivot items be dragged onto one another, and the focused one be moved with the
    /// Ctrl+Arrow keys, to ask for a new order through the <see cref="OnItemReorder"/> callback.
    /// A single item opts in or out of it on its own using the Reorderable parameter of the BitPivotItem.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Reorderable { get; set; }

    /// <summary>
    /// Key of the selected pivot item.
    /// </summary>
    [Parameter, TwoWayBound]
    [CallOnSet(nameof(OnSetSelectedKey))]
    public string? SelectedKey { get; set; }

    /// <summary>
    /// Selects the focused pivot item while the header is navigated with the keyboard, so that the
    /// selection follows the focus (the automatic activation of the WAI-ARIA tabs pattern).
    /// </summary>
    [Parameter] public bool SelectOnFocus { get; set; }

    /// <summary>
    /// The size of the pivot header items.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-Pivot-font-size</c> and <c>--bit-Pivot-item-height</c>; left unset, the
    /// pivot is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Stacks the icon of the pivot items on top of their text instead of putting the two side by side.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Stacked { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the pivot.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitPivotClassStyles? Styles { get; set; }



    /// <summary>
    /// The pivot item that is currently selected.
    /// </summary>
    public BitPivotItem? SelectedItem => _selectedItem;

    /// <summary>
    /// The pivot items in the order they are declared in.
    /// </summary>
    public IReadOnlyList<BitPivotItem> Items => _allItems;

    /// <summary>
    /// Selects the pivot item carrying the given key, if such an item exists and is enabled.
    /// </summary>
    public async Task SelectItemByKey(string? key)
    {
        var item = _allItems.FirstOrDefault(i => i.Key == key);

        if (item is null || item == _selectedItem || IsItemSelectable(item) is false) return;

        await SelectItem(item);
    }



    // How many times the pivot has rendered and has been handed its parameters (see BitPivotItem.RefreshPanel).
    internal int _RenderPass;
    internal int _ParametersPass;

    protected override string RootElementClass => "bit-pvt";

    private bool _isVertical => Placement is BitPlacement.Start or BitPlacement.End;

    private string _MenuId => $"{_Id}-mnu";

    private string _MoreId => $"{_Id}-mor";

    private string _HeaderId => $"{_Id}-hdr";

    // The slide affordances go away with nothing to slide to when the pivot asks for it, so that a
    // header that happens to fit does not carry a pair of permanently disabled buttons.
    private bool _ShowSlideButtons => OverflowBehavior is BitPivotOverflowBehavior.Slide
                                   && (AutoHideSlideButtons is false || _slideHasOverflow);

    // A horizontal header runs the other way in a right-to-left layout, so the arrows of its slide buttons are
    // mirrored along with it (the direction is read off the rendered document, see BitIcon's FlipRtl).
    private string? _SlideIconMirrorClass => _isVertical ? null : "bit-ico-trn bit-ico-frt";

    // The selected tab can be one of the tabs the Menu behavior folded away, and a header showing no
    // selection at all reads as if nothing were selected, so the button that holds it says so.
    private bool _IsSelectedOverflowed => _selectedItem is not null && _overflowItemSet.Contains(_selectedItem);

    private string? _ActiveMenuItemId => (_isMenuOpen && _menuFocusIndex >= 0 && _menuFocusIndex < _overflowItems.Count)
                                            ? GetMenuItemId(_menuFocusIndex)
                                            : null;

    // The overflow menu and the button that opens it act on Escape in .NET (HandleMenuKeyDown, HandleMoreKeyDown)
    // exactly while the menu is open, so that is when they claim the press from the surface the pivot sits in
    // (data-bit-esc, see Utils.claimEscape): a closed menu leaves the key to the dialog around the pivot.
    private string? EscapeClaim => _isMenuOpen ? "claim" : null;

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // Size and Color publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-Pivot-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Size(Size, "bit-pvt"));

        parts.Add(BitCssClasses.Color(Color, "bit-pvt"));

        parts.Add(HeaderType switch
        {
            BitPivotHeaderType.Link => "bit-pvt-lnk",
            BitPivotHeaderType.Tab => "bit-pvt-tab",
            BitPivotHeaderType.Outline => "bit-pvt-oln",
            _ => "bit-pvt-lnk"
        });

        parts.Add(OverflowBehavior switch
        {
            BitPivotOverflowBehavior.Menu => "bit-pvt-mnu",
            BitPivotOverflowBehavior.Scroll => "bit-pvt-scr",
            BitPivotOverflowBehavior.Slide => "bit-pvt-sld",
            BitPivotOverflowBehavior.Wrap => "bit-pvt-wrp",
            BitPivotOverflowBehavior.None => "bit-pvt-non",
            _ => "bit-pvt-non"
        });

        parts.Add(Placement switch
        {
            BitPlacement.Top => "bit-pvt-top",
            BitPlacement.Bottom => "bit-pvt-btm",
            BitPlacement.Start => "bit-pvt-sta",
            BitPlacement.End => "bit-pvt-end",
            _ => "bit-pvt-top"
        });

        parts.Add(FullWidth, "bit-pvt-fwd");

        parts.Add(Stacked, "bit-pvt-stk");

        parts.Add(Dismissible, "bit-pvt-dsm");

        parts.Add(Reorderable, "bit-pvt-reo");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (Gap.HasValue())
        {
            parts.Add($"--bit-pvt-gap:{Gap}");
        }

        // Baseline and Stretch say nothing about where along the header the tabs go (justify-content has no baseline,
        // and lays a stretch out as flex-start), so they leave the tabs at the start and line them up across the
        // header instead: on the first line of their labels, or each the full height of the header.
        parts.Add(Alignment.ForMainAxis() switch
        {
            BitAlignment.Start => "--bit-pvt-hal:flex-start",
            BitAlignment.End => "--bit-pvt-hal:flex-end",
            BitAlignment.Center => "--bit-pvt-hal:center",
            BitAlignment.SpaceBetween => "--bit-pvt-hal:space-between",
            BitAlignment.SpaceAround => "--bit-pvt-hal:space-around",
            BitAlignment.SpaceEvenly => "--bit-pvt-hal:space-evenly",
            _ => "--bit-pvt-hal:flex-start"
        });

        parts.Add(Alignment switch
        {
            BitAlignment.Baseline => "--bit-pvt-hai:baseline",
            BitAlignment.Stretch => "--bit-pvt-hai:stretch",
            _ => string.Empty
        });
    }

    protected override async Task OnInitializedAsync()
    {
        if (SelectedKeyHasBeenSet is false && DefaultSelectedKey is not null)
        {
            await AssignSelectedKey(DefaultSelectedKey);
        }

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        _ParametersPass++;

        // Part of what a tab renders comes from the pivot rather than from its own parameters - whether it can
        // be activated, dragged or dismissed, the keys it announces for that, its tabindex, the panel it points
        // at, its dismiss button - and a tab whose own parameters did not change is not rendered again by the
        // render of the pivot, so the tabs are asked to whenever any of that changes.
        var itemsState = (Disabled, _isVertical, Dismissible, Reorderable, OnItemDismiss.HasDelegate, OnItemReorder.HasDelegate,
                          Navigable, HeaderOnly, MountAll, KeepMounted,
                          DismissIcon?.GetCssClasses(), DismissIconName, DismissTitle, DismissAriaLabelFormat);

        if (_lastItemsState != itemsState)
        {
            _lastItemsState = itemsState;

            RefreshAllItems();
        }

        // The tabs build their own class and style strings out of these, compared by value so that a ClassStyles
        // changed in place counts too.
        var itemClassStyles = (Classes?.HeaderItem, Classes?.SelectedItem, Styles?.HeaderItem, Styles?.SelectedItem);

        if (_lastItemClassStyles != itemClassStyles)
        {
            _lastItemClassStyles = itemClassStyles;

            foreach (var item in _allItems)
            {
                item.RefreshClassStyles();
            }
        }

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (IsDisposed)
        {
            await base.OnAfterRenderAsync(firstRender);
            return;
        }

        if (_pendingKeyItem is not null)
        {
            // The tab the key was moved to has its new parameters by now and still cannot be selected.
            _pendingKeyItem = null;

            RevertSelectedKey();
        }

        if (_keyCheckNeeded)
        {
            _keyCheckNeeded = false;

            // A tab can have been given the key in the render the key came with. The first render leaves the selection
            // as the tabs made it while they registered, since one that declares itself selected wins over the key.
            var keyItem = firstRender ? null : _allItems.Find(i => i.Key == SelectedKey && IsItemSelectable(i));

            if (keyItem is not null && keyItem != _selectedItem)
            {
                _ = SelectItem(keyItem, fromKey: true);
            }
            else
            {
                // The tab the key was waiting for never showed up or cannot be selected, so the bound value goes back
                // to the tab that is actually selected rather than being left pointing at one that is not shown.
                RevertSelectedKey();
            }
        }

        if (_orderCheckNeeded)
        {
            _orderCheckNeeded = false;

            await SortItemsByDomOrder();

            SelectSuccessor();
        }

        await UpdatePreventedKeys();

        var behavior = OverflowBehavior ?? BitPivotOverflowBehavior.None;
        // A reorderable header needs a bit of JS of its own: a drag that carries nothing on its data
        // transfer never starts in some browsers, and Blazor has no way of filling that in from C#.
        var reorderable = Reorderable || _allItems.Exists(i => i.Reorderable is true);
        var needsJs = behavior is BitPivotOverflowBehavior.Menu or BitPivotOverflowBehavior.Slide || reorderable;
        // Null when Dir names no direction: the script then reads the one the header is laid out in itself.
        var rtl = ExplicitRtl;
        var vertical = Placement is BitPlacement.Start or BitPlacement.End;

        if (_jsSetupRunning is false && (_setupBehavior != behavior
                                      || _setupReorderable != reorderable
                                      || (_jsSetup && (_setupRtl != rtl || _setupVertical != vertical))))
        {
            // OnAfterRenderAsync gets called again while the interop calls below are still in flight,
            // so the setup state is captured and the branch is locked before the first await, otherwise
            // the next pass re-enters here and disposes the object reference that the JS instance of the
            // in-flight setup is still holding on to (which then fails its invocations).
            _jsSetupRunning = true;
            _setupBehavior = behavior;
            _setupRtl = rtl;
            _setupVertical = vertical;
            _setupReorderable = reorderable;

            try
            {
                if (_dotnetObj is not null)
                {
                    _jsSetup = false;
                    await _js.BitPivotDispose(UniqueId);
                    await _js.BitUtilsDisposePreventDefaultKeys(_MenuId);
                    await _js.BitUtilsDisposePreventDefaultKeys(_MoreId);
                    _dotnetObj.Dispose();
                    _dotnetObj = null;
                }

                CloseMenu();
                _measuredHeader = GetHeaderLayout();
                _slideAtEnd = false;
                _slideAtStart = true;
                _slideHasOverflow = false;
                _overflowItems = [];
                _overflowItemSet = [];

                if (needsJs && IsDisposed is false)
                {
                    _dotnetObj = DotNetObjectReference.Create(this);

                    await _js.BitPivotSetup(
                        UniqueId,
                        _headerRef,
                        behavior is BitPivotOverflowBehavior.Menu ? _moreRef : null,
                        behavior is BitPivotOverflowBehavior.Menu,
                        behavior is BitPivotOverflowBehavior.Slide,
                        reorderable,
                        rtl,
                        vertical,
                        _dotnetObj);

                    _jsSetup = true;

                    if (behavior is BitPivotOverflowBehavior.Menu)
                    {
                        await _js.BitUtilsPreventDefaultKeys(_MenuId, _menuScrollingKeys);
                        await _js.BitUtilsPreventDefaultKeys(_MoreId, _moreScrollingKeys);
                    }
                }
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
            finally
            {
                _jsSetupRunning = false;
            }
        }
        else if (_jsSetup && behavior is BitPivotOverflowBehavior.Menu or BitPivotOverflowBehavior.Slide)
        {
            // Measuring the header is a round trip and a layout of the page, and most renders - another panel shown, a
            // fold reported, the menu opened - change nothing it is laid out from. A resize of the header is the
            // script's own to notice.
            var header = GetHeaderLayout();

            if (header is null || header != _measuredHeader)
            {
                _measuredHeader = header;

                try
                {
                    ApplyOverflowItems(await _js.BitPivotRefresh(UniqueId));
                }
                catch (JSDisconnectedException) { } // we can ignore this exception here
            }
        }

        // A selection made from the keyboard, from the overflow menu, or from the bound key can land
        // on an item scrolled out of sight, so the header is asked to bring that item back into view.
        if (_scrollTarget is not null)
        {
            var target = _scrollTarget;
            _scrollTarget = null;

            if (behavior is BitPivotOverflowBehavior.Scroll or BitPivotOverflowBehavior.Slide)
            {
                try
                {
                    await _js.BitPivotScrollToItem(target.RootElement);
                }
                catch (JSDisconnectedException) { } // we can ignore this exception here
                catch (JSException) { } // the element is not in the dom anymore
            }
        }

        // The item that should hold the focus may not have been rendered yet when the key was handled
        // (the tab taking the place of a dismissed one), so the focus is moved after the render.
        if (_focusAfterRender)
        {
            _focusAfterRender = false;

            await FocusItem(_focusedItem);
        }

        // The menu is what takes the focus while it is open, and it is only in the dom to take it once
        // the render that opened it has gone through.
        if (_focusMenuAfterRender)
        {
            _focusMenuAfterRender = false;

            if (_isMenuOpen)
            {
                await _menuRef.FocusSafelyAsync();
            }
        }

        await ReportSelection();

        await base.OnAfterRenderAsync(firstRender);
    }



    // Everything of the pivot and its tabs that the size of the header hangs on, in one number, or null when it holds
    // something of the page's own (a template, splatted attributes), which can take another size at any render.
    private int? GetHeaderLayout()
    {
        if (HeaderStart is not null || HeaderEnd is not null) return null;

        var layout = new HashCode();

        layout.Add(ClassBuilder.Value);
        layout.Add(StyleBuilder.Value);
        layout.Add(Classes?.HeaderContainer);
        layout.Add(Styles?.HeaderContainer);
        layout.Add(Classes?.Header);
        layout.Add(Styles?.Header);
        layout.Add(Classes?.HeaderItemContent);
        layout.Add(Styles?.HeaderItemContent);
        layout.Add(Classes?.HeaderIconContainer);
        layout.Add(Styles?.HeaderIconContainer);
        layout.Add(Classes?.HeaderIcon);
        layout.Add(Styles?.HeaderIcon);
        layout.Add(Classes?.HeaderText);
        layout.Add(Styles?.HeaderText);
        layout.Add(Classes?.HeaderItemCount);
        layout.Add(Styles?.HeaderItemCount);
        layout.Add(Classes?.DismissButton);
        layout.Add(Styles?.DismissButton);
        layout.Add(Classes?.DismissIcon);
        layout.Add(Styles?.DismissIcon);
        layout.Add(Classes?.OverflowButton);
        layout.Add(Styles?.OverflowButton);
        layout.Add(Classes?.SlideButton);
        layout.Add(Styles?.SlideButton);
        layout.Add(DismissIcon?.GetCssClasses());
        layout.Add(DismissIcon?.Content);
        layout.Add(DismissIconName);

        foreach (var item in _allItems)
        {
            if (item.Header is not null || item.HtmlAttributes is { Count: > 0 }) return null;

            layout.Add(item);
            layout.Add(item.HeaderText);
            layout.Add(item.ItemCount);
            layout.Add(item.Icon?.GetCssClasses());
            layout.Add(item.Icon?.Content);
            layout.Add(item.IconName);
            layout.Add(item.Dismissible);
            layout.Add(item._ClassNames);
            layout.Add(item._StyleValue);
        }

        return layout.ToHashCode();
    }

    [JSInvokable("OnSetOverflowItems")]
    public void OnSetOverflowItems(JsonElement indexes)
    {
        if (IsDisposing) return;

        ApplyOverflowItems(indexes.ReadArray(index => index.GetInt32()));
    }

    [JSInvokable("OnSetSlideState")]
    public void OnSetSlideState(bool hasOverflow, bool atStart, bool atEnd)
    {
        if (IsDisposing) return;

        _slideHasOverflow = hasOverflow;
        _slideAtStart = atStart;
        _slideAtEnd = atEnd;

        StateHasChanged();
    }



    // The indexes address the header the way the JS half measured it, so they are resolved into the
    // items themselves right away: a tab registered or dismissed before the next measure would
    // otherwise leave them addressing whichever tab has taken that place in the list. A null is the
    // answer of a refresh that folded nothing of its own (no instance, or no overflow behavior), and
    // leaves the fold as it stands rather than reporting an empty one.
    private void ApplyOverflowItems(int[]? indexes)
    {
        if (indexes is null) return;

        // An item the pivot itself hides is not something the menu can offer either, and the fold it
        // was measured in may be older than the parameter that hid it, so it is dropped here as well
        // rather than only where the JS half leaves it out.
        List<BitPivotItem> items = [.. indexes.Where(i => i >= 0 && i < _allItems.Count)
                                              .Select(i => _allItems[i])
                                              .Where(i => i.Visibility == BitVisibility.Visible)];

        if (items.SequenceEqual(_overflowItems)) return;

        _overflowItems = items;
        _overflowItemSet = [.. items];

        if (_overflowItems.Count == 0)
        {
            CloseMenu();
        }
        else if (_menuFocusIndex >= _overflowItems.Count)
        {
            _menuFocusIndex = _overflowItems.Count - 1;
        }

        // Which items can hold the tabindex of the header changed along with the fold, and the tabindex
        // is rendered by the items themselves.
        RefreshAllItems();

        StateHasChanged();
    }

    // The keys of the tablist are registered with the browser rather than left to Blazor's
    // preventDefault directive (see _menuScrollingKeys), and which of them the header actually takes
    // depends on how it is configured: Space activates the focused tab whatever else it does, Home and
    // End only reach it while it navigates, and the vertical arrows only while it is a vertical one.
    // The tablist has a listener of the pivot's own rather than the shared one of Utils, since only the
    // keys pressed on a tab itself are its own: a header template can hold something interactive, whose
    // keys belong to it.
    private async Task UpdatePreventedKeys()
    {
        var registration = (_HeaderId, Navigable, Navigable && _isVertical);

        if (_preventedKeys == registration) return;

        _preventedKeys = registration;

        string[] keys = Navigable is false ? [" "]
                      : _isVertical ? [" ", "Home", "End", "ArrowUp", "ArrowDown"]
                      : [" ", "Home", "End"];

        try
        {
            await _js.BitPivotSetupKeys(_HeaderId, keys);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }



    // The whole header is a single tab stop: the selected item, or the last focused one, holds the
    // tabindex and the arrow keys move the focus between the items, as the WAI-ARIA tabs pattern
    // describes. Everything else in the header keeps its own natural place in the tab order.
    internal string? GetItemTabIndex(BitPivotItem item)
    {
        if (Navigable is false) return IsItemFocusable(item) ? "0" : "-1";

        return GetActiveItem() == item ? "0" : "-1";
    }

    internal string? GetItemPanelId(BitPivotItem item)
    {
        // Only the tabs whose panel is actually rendered have something to point at, and an
        // aria-controls pointing at nothing is worse than no aria-controls at all.
        if (IsItemPanelRendered(item) is false) return null;

        return $"{item._Id}-pnl";
    }

    internal bool IsItemPanelRendered(BitPivotItem item)
    {
        if (HeaderOnly) return false;

        if (MountAll) return true;

        if (item == _selectedItem) return true;

        return KeepMounted && _mountedItems.Contains(item);
    }

    internal bool GetItemDismissible(BitPivotItem item)
    {
        return item.Dismissible ?? Dismissible;
    }

    internal bool GetItemReorderable(BitPivotItem item)
    {
        return Disabled is false && item.Disabled is false && (item.Reorderable ?? Reorderable);
    }

    internal string? GetItemDragClass(BitPivotItem item)
    {
        if (_dragItem == item) return "bit-pvti-drg";

        if (_dragOverItem != item) return null;

        // The dragged tab takes the place of the one it is dropped on, so the edge the indicator is
        // drawn on is the edge it would come to rest against: the far one when it travels forward.
        return _allItems.IndexOf(_dragItem!) < _allItems.IndexOf(item)
                ? "bit-pvti-dro bit-pvti-dro-end"
                : "bit-pvti-dro";
    }

    // The fold of the Menu behavior is applied by the JS half, which measures the header, but the class
    // it applies is rendered here as well: the class attribute belongs to Blazor, so a render that
    // changes anything else about the item would otherwise wipe the fold off and pop the tab back into
    // a header that has no room for it.
    internal string? GetItemOverflowClass(BitPivotItem item)
    {
        return _overflowItemSet.Contains(item) ? "bit-pvt-ovh" : null;
    }

    internal string GetDismissAriaLabel(BitPivotItem item)
    {
        // A tab given a header template of its own has no header text to be named by, so the label falls
        // back to whatever else names it rather than reading as a Remove with nothing after it.
        var name = item.HeaderText.HasValue() ? item.HeaderText
                 : item.AriaLabel.HasValue() ? item.AriaLabel
                 : item.Title;

        return name.HasValue()
                ? string.Format(DismissAriaLabelFormat ?? BitStrings.Current.RemoveFormat, name)
                : (DismissTitle ?? BitStrings.Current.Remove);
    }

    // A tab folded into the overflow menu is out of the accessibility tree, so the position and the count a
    // screen reader would otherwise work out from the header itself would leave it out. They are stated
    // outright instead, counting every tab that is actually part of the pivot - folded or not - and none of
    // the ones the pivot hides.
    // Every item asks for both on each of its renders, and a change to the list re-renders all of them, so the
    // positions are worked out once per change of the list rather than once per item.
    internal int? GetItemPosInSet(BitPivotItem item)
    {
        if (item.Visibility != BitVisibility.Visible) return null;

        EnsureItemPositions();

        return _itemPositions.TryGetValue(item, out var position) ? position : null;
    }

    internal int? GetItemSetSize(BitPivotItem item)
    {
        if (item.Visibility != BitVisibility.Visible) return null;

        EnsureItemPositions();

        return _visibleItemCount;
    }

    // Whether dismissing the item does anything: the item takes the dismiss, nothing disables it, and something
    // handles it. The Delete key of the tab and the dismiss button beside the tablist are offered only then.
    internal bool CanDismissItem(BitPivotItem item)
    {
        return Disabled is false
            && item.Disabled is false
            && GetItemDismissible(item)
            && (OnItemDismiss.HasDelegate || item.OnDismiss.HasDelegate);
    }

    // The dismiss button of a tab is out of the tab order and inside an element whose content is presentational
    // to assistive technologies, and a drag is not something a keyboard can do, so the keys that do both are
    // announced on the tab itself - as long as something handles them.
    internal string? GetItemKeyShortcuts(BitPivotItem item)
    {
        var canDismiss = CanDismissItem(item);
        var canReorder = GetItemReorderable(item) && OnItemReorder.HasDelegate;

        return BitStringJoin.Join(' ', canDismiss ? "Delete" : null,
                                       canReorder is false ? null
                                       : _isVertical ? "Control+ArrowUp Control+ArrowDown" : "Control+ArrowLeft Control+ArrowRight");
    }

    internal string GetMenuItemId(int index)
    {
        return $"{_MenuId}-{index}";
    }

    internal async Task SelectItem(BitPivotItem item, bool fromKey = false)
    {
        // A key bound one way is the parent's to move: the user cannot move it, but a new key the parent hands down
        // is followed like any other, or the pivot would stay on the tab it started on whatever the parent says.
        if (fromKey is false && SelectedKeyHasBeenSet && SelectedKeyChanged.HasDelegate is false) return;

        if (item == _selectedItem) return;

        // The change is offered to the handler before anything moves, so that a tab holding unsaved work
        // can refuse to be left.
        if (OnChanging.HasDelegate)
        {
            var args = new BitPivotChangeArgs(item);

            _changingItem = item;

            try
            {
                await OnChanging.InvokeAsync(args);
            }
            finally
            {
                if (_changingItem == item)
                {
                    _changingItem = null;
                }
            }

            if (item == _selectedItem) return;

            // A tab that was removed, disabled or hidden while the handler was awaiting cannot take the selection
            // anymore, so the change ends the way a cancelled one does.
            if (args.Cancel || _allItems.Contains(item) is false || IsItemSelectable(item) is false)
            {
                // A change called off after the bound key was already moved would leave that key pointing
                // at a tab that is not shown, so it goes back to the tab that is actually selected.
                if (SelectedKeyHasBeenSet && _selectedItem?.Key != SelectedKey)
                {
                    await AssignSelectedKey(_selectedItem?.Key);
                }

                // The same goes for the IsSelected of a tab the page turned on.
                if (item.IsSelected)
                {
                    item.SetIsSelected(false);
                }

                StateHasChanged();
                return;
            }
        }

        MoveSelection(item, moveFocus: true);

        // Reported right below, once the bound key has followed.
        _reportedItem = item;

        await AssignSelectedKey(item.Key);

        await OnChange.InvokeAsync(item);

        StateHasChanged();
    }

    internal void RegisterItem(BitPivotItem item)
    {
        _allItems.Add(item);
        _panelItems.Add(item);
        _itemPositionsStale = true;

        // An item that shows up after the others, or that another component renders, is created last whatever its
        // place in the markup, so the list has to be put back into the order the header is actually laid out in once
        // the pivot has rendered. The tabs already there announce a position in a set that has just grown, too.
        if (_itemsDeclared)
        {
            _orderCheckNeeded = true;

            RefreshAllItems();

            StateHasChanged();
        }

        // An item that declares itself selected wins over the key, so a pivot driven by the IsSelected
        // of its items still ends up with exactly one selected tab.
        if (item.IsSelected && IsItemSelectable(item))
        {
            MoveSelection(item);
            _ = AssignSelectedKey(item.Key);
            StateHasChanged();
            return;
        }

        // A disabled or collapsed item cannot take the selection here either, for the same reason
        // SelectKeyInternal refuses it: the key would be left pointing at a tab that is not shown.
        // Falling through leaves the selection to the first item that can actually hold it.
        if (SelectedKey is not null && SelectedKey == item.Key && IsItemSelectable(item))
        {
            MoveSelection(item);
            StateHasChanged();
            return;
        }

        // Nothing is selected yet, so the first item that can take the selection gets it. That also
        // covers a SelectedKey (or a DefaultSelectedKey) matching none of the items at all, which
        // would otherwise leave the pivot showing an empty panel. The successor of a removed tab is picked by its
        // place instead (see SelectSuccessor).
        if (_selectedItem is null && _successorLeadingItems is null && IsItemSelectable(item))
        {
            MoveSelection(item);
            StateHasChanged();
        }
    }

    internal void UnregisterItem(BitPivotItem item)
    {
        // The items unregister while they are being disposed, which also happens when the pivot goes away with
        // them: moving the selection off each one in turn would raise SelectedKeyChanged for a choice nobody made.
        if (IsDisposing) return;

        var index = _allItems.IndexOf(item);
        // A panel is drawn by the pivot, so the one a kept or mounted tab had would stay in the page - hidden, its
        // content still alive - until the pivot rendered for something else.
        var hadPanel = item != _selectedItem && (MountAll || _mountedItems.Contains(item));

        _allItems.Remove(item);
        _panelItems.Remove(item);
        _mountedItems.Remove(item);
        _itemPositionsStale = true;

        // The tabs left behind announce a position in a set that has just shrunk.
        RefreshAllItems();

        if (_overflowItemSet.Remove(item))
        {
            _overflowItems.Remove(item);

            // The menu is one item shorter than the place it was left open on.
            if (_overflowItems.Count == 0)
            {
                CloseMenu();
            }
            else if (_menuFocusIndex >= _overflowItems.Count)
            {
                _menuFocusIndex = _overflowItems.Count - 1;
            }

            // The menu is drawn by the pivot itself rather than by the items, so nothing else would ask
            // for it again and it would go on offering a tab that is not there anymore.
            StateHasChanged();
        }

        if (_focusedItem == item)
        {
            _focusedItem = null;
        }

        if (_scrollTarget == item)
        {
            _scrollTarget = null;
        }

        // Either end of a drag going away ends the whole drag: keeping the other end would leave the
        // header painting a drop indicator on a tab that nothing is being dropped on anymore.
        if (_dragItem == item || _dragOverItem == item)
        {
            var other = _dragItem == item ? _dragOverItem : _dragItem;

            _dragItem = null;
            _dragOverItem = null;

            RefreshItems(other);
        }

        if (hadPanel) StateHasChanged();

        if (_selectedItem != item) return;

        // The selected tab is going away, so the selection moves to the nearest one that can take it
        // instead of leaving the pivot with a selected key pointing at nothing.
        _selectedItem = null;
        _successorLeadingItems = [.. _allItems.Take(index)];

        // A tab that registered in the same render is still the last of the list wherever it is in the header, and it
        // can be the one that took the place of this one, so the choice waits for the order to be read back.
        if (_orderCheckNeeded is false)
        {
            SelectSuccessor();
        }

        StateHasChanged();
    }

    internal void HandleItemsDeclared()
    {
        _itemsDeclared = true;
    }

    // The page turned the IsSelected of the tab on.
    internal void HandleItemSelectedByPage(BitPivotItem item)
    {
        if (item == _selectedItem || item == _changingItem) return;

        if (IsItemSelectable(item) is false)
        {
            item.SetIsSelected(false);
            return;
        }

        _ = SelectItem(item, fromKey: true);
    }

    // Enabling or showing a tab and moving the key to it is one gesture, and the key reaches the pivot first.
    internal void HandleItemStateChanged(BitPivotItem item)
    {
        if (_pendingKeyItem != item || IsItemSelectable(item) is false) return;

        _pendingKeyItem = null;

        _ = SelectItem(item, fromKey: true);
    }

    internal void Refresh()
    {
        StateHasChanged();
    }

    // A tab shown or hidden changes the position every other tab announces, and what the header can navigate.
    internal void RefreshWithItems()
    {
        if (IsDisposed) return;

        _itemPositionsStale = true;

        RefreshAllItems();

        StateHasChanged();
    }

    internal async Task HandleItemClick(BitPivotItem item)
    {
        if (Disabled || item.Disabled) return;

        MoveFocus(item);

        await SelectItem(item);

        await item.OnClick.InvokeAsync();

        await OnItemClick.InvokeAsync(item);
    }

    internal async Task HandleItemDismiss(BitPivotItem item)
    {
        if (Disabled) return;
        if (GetItemDismissible(item) is false) return;

        // The focus is parked on a neighbour before the item leaves, otherwise removing the element
        // the focus sits on drops it all the way back to the document body.
        var index = _allItems.IndexOf(item);
        var next = _allItems.Skip(index + 1).FirstOrDefault(IsItemFocusable)
                ?? _allItems.Take(index).LastOrDefault(IsItemFocusable);

        MoveFocus(next);

        _focusAfterRender = next is not null;

        await item.OnDismiss.InvokeAsync();

        await OnItemDismiss.InvokeAsync(item);
    }

    private async Task HandleSelectedItemDismissClick()
    {
        if (_selectedItem is null || CanDismissItem(_selectedItem) is false) return;

        await HandleItemDismiss(_selectedItem);
    }

    internal void HandleItemFocusIn(BitPivotItem item)
    {
        MoveFocus(item);
    }

    internal void HandleItemDragStart(BitPivotItem item)
    {
        if (GetItemReorderable(item) is false) return;

        var previousDragItem = _dragItem;
        var previousDragOverItem = _dragOverItem;

        _dragItem = item;
        _dragOverItem = null;

        RefreshItems(previousDragItem, previousDragOverItem, item);
    }

    internal void HandleItemDragEnter(BitPivotItem item)
    {
        if (_dragItem is null || _dragItem == item) return;
        if (GetItemReorderable(item) is false) return;
        if (_dragOverItem == item) return;

        var previousDragOverItem = _dragOverItem;

        _dragOverItem = item;

        RefreshItems(previousDragOverItem, item);
    }

    internal void HandleItemDragEnd()
    {
        if (_dragItem is null && _dragOverItem is null) return;

        var previousDragItem = _dragItem;
        var previousDragOverItem = _dragOverItem;

        _dragItem = null;
        _dragOverItem = null;

        RefreshItems(previousDragItem, previousDragOverItem);
    }

    internal async Task HandleItemDrop(BitPivotItem item)
    {
        var dragged = _dragItem;

        HandleItemDragEnd();

        if (dragged is null || dragged == item) return;
        if (GetItemReorderable(item) is false) return;

        await ReorderItem(dragged, _allItems.IndexOf(item));
    }

    // The keys of the WAI-ARIA tabs pattern, which reach this handler from every item of the header:
    // the tab itself is a div rather than a button, so none of them are handled natively. Their default
    // action (scrolling the page) is suppressed by UpdatePreventedKeys rather than here.
    internal async Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        if (Disabled) return;

        var current = _focusedItem is not null && IsItemFocusable(_focusedItem) ? _focusedItem : GetActiveItem();

        // The tab is a div rather than a button (it can hold a dismiss button of its own), so the
        // activation keys of the WAI-ARIA tabs pattern are handled here instead of natively.
        if (e.Key is "Enter" or " ")
        {
            if (current is null) return;

            await HandleItemClick(current);
            return;
        }

        if (e.Key is "Delete")
        {
            if (current is null || GetItemDismissible(current) is false) return;

            await HandleItemDismiss(current);
            return;
        }

        // Ctrl and an arrow moves the focused tab itself rather than the focus, which is the keyboard
        // half of the drag that reorders a header.
        if (e.CtrlKey && current is not null && GetItemReorderable(current))
        {
            // The direction the header is laid out in, a page's or a content's included, read only for the keys
            // that act on it since one Dir does not name costs a round trip.
            var isRtl = _isVertical is false && await IsRtlArrowAsync(_js, e.Key, _headerRef);

            var forward = _isVertical
                            ? e.Key is "ArrowDown"
                            : (isRtl ? e.Key is "ArrowLeft" : e.Key is "ArrowRight");
            var backward = _isVertical
                            ? e.Key is "ArrowUp"
                            : (isRtl ? e.Key is "ArrowRight" : e.Key is "ArrowLeft");

            if (forward || backward)
            {
                var from = _allItems.IndexOf(current);
                var step = forward ? 1 : -1;
                var to = from + step;

                // A tab that is not shown is not a place another one can be moved to either, so the move
                // steps over it and lands on the next tab that is really in the header.
                while (to >= 0 && to < _allItems.Count && IsItemSelectable(_allItems[to]) is false)
                {
                    to += step;
                }

                await ReorderItem(current, to);

                _focusAfterRender = true;
                return;
            }
        }

        if (Navigable is false) return;

        var focusables = _allItems.Where(IsItemFocusable).ToList();
        if (focusables.Count == 0) return;

        var index = current is null ? -1 : focusables.IndexOf(current);

        int next;
        switch (e.Key)
        {
            // The direction the header is laid out in, a page's or a content's included, read only for the keys
            // that act on it, and only once nothing else turned them away, since one Dir does not name costs a
            // round trip.
            case "ArrowRight":
                if (_isVertical) return;
                next = index < 0 ? 0 : (await IsRtlArrowAsync(_js, e.Key, _headerRef) ? index - 1 : index + 1);
                break;
            case "ArrowLeft":
                if (_isVertical) return;
                next = index < 0 ? 0 : (await IsRtlArrowAsync(_js, e.Key, _headerRef) ? index + 1 : index - 1);
                break;
            case "ArrowDown":
                if (_isVertical is false) return;
                next = index < 0 ? 0 : index + 1;
                break;
            case "ArrowUp":
                if (_isVertical is false) return;
                next = index < 0 ? 0 : index - 1;
                break;
            case "Home":
                next = 0;
                break;
            case "End":
                next = focusables.Count - 1;
                break;
            default:
                return;
        }

        // The navigation wraps around at both ends of the header unless it is asked not to, in which
        // case it simply stops there.
        if (next < 0)
        {
            if (Loop is false) return;
            next = focusables.Count - 1;
        }
        else if (next >= focusables.Count)
        {
            if (Loop is false) return;
            next = 0;
        }

        var item = focusables[next];

        _scrollTarget = item;

        MoveFocus(item);

        await FocusItem(item);

        if (SelectOnFocus)
        {
            await SelectItem(item);
        }
    }



    // The item that owns the header's tabindex: the last focused one, otherwise the selected one,
    // otherwise the first item that can take the focus.
    private BitPivotItem? GetActiveItem()
    {
        if (_focusedItem is not null && IsItemFocusable(_focusedItem)) return _focusedItem;

        if (_selectedItem is not null && IsItemFocusable(_selectedItem)) return _selectedItem;

        return _allItems.FirstOrDefault(IsItemFocusable);
    }

    // The tabs draw themselves out of the state of the pivot as soon as they are told, so all of it moves first. The tab
    // stop can move to a third tab: selecting a folded one hands it to the first tab still in the header.
    private void MoveSelection(BitPivotItem item, bool moveFocus = false)
    {
        var previousItem = _selectedItem;
        var previousActiveItem = GetActiveItem();

        _selectedItem = item;
        _scrollTarget = item;
        _successorLeadingItems = null;

        if (moveFocus)
        {
            _focusedItem = item;
        }

        previousItem?.SetIsSelected(false);
        item.SetIsSelected(true);

        var activeItem = GetActiveItem();

        if (activeItem != previousActiveItem)
        {
            RefreshItems(previousActiveItem, activeItem);
        }
    }

    // Moves the selection of a removed tab to the nearest one that can take it: the first one after the tabs that were
    // ahead of it, otherwise the last one of those.
    private void SelectSuccessor()
    {
        if (_successorLeadingItems is null || IsDisposing) return;

        var index = _allItems.FindLastIndex(i => _successorLeadingItems.Contains(i)) + 1;

        _successorLeadingItems = null;

        var next = _allItems.Skip(index).FirstOrDefault(IsItemSelectable)
                ?? _allItems.Take(index).LastOrDefault(IsItemSelectable);

        if (next is not null)
        {
            MoveSelection(next);
        }

        _ = AssignSelectedKey(next?.Key);

        StateHasChanged();
    }

    // SelectItem raises OnChange itself. A selection moved by a tab that came or went is reported here, once the render
    // it happened in has gone through, and the one the pivot starts with is no change.
    private async Task ReportSelection()
    {
        if (_selectedItem == _reportedItem) return;

        var isChange = _selectionStarted && _selectedItem is not null;

        _selectionStarted = true;
        _reportedItem = _selectedItem;

        if (isChange)
        {
            await OnChange.InvokeAsync(_selectedItem);
        }
    }

    // Whether the item can hold the selection at all, which is the focusable test without the fold:
    // an overflowed tab is out of the header, but its panel is still what the pivot would show.
    private static bool IsItemSelectable(BitPivotItem item)
    {
        return item.Disabled is false && item.Visibility == BitVisibility.Visible;
    }

    // An item folded into the overflow menu is hidden, so it can neither hold the tabindex of the
    // header nor be reached by the arrow keys; the menu is what gets to it instead.
    private bool IsItemFocusable(BitPivotItem item)
    {
        if (IsItemSelectable(item) is false) return false;

        return _overflowItemSet.Contains(item) is false;
    }

    private async Task FocusItem(BitPivotItem? item)
    {
        if (item is null) return;

        await item.RootElement.FocusSafelyAsync();
    }

    private async Task ReorderItem(BitPivotItem item, int newIndex)
    {
        if (OnItemReorder.HasDelegate is false) return;

        var oldIndex = _allItems.IndexOf(item);

        if (oldIndex < 0 || newIndex < 0 || newIndex >= _allItems.Count || oldIndex == newIndex) return;

        // An item that is not reorderable is pinned where it is, so it is not a place another one can
        // be moved to either.
        if (GetItemReorderable(_allItems[newIndex]) is false) return;

        // The handler moves the item in the markup, which moves the element of the tab without registering anything,
        // so the order the header is laid out in is read back once the render that moved it has gone through: the arrow
        // keys and the indexes of the next reorder go by it. Asked for on both sides of the handler, since a handler
        // that awaits lets that render through before it returns.
        _orderCheckNeeded = true;

        await OnItemReorder.InvokeAsync(new BitPivotReorderEventArgs
        {
            Item = item,
            OldIndex = oldIndex,
            NewIndex = newIndex
        });

        _orderCheckNeeded = true;
    }

    // The items are registered as they are created, which stops being the order they are declared in as
    // soon as one of them is added after the first render: it is created last, whatever its place in the
    // markup. Everything the pivot does by position - the arrow keys, the neighbour a dismissed tab
    // hands the focus to, the indexes the overflow fold is reported with - reads the header the way it
    // is laid out, so the list is put back into the order the elements themselves are in.
    private async Task SortItemsByDomOrder()
    {
        string[]? ids = null;

        try
        {
            ids = await _js.BitPivotGetItemsOrder(_headerRef);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        catch (JSException) { } // the header is not in the dom anymore

        if (ids is null || ids.Length != _allItems.Count) return;

        var order = new Dictionary<string, int>(ids.Length);
        for (var i = 0; i < ids.Length; i++)
        {
            order[ids[i]] = i;
        }

        var changed = false;
        for (var i = 0; i < _allItems.Count; i++)
        {
            if (order.TryGetValue(_allItems[i]._Id, out var index) && index == i) continue;

            changed = true;
            break;
        }

        if (changed is false) return;

        _allItems = [.. _allItems.OrderBy(i => order.TryGetValue(i._Id, out var index) ? index : int.MaxValue)];
        _itemPositionsStale = true;

        RefreshAllItems();

        StateHasChanged();
    }

    // The tabindex of an item is state the pivot owns, but the item is what renders it, and Blazor
    // skips re-rendering a child whose own parameters have not changed - so the items are asked to
    // render themselves whenever the roving tabindex moves from one of them to another. Nothing is
    // asked of them when the move leaves the same item holding it, which is the common case of a
    // click: the focus lands on the tab a moment before the click that selects it.
    private void MoveFocus(BitPivotItem? item)
    {
        if (IsDisposed) return;

        var previous = GetActiveItem();

        _focusedItem = item;

        var current = GetActiveItem();

        if (current == previous) return;

        RefreshItems(previous, current);
    }

    // Only the items whose share of what the pivot renders for them has actually moved are asked to
    // render themselves: a drag touches at most the two ends of the move it is making, and the roving
    // tabindex at most the item that was holding it and the one taking it over.
    private void RefreshItems(params BitPivotItem?[] items)
    {
        if (IsDisposed) return;

        foreach (var item in items)
        {
            item?.Refresh();
        }
    }

    // The fold of the overflow menu and a reordering of the header change what is rendered for every
    // one of the items at once, so those two are what the whole list is asked for.
    private void RefreshAllItems()
    {
        if (IsDisposed) return;

        foreach (var item in _allItems)
        {
            item.Refresh();
        }
    }

    private void EnsureItemPositions()
    {
        if (_itemPositionsStale is false) return;

        _itemPositionsStale = false;
        _itemPositions.Clear();

        foreach (var item in _allItems)
        {
            if (item.Visibility != BitVisibility.Visible) continue;

            _itemPositions[item] = _itemPositions.Count + 1;
        }

        _visibleItemCount = _itemPositions.Count;
    }

    // Called from the render of the panels: the selected tab is the one that has been shown, and
    // KeepMounted is what keeps its panel around after the selection has moved on, turned on later included.
    private void TrackMountedItem()
    {
        if (_selectedItem is null) return;

        _mountedItems.Add(_selectedItem);
    }

    private void SelectKeyInternal(string? key)
    {
        _pendingKeyItem = null;

        // The key of the tab that is already selected asks for nothing. Looking it up would find the first tab carrying
        // it instead, which is another one when the tabs have no key of their own.
        if (_selectedItem is not null && _selectedItem.Key == key) return;

        var newItem = _allItems.FirstOrDefault(i => i.Key == key);

        if (newItem is null)
        {
            // The key can be the key of a tab that is being added in the very same render - adding a tab
            // and selecting it is one gesture - and that tab has not registered itself yet, so the key is
            // left alone and looked at again once the render it came with has gone through.
            _keyCheckNeeded = true;
            return;
        }

        if (IsItemSelectable(newItem) is false)
        {
            // It can be enabled or shown by the very same render, so it is decided once its parameters have arrived.
            _pendingKeyItem = newItem;
            return;
        }

        _ = SelectItem(newItem, fromKey: true);
    }

    // The new key cannot be honored, so the bound value goes back to the key of the item that is
    // actually selected instead of being left pointing at a tab that is not shown. Assigning the key
    // that is already there is a no-op, which is what keeps this from looping.
    private void RevertSelectedKey()
    {
        if (_selectedItem is not null && _selectedItem.Key != SelectedKey)
        {
            _ = AssignSelectedKey(_selectedItem.Key);
        }
    }

    private string GetItemStyle(BitPivotItem? item)
    {
        return BitStringJoin.Join(';',
            // The same mapping the base class uses for the visibility of any element, which this had
            // the two values of the other way around.
            item?.Visibility switch
            {
                BitVisibility.Hidden => "visibility:hidden",
                BitVisibility.Collapsed => "display:none",
                _ => null
            },
            Styles?.Body,
            item?.BodyStyle,
            item != _selectedItem ? "display:none" : null) ?? string.Empty;
    }

    private string GetItemClass(BitPivotItem? item)
    {
        return BitStringJoin.Join(' ', item?.Disabled is true ? "disabled" : null, Classes?.Body, item?.BodyClass) ?? string.Empty;
    }

    private void OnSetSelectedKey()
    {
        SelectKeyInternal(SelectedKey);
    }

    private void ToggleMenu()
    {
        if (Disabled) return;

        if (_isMenuOpen)
        {
            CloseMenu();
            return;
        }

        OpenMenu();
    }

    // The menu opens on the item it would be closed on: the selected one when it is one of the folded
    // ones, so that the menu of a header whose selection is out of sight starts where the user left it.
    private void OpenMenu()
    {
        _isMenuOpen = true;
        _menuFocusIndex = -1;
        // A menu opened again is a fresh one, so nothing typed into it before carries over.
        _typeahead.Reset();

        for (var i = 0; i < _overflowItems.Count; i++)
        {
            if (GetMenuItem(i) != _selectedItem) continue;

            _menuFocusIndex = i;
            break;
        }

        if (_menuFocusIndex < 0)
        {
            MoveMenuFocusFrom(0, 1);
        }

        _focusMenuAfterRender = true;
    }

    private void CloseMenu()
    {
        _isMenuOpen = false;
        _menuFocusIndex = -1;
    }

    private BitPivotItem? GetMenuItem(int index)
    {
        return (index >= 0 && index < _overflowItems.Count) ? _overflowItems[index] : null;
    }

    private void MoveMenuFocus(int step)
    {
        var count = _overflowItems.Count;
        if (count == 0) return;

        var start = _menuFocusIndex + step;
        if (start < 0) start = count - 1;
        else if (start >= count) start = 0;

        MoveMenuFocusFrom(start, step);
    }

    private void MoveMenuFocusFrom(int start, int step)
    {
        var count = _overflowItems.Count;
        if (count == 0) return;

        var index = start;
        for (var i = 0; i < count; i++)
        {
            if (GetMenuItem(index)?.Disabled is false)
            {
                _menuFocusIndex = index;
                return;
            }

            index += step;
            if (index < 0) index = count - 1;
            else if (index >= count) index = 0;
        }
    }

    // The keys of the WAI-ARIA menu pattern, which the overflow menu answers to on its own: the
    // tablist around it navigates tabs, and the menu is a menu.
    private async Task HandleMenuKeyDown(KeyboardEventArgs e)
    {
        if (_isMenuOpen is false) return;

        switch (e.Key)
        {
            case "Escape":
                await CloseMenuAndFocusButton();
                return;

            case "Tab":
                // Closing the menu takes the element the focus is on out of the page, so the focus goes
                // back to the button that holds it rather than dropping all the way to the document body.
                await CloseMenuAndFocusButton();
                return;

            case "Enter":
            case " ":
                var item = GetMenuItem(_menuFocusIndex);
                if (item is null) return;
                await SelectFromMenu(item);
                return;

            case "ArrowDown":
                MoveMenuFocus(1);
                break;

            case "ArrowUp":
                MoveMenuFocus(-1);
                break;

            case "Home":
                MoveMenuFocusFrom(0, 1);
                break;

            case "End":
                MoveMenuFocusFrom(_overflowItems.Count - 1, -1);
                break;

            default:
                if (MoveMenuFocusToCharacter(e) is false) return;
                break;
        }
    }

    // The type-ahead of the WAI-ARIA menu pattern, which is the quick way through a menu holding a long fold, with the
    // rules every typeahead of the library shares (BitTypeahead): the keys typed in quick succession are one search
    // string, the same character typed again cycles through the items starting with it, wrapping around, and the
    // labels are matched in the current culture. The disabled items are stepped over.
    private bool MoveMenuFocusToCharacter(KeyboardEventArgs e)
    {
        if (e.Key is not { Length: 1 } || e.CtrlKey || e.AltKey || e.MetaKey) return false;

        var index = _typeahead.Find(e.Key, _overflowItems.Count, _menuFocusIndex,
                                    i => _overflowItems[i].HeaderText.HasValue() ? _overflowItems[i].HeaderText : _overflowItems[i].Title,
                                    i => _overflowItems[i].Disabled);
        if (index < 0) return false;

        _menuFocusIndex = index;
        return true;
    }

    // The button that opens the menu answers to the keys of a menu button: the arrows open it and step
    // into it, and Escape closes it again.
    private void HandleMoreKeyDown(KeyboardEventArgs e)
    {
        if (Disabled) return;

        if (e.Key is "Escape")
        {
            CloseMenu();
            return;
        }

        if (e.Key is not ("ArrowUp" or "ArrowDown")) return;

        if (_isMenuOpen is false)
        {
            OpenMenu();

            if (e.Key is "ArrowUp")
            {
                MoveMenuFocusFrom(_overflowItems.Count - 1, -1);
            }

            return;
        }

        MoveMenuFocus(e.Key is "ArrowDown" ? 1 : -1);

        _focusMenuAfterRender = true;
    }

    private async Task CloseMenuAndFocusButton()
    {
        CloseMenu();

        StateHasChanged();

        await _moreRef.FocusSafelyAsync();
    }

    private async Task SelectFromMenu(BitPivotItem item)
    {
        CloseMenu();

        // A disabled or hidden item cannot take the selection from the menu either, for the same reason
        // SelectKeyInternal refuses it: the selection would be left on a tab that is not shown.
        if (Disabled || IsItemSelectable(item) is false)
        {
            StateHasChanged();
            return;
        }

        await SelectItem(item);

        await item.OnClick.InvokeAsync();

        await OnItemClick.InvokeAsync(item);

        if (_jsSetup)
        {
            try
            {
                // The new fold is read from the refresh itself rather than waited for on the callback,
                // since it is what decides where the focus goes just below.
                ApplyOverflowItems(await _js.BitPivotRefresh(UniqueId));
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        // The tab the menu was closed on usually stays folded away, so the focus goes back to the button
        // that holds it rather than to an element that is not in the header anymore. Selecting it can
        // just as well have left the header with room for all of its tabs again, and the button is not
        // shown at all then: focusing it would silently drop the focus to the document body.
        if (_overflowItemSet.Contains(item) is false)
        {
            await FocusItem(item);
            return;
        }

        await _moreRef.FocusSafelyAsync();
    }

    private async Task HandleAddClick()
    {
        if (Disabled) return;

        await OnAdd.InvokeAsync();
    }

    private async Task Slide(bool forward)
    {
        if (Disabled || _jsSetup is false) return;

        try
        {
            await _js.BitPivotSlide(UniqueId, forward);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        try
        {
            if (_preventedKeys is not null)
            {
                await _js.BitPivotDisposeKeys(_HeaderId);
            }

            if (_dotnetObj is not null)
            {
                await _js.BitPivotDispose(UniqueId);
                await _js.BitUtilsDisposePreventDefaultKeys(_MenuId);
                await _js.BitUtilsDisposePreventDefaultKeys(_MoreId);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        if (_dotnetObj is not null)
        {
            _dotnetObj.Dispose();
            _dotnetObj = null;
        }

        await base.DisposeAsync(disposing);
    }
}
