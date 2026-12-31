using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;

namespace Bit.BlazorUI;

/// <summary>
/// BitListBox is a list the user picks one item from, or several, that is always on the page rather than in a popup:
/// a form input like BitDropdown, without the dropdown.
/// </summary>
/// <remarks>
/// It is a WAI-ARIA listbox: a single tab stop, from which the arrow keys, Home, End and typing the start of a text
/// move between the items. In single select mode the selection follows the keyboard, the way a native list does; with
/// <see cref="MultiSelect"/>, Space (or Enter, or a click) adds the item to the selection or takes it out, Shift with the
/// arrow keys, Space or a click selects a range, Ctrl+A selects everything, and the selection is <see cref="Values"/>.
/// Both bind to an EditForm and are validated with it.
/// <br />
/// The items are given in one of three ways: <see cref="BitListBoxItem{TValue}"/> objects in <see cref="Items"/>,
/// objects of a custom class in <see cref="Items"/> read through <see cref="NameSelectors"/>, or
/// <see cref="BitListBoxOption{TValue}"/> components in <see cref="Options"/> (or as the child content).
/// </remarks>
public partial class BitListBox<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue> : BitInputBase<TValue> where TItem : class
{
    // The height, in px, of an item that is one line of text, which Virtualize starts out with.
    private const float DefaultItemSize = 33;

    // The keys the list box answers itself, whose default action (scrolling the page) is kept from happening.
    private static readonly string[] _navigationKeys = ["ArrowUp", "ArrowDown", "Home", "End", " "];

    // The same of a multi select list, which also answers the ones that select a range or everything.
    private static readonly string[] _multiSelectKeys =
        [.. _navigationKeys, "Shift+ArrowUp", "Shift+ArrowDown", "Shift+ ", "Mod+Shift+Home", "Mod+Shift+End", "Mod+a"];

    // Why the options of TItem never reach a list box of TValue, or null when they do (see OnInitialized).
    private static readonly string? _optionValueTypeMismatch = BitItemValueType.GetOptionMismatch(nameof(BitListBox<TItem, TValue>), typeof(TItem), typeof(TValue), typeof(BitListBoxOption<>));



    private List<TItem> _items = [];
    private IEnumerable<TItem>? _oldItems;
    // By the key each item is rendered with, rather than by position: Blazor hands an element its reference only when it
    // creates it, so the reference of an item kept across a render (moved by a reorder, or by new Items) is the one it
    // was created with, and the collection is never replaced.
    private readonly Dictionary<string, ElementReference> _optionRefs = [];

    // Set when an option registers or goes away, so the order of the items is read back from the document after the
    // render (see ReorderOptions).
    private bool _optionsOrderDirty;
    private string _OptionsContainerId => field ??= $"BitListBox-{UniqueId}-options";

    // Whether the live region of the error is on the page (see OnParametersSet).
    private bool _hasLiveRegion;

    // The item the keyboard is on: the one tab stop of the list, and the one moved by the keys.
    private int _activeIndex = -1;
    private bool _focusActiveAfterRender;
    private string[]? _registeredKeys;

    // Set when the item the keyboard is on moved or went away with a change of the items, so the focus follows it.
    private bool _focusTracked;
    private bool _followFocusAfterRender;

    // Set when Virtualize is turned on, which draws the items anew: the focus one of them had goes on to the list.
    private bool _focusListAfterRender;
    private bool? _oldVirtualize;

    // Whether Virtualize has rendered items of its own by now, so the list box no longer draws the first ones in its place.
    private bool _virtualizeTookOver;
    private float _watchedItemSize;
    private int[] _indexes = [];

    // A range of a multi select list runs from the anchor: the item last chosen, or the one Shift and an arrow key set
    // out from. The values there were at the anchor are kept beside the ones the last range left, so a range that is
    // made shorter gives back what it had taken; when the values are others by then, the page has set them, and the
    // next range starts from those.
    private int _anchorIndex = -1;
    private bool _extending;
    private TValue?[] _anchorValues = [];
    private TValue?[] _rangeValues = [];

    // Whether the single select Value names a selection at all. A Value never set is the default of its type, which
    // could be the value of an item (a 0 among int values) without that item ever having been chosen.
    private bool _hasValue;

    private readonly BitTypeahead _typeahead = new();

    private string _ListId => field ??= $"BitListBox-{UniqueId}-list";
    private string _LabelId => field ??= $"BitListBox-{UniqueId}-label";
    private string _ErrorId => field ??= $"BitListBox-{UniqueId}-error";
    private string _EmptyId => field ??= $"BitListBox-{UniqueId}-empty";

    private ElementReference _listRef;

    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The default values of the parameters of the list box, cascaded through a <see cref="BitParams"/>. A value set on
    /// the list box itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitListBoxParams.ParamName)]
    public BitListBoxParams? CascadingParameters { get; set; }



    /// <summary>
    /// The content of the list box, that are BitListBoxOption components.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for the different parts of the list box.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitListBoxClassStyles? Classes { get; set; }

    /// <summary>
    /// The values selected at first in multi select mode, when <see cref="Values"/> is not bound.
    /// </summary>
    [Parameter] public IEnumerable<TValue?>? DefaultValues { get; set; }

    /// <summary>
    /// The content shown when the list box has no item, instead of <see cref="EmptyText"/>. A screen reader reads it as the
    /// description of the list, so no control in it can be reached: keep it to text, icons and images.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// The text shown when the list box has no item. Default: <see cref="BitStrings.NoItemsFound"/>.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// A message saying what is wrong with the selection, shown under the list. Setting it marks the list box invalid.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Marks the list box invalid, with the same look and the same aria-invalid an <see cref="ErrorMessage"/> gives it.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// The items of the list box.
    /// </summary>
    [Parameter] public IEnumerable<TItem> Items { get; set; } = [];

    /// <summary>
    /// The height of an item in pixels, which <see cref="Virtualize"/> reserves for the ones it leaves out. The items it draws
    /// are measured, so it only has to be about right. Default: 33, a line of text.
    /// </summary>
    [Parameter] public float ItemSize { get; set; } = DefaultItemSize;

    /// <summary>
    /// The content of an item, instead of its icon, text and description. The check box of a multi select list stays the
    /// list box's, and typing still finds an item by its text. An item is an option, which a screen reader reads as plain
    /// text, so no control in it can be reached: keep it to text, icons and images.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// The visible label of the list box, which is also what names it to a screen reader.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// The height (any CSS length) past which the list scrolls.
    /// </summary>
    [Parameter] public string? MaxHeight { get; set; }

    /// <summary>
    /// Lets the user select several items, which are <see cref="Values"/> instead of <see cref="BitInputBase{TValue}.Value"/>.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool MultiSelect { get; set; }

    /// <summary>
    /// The names (or selectors) of the members the items are read from, for items of a custom class.
    /// </summary>
    [Parameter] public BitListBoxNameSelectors<TItem, TValue>? NameSelectors { get; set; }

    /// <summary>
    /// The callback for when the user acts on an item, with a double click or with Enter - which then no longer selects the
    /// item, as Space still does. It runs in a read-only list box too, whose items can be acted on but not chosen.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public EventCallback<TItem> OnActivateItem { get; set; }

    /// <summary>
    /// The callback for when an item is taken out of the selection in multi select mode.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnDeselectItem { get; set; }

    /// <summary>
    /// The callback for when an item is selected (in multi select mode, added to the selection).
    /// </summary>
    [Parameter] public EventCallback<TItem> OnSelectItem { get; set; }

    /// <summary>
    /// Alias for the ChildContent parameter: the items declared as BitListBoxOption components.
    /// </summary>
    [Parameter] public RenderFragment? Options { get; set; }

    /// <summary>
    /// How many items <see cref="Virtualize"/> draws beyond each end of the ones in view. Default: 3.
    /// </summary>
    [Parameter] public int OverscanCount { get; set; } = 3;

    /// <summary>
    /// Shows the validation messages of the cascading EditContext for the list box under it, where
    /// <see cref="ErrorMessage"/> goes, while there is no ErrorMessage of the app's own.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// Custom CSS styles for the different parts of the list box.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitListBoxClassStyles? Styles { get; set; }

    /// <summary>
    /// The values of the selected items in multi select mode. (two-way bound)
    /// </summary>
    [Parameter, TwoWayBound]
    [CallOnSet(nameof(OnSetValues))]
    public IEnumerable<TValue?>? Values { get; set; }

    /// <summary>
    /// The expression that identifies the bound <see cref="Values"/>, which is what ties the multi select mode to an
    /// EditContext. It is supplied by the compiler for a <c>@bind-Values</c> binding.
    /// </summary>
    [Parameter] public Expression<Func<IEnumerable<TValue?>?>>? ValuesExpression { get; set; }

    /// <summary>
    /// Draws only the items in view, for a list of thousands. The list needs a height to scroll in: a <see cref="MaxHeight"/>,
    /// or one of the app's own. The focus is then on the list itself, which tells a screen reader the item the keyboard is on.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Virtualize { get; set; }



    /// <summary>
    /// Moves the focus to the list box: to the item the keyboard is on, which is the selected one when it comes in.
    /// </summary>
    public override ValueTask FocusAsync() => FocusAsync(false);

    /// <summary>
    /// Moves the focus to the list box: to the item the keyboard is on, which is the selected one when it comes in.
    /// </summary>
    public override async ValueTask FocusAsync(bool preventScroll)
    {
        var index = GetTabStopIndex();

        // With no item to be on, the list itself is what takes the focus - unless there is no list on the page yet.
        var element = Virtualize ? _listRef : GetItemElement(index);
        if (element.Context is null) return;

        await element.FocusAsync(preventScroll);

        if (Virtualize && preventScroll is false) await ShowItemAsync(index);
    }



    protected override string RootElementClass => "bit-lbx";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(MultiSelect, "bit-lbx-mul");

        parts.Add(OnActivateItem.HasDelegate, "bit-lbx-act");

        parts.Add(ReadOnly, "bit-lbx-rdo");

        parts.Add(Required, "bit-lbx-req");

        parts.Add(Virtualize, "bit-lbx-vir");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        // Options that never reach the list box leave it with none, which it renders as the empty list it is rather
        // than throw (a component never throws). The developer is told which options to use.
        if (_optionValueTypeMismatch is not null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(), _optionValueTypeMismatch);
        }

        base.OnInitialized();

        if (MultiSelect)
        {
            if (ValuesHasBeenSet is false && DefaultValues is not null)
            {
                _ = AssignValues(DefaultValues);
            }
        }
        else
        {
            SetDefaultValue();
        }

        _hasValue = ValueHasBeenSet || DefaultValueHasBeenSet;
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The live region of the error is only rendered for a component whose ErrorMessage is written at all, even as a null for
        // now. Once there it stays, since it has to be on the page before the text meant to be announced out of it.
        _hasLiveRegion |= HasNotBeenSet(nameof(ErrorMessage)) is false || ErrorMessage.HasValue();

        // With options, the items are the options that registered themselves; Items is not read at all.
        if (ChildContent is null && Options is null && ReferenceEquals(_oldItems, Items) is false)
        {
            _oldItems = Items;
            SetItems(Items?.ToList() ?? []);
        }

        if (ValueHasBeenSet) _hasValue = true;

        if (Virtualize is false) _virtualizeTookOver = false;

        if (Virtualize != _oldVirtualize)
        {
            _focusListAfterRender = Virtualize && _oldVirtualize is false;
            _oldVirtualize = Virtualize;
        }

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        var keys = MultiSelect ? _multiSelectKeys : _navigationKeys;
        if (ReferenceEquals(_registeredKeys, keys) is false)
        {
            _registeredKeys = keys;

            await _js.BitUtilsRegisterPreventKeys(_listRef, keys);
        }

        if (Virtualize && _watchedItemSize != _ItemSize)
        {
            _watchedItemSize = _ItemSize;

            await _js.BitUtilsWatchActiveOption(_listRef, _ItemSize);
        }

        // From the start, since the focus may be on an item the user has not acted on when Virtualize takes the item away. The
        // focus of a virtualized list is never on an item.
        if (_focusTracked is false && Virtualize is false)
        {
            _focusTracked = true;

            await _js.BitUtilsTrackFocus(_listRef);
        }

        if (_focusListAfterRender)
        {
            _focusListAfterRender = false;

            if (Disabled is false)
            {
                await _js.BitUtilsFollowFocus(_listRef, _listRef);
                await ShowItemAsync(GetTabStopIndex(), true);
            }
        }

        if (_focusActiveAfterRender)
        {
            _focusActiveAfterRender = false;

            var index = GetTabStopIndex();

            if (Virtualize)
            {
                await ShowItemAsync(index);
            }
            else if (GetItemElement(index) is { Context: not null } element)
            {
                await _js.BitUtilsFocusOption(element);
            }
        }

        if (_followFocusAfterRender)
        {
            _followFocusAfterRender = false;

            var index = GetTabStopIndex();
            var element = GetItemElement(index);

            if (Virtualize)
            {
                await ShowItemAsync(index, true);
            }
            else if (Disabled is false && element.Context is not null)
            {
                await _js.BitUtilsFollowFocus(_listRef, element);
            }
        }

        if (_optionsOrderDirty)
        {
            _optionsOrderDirty = false;

            try
            {
                var orderedOptionIds = await _js.BitUtilsGetChildrenAttributes(_OptionsContainerId, BitListBoxOption<TValue>._OPTION_ID_ATTRIBUTE);

                if (IsDisposed || orderedOptionIds is null) return;

                ReorderOptions(orderedOptionIds);
            }
            catch (JSDisconnectedException) { } // the circuit is gone, so there is no page left to order the items for
            catch (JSException) { } // reading the markers failed, which only leaves the items in the order they registered
        }
    }



    /// <summary>
    /// The item the keyboard is on, once the user has acted on the list, for a component built out of list boxes that answers
    /// a key of its own on it (the Delete of a BitTransferList).
    /// </summary>
    internal TItem? ActiveItem => _activeIndex >= 0 && _activeIndex < _items.Count ? _items[_activeIndex] : null;

    /// <summary>
    /// Scrolls the item at the index into view, drawn yet or not, and only while the focus is on the list itself if asked so.
    /// </summary>
    internal ValueTask ShowItemAsync(int index, bool onlyFocused = false)
    {
        if (index < 0 || index >= _items.Count || _listRef.Context is null) return ValueTask.CompletedTask;

        return _js.BitUtilsShowOption(_listRef, GetOptionId(index), index, _ItemSize, onlyFocused);
    }

    // The script reads the place of the item off the end of it.
    private string GetOptionId(int index) => $"{_ListId}-{index}";

    internal void RegisterOption(BitListBoxOption<TValue> option)
    {
        // Appended in place: a copy per option would make a list of them cost the square of its length to register.
        _items.Add((option as TItem)!);
        _optionsOrderDirty = true;

        StateHasChanged();
    }

    internal void UnregisterOption(BitListBoxOption<TValue> option)
    {
        // The options unregister while they are disposed, which also happens when the list box itself goes away, so a
        // render is only asked for while the list box is still alive.
        if (IsDisposing) return;

        SetItems(_items.Where(i => ReferenceEquals(i, option) is false).ToList());
        _optionsOrderDirty = true;

        StateHasChanged();
    }

    // The list box draws the items from the options and reads their values while it renders, so a change to the
    // parameters of an option needs a render of the list box to show.
    internal void NotifyOptionParametersChanged()
    {
        if (IsDisposed) return;

        StateHasChanged();
    }

    // An option rendered after the others (an @if that turns true) registers last, wherever it sits in the markup. So
    // the items are put back in the order of the options' markers in the document, which is the order of the markup.
    internal void ReorderOptions(string[] orderedOptionIds)
    {
        if (orderedOptionIds.Length == 0) return;

        Dictionary<string, TItem> options = new(_items.Count);

        foreach (var item in _items)
        {
            if (item is BitListBoxOption<TValue> option) options.TryAdd(option._OptionId, item);
        }

        List<TItem> ordered = new(_items.Count);

        foreach (var optionId in orderedOptionIds)
        {
            // Taken out as it is placed, so an id read twice places its option once.
            if (options.Remove(optionId, out var item)) ordered.Add(item);
        }

        ordered.AddRange(_items.Except(ordered));

        if (ordered.SequenceEqual(_items)) return;

        SetItems(ordered);

        StateHasChanged();
    }

    private void SetItems(List<TItem> items)
    {
        var previous = _items;

        _items = items;

        // An emptied list renders no Virtualize, so the next one starts out without items again.
        if (_items.Count == 0) _virtualizeTookOver = false;

        // The references of the items no longer in the list go with them.
        if (Virtualize is false && _optionRefs.Count > 0)
        {
            var keys = _items.Select((item, index) => GetItemKey(item, index)).ToHashSet();
            foreach (var key in _optionRefs.Keys.Where(k => keys.Contains(k) is false).ToList())
            {
                _optionRefs.Remove(key);
            }
        }

        FollowItems(previous);
    }

    // The keyboard stays on the item it was on, wherever that item has moved to, and goes to the nearest one left when it
    // is gone: the next one, else the one before.
    private void FollowItems(List<TItem> previous)
    {
        if (_activeIndex < 0 && _anchorIndex < 0) return;

        Dictionary<(string, object), int>? places = null;

        if (_activeIndex >= 0)
        {
            var active = Find(_activeIndex);
            var gone = active < 0;

            for (var i = _activeIndex + 1; active < 0 && i < previous.Count; i++) active = FindEnabledOne(i);
            for (var i = _activeIndex - 1; active < 0 && i >= 0; i--) active = FindEnabledOne(i);

            if (gone || active != _activeIndex) _followFocusAfterRender = true;

            _activeIndex = active;
        }

        if (_anchorIndex >= 0)
        {
            _anchorIndex = Find(_anchorIndex);
            if (_anchorIndex < 0) _extending = false;
        }

        int FindEnabledOne(int index)
        {
            var place = Find(index);

            return place >= 0 && GetIsDisabled(_items[place]) is false ? place : -1;
        }

        // The place among the items of the one that was at the index, or -1 when it is gone.
        int Find(int index)
        {
            if (index >= previous.Count) return -1;

            var identity = GetIdentity(previous[index]);

            if (index < _items.Count && identity.Equals(GetIdentity(_items[index]))) return index;

            if (places is null)
            {
                places = new(_items.Count);
                for (var i = 0; i < _items.Count; i++) places.TryAdd(GetIdentity(_items[i]), i);
            }

            return places.TryGetValue(identity, out var place) ? place : -1;
        }
    }

    // What makes an item the same one in another list of items: its key, else its value, else the object it is. Which of
    // them it is goes with it, so the key of one item is never taken for the same value of another.
    private (string Source, object Id) GetIdentity(TItem item)
    {
        if (GetKey(item) is { } key) return ("key", key);

        if (GetValue(item) is { } value) return ("value", value);

        return ("item", item);
    }

    // The component never reads its value off a string, so a string handed to it is turned down as one that does not
    // parse - with the message saying what to bind to - rather than with an exception: a component never throws.
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TValue result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        result = default;
        parsingErrorMessage = $"This component does not parse string inputs. Bind to the '{nameof(CurrentValue)}' property, not '{nameof(CurrentValueAsString)}'.";
        return false;
    }

    protected override void CreateFieldIdentifier()
    {
        if (MultiSelect)
        {
            CreateFieldIdentifier(ValuesExpression, typeof(ICollection<TValue?>));
        }
        else
        {
            base.CreateFieldIdentifier();
        }
    }

    /// <summary>
    /// Whether the app itself has rejected the selection, by the flag or by a message saying why.
    /// </summary>
    protected override bool HasError => Invalid || ErrorMessage.HasValue();



    // The message under the list: the app's own, or else the EditContext's when it is asked for.
    private string? ShownErrorMessage => ErrorMessage.HasValue() ? ErrorMessage
                                         : ShowValidationMessage ? FieldValidationMessage
                                         : null;

    // Written the same in every culture, since it is the server that reads it rather than the user.
    private static string? FormatFieldValue(TValue? value) => Convert.ToString(value, CultureInfo.InvariantCulture);

    // The size Virtualize is given, which throws on one that is not positive.
    private float _ItemSize => ItemSize > 0 ? ItemSize : DefaultItemSize;

    // The one item of the list in the tab order: the one the keyboard is on, else the first selected one, else the
    // first that can be selected.
    private int GetTabStopIndex() => IsActiveIndexUsable ? _activeIndex : GetTabStopIndex(GetSelectedValues());

    private int GetTabStopIndex(HashSet<TValue?>? selectedValues)
    {
        if (IsActiveIndexUsable) return _activeIndex;

        // With nothing selected there is no item to look for, however many there are.
        if (MultiSelect ? selectedValues?.Count > 0 : _hasValue)
        {
            var selected = _items.FindIndex(i => GetIsDisabled(i) is false && IsSelected(i, selectedValues));
            if (selected >= 0) return selected;
        }

        return _items.FindIndex(i => GetIsDisabled(i) is false);
    }

    private bool IsActiveIndexUsable => _activeIndex >= 0 && _activeIndex < _items.Count && GetIsDisabled(_items[_activeIndex]) is false;

    // The places of the items, which only change with their number.
    private int[] GetIndexes()
    {
        if (_indexes.Length != _items.Count) _indexes = [.. Enumerable.Range(0, _items.Count)];

        return _indexes;
    }

    // How many items the list box draws itself until Virtualize renders its own (see BitVirtualizeWindow).
    private int GetFirstWindowCount() => Virtualize && _virtualizeTookOver is false
        ? Math.Min(_items.Count, BitVirtualizeWindow.Estimate(_ItemSize, OverscanCount))
        : 0;

    private void TakeOverFirstWindow()
    {
        if (_virtualizeTookOver) return;

        _virtualizeTookOver = true;

        if (IsDisposed is false) StateHasChanged();
    }

    // The spacer Virtualize reserves the height of the items it does not render with.
    private string GetSpacerStyle(int count) => FormattableString.Invariant($"height:{count * _ItemSize}px;flex-shrink:0;");

    // The values of a multi select list, read into a set once for all the items that are asked about: a scan of them per
    // item is the product of the two. It is read again every time, since the page may change its collection in place.
    private HashSet<TValue?>? GetSelectedValues() => MultiSelect && Values is not null ? [.. Values] : null;

    private bool IsSelected(TItem item, HashSet<TValue?>? selectedValues)
    {
        var value = GetValue(item);

        if (MultiSelect) return selectedValues?.Contains(value) ?? false;

        return _hasValue && EqualityComparer<TValue>.Default.Equals(Value, value);
    }

    private async Task SelectAsync(int itemIndex)
    {
        var item = _items[itemIndex];

        if (Disabled || ReadOnly || GetIsDisabled(item)) return;

        var value = GetValue(item);

        if (MultiSelect)
        {
            var values = Values?.ToList() ?? [];
            var index = values.FindIndex(v => EqualityComparer<TValue>.Default.Equals(v, value));
            var selecting = index < 0;

            if (selecting)
            {
                values.Add(value);
            }
            else
            {
                values.RemoveAt(index);
            }

            // Before the values are assigned, which hands them to the page: it may well give new items in return.
            SetAnchor(itemIndex, values);

            if (await AssignValues(values) is false) return;

            await (selecting ? OnSelectItem : OnDeselectItem).InvokeAsync(item);
        }
        else
        {
            if (InvalidValueBinding()) return;

            if (_hasValue && EqualityComparer<TValue>.Default.Equals(Value, value)) return;

            _hasValue = true;

            await SetCurrentValueAsync(value);

            await OnSelectItem.InvokeAsync(item);
        }
    }

    private void SetAnchor(int index, IEnumerable<TValue?>? values)
    {
        _anchorIndex = index;
        _anchorValues = [.. values ?? []];
        _rangeValues = _anchorValues;
    }

    // Selects every item from the anchor to the given one, on top of the values there were at the anchor.
    private async Task SelectRangeAsync(int index)
    {
        if (Disabled || ReadOnly) return;

        if (_anchorIndex < 0)
        {
            SetAnchor(index, Values);
        }
        else if (_rangeValues.SequenceEqual(Values ?? []) is false)
        {
            _anchorValues = [.. Values ?? []];
        }

        List<TValue?> values = [.. _anchorValues];
        HashSet<TValue?> known = [.. values];

        // A range made shorter gives back only what the user could take out: an item it had taken may have been disabled,
        // or have left the list, since.
        var selectable = GetSelectableValues();
        foreach (var value in Values ?? [])
        {
            if (selectable.Contains(value) is false && known.Add(value)) values.Add(value);
        }

        for (var i = Math.Min(_anchorIndex, index); i <= Math.Max(_anchorIndex, index); i++)
        {
            if (GetIsDisabled(_items[i])) continue;

            var value = GetValue(_items[i]);
            if (known.Add(value)) values.Add(value);
        }

        _rangeValues = [.. values];

        await SetSelectionAsync(values);
    }

    // Selects every item that can be, or takes them all out when they are selected already. What the user cannot choose
    // stays as it is: a disabled item, and a value none of the items has.
    private async Task ToggleAllAsync()
    {
        if (Disabled || ReadOnly) return;

        var selected = GetSelectedValues() ?? [];
        var all = GetSelectableValues();

        _anchorIndex = -1;
        _extending = false;

        await SetSelectionAsync(all.IsSubsetOf(selected)
            ? [.. (Values ?? []).Where(v => all.Contains(v) is false)]
            : [.. Values ?? [], .. all.Where(v => selected.Contains(v) is false)]);
    }

    // The values the user can select and take out: the ones of the items that are not disabled.
    private HashSet<TValue?> GetSelectableValues() => _items.Where(i => GetIsDisabled(i) is false).Select(GetValue).ToHashSet();

    // Assigns the values of several items at once, and tells the page of each item that was selected or taken out.
    private async Task SetSelectionAsync(List<TValue?> values)
    {
        var before = GetSelectedValues() ?? [];
        var after = values.ToHashSet();

        if (before.SetEquals(after)) return;

        // Told apart before the values are assigned, which hands them to the page: it may well change the items, or the
        // value of one, in return.
        List<(TItem Item, bool Selected)> changes = [];

        if (OnSelectItem.HasDelegate || OnDeselectItem.HasDelegate)
        {
            foreach (var item in _items)
            {
                var value = GetValue(item);
                var selected = after.Contains(value);

                if (selected != before.Contains(value)) changes.Add((item, selected));
            }
        }

        if (await AssignValues(values) is false) return;

        foreach (var (item, selected) in changes)
        {
            await (selected ? OnSelectItem : OnDeselectItem).InvokeAsync(item);
        }
    }

    private void OnSetValues()
    {
        NotifyFieldChanged();
    }

    private async Task HandleOnItemClick(int index, MouseEventArgs e)
    {
        if (Disabled || index >= _items.Count || GetIsDisabled(_items[index])) return;

        _activeIndex = index;
        _extending = MultiSelect && e.ShiftKey;

        await (_extending ? SelectRangeAsync(index) : SelectAsync(index));
    }

    // None at all while the page asks for none, which leaves the handler out of the markup of every item. The callback is
    // made in a method of its own, since one holding the lambda allocates its closure even when it makes none.
    private EventCallback<MouseEventArgs> GetDoubleClickCallback(int index) => OnActivateItem.HasDelegate ? CreateDoubleClickCallback(index) : default;

    private EventCallback<MouseEventArgs> CreateDoubleClickCallback(int index) =>
        EventCallback.Factory.Create<MouseEventArgs>(this, () => ActivateAsync(index));

    private async Task ActivateAsync(int index)
    {
        if (Disabled || index < 0 || index >= _items.Count || GetIsDisabled(_items[index])) return;

        _activeIndex = index;

        await OnActivateItem.InvokeAsync(_items[index]);
    }

    private async Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        if (Disabled || string.IsNullOrEmpty(e.Key)) return;

        var current = GetTabStopIndex();
        if (current < 0) return;

        // The item a key is pressed on is the one the keyboard is on from then on, so the focus knows where to go when a
        // handler of the page takes the item away (a Delete). The keys that only pass by say nothing of the kind.
        if (e.Key is not ("Tab" or "Shift" or "Control" or "Alt" or "Meta")) _activeIndex = current;

        // Alt with a key is the browser's or the page's (a BitTransferList orders its items with it), never the list's own.
        if (e.AltKey) return;

        var modified = e.CtrlKey || e.MetaKey;

        if (MultiSelect)
        {
            if (modified && e.ShiftKey is false && e.Key is "a" or "A")
            {
                await ToggleAllAsync();
                return;
            }

            if (modified is false && e.ShiftKey && e.Key is " ")
            {
                _extending = true;
                await SelectRangeAsync(current);
                return;
            }
        }

        if (e.Key is " " or "Enter")
        {
            if (e.ShiftKey || modified) return;

            if (e.Key is "Enter" && OnActivateItem.HasDelegate)
            {
                await ActivateAsync(current);
                return;
            }

            _extending = false;
            await SelectAsync(current);
            return;
        }

        int target;

        switch (e.Key)
        {
            case "ArrowDown":
                target = FindEnabled(current, 1);
                break;
            case "ArrowUp":
                target = FindEnabled(current, -1);
                break;
            case "Home":
                target = FindEnabled(-1, 1);
                break;
            case "End":
                target = FindEnabled(_items.Count, -1);
                break;
            default:
                if (e.Key.Length != 1 || modified) return;
                target = FindByTypeahead(e.Key, current);
                break;
        }

        // Shift and an arrow key select what the keyboard passes, and Ctrl+Shift with Home or End all the way there.
        if (MultiSelect && e.ShiftKey && (e.Key is "ArrowDown" or "ArrowUp" ? modified is false : modified && e.Key is "Home" or "End"))
        {
            if (_extending is false) SetAnchor(current, Values);
            _extending = true;

            if (target < 0) target = current;

            if (target != current)
            {
                _activeIndex = target;
                _focusActiveAfterRender = true;
            }

            await SelectRangeAsync(target);
            return;
        }

        if (target < 0 || target == current) return;

        _extending = false;
        _activeIndex = target;
        _focusActiveAfterRender = true;

        // The selection follows the keyboard in single select mode, the way a native list does; with several to
        // choose, moving only moves, and Space is what chooses.
        if (MultiSelect is false)
        {
            await SelectAsync(target);
        }
    }

    // The next item from the given index in the given direction that can be selected, or -1 at the end of the list.
    private int FindEnabled(int from, int step)
    {
        for (var i = from + step; i >= 0 && i < _items.Count; i += step)
        {
            if (GetIsDisabled(_items[i]) is false) return i;
        }

        return -1;
    }

    // Typing the start of a text moves to the next item whose text starts with what has been typed so far; a pause
    // starts over. The same letter typed again moves on to the next item that starts with it.
    private int FindByTypeahead(string key, int current)
    {
        return _typeahead.Find(key, _items.Count, current, i => GetText(_items[i]), i => GetIsDisabled(_items[i]));
    }

    private string GetItemClass(TItem item, bool selected, bool disabled, bool current)
    {
        return BitStringJoin.Join(' ', "bit-lbx-itm",
                                       selected ? "bit-lbx-sel" : null,
                                       selected ? Classes?.SelectedItem : null,
                                       disabled ? "bit-lbx-ids" : null,
                                       current ? "bit-lbx-cur" : null,
                                       Classes?.Item,
                                       GetClass(item))!;
    }

    private string? GetItemStyle(TItem item, bool selected)
    {
        return BitStringJoin.Join(';', Styles?.Item, selected ? Styles?.SelectedItem : null, GetStyle(item));
    }

    private string? GetListStyle()
    {
        return BitStringJoin.Join(';', MaxHeight.HasValue() ? $"max-height:{MaxHeight}" : null, Styles?.List);
    }

    private ElementReference GetItemElement(int index)
    {
        if (index < 0 || index >= _items.Count) return _listRef;

        return _optionRefs.TryGetValue(GetItemKey(_items[index], index), out var element) ? element : default;
    }

    private string GetItemKey(TItem item, int index) => GetKey(item) ?? index.ToString(CultureInfo.InvariantCulture);



    // The item readers, for each of the three ways the items are given: BitListBoxItem objects, BitListBoxOption
    // components, or objects of a custom class read through NameSelectors - by a selector when one is given, and by the
    // name of the member otherwise. A custom item with no NameSelectors has nothing to be read by.

    private T? Read<T>(TItem item,
                       Func<BitListBoxItem<TValue>, T?> fromItem,
                       Func<BitListBoxOption<TValue>, T?> fromOption,
                       BitNameSelectorPair<TItem, T>? selector)
    {
        if (item is BitListBoxItem<TValue> listBoxItem) return fromItem(listBoxItem);

        if (item is BitListBoxOption<TValue> listBoxOption) return fromOption(listBoxOption);

        if (selector is null) return default;

        return selector.Selector is not null
            ? selector.Selector(item)
            : selector.GetValue(item);
    }

    private string? GetAriaLabel(TItem item) => Read(item, i => i.AriaLabel, o => o.AriaLabel, NameSelectors?.AriaLabel);

    private string? GetClass(TItem item) => Read(item, i => i.Class, o => o.Class, NameSelectors?.Class);

    private string? GetDescription(TItem item) => Read(item, i => i.Description, o => o.Description, NameSelectors?.Description);

    private BitIconInfo? GetIcon(TItem item) => BitIconInfo.From(Read(item, i => i.Icon, o => o.Icon, NameSelectors?.Icon),
                                                                 Read(item, i => i.IconName, o => o.IconName, NameSelectors?.IconName));

    private bool GetIsDisabled(TItem item) => Read(item, i => i.IsDisabled, o => o.IsDisabled, NameSelectors?.IsDisabled);

    private string? GetKey(TItem item) => Read(item, i => i.Key, o => o.Key, NameSelectors?.Key);

    private string? GetStyle(TItem item) => Read(item, i => i.Style, o => o.Style, NameSelectors?.Style);

    private string? GetText(TItem item) => Read(item, i => i.Text, o => o.Text, NameSelectors?.Text);

    private string? GetTitle(TItem item) => Read(item, i => i.Title, o => o.Title, NameSelectors?.Title);

    private TValue? GetValue(TItem item) => Read(item, i => i.Value, o => o.Value, NameSelectors?.Value);
}
