using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// Text fields give people a way to enter and edit text. They’re used in forms, modal dialogs, tables, and other surfaces where text input is required.
/// </summary>
public partial class BitTextField : BitTextInputBase<string?>
{
    private int _charCount;
    private bool _hasText;
    private int _liveTextId;
    private string? _liveText;
    private string? _stateLiveText;
    private bool _hasFocus;
    private bool _jsSetup;
    private bool _ghostSetup;
    private bool _ghostSetupIsMultiline;
    private bool _multilineSetup;
    private bool _oldAutoHeight;
    private bool _oldPreventEnter;
    private bool _compositionSetup;
    private bool _compositionSetupIsMultiline;
    private bool _selectOnFocusSetup;
    private bool _selectOnFocusSetupIsMultiline;
    private bool _chromeFocusSetup;
    private bool _maskedChangeSetup;
    private MaskedText? _maskedText;
    private int? _oldRows;
    private int? _oldMaxRows;
    private BitSize? _oldSize;
    private string? _oldValue;
    private string? _oldGhostText;
    // The text the element last reported, which the browser side fitted the height to as it was typed.
    private string? _reportedText;
    private string? _oldValueForCount;
    private Func<string?, int>? _oldCountStrategy;
    private DotNetObjectReference<BitTextField>? _dotnetObj;
    private string? _inputMode;
    private bool _trimOnParse;
    private bool _isPasswordRevealed;
    private BitInputType? _elementType;
    private string _InputId => field ??= $"BitTextField-{UniqueId}-input";
    private string _LabelId => field ??= $"BitTextField-{UniqueId}-label";
    private string _CountId => field ??= $"BitTextField-{UniqueId}-count";
    private string _ErrorId => field ??= $"BitTextField-{UniqueId}-error";
    private string _ErrorLabelId => field ??= $"BitTextField-{UniqueId}-error-label";
    private string _inputType = string.Empty;
    private string _DescriptionId => field ??= $"BitTextField-{UniqueId}-description";
    private string _AriaDescriptionId => field ??= $"BitTextField-{UniqueId}-aria-description";



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the text field component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple text field
    /// components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitTextFieldParams.ParamName)]
    public BitTextFieldParams? CascadingParameters { get; set; }



    /// <summary>
    /// The general color of the text field used when focused.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-TextField-*</c> accent and focus color variables (and over
    /// <c>--bit-TextField-button-color</c> for the reveal password glyph and <c>--bit-TextField-spinner-color</c> for
    /// the busy spinner); left unset, the accent is primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Accent { get; set; }

    /// <summary>
    /// Detailed description of the input for the benefit of screen readers. It is rendered into a
    /// visually hidden element that the input references through its aria-describedby attribute, which
    /// is what lets a field carry an instruction that would be too long to show next to it.
    /// </summary>
    [Parameter] public string? AriaDescription { get; set; }

    /// <summary>
    /// Sets the autocapitalize html attribute of the input element, which tells the on-screen keyboard of a
    /// mobile device whether and how the typed text should be capitalized automatically.
    /// Accepted values are "off", "none", "on", "sentences", "words" and "characters".
    /// </summary>
    [Parameter] public string? AutoCapitalize { get; set; }

    /// <summary>
    /// Sets the autocorrect html attribute of the input element, which turns the automatic correction of
    /// the typed text on or off. Useful to turn off for identifiers, codes and other non-prose values.
    /// </summary>
    [Parameter] public bool? AutoCorrect { get; set; }

    /// <summary>
    /// Automatically adjust the height of the input in Multiline mode.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool AutoHeight { get; set; }

    /// <summary>
    /// The color kind of the text field background.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-TextField-background</c>; left unset, the background is the primary kind
    /// unless that variable says otherwise. <c>--bit-TextField-hover-background</c> still paints the hovered fill,
    /// since no kind has a hover fill of its own.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Background { get; set; }

    /// <summary>
    /// The color kind of the text field border.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-TextField-border-color</c> and <c>--bit-TextField-hover-border-color</c>;
    /// left unset, the border is the primary kind unless those variables say otherwise.
    /// <c>--bit-TextField-focus-border-color</c> still paints the focused frame, since no kind has a focus color of its own.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Border { get; set; }

    /// <summary>
    /// Whether to show the reveal password button for input type 'password'.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(SetElementType))]
    public bool CanRevealPassword { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitTextField.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitTextFieldClassStyles? Classes { get; set; }

    /// <summary>
    /// The aria-label of the clear button, which is what a screen reader announces for it since the button
    /// only holds an icon.
    /// </summary>
    [Parameter] public string? ClearButtonAriaLabel { get; set; }

    /// <summary>
    /// The icon to display inside the clear button.
    /// Takes precedence over <see cref="ClearButtonIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="ClearButtonIconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: ClearButtonIcon="BitIconInfo.Bi("x-circle-fill")"
    /// FontAwesome: ClearButtonIcon="BitIconInfo.Fa("solid xmark")"
    /// Custom CSS: ClearButtonIcon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? ClearButtonIcon { get; set; }

    /// <summary>
    /// The name of the clear button's icon from the built-in Fluent UI icon set.
    /// </summary>
    /// <remarks>
    /// For external icon libraries, use <see cref="ClearButtonIcon"/> instead.
    /// </remarks>
    [Parameter] public string? ClearButtonIconName { get; set; }

    /// <summary>
    /// The custom content of the clear button, which replaces its icon.
    /// </summary>
    [Parameter, Outranks(nameof(ClearButtonIcon))] public RenderFragment? ClearButtonTemplate { get; set; }

    /// <summary>
    /// What a screen reader announces once the field has been emptied - by the clear button or by
    /// <see cref="ClearAsync"/> - in place of the default "Cleared". Emptying a field moves nothing and
    /// says nothing on its own, so without it the one interaction that throws the whole value away is the
    /// one a screen reader user gets no confirmation of. Set it to an empty string to keep the clearing
    /// from being announced at all.
    /// </summary>
    [Parameter] public string? ClearedAnnouncement { get; set; }

    /// <summary>
    /// Empties the field when the Escape key is pressed in it, which is the keyboard counterpart of the
    /// clear button and what a filter or a search field is expected to do. It raises <see cref="OnClear"/>
    /// and is announced the same way a press on the button is, it leaves a read-only field and one bound one
    /// way (a Value with neither a ValueChanged nor an OnChange) alone, and it does not need
    /// <see cref="ShowClearButton"/>. A press that clears the field is taken by it, so a dialog, a modal, a
    /// panel or an overlay around the field stays open and closes on the next one; a press with nothing to
    /// clear, and one with Shift, Ctrl, Alt or Meta held, goes on to them as usual. <see cref="OnEscape"/> is
    /// still raised afterwards, so a handler of the app's own sees a field that is already empty. Escape keeps
    /// its own meaning while an input method editor is composing, where it cancels the candidate rather than
    /// the value, and while a <see cref="GhostText"/> suggestion is showing, where it rejects the suggestion and
    /// leaves the typed text alone. An Escape in a field that is already empty clears nothing and raises nothing.
    /// </summary>
    [Parameter] public bool ClearOnEscape { get; set; }

    /// <summary>
    /// Decides how the characters of the value are counted for the counter rendered by <see cref="ShowCount"/>.
    /// Leaving it unset counts the value the way the browser counts it against <see cref="MaxLength"/> - in
    /// UTF-16 code units - which makes an emoji count as two and a flag as four. A strategy of its own counts
    /// them the way the rest of the app does instead, for instance
    /// <c>v => new StringInfo(v ?? string.Empty).LengthInTextElements</c> to count what a reader actually sees.
    /// It only changes the number that is shown: the html maxlength attribute keeps holding the keyboard back
    /// at its own count.
    /// </summary>
    [Parameter] public Func<string?, int>? CountStrategy { get; set; }

    /// <summary>
    /// The custom content of the character counter, which receives the current number of characters and
    /// replaces the default "count/maxLength" text.
    /// </summary>
    [Parameter] public RenderFragment<int>? CountTemplate { get; set; }

    /// <summary>
    /// Description displayed below the text field to provide additional details about what text to enter.
    /// </summary>
    [Parameter] public string? Description { get; set; }

    /// <summary>
    /// Shows the custom description for text field.
    /// </summary>
    [Parameter] public RenderFragment? DescriptionTemplate { get; set; }

    /// <summary>
    /// Sets the enterkeyhint html attribute of the input element, which decides the label of the return key
    /// of an on-screen keyboard. Accepted values are "enter", "done", "go", "next", "previous", "search" and "send".
    /// </summary>
    [Parameter] public string? EnterKeyHint { get; set; }

    /// <summary>
    /// The message shown under the field when the value was rejected, which is what turns a red frame into
    /// something the user can act on. Setting it marks the field invalid on its own - the same look and the
    /// same aria-invalid attribute <see cref="Invalid"/> gives it - and the message is referenced by the
    /// input through its aria-describedby attribute and announced by the live region of the field, so it
    /// reaches a screen reader the moment it shows up rather than only on the next focus.
    /// </summary>
    /// <remarks>
    /// It is meant for a rejection the app itself knows about (a server response, a rule spanning two
    /// fields). A field inside an <c>EditForm</c> already gets its messages from the cascading EditContext,
    /// which <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while
    /// it is set - or the <c>ValidationMessage</c> component shows wherever the page puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the field the moment the
    /// rejection shows up - in place of the default "Invalid input" for a template, and only when it is set for
    /// the forced state, whose reason is usually explained (and announced) elsewhere - and the input references
    /// it through its aria-describedby attribute, so the same reason is read out on every later focus too.
    /// A plain <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a
    /// template switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the error message, which replaces the plain <see cref="ErrorMessage"/> text and
    /// marks the field invalid in the same way. It replaces the message for a screen reader as well: a template
    /// is free to render anything at all, so the live region announces <see cref="ErrorMessageAriaLabel"/> for
    /// it, or a bare "Invalid input" when that is not set.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Forces the text field fill 100% of its container width.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The ghost/suggestion text displayed inline after the current cursor position.
    /// Update this value from outside (e.g. from an AI or autocomplete suggestion) to show a faded
    /// inline suggestion. The user can accept it by pressing Tab or Enter, or clicking/touching the ghost text,
    /// and reject it with Escape, which then does nothing else: neither <see cref="ClearOnEscape"/>,
    /// <see cref="OnKeyDown"/> nor <see cref="OnEscape"/> hears it, the way a list that is open closes before
    /// anything around it reacts to the key. A rejected suggestion stays hidden until the field is typed into or
    /// a different one is set.
    /// </summary>
    [Parameter] public string? GhostText { get; set; }

    /// <summary>
    /// Gets or sets the icon for the reveal password button when password is shown using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="HidePasswordIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? HidePasswordIcon { get; set; }

    /// <summary>
    /// The icon name for the reveal password button when password is shown from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? HidePasswordIconName { get; set; }

    /// <summary>
    /// Gets or sets the icon to display using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="IconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: Icon="BitIconInfo.Bi("gear-fill")"
    /// FontAwesome: Icon="BitIconInfo.Fa("solid house")"
    /// Custom CSS: Icon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// The accessible name of the icon shown inside the text field. The icon is decorative and hidden from
    /// assistive technologies by default; setting this turns it into an image with a name, which is what an
    /// icon carrying a meaning of its own (a warning, a lock, a "saved" mark) needs.
    /// </summary>
    [Parameter] public string? IconAriaLabel { get; set; }

    /// <summary>
    /// The icon name for the icon shown inside the text field, at the end <see cref="IconPlacement"/> puts it
    /// at, from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// For external icon libraries, use <see cref="Icon"/> instead.
    /// </remarks>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// Which end of the field the icon sits at, inside the frame. The default is
    /// <see cref="BitPlacement.End"/>, past the clear and reveal buttons;
    /// <see cref="BitPlacement.Start"/> puts it in front of the input instead, which is where the glyph
    /// that says what a field is for - a magnifier, an envelope, a currency mark - belongs. It follows the
    /// reading direction rather than the screen, so it mirrors itself in a right-to-left page.
    /// </summary>
    [Parameter] public BitPlacement? IconPlacement { get; set; }

    /// <summary>
    /// The html title of the icon shown inside the text field, which the browser shows as its tooltip.
    /// It is only rendered while <see cref="OnIconClick"/> makes the icon a button, since a tooltip on a
    /// decorative mark says something only a pointer ever finds.
    /// </summary>
    [Parameter] public string? IconTitle { get; set; }

    /// <summary>
    /// Sets the inputmode html attribute of the input element.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(SetInputMode))]
    public BitInputMode? InputMode { get; set; }

    /// <summary>
    /// Marks the value of the field as invalid, which gives a value rejected by something other than the
    /// cascading EditContext - a server, a rule of the app, a validator of its own - the same look and the
    /// same aria-invalid attribute that a failing data annotation gives it. A field failing its own
    /// validation stays invalid regardless of this parameter. It says nothing more to a screen reader unless
    /// <see cref="ErrorMessageAriaLabel"/> gives it a reason to announce.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// Label displayed above the text field and read by screen readers.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? Label { get; set; }

    /// <summary>
    /// Where the label sits relative to the input. Leaving it unset keeps the layout each variant comes
    /// with: above the input in the default one, and next to it in the <see cref="Underlined"/> one.
    /// </summary>
    /// <remarks>
    /// Only Top, Bottom, Start and End are meaningful here; the physical pair and the two combined values
    /// leave the layout as it is with this unset.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? LabelPlacement { get; set; }

    /// <summary>
    /// Shows the custom label for text field.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// Shows a busy indicator inside the field, which is what tells the user that something is running
    /// against what was typed - a suggestion being fetched, a value being checked against a server.
    /// The field stays editable while it is on, so the typing is never interrupted by it.
    /// </summary>
    [Parameter] public bool Loading { get; set; }

    /// <summary>
    /// What a screen reader announces while <see cref="Loading"/> is on, in place of the default "Loading".
    /// It is announced whichever indicator is drawn, so a <see cref="LoadingTemplate"/> drawing a bare
    /// spinner of its own still tells an assistive technology that something is running.
    /// </summary>
    [Parameter] public string? LoadingAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the busy indicator, which replaces the default spinner.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// The pattern the text is laid out over as the user types: '#' takes a digit, 'A' a letter and '*' a letter or a
    /// digit, and every other character is a literal inserted for the user - "##/##/####" turns 12312025 into
    /// "12/31/2025". A backslash makes the character after it a literal (<c>\A</c> is the letter A itself). A character
    /// a slot does not take is dropped, and so is what is typed beyond the last slot. The caret stays on the character it
    /// was on as the literals move around it. Ignored in the <see cref="Multiline"/> mode.
    /// <para>
    /// The value is the formatted text, literals included, unless <see cref="MaskRawValue"/> is set.
    /// </para>
    /// </summary>
    [Parameter] public string? Mask { get; set; }

    /// <summary>
    /// Makes the value of a field with a <see cref="Mask"/> hold only the characters that went into its slots
    /// ("12312025") rather than the formatted text it shows ("12/31/2025"). A value set from outside is laid out over
    /// the mask either way.
    /// </summary>
    [Parameter] public bool MaskRawValue { get; set; }

    /// <summary>
    /// Specifies the maximum number of characters allowed in the input.
    /// A negative value (the default) removes the limit and renders no maxlength attribute.
    /// </summary>
    [Parameter] public int MaxLength { get; set; } = -1;

    /// <summary>
    /// The maximum number of rows the input grows to in the Multiline mode while <see cref="AutoHeight"/> is
    /// enabled. Beyond that height the input keeps its size and scrolls its content instead of pushing the
    /// rest of the page down. A null value (the default) lets the input grow indefinitely.
    /// </summary>
    [Parameter] public int? MaxRows { get; set; }

    /// <summary>
    /// Specifies the minimum number of characters the input accepts, which is what the browser validates
    /// the value against before the form is submitted.
    /// A negative value (the default) removes the constraint and renders no minlength attribute.
    /// </summary>
    [Parameter] public int MinLength { get; set; } = -1;

    /// <summary>
    /// Whether or not the text field is a Multiline text field.
    /// </summary>
    /// <remarks>
    /// It only applies to the plain text types: a <see cref="Type"/> of password, number, email, tel, url or
    /// search has a behavior of its own that a textarea cannot provide, so those keep rendering an input.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Multiline { get; set; }

    /// <summary>
    /// Removes the border of the text input.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoBorder { get; set; }

    /// <summary>
    /// Callback for when the input loses focus. Unlike <see cref="OnFocusOut"/> it does not bubble, so it
    /// is the one to use when only the input itself losing focus is of interest.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnBlur { get; set; }

    /// <summary>
    /// Callback executed when the text field is emptied - by the clear button, by the Escape key under
    /// <see cref="ClearOnEscape"/> or by <see cref="ClearAsync"/>. It is only raised when there was something to
    /// clear and the field did end up empty: an empty field, or a Value bound without a way to report the change,
    /// raises nothing.
    /// </summary>
    [Parameter] public EventCallback OnClear { get; set; }

    /// <summary>
    /// Callback for when the input clicked.
    /// </summary>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>
    /// Callback for when the Enter key is pressed while input has focus. It is raised after the typed text has been
    /// committed, so the bound value it observes is already the one the user just entered. An Enter that breaks the line of
    /// a <see cref="Multiline"/> field (without <see cref="PreventEnter"/>, or with Shift held) goes on with the edit and
    /// commits nothing. It is not raised while an input method editor is composing, where Enter commits the candidate
    /// rather than the value.
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnEnter { get; set; }

    /// <summary>
    /// Callback for when the Escape key is pressed while input has focus. It is not raised while an input
    /// method editor is composing, where Escape cancels the candidate rather than the editing.
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnEscape { get; set; }

    /// <summary>
    /// Callback for when the input receives focus. Unlike <see cref="OnFocusIn"/> it does not bubble, so it
    /// is the one to use when only the input itself receiving focus is of interest.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocus { get; set; }

    /// <summary>
    /// Callback for when focus moves into the input or any of its descendants, since unlike
    /// <see cref="OnFocus"/> it bubbles.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusIn { get; set; }

    /// <summary>
    /// Callback for when focus moves out of the input or any of its descendants, since unlike
    /// <see cref="OnBlur"/> it bubbles.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusOut { get; set; }

    /// <summary>
    /// Callback invoked when the ghost text is accepted via Tab, Enter, or click/touch.
    /// The accepted ghost text string is passed as the argument.
    /// Use this to clear or update the GhostText parameter after acceptance.
    /// </summary>
    [Parameter] public EventCallback<string?> OnGhostTextAccepted { get; set; }

    /// <summary>
    /// Callback for when the icon inside the field is clicked, which is what turns the icon into an action -
    /// opening a picker, copying the value, running a search - instead of a mark that only says what the
    /// field is for. Giving it a handler renders the icon as a real button: it takes a tab stop, answers
    /// Enter and Space, draws a focus ring of its own and is named by <see cref="IconAriaLabel"/>, so give
    /// that one a value whenever this one has a handler - without it the button falls back to
    /// <see cref="IconTitle"/>, then to the <see cref="IconName"/>, then to a generic "Field action". Without a
    /// handler the icon stays a decorative glyph that puts the caret in the input.
    /// </summary>
    [Parameter] public EventCallback<MouseEventArgs> OnIconClick { get; set; }

    /// <summary>
    /// Callback for every input event of the input element, which is what lets a field watch the text as it
    /// is typed - a strength meter, a live preview, a character-by-character filter - without having to turn
    /// <see cref="BitTextInputBase{TValue}.Immediate"/> on and commit the value along with it. It is raised
    /// before the value is committed and is not held back by <see cref="BitTextInputBase{TValue}.DebounceTime"/>
    /// or <see cref="BitTextInputBase{TValue}.ThrottleTime"/>, and it is not raised for the half-composed text
    /// of an input method editor.
    /// </summary>
    [Parameter] public EventCallback<ChangeEventArgs> OnInput { get; set; }

    /// <summary>
    /// Callback for when a keyboard key is pressed
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }

    /// <summary>
    /// Callback for When a keyboard key is released
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnKeyUp { get; set; }

    /// <summary>
    /// Sets the pattern html attribute of the input element, which is the regular expression the value is
    /// checked against by the browser before the form is submitted.
    /// </summary>
    [Parameter] public string? Pattern { get; set; }

    /// <summary>
    /// Enables permanent ghost mode that forces the scrollbar-gutter to always be present, preventing layout shift of the ghost text rendering.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool PermanentGhost { get; set; }

    /// <summary>
    /// Input placeholder text.
    /// </summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>
    /// Prefix displayed before the text field contents. This is not included in the value.
    /// Ensure a descriptive label is present to assist screen readers, as the value does not include the prefix.
    /// </summary>
    [Parameter] public string? Prefix { get; set; }

    /// <summary>
    /// Shows the custom prefix for text field.
    /// </summary>
    [Parameter, ResetClassBuilder] public RenderFragment? PrefixTemplate { get; set; }

    /// <summary>
    /// Prevents the enter to add new line character into the input in the Multiline mode.
    /// </summary>
    [Parameter] public bool PreventEnter { get; set; }

    /// <summary>
    /// For multiline text fields, whether or not the field is resizable.
    /// </summary>
    /// <remarks>
    /// Vertically only: the grip of a textarea resizes the element itself, and a width dragged past the frame
    /// around it leaves the input hanging out of its own field. <see cref="AutoHeight"/> takes the grip away
    /// again, since the height is then the content's to decide.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Resizable { get; set; }

    /// <summary>
    /// Aria label for the reveal password button. It stays the same in both states on purpose: the pressed
    /// state of the button is what tells a screen reader whether the password is currently revealed, and
    /// swapping the label along with it is known to be announced inconsistently.
    /// </summary>
    [Parameter] public string? RevealPasswordAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon for the reveal password button when password is hidden using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="RevealPasswordIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? RevealPasswordIcon { get; set; }

    /// <summary>
    /// The icon name for the reveal password button when password is hidden from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? RevealPasswordIconName { get; set; }

    /// <summary>
    /// The custom content of the reveal password button, which receives whether the password is currently
    /// revealed and replaces the default icon.
    /// </summary>
    [Parameter, Outranks(nameof(RevealPasswordIcon)), Outranks(nameof(HidePasswordIcon))] public RenderFragment<bool>? RevealPasswordTemplate { get; set; }

    /// <summary>
    /// For multiline text, Number of rows.
    /// </summary>
    [Parameter] public int? Rows { get; set; }

    /// <summary>
    /// Selects the whole value when the input receives focus, so that the next keystroke replaces it.
    /// It is what a field holding a value the user is expected to overwrite rather than edit - a search
    /// term, a quantity, a generated code - usually wants. It covers a click as well as a tab, and a
    /// read-only field too, where selecting the value is exactly what makes it easy to copy.
    /// </summary>
    [Parameter] public bool SelectOnFocus { get; set; }

    /// <summary>
    /// Whether to show the clear button when the text field has a value.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool ShowClearButton { get; set; }

    /// <summary>
    /// Shows the number of characters that were typed under the text field, followed by the
    /// <see cref="MaxLength"/> when one is set.
    /// </summary>
    [Parameter] public bool ShowCount { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations, or
    /// of any other validator of the form - under the text field, where <see cref="ErrorMessage"/> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside the field. The input references them
    /// through its aria-describedby attribute, so they are read out whenever it takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through the live region of the field: a submit
    /// validates every field of the form at once, and a message from each of them read out in a row would bury the
    /// form under its own errors - the field that takes the focus says what is wrong with it. A field that validates
    /// nothing (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the text field.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-TextField-*</c> size variables (minimum height, font sizes, line height,
    /// icon size, spinner size, button width); left unset, the field is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Sets the spellcheck html attribute of the input element, which turns the spell checking of the
    /// browser on or off for this input.
    /// </summary>
    [Parameter] public bool? SpellCheck { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitTextField.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitTextFieldClassStyles? Styles { get; set; }

    /// <summary>
    /// Suffix displayed after the text field contents. This is not included in the value.
    /// Ensure a descriptive label is present to assist screen readers, as the value does not include the suffix.
    /// </summary>
    [Parameter] public string? Suffix { get; set; }

    /// <summary>
    /// Shows the custom suffix for text field.
    /// </summary>
    [Parameter, ResetClassBuilder] public RenderFragment? SuffixTemplate { get; set; }

    /// <summary>
    /// A more descriptive title of the text field, shown by the browser as its tooltip.
    /// </summary>
    /// <remarks>
    /// It is written on the frame, so the tooltip also covers the affixes and the icon around the input, and
    /// on the input itself, so it reaches a keyboard and an assistive technology - a title on a div is shown
    /// on hover and nothing else.
    /// </remarks>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// Specifies whether to remove any leading or trailing whitespace from the value.
    /// The trimming happens when the edit is finished (the input reports a change, or Enter commits the text for
    /// <see cref="OnEnter"/>), which is what lets a space still be typed in the middle of a word while
    /// <see cref="BitTextInputBase{TValue}.Immediate"/> is enabled.
    /// </summary>
    [Parameter] public bool Trim { get; set; }

    /// <summary>
    /// Input type.
    /// </summary>
    [Parameter, ResetClassBuilder]
    [CallOnSet(nameof(SetElementType))]
    public BitInputType? Type { get; set; }

    /// <summary>
    /// Whether or not the text field is underlined.
    /// </summary>
    /// <remarks>
    /// The label sits on the row of the input, takes at most half of it and is cut short with an ellipsis when
    /// it is longer, with the whole text offered as its tooltip; a <see cref="LabelPlacement"/> of Top, Bottom,
    /// Start or End moves it off that row and lets it wrap again.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Underlined { get; set; }

    /// <summary>
    /// Sets the wrap html attribute of the textarea rendered in the <see cref="Multiline"/> mode, which decides
    /// how the text is wrapped and whether the breaks the wrapping adds travel with the value when a form is
    /// submitted. Accepted values are "soft" (what a browser does on its own), "hard" and "off", the last of
    /// which turns the wrapping off entirely and scrolls long lines sideways instead - what a field holding
    /// code or log lines wants.
    /// </summary>
    [Parameter] public string? Wrap { get; set; }



    /// <summary>
    /// Called by JavaScript when the ghost text is accepted.
    /// </summary>
    [JSInvokable("OnGhostTextAccepted")]
    public async Task _NotifyGhostTextAccepted(string? acceptedText)
    {
        if (IsDisposing || Disabled || ReadOnly) return;

        await OnGhostTextAccepted.InvokeAsync(acceptedText);
    }



    /// <summary>
    /// Empties the text field and raises <see cref="OnClear"/>, exactly as the clear button does (without
    /// requiring <see cref="ShowClearButton"/>, since there is no button involved). It does nothing while
    /// the field is disabled or read-only.
    /// </summary>
    public Task ClearAsync() => InvokeAsync(async () =>
    {
        if (Disabled || ReadOnly) return;

        var cleared = await ClearValue();

        // Unlike the clear button, this call does not arrive through an event handler, so nothing
        // re-renders the component on its own.
        StateHasChanged();

        if (cleared)
        {
            await OnClear.InvokeAsync();
        }
    });

    /// <summary>
    /// Selects the whole value of the input, the programmatic counterpart of <see cref="SelectOnFocus"/>.
    /// </summary>
    public ValueTask SelectAsync() => _js.BitUtilsSelectText(InputElement);

    /// <summary>
    /// Selects the text between the two given positions, or moves the caret when they are equal. A null
    /// start counts from the beginning of the value and a null end runs to its very end, and both are
    /// clamped to the length of the value.
    /// </summary>
    /// <param name="start">The index the selection starts at.</param>
    /// <param name="end">The index the selection ends at.</param>
    public ValueTask SelectRangeAsync(int? start, int? end) => _js.BitTextFieldSetSelectionRange(InputElement, start, end);

    /// <summary>
    /// Toggles the revealed state of the value while the type of the input is password and
    /// <see cref="CanRevealPassword"/> is enabled.
    /// </summary>
    public void ToggleRevealPassword()
    {
        // Like ClearAsync, this one can be called from anywhere, so the state and the re-render it asks
        // for are handed to the renderer instead of being touched on whatever thread the caller is on.
        _ = InvokeAsync(RevealPassword);
    }

    private void RevealPassword()
    {
        if (Type is not BitInputType.Password || CanRevealPassword is false) return;

        _isPasswordRevealed = _isPasswordRevealed is false;
        SetElementType();
        StateHasChanged();
    }



    protected override string RootElementClass => "bit-tfl";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        if (IsMultilineElement)
        {
            parts.Add($"bit-tfl-{(Resizable ? "mln" : "mlf")}");
        }

        parts.Add(IsMultilineElement && AutoHeight, "bit-tfl-mla");

        parts.Add(Disabled is false && Required, "bit-tfl-req");

        parts.Add(Underlined, "bit-tfl-und");

        parts.Add(NoBorder, "bit-tfl-nbd");

        parts.Add(ReadOnly, "bit-tfl-rdl");

        parts.Add(_hasFocus, "bit-tfl-fcs");

        if (_hasFocus)
        {
            parts.Add(Classes?.Focused);
        }

        parts.Add(Disabled is false && Required && HasLabel is false, "bit-tfl-rnl");

        // Leaving the position unset renders no class at all, so each variant keeps the layout it comes
        // with instead of every field suddenly being laid out by the same rule.
        parts.Add(LabelPlacement switch
        {
            BitPlacement.Top => "bit-tfl-ltp",
            BitPlacement.Bottom => "bit-tfl-lbt",
            BitPlacement.Start => "bit-tfl-lst",
            BitPlacement.End => "bit-tfl-led",
            _ => string.Empty
        });

        // A search input of its own draws a clear affordance in WebKit browsers, which would sit right
        // next to the one of the component; the class is what lets the stylesheet take the native one away.
        parts.Add(ShowClearButton, "bit-tfl-clb");

        parts.Add(FullWidth, "bit-tfl-fwd");

        parts.Add(PermanentGhost, "bit-tfl-pgt");

        // The parts at an end of the frame take its corners only while nothing else sits beyond them, which the
        // stylesheet reads off their position - except for a template, which may leave nothing but text there, and
        // text is a thing no selector can see. These classes are what tell it that a template holds that end.
        parts.Add(PrefixTemplate is not null, "bit-tfl-ptm");

        parts.Add(SuffixTemplate is not null, "bit-tfl-stm");

        // Size, Accent, Background and Border publish nothing while they are unset, which is what lets the stylesheet
        // tell a default from a choice: the public --bit-TextField-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Size(Size, "bit-tfl"));

        parts.Add(BitCssClasses.Color(Accent, "bit-tfl"));

        parts.Add(Background switch
        {
            BitColorKind.Primary => "bit-tfl-bpr",
            BitColorKind.Secondary => "bit-tfl-bse",
            BitColorKind.Tertiary => "bit-tfl-btr",
            BitColorKind.Transparent => "bit-tfl-btn",
            _ => string.Empty
        });

        parts.Add(Border switch
        {
            BitColorKind.Primary => "bit-tfl-brp",
            BitColorKind.Secondary => "bit-tfl-brs",
            BitColorKind.Tertiary => "bit-tfl-brt",
            BitColorKind.Transparent => "bit-tfl-brn",
            _ => string.Empty
        });
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (_hasFocus)
        {
            parts.Add(Styles?.Focused);
        }
    }

    protected override async Task OnInitializedAsync()
    {
        // The CallOnSet handler of the Type parameter only runs when the parameter is actually assigned,
        // so the element type has to be resolved here as well for the default (unset) case.
        SetElementType();

        SetDefaultValue();

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        // The cascade is read first so that everything below - the counter, the element type, the classes -
        // is computed from the parameters the field ends up with rather than from the ones it was written with.
        CascadingParameters?.UpdateParameters(this);

        // A value that moved without the field moving it - the page emptying it after a send, say - is what the
        // input shows from then on, whatever had been typed into it before - but for the value the latest of the field's
        // own commits wrote, handed back by the binding while the commits run, which is left to the commit to settle
        // (see IsOwnCommitEcho): a field that commits something other than the text typed (a mask lays it out) must not
        // take that for the page moving the value.
        if (IsOwnCommitEcho is false)
        {
            ReleaseTypedTextIfMoved(Value);
        }

        // The counter follows what the input reports while the user types, which is what keeps it live even
        // when Immediate is off. It is only re-synced from the Value when the Value itself changes, or when
        // the way the characters are counted does.
        if (_oldValueForCount != Value || _oldCountStrategy != CountStrategy)
        {
            _oldValueForCount = Value;
            _oldCountStrategy = CountStrategy;

            // What the input shows: the text typed into it while it is held, the value otherwise.
            var shown = TypedText is { Length: > 0 } held && ActiveMask is { } shownMask ? ApplyMask(held, shownMask) : TypedText ?? Value;
            _hasText = string.IsNullOrEmpty(shown) is false;
            _charCount = CountOf(shown);
        }

        SyncLiveRegion();

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            _oldValue = Value;

            RememberAutoHeightInputs();
        }

        // Every one of the JavaScript features below can be turned on and off at any point in the life of
        // the component, and the element they attach to is swapped between an input and a textarea by the
        // Multiline mode, so each of them is re-wired whenever what it depends on moves rather than only
        // on the first render.
        var isMultiline = IsMultilineElement;

        await SetupMultiline(isMultiline);

        await SetupGhostText(isMultiline);

        await SetupComposition(isMultiline);

        await SetupSelectOnFocus(isMultiline);

        await SetupChromeFocus();

        await SetupMaskedChange();

        // The height the content needs follows more than the text itself: the row floor, the row ceiling and
        // the size of the field all move it, and none of them raises an input event the browser side listens
        // for, so each of them is measured again from here. Typed text the browser side has fitted already.
        var isValueChanged = _oldValue != Value;
        var isValueTyped = isValueChanged && _reportedText is not null && string.Equals(Value, _reportedText, StringComparison.Ordinal);

        if (isValueChanged) _reportedText = null;

        if (firstRender is false && isMultiline && AutoHeight && ((isValueChanged && isValueTyped is false) || AutoHeightInputsChanged))
        {
            RememberAutoHeightInputs();
            await _js.BitTextFieldAdjustHeight(UniqueId, InputElement, MaxRows);
        }

        _oldValue = Value;
    }

    private bool AutoHeightInputsChanged => _oldRows != Rows || _oldMaxRows != MaxRows || _oldSize != Size;

    private void RememberAutoHeightInputs()
    {
        _oldRows = Rows;
        _oldSize = Size;
        _oldMaxRows = MaxRows;
    }

    private async Task SetupMultiline(bool isMultiline)
    {
        if (isMultiline is false)
        {
            if (_multilineSetup is false) return;

            _multilineSetup = false;
            await _js.BitTextFieldDisposeFeature(UniqueId, "multiline");
            return;
        }

        // The two behaviors of the textarea are wired as listeners, so a change of either of them has to
        // reach the element instead of only being read once at the setup time.
        if (_multilineSetup && AutoHeight == _oldAutoHeight && PreventEnter == _oldPreventEnter) return;

        _jsSetup = true;
        _multilineSetup = true;
        _oldAutoHeight = AutoHeight;
        _oldPreventEnter = PreventEnter;

        await _js.BitTextFieldSetupMultilineInput(UniqueId, InputElement, AutoHeight, PreventEnter, MaxRows);

        if (AutoHeight)
        {
            // An input that is rendered with a value already in it has to be measured once, otherwise it
            // stays one row tall until the first keystroke.
            RememberAutoHeightInputs();
            await _js.BitTextFieldAdjustHeight(UniqueId, InputElement, MaxRows);
        }
    }

    private async Task SetupGhostText(bool isMultiline)
    {
        // The ghost text machinery attaches a handful of listeners to the input, so it is only wired up
        // once a suggestion actually shows up instead of on every text field of an app.
        if (GhostText.HasValue() && (_ghostSetup is false || _ghostSetupIsMultiline != isMultiline))
        {
            _jsSetup = true;
            _ghostSetup = true;
            _ghostSetupIsMultiline = isMultiline;
            _dotnetObj ??= DotNetObjectReference.Create(this);
            await _js.BitTextFieldSetupGhostText(UniqueId, InputElement, _dotnetObj);
            _oldGhostText = null;
        }

        // A suggestion that is being shown is pushed again on every render, which is what shows it for the text a render
        // brought. The browser side hides it as a key goes down and puts it back itself once the key is up.
        if (_ghostSetup && (GhostText.HasValue() || GhostText != _oldGhostText || _oldValue != Value))
        {
            _oldGhostText = GhostText;
            await _js.BitTextFieldSetGhostText(UniqueId, GhostText ?? string.Empty);
        }
    }

    private async Task SetupComposition(bool isMultiline)
    {
        // The guard only earns its listeners on a field that an input method editor can actually disturb:
        // one that reports every keystroke, or one that gives Enter or Escape a meaning of its own.
        if (NeedsCompositionGuard is false)
        {
            if (_compositionSetup is false) return;

            _compositionSetup = false;
            await _js.BitTextFieldDisposeFeature(UniqueId, "composition");
            return;
        }

        if (_compositionSetup && _compositionSetupIsMultiline == isMultiline) return;

        _jsSetup = true;
        _compositionSetup = true;
        _compositionSetupIsMultiline = isMultiline;

        await _js.BitTextFieldSetupComposition(UniqueId, InputElement);
    }

    private async Task SetupSelectOnFocus(bool isMultiline)
    {
        if (SelectOnFocus is false)
        {
            if (_selectOnFocusSetup is false) return;

            _selectOnFocusSetup = false;
            await _js.BitTextFieldDisposeFeature(UniqueId, "selectOnFocus");
            return;
        }

        if (_selectOnFocusSetup && _selectOnFocusSetupIsMultiline == isMultiline) return;

        _jsSetup = true;
        _selectOnFocusSetup = true;
        _selectOnFocusSetupIsMultiline = isMultiline;

        await _js.BitTextFieldSetupSelectOnFocus(UniqueId, InputElement);
    }

    // The listener sits on the root, which never changes, so it is only wired once the field draws any chrome
    // a press can land on, and taken away again when the last of it goes.
    private async Task SetupChromeFocus()
    {
        if (HasChrome == _chromeFocusSetup) return;

        _chromeFocusSetup = HasChrome;

        if (_chromeFocusSetup)
        {
            _jsSetup = true;
            await _js.BitTextFieldSetupChromeFocus(UniqueId, RootElement);
        }
        else
        {
            await _js.BitTextFieldDisposeFeature(UniqueId, "chromeFocus");
        }
    }

    // A masked field's layout is written into the input by a script, after which WebKit raises no change as the field
    // loses the focus; the script raises the one it owed (TextField.setupMaskedChange). Wired before the field is typed
    // into, so the text it compares with is known from the first focus on. A masked field is never multiline (see
    // ActiveMask), so a switch to multiline takes the listeners away with the input, and one back wires the new input.
    private async Task SetupMaskedChange()
    {
        var masked = ActiveMask is not null;

        if (masked == _maskedChangeSetup) return;

        _maskedChangeSetup = masked;

        if (masked)
        {
            _jsSetup = true;
            await _js.BitTextFieldSetupMaskedChange(UniqueId, InputElement);
        }
        else
        {
            await _js.BitTextFieldDisposeFeature(UniqueId, "maskedChange");
        }
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out string? result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        result = _trimOnParse ? value?.Trim() : value;

        // The text of a masked field is committed laid out over the mask, or as the characters of its slots alone.
        if (ActiveMask is { } mask && string.IsNullOrEmpty(result) is false)
        {
            var masked = ApplyMask(result, mask);
            result = MaskRawValue ? BitMask.Strip(masked, mask, BitMask.TextTokens, BitMask.Escape) : masked;
        }

        parsingErrorMessage = null;
        return true;
    }

    // A value is shown laid out over the mask whichever way it came: formatted, raw, or set from outside half formatted.
    // Every render reads it (ElementValue), so the layout of the last value is kept for the renders of the same value.
    protected override string? FormatValueAsString(string? value)
    {
        if (ActiveMask is not { } mask || string.IsNullOrEmpty(value)) return value;

        var last = _maskedText ??= new();

        if (last.Text is null
            || string.Equals(value, last.Value, StringComparison.Ordinal) is false
            || string.Equals(mask, last.Mask, StringComparison.Ordinal) is false)
        {
            last.Value = value;
            last.Mask = mask;
            last.Text = ApplyMask(value, mask);
        }

        return last.Text;
    }

    // The mask the field formats with: a multiline field has none, since a mask lays out a single line.
    private string? ActiveMask => Multiline || Mask.HasNoValue() ? null : Mask;

    // Lays a text out over the mask, peeling off whatever layout it already carries first: the same text formatted
    // again is what typing into a masked field does on every keystroke.
    private static string ApplyMask(string text, string mask)
        => BitMask.Apply(BitMask.Strip(text, mask, BitMask.TextTokens, BitMask.Escape), mask, BitMask.TextTokens, appendOverflow: false, BitMask.Escape);

    // What the value attribute of the input is rendered with: the text typed into it while the value has not caught
    // up with that text - Immediate off, a debounce or a throttle still running, a binding that refuses it - and the
    // value itself otherwise (see TypedText).
    private string? ElementValue => TypedText ?? CurrentValueAsString;

    // The input event is bound rather than only handled for what the binding does before the handler runs: the
    // renderer writes the text the event carries into the value attribute of the last render, so the render that
    // follows finds no difference and leaves the element alone. Next to a plain handler, every render in reply to a
    // keystroke wrote the text of that keystroke back into the element, which by then often holds the keys typed
    // since, and fast typing lost them.
    private async Task HandleOnElementInput(string? text)
    {
        // What the input holds from here on, as far as a render knows: the text the event carried, so a render writes
        // nothing into it (see ElementValue).
        var edit = RecordTypedText(text, Value);

        if (await IsTypedTextStale(CurrentValue, () => _js.BitUtilsGetProperty(InputElement, "value")))
        {
            if (IsTypedTextCommitted) UpdateCharCount(CurrentValueAsString);
            return;
        }

        // A masked field lays each keystroke out at once, and writes the layout into the input through a script that keeps
        // the caret on the character it was on - never through a render, which would park the caret at the end - and only
        // into an input that still holds the text the event carried: one typed into since holds a newer text, whose own
        // input event lays it out.
        if (ActiveMask is { } mask && string.IsNullOrEmpty(text) is false)
        {
            var masked = ApplyMask(text, mask);

            if (masked != text)
            {
                try
                {
                    await _js.BitTextFieldSetMaskedValue(InputElement, masked, text, mask);
                }
                catch (JSException) { } // the element might not be ready yet

                if (IsEditToCommit(edit) is false) return;

                text = masked;
            }
        }

        await HandleOnStringValueInputAsync(new BitTypedEventArgs { Value = text, Edit = edit });
    }

    protected override async Task HandleOnStringValueChangeAsync(ChangeEventArgs e)
    {
        // The value the commit writes is handed straight back by the binding while it runs, which OnParametersSet leaves
        // to this to settle (see IsOwnCommitEcho).
        _reportedText = e.Value?.ToString();

        await base.HandleOnStringValueChangeAsync(e);

        // Once the value holds the typed text the input shows the value again; until then the value this commit
        // ended up with is the field's own doing, not a change from the page (see OnParametersSet).
        SettleTypedText(Value, CurrentValueAsString);
    }

    protected override async Task HandleOnStringValueInputAsync(ChangeEventArgs e)
    {
        if (Disabled || ReadOnly) return;

        UpdateCharCount(e.Value?.ToString());

        // The callback is raised before the base class hands the event to the rate limiter, so a field
        // watching what is typed hears every keystroke even while the value itself is debounced.
        var onInput = OnInput.InvokeAsync(e);
        var isWaitedFor = onInput.IsCompleted is false;

        await onInput;

        // Committed meanwhile, by an Enter say, or let go of along with the value moving.
        if (isWaitedFor && e is BitTypedEventArgs { Edit: var edit } && IsEditToCommit(edit) is false) return;

        await base.HandleOnStringValueInputAsync(e);
    }

    // The counter and the clear button both follow what the input reports rather than the bound value, which
    // is what keeps them right on a field that only commits its value when it loses focus: a clear button
    // that shows up a whole blur after the first character would be of no use.
    // Whether the input holds anything is tracked whatever is shown, since it is also what tells a clearing
    // that there is something to clear; only the re-render is kept for the fields that draw either of them, or
    // that claim the Escape which clears it (EscapeClaim).
    private void UpdateCharCount(string? text)
    {
        var hasText = string.IsNullOrEmpty(text) is false;
        var count = ShowCount ? CountOf(text) : _charCount;

        if (hasText == _hasText && count == _charCount) return;

        _hasText = hasText;
        _charCount = count;

        if (ShowCount || ShowClearButton || ClearOnEscape)
        {
            StateHasChanged();
        }
    }

    private int CountOf(string? text) => CountStrategy is null ? (text?.Length ?? 0) : CountStrategy(text);



    private bool HasIcon => Icon is not null || IconName.HasValue();

    private bool HasLabel => Label.HasValue() || LabelTemplate is not null;

    // The underlined variant keeps its label on the one row it shares with the input and cuts a long one short
    // with an ellipsis, so the whole text is offered as a tooltip there. A LabelPlacement that moves the label
    // off that row lets it wrap again, and so needs none.
    private string? LabelTitle => Underlined && LabelPlacement is not (BitPlacement.Top or BitPlacement.Bottom or BitPlacement.Start or BitPlacement.End)
                                    ? Label
                                    : null;

    // What a press inside the frame can land on besides the input and its buttons. The templates are left out:
    // what they render is the consumer's own, and may well be meant to answer a press itself.
    private bool HasChrome => (PrefixTemplate is null && Prefix.HasValue())
                              || (SuffixTemplate is null && Suffix.HasValue())
                              || Loading
                              || (HasIcon && OnIconClick.HasDelegate is false);

    private bool HasDescription => Description.HasValue() || DescriptionTemplate is not null;

    private bool HasErrorMessage => ErrorMessage.HasValue() || ErrorMessageTemplate is not null;

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app
    // has no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && HasErrorMessage is false ? FieldValidationMessage : null;

    // Whether the error line under the field is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => HasErrorMessage || ShownValidationMessage is not null;

    // A message saying what is wrong with the value is a rejection of it, so it marks the field the same way
    // the forced state does instead of drawing a red line under a field that still looks accepted.
    protected override bool HasError => Invalid || HasErrorMessage;

    // Whether ErrorMessageAriaLabel speaks for the rejection on screen: a template, which wins over a plain
    // message (see the markup) and is free to render anything at all, or the forced state without a message.
    // A whitespace label is no label - announcing it would leave the field sounding accepted.
    private bool HasErrorAriaLabel => ErrorMessageAriaLabel.HasValue()
                                      && (ErrorMessageTemplate is not null || (Invalid && ErrorMessage.HasNoValue()));

    // What the live region says of the rejection, always matching what is on screen: a plain message is its own
    // text, while a template has none on this side of the DOM, so it is announced as "Invalid input" rather than
    // left in silence. The forced state is the one rejection only announced with a label of its own, its reason
    // being explained - and announced - elsewhere.
    private string? ErrorLiveText => HasErrorAriaLabel ? ErrorMessageAriaLabel
                                     : ErrorMessageTemplate is not null ? BitStrings.Current.InvalidInput
                                     : ErrorMessage.HasValue() ? ErrorMessage
                                     : null;

    // The textarea is only rendered for the plain text types: every other type has a behavior of its own
    // (a password mask, a number spinner, ...) that a textarea cannot provide.
    private bool IsMultilineElement => Multiline && Type is null or BitInputType.Text;

    // Whether the input currently holds anything is what decides this rather than the bound value, so the
    // button is there from the first keystroke even on a field that only commits on blur. It is deliberately
    // not read off the counter: a counting strategy of its own is free to report a zero for a value that is
    // not empty - one counting words, say - and a field holding text would otherwise lose its clear button.
    private bool ShowClear => ShowClearButton && _hasText;

    // Whether a plain Escape clears the field (see ClearValue), the one rule HandleOnKeyDown and EscapeClaim both
    // go by: never in a read-only field, nor in one bound one way, whose value refuses the empty one.
    private bool ClearsOnEscape => ClearOnEscape && Disabled is false && ReadOnly is false && InvalidValueBinding() is false;

    // When ClearOnEscape clears the field, written onto the input for Utils.claimEscape: read off the same state
    // ClearValue decides on - a value, or the text the input has reported on its way to one - so the key is
    // claimed exactly when the press clears something.
    private string? EscapeClaim => ClearsOnEscape && (_hasText || string.IsNullOrEmpty(CurrentValueAsString) is false)
                                    ? "claim"
                                    : null;

    private bool NeedsCompositionGuard => Immediate
                                          || ClearOnEscape
                                          || OnInput.HasDelegate
                                          || OnEnter.HasDelegate
                                          || OnEscape.HasDelegate;

    // A value above the limit can only arrive from the code rather than from the keyboard, which the
    // maxlength attribute holds back, so the counter says so instead of quietly reading a number above the
    // limit right next to it.
    private string CountClass => MaxLength >= 0 && _charCount > MaxLength
                                    ? "bit-tfl-cnt bit-tfl-cno"
                                    : "bit-tfl-cnt";

    private string? DescribedBy
    {
        get
        {
            // The counter is only pointed at when it carries the limit, so a screen reader learns how much
            // room is left instead of hearing a bare number on every focus.
            var hasCount = ShowCount && MaxLength >= 0;

            // The visible description and the screen-reader-only one are both legitimate, and a field can
            // carry either or both, so every part that is present is referenced in reading order. A
            // describedby of the consumer's own comes first and is never dropped: the explicit attribute of
            // the input wins over the splatted ones, so an app pointing the field at an error message of its
            // own would otherwise lose it the moment the component has anything to reference.
            return JoinTokenLists(
                GetSplattedInputAttribute("aria-describedby"),
                // A label stands in for the template on focus as well, which may well be a bare icon with no
                // text to describe the field with at all. The forced state's label gives way to a message of the
                // EditContext on screen, which is the text the reader can see.
                HasErrorAriaLabel && (HasErrorMessage || ShownValidationMessage is null) ? _ErrorLabelId
                    : HasErrorLine ? _ErrorId
                    : null,
                HasDescription ? _DescriptionId : null,
                AriaDescription.HasValue() ? _AriaDescriptionId : null,
                hasCount ? _CountId : null);
        }
    }

    // The forced invalid state and the one the EditContext produces end up on the same attribute, and the
    // base class writes the latter into the splatted attributes, so the value of the consumer is read back
    // here instead of being overwritten by the explicit attribute of the input.
    private string? AriaInvalid => HasError ? "true" : GetSplattedInputAttribute("aria-invalid");

    private string? AriaBusy => Loading ? "true" : GetSplattedInputAttribute("aria-busy");

    // The tooltip is written on the frame so that it also covers the affixes and the icon around the input,
    // and on the input itself so that it reaches a keyboard: a title on a div is shown on hover and nothing
    // else, while one on the input is what a browser offers on focus and what an assistive technology falls
    // back to when the field carries no other description. The value of the consumer is read back here for
    // the same reason the other attributes below are - the explicit attribute of the input wins over the
    // splatted ones, so a null written over a splatted title would take that title away.
    private string? InputTitle => Title ?? GetSplattedInputAttribute("title");

    // What the state of the field has to say out loud. The rejection wins over the other two, which say what
    // the field is doing rather than what is wrong with it.
    private string? StateLiveText => ErrorLiveText
                                     ?? (Loading
                                            ? (LoadingAriaLabel ?? BitStrings.Current.Loading)
                                            : (GhostText.HasValue() ? GhostText : null));

    // A live region only announces what changes inside it after it is already on the page: one that is added
    // along with its text is regularly missed altogether. So a single empty region is kept in the markup and
    // only its text comes and goes. The state is compared against what was last announced rather than against
    // what the region holds, because an action - a clearing - may have taken the region over in the meantime,
    // and the state coming back to what it already said would otherwise never be announced again.
    private void SyncLiveRegion()
    {
        var text = StateLiveText;

        if (text == _stateLiveText) return;

        _stateLiveText = text;

        Announce(text);
    }

    // Emptying the field moves nothing and says nothing on its own, so the one interaction that throws the
    // whole value away is announced explicitly. An empty announcement is how a consumer asks for silence.
    private void AnnounceCleared()
    {
        var text = ClearedAnnouncement ?? BitStrings.Current.Cleared;

        if (text.HasNoValue()) return;

        Announce(text);
    }

    // The message sits in a keyed element so that every announcement replaces the element rather than only
    // rewriting a text: the same message said twice in a row would otherwise change nothing in the DOM, and
    // a live region that did not change is a live region nothing is read out of.
    private void Announce(string? text)
    {
        _liveText = text;
        _liveTextId++;
    }

    // The name a consumer wrote for the input itself wins over the visible label, the same way AriaLabel does:
    // pointing at an element of their own is an explicit naming of the field. It is read back off the splatted
    // attributes for the reason the ones above are - the explicit attribute of the input wins over the
    // splatted ones, so a null written over a splatted aria-label or aria-labelledby would take it away, and
    // an input whose name comes from the page around it would be left unnamed.
    // aria-labelledby takes precedence over aria-label in turn, so pointing at the visible label while a name
    // of its own was given would quietly throw that name away. The visible label keeps naming the input
    // through the for/id pair either way, which is what the label element is for.
    private string? LabelledBy => GetSplattedInputAttribute("aria-labelledby")
                                  ?? (HasLabel && AriaLabel.HasNoValue() ? _LabelId : null);

    private string? InputAriaLabel => AriaLabel ?? GetSplattedInputAttribute("aria-label");

    // A button holding nothing but a hidden glyph is named by its aria-label, or else by its title, and one with
    // neither is announced as a bare "button". So, with neither given, it falls back to the name of the built-in
    // icon - "Search", "Copy" - and to a generic name for a glyph from an external library, which has none.
    private string? IconButtonAriaLabel => IconAriaLabel.HasValue()
                                            ? IconAriaLabel
                                            : IconTitle.HasValue()
                                                ? null
                                                : (IconName.HasValue() && Icon is null ? IconName : "Field action");

    private string CountText => MaxLength >= 0 ? $"{_charCount}/{MaxLength}" : _charCount.ToString();

    internal void SetInputMode()
    {
        _inputMode = InputMode.ToHtmlValue();
    }

    internal void SetElementType()
    {
        // A revealed value must not survive the reveal being taken away, whether that happens by changing
        // the type of the input or by turning the reveal button off.
        if (Type is not BitInputType.Password || CanRevealPassword is false)
        {
            _isPasswordRevealed = false;
        }

        _elementType = Type is BitInputType.Password && CanRevealPassword && _isPasswordRevealed
                         ? BitInputType.Text
                         : Type;

        _inputType = _elementType switch
        {
            BitInputType.Text => "text",
            BitInputType.Number => "number",
            BitInputType.Password => "password",
            BitInputType.Email => "email",
            BitInputType.Tel => "tel",
            BitInputType.Url => "url",
            BitInputType.Search => "search",
            _ => "text",
        };
    }

    // The keys are only heard while one of them has something to do: every one of them is a round trip on Blazor Server.
    // The handlers that only pass an event on (a click, a key released, the focus and the blur, whose focusin and
    // focusout twins keep the state) are bound with their callback too (see the markup).
    private bool ListensToKeyDown => OnKeyDown.HasDelegate || OnEnter.HasDelegate || OnEscape.HasDelegate || ClearsOnEscape;

    private void SetHasFocus(bool value)
    {
        // Both focus and focusin (and blur and focusout) reach this, so the builders are only reset when
        // the state actually flips instead of once per event.
        if (_hasFocus == value) return;

        _hasFocus = value;
        ClassBuilder.Reset();
        StyleBuilder.Reset();
    }

    private async Task HandleOnFocusIn(FocusEventArgs e)
    {
        if (Disabled) return;

        SetHasFocus(true);
        await OnFocusIn.InvokeAsync(e);
    }

    private async Task HandleOnFocusOut(FocusEventArgs e)
    {
        if (Disabled) return;

        SetHasFocus(false);
        await OnFocusOut.InvokeAsync(e);
    }

    private async Task HandleOnFocus(FocusEventArgs e)
    {
        if (Disabled) return;

        SetHasFocus(true);
        await OnFocus.InvokeAsync(e);
    }

    private async Task HandleOnBlur(FocusEventArgs e)
    {
        if (Disabled) return;

        SetHasFocus(false);
        await OnBlur.InvokeAsync(e);
    }

    private async Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        if (Disabled) return;

        // An Enter that only breaks the line goes on with the edit, for which the browser raises no change event either.
        var breaksLine = Multiline && (PreventEnter is false || e.ShiftKey);

        // Started ahead of OnKeyDown, whose handler may set a value of its own (a suggestion picked).
        var commit = e.Key == "Enter" && OnEnter.HasDelegate && breaksLine is false ? CommitTypedText() : Task.FromResult(false);

        await OnKeyDown.InvokeAsync(e);

        if (e.Key == "Enter")
        {
            if (await commit)
            {
                // Lets the render of the commit out before OnEnter: in one batch with it, a page that clears the value
                // hands in the value of its last render again, which reaches the field only where another parameter moved.
                await Task.Yield();
            }

            await OnEnter.InvokeAsync(e);
        }
        else if (e.Key == "Escape")
        {
            // The clearing comes first so that an OnEscape handler sees a field that is already empty rather
            // than one that empties itself behind it. A surface of the library around the field leaves this press
            // alone: the input has claimed it (EscapeClaim). An Escape with a modifier is the surface's, so it
            // clears nothing here.
            if (ClearsOnEscape && e.IsPlainEscape() && await ClearValue())
            {
                await OnClear.InvokeAsync();
            }

            await OnEscape.InvokeAsync(e);
        }
    }

    // Enter is the commit gesture of a text input, but the browser raises the change event for it only once the keydown
    // has been handled - and never for a textarea, whose Enter commits only where PreventEnter makes it end the edit (see
    // HandleOnKeyDown) - so the text the value has not caught up with (Immediate off, a debounce or a throttle still
    // running) is committed here, for OnEnter to see it in the value. The input events have reported that text already, so
    // no round trip is needed to read it - but for one already on its way, for what was typed right after an Enter whose
    // OnEnter moved the value (see IsTypedTextStale). Reports whether a commit was made or waited for.
    private async Task<bool> CommitTypedText()
    {
        // A page may make the field read-only for as long as it saves what was committed.
        if (Disabled || ReadOnly || InvalidValueBinding()) return await WaitForLatestCommit();

        if (LiveTextRead.IsCompleted is false) await LiveTextRead;

        // Older than what is committed here, or the same (see HandleOnChange).
        ResetInputRateLimiter();

        var value = CurrentValueAsString ?? string.Empty;
        var typed = TypedText;

        if (typed is null || IsTypedTextCommitted || string.Equals(typed, value, StringComparison.Ordinal))
        {
            // Nothing typed since the last commit. A text the value shows is let go of, so what OnEnter makes of the
            // value is shown, even while the handlers of that commit still run.
            if (string.Equals(typed, value, StringComparison.Ordinal)) ReleaseTypedText();

            // An input event of Immediate commits a text as it is typed, untrimmed.
            if (TypedText is not null || Trim is false || string.Equals(value.Trim(), value, StringComparison.Ordinal))
            {
                RecordEnterCommit(typed ?? value, value);
                RecordEnter(CurrentValue);
                _oldValueForCount = _oldValue = Value;

                // The page may still be saving what was committed before, by an Enter pressed already or as it was typed.
                return await WaitForLatestCommit();
            }

            typed = value;
        }

        var text = ActiveMask is { } mask && typed.Length > 0 ? ApplyMask(typed, mask) : typed;

        RecordEnterCommit(typed, text);

        _trimOnParse = Trim;
        try
        {
            LatestCommit = HandleOnStringValueChangeAsync(new ChangeEventArgs { Value = text });

            // The commit writes the Value as it starts. The counter and the height already follow the text it came from,
            // and a render of the page while the commit runs would otherwise sync them with the value before it.
            _oldValueForCount = _oldValue = Value;
            RecordEnter(CurrentValue);

            // A value trimmed with no typed text held is what the input shows from here on.
            if (TypedText is null) UpdateCharCount(CurrentValueAsString);

            await LatestCommit;

            return true;
        }
        finally
        {
            _trimOnParse = false;
        }
    }

    private async Task HandleOnKeyUp(KeyboardEventArgs e)
    {
        if (Disabled) return;

        await OnKeyUp.InvokeAsync(e);
    }

    // The icon only becomes a button when it has something to do, so the guard is the same one every other
    // handler carries: a disabled field answers nothing. A read-only one still does, since an action the icon
    // stands for - copying the value, opening what it points at - is not an edit.
    private async Task HandleOnIconClick(MouseEventArgs e)
    {
        if (Disabled) return;

        await OnIconClick.InvokeAsync(e);
    }

    private async Task HandleOnClick(MouseEventArgs e)
    {
        if (Disabled) return;

        await OnClick.InvokeAsync(e);
    }

    private async Task HandleOnChange(ChangeEventArgs e)
    {
        if (TakeEnterCommit(e.Value?.ToString(), CurrentValueAsString))
        {
            await WaitForLatestCommit();

            // What the value was moved to since (an OnEnter clearing it) is for its own render to show, and so is a text
            // typed since. What is left is the text the commit trimmed, laid out or was refused.
            if (IsTypedTextCommitted is false) return;
        }
        else
        {
            // Trimming belongs to the commit of a finished edit (this event, or Enter) only: doing it on every
            // keystroke of an Immediate text field would swallow the space the moment it is typed.
            _trimOnParse = Trim;

            // The change event carries the latest text the input holds, so an input event still waiting out its
            // debounce or throttle is older than what is committed here and must not land after it - it would put
            // back the untrimmed text, or the shorter one it was raised for.
            ResetInputRateLimiter();

            try
            {
                await (LatestCommit = HandleOnStringValueChangeAsync(e));
            }
            finally
            {
                _trimOnParse = false;
            }
        }

        // Whatever the commit made of the text - all of it, trimmed, or refused - the input shows the value from here on.
        ReleaseTypedText();

        // The change event is the one that commits the value, so the counter and the clear button are
        // re-synced from what the value ended up being rather than from the text the event carried: an
        // internal change does not run OnParametersSet, and a trimmed value is shorter than what was typed.
        UpdateCharCount(CurrentValue);

        // What the field committed is not always what the element reported: Trim takes the whitespace off
        // on the way in, and a Value bound without a ValueChanged or an OnChange refuses the new text
        // altogether. Blazor only patches the value attribute when it differs from the previous render, and a
        // change raised without an input event before it - a script setting the text - never put that text
        // into a render, so the committed value would leave the typed text sitting on screen under a field
        // that holds something else.
        if (string.Equals(e.Value?.ToString() ?? string.Empty, CurrentValueAsString ?? string.Empty, StringComparison.Ordinal) is false)
        {
            await SyncInputElementValue();
        }
    }

    private async Task HandleOnClearButtonClick()
    {
        if (Disabled || ReadOnly) return;

        var cleared = await ClearValue();

        await InputElement.FocusSafelyAsync();

        if (cleared)
        {
            await OnClear.InvokeAsync();
        }
    }

    // Reports whether the field actually went from holding something to holding nothing, which is what decides
    // whether the clearing is announced and OnClear raised: an Escape in a field that is already empty clears
    // nothing, and a Value bound without a ValueChanged or an OnChange refuses the empty value and keeps its own.
    private async Task<bool> ClearValue()
    {
        // The input reports what it holds on every keystroke, so a field that only commits on blur still knows
        // it has text that the value has not received yet.
        var hadText = _hasText || string.IsNullOrEmpty(CurrentValueAsString) is false;

        if (hadText is false) return false;

        // An input event still waiting out its debounce or throttle carries the text being thrown away, and
        // landing after the clearing it would put that text straight back.
        ResetInputRateLimiter();

        await SetCurrentValueAsStringAsync(string.Empty, true);

        ReleaseTypedText();

        var cleared = string.IsNullOrEmpty(CurrentValue);

        if (cleared)
        {
            AnnounceCleared();
        }

        // The counter is read from whatever the value ended up being rather than assumed to be zero: a
        // one-way bound field with no way to report a change keeps its value, and a counter saying zero
        // next to a full input would be a lie.
        _hasText = string.IsNullOrEmpty(CurrentValue) is false;
        _charCount = CountOf(CurrentValue);

        await SyncInputElementValue();

        return cleared;
    }

    // Blazor only patches the value attribute of the input when it differs from what the previous render
    // produced, and clearing regularly produces no difference at all: on a field without Immediate the text
    // that was typed never reached the value, and a Value bound without a ValueChanged cannot change either.
    // Both would leave the old text sitting on screen under a field that believes it is empty, so the
    // element is written to directly and ends up holding exactly what the value ended up being.
    private async Task SyncInputElementValue()
    {
        if (IsDisposed) return;

        try
        {
            await _js.BitUtilsSetProperty(InputElement, "value", CurrentValueAsString ?? string.Empty);

            // Writing the property raises no input event, so the auto growing - which listens for one -
            // would leave the field at the height of text that is no longer in it.
            if (IsMultilineElement && AutoHeight)
            {
                await _js.BitTextFieldAdjustHeight(UniqueId, InputElement, MaxRows);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task HandleOnRevealPasswordClick()
    {
        // The button is natively disabled along with the field, but a click a script or an assistive technology
        // dispatches still reaches the handler, so the guard every other handler of the field carries is here too.
        if (Disabled) return;

        // The click handler already runs on the renderer synchronization context, so it takes the direct
        // route instead of asking the dispatcher for one it is already on.
        RevealPassword();

        // Swapping the type of an input drops the caret, so the focus is handed back to it explicitly.
        await InputElement.FocusSafelyAsync();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await base.DisposeAsync(disposing);

        // The ghost text still calls back through the reference until the script lets go of the field.
        await _dotnetObj.DisposeAfterAsync(() => _jsSetup ? _js.BitTextFieldDispose(UniqueId) : ValueTask.CompletedTask);
    }

    // The last value a masked field laid out, the mask it was laid out over and the text that made (see
    // FormatValueAsString): made the first time a mask is used, so a field with none carries one empty field for it.
    private sealed class MaskedText
    {
        public string? Value;
        public string? Mask;
        public string? Text;
    }
}
