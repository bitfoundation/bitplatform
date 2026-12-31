using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// ChoiceGroup let people select a single option from two or more choices.
/// </summary>
public partial class BitChoiceGroup<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem, TValue> : BitInputBase<TValue> where TItem : class, new()
{
    // Why the options of this TItem never reach the ChoiceGroup (see BitItemValueType), worked out once per closed type.
    private static readonly string? _optionValueTypeMismatch = BitItemValueType.GetOptionMismatch(nameof(BitChoiceGroup<TItem, TValue>), typeof(TItem), typeof(TValue), typeof(BitChoiceGroupOption<>));

    // The units of a CSS length, which is all a MinItemWidth written as a number and a unit is checked against: a value
    // the browser cannot read would throw the whole track list of the grid away, Columns' tracks included.
    private static readonly HashSet<string> _cssLengthUnits = new(StringComparer.OrdinalIgnoreCase)
    {
        "px", "cm", "mm", "q", "in", "pc", "pt",
        "em", "rem", "ex", "rex", "ch", "rch", "cap", "rcap", "ic", "ric", "lh", "rlh",
        "vw", "vh", "vi", "vb", "vmin", "vmax",
        "svw", "svh", "svi", "svb", "svmin", "svmax",
        "lvw", "lvh", "lvi", "lvb", "lvmin", "lvmax",
        "dvw", "dvh", "dvi", "dvb", "dvmin", "dvmax",
        "cqw", "cqh", "cqi", "cqb", "cqmin", "cqmax",
        "%"
    };

    private List<TItem> _items = [];
    private string _Name => field ??= $"BitChoiceGroup-{UniqueId}-input-name";
    private bool _autoFocusDone;
    private bool _hasLiveRegion;
    private string _LabelId => field ??= $"BitChoiceGroup-{UniqueId}-label";
    private string _ErrorId => field ??= $"BitChoiceGroup-{UniqueId}-error";
    private string _ErrorLabelId => field ??= $"BitChoiceGroup-{UniqueId}-error-label";
    private bool _optionsOrderDirty;
    // What the items draw of the group itself, as of the last render that changed it, and the version each change takes
    // (see _BitChoiceGroupItem.ShouldRender).
    private ItemsRenderInputs _itemsRenderInputs;
    private BitSparseValue<(BitChoiceGroupItemParts Classes, BitChoiceGroupItemParts Styles)> _itemsRenderParts;
    private int _itemsRenderVersion = 1; // 0 is the version of an item not drawn yet.
    private bool _defaultValueApplied;
    private TItem? _inputTargetItem;
    private bool _inputTargetDirty = true;
    private TValue? _appliedDefaultValue;
    private string _DescriptionId => field ??= $"BitChoiceGroup-{UniqueId}-description";
    private string _OptionsContainerId => field ??= $"BitChoiceGroup-{UniqueId}-options-container";



    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the choice group component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple choice group components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitChoiceGroupParams.ParamName)]
    public BitChoiceGroupParams? CascadingParameters { get; set; }



    /// <summary>
    /// Id of an element to use as the aria label for the ChoiceGroup.
    /// </summary>
    [Parameter] public string? AriaLabelledBy { get; set; }

    /// <summary>
    /// Determines if the ChoiceGroup is auto focused on first render, focusing its checked item, or its first
    /// enabled item when nothing is checked. Nothing is focused when the ChoiceGroup is read-only or the
    /// target item is disabled.
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Keeps the assigned Index of each option in sync with the markup order of the options, even when
    /// an option is added, removed, or reordered conditionally after the first render (an option that
    /// appears later registers itself at the end of the list regardless of its markup position). This is
    /// achieved by reading the DOM order of the options after each render, so it adds a JS interop call
    /// per render and is opt-in. It only affects the options API (ChildContent/Options); the items API
    /// already follows the order of the Items collection.
    /// </summary>
    [Parameter] public bool AutoReorderOptions { get; set; }

    /// <summary>
    /// The content of the ChoiceGroup, a list of BitChoiceGroupOption components.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitChoiceGroup.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitChoiceGroupClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the BitChoiceGroup.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-ChoiceGroup-*</c> color variables (the accent, hover, focus and disabled
    /// colors, the checked card's border and tint, the tile background); left unset, the group is primary unless those
    /// variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// Lays the items of the ChoiceGroup out in a grid of this many equal columns, filled row by row in the order of
    /// the items, instead of the single column (or the wrapping row of <see cref="Horizontal"/>) they flow in otherwise.
    /// </summary>
    /// <remarks>
    /// Values below 1 are treated as 1. The columns share the width of the group equally: a group that hugs its
    /// content is as wide as that many of its widest item, and with <see cref="FullWidth"/> the columns share the
    /// width of its container.
    /// <br />
    /// <see cref="MinItemWidth"/> wins over this parameter when both are set, as it does on <see cref="BitGrid"/>.
    /// <br />
    /// The grid replaces the column or the row <see cref="Horizontal"/> lays the items out in; Horizontal still decides
    /// the default gap, and <see cref="Gap"/> spaces the rows and the columns alike. The items keep the order they are
    /// given in, and so does the arrow key navigation between them: every arrow key moves to the next or the previous
    /// item in that order, not along the rows and columns. A grid is neither a row nor a column, so the group renders
    /// no <c>aria-orientation</c> while it lays its items out in one.
    /// </remarks>
    [Parameter, ResetClassBuilder, ResetStyleBuilder]
    public int? Columns { get; set; }

    /// <summary>
    /// The comparer that decides which item carries the current value, and which item the DefaultValue
    /// seeds the selection with. It defaults to <see cref="EqualityComparer{TValue}.Default"/>, which is
    /// all a value type, a string or an enum needs; supply one when TValue is a class whose instances are
    /// equal by their content rather than by reference, so that a value coming back from a service selects
    /// the matching item instead of no item at all.
    /// </summary>
    [Parameter] public IEqualityComparer<TValue>? Comparer { get; set; }

    /// <summary>
    /// The description (helper text) of the ChoiceGroup, rendered under its label. The group references it
    /// through its aria-describedby, so screen readers announce it along with the name of the group.
    /// </summary>
    [Parameter] public string? Description { get; set; }

    /// <summary>
    /// Custom RenderFragment for the description (helper text) of the ChoiceGroup.
    /// Takes precedence over <see cref="Description"/> when both are set.
    /// </summary>
    [Parameter] public RenderFragment? DescriptionTemplate { get; set; }

    /// <summary>
    /// A line under the items of the ChoiceGroup saying why its choice was rejected, which marks the group invalid
    /// in the same way <see cref="Invalid"/> does and is announced the moment it shows up rather than only on the
    /// next focus.
    /// </summary>
    /// <remarks>
    /// It is meant for a rejection the app itself knows about - a server that refused the choice, a rule spanning
    /// two fields. A ChoiceGroup inside an <c>EditForm</c> already gets its messages from the cascading EditContext,
    /// which <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is
    /// set - or the <c>ValidationMessage</c> component shows wherever the page puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the ChoiceGroup the moment the
    /// rejection shows up - in place of the default "Invalid input" for a template, and only when it is set for
    /// the forced state, whose reason is usually explained (and announced) elsewhere - and the group references
    /// it through its aria-describedby attribute, so the same reason is read out whenever the group is entered.
    /// A plain <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a template
    /// switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// Custom content of the error message, replacing the plain <see cref="ErrorMessage"/> text and marking the
    /// group invalid in the same way.
    /// </summary>
    /// <remarks>
    /// It replaces the message for a screen reader as well: a template is free to render anything at all, so the
    /// live region announces <see cref="ErrorMessageAriaLabel"/> for it, or a bare "Invalid input" when that is not
    /// set - never the plain <see cref="ErrorMessage"/> it hides.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Expands the ChoiceGroup to the full width of its container instead of hugging its widest item.
    /// In the horizontal layout the items also share that width equally.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The gap between the items of the ChoiceGroup.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-ChoiceGroup-gap</c> and over the gap of the <see cref="Size"/>.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public string? Gap { get; set; }

    /// <summary>
    /// Renders the items in the ChoiceGroup horizontally.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Horizontal { get; set; }

    /// <summary>
    /// Renders the icons and images in a single line with the items in the ChoiceGroup.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Inline { get; set; }

    /// <summary>
    /// Marks the choice of the ChoiceGroup as invalid, giving a choice rejected by something other than the
    /// cascading EditContext - a server, a rule of the app, a validator of its own - the same look and the same
    /// <c>aria-invalid</c> attribute, on the group and on each of its radios, that a failing data annotation gives it.
    /// </summary>
    /// <remarks>
    /// A ChoiceGroup failing its own validation stays invalid regardless of this parameter. Pair it with
    /// <see cref="ErrorMessage"/> to say what is wrong; a message on its own already implies this state.
    /// On its own it says nothing more to a screen reader unless <see cref="ErrorMessageAriaLabel"/> gives it a
    /// reason to announce.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// Used to customize the label for the Item Label content.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemLabelTemplate { get; set; }

    /// <summary>
    /// Used to add a prefix to each item.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemPrefixTemplate { get; set; }

    /// <summary>
    /// Sets the data source that populates the items of the list.
    /// The values of built-in items of another T than TValue are read as TValue when they are one or convert to one, like
    /// those of BitChoiceGroupItem&lt;Guid&gt; items in a ChoiceGroup of Guid?, unless NameSelectors say how the items are read.
    /// </summary>
    [Parameter] public IEnumerable<TItem> Items { get; set; } = [];

    /// <summary>
    /// Used to add a suffix to each item, rendered after the content of the item.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemSuffixTemplate { get; set; }

    /// <summary>
    /// Used to customize the label for the Item content.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// The label for the ChoiceGroup.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// The position of the content of each item relative to its radio circle. The default is
    /// <see cref="BitPlacement.End"/>, which renders the circle first and the content after it.
    /// Items rendered as image or icon tiles lay their own content out and ignore this parameter.
    /// </summary>
    /// <remarks>
    /// Replaces the removed Reversed parameter, which only offered the two horizontal positions.
    /// Migrate an existing <c>Reversed="true"</c> (in either layout) to
    /// <c>LabelPlacement="BitPlacement.Start"</c>; <c>Reversed="false"</c> was the default and needs
    /// no replacement. A binding of the form <c>Reversed="@flag"</c> becomes
    /// <c>LabelPlacement="@(flag ? BitPlacement.Start : BitPlacement.End)"</c>.
    /// <br />
    /// Only Top, Bottom, Start and End are meaningful here; the physical pair and the two combined values
    /// leave the layout as it is with this unset.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? LabelPlacement { get; set; }

    /// <summary>
    /// Custom RenderFragment for the label of the ChoiceGroup.
    /// </summary>
    [Parameter] public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// Lays the items of the ChoiceGroup out in a grid of equal columns no narrower than this width, fitting as many
    /// columns on a row as the width of the group allows and wrapping the rest of the items onto the next rows.
    /// </summary>
    /// <remarks>
    /// Takes any CSS length (for example <c>240px</c>, <c>15rem</c> or <c>30%</c>). A bare number is read as pixels.
    /// A width larger than the group is capped at the width of the group, so a narrow container gets a single column
    /// rather than a row that overflows it.
    /// <br />
    /// The number of columns is worked out from the width of the group, so the group takes the full width of its
    /// container while this is set, as <see cref="FullWidth"/> makes it. Every column keeps the same width, a last row
    /// that is not full included (the CSS <c>repeat(auto-fill, minmax(MinItemWidth, 1fr))</c> layout), which keeps the
    /// options of one choice the same size.
    /// <br />
    /// It wins over <see cref="Columns"/> when both are set, as it does on <see cref="BitGrid"/>, and replaces the
    /// layout of <see cref="Horizontal"/> the way Columns does.
    /// <br />
    /// A value that is not a positive length - a zero or negative width, or one the browser could not read, such as
    /// <c>14 rem</c> or an unknown unit - is ignored, as if it were not set, so <see cref="Columns"/> still lays the
    /// items out when it is set. A CSS function (<c>calc()</c>, <c>clamp()</c>, <c>var()</c>, ...) is passed through
    /// as written.
    /// </remarks>
    [Parameter, ResetClassBuilder, ResetStyleBuilder]
    public string? MinItemWidth { get; set; }

    /// <summary>
    /// Names and selectors of the custom input type properties.
    /// </summary>
    [Parameter] public BitChoiceGroupNameSelectors<TItem, TValue>? NameSelectors { get; set; }

    /// <summary>
    /// Removes the circle from the start of each item.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoCircle { get; set; }

    /// <summary>
    /// Callback for when an item of the ChoiceGroup loses focus.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnBlur { get; set; }

    /// <summary>
    /// Callback for when the option clicked.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnClick { get; set; }

    /// <summary>
    /// Callback for when an item of the ChoiceGroup receives focus.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnFocus { get; set; }

    /// <summary>
    /// Alias of ChildContent.
    /// </summary>
    [Parameter] public RenderFragment? Options { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - under the items, where <see cref="ErrorMessage"/> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside the group. The group references them
    /// through its aria-describedby attribute, so they are read out whenever the group is entered.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through the live region of the group: a submit
    /// validates every field of the form at once, and a message from each of them read out in a row would bury the
    /// form under its own errors - the group that takes the focus says what is wrong with it. A ChoiceGroup that
    /// validates nothing (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the BitChoiceGroup.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-ChoiceGroup-*</c> size variables (gap, font sizes, circle, dot and icon
    /// sizes, card padding); left unset, the group is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Stretches the label of each item over the full width of its row and spreads its content, which puts
    /// the circle at the far edge of the row instead of right beside the item text. Combined with
    /// <see cref="FullWidth"/> and <see cref="BitPlacement.Start"/> it produces the text-at-the-start,
    /// circle-at-the-end list found in settings pages. The card variants stretch their item labels already,
    /// so this only adds the spreading to them; items rendered as image or icon tiles lay their own content
    /// out and are not affected.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool StretchItemLabel { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitChoiceGroup.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitChoiceGroupClassStyles? Styles { get; set; }

    /// <summary>
    /// The visual style of the items of the ChoiceGroup. The default is <see cref="BitVariant.Text"/>, which
    /// draws no surface at all and renders each item as a bare radio row.
    /// <see cref="BitVariant.Outline"/> and <see cref="BitVariant.Fill"/> turn every item into a selectable
    /// card - a bordered one and a filled one - that carries the whole item, including its icon or image, its
    /// text and its description, and is clickable across its full area.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }



    internal void RegisterOption(BitChoiceGroupOption<TValue> option)
    {
        _items.Add((option as TItem)!);
        _optionsOrderDirty = true;

        SetIndexItems();

        InitDefaultValue();

        UpdateIsSelected();

        StateHasChanged();
    }

    internal void UnregisterOption(BitChoiceGroupOption<TValue> option)
    {
        if (IsDisposing) return;

        _items.Remove((option as TItem)!);
        _optionsOrderDirty = true;

        SetIndexItems();

        InvalidateInputTarget();

        // The indexes of the options after the removed one have moved, and they feed the generated input ids and
        // whatever an item template renders off them, so each option is pushed a re-render; the parent's own
        // StateHasChanged does not reach an option whose parameters have not changed.
        RefreshOptions();

        StateHasChanged();
    }

    // Reorders the registered options based on the DOM order of their rendered markers, since an option
    // that gets conditionally rendered (or reordered) after the first render registers itself at the end
    // of the items list, no matter where in the markup it is located. Opt-in via AutoReorderOptions.
    internal void ReorderOptions(string[] orderedOptionIds)
    {
        if (orderedOptionIds.Length == 0) return;

        List<TItem> ordered = new(_items.Count);

        foreach (var optionId in orderedOptionIds)
        {
            var item = _items.FirstOrDefault(i => (i as BitChoiceGroupOption<TValue>)?._OptionId == optionId);
            if (item is null || ordered.Contains(item)) continue;

            ordered.Add(item);
        }

        if (ordered.Count == 0) return;

        ordered.AddRange(_items.Except(ordered));

        if (ordered.SequenceEqual(_items)) return;

        _items = ordered;

        SetIndexItems();

        InvalidateInputTarget();

        // The new indexes feed the generated input ids, which the options pass down as a parameter, so
        // each one has to be pushed a re-render; the parent's own StateHasChanged does not reach an option
        // whose parameters have not changed.
        RefreshOptions();

        StateHasChanged();
    }

    // Emits the marker attribute the DOM read-back uses to recover the markup order of the options.
    // Only rendered when AutoReorderOptions is enabled (to avoid the extra attribute otherwise) and only
    // for options (the items API keeps the Items collection order and needs no marker).
    internal Dictionary<string, object>? GetItemMarkerAttributes(TItem item)
    {
        if (AutoReorderOptions is false) return null;
        if (item is not BitChoiceGroupOption<TValue> option) return null;

        return new() { [BitChoiceGroupOption<TValue>._OPTION_ID_ATTRIBUTE] = option._OptionId };
    }



    protected override void OnInitialized()
    {
        // Options that never reach the group leave it with none, which it renders the way a radio group with no radios
        // is rendered: empty, rather than throw (a component never throws). The developer is told which options to use.
        if (_optionValueTypeMismatch is not null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(), _optionValueTypeMismatch);
        }

        base.OnInitialized();
    }

    protected override async Task OnInitializedAsync()
    {
        InitDefaultValue();

        await base.OnInitializedAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (AutoReorderOptions is false) return;
        if (ChildContent is null && Options is null) return;
        if (_optionsOrderDirty is false) return;

        _optionsOrderDirty = false;

        try
        {
            var orderedOptionIds = await _js.BitUtilsGetChildrenAttributes(_OptionsContainerId, BitChoiceGroupOption<TValue>._OPTION_ID_ATTRIBUTE);
            if (IsDisposed) return;
            if (orderedOptionIds is not null)
            {
                ReorderOptions(orderedOptionIds);
            }
        }
        catch (JSDisconnectedException) { } // the circuit is gone (e.g. the user navigated away), nothing to reorder
        catch (JSException) { } // a JS-side failure while reading the marker order is not fatal, keep the current order
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The live region is only rendered for a group that is wired to say something through it - one whose
        // ErrorMessage, ErrorMessageTemplate or ErrorMessageAriaLabel is written at all, even as a null for now -
        // so a form full of plain choice groups does not carry an empty live region per group. A label a BitParams
        // hands down is not written by the markup, yet it is said out of the region the moment Invalid turns on, so
        // holding one wires the group too. Once there it stays, since it has to be on the page before the text that
        // is meant to be announced out of it.
        // A text a BitParams hands down before there is a region is held back until the region is on the page.
        _hasLiveRegion = _hasLiveRegion
                         || HasNotBeenSet(nameof(ErrorMessage)) is false
                         || HasNotBeenSet(nameof(ErrorMessageTemplate)) is false
                         || HasNotBeenSet(nameof(ErrorMessageAriaLabel)) is false
                         || HoldLiveText(LiveText)
                         || ErrorMessageAriaLabel.HasValue();

        base.OnParametersSet();

        // Opt-in: a pure reorder of existing options registers/unregisters nothing, so flag the DOM
        // read-back to run after this render to detect it. The read-back only mutates when the order
        // actually changed, so a stable order just costs one DOM read.
        if (AutoReorderOptions && (ChildContent is not null || Options is not null))
        {
            _optionsOrderDirty = true;
        }

        UpdateItemsRenderVersion();

        // Options render their items themselves and Blazor skips re-rendering them when only the
        // choice group's own parameters (Value, Styles, NoCircle, ...) change, so push a re-render to each one.
        RefreshOptions();

        // A new DefaultValue has to be applied again, the previous one has already had its chance.
        if (AreValuesEqual(DefaultValue, _appliedDefaultValue) is false)
        {
            _appliedDefaultValue = DefaultValue;
            _defaultValueApplied = false;
        }

        if (ChildContent is null && Options is null)
        {
            // The comparison is against the items the component currently holds (not against the previously
            // assigned collection), so an in-place mutation of the same collection instance is detected too,
            // and clearing the collection actually clears the rendered items.
            var items = Items ?? [];

            if (_items.SequenceEqual(items) is false)
            {
                _items = [.. items];

                SetIndexItems();
            }
        }

        InitDefaultValue();

        // Value can change without the items changing (one-way binding, a programmatic assignment, ...),
        // so the IsSelected of every item is refreshed on each parameters set, not only when the items change.
        UpdateIsSelected();
    }

    protected override string RootElementClass => "bit-chg";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-chg-fil",
            BitVariant.Outline => "bit-chg-otl",
            BitVariant.Text => "bit-chg-txt",
            _ => "bit-chg-txt"
        });

        parts.Add(Inline, "bit-chg-inl");

        parts.Add(NoCircle ? "bit-chg-ncr" : "bit-chg-wcr");

        parts.Add(IsRequired, "bit-chg-req");

        parts.Add(Horizontal, "bit-chg-hor");

        // The grid class is what turns the grid on, so it is only handed out alongside a column count or a width to
        // read; the second class picks the fluid tracks of MinItemWidth over the counted ones of Columns.
        parts.Add(IsGrid, "bit-chg-grd");

        parts.Add(GetMinItemWidth(MinItemWidth) is not null, "bit-chg-mnw");

        parts.Add(LabelPlacement switch
        {
            BitPlacement.Top => "bit-chg-ltp",
            BitPlacement.Bottom => "bit-chg-lbm",
            BitPlacement.Start => "bit-chg-lst",
            BitPlacement.End => "bit-chg-led",
            _ => "bit-chg-led"
        });

        parts.Add(FullWidth, "bit-chg-flw");

        parts.Add(StretchItemLabel, "bit-chg-sil");

        parts.Add(ReadOnly, "bit-chg-rdo");

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-ChoiceGroup-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-chg"));

        parts.Add(BitCssClasses.Size(Size, "bit-chg"));
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (Gap.HasValue())
        {
            parts.Add($"--bit-chg-gap:{Gap}");
        }

        if (Columns.HasValue)
        {
            parts.Add(FormattableString.Invariant($"--bit-chg-cols:{Math.Max(1, Columns.Value)}"));
        }

        if (GetMinItemWidth(MinItemWidth) is { } minItemWidth)
        {
            parts.Add($"--bit-chg-mnw:{minItemWidth}");
        }
    }

    // The component never reads its value off a string, so a string handed to it is turned down as one that does not
    // parse - with the message saying what to bind to - rather than with an exception: a component never throws.
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TValue result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = default;
        validationErrorMessage = $"This component does not parse string inputs. Bind to the '{nameof(CurrentValue)}' property, not '{nameof(CurrentValueAsString)}'.";
        return false;
    }



    // Applies the DefaultValue of the uncontrolled mode at most once per assigned DefaultValue, so a later
    // change of the items (or an option registering itself afterwards) cannot revert the user's own choice.
    private void InitDefaultValue()
    {
        if (ValueHasBeenSet || _defaultValueApplied || DefaultValue is null) return;

        var item = _items.FirstOrDefault(item => AreValuesEqual(GetValue(item), DefaultValue));
        if (item is null) return;

        _defaultValueApplied = true;

        Value = DefaultValue;
    }

    private void SetIndexItems()
    {
        for (var i = 0; i < _items.Count; i++)
        {
            SetIndex(_items[i], i);
        }
    }

    // Columns, or a MinItemWidth that can be read, lay the items out in a grid; a MinItemWidth that cannot is no grid.
    internal bool IsGrid => Columns.HasValue || GetMinItemWidth(MinItemWidth) is not null;

    // The MinItemWidth written into the grid tracks, or null when there is none to write. A value the browser cannot
    // read inside the minmax() of the tracks would throw the whole track list away - Columns' tracks with it, leaving
    // a single column of items sized to their content - so only a positive length gets through: a bare number is read
    // as pixels (what it was meant as, and what BitGrid reads its MinItemWidth as too), a number with a unit is checked
    // against the units of a CSS length, and a sign is read as BitGrid reads it. A zero or negative width is none: its
    // auto-fill would make the columns a pixel wide. The number is written out again rather than echoed, which turns
    // the forms CSS does not accept (a leading plus, a trailing decimal point) into the one it does. A CSS function is
    // left to the browser, as there is nothing to read here.
    private static string? GetMinItemWidth(string? value)
    {
        if (value.HasValue() is false) return null;

        var length = value!.Trim();

        if (length.IndexOf('(') > 0 && length.EndsWith(')')) return length;

        var unitStart = length.Length;
        while (unitStart > 0 && length[unitStart - 1] is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '%')
        {
            unitStart--;
        }

        var unit = length[unitStart..];
        if (unit.Length > 0 && _cssLengthUnits.Contains(unit) is false) return null;

        if (double.TryParse(length[..unitStart], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) is false) return null;

        if (number <= 0 || double.IsFinite(number) is false) return null;

        return FormattableString.Invariant($"{number}{(unit.Length > 0 ? unit : "px")}");
    }

    // The internal label element is only rendered (and therefore only worth referencing) when there is a
    // label to show. Referencing it unconditionally would point the radiogroup at an empty element, and
    // since aria-labelledby wins over aria-label that would leave the group without an accessible name.
    internal bool HasLabel => LabelTemplate is not null || Label.HasValue();

    // Without a label of its own to point at, an aria-labelledby the page splatted is written back, since a null
    // written after the HtmlAttributes splat would remove it.
    private string? GetAriaLabelledBy() => AriaLabelledBy ?? (HasLabel ? _LabelId : GetSplattedAttribute("aria-labelledby"));

    // Follows the required asterisk the label shows, which a disabled group drops: a disabled field is
    // neither submitted nor validated, so announcing it as required would say the opposite of what the
    // label shows and of what the form does with it.
    internal bool IsRequired => Disabled is false && Required;

    // A Value bound one way with nothing to write a change back through keeps the choice it was given, so the click
    // that would move the native selection away from it is cancelled the way a read-only group's is. Otherwise the
    // radio that was clicked stays checked in the DOM - posted with the form, announced as the checked one and
    // holding the tab stop - while the group shows the value it is bound to.
    internal bool IsSelectionLocked => ReadOnly || InvalidValueBinding();

    // Same reasoning as the label: the description element is only rendered when there is a description to
    // show, so its id only joins the reference then. This attribute sits after the HtmlAttributes splat in
    // the markup, so it is what ends up rendered no matter what (a null even removes the splatted value);
    // an aria-describedby the consumer splatted has to be carried over here to survive. It does not replace
    // the description of the group: aria-describedby is a space separated list of IDREFs, so both are kept.
    internal bool HasDescription => DescriptionTemplate is not null || Description.HasValue();

    // The error line joins it the same way, after the description: they are read in the order they sit on the page,
    // the description under the label and the error line under the items. A label stands in for an error template,
    // which may well be a bare icon with no text to describe the group with at all. The forced state's label gives
    // way to a message of the EditContext on screen, which is the text the reader can see.
    private string? GetAriaDescribedBy()
    {
        return JoinTokenLists(
            GetSplattedAttribute("aria-describedby"),
            HasDescription ? _DescriptionId : null,
            HasErrorAriaLabel && (HasErrorMessage || ShownValidationMessage is null) ? _ErrorLabelId
                : HasErrorLine ? _ErrorId
                : null);
    }

    /// <summary>
    /// Whether the group carries a visible error message, which is what the error line is rendered for.
    /// </summary>
    private bool HasErrorMessage => ErrorMessageTemplate is not null || ErrorMessage.HasValue();

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app
    // has no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && HasErrorMessage is false ? FieldValidationMessage : null;

    // Whether the error line under the items is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => HasErrorMessage || ShownValidationMessage is not null;

    /// <summary>
    /// Whether the app itself has rejected the choice of the group, by the flag or by a message saying why.
    /// </summary>
    /// <remarks>
    /// A message saying what is wrong with the choice is a rejection of it, so it marks the group the same way the
    /// flag does instead of leaving a red line under radios that still look accepted.
    /// </remarks>
    protected override bool HasError => Invalid || HasErrorMessage;

    /// <summary>
    /// Whether <see cref="ErrorMessageAriaLabel"/> speaks for the rejection on screen: a template, which wins over a
    /// plain message and is free to render anything at all, or the forced state without a message.
    /// </summary>
    /// <remarks>
    /// A whitespace label is no label - announcing it would leave the group sounding accepted.
    /// </remarks>
    private bool HasErrorAriaLabel => ErrorMessageAriaLabel.HasValue()
                                      && (ErrorMessageTemplate is not null || (Invalid && ErrorMessage.HasNoValue()));

    /// <summary>
    /// What the live region carries, which is the rejection on screen and nothing else.
    /// </summary>
    /// <remarks>
    /// It always matches what is shown: a plain message is its own text, while a template - never read out itself,
    /// since a live region reading out a block of markup is worse than one saying nothing - is announced through its
    /// label, or as "Invalid input" rather than left in silence. The forced state is the one rejection only announced
    /// with a label of its own, its reason being explained elsewhere.
    /// </remarks>
    private string? LiveText => HasErrorAriaLabel ? ErrorMessageAriaLabel
                                : ErrorMessageTemplate is not null ? BitStrings.Current.InvalidInput
                                : ErrorMessage.HasValue() ? ErrorMessage
                                : null;

    // The radios carry the invalid state as well as the group, the way the cascading EditContext marks both: a screen
    // reader moving between the radios of a group does not read the group out again, so a rejection only the group
    // said would go unheard after the first step. What the page splatted on the radios is kept while nothing is wrong.
    internal string? GetInputAriaInvalid() => HasError ? "true" : GetSplattedInputAttribute("aria-invalid");

    // The index is used instead of the value, because a value is free-form (it can contain spaces or any
    // other character that is not valid in an id) and is not guaranteed to be unique among the items,
    // while the id has to be a valid, unique IDREF for the label's "for" and for aria-describedby.
    // The index arrives as a render parameter of the item (the render position in the items mode, the
    // stamped option index in the options mode) rather than being searched for here: a lookup by reference
    // would cost O(n) per item per render and would collide when the same instance appears twice.
    internal string? GetInputId(TItem item, int index) => GetId(item) ?? $"ChoiceGroup-{UniqueId}-Input-{index}";

    // Keeps the InputElement of the base class pointing at the input the Tab key would land on: the input
    // of the checked item, or the first enabled one when nothing is checked (the browser skips a disabled
    // radio when tabbing into the group). Called by each item after render; also performs the one-time AutoFocus.
    internal async Task SetInputElement(TItem item, ElementReference inputElement)
    {
        if (ReferenceEquals(item, GetInputTargetItem()) is false) return;

        InputElement = inputElement;

        if (AutoFocus && _autoFocusDone is false)
        {
            // Latched on the attempt, not on the success: AutoFocus means "focused on first render", so a
            // group that is read-only (or whose target item is disabled) at that moment must not steal the
            // focus at some later render, when it happens to become interactive.
            _autoFocusDone = true;

            if (ReadOnly || GetIsItemDisabled(item)) return;

            await InputElement.FocusSafelyAsync();
        }
    }

    // Memoized so the per-item SetInputElement calls after a render cost O(1) instead of each one scanning
    // the items again; anything that can move the tab stop (a parameters set, a change, an option
    // registering, unregistering or reordering) invalidates it.
    private TItem? GetInputTargetItem()
    {
        if (_inputTargetDirty)
        {
            _inputTargetDirty = false;
            _inputTargetItem = _items.FirstOrDefault(GetIsCheckedItem)
                            ?? _items.FirstOrDefault(i => GetIsItemDisabled(i) is false)
                            ?? _items.FirstOrDefault();
        }

        return _inputTargetItem;
    }

    internal void InvalidateInputTarget() => _inputTargetDirty = true;

    internal async Task HandleFocus(TItem item)
    {
        await OnFocus.InvokeAsync(item);
    }

    internal async Task HandleBlur(TItem item)
    {
        await OnBlur.InvokeAsync(item);
    }

    internal async Task HandleClick(TItem item)
    {
        if (ReadOnly || GetIsItemDisabled(item)) return;

        await OnClick.InvokeAsync(item);
    }

    internal void HandleChange(TItem item)
    {
        if (ReadOnly || GetIsItemDisabled(item)) return;

        CurrentValue = GetValue(item);

        // After the value has been written, so an assignment the base class rejects
        // (a bound Value without a way to write it back) does not leave a wrong IsSelected behind.
        UpdateIsSelected();

        RefreshOptions();

        StateHasChanged();
    }

    // The item whose input the group hands its InputElement: a new one has to render to hand it over (SetInputElement).
    internal bool IsInputTarget(TItem item) => ReferenceEquals(item, GetInputTargetItem());

    internal int ItemsRenderVersion => _itemsRenderVersion;

    // Whether the group hands its items a template, which may read anything of the page and is a delegate that equals the
    // one before whenever its method and target do, whatever it reads.
    internal bool HasItemTemplates => ItemTemplate is not null || ItemLabelTemplate is not null || ItemPrefixTemplate is not null || ItemSuffixTemplate is not null;

    // Takes a new version when something the items draw of the group itself has changed: its parameters and states, and the
    // class and style parts by value, since they can be changed in place - as the splatted attributes of the inputs can,
    // which are not compared at all. What an item draws of its own it compares itself (_BitChoiceGroupItem.ShouldRender).
    private bool UpdateItemsRenderVersion()
    {
        var hasInputAttributes = InputHtmlAttributes is { Count: > 0 };

        var inputs = new ItemsRenderInputs(Name, IsRequired, ReadOnly, IsSelectionLocked, Inline, NoCircle, AutoFocus, AutoReorderOptions,
                                           OnFocus.HasDelegate, OnBlur.HasDelegate, GetInputAriaInvalid(), hasInputAttributes);

        var partsChanged = _itemsRenderParts.Change((BitChoiceGroupItemParts.From(Classes), BitChoiceGroupItemParts.From(Styles)));

        if (inputs == _itemsRenderInputs && partsChanged is false && hasInputAttributes is false) return false;

        _itemsRenderInputs = inputs;
        _itemsRenderVersion++;

        return true;
    }

    // Everything the items draw of the group itself, but the parts and the templates (HasItemTemplates). Of the splatted attributes of the
    // inputs it is whether there are any, so that the last ones taken away are not left drawn.
    private readonly record struct ItemsRenderInputs(string? Name, bool Required, bool ReadOnly, bool SelectionLocked, bool Inline, bool NoCircle,
                                                     bool AutoFocus, bool AutoReorderOptions, bool HearsFocus, bool HearsBlur, string? AriaInvalid,
                                                     bool HasInputAttributes);

    private void RefreshOptions()
    {
        // In the Items API there are no registered options, so there is nothing to refresh.
        if ((Options ?? ChildContent) is null) return;

        foreach (var item in _items)
        {
            (item as BitChoiceGroupOption<TValue>)?.InternalStateHasChanged();
        }
    }

    internal bool GetIsCheckedItem(TItem item)
    {
        if (CurrentValue is null) return false;

        return AreValuesEqual(GetValue(item), CurrentValue);
    }

    // A Comparer is supplied for the values of the group, not necessarily for the null an item without a
    // value carries, so the nulls are decided here and only two real values are handed to it. The result
    // matches what EqualityComparer<TValue>.Default answers for the same pair, which is what runs when no
    // Comparer is set.
    private bool AreValuesEqual(TValue? left, TValue? right)
    {
        if (left is null || right is null) return left is null && right is null;

        return (Comparer ?? EqualityComparer<TValue>.Default).Equals(left, right);
    }

    // The parts are joined with a semicolon: they are separate declaration lists and a value that does not
    // already end with one (a plain "color:red" of an item's Style) would otherwise merge into the next part.
    internal string? GetItemContainerCssStyles(TItem item, bool isChecked, bool isDisabled)
    {
        // The disabled one last, so a disabled checked item ends up looking disabled: an inline declaration list is
        // resolved in source order, and this is the state that says the item cannot be interacted with at all.
        return BitStringJoin.Join(';', GetStyle(item), Styles?.ItemContainer,
                                       isChecked ? Styles?.ItemChecked : null,
                                       isDisabled ? Styles?.ItemDisabled : null);
    }

    internal string GetItemContainerCssClasses(TItem item, bool isChecked, bool isDisabled)
    {
        // Only meaningful for the built-in item content, a template renders its own image or icon.
        var hasImageOrIcon = GetTemplate(item) is null && ItemTemplate is null && ItemLabelTemplate is null &&
                             (GetImageSrc(item).HasValue() || GetIconCss(item) is not null);

        // The checked and disabled markers are emitted for every rendering mode, including the templated
        // ones, so Classes.ItemChecked stays in sync with Styles.ItemChecked and a custom template can
        // style its checked and disabled states through the same hooks the built-in rendering uses.
        return BitStringJoin.Join(' ', "bit-chg-icn", GetClass(item), Classes?.ItemContainer,
                                       isChecked ? "bit-chg-ich" : null,
                                       isChecked ? Classes?.ItemChecked : null,
                                       isDisabled ? "bit-chg-ids" : null,
                                       isDisabled ? Classes?.ItemDisabled : null,
                                       hasImageOrIcon ? "bit-chg-ihi" : null)!;
    }

    // The tile layout only applies to the built-in image/icon markup of an item, so it follows the exact
    // same conditions that markup is rendered under; a template renders its own content and lays it out itself.
    internal string GetItemLabelCssClasses(TItem item)
    {
        if (Inline) return string.Empty;
        if (GetTemplate(item) is not null || ItemTemplate is not null || ItemLabelTemplate is not null) return string.Empty;

        return GetImageSrc(item).HasValue() || GetIconCss(item) is not null
                ? "bit-chg-ili"
                : string.Empty;
    }

    // An item written by the component alone, with no picture in it, is made of lines of text: its parts are laid out in
    // a row of their own (bit-chg-ifl), where the circle stands on the first of the lines. A template or a picture has a
    // height the stylesheet cannot know, so the circle stays centered on it, and a tile lays its parts out itself.
    internal bool IsMadeOfLines(TItem item)
    {
        if (GetTemplate(item) is not null || ItemTemplate is not null || ItemLabelTemplate is not null) return false;
        if (GetImageSrc(item).HasValue()) return false;
        if (Inline is false && GetIconCss(item) is not null) return false;
        if (ItemPrefixTemplate is not null && GetPrefix(item).HasValue() is false) return false;
        if (ItemSuffixTemplate is not null && GetSuffix(item).HasValue() is false) return false;

        return true;
    }

    internal string GetName()
    {
        return Name.HasValue() ? Name! : _Name;
    }

    // The built-in description is rendered inside the <label for> of the item, so it is already part of
    // the accessible name that label computes - and it is referenced by aria-describedby as well, which
    // has a screen reader announce it twice, once as the name of the option and once as its description.
    // Naming the input with what the label shows beside the description keeps the name to the option
    // itself and leaves the description to aria-describedby alone. Composed from the same parts the label
    // renders, and in the same order, so the name still matches the visible text (WCAG 2.5.3).
    internal string? GetItemAccessibleName(TItem item)
    {
        // An image of the item is decorative by default (an empty alt), and then it adds nothing to the
        // name the label computes; an ImageAlt that was written for it does, and it is rendered between
        // the prefix and the text, so it takes that place here too - otherwise naming the input from the
        // text alone would drop the one part of the label the picture says on its own.
        var imageAlt = GetImageSrc(item).HasValue() ? GetImageAlt(item) : null;

        return BitStringJoin.Join(' ', GetPrefix(item), imageAlt, GetText(item), GetSuffix(item));
    }

    // Each item reader takes the built-in item and option of the ChoiceGroup's own TValue as they are. Any other item is
    // read through the NameSelectors when there are any, and otherwise as the built-in item of another T it may be: the
    // BitChoiceGroupItem<Guid> of a ChoiceGroup of Guid? (see IBitChoiceGroupItem).
    internal string? GetAriaLabel(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.AriaLabel;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.AriaLabel;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.AriaLabel;

        if (NameSelectors.AriaLabel.Selector is not null)
        {
            return NameSelectors.AriaLabel.Selector!(item);
        }

        return NameSelectors.AriaLabel.GetValue(item);
    }

    /// <summary>
    /// An item is disabled when either the ChoiceGroup or the item itself is disabled.
    /// </summary>
    internal bool GetIsItemDisabled(TItem item) => Disabled || GetIsDisabled(item);

    internal bool GetIsDisabled(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.IsDisabled;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.IsDisabled;
        }

        if (NameSelectors is null) return item is IBitChoiceGroupItem { IsDisabled: true };

        if (NameSelectors.IsDisabled.Selector is not null)
        {
            return NameSelectors.IsDisabled.Selector!(item);
        }

        return NameSelectors.IsDisabled.GetValue(item, false);
    }

    // The classes of the icon of an item, null when it has none.
    internal string? GetIconCss(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return BitIconInfo.GetCss(choiceGroupItem.Icon, choiceGroupItem.IconName);
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return BitIconInfo.GetCss(choiceGroupOption.Icon, choiceGroupOption.IconName);
        }

        if (NameSelectors is null) return item is IBitChoiceGroupItem otherItem ? BitIconInfo.GetCss(otherItem.Icon, otherItem.IconName) : null;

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

        return BitIconInfo.GetCss(icon, iconName);
    }

    internal string? GetImageSrc(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.ImageSrc;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.ImageSrc;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.ImageSrc;

        if (NameSelectors.ImageSrc.Selector is not null)
        {
            return NameSelectors.ImageSrc.Selector!(item);
        }

        return NameSelectors.ImageSrc.GetValue(item);
    }

    internal string? GetImageAlt(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.ImageAlt;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.ImageAlt;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.ImageAlt;

        if (NameSelectors.ImageAlt.Selector is not null)
        {
            return NameSelectors.ImageAlt.Selector!(item);
        }

        return NameSelectors.ImageAlt.GetValue(item);
    }

    // Null when no size was provided, so the image keeps its intrinsic size instead of collapsing
    // to the 0x0 an unset size would otherwise render as.
    internal BitImageSize? GetImageSize(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.ImageSize;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.ImageSize;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.ImageSize;

        if (NameSelectors.ImageSize.Selector is not null)
        {
            return NameSelectors.ImageSize.Selector!(item);
        }

        return NameSelectors.ImageSize.GetValue(item);
    }

    internal string GetImageWrapperCssStyles(TItem item)
    {
        var imageSize = GetImageSize(item);

        List<string> styles = [];

        if (imageSize is not null)
        {
            styles.Add(FormattableString.Invariant($"width:{imageSize.Value.Width}px;height:{imageSize.Value.Height}px"));
        }

        if (Styles?.ItemImageWrapper.HasValue() ?? false)
        {
            styles.Add(Styles.ItemImageWrapper!);
        }

        return string.Join(';', styles);
    }

    // The checked state only swaps the image when a dedicated one was provided, otherwise the item keeps
    // showing its normal image instead of losing it as soon as it gets selected.
    internal string? GetImageSrcForState(TItem item, bool isChecked)
    {
        var imageSrc = GetImageSrc(item);

        if (isChecked is false) return imageSrc;

        var selectedImageSrc = GetSelectedImageSrc(item);

        return selectedImageSrc.HasValue() ? selectedImageSrc : imageSrc;
    }

    internal string? GetPrefix(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Prefix;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Prefix;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.Prefix;

        if (NameSelectors.Prefix.Selector is not null)
        {
            return NameSelectors.Prefix.Selector!(item);
        }

        return NameSelectors.Prefix.GetValue(item);
    }

    internal string? GetSuffix(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Suffix;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Suffix;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.Suffix;

        if (NameSelectors.Suffix.Selector is not null)
        {
            return NameSelectors.Suffix.Selector!(item);
        }

        return NameSelectors.Suffix.GetValue(item);
    }

    internal string? GetSelectedImageSrc(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.SelectedImageSrc;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.SelectedImageSrc;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.SelectedImageSrc;

        if (NameSelectors.SelectedImageSrc.Selector is not null)
        {
            return NameSelectors.SelectedImageSrc.Selector!(item);
        }

        return NameSelectors.SelectedImageSrc.GetValue(item);
    }

    internal RenderFragment<TItem>? GetTemplate(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return ((IBitChoiceGroupItem)choiceGroupItem).GetTemplate<TItem>();
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Template as RenderFragment<TItem>;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.GetTemplate<TItem>();

        if (NameSelectors.Template.Selector is not null)
        {
            return NameSelectors.Template.Selector!(item);
        }

        return NameSelectors.Template.GetValue(item);
    }

    internal string? GetDescription(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Description;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Description;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.Description;

        if (NameSelectors.Description.Selector is not null)
        {
            return NameSelectors.Description.Selector!(item);
        }

        return NameSelectors.Description.GetValue(item);
    }

    internal string? GetText(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Text;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Text;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.Text;

        if (NameSelectors.Text.Selector is not null)
        {
            return NameSelectors.Text.Selector!(item);
        }

        return NameSelectors.Text.GetValue(item);
    }

    internal string? GetTitle(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Title;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Title;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.Title;

        if (NameSelectors.Title.Selector is not null)
        {
            return NameSelectors.Title.Selector!(item);
        }

        return NameSelectors.Title.GetValue(item);
    }

    internal TValue? GetValue(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Value;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Value;
        }

        if (NameSelectors is null) return item is IBitChoiceGroupItem otherItem ? otherItem.GetValue<TValue>() : default;

        if (NameSelectors.Value.Selector is not null)
        {
            return NameSelectors.Value.Selector!(item);
        }

        return NameSelectors.Value.GetValue(item);
    }

    internal string? GetStyle(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Style;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Style;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.Style;

        if (NameSelectors.Style.Selector is not null)
        {
            return NameSelectors.Style.Selector!(item);
        }

        return NameSelectors.Style.GetValue(item);
    }

    internal string? GetClass(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Class;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Class;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.Class;

        if (NameSelectors.Class.Selector is not null)
        {
            return NameSelectors.Class.Selector!(item);
        }

        return NameSelectors.Class.GetValue(item);
    }

    internal string? GetId(TItem item)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            return choiceGroupItem.Id;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            return choiceGroupOption.Id;
        }

        if (NameSelectors is null) return (item as IBitChoiceGroupItem)?.Id;

        if (NameSelectors.Id.Selector is not null)
        {
            return NameSelectors.Id.Selector!(item);
        }

        return NameSelectors.Id.GetValue(item);
    }

    private void SetIndex(TItem item, int value)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            choiceGroupItem.Index = value;
            return;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            choiceGroupOption.Index = value;
            return;
        }

        if (NameSelectors is null)
        {
            if (item is IBitChoiceGroupItem otherItem)
            {
                otherItem.Index = value;
            }

            return;
        }

        item.SetValueToProperty(NameSelectors.Index, value);
    }

    private void SetIsSelected(TItem item, bool value)
    {
        if (item is BitChoiceGroupItem<TValue> choiceGroupItem)
        {
            choiceGroupItem.IsSelected = value;
            return;
        }

        if (item is BitChoiceGroupOption<TValue> choiceGroupOption)
        {
            choiceGroupOption.IsSelected = value;
            return;
        }

        if (NameSelectors is null)
        {
            if (item is IBitChoiceGroupItem otherItem)
            {
                otherItem.IsSelected = value;
            }

            return;
        }

        item.SetValueToProperty(NameSelectors.IsSelected, value);
    }

    // Mirrors the current value onto the IsSelected of every item. The value can change without the items
    // changing at all (one-way binding, a programmatic assignment, a reset to null), so this runs on every
    // parameters set and after every change, not only when an item is picked.
    private void UpdateIsSelected()
    {
        InvalidateInputTarget();

        foreach (var item in _items)
        {
            SetIsSelected(item, GetIsCheckedItem(item));
        }
    }
}

// The class or style parts an item renders with, by value.
internal readonly record struct BitChoiceGroupItemParts(string? ItemChecked, string? ItemDisabled, string? ItemContainer,
                                                        string? ItemLabel, string? ItemImageContainer, string? ItemImageWrapper,
                                                        string? ItemRadioButton, string? ItemImage, string? ItemIconWrapper,
                                                        string? ItemIcon, string? ItemPrefix, string? ItemSuffix,
                                                        string? ItemTextWrapper, string? ItemText, string? ItemDescription)
{
    public static BitChoiceGroupItemParts From(BitChoiceGroupClassStyles? parts) => parts is null
        ? default
        : new(parts.ItemChecked, parts.ItemDisabled, parts.ItemContainer, parts.ItemLabel,
              parts.ItemImageContainer, parts.ItemImageWrapper, parts.ItemRadioButton, parts.ItemImage,
              parts.ItemIconWrapper, parts.ItemIcon, parts.ItemPrefix, parts.ItemSuffix, parts.ItemTextWrapper,
              parts.ItemText, parts.ItemDescription);
}
