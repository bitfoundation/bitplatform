using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// BitTransferList is a form input for choosing some items out of many, drawn as two lists side by side: what can still be
/// chosen, and what has been. The user selects items in one list and moves them to the other with the buttons between them,
/// the keyboard or a double click, and can search the lists and order the chosen items where the page lets them.
/// </summary>
/// <remarks>
/// <see cref="Items"/> holds every item, chosen or not, and <see cref="BitInputBase{TValue}.Value"/> the values of the chosen
/// ones, in the order they are listed in. Every move hands back a new collection - the app's own is never changed in place -
/// and <see langword="null"/> once nothing is chosen, which is what <c>[Required]</c> rejects.
/// <br />
/// The items are the ones of a <see cref="BitListBox{TItem, TValue}"/>: <see cref="BitListBoxItem{TValue}"/> objects, or
/// objects of a custom class read through <see cref="NameSelectors"/>. Each needs a value of its own, which is what tells it
/// from the others; a disabled one stays in the list it is in.
/// </remarks>
public partial class BitTransferList<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue> : BitInputBase<ICollection<TValue>?> where TItem : class
{
    // How long typing has to pause before the list is searched.
    private const int SearchDebounceTime = 150;

    // The keys the chosen list is ordered with, which would scroll the page by themselves in some browsers.
    private static readonly string[] _orderKeys = ["Alt+ArrowUp", "Alt+ArrowDown"];

    private readonly Panel _source = new(BitTransferListSide.Source);
    private readonly Panel _target = new(BitTransferListSide.Target);

    // Whether the app is being asked about a move, which the next one waits for: it may well open a dialog to answer.
    private bool _asking;

    // Whether the live region of the error is on the page (see OnParametersSet).
    private bool _hasLiveRegion;

    private string? _announcement;
    private bool _announceTick;

    // The value before the last change that was announced, which a page that does not take the change hands back.
    private bool _announced;
    private ICollection<TValue>? _valueBeforeChange;

    private bool _orderKeysRegistered;

    // The place in the chosen list of the item to scroll to after the render, or -1 for none.
    private int _scrollToAfterRender = -1;

    private bool _reportedUnknownValue;
    private bool _reportedSharedValue;

    private string _LabelId => field ??= $"BitTransferList-{UniqueId}-label";
    private string _ErrorId => field ??= $"BitTransferList-{UniqueId}-error";
    private string _SourceCountId => field ??= $"BitTransferList-{UniqueId}-source-count";
    private string _TargetCountId => field ??= $"BitTransferList-{UniqueId}-target-count";

    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The default values of the parameters of the transfer list, cascaded through a <see cref="BitParams"/>. A value set
    /// on the transfer list itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitTransferListParams.ParamName)]
    public BitTransferListParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for the different parts of the transfer list.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitTransferListClassStyles? Classes { get; set; }

    /// <summary>
    /// The content a list shows when it has no item, instead of <see cref="EmptyText"/>. A screen reader reads it as the
    /// description of the list, so no control in it can be reached: keep it to text, icons and images.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// The text a list shows when it has no item. Default: <see cref="BitStrings.NoItemsFound"/>.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// A message saying what is wrong with the chosen items, shown under the lists. Setting it marks the transfer list
    /// invalid.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The height (any CSS length) of the two lists, past which they scroll. Both always have the same.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? Height { get; set; }

    /// <summary>
    /// Marks the transfer list invalid, with the same look and the same aria-invalid an <see cref="ErrorMessage"/> gives it.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// Every item there is to choose from, the chosen ones included. An item is told from the others by its value: of two
    /// with the same one, only the first is shown.
    /// </summary>
    [Parameter] public IEnumerable<TItem>? Items { get; set; }

    /// <summary>
    /// The height of an item in pixels, which <see cref="Virtualize"/> reserves for the ones it leaves out. The items it draws
    /// are measured, so it only has to be about right. Default: 33, a line of text.
    /// </summary>
    [Parameter] public float ItemSize { get; set; } = 33;

    /// <summary>
    /// The content of an item, instead of its icon, text and description. An item is an option, which a screen reader reads
    /// as plain text, so no control in it can be reached: keep it to text, icons and images.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// The visible label of the transfer list, which is also what names it to a screen reader.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// The names (or selectors) of the members the items are read from, for items of a custom class.
    /// </summary>
    [Parameter] public BitListBoxNameSelectors<TItem, TValue>? NameSelectors { get; set; }

    /// <summary>
    /// The content a list shows when a search matched none of its items, instead of <see cref="NoResultsText"/>. A screen
    /// reader reads it as the description of the list, so no control in it can be reached: keep it to text, icons and images.
    /// </summary>
    [Parameter] public RenderFragment? NoResultsTemplate { get; set; }

    /// <summary>
    /// The text a list shows when a search matched none of its items. Default: <see cref="BitStrings.NoResultsFound"/>.
    /// </summary>
    [Parameter] public string? NoResultsText { get; set; }

    /// <summary>
    /// Leaves out the check box in the header of each list that selects all of its items. Ctrl+A (Command+A) in a list still
    /// does.
    /// </summary>
    [Parameter] public bool NoSelectAll { get; set; }

    /// <summary>
    /// The callback for when items are about to move to the other list, by any of the ways the user has. Setting
    /// <see cref="BitTransferListBeforeMoveArgs{TItem}.Cancel"/> leaves them where they are. No other move starts until it
    /// has answered. The answer applies to the items and the value as they are by then, so a handler that waits, for a dialog
    /// say, checks them again before it returns.
    /// </summary>
    [Parameter] public EventCallback<BitTransferListBeforeMoveArgs<TItem>> OnBeforeMove { get; set; }

    /// <summary>
    /// The callback for when items moved from one list to the other, once the value holds the change. Ordering the chosen
    /// items (<see cref="Reorderable"/>) only changes the value.
    /// </summary>
    [Parameter] public EventCallback<BitTransferListMoveArgs<TItem>> OnMove { get; set; }

    /// <summary>
    /// The callback for when the user searches a list, once typing pauses. A page that searches on a server gives the matches
    /// as the <see cref="Items"/>, the chosen ones always among them, and a <see cref="SearchFunction"/> that leaves them all.
    /// </summary>
    [Parameter] public EventCallback<BitTransferListSearchArgs> OnSearch { get; set; }

    /// <summary>
    /// How many items <see cref="Virtualize"/> draws beyond each end of the ones in view. Default: 3.
    /// </summary>
    [Parameter] public int OverscanCount { get; set; } = 3;

    /// <summary>
    /// Lets the user order the chosen items, with buttons beside their list and Alt with the up and down arrows in it. The
    /// order is that of the value, and a disabled item stays at its place.
    /// </summary>
    [Parameter] public bool Reorderable { get; set; }

    /// <summary>
    /// Finds the items of a list that match a search, in place of the built-in search for the text in the text and the
    /// description of an item, ignoring case. It gets the items of the list and the text, and returns the ones to show. They
    /// are shown in the order they have in the list, whatever order it returns them in.
    /// </summary>
    [Parameter] public Func<ICollection<TItem>, string, ICollection<TItem>>? SearchFunction { get; set; }

    /// <summary>
    /// Shows the buttons that move every item of a list at once. Default: true.
    /// </summary>
    [Parameter] public bool ShowMoveAll { get; set; } = true;

    /// <summary>
    /// Shows a search box over each list, which leaves only the items that match in it. The selected ones stay selected while
    /// they are not shown and move with the others; selecting all and moving all take only what is shown.
    /// </summary>
    [Parameter] public bool ShowSearchBox { get; set; }

    /// <summary>
    /// Shows the validation messages of the cascading EditContext for the transfer list under it, where
    /// <see cref="ErrorMessage"/> goes, while there is no ErrorMessage of the app's own.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// What stands under the list of what can still be chosen.
    /// </summary>
    [Parameter] public RenderFragment? SourceFooterTemplate { get; set; }

    /// <summary>
    /// The title of the list of what can still be chosen, which also names it to a screen reader. Default: the SourceTitle of
    /// <see cref="Strings"/>, <i>Available</i>.
    /// </summary>
    [Parameter] public string? SourceTitle { get; set; }

    /// <summary>
    /// The words of the transfer list, to translate or reword them.
    /// </summary>
    [Parameter] public BitTransferListStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for the different parts of the transfer list.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitTransferListClassStyles? Styles { get; set; }

    /// <summary>
    /// What stands under the list of the chosen items.
    /// </summary>
    [Parameter] public RenderFragment? TargetFooterTemplate { get; set; }

    /// <summary>
    /// The title of the list of the chosen items, which also names it to a screen reader. Default: the TargetTitle of
    /// <see cref="Strings"/>, <i>Chosen</i>.
    /// </summary>
    [Parameter] public string? TargetTitle { get; set; }

    /// <summary>
    /// Draws only the items in view, for lists of thousands. The focus is then on a list itself, which tells a screen reader
    /// the item the keyboard is on.
    /// </summary>
    [Parameter] public bool Virtualize { get; set; }



    /// <summary>
    /// Moves the focus to the list of what can still be chosen, or to the list of the chosen items when that one is empty.
    /// </summary>
    public override ValueTask FocusAsync() => FocusAsync(false);

    /// <summary>
    /// Moves the focus to the list of what can still be chosen, or to the list of the chosen items when that one is empty.
    /// </summary>
    public override ValueTask FocusAsync(bool preventScroll)
    {
        var panel = _source.Items.Count == 0 && _target.Items.Count > 0 ? _target : _source;

        return panel.ListBox?.FocusAsync(preventScroll) ?? ValueTask.CompletedTask;
    }



    protected override string RootElementClass => "bit-tsl";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(ReadOnly, "bit-tsl-rdo");

        parts.Add(Required, "bit-tsl-req");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        if (Height.HasValue()) parts.Add($"--bit-tsl-hgt:{Height}");

        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();

        SetDefaultValue();
    }

    protected override void OnParametersSet()
    {
        // Before anything below reads the parameters a BitParams may fill in.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();

        // The live region of the error is only rendered for a component whose ErrorMessage is written at all, even as a null for
        // now. Once there it stays, since it has to be on the page before the text meant to be announced out of it.
        _hasLiveRegion |= HasNotBeenSet(nameof(ErrorMessage)) is false || ErrorMessage.HasValue();

        // A page that answers at once is rendered only after the change was said: what it did not take is not said.
        if (_announced && ReferenceEquals(Value, _valueBeforeChange))
        {
            _announced = false;
            _announcement = null;
        }

        // On every pass, since a page may change its collections, or an item in one, in place.
        Arrange();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        var ordering = Reorderable && Locked is false;
        if (ordering != _orderKeysRegistered)
        {
            _orderKeysRegistered = ordering;

            await _js.BitUtilsRegisterPreventKeys(_target.ListRef, ordering ? _orderKeys : []);
        }

        await KeepEnterFromSubmittingAsync(_source);
        await KeepEnterFromSubmittingAsync(_target);

        if (_scrollToAfterRender >= 0 && _target.ListBox is not null)
        {
            var index = _scrollToAfterRender;
            _scrollToAfterRender = -1;

            await _target.ListBox.ShowItemAsync(index);
        }
    }

    // Enter in a text field submits the form around it, and a search is not what the form is for. A search box that comes
    // back after it was left out is another element.
    private async Task KeepEnterFromSubmittingAsync(Panel panel)
    {
        if (ShowSearchBox is false || panel.SearchBox is null) return;

        var input = panel.SearchBox.InputElement;
        if (input.Context is null || input.Id == panel.SearchInputId) return;

        panel.SearchInputId = input.Id;

        await _js.BitUtilsRegisterPreventKeys(input, ["Enter"]);
    }

    // The value is a collection of values, which no string says: one handed to the component is turned down as one that does
    // not parse, rather than with an exception (a component never throws).
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out ICollection<TValue>? result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        result = default;
        parsingErrorMessage = $"This component does not parse string inputs. Bind to the '{nameof(CurrentValue)}' property, not '{nameof(CurrentValueAsString)}'.";
        return false;
    }

    /// <summary>
    /// Whether the app itself has rejected the chosen items, by the flag or by a message saying why.
    /// </summary>
    protected override bool HasError => Invalid || ErrorMessage.HasValue();



    private BitTransferListStrings Words => Strings ?? BitTransferListStrings.Default;

    // Whether the user can neither select nor move anything.
    private bool Locked => Disabled || ReadOnly;

    // The message under the lists: the app's own, or else the EditContext's when it is asked for.
    private string? ShownErrorMessage => ErrorMessage.HasValue() ? ErrorMessage
                                         : ShowValidationMessage ? FieldValidationMessage
                                         : null;

    private string TitleOf(Panel panel) => panel.Side is BitTransferListSide.Target
        ? TargetTitle ?? Words.TargetTitle
        : SourceTitle ?? Words.SourceTitle;

    private string CountIdOf(Panel panel) => panel.Side is BitTransferListSide.Target ? _TargetCountId : _SourceCountId;

    private string CountOf(Panel panel)
    {
        var count = panel.Items.Count;

        if (panel.Marked.Count > 0 && ReadOnly is false)
        {
            var hidden = panel.Marked.Count - panel.ShownMarks;

            return hidden > 0
                ? Words.Format(w => w.SelectedHiddenFormat, panel.Marked.Count, count, hidden)
                : Words.Format(w => w.SelectedFormat, panel.Marked.Count, count);
        }

        return count == 1 ? Words.ItemText : Words.Format(w => w.ItemsFormat, count);
    }

    // The attributes of a list: the count describes it, and so does what is wrong with the value where the value is. The
    // page's own attributes of the input go to the list that holds the value too.
    private Dictionary<string, object> GetListAttributes(Panel panel)
    {
        if (panel.Side is BitTransferListSide.Source) return new() { ["aria-describedby"] = _SourceCountId };

        return new(InputHtmlAttributes ?? [])
        {
            ["aria-describedby"] = BitStringJoin.Join(' ', _TargetCountId,
                                                           ShownErrorMessage.HasValue() ? _ErrorId : null,
                                                           GetSplattedInputAttribute("aria-describedby"))!
        };
    }

    private static string? FormatFieldValue(TValue value) => Convert.ToString(value, CultureInfo.InvariantCulture);



    // Puts every item into the list it belongs to: the chosen ones in the order of the value, the rest in their own.
    private void Arrange()
    {
        List<TItem> source = [];
        List<TItem> target = [];

        // The values are the keys inside a tuple, which takes a null one too.
        Dictionary<ValueTuple<TValue?>, TItem> items = [];
        List<(TValue? Value, TItem Item)> ordered = [];
        var shared = false;

        foreach (var item in Items ?? [])
        {
            if (item is null) continue;

            var value = GetValue(item);

            if (items.TryAdd(new(value), item))
            {
                ordered.Add((value, item));
            }
            else
            {
                shared = true;
            }
        }

        HashSet<TValue?> chosen = [];
        var unknown = false;

        foreach (var value in Value ?? [])
        {
            if (items.TryGetValue(new(value), out var item) is false)
            {
                unknown = true;
            }
            else if (chosen.Add(value))
            {
                target.Add(item);
            }
        }

        foreach (var (value, item) in ordered)
        {
            if (chosen.Contains(value) is false) source.Add(item);
        }

        SetItems(_source, source);
        SetItems(_target, target);

        if (shared && _reportedSharedValue is false)
        {
            _reportedSharedValue = true;

            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                "Several of the Items have the same value, and only the first of them is shown. Give each item a value of its " +
                "own, and for items of a custom class name the member that holds it through NameSelectors.");
        }

        // Without any item, the page is most likely still loading them.
        if (unknown && ordered.Count > 0 && _reportedUnknownValue is false)
        {
            _reportedUnknownValue = true;

            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                "The Value holds a value none of the Items has. It is kept in the Value and not shown: add its item to the " +
                "Items, or take it out of the Value.");
        }
    }

    private void SetItems(Panel panel, List<TItem> items)
    {
        var search = SearchOf(panel);
        if (search is null)
        {
            panel.SetItems(items, GetMovableValues(items));
            return;
        }

        var shown = FindItems(items, search);

        panel.SetItems(items, GetMovableValues(items), shown, GetMovableValues(shown));
    }

    // What a list is searched for, or null while it is not.
    private string? SearchOf(Panel panel)
    {
        var text = ShowSearchBox ? panel.SearchText?.Trim() : null;

        return text.HasValue() ? text : null;
    }

    private List<TItem> FindItems(List<TItem> items, string search)
    {
        if (SearchFunction is null)
        {
            return items.FindAll(i => (GetText(i)?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                                      || (GetDescription(i)?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        // A list of its own, which the page may well sort in place.
        HashSet<TItem> found = new(SearchFunction([.. items], search) ?? [], ReferenceEqualityComparer.Instance);

        return items.FindAll(found.Contains);
    }

    // The values of the items the user can select and move: the ones that are not disabled.
    private List<TValue?> GetMovableValues(List<TItem> items)
    {
        List<TValue?> values = new(items.Count);

        foreach (var item in items)
        {
            if (GetIsDisabled(item) is false) values.Add(GetValue(item));
        }

        return values;
    }

    private void ToggleAll(Panel panel)
    {
        if (Locked) return;

        // Only what is shown: what a search hides keeps its mark, or stays without one.
        panel.Mark(panel.AllMarked ? panel.Marked.Except(panel.ShownMovable) : panel.Marked.Union(panel.ShownMovable));
    }

    private async Task HandleOnSearchAsync(Panel panel, string? text)
    {
        var before = SearchOf(panel);

        panel.SearchText = text;

        var search = SearchOf(panel);
        if (string.Equals(search, before, StringComparison.Ordinal)) return;

        Arrange();
        AnnounceSearch(panel);

        var found = panel.Shown.Count;

        await OnSearch.InvokeAsync(new BitTransferListSearchArgs { Side = panel.Side, Text = search ?? "" });

        // A page that searches by itself has given other items by now, unless the user has already searched for something else.
        if (panel.Shown.Count != found && string.Equals(SearchOf(panel), search, StringComparison.Ordinal)) AnnounceSearch(panel);
    }

    private async Task HandleOnTargetKeyDown(KeyboardEventArgs e)
    {
        if (e.CtrlKey || e.ShiftKey || e.MetaKey) return;

        var item = _target.ListBox?.ActiveItem;
        if (item is null) return;

        if (e.AltKey is false)
        {
            if (e.Key is "Delete") await MoveItemAsync(_target, item);
        }
        else if (e.Key is "ArrowUp" or "ArrowDown")
        {
            await ReorderAsync(GetValuesWith(_target, item), e.Key is "ArrowUp" ? BitTransferListOrder.Up : BitTransferListOrder.Down, item);
        }
    }

    // The values an action on an item is about: its own, and with it every marked one when it is marked itself.
    private IReadOnlyCollection<TValue?> GetValuesWith(Panel panel, TItem item)
    {
        var value = GetValue(item);

        return panel.Marked.Contains(value) ? panel.Marked : [value];
    }

    private Task MoveItemAsync(Panel from, TItem item) => MoveAsync(from, GetValuesWith(from, item));

    private async Task MoveAsync(Panel from, IReadOnlyCollection<TValue?> values)
    {
        // A value bound one way has nowhere to be written to, so nothing is promised by asking or saying anything.
        if (Locked || _asking || InvalidValueBinding()) return;

        var items = GetMovingItems(from, values);
        if (items.Count == 0) return;

        var to = from.Side is BitTransferListSide.Source ? _target : _source;

        if (OnBeforeMove.HasDelegate)
        {
            var before = new BitTransferListBeforeMoveArgs<TItem> { Items = items, To = to.Side };

            _asking = true;
            try
            {
                await OnBeforeMove.InvokeAsync(before);
            }
            finally
            {
                _asking = false;
            }

            if (before.Cancel || Locked || IsDisposed || InvalidValueBinding()) return;

            // The page may have changed the items or the value while it was being asked.
            items = GetMovingItems(from, values);
            if (items.Count == 0) return;
        }

        var moved = items.Select(GetValue).ToHashSet();
        List<TValue> next = to.Side is BitTransferListSide.Target
            ? [.. Value ?? [], .. items.Select(i => GetValue(i)!)]
            : [.. (Value ?? []).Where(v => moved.Contains(v) is false)];

        await SetValueAsync(next, () => GetMoveText(items, to));

        await OnMove.InvokeAsync(new BitTransferListMoveArgs<TItem> { Items = items, To = to.Side });
    }

    private async Task SetValueAsync(List<TValue> value, Func<string> getText)
    {
        _announced = true;
        _valueBeforeChange = Value;

        // What the page makes of the change may take it a while, so the lists show it, and it is said, before that is over.
        var commit = SetCurrentValueAsync(value.Count == 0 ? null : value);

        Arrange();
        Announce(getText());

        await commit;
    }

    // Moves the chosen items that have one of the values within their list. The active one is the item a key was pressed on.
    private async Task ReorderAsync(IReadOnlyCollection<TValue?> values, BitTransferListOrder order, TItem? active = null)
    {
        if (Reorderable is false || Locked || _asking || InvalidValueBinding()) return;

        var moving = values.ToHashSet();
        var shown = SearchOf(_target) is null ? null : _target.Shown.ToHashSet<TItem>(ReferenceEqualityComparer.Instance);

        // A disabled item stays at its place, so the others are ordered without it and put back around it.
        var movable = _target.Items.FindAll(i => GetIsDisabled(i) is false);
        var ordered = GetOrdered(movable, i => moving.Contains(GetValue(i)), i => shown?.Contains(i) ?? true, order);
        if (ordered.SequenceEqual(movable, ReferenceEqualityComparer.Instance)) return;

        var next = 0;
        var items = _target.Items.ConvertAll(i => GetIsDisabled(i) ? i : ordered[next++]);

        // A value none of the items has keeps its place too, and one that was there twice is there once.
        List<TValue> value = [];
        HashSet<TValue?> drawn = [.. items.Select(GetValue)];
        HashSet<TValue?> seen = [];

        foreach (var current in Value ?? [])
        {
            if (drawn.Contains(current) is false)
            {
                value.Add(current);
            }
            else if (seen.Add(current))
            {
                value.Add(GetValue(items[seen.Count - 1])!);
            }
        }

        var moved = items.FindAll(i => moving.Contains(GetValue(i)) && GetIsDisabled(i) is false);
        var place = GetPlace(items, moved[0]) + 1;

        await SetValueAsync(value, () =>
        {
            // The item the key was pressed on stays in view, and after a button the end of the moved ones that leads the way.
            // The focus alone does not see to it: Firefox leaves an item that is partly in view as it is.
            _scrollToAfterRender = GetShownPlace(active is not null ? [active]
                                                 : order is BitTransferListOrder.Top or BitTransferListOrder.Up ? moved
                                                 : Enumerable.Reverse(moved));

            return moved.Count == 1
                ? Words.Format(w => w.ItemReorderedFormat, GetName(moved[0]) ?? Words.ItemText, place, items.Count)
                : Words.Format(w => w.ItemsReorderedFormat, moved.Count, place, items.Count);
        });

        int GetShownPlace(IEnumerable<TItem> candidates) =>
            candidates.Select(c => GetPlace(_target.Shown, c)).FirstOrDefault(i => i >= 0, -1);

        // By the value, which is what tells the items apart: a custom class may call two of them equal, and a page may have
        // given new objects for the same items by the time the change is committed.
        int GetPlace(List<TItem> list, TItem item)
        {
            var value = GetValue(item);

            return list.FindIndex(i => EqualityComparer<TValue?>.Default.Equals(GetValue(i), value));
        }
    }

    // The items in the order asked for. The ones that move keep the order they have among themselves, and so do the others. A
    // step takes one past the nearest item in view, so it always shows, along with the hidden ones between the two; one with
    // no such item before it, or right behind another that moves, stays.
    private static List<TItem> GetOrdered(List<TItem> items, Func<TItem, bool> moves, Func<TItem, bool> shown, BitTransferListOrder order)
    {
        if (order is BitTransferListOrder.Top) return [.. items.Where(moves), .. items.Where(i => moves(i) is false)];
        if (order is BitTransferListOrder.Bottom) return [.. items.Where(i => moves(i) is false), .. items.Where(moves)];

        // A step down is a step up, seen from the other end.
        List<TItem> from = [.. items];
        if (order is BitTransferListOrder.Down) from.Reverse();

        List<TItem> ordered = new(from.Count);

        foreach (var item in from)
        {
            var place = ordered.Count;

            if (moves(item))
            {
                var passed = place - 1;
                while (passed >= 0 && moves(ordered[passed]) is false && shown(ordered[passed]) is false) passed--;

                if (passed >= 0 && moves(ordered[passed]) is false) place = passed;
            }

            ordered.Insert(place, item);
        }

        if (order is BitTransferListOrder.Down) ordered.Reverse();

        return ordered;
    }

    // Whether each of the ways to order the chosen items would change anything for the marked ones.
    private (bool Top, bool Up, bool Down, bool Bottom) GetOrderable()
    {
        if (Locked || _target.Marked.Count == 0) return default;

        var marked = _target.Marked.ToHashSet();
        var shown = SearchOf(_target) is null ? null : _target.Shown.ToHashSet<TItem>(ReferenceEqualityComparer.Instance);

        // The first and the last place of a marked item, of one that is not, and of one that is not and is in view.
        var (firstMarked, lastMarked) = (int.MaxValue, -1);
        var (firstOther, lastOther) = (int.MaxValue, -1);
        var (firstShown, lastShown) = (int.MaxValue, -1);

        for (var i = 0; i < _target.Items.Count; i++)
        {
            var item = _target.Items[i];
            if (GetIsDisabled(item)) continue;

            if (marked.Contains(GetValue(item)))
            {
                firstMarked = Math.Min(firstMarked, i);
                lastMarked = i;
                continue;
            }

            firstOther = Math.Min(firstOther, i);
            lastOther = i;

            if (shown?.Contains(item) is false) continue;

            firstShown = Math.Min(firstShown, i);
            lastShown = i;
        }

        return (lastMarked > firstOther, lastMarked > firstShown, firstMarked < lastShown, firstMarked < lastOther);
    }

    // The items of the list that have one of the values and can move, in the order of the list.
    private List<TItem> GetMovingItems(Panel from, IReadOnlyCollection<TValue?> values)
    {
        var moving = values.ToHashSet();

        return [.. from.Items.Where(i => moving.Contains(GetValue(i)) && GetIsDisabled(i) is false)];
    }

    private string GetMoveText(List<TItem> items, Panel to)
    {
        var title = TitleOf(to);
        var chosen = _target.Items.Count;

        return items.Count == 1
            ? Words.Format(w => w.ItemMovedFormat, GetName(items[0]) ?? Words.ItemText, title, chosen)
            : Words.Format(w => w.ItemsMovedFormat, items.Count, title, chosen);
    }

    // Says what a search found. A cleared one says nothing, and takes back what the last one said.
    private void AnnounceSearch(Panel panel)
    {
        // Not a change of the value, which the page could turn down.
        _announced = false;

        if (SearchOf(panel) is null)
        {
            _announcement = null;
            return;
        }

        Announce(panel.Items.Count == 0 ? EmptyText ?? BitStrings.Current.NoItemsFound
                 : panel.Shown.Count == 0 ? NoResultsText ?? BitStrings.Current.NoResultsFound
                 : panel.Shown.Count == 1 ? Words.SearchResultText
                 : Words.Format(w => w.SearchResultsFormat, panel.Shown.Count));
    }

    private void Announce(string text)
    {
        // The same words said twice are two changes only when the text differs, by a space nobody hears.
        _announceTick = _announceTick is false;
        _announcement = text + (_announceTick ? "\u00A0" : "");
    }



    // The item readers, as BitListBox reads the same items: a BitListBoxItem, or a custom class through NameSelectors.

    private T? Read<T>(TItem item, Func<BitListBoxItem<TValue>, T?> fromItem, BitNameSelectorPair<TItem, T>? selector)
    {
        if (item is BitListBoxItem<TValue> listBoxItem) return fromItem(listBoxItem);

        if (selector is null) return default;

        return selector.Selector is not null ? selector.Selector(item) : selector.GetValue(item);
    }

    private string? GetDescription(TItem item) => Read(item, i => i.Description, NameSelectors?.Description);

    private bool GetIsDisabled(TItem item) => Read(item, i => i.IsDisabled, NameSelectors?.IsDisabled);

    private string? GetName(TItem item)
    {
        var label = Read(item, i => i.AriaLabel, NameSelectors?.AriaLabel);
        if (label.HasValue()) return label;

        var text = GetText(item);

        return text.HasValue() ? text : null;
    }

    private string? GetText(TItem item) => Read(item, i => i.Text, NameSelectors?.Text);

    private TValue? GetValue(TItem item) => Read(item, i => i.Value, NameSelectors?.Value);



    /// <summary>
    /// One of the two lists: its items, the ones of them a search leaves in view, and the ones marked in it, which are what
    /// the next move takes, in view or not.
    /// </summary>
    private sealed class Panel(BitTransferListSide side)
    {
        public BitTransferListSide Side { get; } = side;

        public BitListBox<TItem, TValue>? ListBox { get; set; }

        // The element around the list box, which hears the keys the list box leaves alone.
        public ElementReference ListRef { get; set; }

        public BitSearchBox? SearchBox { get; set; }

        // The input whose Enter is kept from submitting a form.
        public string? SearchInputId { get; set; }

        public string? SearchText { get; set; }

        public List<TItem> Items { get; private set; } = [];

        // The same list as the items while nothing is searched for.
        public List<TItem> Shown { get; private set; } = [];

        // The values that can be marked, in the order of the items, each once.
        public List<TValue?> Movable { get; private set; } = [];

        public List<TValue?> ShownMovable { get; private set; } = [];

        public List<TValue?> Marked { get; private set; } = [];

        // How many of the marked ones are in view.
        public int ShownMarks { get; private set; }

        // Whether everything in view is marked, which is all the check box of the list speaks of.
        public bool AllMarked => ShownMovable.Count > 0 && ShownMarks == ShownMovable.Count;

        public void Mark(IEnumerable<TValue?>? values)
        {
            Marked = [.. values ?? []];

            CountShownMarks();
        }

        public void SetItems(List<TItem> items, List<TValue?> movable, List<TItem>? shown = null, List<TValue?>? shownMovable = null)
        {
            // The list box reads its items again whenever it is given another list, so the same ones stay the same list.
            if (Items.SequenceEqual(items, ReferenceEqualityComparer.Instance) is false) Items = items;

            if (shown is null)
            {
                Shown = Items;
            }
            else if (Shown.SequenceEqual(shown, ReferenceEqualityComparer.Instance) is false)
            {
                Shown = shown;
            }

            Movable = movable;
            ShownMovable = shownMovable ?? movable;

            if (Marked.Count > 0)
            {
                // An item that left the list, or that can no longer be moved, takes its mark along.
                var values = movable.ToHashSet();
                if (Marked.TrueForAll(values.Contains) is false) Marked = Marked.FindAll(values.Contains);
            }

            CountShownMarks();
        }

        private void CountShownMarks()
        {
            if (Marked.Count == 0 || ReferenceEquals(ShownMovable, Movable))
            {
                ShownMarks = Marked.Count;
                return;
            }

            var values = ShownMovable.ToHashSet();
            ShownMarks = Marked.Count(values.Contains);
        }
    }
}
