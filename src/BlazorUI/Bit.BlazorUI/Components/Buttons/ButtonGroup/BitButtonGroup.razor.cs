using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The ButtonGroup joins related buttons into a single unit: a plain action toolbar, or a single-select or
/// multi-select group of toggle buttons.
/// </summary>
/// <remarks>
/// The whole group is a single tab stop that the arrow, Home, and End keys navigate (a roving tabindex), and it
/// follows the WAI-ARIA pattern matching its <see cref="SelectionMode"/>: a radiogroup of radio buttons reporting
/// aria-checked in the Single mode, and a toolbar of toggle buttons reporting aria-pressed otherwise.
/// <br />
/// Give the group an accessible name through <see cref="BitComponentBase.AriaLabel"/>, since assistive technologies
/// do not announce an unlabeled group or toolbar.
/// </remarks>
public partial class BitButtonGroup<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : BitComponentBase where TItem : class
{
    private int _optionKeySeed;
    private bool _autoFocusDone;
    private TItem? _toggleItem;
    private TItem? _focusedItem;
    private string? _focusedKey;
    private List<TItem> _items = [];
    private string? _internalToggleKey;
    private BitInPageHref? _inPageHref;
    private List<TItem> _toggledItems = [];
    private IEnumerable<TItem> _oldItems = default!;
    private IEnumerable<string>? _internalToggleKeys;
    private readonly Dictionary<TItem, ElementReference> _itemElements = [];



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the ButtonGroup component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple ButtonGroup components through the <see cref="BitParams"/> component.
    /// <br />
    /// The cascaded values carry nothing about the item type, so one <see cref="BitButtonGroupParams"/> fits every
    /// group under it whatever each of them is generic over.
    /// </remarks>
    [CascadingParameter(Name = BitButtonGroupParams.ParamName)]
    public BitButtonGroupParams? CascadingParameters { get; set; }



    /// <summary>
    /// Gives the keyboard focus to the ButtonGroup when the page first renders.
    /// </summary>
    /// <remarks>
    /// The focus lands on the button that owns the group's single tab stop - the toggled one, otherwise the first
    /// focusable one - which is the same button a Tab into the group reaches, so the group is entered the same way
    /// whether it was focused automatically or by hand.
    /// <br />
    /// The button carries the autofocus attribute, which is all a prerendered page needs, and the focus is also
    /// given to it once it has rendered, since a browser ignores the attribute on markup that arrives after the
    /// document has loaded - which is every render of a WebAssembly page. It is given once: a group that holds
    /// nothing focusable yet is focused as soon as it holds one, and never again after that.
    /// </remarks>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// The content of the BitButtonGroup, that are BitButtonGroupOption components.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the ButtonGroup.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitButtonGroupClassStyles? Classes { get; set; }

    /// <summary>
    /// Defines the general colors available in the bit BlazorUI.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-ButtonGroup-*</c> color variables (the toggled, disabled and focus colors
    /// included); left unset, the group is primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The default key that will be initially used to set toggled item in toggle mode if the ToggleKey parameter is not set.
    /// </summary>
    [Parameter] public string? DefaultToggleKey { get; set; }

    /// <summary>
    /// The default keys that will be initially used to set the toggled items in the Multiple selection mode
    /// if the ToggleKeys parameter is not set.
    /// </summary>
    [Parameter] public IEnumerable<string>? DefaultToggleKeys { get; set; }

    /// <summary>
    /// Detaches the buttons from each other, so each button is rendered as a separate rounded button.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Detached { get; set; }

    /// <summary>
    /// Keeps the disabled buttons focusable by rendering them with the aria-disabled attribute instead of
    /// the disabled attribute, so that assistive technologies can still discover them.
    /// </summary>
    [Parameter] public bool DisabledInteractive { get; set; }

    /// <summary>
    /// Enables the fixed-toggle mode that ensures one item to be always toggled.
    /// In the Multiple selection mode it prevents un-toggling the last toggled item.
    /// </summary>
    /// <remarks>
    /// It is what makes a Single-mode group a mandatory choice, and it is worth setting on one that stands for
    /// a setting with no "none" to it: without it, activating the toggled item takes the selection back, and a
    /// radiogroup left with nothing checked is not what the radio the user pressed says it does.
    /// </remarks>
    [Parameter] public bool FixedToggle { get; set; }

    /// <summary>
    /// Expand the ButtonGroup width to 100% of the available width, which its buttons share equally. A button whose text
    /// needs more than its share takes the room it needs, unless the group is Justified.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The gap between the buttons of the ButtonGroup in the detached mode, as any CSS length.
    /// It sets the public --bit-ButtonGroup-gap custom property on this group, which can also be set
    /// on :root to space every detached group out at once.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? Gap { get; set; }

    /// <summary>
    /// Determines that only the icon should be rendered. The hidden text stays the accessible name of the
    /// button, so an icon-only group is still readable without an AriaLabel being set on every item.
    /// </summary>
    /// <remarks>
    /// The buttons then take the square shape every icon button in the library has, which is what lines a toolbar
    /// of them up with the icon buttons beside it. A button with no text of its own needs an AriaLabel, and a
    /// <see cref="BitButtonGroupItem.Title"/> is what explains its icon to a pointer user.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool IconOnly { get; set; }

    /// <summary>
    ///  List of Item, each of which can be a button with different action in the ButtonGroup.
    /// </summary>
    [Parameter] public IEnumerable<TItem> Items { get; set; } = [];

    /// <summary>
    /// The content inside the item can be customized.
    /// </summary>
    /// <remarks>
    /// It replaces the icon, the text and the badge of every button, and renders inside the button (or the link)
    /// itself, so it holds content and not controls: interactive content inside a button is invalid markup, and
    /// anything focusable in there would be a second tab stop inside the group's single one.
    /// <br />
    /// A template renders content of its own, so it is also what names the button: a template of nothing but
    /// glyphs needs an AriaLabel on the item.
    /// </remarks>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// Gives every button an equal width so that the buttons evenly fill the width of the ButtonGroup, cutting a text that
    /// does not fit short with an ellipsis.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Justified { get; set; }

    /// <summary>
    /// The maximum number of items that can be toggled at the same time in the Multiple selection mode.
    /// </summary>
    /// <remarks>
    /// While the cap is reached, the items that are not toggled are rendered with the aria-disabled attribute and
    /// stop responding, so that the cap is something both a pointer and a screen reader user can see rather than a
    /// click that silently does nothing. They stay focusable, so the group is still navigable end to end, and they
    /// come back as soon as one of the toggled items is un-toggled.
    /// <br />
    /// Stopping responding is the whole of it: an item reporting itself as aria-disabled runs nothing at all, so
    /// neither <see cref="OnItemClick"/> nor the item's own OnClick is called while the cap holds it out of reach.
    /// An action that has to run whatever the cap says belongs on an item outside the capped group, or on a group
    /// that caps nothing.
    /// <br />
    /// Tightening the cap onto a group that already holds more than it allows cuts what it holds down to it,
    /// keeping the first items of the group, so the cap is an invariant rather than something only new toggles
    /// are held to.
    /// <br />
    /// Capping a group at one item is <see cref="BitSelectionMode.Single"/> with an extra step - the user
    /// has to un-toggle before choosing again - and capping it at one while <see cref="FixedToggle"/> also forbids
    /// un-toggling the last item freezes the selection for good.
    /// </remarks>
    [Parameter] public int? MaxToggles { get; set; }

    /// <summary>
    /// Names and selectors of the custom input type properties.
    /// </summary>
    [Parameter] public BitButtonGroupNameSelectors<TItem>? NameSelectors { get; set; }

    /// <summary>
    /// Enables the roving tabindex behavior, which turns the whole ButtonGroup into a single tab stop
    /// that is navigable using the arrow, Home, and End keys.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Navigable { get; set; } = true;

    /// <summary>
    /// The callback that is called when a button is clicked.
    /// </summary>
    /// <remarks>
    /// Only the buttons that are actually live call it: a disabled one kept clickable by
    /// <see cref="DisabledInteractive"/>, a loading one, and one the <see cref="MaxToggles"/> cap reports as
    /// aria-disabled all move the group's tab stop and do nothing else.
    /// </remarks>
    [Parameter] public EventCallback<TItem> OnItemClick { get; set; }

    /// <summary>
    /// The callback that is called when the user toggles or un-toggles an item, with that item.
    /// </summary>
    /// <remarks>
    /// Only a change the user makes raises it, in both selection modes: the toggled items the group starts with
    /// (<see cref="DefaultToggleKey"/>, <see cref="DefaultToggleKeys"/>, a bound key) and the keys the page writes
    /// itself are applied without raising it, or writing the bound key back.
    /// </remarks>
    [Parameter] public EventCallback<TItem> OnToggleChange { get; set; }

    /// <summary>
    /// Alias of ChildContent.
    /// </summary>
    [Parameter] public RenderFragment? Options { get; set; }

    /// <summary>
    /// Determines how the ButtonGroup behaves when its buttons do not fit in the available space.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitButtonGroupOverflow? Overflow { get; set; }

    /// <summary>
    /// Renders the ButtonGroup with fully rounded (pill shaped) corners.
    /// </summary>
    /// <remarks>
    /// It wins over <c>--bit-ButtonGroup-radius</c>, set on the group or on an ancestor: the variable restyles the
    /// default corner, not a rounded one. A vertical group is not rounded as a whole, though the buttons of a
    /// <see cref="Detached"/> one still are.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Rounded { get; set; }

    /// <summary>
    /// Determines how many items can be toggled at the same time.
    /// When not set, it falls back to Single if the Toggle parameter is enabled, otherwise None.
    /// </summary>
    [Parameter] public BitSelectionMode? SelectionMode { get; set; }

    /// <summary>
    /// Toggles the focused item while navigating the ButtonGroup using the keyboard, so that the selection
    /// follows the focus.
    /// </summary>
    /// <remarks>
    /// Unset, it follows the <see cref="SelectionMode"/>: on in the Single mode, which renders a radiogroup and
    /// whose arrow keys the WAI-ARIA pattern expects to check the radio they land on, and off in the Multiple and
    /// None modes, where the items are independent and only a click or a Space may change one.
    /// <br />
    /// Set it to <see langword="false"/> on a Single-mode group whose selection does work - a filter, a fetch -
    /// so that arrowing across it does not fire that work on every keystroke; the user then commits with Space
    /// or Enter.
    /// <br />
    /// The navigation only ever selects: a key landing on an item that is already toggled - Home on the first item,
    /// End on the last, an arrow key wrapping around a group of one - leaves it toggled rather than un-toggling it,
    /// which is not something the arrow keys of a radiogroup may do. Un-toggling stays with Space, Enter and a click.
    /// </remarks>
    [Parameter] public bool? SelectOnFocus { get; set; }

    /// <summary>
    /// Renders a check mark at the start of the toggled buttons.
    /// </summary>
    [Parameter] public bool ShowSelectionIndicator { get; set; }

    /// <summary>
    /// The size of ButtonGroup, Possible values: Small | Medium | Large
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-ButtonGroup-*</c> size variables (min-height, padding, font size, icon
    /// size, badge font size); left unset, the group is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the ButtonGroup.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitButtonGroupClassStyles? Styles { get; set; }

    /// <summary>
    /// Display ButtonGroup with toggle mode enabled for each button.
    /// It is a shorthand of setting the SelectionMode parameter to Single.
    /// </summary>
    [Parameter] public bool Toggle { get; set; }

    /// <summary>
    /// The key of the toggled item in the Single selection mode. (two-way bound)
    /// </summary>
    /// <remarks>
    /// Setting it to <see langword="null"/> - or to a key no item of the group carries - takes the selection
    /// back, which is how a page clears the group's selection from the outside.
    /// </remarks>
    [Parameter, TwoWayBound]
    public string? ToggleKey { get; set; }

    /// <summary>
    /// The keys of the toggled items in the Multiple selection mode. (two-way bound)
    /// </summary>
    /// <remarks>
    /// Only the keys the group can hold are kept: one naming no item is dropped, and <see cref="MaxToggles"/>
    /// takes everything past the cap. What is dropped is written back, so the bound value always reads as the
    /// set of items that are actually toggled.
    /// </remarks>
    [Parameter, TwoWayBound]
    public IEnumerable<string>? ToggleKeys { get; set; }

    /// <summary>
    /// The visual variant of the button group.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }

    /// <summary>
    /// Defines whether to render ButtonGroup children vertically.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Vertical { get; set; }



    /// <summary>
    /// The effective selection mode, which falls back to the legacy Toggle parameter when SelectionMode is not set.
    /// </summary>
    internal BitSelectionMode _Mode => SelectionMode ?? (Toggle ? BitSelectionMode.Single : BitSelectionMode.None);

    /// <summary>
    /// Whether the keyboard navigation also toggles the item it lands on, which follows the selection mode
    /// unless <see cref="SelectOnFocus"/> says otherwise.
    /// </summary>
    internal bool _SelectOnFocus => SelectOnFocus ?? _Mode is BitSelectionMode.Single;



    internal void RegisterOption(BitButtonGroupOption option)
    {
        if (option.Key.HasNoValue())
        {
            // Use a monotonic seed so keys stay unique even after removals (a _items.Count-based key can
            // collide with an existing one once an option is removed), and guard against colliding with
            // any explicitly supplied keys.
            var key = (_optionKeySeed++).ToString();
            while (_items.Any(i => GetItemKey(i) == key))
            {
                key = (_optionKeySeed++).ToString();
            }
            option.Key = key;
        }

        var item = (option as TItem)!;

        _items.Add(item);

        if (_Mode is BitSelectionMode.Single)
        {
            var toggleKey = string.Empty;

            if (ToggleKeyHasBeenSet)
            {
                toggleKey = ToggleKey;
            }
            else if (DefaultToggleKey.HasValue())
            {
                toggleKey = DefaultToggleKey;
            }

            if (toggleKey.HasValue() && option.Key == toggleKey)
            {
                ApplyToggleKey(item);
            }
        }
        else if (_Mode is BitSelectionMode.Multiple)
        {
            var toggleKeys = ToggleKeysHasBeenSet ? ToggleKeys : DefaultToggleKeys;

            if (toggleKeys is not null && option.Key.HasValue() && toggleKeys.Contains(option.Key!) &&
                // The cap counts the same here as it does everywhere else: a set of keys longer than it is cut
                // to it, rather than the group opening with more toggled than it would ever let the user reach.
                (MaxToggles is not int max || max <= 0 || _toggledItems.Count < max))
            {
                _toggledItems.Add(item);
                SetIsToggled(item, true);
            }
        }

        // The options already rendered are not re-rendered by the group, and an added one can change what they
        // render: the tab stop moves to it when it comes before the one holding it, and an added toggled item can
        // be what takes the toggle cap to its limit.
        RefreshOptions();
        StateHasChanged();
    }

    internal void UnregisterOption(BitButtonGroupOption option)
    {
        // The options unregister while they are being disposed, which also happens when the group goes away with
        // them: clearing the toggle state they held would raise ToggleKeyChanged for a choice nobody made.
        if (IsDisposing) return;

        var item = (option as TItem)!;

        // When the removed option is the currently toggled one, clear the toggle state and the bound
        // key so they don't keep referencing an option that no longer exists.
        if (_toggleItem == item)
        {
            _toggleItem = null;
            _ = AssignToggleKey(null);
        }

        if (_toggledItems.Remove(item))
        {
            _ = AssignToggleKeys(GetToggledKeys());
        }

        // The tab stop is remembered by key and by reference, and both of them point at an option that is being
        // disposed: left behind, the reference would keep it alive and the key would be handed back to whatever
        // later option is given the same one. The next GetActiveItem then falls back to the toggled (or first)
        // item, which is where a group that has lost the button the focus was on belongs.
        if (IsFocusedItem(item) || (option.Key.HasValue() && option.Key == _focusedKey))
        {
            _focusedItem = null;
            _focusedKey = null;
        }

        _itemElements.Remove(item);
        _items.Remove(item);

        // Each option renders its own button, so the group re-rendering does not re-render any of them: what the
        // removal changes about the others - which one holds the tab stop, and whether the toggle cap still has
        // them out of reach - is only written out once they are asked to render again.
        RefreshOptions();
        StateHasChanged();
    }

    internal async Task RegisterItemElement(TItem item, ElementReference element)
    {
        _itemElements[item] = element;

        if (AutoFocus is false || _autoFocusDone) return;
        // The autofocus attribute is written on this same button, but a browser only honors it while the
        // document is still loading, so on a WebAssembly page - and on any group that renders later - it is
        // this call that does it. Only the button holding the tab stop is focused, which is the button a Tab
        // into the group would have reached.
        if (GetItemAutoFocus(item) is false) return;

        // Latched on the attempt: the focus is given once and never taken again, whatever the group goes on
        // to render.
        _autoFocusDone = true;

        await FocusElement(element);
    }



    /// <summary>
    /// Gives the keyboard focus to the button that owns the ButtonGroup's tab stop - the toggled one, otherwise
    /// the first focusable one - which is the same button a Tab into the group reaches.
    /// </summary>
    /// <remarks>
    /// It does nothing while the group holds no focusable button at all (an empty group, or one disabled without
    /// <see cref="DisabledInteractive"/>), so a focus call is never answered with an exception.
    /// </remarks>
    public ValueTask FocusAsync()
    {
        var item = GetActiveItem();
        if (item is null) return ValueTask.CompletedTask;

        if (_itemElements.TryGetValue(item, out var element) is false) return ValueTask.CompletedTask;

        return FocusElement(element);
    }

    // An element reference left behind by a render that has not happened yet, or by one whose markup has since
    // been removed, throws instead of doing nothing when it is focused. Awaited rather than handed back, since
    // the call itself only starts the interop: a disconnected circuit throws when the task completes.
    private static async ValueTask FocusElement(ElementReference element)
    {
        if (element.Context is null) return;

        try
        {
            await element.FocusAsync();
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        catch (JSException) { } // the element is no longer in the document, failing to focus it is not fatal
    }



    protected override string RootElementClass => "bit-btg";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-btg-fil",
            BitVariant.Outline => "bit-btg-otl",
            BitVariant.Text => "bit-btg-txt",
            _ => "bit-btg-fil"
        });

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-ButtonGroup-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-btg"));

        parts.Add(BitCssClasses.Size(Size, "bit-btg"));

        parts.Add(Vertical, "bit-btg-vrt");

        // Read by the capture-phase key guard in BitButtonGroup.ts, which cancels the page scroll of the
        // keys this group navigates with and has to know, before the event reaches the handler below,
        // whether this group navigates at all.
        parts.Add(Navigable, "bit-btg-nav");

        parts.Add(FullWidth, "bit-btg-flw");

        parts.Add(Justified, "bit-btg-jst");

        parts.Add(IconOnly, "bit-btg-ion");

        parts.Add(Rounded, "bit-btg-rnd");

        parts.Add(Detached, "bit-btg-dtc");

        parts.Add(Overflow switch
        {
            BitButtonGroupOverflow.Wrap => "bit-btg-wrp",
            BitButtonGroupOverflow.Scroll => "bit-btg-scr",
            BitButtonGroupOverflow.Scrollbar => "bit-btg-scb",
            _ => string.Empty
        });
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        // The same public custom property a consumer can set on :root to space every detached group out
        // at once, so the parameter is that variable for one instance rather than a second knob beside it.
        if (Gap.HasValue())
        {
            parts.Add($"--bit-ButtonGroup-gap:{Gap}");
        }
    }

    protected override async Task OnInitializedAsync()
    {
        // The selection mode, the toggle defaults and the cap are all read below, so the cascaded values are
        // taken before that rather than only in OnParametersSetAsync, which runs after this.
        CascadingParameters?.UpdateParameters(this);

        // Only seed _items from Items for the Items API; in the options/child-content path the options
        // register themselves, so it must start empty.
        _items = (ChildContent is null && Options is null && Items is not null) ? [.. Items] : [];

        if (Items is not null && Items.Any())
        {
            if (_Mode is BitSelectionMode.Single)
            {
                var toggleKey = string.Empty;

                if (ToggleKeyHasBeenSet)
                {
                    toggleKey = ToggleKey;
                    _internalToggleKey = ToggleKey;
                }
                else if (DefaultToggleKey.HasValue())
                {
                    toggleKey = DefaultToggleKey;
                }

                if (toggleKey.HasValue())
                {
                    var item = _items.FirstOrDefault(i => GetItemKey(i) == toggleKey);
                    if (item is not null)
                    {
                        ApplyToggleKey(item);
                    }
                }
            }
            else if (_Mode is BitSelectionMode.Multiple)
            {
                IEnumerable<string>? toggleKeys = null;

                if (ToggleKeysHasBeenSet)
                {
                    toggleKeys = ToggleKeys;
                    _internalToggleKeys = ToggleKeys;
                }
                else if (DefaultToggleKeys is not null)
                {
                    toggleKeys = DefaultToggleKeys;
                }

                if (toggleKeys is not null)
                {
                    ApplyToggleKeys(toggleKeys);
                    await SyncToggleKeysBack();
                }
            }
        }

        await base.OnInitializedAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        CascadingParameters?.UpdateParameters(this);

        if (ChildContent is null && Options is null && Items is not null && Items.Any())
        {
            if (_oldItems is null || (ReferenceEquals(Items, _oldItems) is false && Items.SequenceEqual(_oldItems) is false))
            {
                _oldItems = Items;
                _items = [.. Items];

                AssignItemKeys();
                RemapToggledItems();
                PruneItemElements();

                // A keyless item is the tab stop by reference, and a rebuilt list replaces the instance it
                // points at; left behind, it would match nothing and hold on to an item no longer rendered.
                if (_focusedItem is not null && _items.Contains(_focusedItem) is false) _focusedItem = null;
            }
        }

        // ToggleKey is the Single selection mode's alone; the Multiple mode follows ToggleKeys below.
        if (_Mode is BitSelectionMode.Single && _internalToggleKey != ToggleKey)
        {
            _internalToggleKey = ToggleKey;

            var item = _internalToggleKey.HasValue()
                        ? _items.FirstOrDefault(i => GetItemKey(i) == _internalToggleKey)
                        : null;

            // The page wrote the key itself, so the group follows it without raising anything, the way the
            // Multiple mode follows ToggleKeys. A key naming no item at all - cleared, or pointed at something this
            // group does not hold - takes the selection back: left alone, the item toggled before it would stay
            // toggled and the group would be reporting a selection the key it is bound to says is gone.
            ApplyToggleKey(item);
        }

        if (_Mode is BitSelectionMode.Multiple &&
            (_internalToggleKeys is null
                ? ToggleKeys is not null
                : ToggleKeys is null || _internalToggleKeys.SequenceEqual(ToggleKeys) is false))
        {
            _internalToggleKeys = ToggleKeys;

            ApplyToggleKeys(ToggleKeys ?? []);
            await SyncToggleKeysBack();
        }

        // The cap can be tightened onto a group that already holds more than it now allows - a plan that has
        // dropped a tier, a limit read off something the page has just loaded. Left alone, the group would be
        // showing more toggled items than anything it does from here on would let the user reach, so it is cut
        // to the cap the same way a set of keys past it is, keeping the first items of the group.
        if (_Mode is BitSelectionMode.Multiple && MaxToggles is int max && max > 0 && _toggledItems.Count > max)
        {
            ApplyToggleKeys(GetToggledKeys());
            await SyncToggleKeysBack();
        }

        // Options render their items themselves and Blazor skips re-rendering them when only the
        // button group's own parameters (Styles, Toggle, IconOnly, ...) change, so push a re-render to each one.
        RefreshOptions();

        await base.OnParametersSetAsync();
    }



    // The options register themselves while they render, so the group only knows everything it holds once the
    // render is over - which is where a set of toggle keys handed to that API is corrected to the ones the group
    // could keep. The Items API knows its list before it renders and is corrected as its parameters are set.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The script that moves the focus between the buttons on the arrow keys is called by nothing: with the lazy scripts
        // on (BitBlazorUIScripts), the group is what loads it.
        if (firstRender) await _js.EnsureScriptAsync("Bit.BlazorUI", "BitButtonGroup");

        if ((Options ?? ChildContent) is not null)
        {
            await SyncToggleKeysBack();
        }

        await base.OnAfterRenderAsync(firstRender);
    }



    // An in-page href names the page it is on (see BitInPageHref), any other one is rendered as it is.
    internal string? ResolveHref(string? href)
        => BitInPageHref.IsInPage(href) ? (_inPageHref ??= new(_serviceProvider, RefreshHrefs)).Resolve(href!) : href;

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

        foreach (var item in _items)
        {
            (item as BitButtonGroupOption)?.InternalStateHasChanged();
        }
    }

    // The toggled items are held by reference, so a collection rebuilt out of new instances - a page that
    // hands over a fresh list on every render - would leave them pointing at items no longer in the list, and
    // nothing would render as toggled. Each is followed to the item that now carries its key.
    private void RemapToggledItems()
    {
        if (_toggleItem is not null && _items.Contains(_toggleItem) is false)
        {
            // An item without a key is one there is nothing to follow by: matched as it is, it would land on
            // the first item that has no key either, which is not the one that was toggled.
            var key = GetItemKey(_toggleItem);
            _toggleItem = key.HasValue() ? _items.FirstOrDefault(i => GetItemKey(i) == key) : null;

            if (_toggleItem is not null) SetIsToggled(_toggleItem, true);
        }

        if (_toggledItems.Count == 0 || _toggledItems.All(_items.Contains)) return;

        var keys = _toggledItems.Select(GetItemKey).Where(k => k.HasValue()).Select(k => k!).ToHashSet();
        _toggledItems = [.. _items.Where(i => keys.Contains(GetItemKey(i) ?? string.Empty))];

        foreach (var item in _toggledItems)
        {
            SetIsToggled(item, true);
        }
    }

    // The element references are keyed by the item they belong to, and the Items API replaces that list
    // rather than removing from it - a page handing over a fresh list on every render would otherwise grow
    // the map forever, holding on to every item it has ever been given.
    private void PruneItemElements()
    {
        if (_itemElements.Count == 0) return;

        foreach (var item in _itemElements.Keys.Where(i => _items.Contains(i) is false).ToArray())
        {
            _itemElements.Remove(item);
        }
    }

    private void AssignItemKeys()
    {
        // Collect the explicit keys first so the auto-generated keys never collide with them.
        var usedKeys = new HashSet<string>();
        foreach (var item in _items)
        {
            var key = GetItemKey(item);
            if (key.HasValue()) usedKeys.Add(key!);
        }

        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            if (GetItemKey(item).HasValue()) continue;

            // Start from the loop index and increment until a non-colliding key is found so the
            // result stays deterministic across renders while remaining unique.
            var suffix = i;
            var candidate = suffix.ToString();
            while (usedKeys.Contains(candidate))
            {
                candidate = (++suffix).ToString();
            }

            SetItemKey(item, candidate);
            usedKeys.Add(candidate);
        }
    }



    internal async Task HandleOnItemClick(TItem item)
    {
        // A pointer press moves the focus whether or not it does anything else, so the tab stop follows it even
        // for the buttons whose click is ignored: a disabled one kept focusable by DisabledInteractive, a loading
        // one, and one the toggle cap has taken out of reach. Left behind, the tabindex would stay on another
        // button and the next arrow key would carry on from there rather than from the button the user is looking
        // at. It is done here rather than left to the focus handler because a pointer press does not focus the
        // button it lands on everywhere - a click on macOS does not.
        HandleOnItemFocus(item);

        // The group's own Disabled counts as much as the item's: DisabledInteractive keeps a disabled group's
        // buttons out of the disabled attribute, and a link item has none to begin with, so a key press, a
        // screen reader or a script still delivers a click here.
        if (Disabled || GetIsDisabled(item)) return;
        if (GetIsLoading(item)) return;
        // An item the Multiple mode's cap has taken out of reach reports itself as aria-disabled, so it does
        // nothing at all while it does - a click that runs the item's action but cannot toggle it would be
        // the one thing its own state does not say.
        if (GetIsToggleCapped(item)) return;

        await OnItemClick.InvokeAsync(item);

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            buttonGroupItem.OnClick?.Invoke(buttonGroupItem);
        }
        else if (item is BitButtonGroupOption buttonGroupOption)
        {
            await buttonGroupOption.OnClick.InvokeAsync(buttonGroupOption);
        }
        else if (NameSelectors is not null)
        {
            if (NameSelectors.OnClick.Selector is not null)
            {
                NameSelectors.OnClick.Selector!(item)?.Invoke(item);
            }
            else
            {
                NameSelectors.OnClick.GetValue(item)?.Invoke(item);
            }
        }

        await UpdateItemToggle(item);
    }

    // The tab stop follows the focus however the focus moved. The arrow keys and a pointer press are not the only
    // ways a button of the group comes to hold it: a screen reader moves the focus by itself, and a page can focus
    // one of the buttons through an element reference of its own. A tab stop left behind on another button would
    // send the next arrow key off from a button the user is not on, and would hand the next Tab back to it.
    // (The pointer press is still handled where the click is: a click on macOS does not focus the button it lands on.)
    // The key is what the tab stop is remembered by, so that a page handing over a fresh list on every render
    // keeps it on the item the user left it on. An item of a custom type can have no key to be remembered by at
    // all - one whose Key selector reads a property AssignItemKeys cannot write back to - and is followed by
    // reference instead, which is all such an item has to be told apart by.
    internal void HandleOnItemFocus(TItem item)
    {
        // Only the items the navigation itself lands on may hold the tab stop. A disabled item is left out of it
        // unless DisabledInteractive keeps it in, and a disabled link has no disabled attribute to stop a pointer
        // press reaching this handler: pointed at one, the tab stop would name an item GetActiveItem skips over
        // and would silently fall back to the toggled (or first) button.
        if (IsItemFocusable(item) is false) return;

        var key = GetItemKey(item);
        if (key == _focusedKey && IsFocusedItem(item)) return;

        _focusedKey = key;
        _focusedItem = item;

        // The roving tabindex is the only thing rendered out of it, so a group that is not navigable records
        // where the focus went - FocusAsync hands it back there - and re-renders nothing over it.
        if (Navigable is false) return;

        // Moving the tab stop changes the tabindex of two buttons, and the event arrived on one button's own
        // renderer, so the group is re-rendered here rather than left to whatever the event goes on to do - a
        // plain action toolbar toggles nothing and would otherwise be left with two tab stops in it.
        RefreshOptions();
        StateHasChanged();
    }

    // The whole group is a single tab stop: the toggled item (or the first focusable one) holds the
    // tabindex and the arrow keys move the focus between the items, as described by the WAI-ARIA
    // radiogroup and toolbar patterns.
    // The arrow keys, Home and End scroll the page by default. That default is cancelled by the
    // capture-phase guard installed in BitButtonGroup.ts, which (unlike @onkeydown:preventDefault,
    // evaluated at render time) can decide on the key actually pressed instead of lagging a keystroke
    // behind and swallowing the Tab that follows an arrow key.
    internal async Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        if (Navigable is false) return;
        if (Disabled) return;
        if (e.CtrlKey || e.AltKey || e.MetaKey) return;

        // The direction the group is laid out in, a page's or a content's included, read only for the keys that
        // act on it since one Dir does not name costs a round trip. It is read before the active item is, so
        // that a press handled while that round trip is out (a held arrow key) has already moved the focus and
        // this one steps on from where it landed rather than from where the focus stood before.
        var horizontalArrow = e.Key is "ArrowRight" or "ArrowLeft";
        if (horizontalArrow && Vertical) return;

        var isRtl = horizontalArrow && await IsRtlArrowAsync(_js, e.Key);

        var focusables = _items.Where(IsItemFocusable).ToList();
        if (focusables.Count == 0) return;

        var current = GetActiveItem();

        // A button is activated by Space by itself, and so a key handler never sees one that matters. A link is
        // not: Enter follows it and Space scrolls the page. That is the right pair of keys for a link, and it is
        // the wrong one for the radio the Single mode makes of it - a radio is checked with Space, and an item of
        // a mandatory choice that no key checks is one a keyboard user cannot pick without leaving the page it
        // navigates to. So Space selects it here, and only here: it leaves the link's own Enter alone, and a link
        // that is not standing in for a radio keeps the two keys a link has always had.
        // (The page scroll is cancelled by the capture-phase guard in BitButtonGroup.ts, on those links alone.)
        if (e.Key is " " or "Spacebar" &&
            _Mode is BitSelectionMode.Single &&
            current is not null && GetHref(current).HasValue())
        {
            await HandleOnItemClick(current);
            return;
        }

        var index = current is null ? -1 : focusables.IndexOf(current);

        int next;
        switch (e.Key)
        {
            case "ArrowRight":
                next = isRtl ? index - 1 : index + 1;
                break;
            case "ArrowLeft":
                next = isRtl ? index + 1 : index - 1;
                break;
            case "ArrowDown":
                if (Vertical is false) return;
                next = index + 1;
                break;
            case "ArrowUp":
                if (Vertical is false) return;
                next = index - 1;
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

        // The navigation wraps around at both ends of the group.
        if (next < 0) next = focusables.Count - 1;
        else if (next >= focusables.Count) next = 0;

        var item = focusables[next];

        _focusedKey = GetItemKey(item);
        _focusedItem = item;

        if (_itemElements.TryGetValue(item, out var element))
        {
            await FocusElement(element);
        }

        if (_SelectOnFocus && GetIsDisabled(item) is false && GetIsLoading(item) is false)
        {
            // Selecting only: Home on the first item, End on the last one and an arrow key wrapping around a
            // group of one all land on the item that is already toggled, and un-toggling it there would leave a
            // radiogroup with nothing checked - which is not something its arrow keys are allowed to do.
            await UpdateItemToggle(item, allowUntoggle: false);
        }

        RefreshOptions();
    }

    // The tabindex of the group's own tab stop, which is what BitComponentBase.TabIndex sets: a group taken out
    // of the tab order with a -1 is still reachable by script and by a pointer, and still navigable once entered.
    internal string? GetItemTabIndex(TItem item)
    {
        if (Navigable is false) return IsItemFocusable(item) ? TabIndex ?? "0" : "-1";

        return GetActiveItem() == item ? TabIndex ?? "0" : "-1";
    }

    // Autofocus is written on the one button that holds the tab stop, so the focus lands where a Tab into the
    // group would have put it. A group with nothing focusable in it has nothing to autofocus either.
    internal bool GetItemAutoFocus(TItem item)
    {
        return AutoFocus && GetActiveItem() == item;
    }

    /// <summary>
    /// The role of an individual button, which follows the selection mode of the group.
    /// </summary>
    internal string? GetItemRole()
    {
        return _Mode is BitSelectionMode.Single ? "radio" : null;
    }

    /// <summary>
    /// In the Single selection mode the toggle state is announced by aria-checked (radio semantics),
    /// so aria-pressed must not be rendered as well.
    /// </summary>
    internal string? GetItemAriaPressed(TItem item)
    {
        if (_Mode is not BitSelectionMode.Multiple) return null;

        return IsItemToggled(item) ? "true" : "false";
    }

    /// <summary>
    /// The selected state of a LINK item, which is reported through aria-current.
    /// </summary>
    /// <remarks>
    /// aria-pressed belongs to a button and is not supported on a link, so a toggling link would be reporting a
    /// state no assistive technology is required to read - and an invalid combination an accessibility audit
    /// flags. aria-current says the same thing in the vocabulary a link does have.
    /// <br />
    /// The Single mode gives every item the radio role explicitly, and a radio reports aria-checked whatever
    /// element it is written on, so the link follows the rest of the group there.
    /// </remarks>
    internal string? GetItemAriaCurrent(TItem item)
    {
        if (_Mode is BitSelectionMode.None) return null;
        if (GetItemRole() is not null) return null;

        return IsItemToggled(item) ? "true" : null;
    }

    /// <summary>
    /// Whether the <see cref="MaxToggles"/> cap of the Multiple selection mode has this item out of reach: the cap
    /// is reached and this is not one of the items holding it.
    /// </summary>
    /// <remarks>
    /// Such an item cannot be toggled at all until one of the toggled ones is un-toggled, so it reports itself as
    /// aria-disabled and does nothing when it is activated, rather than answering a click with silence. It stays
    /// focusable, the way <see cref="DisabledInteractive"/> keeps a disabled item focusable, so the cap never
    /// leaves a hole in the group's keyboard navigation.
    /// </remarks>
    internal bool GetIsToggleCapped(TItem item)
    {
        if (_Mode is not BitSelectionMode.Multiple) return false;
        if (MaxToggles is not int max || max <= 0) return false;
        if (_toggledItems.Count < max) return false;

        return _toggledItems.Contains(item) is false;
    }

    internal string? GetItemAriaChecked(TItem item)
    {
        if (_Mode is not BitSelectionMode.Single) return null;

        return IsItemToggled(item) ? "true" : "false";
    }

    /// <summary>
    /// The role of the root element, which follows the WAI-ARIA pattern matching the selection mode.
    /// </summary>
    internal string _RootRole => _Mode switch
    {
        BitSelectionMode.Single => "radiogroup",
        BitSelectionMode.Multiple => Navigable ? "toolbar" : "group",
        _ => Navigable ? "toolbar" : "group"
    };

    /// <summary>
    /// The aria-orientation of the root element, which is only supported by the radiogroup and toolbar roles -
    /// not by the plain group role, nor by whatever role a page has written on the component itself.
    /// </summary>
    internal string? GetAriaOrientation(string? role)
    {
        if (role is not ("radiogroup" or "toolbar" or "menubar" or "tablist" or "listbox")) return null;

        return Vertical ? "vertical" : "horizontal";
    }

    // The item that owns the group's tabindex: the last focused one, otherwise the toggled one,
    // otherwise the first focusable item.
    // Walked rather than filtered into a list of its own: every button asks for this while it renders, to
    // know whether it is the one holding the tabindex, so a list per button is a list per button per render.
    private TItem? GetActiveItem()
    {
        TItem? first = null;
        TItem? toggled = null;
        var hasFocusedKey = _focusedKey.HasValue();

        foreach (var item in _items)
        {
            if (IsItemFocusable(item) is false) continue;

            if (hasFocusedKey ? GetItemKey(item) == _focusedKey : IsFocusedItem(item)) return item;

            first ??= item;
            if (toggled is null && IsItemToggled(item)) toggled = item;
        }

        return toggled ?? first;
    }

    // Whether an item is the one the focus was last put on, for the items there is no key to compare.
    private bool IsFocusedItem(TItem item)
    {
        return _focusedItem is not null && EqualityComparer<TItem>.Default.Equals(item, _focusedItem);
    }

    // Disabled items stay focusable in the DisabledInteractive mode, which the WAI-ARIA toolbar
    // pattern recommends so that they remain discoverable by assistive technologies. Otherwise an item
    // of a disabled group is out of the tab order like a disabled item is, a link item included.
    private bool IsItemFocusable(TItem item)
    {
        return DisabledInteractive || (Disabled is false && GetIsDisabled(item) is false);
    }

    internal string? GetItemClass(TItem item)
    {
        List<string> classes = ["bit-btg-itm", GetItemVariantClass()];

        // The first/last buttons are marked explicitly instead of relying on :first-child/:last-child,
        // which break as soon as a button is wrapped by another element.
        var index = _items.IndexOf(item);
        if (index == 0)
        {
            classes.Add("bit-btg-fst");
        }

        if (index == _items.Count - 1)
        {
            classes.Add("bit-btg-lst");
        }

        if (GetReversedIcon(item))
        {
            classes.Add("bit-btg-rvi");
        }

        if (GetIsLoading(item))
        {
            classes.Add("bit-btg-ldg");
        }

        if (IsItemToggled(item))
        {
            classes.Add("bit-btg-chk");

            if (Classes?.ToggledButton.HasValue() ?? false)
            {
                classes.Add(Classes.ToggledButton!);
            }
        }

        var classItem = GetClass(item);
        if (classItem.HasValue())
        {
            classes.Add(classItem!);
        }

        if (Classes?.Button.HasValue() ?? false)
        {
            classes.Add(Classes.Button!);
        }

        return string.Join(' ', classes);
    }

    // The group's variant again, on each button: the stylesheet reads a button's colors on the button, so a variable
    // set on its Style reaches it, and a class of the button's own is what finds it there whatever element an app
    // wraps an option in, while weighing no more than the button's own class.
    private string GetItemVariantClass() => Variant switch
    {
        BitVariant.Fill => "bit-btg-ifl",
        BitVariant.Outline => "bit-btg-iol",
        BitVariant.Text => "bit-btg-itx",
        _ => "bit-btg-ifl"
    };

    internal string? GetItemStyle(TItem item)
    {
        List<string> styles = [];

        var style = GetStyle(item);
        if (style.HasValue())
        {
            styles.Add(style!.Trim(';'));
        }

        if (Styles?.Button.HasValue() ?? false)
        {
            styles.Add(Styles.Button!.Trim(';'));
        }

        if (IsItemToggled(item) && (Styles?.ToggledButton.HasValue() ?? false))
        {
            styles.Add(Styles.ToggledButton!.Trim(';'));
        }

        return string.Join(';', styles);
    }

    internal string? GetItemText(TItem item)
    {
        return IconOnly ? null : GetStatefulText(item);
    }

    /// <summary>
    /// The accessible name of a button. A button rendering nothing but an icon has no readable content of
    /// its own, so the text that <see cref="IconOnly"/> hides is what names it when no AriaLabel is given -
    /// which is what keeps an icon-only toolbar usable without one being set on every item.
    /// </summary>
    internal string? GetItemAriaLabel(TItem item)
    {
        var ariaLabel = GetAriaLabel(item);
        if (ariaLabel.HasValue()) return ariaLabel;

        // A template renders content of its own, and a button showing its text is named by it already.
        if (GetTemplate(item) is not null || ItemTemplate is not null) return null;
        if (GetItemText(item).HasValue()) return null;

        var text = GetStatefulText(item);

        // The badge is the other half of what a button showing its text would have been named by - the count
        // beside "Inbox" - and a name written to replace the hidden text has to carry it too, or the number
        // the button is there to report is the one thing a screen reader is not told.
        var badge = GetBadge(item);
        if (badge.HasNoValue()) return text;

        return text.HasValue() ? $"{text} {badge}" : badge;
    }

    // The text of an item, following the toggle state through OnText/OffText, before IconOnly has a say.
    private string? GetStatefulText(TItem item)
    {
        if (_Mode is not BitSelectionMode.None)
        {
            if (IsItemToggled(item))
            {
                var onText = GetOnText(item);
                if (onText.HasValue())
                {
                    return onText;
                }
            }
            else
            {
                var offText = GetOffText(item);
                if (offText.HasValue())
                {
                    return offText;
                }
            }
        }

        return GetText(item);
    }

    internal string? GetItemTitle(TItem item)
    {
        if (_Mode is not BitSelectionMode.None)
        {
            if (IsItemToggled(item))
            {
                var onTitle = GetOnTitle(item);
                if (onTitle.HasValue())
                {
                    return onTitle;
                }
            }
            else
            {
                var offTitle = GetOffTitle(item);
                if (offTitle.HasValue())
                {
                    return offTitle;
                }
            }
        }

        return GetTitle(item);
    }

    internal BitIconInfo? GetItemIcon(TItem item)
    {
        if (_Mode is not BitSelectionMode.None)
        {
            if (IsItemToggled(item))
            {
                var onIcon = GetOnIcon(item);
                if (onIcon is not null) return onIcon;

                var onIconName = GetOnIconName(item);
                if (onIconName.HasValue()) return BitIconInfo.Bit(onIconName!);
            }
            else
            {
                var offIcon = GetOffIcon(item);
                if (offIcon is not null) return offIcon;

                var offIconName = GetOffIconName(item);
                if (offIconName.HasValue()) return BitIconInfo.Bit(offIconName!);
            }
        }

        return BitIconInfo.From(GetIcon(item), GetIconName(item));
    }

    // allowUntoggle is what tells a click - which toggles what it lands on and un-toggles what is already
    // toggled - from the two callers that only ever select: the keyboard navigation, whose keys may not
    // un-toggle a radio they land on, and the initial toggle keys, which are a state to establish.
    private async Task UpdateItemToggle(TItem? item, bool allowUntoggle = true)
    {
        if (item is null) return;
        if (_items is null || _items.Count == 0) return;

        if (_Mode is BitSelectionMode.Multiple)
        {
            await UpdateItemToggleMultiple(item, allowUntoggle);
            return;
        }

        if (_Mode is not BitSelectionMode.Single) return;
        if (ToggleKeyHasBeenSet && ToggleKeyChanged.HasDelegate is false) return;

        string? toggleKey = GetItemKey(_toggleItem);
        var oldToggledItem = _items.FirstOrDefault(IsItemToggled);

        if (oldToggledItem == item && (allowUntoggle is false || FixedToggle)) return;

        if (oldToggledItem != item)
        {
            _toggleItem = item;
            SetIsToggled(item, true);
            toggleKey = GetItemKey(item);
        }
        else
        {
            toggleKey = null;
            _toggleItem = null;
        }

        if (oldToggledItem is not null)
        {
            SetIsToggled(oldToggledItem, false);
        }

        await AssignToggleKey(toggleKey);
        await OnToggleChange.InvokeAsync(item);

        // A toggle change affects the rendering of the previously and newly toggled items, but the click
        // handler now runs on the clicked item's renderer, so both the parent (Items API) and the
        // registered options need an explicit re-render.
        RefreshOptions();
        StateHasChanged();
    }

    private async Task UpdateItemToggleMultiple(TItem item, bool allowUntoggle = true)
    {
        if (ToggleKeysHasBeenSet && ToggleKeysChanged.HasDelegate is false) return;

        if (_toggledItems.Contains(item))
        {
            if (allowUntoggle is false) return;

            // FixedToggle keeps at least one item toggled, so the last one cannot be un-toggled.
            if (FixedToggle && _toggledItems.Count == 1) return;

            _toggledItems.Remove(item);
            SetIsToggled(item, false);
        }
        else
        {
            if (MaxToggles is int max && max > 0 && _toggledItems.Count >= max) return;

            _toggledItems.Add(item);
            SetIsToggled(item, true);
        }

        var keys = GetToggledKeys();
        _internalToggleKeys = keys;
        await AssignToggleKeys(keys);
        await OnToggleChange.InvokeAsync(item);

        RefreshOptions();
        StateHasChanged();
    }

    // Not every key handed to the group is one it can hold: a key naming no item is dropped, and the MaxToggles
    // cap takes everything past it. The bound value is what the page reads its own state back out of, so what
    // was dropped is written back rather than left to say the group holds items it does not. The write is
    // idempotent - the keys that come back are the ones already applied - so it settles in a single round.
    private async Task SyncToggleKeysBack()
    {
        if (ToggleKeysHasBeenSet is false || ToggleKeys is null) return;
        // An empty group has dropped nothing - it has not been given anything to drop yet. The options register
        // themselves while they render, which is after the group has had its own parameters set, so a group that
        // holds nothing here is one whose options are about to arrive and whose keys would otherwise all be
        // written back as dropped before a single button exists to carry them.
        if (_items.Count == 0) return;

        var applied = GetToggledKeys();
        if (applied.SequenceEqual(ToggleKeys)) return;

        // Remembered only once the write is taken: a value bound one way cannot be written back, and holding
        // what the group kept rather than what it was given would re-enter this from every later render.
        if (await AssignToggleKeys(applied))
        {
            _internalToggleKeys = applied;
        }
    }

    // Toggles the given item of the Single selection mode - or none, which takes the selection back - without
    // raising the change callbacks, the Single twin of ApplyToggleKeys. It is what the initial toggle key and a
    // ToggleKey written by the page need: the page has already written the value, so there is nothing to hand back
    // to it, and nothing the user did for an OnToggleChange to report.
    private void ApplyToggleKey(TItem? item)
    {
        var toggled = _items.Where(IsItemToggled).ToArray();
        if (toggled.Length == 0 && _toggleItem is null && item is null) return;
        if (item is not null && _toggleItem == item && toggled.Length == 1 && toggled[0] == item) return;

        foreach (var old in toggled)
        {
            SetIsToggled(old, false);
        }

        _toggleItem = item;

        if (item is not null)
        {
            SetIsToggled(item, true);
        }

        RefreshOptions();
        StateHasChanged();
    }

    // Rebuilds the toggled items from the given keys without raising the change callbacks,
    // which is what both the initial toggle keys and the two-way bound updates need.
    private void ApplyToggleKeys(IEnumerable<string> keys)
    {
        var keySet = keys.ToHashSet();

        foreach (var item in _toggledItems)
        {
            SetIsToggled(item, false);
        }

        _toggledItems = [];

        foreach (var item in _items)
        {
            var key = GetItemKey(item);
            if (key.HasNoValue() || keySet.Contains(key!) is false) continue;
            if (MaxToggles is int max && max > 0 && _toggledItems.Count >= max) break;

            _toggledItems.Add(item);
            SetIsToggled(item, true);
        }
    }

    // The keys always follow the order of the items, not the order they were toggled in.
    private List<string> GetToggledKeys()
    {
        return [.. _items.Where(_toggledItems.Contains)
                         .Select(GetItemKey)
                         .Where(k => k.HasValue())
                         .Select(k => k!)];
    }

    private bool IsItemToggled(TItem item)
    {
        return _Mode is BitSelectionMode.Multiple
                ? _toggledItems.Contains(item)
                : _toggleItem == item;
    }

    private void SetIsToggled(TItem item, bool value)
    {
        if (item is BitButtonGroupItem buttonGroupItem)
        {
            buttonGroupItem.IsToggled = value;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            buttonGroupOption.IsToggled = value;
        }

        if (NameSelectors is null) return;

        item.SetValueToProperty(NameSelectors.IsToggled.Name, value);
    }

    private string? GetItemKey(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Key;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Key;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Key.Selector is not null)
        {
            return NameSelectors.Key.Selector!(item);
        }

        return NameSelectors.Key.GetValue(item);
    }

    private void SetItemKey(TItem item, string value)
    {
        if (item is BitButtonGroupItem buttonGroupItem)
        {
            buttonGroupItem.Key = value;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            buttonGroupOption.Key = value;
        }

        if (NameSelectors is null) return;

        item.SetValueToProperty(NameSelectors.Key.Name, value);
    }

    private string? GetClass(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Class;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Class;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Class.Selector is not null)
        {
            return NameSelectors.Class.Selector!(item);
        }

        return NameSelectors.Class.GetValue(item);
    }

    private BitIconInfo? GetIcon(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Icon;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Icon;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Icon.Selector is not null)
        {
            return NameSelectors.Icon.Selector!(item);
        }

        return NameSelectors.Icon.GetValue(item);
    }

    private string? GetIconName(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.IconName;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.IconName;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.IconName.Selector is not null)
        {
            return NameSelectors.IconName.Selector!(item);
        }

        return NameSelectors.IconName.GetValue(item);
    }

    private BitIconInfo? GetOnIcon(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.OnIcon;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.OnIcon;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OnIcon.Selector is not null)
        {
            return NameSelectors.OnIcon.Selector!(item);
        }

        return NameSelectors.OnIcon.GetValue(item);
    }

    private string? GetOnIconName(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.OnIconName;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.OnIconName;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OnIconName.Selector is not null)
        {
            return NameSelectors.OnIconName.Selector!(item);
        }

        return NameSelectors.OnIconName.GetValue(item);
    }

    private BitIconInfo? GetOffIcon(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.OffIcon;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.OffIcon;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OffIcon.Selector is not null)
        {
            return NameSelectors.OffIcon.Selector!(item);
        }

        return NameSelectors.OffIcon.GetValue(item);
    }

    private string? GetOffIconName(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.OffIconName;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.OffIconName;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OffIconName.Selector is not null)
        {
            return NameSelectors.OffIconName.Selector!(item);
        }

        return NameSelectors.OffIconName.GetValue(item);
    }

    private string? GetAriaLabel(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.AriaLabel;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.AriaLabel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.AriaLabel.Selector is not null)
        {
            return NameSelectors.AriaLabel.Selector!(item);
        }

        return NameSelectors.AriaLabel.GetValue(item);
    }

    internal string? GetBadge(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Badge;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Badge;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Badge.Selector is not null)
        {
            return NameSelectors.Badge.Selector!(item);
        }

        return NameSelectors.Badge.GetValue(item);
    }

    internal string? GetHref(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Href;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Href;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Href.Selector is not null)
        {
            return NameSelectors.Href.Selector!(item);
        }

        return NameSelectors.Href.GetValue(item);
    }

    /// <summary>
    /// The rel attribute of a link item. A link opened in a new browsing context is given noopener unless the
    /// item asks for the opposite, so the page it opens cannot reach back through window.opener - the same
    /// hardening BitButton and BitActionButton apply to their own links.
    /// </summary>
    internal string? GetItemRel(TItem item)
    {
        return BitNewTabUtils.AddNoOpener(GetRel(item), GetTarget(item));
    }

    private BitLinkRels? GetRel(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Rel;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Rel;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Rel.Selector is not null)
        {
            return NameSelectors.Rel.Selector!(item);
        }

        return NameSelectors.Rel.GetValue(item);
    }

    internal string? GetTarget(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Target;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Target;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Target.Selector is not null)
        {
            return NameSelectors.Target.Selector!(item);
        }

        return NameSelectors.Target.GetValue(item);
    }

    internal bool GetIsLoading(TItem? item)
    {
        if (item is null) return false;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.IsLoading;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.IsLoading;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.IsLoading.Selector is not null)
        {
            return NameSelectors.IsLoading.Selector!(item);
        }

        return NameSelectors.IsLoading.GetValue(item, false);
    }

    internal bool GetIsDisabled(TItem? item)
    {
        if (item is null) return true;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.IsDisabled;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.IsDisabled;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.IsDisabled.Selector is not null)
        {
            return NameSelectors.IsDisabled.Selector!(item);
        }

        return NameSelectors.IsDisabled.GetValue(item, false);
    }

    private string? GetStyle(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Style;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Style;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Style.Selector is not null)
        {
            return NameSelectors.Style.Selector!(item);
        }

        return NameSelectors.Style.GetValue(item);
    }

    internal RenderFragment<TItem>? GetTemplate(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Template as RenderFragment<TItem>;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Template as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Template.Selector is not null)
        {
            return NameSelectors.Template.Selector!(item);
        }

        return NameSelectors.Template.GetValue(item);
    }

    private string? GetText(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Text;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Text;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Text.Selector is not null)
        {
            return NameSelectors.Text.Selector!(item);
        }

        return NameSelectors.Text.GetValue(item);
    }

    private string? GetOnText(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.OnText;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.OnText;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OnText.Selector is not null)
        {
            return NameSelectors.OnText.Selector!(item);
        }

        return NameSelectors.OnText.GetValue(item);
    }

    private string? GetOffText(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.OffText;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.OffText;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OffText.Selector is not null)
        {
            return NameSelectors.OffText.Selector!(item);
        }

        return NameSelectors.OffText.GetValue(item);
    }

    private string? GetTitle(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.Title;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.Title;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.Title.Selector is not null)
        {
            return NameSelectors.Title.Selector!(item);
        }

        return NameSelectors.Title.GetValue(item);
    }

    private string? GetOnTitle(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.OnTitle;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.OnTitle;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OnTitle.Selector is not null)
        {
            return NameSelectors.OnTitle.Selector!(item);
        }

        return NameSelectors.OnTitle.GetValue(item);
    }

    private string? GetOffTitle(TItem? item)
    {
        if (item is null) return null;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.OffTitle;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.OffTitle;
        }

        if (NameSelectors is null) return null;

        if (NameSelectors.OffTitle.Selector is not null)
        {
            return NameSelectors.OffTitle.Selector!(item);
        }

        return NameSelectors.OffTitle.GetValue(item);
    }

    private bool GetReversedIcon(TItem? item)
    {
        if (item is null) return false;

        if (item is BitButtonGroupItem buttonGroupItem)
        {
            return buttonGroupItem.ReversedIcon;
        }

        if (item is BitButtonGroupOption buttonGroupOption)
        {
            return buttonGroupOption.ReversedIcon;
        }

        if (NameSelectors is null) return false;

        if (NameSelectors.ReversedIcon.Selector is not null)
        {
            return NameSelectors.ReversedIcon.Selector!(item);
        }

        return NameSelectors.ReversedIcon.GetValue(item, false);
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _inPageHref?.Dispose();

        await base.DisposeAsync(disposing);
    }
}
