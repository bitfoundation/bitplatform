using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components.Routing;

namespace Bit.BlazorUI;

/// <summary>
/// A navigation pane (Nav) provides links to the main areas of an app or site.
/// </summary>
/// <remarks>
/// The nav renders a list of links (or buttons, for the items without a URL) that the Tab key reaches one by
/// one, and the arrow keys, Home, End and type-ahead move through as the WAI-ARIA tree pattern describes:
/// Up and Down walk the visible items, Right expands a collapsed item and then steps into it, Left collapses
/// an expanded item and then steps out to its parent, and the asterisk expands every sibling at a level.
/// <br />
/// Give the nav an accessible name through <see cref="BitComponentBase.AriaLabel"/> when a page holds more
/// than one navigation landmark, since assistive technologies cannot tell two unlabeled ones apart.
/// <br />
/// The defaults of every nav of a page can be set at once through a <see cref="BitNavParams"/> handed to a
/// <see cref="BitParams"/>.
/// </remarks>
public partial class BitNav<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : BitComponentBase where TItem : class
{
    internal List<TItem> _items = [];
    private BitInPageHref? _inPageHref;
    private bool _selectionDirty;
    // The item an option of the interactive first render was selected as, before the render that reports it.
    private TItem? _unreportedSelection;
    private bool _expandSelectedPending;
    private bool _optionsOrderDirty;
    // What the items draw of the nav itself, as of the last parameter pass that changed it, and the version each change
    // takes (see _BitNavChild.ShouldRender), with the selection the options were last rendered for.
    private ItemsRenderInputs _itemsRenderInputs;
    private int _itemsRenderVersion;
    private TItem? _refreshedSelection;
    private TItem? _focusedItem;
    private TItem? _pendingFocusItem;
    private readonly BitTypeahead _typeahead = new();
    internal Dictionary<TItem, bool> _itemExpandStates = [];
    private readonly HashSet<TItem> _initializedItems = [];
    // The tree as SyncItems last read it, every item ahead of its children, for telling one that is unchanged.
    private readonly List<TItem> _syncedTree = [];
    // What each item answers to across a rebuild of the tree: its key, or failing one its place in the tree,
    // the same way the rendered items are keyed.
    private readonly Dictionary<TItem, string> _itemIdentities = [];
    private readonly Dictionary<TItem, ElementReference> _itemElements = [];
    // The items the selected item is nested in, found once and read by every collapsed branch that renders
    // rather than walked again below each of them; reset whenever the tree may have changed shape.
    private TItem? _selectedAncestorsOf;
    private List<TItem>? _selectedAncestors;
    private BitNavCurrentUrlMatcher<TItem>? _currentUrlMatcher;
    // What a search of the container left of the items (see FilterItems), both null while none is in place.
    private HashSet<TItem>? _filteredOutItems;
    private HashSet<TItem>? _passedThroughItems;
    private bool _filterDirty;



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private NavigationManager _navigationManager { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the nav component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple nav components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitNavParams.ParamName)]
    public BitNavParams? CascadingParameters { get; set; }



    /// <summary>
    /// Collapses all items and children.
    /// </summary>
    public void CollapseAll(TItem? item = null)
    {
        (item is null ? _items : [item]).ToList().ForEach(it => ToggleItemAndChildren(it, false));

        RefreshOptions();
        StateHasChanged();
    }

    /// <summary>
    /// Expands all items and children in non-SingleExpand mode.
    /// </summary>
    public void ExpandAll(TItem? item = null)
    {
        if (SingleExpand) return;

        (item is null ? _items : [item]).ToList().ForEach(it => ToggleItemAndChildren(it, true));

        RefreshOptions();
        StateHasChanged();
    }

    /// <summary>
    /// Toggles an item. Does nothing while <see cref="NoCollapse"/> is set, since every branch is shown then.
    /// </summary>
    public async Task ToggleItem(TItem item)
    {
        if (item is null) return;

        // A nav without expanders shows every branch whatever its state says, so a toggle would change
        // nothing on screen while still reporting one through OnItemToggle.
        if (NoCollapse) return;

        var isExpanded = GetItemExpanded(item) is false;

        if (SingleExpand && isExpanded)
        {
            // The single-expand mode keeps a single open path, so the whole tree is closed and only the
            // path down to this item is opened again. Reading the state of the tree rather than
            // remembering the last toggled item keeps it correct no matter how the branch that is
            // currently open got opened (a click, the selection, the initial IsExpanded of an item, ...).
            foreach (var root in _items.ToList())
            {
                ToggleItemAndChildren(root, false);
            }

            ToggleItemAndParents(_items, item, true);
        }
        else
        {
            SetItemExpanded(item, isExpanded);
        }

        RefreshOptions();
        StateHasChanged();

        await OnItemToggle.InvokeAsync(item);
    }

    /// <summary>
    /// Expands an item, and does nothing when it is already expanded (which every item is while <see cref="NoCollapse"/> is set).
    /// </summary>
    public Task ExpandItem(TItem item) => item is null || IsItemOpen(item) ? Task.CompletedTask : ToggleItem(item);

    /// <summary>
    /// Collapses an item, and does nothing when it is already collapsed or while <see cref="NoCollapse"/> is set.
    /// </summary>
    public Task CollapseItem(TItem item) => item is not null && NoCollapse is false && GetItemExpanded(item) ? ToggleItem(item) : Task.CompletedTask;

    /// <summary>
    /// Whether the children of an item are currently shown, which is always the case while <see cref="NoCollapse"/> is set.
    /// </summary>
    public bool IsItemExpanded(TItem item) => item is not null && IsItemOpen(item);

    /// <summary>
    /// Selects an item programmatically, exactly like a click on that item would in the manual mode.
    /// </summary>
    public Task SelectItem(TItem? item) => SetSelectedItem(item);

    /// <summary>
    /// Moves the focus to an item of the nav, opening the branches it is nested in when it is not
    /// rendered yet.
    /// </summary>
    public ValueTask FocusItem(TItem item)
    {
        if (item is null) return ValueTask.CompletedTask;

        // Whether the item is on screen is read from the expansion state of the branches it is nested in,
        // rather than from the presence of a registered element: the options API keeps the children of a
        // collapsed item rendered (hidden) to keep their registrations alive, so an element exists long
        // before the item is reachable and focusing it would move the focus onto a display:none element.
        // An item a search has filtered out is off the screen as well, and no branch opened brings it back.
        if (IsFilteredOut(item) || IsPassedThrough(item)) return ValueTask.CompletedTask;

        if (IsItemOnScreen(item) && _itemElements.ContainsKey(item)) return FocusItemElement(item);

        // A static group header is a label rather than a control, so it has no element that could ever take
        // the focus, and a request for it would be left pending forever.
        if (IsStaticGroupHeader(item)) return ValueTask.CompletedTask;

        // The item is inside a collapsed branch, so there is no element to focus yet: the path down to it
        // is opened and the focus is moved once the render that brings it on screen has registered its
        // element. An item that is not in the tree at all has no path to open and no element that will
        // ever register, so no focus request is left pending for it.
        if (ToggleItemAndParents(_items, item, true) is false) return ValueTask.CompletedTask;

        _focusedItem = item;
        _pendingFocusItem = item;

        RefreshOptions();
        StateHasChanged();

        return ValueTask.CompletedTask;
    }



    internal void RegisterOption(BitNavOption option)
    {
        var item = (option as TItem)!;

        _items.Add(item);
        _optionsOrderDirty = true;

        StateHasChanged();
    }

    // Flags that an option has registered below another one, where it lands at the end of its parent's list no
    // matter where in the markup it sits. Only that parent re-renders for it, so a nav that keeps the markup
    // order renders as well, for the after-render pass that reads the order back.
    internal void MarkOptionsOrderDirty()
    {
        _optionsOrderDirty = true;

        if (AutoReorderOptions && IsRendered)
        {
            StateHasChanged();
        }
    }

    // Reorders the registered options, at every level of the tree, by the DOM order of the markers they
    // rendered, since an option that is rendered conditionally (or moved) after the first render registers
    // itself at the end of its list no matter where in the markup it sits. Those lists are what the arrow keys,
    // Home, End and type-ahead walk, so a nav whose options change would otherwise be walked in an order other
    // than the one it is read in. Opt-in via AutoReorderOptions.
    internal void ReorderOptions(string[] orderedOptionIds)
    {
        if (orderedOptionIds.Length == 0) return;

        Dictionary<string, int> positions = [];
        for (var i = 0; i < orderedOptionIds.Length; i++)
        {
            positions.TryAdd(orderedOptionIds[i], i);
        }

        var changed = false;

        var roots = OrderByMarkup(_items, positions);
        if (roots.SequenceEqual(_items) is false)
        {
            _items = roots;
            changed = true;
        }

        foreach (var option in Flatten(_items).OfType<BitNavOption>())
        {
            var children = OrderByMarkup(option.ChildItems, positions);
            if (children.SequenceEqual(option.ChildItems)) continue;

            option.ChildItems = children;
            changed = true;
        }

        if (changed is false) return;

        // The automatic mode selects the first item that matches the current URL, so the item that wins a tie
        // between two matching options is the one that comes first in the new order.
        MarkSelectionDirty();
        InvalidateSelectedAncestors();

        OnOptionsChanged?.Invoke();

        RefreshOptions();
        StateHasChanged();
    }

    // Emits the marker attribute the DOM read-back recovers the markup order of the options from. Only
    // rendered while AutoReorderOptions is enabled (to keep the attribute off every other nav) and only for
    // options: the Items collection is already in the order it is rendered in.
    internal Dictionary<string, object>? GetItemMarkerAttributes(TItem item)
    {
        if (AutoReorderOptions is false) return null;
        if (item is not BitNavOption option) return null;

        return new() { [BitNavOption._OPTION_ID_ATTRIBUTE] = option._OptionId };
    }

    internal void UnregisterOption(BitNavOption option)
    {
        if (IsDisposing) return;

        var item = (option as TItem)!;

        _items.Remove(item);
        _itemExpandStates.Remove(item);
        _itemElements.Remove(item);

        StateHasChanged();
    }

    // The first option pointing at the current URL is the selected one, so only the selected one going hands the selection
    // on - unless the whole nav is going, which leaves nobody to hand it to.
    internal void OnOptionDisposed(BitNavOption option)
    {
        if (IsDisposing) return;

        InvalidateSelectedAncestors();

        OnOptionsChanged?.Invoke();

        if (IsSelected(option as TItem))
        {
            SetSelectedItemByCurrentUrl();
        }
    }

    internal void RegisterItemElement(TItem item, ElementReference element)
    {
        _itemElements[item] = element;

        // A focus request that had to open a collapsed branch waits for the element of the item, which only
        // exists once the child that renders it has rendered: that happens after the nav's own
        // OnAfterRender, so the request is served here instead of being dropped there.
        if (_pendingFocusItem is null || AreEqual(_pendingFocusItem, item) is false) return;

        _pendingFocusItem = null;

        _ = FocusItemElement(item).AsTask();
    }

    // The element is handed over as well, so a caller only drops its own registration: an item that is
    // rendered by another child by now (a reordered collection re-keys the children onto other items)
    // keeps the registration that child has just made.
    internal void UnregisterItemElement(TItem item, ElementReference element)
    {
        if (IsDisposing) return;

        if (_itemElements.TryGetValue(item, out var registered) && registered.Id != element.Id) return;

        _itemElements.Remove(item);
    }

    internal void SetFocusedItem(TItem item)
    {
        _focusedItem = item;
    }

    /// <summary>
    /// Whether an item is the selected one. The comparison goes through the default equality comparer of
    /// the item type, so a record or any other value-equal item type highlights the selection correctly.
    /// </summary>
    internal bool IsSelected(TItem? item) => AreEqual(item, SelectedItem);

    /// <summary>
    /// Whether the selected item is nested somewhere below an item, at any depth.
    /// </summary>
    internal bool HasSelectedDescendant(TItem item)
    {
        if (SelectedItem is null) return false;

        if (_selectedAncestors is null || AreEqual(_selectedAncestorsOf, SelectedItem) is false)
        {
            _selectedAncestors = [];
            _selectedAncestorsOf = SelectedItem;

            if (CollectAncestors(_items, SelectedItem, _selectedAncestors) is false)
            {
                _selectedAncestors.Clear();
            }
        }

        return _selectedAncestors.Contains(item);
    }

    // Drops the ancestors of the selected item found so far, for a tree that may have changed shape: the nav
    // re-renders, or an option is added to or removed from any level of it.
    internal void InvalidateSelectedAncestors()
    {
        _selectedAncestors = null;
    }

    // Tells the component the nav is rendered by (BitNavPanel) that an option was added, removed or moved, at any level.
    internal Action? OnOptionsChanged { get; set; }

    // The same, for an option that says something else than it did (see BitNavOption.OnParametersSet).
    internal Action<TItem>? OnOptionEdited { get; set; }

    // Tells it of a click on the item that is selected already, which OnItemClick is not raised for without Reselectable.
    internal EventCallback<TItem> OnSelectedItemClick { get; set; }

    // Whether the component the nav is rendered by says when the options may have been reordered (FlagOptionsOrder), since
    // it renders the nav far more often than the page hands it other options.
    internal bool IsOptionsOrderTold { get; set; }

    internal void FlagOptionsOrder() => _optionsOrderDirty = true;

    // Shows only the items a search found below the roots, each with its whole branch, or all of them again for null. The
    // options render themselves where the markup puts them and register as they do, so they cannot be left out of the list,
    // and the groups of the Grouped render type say what the items below them belong to: an item that is filtered out stays
    // rendered but hidden, and one that only leads to a found item is passed through - what was found below it is listed
    // whether it is open or not, in place of its own row (see IsRowless). The items are drawn with it on the next parameter
    // pass, which every render of the container brings.
    internal void FilterItems(IEnumerable<TItem>? found, IEnumerable<TItem> roots)
    {
        if (found is null && _filteredOutItems is null) return;

        if (found is null) OpenPathToFocusedItem();

        _filterDirty = true;
        _filteredOutItems = null;
        _passedThroughItems = null;

        if (found is null) return;

        var shown = found.ToHashSet();
        _filteredOutItems = [];
        _passedThroughItems = [];

        foreach (var item in roots)
        {
            LeadsToFound(item);
        }

        bool LeadsToFound(TItem item)
        {
            if (shown.Contains(item)) return true;

            var leads = false;
            foreach (var child in GetChildItems(item))
            {
                leads |= LeadsToFound(child);
            }

            (leads ? _passedThroughItems : _filteredOutItems).Add(item);

            return leads;
        }
    }

    // A found item is on screen whether the branches it is nested in are open or not, so the end of the search would hide
    // the one that has the focus with a collapsed one, and the browser would drop the focus out of the nav.
    private void OpenPathToFocusedItem()
    {
        if (_focusedItem is null || IsFilteredOut(_focusedItem)) return;

        List<TItem> path = [];
        if (CollectAncestors(_items, _focusedItem, path) is false) return;

        foreach (var ancestor in path.Where(IsPassedThrough))
        {
            SetItemExpanded(ancestor, true);
        }
    }

    internal bool IsFilteredOut(TItem item) => _filteredOutItems?.Contains(item) is true;

    internal bool IsPassedThrough(TItem item) => _passedThroughItems?.Contains(item) is true;

    // Whether an item a search passes through draws no row of its own, only what was found below it. A group of the Grouped
    // render type keeps its header, as a label: without it, what was found in the group would read as part of the one above.
    internal bool IsRowless(TItem item)
        => IsPassedThrough(item) && (RenderType is not BitNavRenderType.Grouped || _items.Any(root => AreEqual(root, item)) is false);



    protected override string RootElementClass => "bit-nav";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(FitWidth, "bit-nav-ftw");
        parts.Add(FullWidth, "bit-nav-flw");

        parts.Add(IconOnly, "bit-nav-ion");

        // Size, Accent and Color publish nothing while they are unset, which is what lets the stylesheet tell a
        // default from a choice: the public --bit-Nav-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Size(Size, "bit-nav"));

        parts.Add(Accent switch
        {
            BitColor.Primary => "bit-nav-apri",
            BitColor.Secondary => "bit-nav-asec",
            BitColor.Tertiary => "bit-nav-ater",
            BitColor.Info => "bit-nav-ainf",
            BitColor.Success => "bit-nav-asuc",
            BitColor.Warning => "bit-nav-awrn",
            BitColor.SevereWarning => "bit-nav-aswr",
            BitColor.Error => "bit-nav-aerr",
            BitColor.PrimaryBackground => "bit-nav-apbg",
            BitColor.SecondaryBackground => "bit-nav-asbg",
            BitColor.TertiaryBackground => "bit-nav-atbg",
            BitColor.PrimaryForeground => "bit-nav-apfg",
            BitColor.SecondaryForeground => "bit-nav-asfg",
            BitColor.TertiaryForeground => "bit-nav-atfg",
            BitColor.PrimaryBorder => "bit-nav-apbr",
            BitColor.SecondaryBorder => "bit-nav-asbr",
            BitColor.TertiaryBorder => "bit-nav-atbr",
            _ => string.Empty,
        });

        parts.Add(Color switch
        {
            BitColor.Primary => "bit-nav-pri",
            BitColor.Secondary => "bit-nav-sec",
            BitColor.Tertiary => "bit-nav-ter",
            BitColor.Info => "bit-nav-inf",
            BitColor.Success => "bit-nav-suc",
            BitColor.Warning => "bit-nav-wrn",
            BitColor.SevereWarning => "bit-nav-swr",
            BitColor.Error => "bit-nav-err",
            BitColor.PrimaryBackground => "bit-nav-pbg",
            BitColor.SecondaryBackground => "bit-nav-sbg",
            BitColor.TertiaryBackground => "bit-nav-tbg",
            BitColor.PrimaryForeground => "bit-nav-pfg",
            BitColor.SecondaryForeground => "bit-nav-sfg",
            BitColor.TertiaryForeground => "bit-nav-tfg",
            BitColor.PrimaryBorder => "bit-nav-pbr",
            BitColor.SecondaryBorder => "bit-nav-sbr",
            BitColor.TertiaryBorder => "bit-nav-tbr",
            _ => string.Empty,
        });
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override async Task OnInitializedAsync()
    {
        // The cascade is applied before anything reads the parameters it may fill in: the initial expansion
        // state reads AllExpanded, and the initial selection reads Mode, both right here.
        CascadingParameters?.UpdateParameters(this);

        SyncItems();

        // The subscription is not tied to the mode: the mode is a parameter that can flip after the
        // component is initialized, and a nav that switched to the automatic mode later on still has to
        // follow the URL. The handler itself is the one that checks the mode.
        _navigationManager.TryAddLocationChanged(OnLocationChanged);

        if (Mode == BitNavMode.Automatic)
        {
            SetSelectedItemByCurrentUrl(isPrerender: IsStaticRender(_js));
        }
        else
        {
            if (DefaultSelectedItem is not null && SelectedItemHasBeenSet is false)
            {
                await AssignSelectedItem(DefaultSelectedItem);
            }
        }

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The Items collection is re-read here rather than only when the parameter is assigned a new
        // instance, so a collection that is mutated in place (an item appended to the same list) is
        // picked up as well.
        SyncItems();

        ExpandSelectedPath();

        // Options render their items themselves and Blazor skips re-rendering them when only the
        // nav's own parameters (Styles, IconOnly, ItemTemplate, ...) change, so a re-render is pushed to each one when
        // something they draw of the nav has changed. A template may read anything of the page, so it always has.
        if (UpdateItemsRenderVersion() || HasItemTemplates || _filterDirty || AreEqual(_refreshedSelection, SelectedItem) is false)
        {
            _filterDirty = false;

            RefreshOptions();
        }

        // A pure reorder of the options registers and unregisters nothing, so the read-back is flagged to run
        // after this render to detect it. It only mutates the lists when the order actually changed, so a set
        // of options that stayed put costs a single DOM read.
        if (AutoReorderOptions && IsOptionsOrderTold is false && (Options ?? ChildContent) is not null)
        {
            _optionsOrderDirty = true;
        }

        base.OnParametersSet();
    }

    protected override void OnAfterRender(bool firstRender)
    {
        // In Automatic mode each option requests a URL match as it registers. Running the match per
        // option is O(n^2) (each pass flattens the whole tree and matches every item), so the options
        // only flag it and the match runs once here, after the registration batch has rendered.
        if (_selectionDirty)
        {
            _selectionDirty = false;

            var unreported = _unreportedSelection;
            _unreportedSelection = null;

            SetSelectedItemByCurrentUrl();

            // The selection the first render already showed is reported here, where a match of the whole batch
            // would have reported it - unless that match moved it on, which reported the item it moved to.
            if (unreported is not null && IsSelected(unreported))
            {
                _ = OnSelectItem.InvokeAsync(unreported);
            }
        }

        base.OnAfterRender(firstRender);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The script that walks the tree on the arrow keys is called by nothing: with the lazy scripts on
        // (BitBlazorUIScripts), the nav is what loads it.
        if (firstRender) await _js.EnsureScriptAsync("Bit.BlazorUI", "BitNav");

        await ReorderOptionsByDomOrder();

        // A focus request for an item of a collapsed branch had to wait for the render that opens the
        // branch, since only then is there an element to move the focus to. The item may already carry one
        // (the options API keeps the collapsed children rendered), and the focus moves right here in that
        // case; a branch that had to create its children only registers them in their own OnAfterRender,
        // which runs after this one, so the request stays pending until RegisterItemElement serves it.
        if (_pendingFocusItem is not null && _itemElements.ContainsKey(_pendingFocusItem))
        {
            var item = _pendingFocusItem;
            _pendingFocusItem = null;

            await FocusItemElement(item);
        }

        await base.OnAfterRenderAsync(firstRender);
    }



    internal void SetItemExpanded(TItem item, bool value)
    {
        var isExpanded = GetIsExpanded(item);

        if (isExpanded is not null)
        {
            SetIsExpanded(item, value);
            return;
        }

        _itemExpandStates[item] = value;
    }

    // Whether the children of an item are shown: a nav without expanders has no way to open a branch, so
    // every branch of it is open no matter what its expansion state says - otherwise a branch that happened
    // to be collapsed would hide its children for good.
    internal bool IsItemOpen(TItem item) => NoCollapse || GetItemExpanded(item);

    // A root item of the Grouped render type that cannot be toggled - a group without children, or any group
    // of a nav without expanders - is the label of its group rather than a control, so it renders as plain
    // text that the keyboard does not stop on.
    internal bool IsStaticGroupHeader(TItem item) => IsStaticGroupHeader(item, _items.Any(root => AreEqual(root, item)));

    // The same, for a caller that already knows whether the item is a root, so no scan of the roots is needed.
    private bool IsStaticGroupHeader(TItem item, bool isRoot)
    {
        if (isRoot is false || RenderType is not BitNavRenderType.Grouped || GetIsSeparator(item)) return false;

        return NoCollapse || GetChildItems(item).Count == 0;
    }

    // The template that renders in place of the anchor (or the button) of an item, if one does: the template of the
    // item in the Replace mode, or the nav's ItemTemplate in the Replace mode for an item without a template of its
    // own. The template of an item wins over the nav's, so the mode that goes with it wins as well.
    internal RenderFragment<TItem>? GetReplacingTemplate(TItem item)
    {
        var template = GetTemplate(item);

        if (template is not null)
        {
            return GetTemplateRenderMode(item) is BitNavItemTemplateRenderMode.Replace ? template : null;
        }

        return ItemTemplate is not null && ItemTemplateRenderMode is BitNavItemTemplateRenderMode.Replace ? ItemTemplate : null;
    }

    internal bool GetItemExpanded(TItem item)
    {
        var isExpanded = GetIsExpanded(item);

        if (isExpanded is not null)
        {
            return isExpanded.Value;
        }

        // An item that has not been through SetItemExpanded yet (added after the first render, for
        // instance) is simply collapsed, so the lookup must not throw for a missing key.
        return _itemExpandStates.TryGetValue(item, out var state) && state;
    }

    internal async Task SetSelectedItem(TItem? item)
    {
        if (IsSelected(item) && Reselectable is false) return;

        if (await AssignSelectedItem(item) is false) return;

        await OnSelectItem.InvokeAsync(item);

        RefreshOptions();
        StateHasChanged();
    }

    // Told apart from the items around it only: by the key it was given, or its place among them, which is no string and
    // so never the key of another.
    internal object GetRenderKey(TItem item, int index) => GetKey(item) ?? (object)index;

    internal int ItemsRenderVersion => _itemsRenderVersion;

    // Whether the nav hands its items a template, which may read anything of the page and is a delegate that equals the
    // one before whenever its method and target do, whatever it reads.
    internal bool HasItemTemplates => ItemTemplate is not null || HeaderTemplate is not null || ItemSuffixTemplate is not null;

    // Takes a new version when something the items draw of the nav itself has changed: its parameters, the class and style
    // parts by value, since they can be changed in place. What an item draws of its own it compares itself.
    private bool UpdateItemsRenderVersion()
    {
        var inputs = new ItemsRenderInputs(Disabled, FitWidth, IconOnly, NoCollapse, ReversedChevron, AutoReorderOptions, NoNewTabHint, NewTabHint,
                                           ExpandAriaLabel, CollapseAriaLabel, ChevronCss, IndentValue, IndentPadding,
                                           IndentReversedPadding, RenderType, HasItemTemplates, BitNavItemParts.From(Classes), BitNavItemParts.From(Styles));

        if (inputs == _itemsRenderInputs) return false;

        _itemsRenderInputs = inputs;
        _itemsRenderVersion++;

        return true;
    }

    // Everything the items draw of the nav itself. Of the templates it is whether there is one (HasItemTemplates), so that the
    // last one taken away is not left drawn. The chevron is its classes, since an icon can be changed in place.
    private readonly record struct ItemsRenderInputs(bool Disabled, bool FitWidth, bool IconOnly, bool NoCollapse, bool ReversedChevron,
                                                     bool AutoReorderOptions, bool NoNewTabHint, string? NewTabHint, string? ExpandAriaLabel,
                                                     string? CollapseAriaLabel, string? ChevronCss,
                                                     int IndentValue, int IndentPadding, int IndentReversedPadding, BitNavRenderType RenderType,
                                                     bool HasTemplates, BitNavItemParts Classes, BitNavItemParts Styles);

    // Flags that the Automatic-mode selection needs to be recomputed. Called by options as they register
    // instead of matching immediately, so a batch of registrations collapses into a single match pass
    // in OnAfterRender rather than one O(n) pass per option.
    internal void MarkSelectionDirty()
    {
        _selectionDirty = true;
    }

    // Called by an option as it registers in the automatic mode. The match is only flagged, so a batch of options
    // added together collapses into the single pass of OnAfterRender. A prerender (or a static SSR page) never
    // gets to an after-render pass, though, so there an option of the first render pointing at the current URL is
    // matched right away instead, and the HTML it sends already carries the selection. The interactive render that
    // replaces a prerendered one does the same, so it shows the selection the prerender showed rather than taking
    // it away for the round trip its after-render pass waits for; that pass then reports it. Only a matching
    // option runs the match, which keeps the first render from scanning the whole tree once per option; and the
    // match still runs over the whole tree rather than selecting the option itself, so an option that registers
    // later and wins the match (a child of a parent that matches by its prefix) still takes the selection over.
    internal void OnOptionRegistered(TItem item)
    {
        MarkSelectionDirty();

        // Only the parent renders for an option added to it, so the nav is asked to as well, for its after-render pass.
        if (IsRendered)
        {
            StateHasChanged();
            return;
        }

        if (IsCurrentUrlItem(item) is false) return;

        var previous = SelectedItem;

        SetSelectedItemByCurrentUrl(isPrerender: true);

        // A prerender is only drawing the page; the interactive render that replaces it is the one that reports,
        // and only a selection that actually moved (a one-way bound SelectedItem holds it where it is).
        if (IsStaticRender(_js) is false && AreEqual(previous, SelectedItem) is false)
        {
            _unreportedSelection = SelectedItem;
        }
    }

    // Only a navigation can re-select the item that is already selected (a Reselectable nav reports the
    // destination the reader went back to): every other match - the one of the first render, the ones after the
    // items or the matching rules changed - is the nav re-checking where it already is, and reporting that as a
    // selection would fire OnSelectItem for nothing the reader did. A prerender selects without the callback
    // altogether: it is only drawing the page, and the interactive render that replaces it reports the selection
    // after its own first render, where a handler is free to call JavaScript or navigate.
    internal void SetSelectedItemByCurrentUrl(bool isNavigation = false, bool isPrerender = false)
    {
        if (IsDisposed) return;
        if (Mode is not BitNavMode.Automatic) return;

        // An item naming the very section the URL ends with is a closer match than one of the page it is in, whichever
        // of the two comes first.
        var currentItem = (CurrentUrlMatcher.HasSection ? FindItem(_items, CurrentUrlMatcher.IsCurrentSection) : null)
                       ?? FindItem(_items, IsCurrentUrlItem);

        if (isNavigation is false && IsSelected(currentItem)) return;

        _ = isPrerender ? AssignPrerenderedSelection(currentItem) : SetSelectedItem(currentItem);
    }

    // Selects from a click on a link to a place in the page, which is followed without a LocationChanged (see
    // BitNavCurrentUrlMatcher.Follow).
    internal void FollowInPageItem(TItem item, MouseEventArgs e)
    {
        if (e.StaysInTab(GetTarget(item)) is false || CurrentUrlMatcher.Follow(GetUrl(item)) is false) return;

        SetSelectedItemByCurrentUrl(isNavigation: true);
    }

    private async Task AssignPrerenderedSelection(TItem? item)
    {
        if (await AssignSelectedItem(item) is false) return;

        RefreshOptions();
        StateHasChanged();
    }



    private static bool AreEqual(TItem? first, TItem? second) => EqualityComparer<TItem?>.Default.Equals(first, second);

    // The items of one list in the order their markers were read back in. An option that has registered but has
    // not rendered its marker yet keeps its place at the end rather than being dropped from the nav altogether.
    private static List<T> OrderByMarkup<T>(IList<T> items, Dictionary<string, int> positions) where T : class
    {
        return items.Select((item, index) => (item, index, position: item is BitNavOption option && positions.TryGetValue(option._OptionId, out var p) ? p : int.MaxValue))
                    .OrderBy(e => e.position)
                    .ThenBy(e => e.index)
                    .Select(e => e.item)
                    .ToList();
    }

    private async Task ReorderOptionsByDomOrder()
    {
        if (AutoReorderOptions is false) return;
        if ((Options ?? ChildContent) is null) return;
        if (_optionsOrderDirty is false) return;

        _optionsOrderDirty = false;

        try
        {
            var orderedOptionIds = await _js.BitUtilsGetChildrenAttributes(_Id, BitNavOption._OPTION_ID_ATTRIBUTE);

            if (IsDisposed) return;

            if (orderedOptionIds is not null)
            {
                ReorderOptions(orderedOptionIds);
            }
        }
        catch (JSDisconnectedException) { } // the circuit is gone (the reader navigated away), nothing to reorder
        catch (JSException) { } // a failure on the JS side is not fatal here, the current order is kept
    }

    // The items of the whole tree, every item ahead of its children.
    private List<TItem> Flatten(List<TItem> items)
    {
        List<TItem> result = [];

        Collect(items);

        return result;

        void Collect(List<TItem> level)
        {
            foreach (var item in level)
            {
                result.Add(item);
                Collect(GetChildItems(item));
            }
        }
    }

    // The first item the match accepts, with every descendant asked before the items of the level it belongs to.
    private TItem? FindItem(List<TItem> items, Func<TItem, bool> match)
    {
        foreach (var item in items)
        {
            var found = FindItem(GetChildItems(item), match);
            if (found is not null) return found;
        }

        foreach (var item in items)
        {
            if (match(item)) return item;
        }

        return null;
    }

    // Whether the tree holds the very items SyncItems last read, in the same places, found out without a copy of it.
    private bool IsSyncedTree()
    {
        var index = 0;

        return Matches(_items) && index == _syncedTree.Count;

        bool Matches(List<TItem> level)
        {
            foreach (var item in level)
            {
                if (index == _syncedTree.Count || ReferenceEquals(_syncedTree[index], item) is false) return false;

                index++;

                if (Matches(GetChildItems(item)) is false) return false;
            }

            return true;
        }
    }

    // Whether an item points at the page the app currently sits on (see BitNavCurrentUrlMatcher).
    private bool IsCurrentUrlItem(TItem item) => CurrentUrlMatcher.IsCurrent(item);

    private BitNavCurrentUrlMatcher<TItem> CurrentUrlMatcher
        => _currentUrlMatcher ??= new(_navigationManager, GetUrl, GetAdditionalUrls, i => GetMatch(i) ?? Match ?? BitNavMatch.Exact);

    private void OnLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        if (IsDisposed) return;

        _currentUrlMatcher?.Reset();

        if (Mode is not BitNavMode.Automatic) return;

        // A new selection renders the nav (SetSelectedItem), and the in-page hrefs follow the address on their own
        // (BitInPageHref); nothing else it draws reads the address, so a navigation that leaves the selection where it was
        // draws nothing again here.
        SetSelectedItemByCurrentUrl(isNavigation: true);
    }

    // Reads the Items collection into the list the nav renders from. The content of the collection is
    // compared rather than only its identity, so a list that is mutated in place is picked up too.
    private void SyncItems()
    {
        if ((Options ?? ChildContent) is not null)
        {
            ForgetItems();
            return;
        }

        var items = Items ?? [];

        var rootChanged = _items.Count != items.Count || _items.SequenceEqual(items) is false;

        if (rootChanged)
        {
            _items = [.. items];
        }

        // The whole tree is read, not only the root list: an item appended in place to a nested ChildItems
        // collection has to go through the same initialization (and the same URL match) as one appended to
        // the root, and comparing the root list alone would never see it.
        if (rootChanged is false && IsSyncedTree()) return;

        var tree = Flatten(_items);

        _syncedTree.Clear();
        _syncedTree.AddRange(tree);

        var live = tree.ToHashSet();

        // Every live item has already been initialized and nothing else has, so the tree is exactly the one
        // the nav has read before and there is nothing to do.
        if (rootChanged is false && live.SetEquals(_initializedItems)) return;

        // The items are held by reference, so a tree rebuilt out of new instances - a page that hands over a
        // fresh list on every render - is all new items to the set above, and each would be given its initial
        // state rather than the one the reader left it in. So what the outgoing items hold is kept by identity
        // and handed to the incoming item that answers to the same one.
        var outgoing = new Dictionary<string, bool>(StringComparer.Ordinal);
        string? focusedIdentity = null;

        foreach (var item in _initializedItems.Where(item => live.Contains(item) is false))
        {
            if (_itemIdentities.TryGetValue(item, out var identity) is false) continue;

            outgoing[identity] = GetItemExpanded(item);

            if (AreEqual(item, _focusedItem)) focusedIdentity = identity;
        }

        // The expansion state of the items that are gone is dropped, so a nav whose items are swapped
        // repeatedly (a filtered list, a reloaded menu, ...) does not keep growing.
        _initializedItems.RemoveWhere(item => live.Contains(item) is false);
        foreach (var item in _itemExpandStates.Keys.Where(item => live.Contains(item) is false).ToArray())
        {
            _itemExpandStates.Remove(item);
        }

        _itemIdentities.Clear();
        CollectItemIdentities(_items, null);

        InitializeExpandStates(outgoing);

        if (focusedIdentity is not null)
        {
            _focusedItem = _itemIdentities.FirstOrDefault(pair => pair.Value == focusedIdentity).Key;
        }

        // The match is deferred to the end of the render instead of running here, because the parameters of
        // a single SetParametersAsync are assigned one by one: matching now would read a Mode (or a Match)
        // that the same parameter set is still about to change.
        MarkSelectionDirty();
    }

    // Drops what was read of the Items as options take their place, which register themselves from then on.
    private void ForgetItems()
    {
        if (_initializedItems.Count == 0) return;

        _items = [];
        _focusedItem = null;
        _pendingFocusItem = null;
        _syncedTree.Clear();
        _itemIdentities.Clear();
        _initializedItems.Clear();
        _itemExpandStates.Clear();
    }

    // Applies the initial expansion state to the items the nav has not seen yet, so items that arrive
    // after the first render (loaded from a service, for instance) still honor AllExpanded and their own
    // IsExpanded, while the items already on screen keep whatever the user has expanded or collapsed.
    private void InitializeExpandStates(Dictionary<string, bool>? carried = null)
    {
        foreach (var item in Flatten(_items))
        {
            if (_initializedItems.Add(item) is false) continue;

            if (carried is not null && _itemIdentities.TryGetValue(item, out var identity) && carried.TryGetValue(identity, out var expanded))
            {
                SetItemExpanded(item, expanded);
                continue;
            }

            SetItemExpanded(item, AllExpanded || (GetIsExpanded(item) ?? false));
        }
    }

    private void CollectItemIdentities(IList<TItem> items, string? parentIdentity)
    {
        for (var idx = 0; idx < items.Count; idx++)
        {
            var item = items[idx];
            // An explicit key and a position live in namespaces of their own, the key length-prefixed, so no key
            // (a "0", or a "parent/0") can be read as the position of another item.
            var key = GetKey(item);
            var identity = key is not null
                ? $"k{key.Length}:{key}"
                : (parentIdentity is null ? $"i{idx}" : $"{parentIdentity}/{idx}");

            _itemIdentities[item] = identity;

            CollectItemIdentities(GetChildItems(item), identity);
        }
    }

    private void ToggleItemAndChildren(TItem item, bool isExpanded = false)
    {
        SetItemExpanded(item, isExpanded);

        foreach (var child in GetChildItems(item))
        {
            ToggleItemAndChildren(child, isExpanded);
        }
    }

    private void OnSetSelectedItem()
    {
        _expandSelectedPending = true;

        ExpandSelectedPath();
    }

    // Opens the path down to the selected item, otherwise a selection deeper in the tree would not be
    // visible at all. The selection can be assigned before the items are (the parameters of a single
    // SetParametersAsync are assigned one by one, and a collection is often loaded later still), so the
    // request is kept pending until there is a tree to walk.
    private void ExpandSelectedPath()
    {
        if (_expandSelectedPending is false) return;

        if (SelectedItem is null)
        {
            _expandSelectedPending = false;
            return;
        }

        if (_items.Count == 0) return;

        _expandSelectedPending = false;

        ToggleItemAndParents(_items, SelectedItem, true);

        // The selection affects the previously and newly selected items, which render themselves in
        // the options mode, so push a re-render to all of them after the expansion state is updated.
        RefreshOptions();
    }

    // An in-page href names the page it is on (see BitInPageHref), any other one is rendered as it is.
    internal string? ResolveHref(string? href)
        => BitInPageHref.IsInPage(href) ? (_inPageHref ??= new(_navigationManager, RefreshHrefs)).Resolve(href!) : href;

    private void RefreshHrefs()
    {
        _ = InvokeAsync(() =>
        {
            if (IsDisposed) return;

            RefreshOptions();
            StateHasChanged();
        });
    }

    private void RefreshOptions()
    {
        // In the Items API there are no registered options, so there is nothing to refresh.
        if ((Options ?? ChildContent) is null) return;

        _refreshedSelection = SelectedItem;

        // Rendering an option can add or remove others (a render of the container brings the options of the page's latest
        // state), so the list is not the one walked.
        foreach (var item in _items.ToArray())
        {
            (item as BitNavOption)?.InternalRecursiveStateHasChanged();
        }
    }

    // Both the mode and the matching behavior can change after the nav is rendered, and either one
    // changes which item the current URL points at, so the match is re-run once the change is in.
    internal void OnUrlMatchingChanged()
    {
        if (Mode is not BitNavMode.Automatic) return;

        MarkSelectionDirty();
    }

    private bool ToggleItemAndParents(IList<TItem> items, TItem item, bool isExpanded)
    {
        foreach (var parent in items)
        {
            var childItems = GetChildItems(parent);
            if (AreEqual(parent, item) || (childItems.Any() && ToggleItemAndParents(childItems, item, isExpanded)))
            {
                SetItemExpanded(parent, isExpanded);
                return true;
            }
        }

        return false;
    }



    // The nav is a list of links that Tab reaches one by one, and the arrow keys, Home, End, the asterisk
    // and type-ahead move through it as the WAI-ARIA tree pattern describes.
    // The arrow, Home and End keys scroll the page by default. That default is cancelled by the
    // capture-phase guard installed in BitNav.ts, which (unlike @onkeydown:preventDefault, evaluated at
    // render time) can decide on the key actually pressed instead of lagging a keystroke behind and
    // swallowing the Tab that follows an arrow key.
    internal async Task HandleOnKeyDown(TItem source, KeyboardEventArgs e)
    {
        if (Disabled) return;
        if (e.CtrlKey || e.AltKey || e.MetaKey) return;

        // The focus event of the item that received the key has already run, so the focused item is known;
        // the item the event came from is only the fallback for a nav that has never seen a focus event.
        _focusedItem ??= source;

        var visibleItems = GetVisibleItems();
        if (visibleItems.Count == 0) return;

        var index = _focusedItem is null ? -1 : visibleItems.FindIndex(i => AreEqual(i, _focusedItem));
        var current = index < 0 ? null : visibleItems[index];

        switch (e.Key)
        {
            case "ArrowDown":
                await FocusItemAt(visibleItems, index + 1);
                return;

            case "ArrowUp":
                await FocusItemAt(visibleItems, index - 1);
                return;

            case "Home":
                await FocusItemAt(visibleItems, 0);
                return;

            case "End":
                await FocusItemAt(visibleItems, visibleItems.Count - 1);
                return;

            case "ArrowRight":
            case "ArrowLeft":
                if (current is null) return;
                // The direction the nav is laid out in, a page's or a content's included, read only for the
                // keys that act on it since one Dir does not name costs a round trip.
                var isForward = (e.Key is "ArrowRight") != await IsRtlArrowAsync(_js, e.Key);
                if (isForward)
                {
                    await StepIn(current);
                }
                else
                {
                    await StepOut(current, visibleItems);
                }
                return;

            // The asterisk expands every sibling of the focused item, which is how a tree opens a whole
            // level at once. It is inert while the nav hides its expanders, and it leaves the disabled
            // siblings alone, exactly like the chevron and the arrow keys do.
            case "*":
                if (current is null || NoCollapse || SingleExpand) return;
                foreach (var sibling in GetSiblingsOf(current))
                {
                    if (IsPassedThrough(sibling)) continue;

                    if (GetIsDisabled(sibling) is false && GetChildItems(sibling).Any() && GetItemExpanded(sibling) is false)
                    {
                        await ToggleItem(sibling);
                    }
                }
                return;

            default:
                // Space is the activation key of the chevron, never the start of a type-ahead search.
                if (e.Key.Length != 1 || e.Key == " ") return;
                await TypeAhead(e.Key, visibleItems, index);
                return;
        }
    }

    private async Task StepIn(TItem item)
    {
        var childItems = GetChildItems(item);
        if (childItems.Count == 0) return;

        if (IsItemOpen(item) is false)
        {
            if (GetIsDisabled(item)) return;

            await ToggleItem(item);
            return;
        }

        // The child the focus lands on is the first one the keyboard can reach, which is not necessarily
        // the first one: a separator is no stop and neither is a disabled item, exactly like the arrow keys
        // walk them, so the nav never ends up believing the focus sits on an item that cannot hold it.
        var firstChild = FindFirstReachableItem(childItems);
        if (firstChild is not null)
        {
            await FocusItemElement(firstChild);
        }
    }

    private async Task StepOut(TItem item, List<TItem> visibleItems)
    {
        if (GetChildItems(item).Any() && GetItemExpanded(item) && NoCollapse is false && GetIsDisabled(item) is false)
        {
            await ToggleItem(item);
            return;
        }

        var parent = FindParentOf(_items, item);
        if (parent is not null && visibleItems.Any(i => AreEqual(i, parent)))
        {
            await FocusItemElement(parent);
        }
    }

    private async Task TypeAhead(string key, List<TItem> visibleItems, int index)
    {
        // The visible items are the ones the keyboard can reach already, so none of them is skipped.
        var found = _typeahead.Find(key, visibleItems.Count, index, i => GetText(visibleItems[i]));
        if (found < 0) return;

        await FocusItemElement(visibleItems[found]);
    }

    private async Task FocusItemAt(List<TItem> visibleItems, int index)
    {
        if (visibleItems.Count == 0) return;

        // The navigation stops at both ends of the nav instead of wrapping around, so a long list keeps
        // a stable notion of a first and a last item.
        index = Math.Clamp(index, 0, visibleItems.Count - 1);

        await FocusItemElement(visibleItems[index]);
    }

    private async ValueTask FocusItemElement(TItem item)
    {
        _focusedItem = item;

        if (_itemElements.TryGetValue(item, out var element) is false) return;

        await element.FocusSafelyAsync();
    }

    // The items the keyboard can reach: the rendered ones, in the order they appear, which means the
    // children of a collapsed item are skipped and a separator is never a stop. A disabled item is no stop
    // either: an item without a URL renders as a native disabled button, which takes no focus at all, so
    // walking onto one would leave the focus where it was while the nav believes it has moved.
    private List<TItem> GetVisibleItems()
    {
        List<TItem> result = [];

        Collect(_items, true);

        return result;

        void Collect(IList<TItem> items, bool areRoots)
        {
            foreach (var item in items)
            {
                if (GetIsSeparator(item) || IsFilteredOut(item)) continue;

                // An item a search passes through is no stop itself, only what was found below it.
                if (IsPassedThrough(item))
                {
                    Collect(GetChildItems(item), false);
                    continue;
                }

                // A static group header is a label that takes no focus, and an item a template renders in place of its
                // anchor (or button) has no element of the nav's to focus at all, but their children are walked all the same.
                if (GetIsDisabled(item) is false && IsStaticGroupHeader(item, areRoots) is false && IsReplacedByTemplate(item, areRoots) is false)
                {
                    result.Add(item);
                }

                // A disabled item is still walked through: it cannot be toggled itself, but an enabled
                // child of a branch that is already open is reachable on its own.
                var childItems = GetChildItems(item);
                if (childItems.Count > 0 && IsItemOpen(item))
                {
                    Collect(childItems, false);
                }
            }
        }
    }

    // The first item of a list the keyboard can stop on, walked exactly like GetVisibleItems walks the
    // tree: a separator and a disabled item are no stops, and a disabled item is still stepped through,
    // since an enabled child of a branch that is already open is reachable on its own.
    private TItem? FindFirstReachableItem(IList<TItem> items)
    {
        foreach (var item in items)
        {
            if (GetIsSeparator(item)) continue;

            if (GetIsDisabled(item) is false && IsReplacedByTemplate(item, false) is false) return item;

            var childItems = GetChildItems(item);
            if (childItems.Count > 0 && IsItemOpen(item))
            {
                var found = FindFirstReachableItem(childItems);
                if (found is not null) return found;
            }
        }

        return null;
    }

    // Whether a template renders in place of the element of an item - its anchor (or button), or its header button
    // in the Grouped render type - which leaves the template owning its focus and the keyboard nothing to stop on.
    private bool IsReplacedByTemplate(TItem item, bool isRoot)
    {
        if (isRoot is false || RenderType is not BitNavRenderType.Grouped) return GetReplacingTemplate(item) is not null;

        var template = GetTemplate(item);

        return template is not null
                ? GetTemplateRenderMode(item) is BitNavItemTemplateRenderMode.Replace
                : HeaderTemplate is not null && HeaderTemplateRenderMode is BitNavItemTemplateRenderMode.Replace;
    }

    // An item is on screen when every branch it is nested in is expanded. Its own expansion state says
    // nothing about it, and neither does the presence of an element it has registered.
    private bool IsItemOnScreen(TItem item)
    {
        var parent = FindParentOf(_items, item);

        while (parent is not null)
        {
            if (IsPassedThrough(parent) is false && IsItemOpen(parent) is false) return false;

            parent = FindParentOf(_items, parent);
        }

        return true;
    }

    // Fills the path with the items the target is nested in, outermost first, and tells whether it was found.
    private bool CollectAncestors(IList<TItem> items, TItem target, List<TItem> path)
    {
        foreach (var candidate in items)
        {
            if (AreEqual(candidate, target)) return true;

            path.Add(candidate);
            if (CollectAncestors(GetChildItems(candidate), target, path)) return true;
            path.RemoveAt(path.Count - 1);
        }

        return false;
    }

    private TItem? FindParentOf(IList<TItem> items, TItem item, TItem? parent = null)
    {
        foreach (var candidate in items)
        {
            if (AreEqual(candidate, item)) return parent;

            var found = FindParentOf(GetChildItems(candidate), item, candidate);
            if (found is not null) return found;
        }

        return null;
    }

    // The items listed at the level of an item. What a search found takes the place of the items without a row it is nested
    // in, so those are looked through both ways.
    private List<TItem> GetSiblingsOf(TItem item)
    {
        var parent = FindParentOf(_items, item);
        while (parent is not null && IsRowless(parent))
        {
            parent = FindParentOf(_items, parent);
        }

        List<TItem> result = [];

        Collect(parent is null ? _items : GetChildItems(parent));

        return result;

        void Collect(List<TItem> level)
        {
            foreach (var sibling in level)
            {
                if (IsFilteredOut(sibling)) continue;

                if (IsRowless(sibling))
                {
                    Collect(GetChildItems(sibling));
                }
                else
                {
                    result.Add(sibling);
                }
            }
        }
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _navigationManager.TryRemoveLocationChanged(OnLocationChanged);

        _inPageHref?.Dispose();

        await base.DisposeAsync(disposing);
    }



    // The order of the options is read off the children of the root, found by its id.
    internal override bool _NeedsRootId => AutoReorderOptions && (Options ?? ChildContent) is not null;
}

// The class or style parts an item renders with, by value.
// Outside the generic component, for its AOT build (BitGenericRecordsAotContractTests).
internal readonly record struct BitNavItemParts(string? Description, string? Header, string? HeaderText, string? Item, string? SelectedItem, string? ItemContainer,
                                                string? ItemBadge, string? ItemIcon, string? ItemText, string? ItemSuffix, string? SelectedItemContainer,
                                                string? ToggleButton, string? ToggleIcon,
                                                string? Separator)
{
    public static BitNavItemParts From(BitNavClassStyles? parts) => parts is null
        ? default
        : new(parts.Description, parts.Header, parts.HeaderText, parts.Item, parts.SelectedItem, parts.ItemContainer,
              parts.ItemBadge, parts.ItemIcon, parts.ItemText, parts.ItemSuffix, parts.SelectedItemContainer, parts.ToggleButton,
              parts.ToggleIcon,
              parts.Separator);
}
