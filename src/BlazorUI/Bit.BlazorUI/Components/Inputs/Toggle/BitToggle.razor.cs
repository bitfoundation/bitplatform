using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// A toggle represents a physical switch that allows someone to choose between two mutually exclusive options.
/// For example, “On/Off”, “Show/Hide”. It supports state texts, custom content inside the track, an icon or a
/// template inside the knob, a description, an error message, a loading state, cancellable changes, read-only
/// and required modes, label placement on any side, and it is fully operable from the keyboard.
/// </summary>
public partial class BitToggle : BitInputBase<bool>
{
    private bool _isChanging;
    private bool _autoLoading;
    private bool _hasAttempted;
    private bool _hasLiveRegion;
    private int _liveTextId;
    private string? _liveText;
    private string? _announcedLiveText;
    private string _ErrorId => field ??= $"BitToggle-{UniqueId}-error";
    private string _ErrorLabelId => field ??= $"BitToggle-{UniqueId}-error-label";
    private string _LabelId => field ??= $"BitToggle-{UniqueId}-label";
    private string _ButtonId => field ??= $"BitToggle-{UniqueId}-button";
    private string? _stateText;
    private string _StateTextId => field ??= $"BitToggle-{UniqueId}-state-text";
    private string? _labelledById;
    private string _DescriptionId => field ??= $"BitToggle-{UniqueId}-description";
    private string _AriaDescriptionId => field ??= $"BitToggle-{UniqueId}-aria-description";
    private ElementReference _buttonRef;
    private string? _ariaChecked => CurrentValue ? "true" : "false";



    /// <summary>
    /// Gets or sets the cascading parameters for the toggle component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple toggle components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitToggleParams.ParamName)]
    public BitToggleParams? CascadingParameters { get; set; }



    /// <summary>
    /// Keeps a disabled toggle focusable and discoverable by assistive technologies.
    /// </summary>
    /// <remarks>
    /// The disabled state is then conveyed by <c>aria-disabled</c> rather than by the native <c>disabled</c>
    /// attribute, so the switch stays in the tab order and reachable by assistive technologies, while still
    /// refusing every change.
    /// </remarks>
    [Parameter] public bool AllowDisabledFocus { get; set; }

    /// <summary>
    /// The id of the element the toggle controls, rendered as <c>aria-controls</c> on the switch.
    /// </summary>
    /// <remarks>
    /// Use it when flipping the toggle governs another region of the page - a panel it reveals, a list it
    /// filters - so assistive technologies can tie the switch to what it acts on.
    /// </remarks>
    [Parameter] public string? AriaControls { get; set; }

    /// <summary>
    /// The id of an existing element that describes the toggle, rendered as part of <c>aria-describedby</c> on the switch.
    /// </summary>
    /// <remarks>
    /// It is added to what the toggle already describes itself with - its state text and its
    /// <see cref="AriaDescription"/> - rather than replacing either of them, so an explanation already on the
    /// page can be announced after the name without being repeated inside the toggle.
    /// </remarks>
    [Parameter] public string? AriaDescribedby { get; set; }

    /// <summary>
    /// Detailed description of the toggle for the benefit of screen readers, rendered as a visually
    /// hidden element that the switch points to via <c>aria-describedby</c>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="Description"/> instead when the explanation should be visible to everyone.
    /// </remarks>
    [Parameter] public string? AriaDescription { get; set; }

    /// <summary>
    /// The id of an existing element that labels the toggle, rendered as <c>aria-labelledby</c> on the switch.
    /// </summary>
    /// <remarks>
    /// Takes precedence over the label of the toggle and over <see cref="BitComponentBase.AriaLabel"/>, so an
    /// external heading or caption already on the page can name the switch instead of being repeated inside it.
    /// </remarks>
    [Parameter] public string? AriaLabelledby { get; set; }

    /// <summary>
    /// If true, the toggle automatically receives focus when the page renders (rendered as the <c>autofocus</c> attribute).
    /// </summary>
    /// <remarks>
    /// The <c>autofocus</c> attribute is rendered for a statically rendered page, where the browser acts on it while
    /// parsing the document; an interactively rendered toggle is focused from code after its first render instead,
    /// since by then the parse the attribute belongs to is long over. A disabled toggle is skipped either way unless
    /// <see cref="AllowDisabledFocus"/> keeps it focusable.
    /// </remarks>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Turns the toggle busy on its own for as long as the callbacks behind a change are still running,
    /// without a loading flag having to be tracked outside the component.
    /// </summary>
    /// <remarks>
    /// It is the <see cref="Loading"/> state in every respect - the knob becomes a spinner and the toggle
    /// stops accepting clicks - only raised and cleared by the toggle itself around the awaited
    /// <see cref="OnClick"/>, <see cref="OnChanging"/> and <c>OnChange</c> callbacks. A <see cref="Loading"/>
    /// set from the outside still applies on top of it, so the two can be mixed.
    /// </remarks>
    [Parameter] public bool AutoLoading { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the toggle.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitToggleClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the toggle, applied to the track of the checked state.
    /// The unchecked track stays neutral so it keeps reading as "off" whichever color is picked.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Toggle-*</c> color variables of the checked state (track fill, its
    /// hover, knob and track content) and over the focus color; left unset, the toggle is primary unless those
    /// variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// A visible explanation of what the toggle switches, rendered on a line of its own under it and
    /// announced after the name of the switch through <c>aria-describedby</c>.
    /// </summary>
    /// <remarks>
    /// This is the second line of a settings row - the sentence that says what turning the switch on
    /// actually does. Use <see cref="AriaDescription"/> instead when it should only be announced.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? Description { get; set; }

    /// <summary>
    /// Custom description of the toggle, replacing <see cref="Description"/> with arbitrary markup.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? DescriptionTemplate { get; set; }

    /// <summary>
    /// A line under the toggle saying why its state was rejected, which marks it invalid in the same way
    /// <see cref="Invalid"/> does and is announced the moment it shows up rather than only on the next focus.
    /// </summary>
    /// <remarks>
    /// It is meant for a rejection the app itself knows about - a server that refused to save the new state,
    /// a rule spanning two controls. A toggle inside an <c>EditForm</c> already gets its messages from the
    /// cascading EditContext, which <see cref="ShowValidationMessage"/> shows in this same place - giving way
    /// to this message while it is set - or the <c>ValidationMessage</c> component shows wherever the page
    /// puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the toggle the moment the
    /// rejection shows up - in place of the default "Invalid input" for a template, and only when it is set for
    /// the forced state, whose reason is usually explained (and announced) elsewhere - and the switch
    /// references it through its aria-describedby attribute, so the same reason is read out on every later
    /// focus too. A plain <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a
    /// template switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// Custom content of the error message, replacing the plain <see cref="ErrorMessage"/> text and marking
    /// the toggle invalid in the same way.
    /// </summary>
    /// <remarks>
    /// It replaces the message for a screen reader as well: a template is free to render anything at all, so
    /// the live region announces <see cref="ErrorMessageAriaLabel"/> for it, or a bare "Invalid input" when
    /// that is not set - never the plain <see cref="ErrorMessage"/> it hides.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Renders the toggle in full width of its container while putting space between the label and the knob.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// Renders the label and the knob in a single line together.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Inline { get; set; }

    /// <summary>
    /// Marks the state of the toggle as invalid, giving a state rejected by something other than the cascading
    /// EditContext - a server, a rule of the app, a validator of its own - the same look and the same
    /// <c>aria-invalid</c> attribute that a failing data annotation gives it.
    /// </summary>
    /// <remarks>
    /// A toggle failing its own validation stays invalid regardless of this parameter. Pair it with
    /// <see cref="ErrorMessage"/> to say what is wrong; a message on its own already implies this state.
    /// On its own it says nothing more to a screen reader unless <see cref="ErrorMessageAriaLabel"/> gives it a
    /// reason to announce.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// Label of the toggle.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? Label { get; set; }

    /// <summary>
    /// The position of the label in regards to the knob of the toggle.
    /// Takes precedence over <see cref="Inline"/> and <see cref="Reversed"/> when set.
    /// </summary>
    /// <remarks>
    /// Only Top, Bottom, Start and End are meaningful here; the physical pair and the two combined values
    /// leave the layout as it is with this unset.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? LabelPlacement { get; set; }

    /// <summary>
    /// Custom label of the toggle.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// Renders a spinner in place of whatever the knob carries and suspends the toggle until the pending
    /// work behind the change is done.
    /// </summary>
    /// <remarks>
    /// A loading toggle keeps its current state and ignores clicks, but stays focusable and is
    /// announced as busy and unavailable, so the change that is still in flight is not toggled a second
    /// time. The spinner is drawn to the size of the knob it takes over, so turning the toggle
    /// busy never resizes it. Use <see cref="AutoLoading"/> to have the toggle raise this state itself
    /// around the callbacks of a change.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Loading { get; set; }

    /// <summary>
    /// Content rendered inside the track of the toggle while it is OFF, next to the knob.
    /// </summary>
    /// <remarks>
    /// It is hidden from assistive technologies, which already get the state from <c>aria-checked</c>,
    /// and it widens the track to fit rather than overflowing it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public RenderFragment? OffContent { get; set; }

    /// <summary>
    /// Gets or sets the icon rendered inside the knob while the toggle is OFF, using custom CSS classes
    /// for external icon libraries. Takes precedence over <see cref="OffIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="OffIconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: OffIcon="BitIconInfo.Bi("x-lg")"
    /// FontAwesome: OffIcon="BitIconInfo.Fa("solid xmark")"
    /// Custom CSS: OffIcon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter, ResetClassBuilder]
    public BitIconInfo? OffIcon { get; set; }

    /// <summary>
    /// The name of the built-in icon rendered inside the knob while the toggle is OFF.
    /// For external icon libraries, use <see cref="OffIcon"/> instead.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? OffIconName { get; set; }

    /// <summary>
    /// Text to display when toggle is OFF.
    /// </summary>
    [Parameter] public string? OffText { get; set; }

    /// <summary>
    /// Callback for when the toggle loses focus.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnBlur { get; set; }

    /// <summary>
    /// Callback invoked before the state of the toggle changes, letting the change be cancelled.
    /// </summary>
    /// <remarks>
    /// Set <c>Cancel</c> on the provided <see cref="BitToggleChangeArgs"/> to keep the current state.
    /// Since the callback is awaited, it can also run asynchronous work like a confirmation prompt.
    /// </remarks>
    [Parameter] public EventCallback<BitToggleChangeArgs> OnChanging { get; set; }

    /// <summary>
    /// Callback for when the toggle is clicked, invoked before the state changes.
    /// </summary>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>
    /// Content rendered inside the track of the toggle while it is ON, next to the knob.
    /// </summary>
    /// <remarks>
    /// It is hidden from assistive technologies, which already get the state from <c>aria-checked</c>,
    /// and it widens the track to fit rather than overflowing it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public RenderFragment? OnContent { get; set; }

    /// <summary>
    /// Callback for when the toggle receives focus.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocus { get; set; }

    /// <summary>
    /// Callback for when focus moves into the toggle.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusIn { get; set; }

    /// <summary>
    /// Callback for when focus moves out of the toggle.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusOut { get; set; }

    /// <summary>
    /// Gets or sets the icon rendered inside the knob while the toggle is ON, using custom CSS classes
    /// for external icon libraries. Takes precedence over <see cref="OnIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="OnIconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: OnIcon="BitIconInfo.Bi("check-lg")"
    /// FontAwesome: OnIcon="BitIconInfo.Fa("solid check")"
    /// Custom CSS: OnIcon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter, ResetClassBuilder]
    public BitIconInfo? OnIcon { get; set; }

    /// <summary>
    /// The name of the built-in icon rendered inside the knob while the toggle is ON.
    /// For external icon libraries, use <see cref="OnIcon"/> instead.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? OnIconName { get; set; }

    /// <summary>
    /// Text to display when toggle is ON.
    /// </summary>
    [Parameter] public string? OnText { get; set; }

    /// <summary>
    /// Reverses the positions of the label and input of the toggle.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Reversed { get; set; }

    /// <summary>
    /// Denotes role of the toggle, default is switch.
    /// </summary>
    [Parameter] public string? Role { get; set; } = "switch";

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations, or
    /// of any other validator of the form - under the toggle, where <see cref="ErrorMessage"/> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it. The switch references them through its
    /// aria-describedby attribute, so they are read out whenever it takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through a live region: a submit validates every
    /// field of the form at once, and a message from each of them read out in a row would bury the form under its own
    /// errors - the switch that takes the focus says what is wrong with it. A toggle that validates nothing
    /// (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the toggle.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Toggle-*</c> size variables (track width and height, knob size,
    /// content padding and the font sizes); left unset, the toggle is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// If true, stops the click event from bubbling up to the parent elements.
    /// </summary>
    [Parameter] public bool StopPropagation { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the toggle.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitToggleClassStyles? Styles { get; set; }

    /// <summary>
    /// The default text used when the On or Off texts are null.
    /// </summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>
    /// Arbitrary content rendered inside the knob, receiving the current state of the toggle, in place of
    /// the glyph <see cref="OnIconName"/> and <see cref="OffIconName"/> would have drawn there.
    /// </summary>
    /// <remarks>
    /// The knob steps up to the roomier geometry a glyph asks for - in both states, so flipping the toggle
    /// never resizes it - and the content is hidden from assistive technologies along with the rest of the
    /// knob, which already reports its state through <c>aria-checked</c>. While the toggle is busy the
    /// spinner takes the knob back, the same way it takes it back from a glyph.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public RenderFragment<bool>? ThumbTemplate { get; set; }

    /// <summary>
    /// The native tooltip of the toggle, shown when the pointer rests on its label, its track or its state text.
    /// </summary>
    /// <remarks>
    /// The label answers a hover as well as the track does - which is what keeps the tooltip reachable on a
    /// disabled toggle, whose track itself stops answering the pointer - while the error line and the
    /// description under the toggle keep to their own content. On the switch itself it is also the accessible
    /// name of last resort, and its description when the toggle is named otherwise.
    /// </remarks>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// The visual style of the toggle. The default is <see cref="BitVariant.Text"/>, which draws no surface at all
    /// and renders the bare switch and label the toggle has always been. <see cref="BitVariant.Outline"/> and
    /// <see cref="BitVariant.Fill"/> turn the whole toggle into a selectable card - a bordered one and a filled one -
    /// that carries the label, the switch, the state text, the error message and the description, is clickable across
    /// its full area, outlines itself with the focus ring and is tinted and bordered in the accent color while on.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }



    protected override string RootElementClass => "bit-tgl";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-Toggle-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-tgl"));

        parts.Add(BitCssClasses.Size(Size, "bit-tgl"));

        if (CurrentValue)
        {
            parts.Add($"bit-tgl-chk {Classes?.Checked}");
        }

        parts.Add(FullWidth, "bit-tgl-fwi");

        parts.Add(Inline, "bit-tgl-inl");

        parts.Add(Reversed, "bit-tgl-rvs");

        parts.Add(LabelPlacement switch
        {
            BitPlacement.Top => "bit-tgl-ltp",
            BitPlacement.Bottom => "bit-tgl-lbt",
            BitPlacement.Start => "bit-tgl-lst",
            BitPlacement.End => "bit-tgl-lnd",
            _ => string.Empty
        });

        parts.Add(ReadOnly, "bit-tgl-rdl");

        parts.Add(IsLoading, "bit-tgl-ldg");

        // The description takes a line of its own under the toggle, which the row shapes only have room
        // for once the root is allowed to wrap - so the wrapping is turned on only when there is one.
        parts.Add(HasDescription, "bit-tgl-hds");

        // An error message asks for the same extra line, and for the same reason, so it turns the same
        // wrapping on through a class of its own rather than by widening what the description class means.
        // The messages of the EditContext take the error line as well (ShowValidationMessage).
        parts.Add(HasErrorLine, "bit-tgl-her");

        parts.Add(Disabled is false && Required && HasLabel, "bit-tgl-req");

        // The knob grows to hold a glyph as soon as any of them is configured, rather than only in the
        // state that has one, so that toggling never resizes the toggle underneath the pointer.
        parts.Add(HasThumbContent, "bit-tgl-tic");

        // Outline and Fill draw the toggle as a card. Text - the default - is the bare switch and label, so it adds no
        // class and leaves the markup of every toggle that does not ask for a card exactly as it was.
        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-tgl-fil",
            BitVariant.Outline => "bit-tgl-otl",
            _ => string.Empty
        });
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (CurrentValue)
        {
            parts.Add(Styles?.Checked);
        }
    }

    protected override void OnInitialized()
    {
        SetDefaultValue();

        OnValueChanged += HandleOnValueChanged;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // Recomputed on every parameter change rather than only when the value moves, so a state text or
        // a label swapped from the outside is reflected by the accessible name along with the visible one.
        SetStateText();

        // The live region is only rendered for a toggle that is wired to say something through it - one whose
        // ErrorMessage, ErrorMessageTemplate or ErrorMessageAriaLabel is written at all, even as a null for now -
        // so a page of plain switches does not carry an empty live region per switch. Once there it stays, since
        // it has to be on the page before the text that is meant to be announced out of it. A label a BitParams hands
        // down is not written by the markup, yet it is said the moment Invalid turns on, so holding one counts too.
        // A text a BitParams hands down before there is a region is held back until the region is on the page.
        _hasLiveRegion = _hasLiveRegion
                         || HasNotBeenSet(nameof(ErrorMessage)) is false
                         || HasNotBeenSet(nameof(ErrorMessageTemplate)) is false
                         || HasNotBeenSet(nameof(ErrorMessageAriaLabel)) is false
                         || HoldLiveText(LiveText)
                         || ErrorMessageAriaLabel.HasValue();

        SyncLiveRegion();

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The hidden checkbox is the form value carrier of the toggle, not something the user is ever meant
        // to land on, so FocusAsync is pointed at the switch button that actually holds the tab stop instead.
        InputElement = _buttonRef;

        // The autofocus attribute is only honoured while the browser is parsing the document, which is never
        // when the markup arrives from an interactive render - so the attribute alone covers the statically
        // rendered page and nothing else. The focus is moved here for the rest, skipping a toggle that cannot
        // take it, the same as the attribute does.
        if (firstRender && AutoFocus && (Disabled is false || AllowDisabledFocus))
        {
            await _buttonRef.FocusSafelyAsync();
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    /// <summary>
    /// Flips the state of the toggle from code, as a click would.
    /// </summary>
    /// <remarks>
    /// The change runs through the same path a click takes, so <see cref="OnChanging"/> still gets to cancel it
    /// and <c>OnChange</c> still reports it. Unlike a click it is not blocked by the read-only or loading states,
    /// which only close the toggle to the user; a disabled toggle changes through neither. A change that is
    /// already in flight does block it, the same way it blocks a click, so the two cannot compete.
    /// </remarks>
    public Task ToggleAsync() => ToggleAsync(CurrentValue is false);

    /// <summary>
    /// Moves the toggle to a specific state from code, doing nothing when it is already in it.
    /// </summary>
    /// <param name="value">The state to move the toggle to.</param>
    /// <inheritdoc cref="ToggleAsync()" path="/remarks"/>
    public async Task ToggleAsync(bool value)
    {
        if (_isChanging) return;

        await RunChangeAsync(() => ChangeValueAsync(value));
    }


    // The value travels through the value attribute of a native checkbox, which is read back as plain text,
    // so it is pinned to the invariant "true"/"false" instead of following the culture of the UI.
    protected override string? FormatValueAsString(bool value) => value ? "true" : "false";

    // The component never reads its value off a string, so a string handed to it is turned down as one that does not
    // parse - with the message saying what to bind to - rather than with an exception: a component never throws.
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out bool result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        result = default;
        parsingErrorMessage = $"This component does not parse string inputs. Bind to the '{nameof(CurrentValue)}' property, not '{nameof(CurrentValueAsString)}'.";
        return false;
    }



    /// <summary>
    /// Whether the toggle renders a label of its own, which is what an asterisk or an accessible name can hang on.
    /// </summary>
    private bool HasLabel => LabelTemplate is not null || Label.HasValue();

    /// <summary>
    /// Whether the track carries content in either state, which is what the stacked content cell is rendered for.
    /// </summary>
    private bool HasContent => OnContent is not null || OffContent is not null;

    /// <summary>
    /// Whether the toggle is drawn as a card, which is what the hit area stretched over the whole card is rendered for.
    /// </summary>
    private bool IsCard => Variant is BitVariant.Outline or BitVariant.Fill;

    /// <summary>
    /// Whether the toggle carries a visible description, which is what the extra line under it is rendered for.
    /// </summary>
    private bool HasDescription => DescriptionTemplate is not null || Description.HasValue();

    /// <summary>
    /// Whether the toggle carries a visible error message, which is what the error line is rendered for.
    /// </summary>
    private bool HasErrorMessage => ErrorMessageTemplate is not null || ErrorMessage.HasValue();

    /// <summary>
    /// The messages of the EditContext the error line shows (<see cref="ShowValidationMessage"/>), which only take it
    /// while the app has no message of its own there.
    /// </summary>
    /// <remarks>
    /// They mark nothing themselves: the EditContext already has.
    /// </remarks>
    private string? ShownValidationMessage => ShowValidationMessage && HasErrorMessage is false ? FieldValidationMessage : null;

    /// <summary>
    /// Whether the error line under the toggle is rendered, for the app's own message or for the EditContext's.
    /// </summary>
    private bool HasErrorLine => HasErrorMessage || ShownValidationMessage is not null;

    /// <summary>
    /// Whether the app itself has rejected the state of the toggle, by the flag or by a message saying why.
    /// </summary>
    /// <remarks>
    /// A message saying what is wrong with the state is a rejection of it, so it marks the toggle the same
    /// way the flag does instead of leaving a red line under a switch that still looks accepted.
    /// </remarks>
    protected override bool HasError => Invalid || HasErrorMessage;

    /// <summary>
    /// Whether <see cref="ErrorMessageAriaLabel"/> speaks for the rejection on screen: a template, which wins
    /// over a plain message and is free to render anything at all, or the forced state without a message.
    /// </summary>
    /// <remarks>
    /// A whitespace label is no label - announcing it would leave the switch sounding accepted.
    /// </remarks>
    private bool HasErrorAriaLabel => ErrorMessageAriaLabel.HasValue()
                                      && (ErrorMessageTemplate is not null || (Invalid && ErrorMessage.HasNoValue()));

    /// <summary>
    /// What the live region carries, which is the rejection on screen and nothing else.
    /// </summary>
    /// <remarks>
    /// It always matches what is shown: a plain message is its own text, while a template - never read out
    /// itself, since a live region reading out a block of markup is worse than one saying nothing - is
    /// announced through its label, or as "Invalid input" rather than left in silence. The forced state is
    /// the one rejection only announced with a label of its own, its reason being explained elsewhere.
    /// </remarks>
    private string? LiveText => HasErrorAriaLabel ? ErrorMessageAriaLabel
                                : ErrorMessageTemplate is not null ? BitStrings.Current.InvalidInput
                                : ErrorMessage.HasValue() ? ErrorMessage
                                : null;

    /// <summary>
    /// The ids the switch points aria-describedby at, in the order they are read.
    /// </summary>
    /// <remarks>
    /// What is not part of the name becomes a description instead, so a custom state text is still announced - after
    /// the name, where a changing value belongs. The visible description comes before the screen-reader-only one, in
    /// the order the two are read on the page. It is read on every render rather than with the state text, since the
    /// messages of the EditContext (<see cref="ShowValidationMessage"/>) come and go without a parameter or the value
    /// changing.
    /// </remarks>
    private string? DescribedBy
    {
        get
        {
            return JoinTokenLists(
                _stateText.HasValue() && _labelledById != _StateTextId ? _StateTextId : null,
                // A label stands in for the template on focus as well, which may well be a bare icon with no
                // text to describe the switch with at all. The forced state's label gives way to a message of
                // the EditContext on screen, which is the text the reader can see.
                HasErrorAriaLabel && (HasErrorMessage || ShownValidationMessage is null) ? _ErrorLabelId
                    : HasErrorLine ? _ErrorId
                    : null,
                HasDescription ? _DescriptionId : null,
                AriaDescription.HasValue() ? _AriaDescriptionId : null,
                AriaDescribedby.HasValue() ? AriaDescribedby : null);
        }
    }

    /// <summary>
    /// Whether the toggle is busy, from the <see cref="Loading"/> parameter or from
    /// <see cref="AutoLoading"/> having raised it around a change of its own.
    /// </summary>
    private bool IsLoading => Loading || _autoLoading;

    /// <summary>
    /// Whether the knob has something to hold - a glyph in either state, or a template - which is what
    /// decides its enlarged geometry.
    /// </summary>
    /// <remarks>
    /// The loading state is deliberately not part of it: a spinner is drawn to the size of whatever knob it
    /// lands in, so that turning a toggle busy never resizes it in front of the person waiting on it.
    /// </remarks>
    private bool HasThumbContent => ThumbTemplate is not null
                                 || OnIcon is not null || OnIconName.HasValue()
                                 || OffIcon is not null || OffIconName.HasValue();

    /// <summary>
    /// Whether the toggle currently accepts a change from the user.
    /// </summary>
    /// <remarks>
    /// A change that is still running its awaited callbacks also closes the toggle to further clicks, so a
    /// second click landing while the first one is in flight cannot start a competing change.
    /// </remarks>
    private bool IsInteractive => Disabled is false && ReadOnly is false && IsLoading is false && _isChanging is false;

    private BitIconInfo? GetStateIcon()
    {
        return CurrentValue
            ? BitIconInfo.From(OnIcon, OnIconName)
            : BitIconInfo.From(OffIcon, OffIconName);
    }

    private void HandleOnValueChanged(object? sender, EventArgs args)
    {
        SetStateText();

        ClassBuilder.Reset();
        StyleBuilder.Reset();
    }

    private Task HandleOnBlur(FocusEventArgs e) => OnBlur.InvokeAsync(e);

    private Task HandleOnFocus(FocusEventArgs e) => OnFocus.InvokeAsync(e);

    private Task HandleOnFocusIn(FocusEventArgs e) => OnFocusIn.InvokeAsync(e);

    private Task HandleOnFocusOut(FocusEventArgs e) => OnFocusOut.InvokeAsync(e);

    private async Task HandleOnClick(MouseEventArgs e)
    {
        if (IsInteractive is false) return;

        // Held for the whole handler rather than only around the change itself, so a click landing while an
        // awaited OnClick or OnChanging is still running is dropped instead of racing the change it precedes.
        await RunChangeAsync(async () =>
        {
            await OnClick.InvokeAsync(e);

            await ChangeValueAsync(CurrentValue is false);
        });
    }

    private async Task RunChangeAsync(Func<Task> change)
    {
        _isChanging = true;

        // read once, so the flag that is cleared in the end is the one that was raised in the
        // beginning even if the parameter is swapped while the change is still running
        var autoLoading = AutoLoading;

        if (autoLoading) SetAutoLoading(true);

        try
        {
            await change();
        }
        finally
        {
            _isChanging = false;

            // What the app made of the attempt is only known once its callbacks are done, so that is when it
            // is announced - and an error it still shows is said again even when it is the very message the
            // last attempt was refused with, which is a rejection all the same.
            var announced = SyncLiveRegion(_hasAttempted);

            _hasAttempted = false;

            if (autoLoading)
            {
                SetAutoLoading(false);
            }
            else if (announced && IsDisposed is false)
            {
                StateHasChanged();
            }
        }
    }

    private void SetAutoLoading(bool value)
    {
        if (_autoLoading == value) return;

        _autoLoading = value;

        ClassBuilder.Reset();

        // The spinner has to show up while the callbacks behind the change are still running rather than
        // after they are done, so the render is asked for here instead of being left to the handler.
        // Skipped once the toggle is gone, which an awaited callback leaves room for it to be by now.
        if (IsDisposed) return;

        StateHasChanged();
    }

    private async Task ChangeValueAsync(bool newValue)
    {
        if (Disabled || newValue == CurrentValue) return;

        // A Value passed one way with nothing to write back through dictates the state, so the change cannot
        // land at all. It is dropped here rather than deeper down, so a change that is going nowhere never
        // reaches OnChanging either - a veto callback should not be asked about a change that cannot happen.
        if (InvalidValueBinding()) return;

        _hasAttempted = true;

        if (OnChanging.HasDelegate)
        {
            var args = new BitToggleChangeArgs(newValue);

            await OnChanging.InvokeAsync(args);

            if (args.Cancel) return;
        }

        // Awaited rather than assigned through CurrentValue, whose setter starts the change without waiting
        // for it, so the callbacks of a change are done before the toggle opens up to the next one.
        await SetCurrentValueAsync(newValue);

        // A click is followed by a render of its own, but a change coming from ToggleAsync is not, and an
        // uncontrolled toggle has no binding to bring one about either - so the new state is asked for here.
        // Skipped once the toggle is gone, which an awaited OnChanging leaves room for it to be by now.
        if (IsDisposed) return;

        StateHasChanged();
    }

    /// <summary>
    /// Brings the live region in step with the message, announcing it only when it is not what was said last.
    /// </summary>
    /// <remarks>
    /// Nothing is announced while a change is in flight: the parameters may come and go several times as the
    /// callbacks of the change re-render the page, and only where they land once the change is over is its
    /// outcome. The text sits in a keyed element so every announcement replaces the element rather than only
    /// rewriting its text - the same message said twice would otherwise change nothing in the DOM, and a live
    /// region that did not change is one nothing is read out of.
    /// </remarks>
    /// <param name="reannounce">Says a message again even when it is the one that was said last.</param>
    /// <returns>Whether the live region has something new to render.</returns>
    private bool SyncLiveRegion(bool reannounce = false)
    {
        if (_isChanging) return false;

        var text = LiveText;

        if (text == _announcedLiveText && (reannounce is false || text is null)) return false;

        _announcedLiveText = text;
        _liveText = text;
        _liveTextId++;

        return true;
    }

    private void SetStateText()
    {
        var onText = OnText ?? Text;
        var offText = OffText ?? Text;

        _stateText = CurrentValue ? onText : offText;

        // The accessible name of a switch must not change along with its state, so it is taken from the
        // label. A toggle with no label of any kind falls back to its state text, but only when that text
        // is the same in both states - a text that reads "On" one moment and "Off" the next would rename
        // the switch every time it is flipped instead of naming it. An explicitly supplied id outranks all
        // of it, since it names the switch after something the page already shows.
        _labelledById = AriaLabelledby.HasValue()
                      ? AriaLabelledby
                      : AriaLabel.HasValue()
                        ? null
                        : HasLabel
                          ? _LabelId
                          : (_stateText.HasValue() && string.Equals(onText, offText, StringComparison.Ordinal)) ? _StateTextId : null;
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        OnValueChanged -= HandleOnValueChanged;

        await base.DisposeAsync(disposing);
    }
}
