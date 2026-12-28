using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// BitTransferList is a form input for choosing some items out of many, drawn as two lists side by side: what can still be
/// chosen, and what has been. The user selects items in one list and moves them to the other with the buttons between them,
/// the keyboard or a double click.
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
    private readonly Panel _source = new(BitTransferListSide.Source);
    private readonly Panel _target = new(BitTransferListSide.Target);

    // Whether the app is being asked about a move, which the next one waits for: it may well open a dialog to answer.
    private bool _asking;

    private string? _announcement;
    private bool _announceTick;

    // The value before the last move that was announced, which a page that does not take the move hands back.
    private bool _announced;
    private ICollection<TValue>? _valueBeforeMove;

    private bool _reportedUnknownValue;
    private bool _reportedSharedValue;

    private string _LabelId => field ??= $"BitTransferList-{UniqueId}-label";
    private string _ErrorId => field ??= $"BitTransferList-{UniqueId}-error";
    private string _SourceCountId => field ??= $"BitTransferList-{UniqueId}-source-count";
    private string _TargetCountId => field ??= $"BitTransferList-{UniqueId}-target-count";

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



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
    /// Leaves out the check box in the header of each list that selects all of its items. Ctrl+A (Command+A) in a list still
    /// does.
    /// </summary>
    [Parameter] public bool NoSelectAll { get; set; }

    /// <summary>
    /// The callback for when items are about to move, by any of the ways the user has. Setting
    /// <see cref="BitTransferListBeforeMoveArgs{TItem}.Cancel"/> leaves them where they are. No other move starts until it
    /// has answered. The answer applies to the items and the value as they are by then, so a handler that waits, for a dialog
    /// say, checks them again before it returns.
    /// </summary>
    [Parameter] public EventCallback<BitTransferListBeforeMoveArgs<TItem>> OnBeforeMove { get; set; }

    /// <summary>
    /// The callback for when items moved, once the value holds the change.
    /// </summary>
    [Parameter] public EventCallback<BitTransferListMoveArgs<TItem>> OnMove { get; set; }

    /// <summary>
    /// Shows the buttons that move every item of a list at once. Default: true.
    /// </summary>
    [Parameter] public bool ShowMoveAll { get; set; } = true;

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
        base.OnParametersSet();

        // A page that answers at once is rendered only after the move was said: what it did not take is not said.
        if (_announced && ReferenceEquals(Value, _valueBeforeMove))
        {
            _announced = false;
            _announcement = null;
        }

        // On every pass, since a page may change its collections, or an item in one, in place.
        Arrange();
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

        if (panel.Marked.Count > 0 && ReadOnly is false) return Words.Format(w => w.SelectedFormat, panel.Marked.Count, count);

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

        _source.SetItems(source, GetMovableValues(source));
        _target.SetItems(target, GetMovableValues(target));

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

        panel.Mark(panel.AllMarked ? [] : panel.Movable);
    }

    private async Task HandleOnTargetKeyDown(KeyboardEventArgs e)
    {
        if (e.Key is not "Delete" || e.CtrlKey || e.ShiftKey || e.AltKey || e.MetaKey) return;

        await MoveItemAsync(_target, _target.ListBox?.ActiveItem);
    }

    // Moves the item acted on, and with it every marked one when it is marked itself.
    private async Task MoveItemAsync(Panel from, TItem? item)
    {
        if (item is null) return;

        var value = GetValue(item);

        await MoveAsync(from, from.Marked.Contains(value) ? from.Marked : [value]);
    }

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
        ICollection<TValue>? next = to.Side is BitTransferListSide.Target
            ? [.. Value ?? [], .. items.Select(i => GetValue(i)!)]
            : [.. (Value ?? []).Where(v => moved.Contains(v) is false)];

        _announced = true;
        _valueBeforeMove = Value;

        // What the page makes of the change may take it a while, so the lists show it, and it is said, before that is over.
        var commit = SetCurrentValueAsync(next.Count == 0 ? null : next);

        Arrange();
        Announce(items, to);

        await commit;

        await OnMove.InvokeAsync(new BitTransferListMoveArgs<TItem> { Items = items, To = to.Side });
    }

    // The items of the list that have one of the values and can move, in the order of the list.
    private List<TItem> GetMovingItems(Panel from, IReadOnlyCollection<TValue?> values)
    {
        var moving = values.ToHashSet();

        return [.. from.Items.Where(i => moving.Contains(GetValue(i)) && GetIsDisabled(i) is false)];
    }

    private void Announce(List<TItem> items, Panel to)
    {
        var title = TitleOf(to);
        var chosen = _target.Items.Count;

        var text = items.Count == 1
            ? Words.Format(w => w.ItemMovedFormat, GetName(items[0]) ?? Words.ItemText, title, chosen)
            : Words.Format(w => w.ItemsMovedFormat, items.Count, title, chosen);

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

    private bool GetIsDisabled(TItem item) => Read(item, i => i.IsDisabled, NameSelectors?.IsDisabled);

    private string? GetName(TItem item)
    {
        var label = Read(item, i => i.AriaLabel, NameSelectors?.AriaLabel);
        if (label.HasValue()) return label;

        var text = Read(item, i => i.Text, NameSelectors?.Text);

        return text.HasValue() ? text : null;
    }

    private TValue? GetValue(TItem item) => Read(item, i => i.Value, NameSelectors?.Value);



    /// <summary>
    /// One of the two lists: its items, and the ones marked in it, which are what the next move takes.
    /// </summary>
    private sealed class Panel(BitTransferListSide side)
    {
        public BitTransferListSide Side { get; } = side;

        public BitListBox<TItem, TValue>? ListBox { get; set; }

        public List<TItem> Items { get; private set; } = [];

        // The values that can be marked, in the order of the items, each once.
        public List<TValue?> Movable { get; private set; } = [];

        public List<TValue?> Marked { get; private set; } = [];

        public bool AllMarked => Movable.Count > 0 && Marked.Count == Movable.Count;

        public void Mark(IEnumerable<TValue?>? values) => Marked = [.. values ?? []];

        public void SetItems(List<TItem> items, List<TValue?> movable)
        {
            // The list box reads its items again whenever it is given another list, so the same ones stay the same list.
            if (Items.SequenceEqual(items, ReferenceEqualityComparer.Instance) is false) Items = items;

            Movable = movable;

            if (Marked.Count == 0) return;

            // An item that left the list, or that can no longer be moved, takes its mark along.
            var values = movable.ToHashSet();
            if (Marked.TrueForAll(values.Contains) is false) Marked = Marked.FindAll(values.Contains);
        }
    }
}
