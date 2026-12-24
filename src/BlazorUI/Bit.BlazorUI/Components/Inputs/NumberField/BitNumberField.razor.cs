using System.Globalization;
using System.Text.RegularExpressions;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// A NumberField (number input / spin button) allows entering values of any .NET numeric type, including their
/// nullable variants. It supports min/max clamping, custom steps with optional snapping, rounding precision,
/// .NET number formatting, increment/decrement buttons in several layouts, the full ARIA spinbutton keyboard set
/// (Up/Down arrows, PageUp/PageDown, Home/End), mouse wheel interaction, non-Latin digit normalization and full
/// form validation integration.
/// </summary>
/// <remarks>
/// The words the field says by itself - the names of its increment, decrement and clear buttons, its busy
/// announcement and the "Invalid input" an <see cref="ErrorMessageTemplate"/> is announced as - come from
/// <see cref="BitStrings.Current"/> while <see cref="IncrementAriaLabel"/>, <see cref="DecrementAriaLabel"/>,
/// <see cref="ClearButtonAriaLabel"/>, <see cref="LoadingAriaLabel"/> or <see cref="ErrorMessageAriaLabel"/> is unset
/// or blank, so an app translates them for every component at once by setting a <see cref="BitStrings"/> of its own.
/// One field can still say something else through those parameters, set on it or on a
/// <see cref="BitNumberFieldParams"/> cascaded to it (by a <see cref="BitParams"/>, for instance); cascaded params
/// only reach the number fields rendered inside the component that cascades them, and only for what a field does
/// not set in its own markup. <see cref="ParsingErrorMessage"/> has an English default of its own.
/// </remarks>
public partial class BitNumberField<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue> : BitTextInputBase<TValue>
{
    private int? _precision;
    private bool _hasFocus;
    // The wheel's callback, made the first time the field listens to the wheel (see WheelCallback).
    private EventCallback<WheelEventArgs> _wheelCallback;
    private string? _displayValue;
    private TValue? _displayValueSource;
    private bool _displayValueIsTransient;
    private bool _keepDisplayValueOnNextChange;
    private bool _lastNormalizeDigits;
    private Func<string?, string?>? _lastDigitsNormalizer;
    private TValue _min = default!;
    private TValue _max = default!;
    private bool _hasExplicitMin;
    private bool _hasExplicitMax;
    private TValue _step = default!;
    private TValue _pageStep = default!;
    private bool _hasPageStep;
    private (bool, bool, bool, bool)? _registeredPreventKeys;
    private bool? _registeredSelectOnFocus;
    private bool _plainTextSwappedInBrowser;
    private string _inputMode;
    private string _LabelId => field ??= $"BitNumberField-{UniqueId}-label";
    private string _InputId => field ??= $"BitNumberField-{UniqueId}-input";
    private string _ErrorId => field ??= $"BitNumberField-{UniqueId}-error";
    private string _ErrorLabelId => field ??= $"BitNumberField-{UniqueId}-error-label";
    private string _PrefixId => field ??= $"BitNumberField-{UniqueId}-prefix";
    private string _AriaDescriptionId => field ??= $"BitNumberField-{UniqueId}-aria-description";
    private string _SuffixId => field ??= $"BitNumberField-{UniqueId}-suffix";
    private string _DescriptionId => field ??= $"BitNumberField-{UniqueId}-description";
    private readonly string _defaultInputMode;
    private readonly Type _typeOfValue;
    private readonly TValue _zeroValue;
    private ElementReference _buttonIncrement;
    private ElementReference _buttonDecrement;
    private bool _announceValue;
    private int _liveTextKey;
    private bool _wasRejected;
    private TValue? _rejectedValue;
    private bool _isSpinButtonClick;
    private bool _isSelfValueChangePending;
    private string? _uncommittedImmediateText;
    private int _selfValueChangeVersion;
    private Task _pendingKeyDown = Task.CompletedTask;
    private readonly BitSpinPress _spinPress = new();
    // Whether TValue is none of the numeric types the field counts with (a BitNumberField<DateTime>), which leaves it
    // rendering nothing at all rather than throwing (a component never throws).
    private readonly bool _isUnsupportedType;



    private static readonly Type[] _supportedTypes =
    [
        typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint),
        typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal)
    ];

    public BitNumberField()
    {
        _typeOfValue = typeof(TValue);
        _typeOfValue = Nullable.GetUnderlyingType(_typeOfValue) ?? _typeOfValue;

        // The misuse is reported as the field is initialized, once the services it reports through are there. Nothing
        // is converted to such a TValue either: the converter throws for a type it has no TypeConverter for.
        _isUnsupportedType = Array.IndexOf(_supportedTypes, _typeOfValue) < 0;

        if (_isUnsupportedType is false)
        {
            BindConverter.TryConvertTo("1", CultureInfo.InvariantCulture, out _step!);
            BindConverter.TryConvertTo("0", CultureInfo.InvariantCulture, out _zeroValue!);
        }
        else
        {
            _zeroValue = default!;
        }

        _min = GetTypeMinValue();
        _max = GetTypeMaxValue();


        _defaultInputMode = (_typeOfValue == typeof(decimal) || _typeOfValue == typeof(double) || _typeOfValue == typeof(float)) ? "decimal" : "numeric";
        _inputMode = _defaultInputMode;
    }



    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the number field component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple number field components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitNumberFieldParams.ParamName)]
    public BitNumberFieldParams? CascadingParameters { get; set; }



    /// <summary>
    /// The general color of the number field, used for its focus indicator and for the icon,
    /// prefix and suffix while the field is focused (Primary by default).
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-NumberField-*</c> variables it paints (the focus color, the focused
    /// icon and affix colors, the loading and spinner colors); left unset, the accent is primary unless those
    /// variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Accent { get; set; }

    /// <summary>
    /// Detailed description of the input for the benefit of screen readers. It is rendered into a
    /// visually hidden element that the input references through its aria-describedby attribute.
    /// </summary>
    [Parameter] public string? AriaDescription { get; set; }

    /// <summary>
    /// The position in the parent set (if in a set).
    /// </summary>
    [Parameter] public int? AriaPositionInSet { get; set; }

    /// <summary>
    /// The total size of the parent set (if in a set).
    /// </summary>
    [Parameter] public int? AriaSetSize { get; set; }

    /// <summary>
    /// Sets the control's aria-valuenow. Providing this only makes sense when using as a controlled component.
    /// </summary>
    [Parameter] public TValue? AriaValueNow { get; set; }

    /// <summary>
    /// Sets the control's aria-valuetext.
    /// </summary>
    [Parameter] public string? AriaValueText { get; set; }

    /// <summary>
    /// The color kind of the number field background (Primary by default).
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-NumberField-background</c>; left unset, the background is the primary
    /// kind unless that variable says otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Background { get; set; }

    /// <summary>
    /// The color kind of the number field border (Primary by default).
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-NumberField-border-color</c> and <c>--bit-NumberField-hover-border-color</c>;
    /// left unset, the border is the primary kind unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Border { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitNumberField.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitNumberFieldClassStyles? Classes { get; set; }

    /// <summary>
    /// Accessible label text for the clear button (for screen reader users), useful for localization.
    /// Unset or blank, the button is named <see cref="BitStrings.ClearValue"/> ("Clear value" by default), whatever a
    /// <see cref="ClearButtonTemplate"/> shows in it.
    /// </summary>
    [Parameter] public string? ClearButtonAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon to display on the clear button using custom CSS classes for external icon libraries.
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
    /// Gets or sets the name of the icon for the clear button from the built-in Fluent UI icons.
    /// For external icon libraries, use <see cref="ClearButtonIcon"/> instead. Unset, the button shows Cancel.
    /// </summary>
    [Parameter] public string? ClearButtonIconName { get; set; }

    /// <summary>
    /// A custom template rendered inside the clear button in place of its icon. The button itself - its
    /// accessible name, its click and Escape handling - stays the same, so only what it looks like changes.
    /// That name is <see cref="ClearButtonAriaLabel"/>, not the template: a template showing words (a visible
    /// "Reset") needs ClearButtonAriaLabel to contain them, or a voice-control user saying what they see finds no button.
    /// </summary>
    [Parameter] public RenderFragment? ClearButtonTemplate { get; set; }

    /// <summary>
    /// The delay in milliseconds before the value starts changing continuously while an
    /// increment/decrement button is held down.
    /// </summary>
    [Parameter] public int ContinuousSpinDelay { get; set; } = 400;

    /// <summary>
    /// The interval in milliseconds between two consecutive value changes while an
    /// increment/decrement button is held down.
    /// </summary>
    [Parameter] public int ContinuousSpinInterval { get; set; } = 75;

    /// <summary>
    /// The culture the value is written and read in. Left unset, a <see cref="NumberFormat"/> renders in the
    /// culture of the current thread while the plain (unformatted) value is written and parsed with the
    /// invariant culture, which is what keeps the text of the input round-tripping through Blazor's own
    /// numeric binding. Setting it pins both to one culture instead, so the field shows and accepts the
    /// separators of that culture ("1.234,5" in German) regardless of what the thread happens to be set to.
    /// The aria-valuenow/valuemin/valuemax attributes stay invariant either way - ARIA requires plain
    /// decimal numbers there - and the culture's own rendering is announced through aria-valuetext.
    /// </summary>
    [Parameter] public CultureInfo? Culture { get; set; }

    /// <summary>
    /// Accessible label text for the decrement button (for screen reader users), useful for localization.
    /// Unset or blank, the button is named <see cref="BitStrings.DecreaseValue"/> ("Decrease value" by default).
    /// </summary>
    [Parameter] public string? DecrementAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon to display on the decrement button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="DecrementIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="DecrementIconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: DecrementIcon="BitIconInfo.Bi("dash")"
    /// FontAwesome: DecrementIcon="BitIconInfo.Fa("solid minus")"
    /// Custom CSS: DecrementIcon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? DecrementIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon for the decrement button from the built-in Fluent UI icons.
    /// For external icon libraries, use <see cref="DecrementIcon"/> instead. Unset, the button shows ChevronDownSmall.
    /// </summary>
    [Parameter] public string? DecrementIconName { get; set; }

    /// <summary>
    /// The title to show when the mouse is placed on the decrement button.
    /// </summary>
    [Parameter] public string? DecrementTitle { get; set; }

    /// <summary>
    /// A hint rendered under the field, describing what is expected of it (e.g. the accepted range
    /// or the unit). Unlike <see cref="AriaDescription"/> it is visible, and the input references it
    /// through its aria-describedby attribute so it is announced along with the field.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? Description { get; set; }

    /// <summary>
    /// A custom template rendered in place of the <see cref="Description"/>, referenced by the input
    /// through its aria-describedby attribute just the same.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? DescriptionTemplate { get; set; }

    /// <summary>
    /// A custom function to normalize the raw input string before it gets parsed into the value.
    /// When provided, it takes precedence over <see cref="NormalizeDigits"/> and lets the developer plug in their own
    /// culture-specific or domain-specific transformation (e.g. mapping characters from a particular keyboard layout).
    /// Note that, like <see cref="NormalizeDigits"/>, this function is also applied to the <see cref="Min"/>, <see cref="Max"/>
    /// and <see cref="Step"/> parameters (and to the precision derived from <see cref="Step"/>), not only to user input, so it
    /// affects range/step semantics as well. The original typed text is only kept visible in the input when it is digit-equivalent
    /// to the resulting value (i.e. a pure non-Latin rendering of the same number); transformations that strip units, symbols or
    /// aliases will display the canonical value instead.
    /// </summary>
    [Parameter] public Func<string?, string?>? DigitsNormalizer { get; set; }

    /// <summary>
    /// The action label of the enter key on a virtual keyboard (enterkeyhint), e.g. "done", "next", "go",
    /// "search" or "send". On a numeric soft keyboard the key is otherwise unlabeled, so this is what tells
    /// a mobile user whether finishing the field submits the form or moves on to the next one.
    /// </summary>
    [Parameter] public string? EnterKeyHint { get; set; }

    /// <summary>
    /// An error message rendered under the field, which also marks the field as invalid and is announced
    /// through a polite live region the moment it appears. It is the way to report what a validator outside
    /// of an <see cref="Microsoft.AspNetCore.Components.Forms.EditContext"/> found - a server-side check, a
    /// business rule - without having to build a form around the field. A failing EditContext validation
    /// already marks the field on its own, so the two never have to be combined, and its messages are shown in
    /// this same place by <see cref="ShowValidationMessage"/> - giving way to this message while it is set.
    /// </summary>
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
    /// A custom template rendered in place of the <see cref="ErrorMessage"/>, marking the field invalid and
    /// referenced by the input through its aria-describedby attribute just the same. It replaces the message
    /// for a screen reader as well: a template is free to render anything at all, so the live region announces
    /// <see cref="ErrorMessageAriaLabel"/> for it, or a bare "Invalid input" when that is not set.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Stretches the number field to the full width of its container. By default the field only
    /// takes the width it needs, which keeps a stepper from spanning a whole form row.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// Hides the text input element while keeping the increment/decrement buttons functional,
    /// turning the component into a stepper-only control. Left without a <see cref="Mode"/> it falls back to
    /// the compact stack, since there would otherwise be nothing left to render.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool HideInput { get; set; }

    /// <summary>
    /// Gets or sets the icon to display alongside the number field using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="IconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: Icon="BitIconInfo.Bi("calculator")"
    /// FontAwesome: Icon="BitIconInfo.Fa("solid calculator")"
    /// Custom CSS: Icon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// The aria label of the icon for the benefit of screen readers.
    /// </summary>
    [Parameter] public string? IconAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display alongside the number field from the built-in Fluent UI icons.
    /// For external icon libraries, use <see cref="Icon"/> instead.
    /// </summary>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// Accessible label text for the increment button (for screen reader users), useful for localization.
    /// Unset or blank, the button is named <see cref="BitStrings.IncreaseValue"/> ("Increase value" by default).
    /// </summary>
    [Parameter] public string? IncrementAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon to display on the increment button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IncrementIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="IncrementIconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: IncrementIcon="BitIconInfo.Bi("plus")"
    /// FontAwesome: IncrementIcon="BitIconInfo.Fa("solid plus")"
    /// Custom CSS: IncrementIcon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? IncrementIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon for the increment button from the built-in Fluent UI icons.
    /// For external icon libraries, use <see cref="IncrementIcon"/> instead. Unset, the button shows ChevronDownSmall turned upside down.
    /// </summary>
    [Parameter] public string? IncrementIconName { get; set; }

    /// <summary>
    /// The title to show when the mouse is placed on the increment button.
    /// </summary>
    [Parameter] public string? IncrementTitle { get; set; }

    /// <summary>
    /// Overrides the virtual keyboard the browser shows for the input. By default it is Numeric for the
    /// integral types and Decimal for the fractional ones (float, double and decimal). Since neither of
    /// those keypads offers a minus sign on every platform, a field that has to accept negative values
    /// on touch devices is better served by Text, which brings up the full keyboard.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetInputMode))]
    public BitInputMode? InputMode { get; set; }

    /// <summary>
    /// Makes only the text input part read-only, preventing typing, while the value can still be
    /// changed using the increment/decrement buttons, the arrow keys and the mouse wheel
    /// (unlike ReadOnly, which blocks all of them).
    /// </summary>
    [Parameter] public bool InputReadOnly { get; set; }

    /// <summary>
    /// Marks the field as invalid without a message of its own, for a rejection that is already explained
    /// elsewhere (a summary at the top of the form, a message beside a group of fields). It paints the field
    /// and renders aria-invalid exactly as a failing validation does, and says nothing more to a screen reader
    /// unless <see cref="ErrorMessageAriaLabel"/> gives it a reason to announce.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// Reverses the direction of the value change when the user spins the value using the mouse wheel
    /// (the wheel only changes the value while the Shift key is held down, to keep normal page scrolling intact).
    /// </summary>
    [Parameter] public bool InvertMouseWheel { get; set; }

    /// <summary>
    /// Descriptive label for the number field, rendered next to it (per LabelPlacement) and read by screen readers.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? Label { get; set; }

    /// <summary>
    /// The position of the label in regards to the field (Top by default).
    /// </summary>
    /// <remarks>
    /// Only Top, Bottom, Start and End are meaningful here; the physical pair and the two combined values
    /// leave the layout as it is with this unset.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? LabelPlacement { get; set; }

    /// <summary>
    /// Shows the custom Label for number field. If you don't call default label, ensure that you give your custom label an id and that you set the input's aria-labelledby prop to that id.
    /// </summary>
    [Parameter] public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// Shows a busy indicator inside the field, which is what tells the user that something is running
    /// against the value - a price being recalculated, a quantity being checked against stock. The field
    /// stays editable while it is on, so the typing and the stepping are never interrupted by it.
    /// </summary>
    [Parameter] public bool Loading { get; set; }

    /// <summary>
    /// What a screen reader announces while <see cref="Loading"/> is on, useful for localization.
    /// Unset or blank, it is <see cref="BitStrings.Loading"/> ("Loading" by default). It is announced whichever indicator is drawn, and along with
    /// any error message shown at the time, so a <see cref="LoadingTemplate"/> drawing a bare spinner of its own,
    /// or a rejected value being checked again, still tells an assistive technology that something is running.
    /// </summary>
    [Parameter] public string? LoadingAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the busy indicator, which replaces the default spinner.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// The maximum value of the number field. Values above it get clamped to it, both when typed and when spinning.
    /// It is a string to support any numeric type of the field; an unparsable value falls back to the type's MaxValue.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetMax))]
    public string? Max { get; set; }

    /// <summary>
    /// The minimum value of the number field. Values below it get clamped to it, both when typed and when spinning.
    /// It is a string to support any numeric type of the field; an unparsable value falls back to the type's MinValue.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetMin))]
    public string? Min { get; set; }

    /// <summary>
    /// Determines how the increment/decrement buttons render: Compact (stacked at the end of the input),
    /// Inline (side by side at the end) or Spread (one on each side). When null (default), no buttons render,
    /// while the value can still be changed using the arrow keys and the mouse wheel.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitSpinButtonMode? Mode { get; set; }

    /// <summary>
    /// Removes the border of the number field, which is what you want when it sits inside a surface
    /// that already provides one (a toolbar, a table cell or a card).
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoBorder { get; set; }

    /// <summary>
    /// Keeps values typed outside of the <see cref="Min"/>/<see cref="Max"/> range intact instead of clamping
    /// them to the nearest bound, so that a form validation (e.g. a <c>[Range]</c> data annotation) can report
    /// the out-of-range value to the user instead of it being silently corrected.
    /// Stepping with the increment/decrement buttons, the arrow keys or the mouse wheel still stays inside the
    /// range, and the Home/End keys still jump to the bounds.
    /// </summary>
    [Parameter] public bool NoClamp { get; set; }

    /// <summary>
    /// Disables changing the value using the mouse wheel entirely (by default the value changes when the wheel
    /// is scrolled over the focused field while the Shift key is held down).
    /// </summary>
    [Parameter] public bool NoMouseWheel { get; set; }

    /// <summary>
    /// Normalizes non-Latin (e.g. Persian "۱۲۳" or Arabic "١٢٣") decimal digits to their Latin (0-9) equivalents before parsing.
    /// This is culture-agnostic and works for any Unicode decimal digit system, including digits in the supplementary planes
    /// (surrogate pairs). The Arabic decimal separator (U+066B) is mapped to '.', and the Arabic thousands separator (U+066C) is stripped.
    /// The same normalization is also applied to the <see cref="Min"/>, <see cref="Max"/> and <see cref="Step"/> parameters so that
    /// non-Latin constraints (e.g. <c>Min="۱۰"</c>) are parsed consistently with user input.
    /// </summary>
    [Parameter] public bool NormalizeDigits { get; set; }

    /// <summary>
    /// Disables the automatic select-all of the input's text when the field receives focus.
    /// </summary>
    [Parameter] public bool NoSelectOnFocus { get; set; }

    /// <summary>
    /// The format of the number in the number field, using the standard or custom .NET numeric format strings
    /// (e.g. "N0", "C0" or "000000"). The formatting is applied whenever the value is committed, while the bound
    /// value stays a plain number. Note that value-scaling formats (like the percent "P" format, which multiplies
    /// the displayed value by 100) are not suitable, since the scaled display cannot be parsed back into the same value.
    /// </summary>
    [Parameter] public string? NumberFormat { get; set; }

    /// <summary>
    /// Callback for when the control loses focus.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnBlur { get; set; }

    /// <summary>
    /// Callback executed when the user clears the number field by clicking the clear button.
    /// </summary>
    [Parameter] public EventCallback OnClear { get; set; }

    /// <summary>
    /// Callback for when the input is clicked.
    /// </summary>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>
    /// Callback for when the decrement button or down arrow key is pressed.
    /// </summary>
    [Parameter] public EventCallback<TValue> OnDecrement { get; set; }

    /// <summary>
    /// Callback for when the Enter key is pressed on the input. It is invoked after the typed text has
    /// been committed, so the bound value it observes is already the one the user just entered.
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnEnter { get; set; }

    /// <summary>
    /// Callback for when the Escape key is pressed on the input. It is invoked before the field clears
    /// itself (which it only does while a clear button is shown), so a handler is free to take the key
    /// for something else - closing the surface the field sits on, reverting an edit - and the argument
    /// carries the event for that.
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnEscape { get; set; }

    /// <summary>
    /// Callback for when focus moves into the input
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocus { get; set; }

    /// <summary>
    /// Callback for when focus moves into the input
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusIn { get; set; }

    /// <summary>
    /// Callback for when focus moves out of the input
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusOut { get; set; }

    /// <summary>
    /// Callback for when the increment button or up arrow key is pressed.
    /// </summary>
    [Parameter] public EventCallback<TValue> OnIncrement { get; set; }

    /// <summary>
    /// Callback for when a key is pressed down on the input. It is invoked for every key, including the ones
    /// the field handles itself (the arrow keys, PageUp/PageDown, Home/End and Escape).
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }

    /// <summary>
    /// Callback for when a key is released on the input.
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnKeyUp { get; set; }

    /// <summary>
    /// Callback for when a step lands the value on (or beyond) the explicit <see cref="Max"/>, letting
    /// the consumer react to the ceiling being hit - by explaining why the value stopped growing, for
    /// instance. It only fires for an explicit Max, and only on the step that reaches it.
    /// </summary>
    [Parameter] public EventCallback<TValue> OnMaxReached { get; set; }

    /// <summary>
    /// Callback for when a step lands the value on (or beyond) the explicit <see cref="Min"/>. It only
    /// fires for an explicit Min, and only on the step that reaches it.
    /// </summary>
    [Parameter] public EventCallback<TValue> OnMinReached { get; set; }

    /// <summary>
    /// The amount by which the value changes when the user presses the PageUp/PageDown keys, providing a
    /// larger jump than the regular <see cref="Step"/>. It is a string to support any numeric type of the
    /// field; when not provided (or unparsable), PageUp/PageDown change the value by 10 times the Step.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetPageStep))]
    public string? PageStep { get; set; }

    /// <summary>
    /// The message format used for invalid values entered in the input.
    /// </summary>
    [Parameter] public string ParsingErrorMessage { get; set; } = "The {0} field is not valid.";

    /// <summary>
    /// Input placeholder text.
    /// </summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>
    /// How many decimal places the value should be rounded to. When not provided, the precision is derived
    /// from the fractional digits of the <see cref="Step"/> parameter (if any); otherwise no rounding is applied.
    /// A negative value rounds to a power of ten (e.g. -2 rounds to the nearest hundred).
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetPrecision))]
    public int? Precision { get; set; }

    /// <summary>
    /// Prefix displayed before the numeric field contents. This is not included in the value.
    /// Ensure a descriptive label is present to assist screen readers, as the value does not include the prefix.
    /// </summary>
    [Parameter] public string? Prefix { get; set; }

    /// <summary>
    /// Shows the custom prefix for numeric field.
    /// </summary>
    [Parameter] public RenderFragment? PrefixTemplate { get; set; }

    /// <summary>
    /// Whether to show the clear button whenever the field is showing something,
    /// resetting the value to null with a single click (most useful with nullable value types).
    /// "Showing something" covers a string the user typed that failed to parse as well as a real value,
    /// so the button is also there to wipe an entry that has to be corrected. It is not rendered while
    /// the field is read-only or empty.
    /// It stays out of the tab order (like the increment/decrement buttons), the Escape key being
    /// the keyboard equivalent of clicking it.
    /// </summary>
    [Parameter] public bool ShowClearButton { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations,
    /// the <see cref="ParsingErrorMessage"/> of a text that is not a number, or those of any other validator of the
    /// form - under the number field, where <see cref="ErrorMessage"/> goes, so an <c>EditForm</c> needs no
    /// <c>ValidationMessage</c> component beside the field. The input (the group of the buttons, with
    /// <see cref="HideInput"/>) references them through its aria-describedby attribute, so they are read out
    /// whenever it takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through the live region of the field: a submit
    /// validates every field of the form at once, and a message from each of them read out in a row would bury the
    /// form under its own errors - the field that takes the focus says what is wrong with it. A field that validates
    /// nothing (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// Sets the preset size (Small, Medium, Large) of the number field: the height of the control, its type
    /// scale, the size of its icons and the width of its buttons all follow it, so a field lines up with the
    /// other controls of the same size around it (Medium by default).
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-NumberField-*</c> size variables (height, font sizes, inline padding,
    /// icon size, spinner size, button width and glyph size); left unset, the field is medium unless those
    /// variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Snaps the committed value to the nearest multiple of the <see cref="Step"/> (anchored at the
    /// <see cref="Min"/> when one is provided), so typed values align to the same grid that the
    /// increment/decrement stepping produces. Without it, typed values are kept as-is (aside from
    /// min/max clamping and precision rounding).
    /// </summary>
    [Parameter] public bool SnapToStep { get; set; }

    /// <summary>
    /// The difference between two adjacent values of the number field, applied when spinning the value using
    /// the increment/decrement buttons, the Up/Down arrow keys or the mouse wheel.
    /// A fractional step (e.g. "0.01") also implies the rounding precision of the field, unless an explicit
    /// <see cref="Precision"/> is provided. It is a string to support any numeric type of the field;
    /// an unparsable value falls back to 1.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetStep))]
    public string? Step { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitNumberField.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitNumberFieldClassStyles? Styles { get; set; }

    /// <summary>
    /// Suffix displayed after the numeric field contents. This is not included in the value. 
    /// Ensure a descriptive label is present to assist screen readers, as the value does not include the suffix.
    /// </summary>
    [Parameter] public string? Suffix { get; set; }

    /// <summary>
    /// Shows the custom suffix for numeric field.
    /// </summary>
    [Parameter] public RenderFragment? SuffixTemplate { get; set; }

    /// <summary>
    /// A more descriptive title for the control, visible on its tooltip.
    /// </summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// Renders the number field with a single bottom rule instead of a full border, the classic
    /// "underlined" input variant.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Underlined { get; set; }



    /// <summary>
    /// Increments the value by the <see cref="Step"/>, exactly as the increment button does - bounds,
    /// snapping, rounding and the <see cref="OnIncrement"/>/<see cref="OnMaxReached"/> callbacks all
    /// included. It lets an external control (a slider, a keypad, a hardware button) drive the field
    /// without the consumer having to reimplement its arithmetic. It does nothing while the field is
    /// disabled or read-only, or when the value already sits at the <see cref="Max"/>.
    /// </summary>
    public Task IncrementAsync() => _isUnsupportedType ? Task.CompletedTask : SpinAsync(isIncrement: true);

    /// <summary>
    /// Decrements the value by the <see cref="Step"/>, the mirror image of <see cref="IncrementAsync"/>.
    /// </summary>
    public Task DecrementAsync() => _isUnsupportedType ? Task.CompletedTask : SpinAsync(isIncrement: false);

    /// <summary>
    /// Clears whatever the field is showing - a value or a string that failed to parse - and raises
    /// <see cref="OnClear"/>, exactly as the clear button and the Escape key do (without requiring
    /// <see cref="ShowClearButton"/>, since there is no button involved). It does nothing while the
    /// field is disabled or read-only.
    /// </summary>
    public Task ClearAsync() => InvokeAsync(async () =>
    {
        if (Disabled || ReadOnly || _isUnsupportedType) return;

        await ClearValue();

        // Unlike the clear button, this call does not arrive through an event handler, so nothing
        // re-renders the component on its own.
        StateHasChanged();

        await OnClear.InvokeAsync();
    });

    /// <summary>
    /// Moves the focus into the field. In <see cref="HideInput"/> mode there is no input left to focus -
    /// a hidden one cannot take it - so the increment button does instead, it being the tab stop the
    /// stepper is operated from. A field of a TValue it does not support renders nothing, so there is nothing
    /// to focus and the call does nothing.
    /// </summary>
    public override ValueTask FocusAsync()
        => _isUnsupportedType ? ValueTask.CompletedTask : HideInput ? _buttonIncrement.FocusAsync() : base.FocusAsync();

    /// <inheritdoc cref="FocusAsync()"/>
    public override ValueTask FocusAsync(bool preventScroll)
        => _isUnsupportedType ? ValueTask.CompletedTask : HideInput ? _buttonIncrement.FocusAsync(preventScroll) : base.FocusAsync(preventScroll);

    /// <summary>
    /// The shared body of <see cref="IncrementAsync"/>/<see cref="DecrementAsync"/>. It is dispatched
    /// through InvokeAsync so that a call arriving from a background thread (a timer, a SignalR message)
    /// still mutates the component on its own renderer's synchronization context.
    /// </summary>
    private Task SpinAsync(bool isIncrement) => InvokeAsync(async () =>
    {
        if (Disabled || ReadOnly || InvalidValueBinding()) return;

        if (IsSpinBlocked(isIncrement)) return;

        await ChangeValueAndInvokeEvents(isIncrement);
    });



    protected override string RootElementClass => "bit-nfl";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        if (_hasFocus)
        {
            parts.Add($"bit-nfl-fcs {Classes?.Focused}");
        }

        parts.Add(LabelPlacement switch
        {
            BitPlacement.Bottom => "bit-nfl-lbt",
            BitPlacement.Start => "bit-nfl-lst",
            BitPlacement.End => "bit-nfl-led",
            _ => "bit-nfl-ltp"
        });

        parts.Add(Disabled is false && Required, "bit-nfl-req");

        parts.Add(Disabled is false && Required && Label.HasNoValue(), "bit-nfl-rnl");

        parts.Add(FullWidth, "bit-nfl-fwd");

        // The description and the error message are further children of the root flex box, which the row
        // label layouts have to wrap onto a line of their own; the class is what scopes that to the fields
        // that need it. The messages of the EditContext take the error line as well (ShowValidationMessage).
        parts.Add(HasDescription || HasErrorLine, "bit-nfl-hds");

        // Size, Accent, Background and Border publish nothing while they are unset, which is what lets the stylesheet
        // tell a default from a choice: the public --bit-NumberField-* variables restyle the default and never an
        // explicit value.
        parts.Add(BitCssClasses.Size(Size, "bit-nfl"));

        // The mode is on the root so the stylesheet can reach the whole field from the layout its buttons
        // are in - which is what lets the stacked pair grow to a usable pointer target on a touch device.
        parts.Add(EffectiveMode switch
        {
            BitSpinButtonMode.Compact => "bit-nfl-mcp",
            BitSpinButtonMode.Inline => "bit-nfl-min",
            BitSpinButtonMode.Spread => "bit-nfl-msp",
            _ => string.Empty
        });

        parts.Add(NoBorder, "bit-nfl-nbd");

        parts.Add(Underlined, "bit-nfl-und");

        parts.Add(BitCssClasses.Color(Accent, "bit-nfl"));

        parts.Add(Background switch
        {
            BitColorKind.Primary => "bit-nfl-bpr",
            BitColorKind.Secondary => "bit-nfl-bse",
            BitColorKind.Tertiary => "bit-nfl-btr",
            BitColorKind.Transparent => "bit-nfl-btn",
            _ => string.Empty
        });

        parts.Add(Border switch
        {
            BitColorKind.Primary => "bit-nfl-brp",
            BitColorKind.Secondary => "bit-nfl-brs",
            BitColorKind.Tertiary => "bit-nfl-brt",
            BitColorKind.Transparent => "bit-nfl-brn",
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
        if (_isUnsupportedType)
        {
            // A field that cannot count with its TValue renders nothing, the way an unknown element renders no control,
            // and tells the developer once which types it takes; none of its own work below can run on such a value.
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(), $"BitNumberField does not support the type '{typeof(TValue)}', so it renders nothing. " +
                                                                     "The supported types are byte, sbyte, short, ushort, int, uint, long, ulong, float, double and decimal (including their nullable variants).");

            await base.OnInitializedAsync();

            return;
        }

        OnValueChanged += HandleOnValueChanged;

        SetDefaultValue();

        NormalizeValue();

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        if (_isUnsupportedType)
        {
            base.OnParametersSet();

            return;
        }

        CascadingParameters?.UpdateParameters(this);

        // The digit normalization (built-in NormalizeDigits or a custom DigitsNormalizer) the Min/Max/Step
        // string parameters are parsed through, so their cached numeric values (and the derived precision)
        // must be recomputed whenever it changes - toggled, or one custom normalizer swapped for another,
        // whether by the markup or by a params object writing or putting back either input. Re-running only
        // on a change - rather than on every render - avoids repeatedly invoking a potentially expensive or
        // side-effectful custom DigitsNormalizer delegate, while still covering:
        //   * the first render, where the Min/Max/Step CallOnSet handlers may have executed during
        //     SetParametersAsync before NormalizeDigits/DigitsNormalizer were assigned (parameter
        //     assignment order is not guaranteed), and
        //   * toggling normalization off, where a previously parsed non-Latin Min/Max/Step no longer
        //     parses and must fall back to the type defaults instead of keeping its stale value.
        if (NormalizeDigits != _lastNormalizeDigits || Equals(DigitsNormalizer, _lastDigitsNormalizer) is false)
        {
            _lastNormalizeDigits = NormalizeDigits;
            _lastDigitsNormalizer = DigitsNormalizer;

            // Only re-run for parameters that were actually provided. Re-running a setter for an
            // unset parameter would reset it to its default (and is unnecessary work).
            if (Min is not null) OnSetMin();
            if (Max is not null) OnSetMax();
            if (Step is not null) OnSetStep();
            if (PageStep is not null) OnSetPageStep();

            // Precision can be derived from Step (CalculatePrecision), so it must be recomputed using
            // the now-normalized Step; otherwise a non-Latin decimal Step (e.g. "۰٫۰۱") could leave
            // the precision stale and round fractional values incorrectly.
            OnSetPrecision();
        }

        // A value the field is still rejecting is a rejection of its own, but one that reads exactly as the
        // last one did ("Invalid input" again, or the same reason), and a live region whose text did not change
        // is a live region nothing is read out of. So the region is keyed afresh, which makes it announce its
        // text again. It is only done once the parent has had its say on the new value, as it is the parent
        // that decides whether the value is rejected - doing it as the value changes would announce a
        // rejection the parent is just about to take back.
        var isRejected = ErrorLiveText is not null;

        if (isRejected && _wasRejected && EqualityComparer<TValue>.Default.Equals(Value, _rejectedValue) is false)
        {
            _liveTextKey++;
        }

        _wasRejected = isRejected;
        _rejectedValue = Value;

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // A field of a TValue it does not support rendered no input to register anything on.
        if (_isUnsupportedType) return;

        // A step the component took itself has reached the input by now, so reading the live text is
        // meaningful again (see CommitPendingInputValue).
        _isSelfValueChangePending = false;

        await RegisterPreventKeys();

        await RegisterSelectOnFocus();
    }

    /// <summary>
    /// Selects the text of the input as it takes the focus, unless <see cref="NoSelectOnFocus"/> is set. The selection
    /// is made by the browser at the focus event itself: one sent from here in answer to the focus would arrive a round
    /// trip later, when the first keys typed are already in the input (selected, and replaced by the next key) or the
    /// user has moved on - and select() focuses the input again in Chromium and WebKit. A <see cref="NumberFormat"/>'s
    /// plain number is swapped in by the same listener, for the same reason (see <see cref="GetInputValueAsString"/>).
    /// The listener is registered once per input, and again only when NoSelectOnFocus or HideInput (which swaps the
    /// input) changes.
    /// </summary>
    private async Task RegisterSelectOnFocus()
    {
        if (IsDisposed) return;

        var active = NoSelectOnFocus is false && HideInput is false;

        // A field that never selects on focus never asks for the listener at all.
        if (_registeredSelectOnFocus == active || (_registeredSelectOnFocus is null && active is false)) return;

        try
        {
            await _js.BitUtilsRegisterSelectOnFocus(InputElement, active);
            _registeredSelectOnFocus = active;
        }
        catch { } // JS is unavailable (e.g. a disconnected circuit); the field only goes without the select-all.
    }

    /// <summary>
    /// Suppresses the browser's default action of the navigation keys the field handles as value
    /// commands (PageUp/PageDown scrolling the page, and Home/End moving the caret when an explicit
    /// Min/Max makes them jump to the bounds). The registration is a plain JS-side listener, updated
    /// only when the effective key list changes (e.g. when ReadOnly or Min/Max toggles).
    /// </summary>
    private async Task RegisterPreventKeys()
    {
        if (IsDisposed) return;

        var interactive = Disabled is false && ReadOnly is false && HideInput is false;

        // Shift+wheel is handled as a value change, so the browser's (horizontal) scrolling has to be suppressed along
        // with it. It mirrors the conditions of HandleOnMouseWheel, but for the focus, which the script reads itself.
        var registration = (interactive, interactive && _hasExplicitMin, interactive && _hasExplicitMax, interactive && NoMouseWheel is false);

        if (registration == _registeredPreventKeys) return;

        List<string> keys = [];
        if (interactive)
        {
            // The arrows spin the value, so the browser must not also move the caret to the start/end
            // of the text underneath - the caret is expected to stay where the user left it.
            keys.Add("ArrowUp");
            keys.Add("ArrowDown");
            keys.Add("PageUp");
            keys.Add("PageDown");
            if (_hasExplicitMin) keys.Add("Home");
            if (_hasExplicitMax) keys.Add("End");
        }

        try
        {
            await _js.BitUtilsRegisterSpinInput(InputElement, [.. keys], registration.Item4);
            _registeredPreventKeys = registration;
        }
        catch { } // JS is unavailable (e.g. a disconnected circuit); the keys still work, only with their browser default side effects.
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TValue result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        // Reset the preserved display text. It is set again below only when the text the user typed
        // still represents exactly the value that got committed.
        ClearPreservedDisplayValue();
        _keepDisplayValueOnNextChange = false;

        var originalValue = value;
        var digitsNormalized = false;

        if (DigitsNormalizer is not null)
        {
            value = DigitsNormalizer(value);
            digitsNormalized = string.Equals(value, originalValue, StringComparison.Ordinal) is false;
        }
        else if (NormalizeDigits)
        {
            // The Arabic decimal separator becomes the decimal separator of the culture the text is read in next:
            // the field's own for the plain text, and the formatting culture's for a NumberFormat (whose separators
            // MapCultureSeparatorsToInvariant maps below). A '.' would be no separator at all in a culture like fa-IR,
            // so a fraction typed there could never be parsed.
            var decimalSeparator = (NumberFormat is null ? ValueCulture : FormatCulture).NumberFormat.NumberDecimalSeparator;
            value = NormalizeUnicodeDigits(value, decimalSeparator);
            digitsNormalized = string.Equals(value, originalValue, StringComparison.Ordinal) is false;
        }

        if (NumberFormat is not null)
        {
            // Accounting-style formats render negative values in parentheses (e.g. "($1,234)" for the
            // en-US "C" format). CleanValue below only extracts digits, dots and minus signs, so the
            // negativity carried by the parentheses has to be detected first and restored afterwards.
            var openParenIndex = value?.IndexOf('(') ?? -1;
            var isParenthesizedNegative = openParenIndex >= 0 && (value?.IndexOf(')') ?? -1) > openParenIndex;

            // The formatted display is produced with the current culture (e.g. "1.234,50" in German),
            // so its culture-specific separators have to be mapped back to the invariant form before
            // the symbol stripping and the invariant parse.
            value = CleanValue(MapCultureSeparatorsToInvariant(value));

            if (isParenthesizedNegative && value.HasValue() && value![0] is not '-')
            {
                value = $"-{value}";
            }
        }

        // The input collapsed to an empty string purely because a transformation stripped its
        // contents: digit normalization (e.g. an Arabic thousands separator "٬" typed on its own, or
        // a custom normalizer removing units/symbols) or the NumberFormat symbol cleaning (e.g. "abc"
        // containing no digits at all). For nullable types BindConverter would happily turn "" into
        // null, silently clearing the value. Since the user did type something non-empty, surface a
        // parse error instead so the value is not silently lost.
        if (value.HasNoValue() && originalValue.HasValue())
        {
            result = default;
            parsingErrorMessage = string.Format(CultureInfo.InvariantCulture, ParsingErrorMessage, DisplayName ?? FieldIdentifier.FieldName);
            return false;
        }

        // A NumberFormat leaves nothing but digits, a dot and a minus sign behind (CleanValue above), so
        // that branch always parses invariant; the plain text is parsed in the culture it was written in.
        var parseCulture = NumberFormat is null ? ValueCulture : CultureInfo.InvariantCulture;

        if (TryConvertToValue(value, parseCulture, out result) is false)
        {
            // A number carrying whitespace between its digit groups ("1 234", or the non-breaking and
            // narrow no-break spaces that spreadsheets and web pages use for grouping) is a perfectly
            // ordinary thing to paste into a number field, yet the invariant parse rejects it. Retrying
            // without the whitespace rescues that input. Only whitespace is removed, so nothing that
            // is not a plain number starts parsing, and no separator whose meaning differs per culture
            // is reinterpreted.
            var unspaced = RemoveWhiteSpace(value);
            var canRetryUnspaced = string.Equals(unspaced, value, StringComparison.Ordinal) is false && unspaced.HasValue();
            if (canRetryUnspaced is false || TryConvertToValue(unspaced, parseCulture, out result) is false)
            {
                // A number too large or too small for the value type is clamped to the end of its range
                // it ran past, exactly as a number outside an explicit Min/Max is - the type's own range
                // is the bound the field can never let the value escape. NoClamp is what asks for an
                // out-of-range value to be reported instead, and a value that does not fit the type
                // cannot be handed to a validator either, so there it stays a parse error.
                if (NoClamp || TryGetTypeBoundOf(canRetryUnspaced ? unspaced : value, parseCulture, out result!) is false)
                {
                    parsingErrorMessage = string.Format(CultureInfo.InvariantCulture, ParsingErrorMessage, DisplayName ?? FieldIdentifier.FieldName);
                    return false;
                }
            }
        }

        {
            // The invariant culture parses "NaN" and "Infinity" into valid float/double values, but a
            // NaN value would escape the min/max clamping entirely (every NaN comparison is false) and
            // neither is meaningful numeric input, so both are rejected as unparsable.
            if ((result is double d && double.IsFinite(d) is false) ||
                (result is float f && float.IsFinite(f) is false))
            {
                result = default;
                parsingErrorMessage = string.Format(CultureInfo.InvariantCulture, ParsingErrorMessage, DisplayName ?? FieldIdentifier.FieldName);
                return false;
            }

            var parsedValue = result;

            result = Snap(result!);

            // The precision rounding runs before the clamping, so that it cannot push the committed
            // value back out of the range afterwards (with Max=1.005 and Precision=2, rounding a
            // clamped 1.005 would commit 1.01, i.e. a value above the Max the field promises).
            result = Normalize(result);

            // NoClamp lets an out-of-range typed value through so that the form validation can report
            // it. The bounds still apply to every other way of changing the value (stepping, Home/End).
            if (NoClamp is false)
            {
                result = CheckMinAndMax(result);
            }

            // While typing in Immediate mode the value is committed on every keystroke, which would
            // otherwise reformat the input text under the caret and make intermediate states
            // unreachable - typing "1." would immediately snap back to "1", so a decimal could never
            // be typed at all. The raw text is therefore kept visible as long as it still parses into
            // exactly the committed value (i.e. no clamping, snapping or rounding altered it).
            if (Immediate
                && _hasFocus
                && NumberFormat is null
                && digitsNormalized is false
                && originalValue.HasValue()
                && EqualityComparer<TValue>.Default.Equals(parsedValue, result))
            {
                SetPreservedDisplayValue(originalValue, result, transient: true);
            }

            // Keep the user's original text visible in the input when digit normalization was the
            // only transformation, i.e. the parsed number wasn't altered by min/max clamping or
            // precision rounding. This avoids visibly converting the typed digits (culture-agnostic,
            // since it compares the numeric values rather than their formatted strings) while still
            // updating the bound .NET value to the normalized number.
            // When NumberFormat is set the formatted string takes precedence (e.g. on focus-out the
            // field should show "123.00" rather than the raw typed digits), so the original text is
            // only preserved when no further formatting will be applied.
            // Crucially, the original text is only preserved when it is digit-equivalent to the
            // canonical value (see IsDisplayDigitEquivalent). This prevents an arbitrary custom
            // DigitsNormalizer (or one that strips units/symbols/aliases) from showing one thing while
            // a different number is bound - the visible text and the bound value must represent the
            // same number.
            if (digitsNormalized
                && NumberFormat is null
                && EqualityComparer<TValue>.Default.Equals(parsedValue, result)
                && IsDisplayDigitEquivalent(originalValue, result))
            {
                SetPreservedDisplayValue(originalValue, result);
            }

            parsingErrorMessage = null;
            return true;
        }
    }

    /// <summary>
    /// Removes every Unicode whitespace character (including the non-breaking and narrow no-break
    /// spaces commonly used as digit group separators) from the value.
    /// </summary>
    private static string? RemoveWhiteSpace(string? value)
    {
        if (value.HasNoValue()) return value;

        var sb = new System.Text.StringBuilder(value!.Length);
        foreach (var c in value!)
        {
            if (char.IsWhiteSpace(c)) continue;

            sb.Append(c);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Keeps <paramref name="originalValue"/> (the exact text the user typed) visible in the input
    /// instead of the canonical formatting of <paramref name="value"/>, for as long as the value stays
    /// the one this text produced.
    /// </summary>
    private void SetPreservedDisplayValue(string? originalValue, TValue value, bool transient = false)
    {
        _displayValue = originalValue;
        _displayValueSource = value;

        // A transient preservation only exists to keep the caret usable while the user is still
        // typing; it is dropped as soon as the field loses focus so the canonical (and possibly
        // formatted) value becomes visible again, as it does in the regular on-commit flow.
        _displayValueIsTransient = transient;



        // The value assignment that immediately follows this parse (raised through OnValueChanged) is
        // the one that produced this preserved text, so it must not clear it. Any later value change
        // comes from elsewhere (parent/model) and should discard it. When the parse did not actually
        // change the value, no OnValueChanged follows at all, so the flag must not be armed either -
        // it would otherwise be consumed by (and swallow the reset of) a later unrelated change.
        _keepDisplayValueOnNextChange = EqualityComparer<TValue>.Default.Equals(value, CurrentValue) is false;
    }

    /// <summary>
    /// Drops any preserved user-typed text so that the canonical (and possibly formatted) rendering
    /// of the current value becomes visible again.
    /// </summary>
    private void ClearPreservedDisplayValue()
    {
        _displayValue = null;
        _displayValueSource = default;
        _displayValueIsTransient = false;
    }

    /// <summary>
    /// Returns the value for the aria-valuenow attribute, which per the ARIA spec must be a plain
    /// decimal number, so it is always rendered with the invariant culture.
    /// </summary>
    private string? GetAriaValueNow()
    {
        // AriaValueNow is a TValue?, which for a non-nullable TValue (int, double, ...) is that very
        // type and so is never null. Falling back on a null check would therefore answer with its
        // default - 0 - for every field not bound to a nullable type, making aria-valuenow report zero
        // no matter what the field holds. Whether the parameter was given at all is the real question.
        var value = HasNotBeenSet(nameof(AriaValueNow)) ? CurrentValue : AriaValueNow;

        return value is null ? null : BindConverter.FormatValue(value, CultureInfo.InvariantCulture)?.ToString();
    }

    /// <summary>
    /// The aria-valuemin/valuemax attributes render only when an explicit Min/Max is provided
    /// (announcing the underlying type's extremes would be noise) and, like aria-valuenow,
    /// must be plain invariant decimal numbers.
    /// </summary>
    private string? GetAriaValueMin()
    {
        return _hasExplicitMin ? BindConverter.FormatValue(GetOrderedBounds().Min, CultureInfo.InvariantCulture)?.ToString() : null;
    }

    private string? GetAriaValueMax()
    {
        return _hasExplicitMax ? BindConverter.FormatValue(GetOrderedBounds().Max, CultureInfo.InvariantCulture)?.ToString() : null;
    }

    /// <summary>
    /// Returns the value for the aria-valuetext attribute. Per the ARIA authoring practices it should
    /// only be present when the plain number would be ambiguous or incomplete - i.e. when the visible
    /// text (formatted or user-typed non-Latin digits) differs from the aria-valuenow number.
    /// </summary>
    private string? GetAriaValueText(string? display, string? valueNow)
    {
        if (AriaValueText.HasValue()) return AriaValueText;

        // An empty field has no value to describe, and an empty aria-valuetext is worse than none at all:
        // it is a text alternative, so a screen reader reads it in place of the (absent) number.
        if (display.HasNoValue()) return null;

        return string.Equals(display, valueNow, StringComparison.Ordinal) ? null : display;
    }

    /// <summary>
    /// Returns the string to display in the input. When digit normalization preserved the user's
    /// original text (see <see cref="TryParseValueFromString"/>), that text is shown as long as it
    /// still corresponds to the current value; otherwise the regular formatted value is used.
    /// </summary>
    private string? GetDisplayValueAsString()
    {
        // Text typed but not committed yet (Immediate with a DebounceTime/ThrottleTime) is what the
        // input is showing, and what every render has to keep showing until its commit lands.
        if (_uncommittedImmediateText is not null && _hasFocus) return _uncommittedImmediateText;

        return GetCommittedDisplayValueAsString();
    }

    /// <summary>
    /// The text the value attribute of the input carries, which is what it shows (<see cref="GetDisplayValueAsString"/>)
    /// but for the time a <see cref="NumberFormat"/>'s plain number was swapped in by the browser as the focus came in
    /// (<see cref="GetPlainText"/>, data-bit-focus-value): until something is typed or the value changes, the attribute
    /// keeps the formatted text it carried before the focus. Blazor writes an attribute into the element only when it
    /// differs from the one rendered before, so the render the focus causes - a round trip later, when the first keys
    /// typed are already in the input - writes nothing over them; swapped in by that render, the plain number would
    /// replace what was typed. The browser puts the formatted text back as the focus leaves untouched.
    /// </summary>
    private string? GetInputValueAsString(string? display) => _plainTextSwappedInBrowser ? CurrentValueAsString : display;

    /// <summary>
    /// The text of the committed value, which is what the input shows whenever nothing typed is
    /// waiting on its commit (see <see cref="GetDisplayValueAsString"/>).
    /// </summary>
    private string? GetCommittedDisplayValueAsString()
    {
        if (_displayValue is not null
            && NumberFormat is null
            && EqualityComparer<TValue>.Default.Equals(CurrentValue, _displayValueSource))
        {
            return _displayValue;
        }

        var current = CurrentValueAsString;

        // A NumberFormat is a presentation concern: "$1,234" or "001363" is how the value should read,
        // not what the user should have to edit around. While the field is focused the plain number is
        // shown instead, and the formatted rendering comes back on the way out.
        if (_hasFocus is false) return current;

        return GetPlainText() ?? current;
    }

    /// <summary>
    /// The plain number a field with a <see cref="NumberFormat"/> shows in place of its formatted text while it is
    /// focused, or null where nothing is swapped: without a NumberFormat, with <see cref="NoSelectOnFocus"/> (without
    /// the select-all, swapping the text on focus would move the caret the user just placed, and keeping the text
    /// stable then matters more), on an empty field, and on a string the user typed that failed to parse, which is
    /// still sitting in the input (CurrentValueAsString returns it verbatim) and must stay there for them to correct.
    /// </summary>
    private string? GetPlainText()
    {
        if (NumberFormat is null || NoSelectOnFocus || CurrentValue is null) return null;

        if (string.Equals(CurrentValueAsString, FormatValueAsString(CurrentValue), StringComparison.Ordinal) is false) return null;

        return BindConverter.FormatValue(CurrentValue, ValueCulture)?.ToString();
    }

    /// <summary>
    /// Determines whether <paramref name="originalValue"/> (the raw text the user typed) is merely a
    /// non-Latin-digit rendering of <paramref name="value"/> (the canonical bound number). It is used
    /// to decide whether the original text is safe to keep visible: only when mapping its Unicode
    /// decimal digits to Latin reproduces the canonical formatted value exactly. This guards against a
    /// custom <see cref="DigitsNormalizer"/> (or any transformation that strips units, symbols, spaces
    /// or aliases) leaving pre-normalized text visible while a different number is bound.
    /// </summary>
    private bool IsDisplayDigitEquivalent(string? originalValue, TValue value)
    {
        return string.Equals(NormalizeUnicodeDigits(originalValue, ValueCulture.NumberFormat.NumberDecimalSeparator), FormatValueAsString(value), StringComparison.Ordinal);
    }

    protected override string? FormatValueAsString(TValue? value)
    {
        if (value is null) return null;

        // The displayed text must round-trip through TryParseValueFromString, which parses the plain value
        // with the very same culture. Left to the thread it would render "1,5" in e.g. a German culture and
        // then fail to parse (or worse, parse as 15, since ',' is the invariant group separator), which is
        // why the default here is the invariant culture rather than the current one.
        if (NumberFormat is null) return BindConverter.FormatValue(value, ValueCulture)?.ToString();

        var culture = FormatCulture;

        return _typeOfValue == typeof(byte) ? Convert.ToByte(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(sbyte) ? Convert.ToSByte(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(short) ? Convert.ToInt16(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(ushort) ? Convert.ToUInt16(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(int) ? Convert.ToInt32(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(uint) ? Convert.ToUInt32(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(long) ? Convert.ToInt64(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(ulong) ? Convert.ToUInt64(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(float) ? Convert.ToSingle(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(decimal) ? Convert.ToDecimal(value).ToString(NumberFormat, culture)
             : _typeOfValue == typeof(double) ? Convert.ToDouble(value).ToString(NumberFormat, culture)
             : "0";
    }

    /// <summary>
    /// Whether the input is currently showing anything at all - either a value or a string the user
    /// typed that failed to parse and is still sitting there to be corrected. It is what decides
    /// whether there is something for the clear button (and the Escape key) to clear.
    /// </summary>
    private bool HasVisibleText() => GetDisplayValueAsString().HasValue();

    // The two cultures the field works in, and why they are not the same one by default. The plain text of
    // the input has to round-trip through the parse below, which is what Blazor's own numeric binding does
    // with the invariant culture; a NumberFormat, on the other hand, is a rendering for the reader and has
    // always followed the thread. An explicit Culture pins both to it.
    // Without the text box the buttons are the whole component, so a HideInput field that was given no Mode
    // would render nothing a user can see or reach. It falls back to the compact stack instead.
    private BitSpinButtonMode? EffectiveMode => HideInput ? (Mode ?? BitSpinButtonMode.Compact) : Mode;

    private CultureInfo ValueCulture => Culture ?? CultureInfo.InvariantCulture;

    private CultureInfo FormatCulture => Culture ?? CultureInfo.CurrentCulture;

    // A number is never a word, so the text-editing helpers of a soft keyboard have nothing to correct here
    // and only get in the way: a red squiggle under a perfectly good figure, or a capital letter offered for
    // a field that accepts no letters. A consumer who wants them back writes them into InputHtmlAttributes.
    private string SpellCheck => GetSplattedInputAttribute("spellcheck") ?? "false";

    private string AutoCorrect => GetSplattedInputAttribute("autocorrect") ?? "off";

    private string AutoCapitalize => GetSplattedInputAttribute("autocapitalize") ?? "off";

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

    /// <summary>
    /// The ids the input points aria-describedby at, in reading order: what is wrong with the value first,
    /// then the visible hint, then the screen-reader-only one. A consumer is free to write the attribute on
    /// the input by hand, so whatever they wrote is kept and these ids are added to it rather than replacing
    /// it - the attribute is a list of ids.
    /// </summary>
    private string? AriaDescribedBy
    {
        get
        {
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
                // The unit or the currency sits beside the field rather than inside its value, so without
                // this a screen reader reads out a bare number and never says what it is counted in. A
                // template takes the whole slot over, id and all, so there is nothing left to point at.
                PrefixTemplate is null && Prefix.HasValue() ? _PrefixId : null,
                SuffixTemplate is null && Suffix.HasValue() ? _SuffixId : null);
        }
    }

    // The forced invalid state and the one the base class derives from the EditContext are the same thing to
    // a screen reader; the base class writes the latter into the splatted attributes, so the value of the
    // consumer is read back here instead of being overwritten by the explicit attribute of the input.
    private string? AriaInvalid => HasError ? "true" : GetSplattedInputAttribute("aria-invalid");

    // A live region only announces what changes inside it after it is already on the page: one that arrives
    // with its text already in it is regularly missed altogether. The region is therefore always rendered and
    // only its text comes and goes. In HideInput mode the value takes it over, since a hidden input is not
    // exposed to assistive technologies at all and nothing else would ever announce the spinning.
    // The same goes for a step taken while the input is not focused (a tap on a touch screen, a button an
    // assistive technology activated), until the input takes the focus back and announces the value itself.
    // A rejection or a busy state is said along with that value rather than in place of it: the region is the
    // only thing announcing the value then, and a state that hid it would leave every step taken in silence.
    // For the same reason the two states are said along with each other: a rejected value is often exactly the
    // one being checked again, and a rejection that hid the busy state would leave that check unannounced.
    private string? LiveText
    {
        get
        {
            var busy = Loading ? (LoadingAriaLabel.HasValue() ? LoadingAriaLabel : BitStrings.Current.Loading) : null;
            var error = ErrorLiveText;
            var state = error is not null && busy is not null ? $"{error}, {busy}" : error ?? busy;
            var value = HideInput || _announceValue ? GetDisplayValueAsString() : null;

            if (state.HasNoValue()) return value;

            return value.HasValue() ? $"{value}, {state}" : state;
        }
    }

    private string? AriaBusy => Loading ? "true" : GetSplattedInputAttribute("aria-busy");

    // The spinbutton role replaces the native role of the input, and with it the readonly attribute's own
    // mapping into the accessibility tree, so the state is written out - the same reasoning that writes out
    // aria-required. InputReadOnly is deliberately not included: it only stops the text being typed into,
    // while the arrows and the buttons go on changing the value, so the widget is not read-only at all.
    private string? AriaReadOnly => ReadOnly ? "true" : GetSplattedInputAttribute("aria-readonly");

    private string? AriaRequired => Required ? "true" : GetSplattedInputAttribute("aria-required");

    private string? AriaDisabled => GetInputAriaDisabled(Disabled);

    // The parameter is the hint of the component, but the attribute is one a consumer may just as well have
    // splatted in through InputHtmlAttributes; an unset parameter reads theirs back rather than erasing it.
    private string? EffectiveEnterKeyHint => EnterKeyHint ?? GetSplattedInputAttribute("enterkeyhint");

    // aria-labelledby takes precedence over aria-label, so pointing at the visible label while a name of
    // its own was given would quietly throw that name away. The visible label keeps naming the input
    // through the for/id pair either way, which is what the label element is for.
    private string? LabelledBy => (Label.HasValue() || LabelTemplate is not null) && AriaLabel.HasNoValue()
                                    ? _LabelId
                                    : null;

    /// <summary>
    /// The effective range, with the bounds ordered so that a misconfigured Min greater than Max
    /// simply describes the same (swapped) range rather than an empty one - matching
    /// <see cref="CheckMinAndMax"/>, which is what actually keeps the value inside it.
    /// </summary>
    private (TValue Min, TValue Max) GetOrderedBounds()
    {
        return Comparer<TValue>.Default.Compare(_min, _max) <= 0 ? (_min, _max) : (_max, _min);
    }

    /// <summary>
    /// Whether <paramref name="value"/> sits at (or beyond) the maximum, i.e. incrementing can no
    /// longer move it. Only an explicit <see cref="Max"/> counts: the numeric type's own extreme is
    /// an overflow guard rather than a bound the user is meant to be told about.
    /// </summary>
    private bool IsAtMax(TValue? value)
    {
        if (_hasExplicitMax is false || value is null) return false;

        return Comparer<TValue>.Default.Compare(value, GetOrderedBounds().Max) >= 0;
    }

    /// <summary>
    /// Whether <paramref name="value"/> sits at (or below) the minimum, i.e. decrementing can no
    /// longer move it.
    /// </summary>
    private bool IsAtMin(TValue? value)
    {
        if (_hasExplicitMin is false || value is null) return false;

        return Comparer<TValue>.Default.Compare(value, GetOrderedBounds().Min) <= 0;
    }



    private async Task HandleOnStringValueSet(string? value)
    {
        var args = new ChangeEventArgs() { Value = value };

        // The text typed is what the value attribute stands for from here (Blazor took it in as the attribute's
        // value as the event came in), so the plain number the browser swapped in is no longer one to keep the
        // formatted text in place of (see GetInputValueAsString).
        _plainTextSwappedInBrowser = false;

        if (Immediate)
        {
            // The input's value is bound, so every render of this component writes the value the
            // component holds back into the element. While a DebounceTime or ThrottleTime waits the
            // commit out, that is still the value from before the keystroke - and writing it back
            // wipes what is being typed, leaving only what was typed since the last render. Keeping
            // the text until its own commit lands makes those renders write back exactly what the
            // user has in front of them.
            _uncommittedImmediateText = value;

            await HandleOnStringValueInputAsync(args);
        }
        else
        {
            await HandleOnStringValueChangeAsync(args);
        }
    }

    /// <summary>
    /// Handles the keys in the order they were pressed. A key handler awaits a round trip before it decides
    /// (<see cref="CommitPendingInputValue"/> reads the live text of the input, the consumer's OnKeyDown may await
    /// anything), and every key arrives as an event of its own, so a key pressed while that round trip is out would
    /// otherwise be handled first: an ArrowUp on a value at the Max followed at once by Home would land on the Min
    /// and then step from there, the blocked ArrowUp running after the Home that was pressed after it. So each key
    /// waits for the one before it to be handled.
    /// </summary>
    private Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        var previous = _pendingKeyDown;

        // The dispatcher runs one handler at a time, so reading and replacing the pending key needs no lock; a key
        // with none in front of it starts at once, which keeps the common case synchronous up to its first await.
        var current = previous.IsCompleted ? HandleOnKeyDownCore(e) : HandleOnKeyDownAfter(previous, e);

        _pendingKeyDown = current;

        return current;
    }

    private async Task HandleOnKeyDownAfter(Task previous, KeyboardEventArgs e)
    {
        // A key whose handling failed has had its failure reported through its own event; the next one is handled all
        // the same, as it would have been had the two not overlapped.
        try { await previous; } catch { }

        if (IsDisposed) return;

        await HandleOnKeyDownCore(e);
    }

    private async Task HandleOnKeyDownCore(KeyboardEventArgs e)
    {
        if (Disabled) return;

        // The consumer callback is invoked for every key (even the ones handled below as value
        // commands) and before the internal handling, so that it observes the same key sequence a
        // plain input would report.
        await OnKeyDown.InvokeAsync(e);

        // Enter is the commit gesture of a text input, and it stays one even on a read-only field
        // (where there is nothing to commit but the consumer may still want to act on it), so it is
        // handled before the ReadOnly guard that stops the value-changing keys below.
        if (e.Key is "Enter" && HasModifier(e) is false && OnEnter.HasDelegate)
        {
            // The browser raises its change event on Enter, but only for text that actually differs
            // from what it last committed; reading the live text makes the callback observe the typed
            // value in every case, including the Immediate mode where nothing is pending at all.
            if (ReadOnly is false && InvalidValueBinding() is false)
            {
                await CommitPendingInputValue();

                if (IsDisposed) return;
            }

            await OnEnter.InvokeAsync(e);
            return;
        }

        // Escape is handled the same way round as Enter, and for the same reason: the consumer sees it even
        // on a read-only field, and before the field acts on it. The clear button is deliberately kept out
        // of the tab order (like the spin buttons), so Escape is the keyboard path to the clear action, as
        // it is in BitSearchBox - it only acts when the button is actually rendered, i.e. there is something
        // to clear and the field is not read-only.
        if (e.Key is "Escape" && HasModifier(e) is false)
        {
            await OnEscape.InvokeAsync(e);

            if (IsDisposed) return;

            if (ClearsOnEscape() is false) return;

            await HandleOnClearButtonClick();
            return;
        }

        if (ReadOnly || InvalidValueBinding()) return;

        switch (e.Key)
        {
            // A modifier turns an arrow into a text-editing command rather than a spin (Shift+ArrowUp
            // extends the selection to the start of the text, and Ctrl/Alt combinations belong to the
            // browser and the OS), so those are left alone - as they are for PageUp/PageDown below.
            case "ArrowUp":
                if (HasModifier(e)) return;
                // On key auto-repeat the input text cannot have changed since the previous step, so
                // the JS roundtrip that reads the live text is skipped.
                if (e.Repeat is false)
                {
                    await CommitPendingInputValue();
                }
                // The value is already sitting on the bound this key steps towards, exactly as for the
                // spin button that goes inert there: nothing changes, so nothing is reported either.
                if (IsSpinBlocked(isIncrement: true)) break;

                await ChangeValueAsync(+1);

                if (OnIncrement.HasDelegate)
                {
                    await OnIncrement.InvokeAsync(CurrentValue);
                }
                break;

            case "ArrowDown":
                if (HasModifier(e)) return;
                if (e.Repeat is false)
                {
                    await CommitPendingInputValue();
                }
                if (IsSpinBlocked(isIncrement: false)) break;

                await ChangeValueAsync(-1);

                if (OnDecrement.HasDelegate)
                {
                    await OnDecrement.InvokeAsync(CurrentValue);
                }
                break;

            // PageUp/PageDown change the value by a larger step than the arrow keys (per the ARIA
            // spinbutton pattern): the PageStep when provided, otherwise 10 times the regular Step.
            // A modifier key means the user is not spinning (e.g. Shift+PageUp extends a selection),
            // so those combinations are left to the browser.
            case "PageUp":
                if (HasModifier(e)) return;
                if (e.Repeat is false)
                {
                    await CommitPendingInputValue();
                }
                if (IsSpinBlocked(isIncrement: true)) break;

                if (_hasPageStep) await ChangeValueAsync(+1, _pageStep); else await ChangeValueAsync(+10, _step);

                if (OnIncrement.HasDelegate)
                {
                    await OnIncrement.InvokeAsync(CurrentValue);
                }
                break;

            case "PageDown":
                if (HasModifier(e)) return;
                if (e.Repeat is false)
                {
                    await CommitPendingInputValue();
                }
                if (IsSpinBlocked(isIncrement: false)) break;

                if (_hasPageStep) await ChangeValueAsync(-1, _pageStep); else await ChangeValueAsync(-10, _step);

                if (OnDecrement.HasDelegate)
                {
                    await OnDecrement.InvokeAsync(CurrentValue);
                }
                break;

            // Home/End jump to the minimum/maximum (per the ARIA spinbutton pattern), but only when an
            // explicit Min/Max is provided - jumping to the underlying type's extreme (e.g.
            // int.MinValue) would hardly ever be what the user wants. Modified keys (e.g. Shift+Home
            // selecting to the start of the text) keep their standard text-editing behavior.
            case "Home":
                if (HasModifier(e) || _hasExplicitMin is false) return;
                await SetBoundValueAsync(_min);
                break;

            case "End":
                if (HasModifier(e) || _hasExplicitMax is false) return;
                await SetBoundValueAsync(_max);
                break;

            default:
                break;
        }
    }

    private static bool HasModifier(KeyboardEventArgs e) => e.ShiftKey || e.CtrlKey || e.AltKey || e.MetaKey;

    // Whether a plain Escape clears the field: only where the clear button it stands in for is drawn. The input
    // carries the answer as data-bit-esc, so the key is claimed from a dialog around the field exactly then.
    private bool ClearsOnEscape() => ReadOnly is false
                                     && InvalidValueBinding() is false
                                     && ShowClearButton
                                     && HasVisibleText();

    private async Task HandleOnKeyUp(KeyboardEventArgs e)
    {
        if (Disabled) return;

        await OnKeyUp.InvokeAsync(e);
    }

    private async Task HandleOnClick(MouseEventArgs e)
    {
        if (Disabled) return;

        await OnClick.InvokeAsync(e);
    }

    /// <summary>
    /// Clicking anywhere on the field - its prefix, suffix, icon or the padding around the text - puts
    /// the caret in the input, the way a native text field behaves. The input itself and the buttons
    /// take care of their own focus, so this only ever has an effect on the decorative parts.
    /// </summary>
    private async Task HandleOnInputContainerClick()
    {
        // A click that bubbled up from a spin button is the button's own: its press has already put the focus where it
        // belongs, or deliberately left it where it was - a touch tap, so that no soft keyboard slides up, and an
        // assistive technology's activation (see HandleOnPointerDown and HandleOnButtonClick).
        if (_isSpinButtonClick)
        {
            _isSpinButtonClick = false;
            return;
        }

        // Clicking the input itself already focused it, so the interop round trip is skipped there.
        if (Disabled || HideInput || _hasFocus) return;

        await InputElement.FocusSafelyAsync();
    }

    /// <summary>
    /// Activates an increment/decrement button from everything that is not a pointer. The buttons are
    /// driven by pointer events, which is what the press-and-hold continuous spin needs, but a keyboard
    /// activation (Enter/Space on the focused button), an assistive technology's own one (a double tap
    /// in TalkBack or VoiceOver, a browse-mode Enter in NVDA or JAWS, a voice command) and a
    /// programmatic <c>click()</c> all arrive as a bare click with no pointer sequence behind them, so
    /// the button would otherwise do nothing at all for any of them.
    /// A click a real pointer produced carries a detail of at least one and is ignored here: the
    /// pointerdown that preceded it has already stepped the value.
    /// </summary>
    private async Task HandleOnButtonClick(MouseEventArgs e, bool isIncrement)
    {
        // Set before anything else: the same click reaches HandleOnInputContainerClick next, as it bubbles.
        _isSpinButtonClick = true;

        if (e.Detail != 0) return;

        if (Disabled || ReadOnly || InvalidValueBinding()) return;

        if (IsSpinBlocked(isIncrement)) return;

        // The activation leaves the focus on the button (or wherever the assistive technology keeps it),
        // so the spinbutton is not the element being read and would change its value in silence.
        if (_hasFocus is false) _announceValue = true;

        await ChangeValueAndInvokeEvents(isIncrement);
    }

    /// <summary>
    /// Sets the value straight to one of the range bounds (used by the Home/End keys).
    /// </summary>
    private async Task SetBoundValueAsync(TValue bound)
    {
        ClearPreservedDisplayValue();

        _uncommittedImmediateText = null;

        var previous = CurrentValue;

        CurrentValue = CheckMinAndMax(bound);

        _selfValueChangeVersion++;
        _isSelfValueChangePending = true;

        StateHasChanged();

        await NotifyBoundReached(previous);
    }

    /// <summary>
    /// Raises <see cref="OnMaxReached"/>/<see cref="OnMinReached"/> when the value has just landed on
    /// a bound it was not already sitting on, so a consumer hears about the ceiling (or the floor)
    /// exactly once per approach rather than on every further attempt to pass it.
    /// </summary>
    private async Task NotifyBoundReached(TValue? previousValue)
    {
        if (OnMaxReached.HasDelegate && IsAtMax(CurrentValue) && IsAtMax(previousValue) is false)
        {
            await OnMaxReached.InvokeAsync(CurrentValue);
        }

        if (OnMinReached.HasDelegate && IsAtMin(CurrentValue) && IsAtMin(previousValue) is false)
        {
            await OnMinReached.InvokeAsync(CurrentValue);
        }
    }

    /// <summary>
    /// Commits the text of an input or change event, which is where the text kept visible for a
    /// pending commit (see <see cref="HandleOnStringValueSet"/>) stops being needed. A commit
    /// carrying older text than what has been typed since leaves it in place, so those newer
    /// keystrokes are not wiped by the render this commit causes.
    /// </summary>
    protected override async Task HandleOnStringValueChangeAsync(ChangeEventArgs e)
    {
        if (string.Equals(e.Value?.ToString(), _uncommittedImmediateText, StringComparison.Ordinal))
        {
            _uncommittedImmediateText = null;
        }

        await base.HandleOnStringValueChangeAsync(e);
    }

    /// <summary>
    /// Commits the text currently sitting in the input element before a step is applied. Without the
    /// Immediate mode, typed text only commits on blur/Enter, so stepping right after typing would
    /// otherwise apply to the stale previous value instead of what the user currently sees.
    /// The live text is read through JS; when that is unavailable (prerendering) it comes back empty
    /// and the step simply applies to the last committed value.
    /// </summary>
    private async Task CommitPendingInputValue()
    {
        // A step this component has just taken may not be on screen yet: the render that carries it is
        // a round trip of its own in a Server circuit. The text read back here would then be the value
        // from BEFORE that step, and committing it would undo it - a user spinning with the arrow keys
        // (or the buttons) faster than that round trip would silently lose steps. Nothing can have been
        // typed in that gap either, so the read waits until the step has been rendered.
        if (_isSelfValueChangePending) return;

        // Reading the input is a round trip of its own, and the component can step again while it is
        // in flight (each key arrives as its own event). A read that overlaps a step of this component
        // describes a value that is already out of date, so it is discarded rather than committed.
        var version = _selfValueChangeVersion;

        string? liveValue = null;
        try
        {
            liveValue = await _js.BitUtilsGetProperty(InputElement, "value");
        }
        catch (JSDisconnectedException) { } // the circuit is gone, the last committed value is used
        catch (InvalidOperationException) { } // JS interop is unavailable during prerendering
        catch (JSException) { } // the element is gone or the property read failed, the last committed value is used

        if (liveValue.HasNoValue() || version != _selfValueChangeVersion) return;

        // Compared against the COMMITTED value's text, not what the input is kept showing: text typed
        // in Immediate mode whose DebounceTime/ThrottleTime has not run out yet is exactly what the
        // input shows, and it is the very text that has to be committed before the step applies.
        if (string.Equals(liveValue, GetCommittedDisplayValueAsString(), StringComparison.Ordinal)) return;

        _uncommittedImmediateText = null;

        // Committed here and now, the text must not be committed a second time when the pending
        // debounce/throttle fires - that would overwrite the step about to be applied on top of it.
        ResetInputRateLimiter();

        await SetCurrentValueAsStringAsync(liveValue);
    }

    private async Task HandleOnBlur(FocusEventArgs e)
    {
        if (Disabled) return;

        await OnBlur.InvokeAsync(e);
    }

    private async Task HandleOnFocusIn(FocusEventArgs e)
    {
        if (Disabled) return;

        _announceValue = false;
        TakeFocus();
        await OnFocusIn.InvokeAsync(e);
    }

    private async Task HandleOnFocusOut(FocusEventArgs e)
    {
        if (Disabled) return;

        _hasFocus = false;

        _uncommittedImmediateText = null;

        // The browser put the formatted text back itself, if it was still untouched (see GetInputValueAsString).
        _plainTextSwappedInBrowser = false;

        // The text kept visible only to keep the caret usable while typing (Immediate mode) has served
        // its purpose; leaving the field is the commit point where the canonical value must show.
        if (_displayValueIsTransient)
        {
            ClearPreservedDisplayValue();
        }

        ClassBuilder.Reset();
        StyleBuilder.Reset();
        await OnFocusOut.InvokeAsync(e);
    }

    private async Task HandleOnFocus(FocusEventArgs e)
    {
        if (Disabled) return;

        TakeFocus();
        await OnFocus.InvokeAsync(e);
    }

    // The focusin always gets here; the focus, raised right before it, only while the page listens to it.
    private void TakeFocus()
    {
        _hasFocus = true;
        ClassBuilder.Reset();
        StyleBuilder.Reset();

        // The text was selected by the browser as the focus came in, and a NumberFormat's plain number swapped in
        // there too (see RegisterSelectOnFocus), which the render this focus causes must not do again; without the
        // listener (it is registered after the first render) that render is still what swaps it.
        _plainTextSwappedInBrowser = _registeredSelectOnFocus is true && GetPlainText() is not null;
    }

    private async Task HandleOnPointerDown(PointerEventArgs e, bool isIncrement)
    {
        if (Disabled || ReadOnly || InvalidValueBinding()) return;

        // The release is what ends the press, and it can arrive before this handler is done: everything
        // below awaits at least one interop round trip, and the pointerup event is dispatched in that
        // gap. Recording the press before anything is awaited is what lets the hold below see a release
        // that has already happened.
        _spinPress.Press();

        // Focus belongs on the input: it is the element carrying the spinbutton role and its value, so
        // keeping it focused is what lets a screen reader announce each change and lets the user carry
        // on with the arrow keys after a click. The buttons themselves suppress the browser's default
        // focus-on-press (see the pointerdown preventDefault in the markup) so this is the only focus
        // move that happens. With HideInput there is no input to focus, and the pressed button - which
        // is then a real tab stop - takes the focus instead.
        if (HideInput)
        {
            await (isIncrement ? _buttonIncrement : _buttonDecrement).FocusSafelyAsync();
        }
        else
        {
            // A finger tapping a spin button of a field it is not typing into wants the value stepped, not
            // the soft keyboard sliding up over half the screen - which is what focusing the input does on
            // a touch device. The focus stays where it is, so the value is announced through the live
            // region instead, the spinbutton not being focused to announce it itself.
            if (_hasFocus is false && e.PointerType is "touch")
            {
                _announceValue = true;
            }
            else if (_hasFocus is false)
            {
                await InputElement.FocusSafelyAsync();
            }

            // Since the press no longer moves focus out of the input, the browser no longer raises the
            // change event that would have committed freshly typed text. The step therefore has to read
            // the live text itself, exactly as the arrow keys and the wheel do, so that typing a number
            // and then clicking a spin button steps from what is on screen rather than from the stale
            // previously committed value.
            await CommitPendingInputValue();

            if (IsDisposed) return;
        }

        // The pending text was committed just above, so this is the first point where it is known
        // whether the value the user is looking at still has room to move in this direction.
        if (IsSpinBlocked(isIncrement)) return;

        await ChangeValueAndInvokeEvents(isIncrement);

        if (IsDisposed) return;

        // A click short enough to be released while the awaits above were pending is over: the single
        // step it asked for has been taken, and the hold does not start (see BitSpinPress).
        _spinPress.Hold(ContinuousSpinDelay, token => InvokeAsync(() => ContinuousChangeValue(isIncrement, token)));
    }

    // The press is over and nothing on screen says so, so the event renders nothing: every pass of the pointer over a
    // spin button ends here.
    private void HandleOnPointerUpOrOut()
    {
        SkipEventRender();

        _spinPress.Release();
    }

    // The wheel spins only the value of a field the user is editing (see HandleOnMouseWheel), so it is listened to only
    // then: a page scrolled over a form of number fields sends nothing to .NET for the fields it passes. The focus
    // handlers that flip _hasFocus render, which binds and unbinds it. Unbound, the attribute is left out altogether
    // (a default EventCallback), where a null handler would still be dispatched. Bound, it is the one callback made
    // the first time (_wheelCallback).
    private EventCallback<WheelEventArgs> WheelCallback
        => _hasFocus && Disabled is false && ReadOnly is false && NoMouseWheel is false
            ? (_wheelCallback.HasDelegate ? _wheelCallback : _wheelCallback = EventCallback.Factory.Create<WheelEventArgs>(this, HandleOnMouseWheel))
            : default;

    private async Task HandleOnMouseWheel(WheelEventArgs e)
    {
        if (Disabled || ReadOnly || NoMouseWheel || InvalidValueBinding()) return;
        if (e.ShiftKey is false) return;
        // The wheel only spins the value of the field the user is actually editing. Reacting to a
        // merely hovered field would silently change data while the user is scrolling the page.
        if (_hasFocus is false) return;

        // Holding Shift turns a vertical scroll into a horizontal one on macOS (and on a mouse with
        // a tilt wheel), so the gesture arrives on deltaX there. Either axis spins the value, which is
        // what makes the wheel work the same on every platform.
        var delta = e.DeltaY != 0 ? e.DeltaY : e.DeltaX;

        if (delta == 0) return;

        var isIncrement = (delta < 0) != InvertMouseWheel;

        await CommitPendingInputValue();

        // As for the keys and the buttons: the wheel cannot push the value past a bound it already
        // sits on, so it neither changes anything nor reports anything.
        if (IsSpinBlocked(isIncrement)) return;

        // The wheel is a spin like any other, so it reports through OnIncrement/OnDecrement as the
        // buttons and the arrow keys do - a consumer listening for "the user stepped the value"
        // should not have to special-case the input device it came from.
        await ChangeValueAndInvokeEvents(isIncrement);
    }

    private async Task HandleOnClearButtonClick()
    {
        if (Disabled || ReadOnly) return;

        await ClearValue();

        await InputElement.FocusSafelyAsync();

        await OnClear.InvokeAsync();
    }

    /// <summary>
    /// Wipes whatever the field is showing - a value or a string that failed to parse. It is shared by
    /// the clear button, the Escape key and the public <see cref="ClearAsync"/>, none of which should
    /// differ in what "clearing" means.
    /// </summary>
    private async Task ClearValue()
    {
        ClearPreservedDisplayValue();

        _uncommittedImmediateText = null;

        await HandleOnStringValueChangeAsync(new() { Value = string.Empty });
    }



    /// <summary>
    /// Repeats the value change while an increment/decrement button is held down. It is an iterative
    /// loop rather than a self-recursive call so that a long press cannot pile up an ever growing
    /// chain of pending async continuations.
    /// </summary>
    private async Task ContinuousChangeValue(bool isIncrement, CancellationToken token)
    {
        while (token.IsCancellationRequested is false && IsDisposed is false)
        {
            // A held button that has run the value into its bound has nothing left to do; stopping the
            // loop keeps it from spending the rest of the press re-raising OnIncrement/OnDecrement for
            // a value that no longer moves.
            if (IsSpinBlocked(isIncrement)) return;

            var valueBeforeStep = CurrentValue;

            await ChangeValueAndInvokeEvents(isIncrement);

            if (token.IsCancellationRequested || IsDisposed) return;

            // A step that moved nothing will not move anything on the next pass either, so the press
            // has run out of room even though no explicit bound reports it. That happens whenever the
            // grid and the range disagree - SnapToStep with a Max that is not a multiple of the Step
            // pins the value just below it - and without this the held button would spin forever,
            // re-raising OnIncrement/OnDecrement for a value that never changes again.
            if (EqualityComparer<TValue>.Default.Equals(CurrentValue, valueBeforeStep)) return;

            StateHasChanged();

            try
            {
                await Task.Delay(Math.Max(1, ContinuousSpinInterval), token);
            }
            catch (OperationCanceledException)
            {
                // The button was released while the next tick was pending; ending the loop here stops
                // the spin right away instead of waiting the interval out first.
                return;
            }
        }
    }

    /// <summary>
    /// Whether a step in the given direction is pointless because the value already sits at the bound
    /// it would move towards. It is what turns the corresponding spin button into its "at the bound"
    /// state and what keeps that button from raising events that cannot change anything.
    /// </summary>
    private bool IsSpinBlocked(bool isIncrement) => isIncrement ? IsAtMax(CurrentValue) : IsAtMin(CurrentValue);

    private async Task ChangeValueAndInvokeEvents(bool isIncrement)
    {
        await ChangeValueAsync(isIncrement ? +1 : -1);

        if (isIncrement && OnIncrement.HasDelegate)
        {
            await OnIncrement.InvokeAsync(CurrentValue);
        }

        if (isIncrement is false && OnDecrement.HasDelegate)
        {
            await OnDecrement.InvokeAsync(CurrentValue);
        }
    }

    private Task ChangeValueAsync(int factor)
    {
        return ChangeValueAsync(factor, _step);
    }

    private async Task ChangeValueAsync(int factor, TValue step)
    {
        var previousValue = CurrentValue;

        TValue result;

        if (_typeOfValue == typeof(float) || _typeOfValue == typeof(double))
        {
            // double covers the full range of both float and double; going out of range saturates to
            // an infinity which the clamp below brings back to the min/max bound.
            var r = Convert.ToDouble(CurrentValue) + (factor * Convert.ToDouble(step));

            var min = Convert.ToDouble(_min);
            var max = Convert.ToDouble(_max);
            r = r < min ? min : r > max ? max : r;

            result = (TValue)Convert.ChangeType(r, _typeOfValue, CultureInfo.InvariantCulture);
        }
        else if (_typeOfValue == typeof(decimal))
        {
            var current = Convert.ToDecimal(CurrentValue);
            var decimalStep = Convert.ToDecimal(step);

            decimal r;
            try
            {
                // The multiplication is inside the try as well: a PageUp with an oversized PageStep
                // can already blow the decimal range before anything is added to the current value.
                r = current + (factor * decimalStep);
            }
            catch (OverflowException)
            {
                // The delta itself is out of range, so its sign is the one of the direction the step
                // was going in (a negative Step reverses what the increment factor means).
                r = (factor > 0) == (decimalStep >= 0) ? Convert.ToDecimal(_max) : Convert.ToDecimal(_min);
            }

            var min = Convert.ToDecimal(_min);
            var max = Convert.ToDecimal(_max);
            r = r < min ? min : r > max ? max : r;

            result = (TValue)(object)r;
        }
        else
        {
            // All integral types (byte, sbyte, short, ushort, int, uint, long, ulong): decimal spans
            // the whole long.MinValue..ulong.MaxValue range, so the arithmetic can neither overflow
            // nor wrap around; the result is clamped before narrowing back to the target type. This
            // also avoids the int-promotion of small-type arithmetic (byte + byte is an int) that
            // cannot be unboxed back into the smaller TValue.
            var r = Convert.ToDecimal(CurrentValue) + (factor * Convert.ToDecimal(step));

            var min = Convert.ToDecimal(_min);
            var max = Convert.ToDecimal(_max);
            r = r < min ? min : r > max ? max : r;

            result = (TValue)Convert.ChangeType(r, _typeOfValue, CultureInfo.InvariantCulture);
        }

        result = Snap(result);

        // A step is rounded to the precision exactly as a typed value is (TryParseValueFromString), and before the
        // value is published: three steps of 0.1 add up to 0.30000000000000004 in floating point, which the binding
        // would otherwise receive while the input, normalized afterwards, shows 0.3.
        result = Normalize(result);

        result = CheckMinAndMax(result);

        // The value is being changed via the spin buttons / wheel / arrow keys, so any preserved
        // user-typed display text is no longer relevant and the formatted value should be shown.
        ClearPreservedDisplayValue();

        _uncommittedImmediateText = null;

        CurrentValue = result;

        // The new value only reaches the input with the render below, which is what
        // CommitPendingInputValue waits for before trusting the text it reads back.
        _selfValueChangeVersion++;
        _isSelfValueChangePending = true;

        StateHasChanged();

        await NotifyBoundReached(previousValue);
    }

    /// <summary>
    /// Converts a string into the value type, reporting a failure rather than raising one.
    /// <see cref="BindConverter"/> only has a fast path for a handful of types (short, int, long,
    /// float, double, decimal, ...); every other one - byte, sbyte, ushort, uint and ulong - goes
    /// through the type's <see cref="System.ComponentModel.TypeConverter"/>, which THROWS on text it
    /// cannot convert instead of returning false. Left to escape, that exception is raised while the
    /// component is rendering, which takes the whole field (and, without an error boundary around it,
    /// the app) down over nothing worse than a number typed into a field.
    /// </summary>
    private static bool TryConvertToValue(string? value, CultureInfo culture, out TValue? result)
    {
        try
        {
            return BindConverter.TryConvertTo(value, culture, out result);
        }
        catch (Exception)
        {
            result = default;
            return false;
        }
    }

    /// <summary>
    /// The value a number that does not fit the type at all commits to: the end of the type's range it
    /// ran past. Typing 300 into a byte field is the same kind of out-of-range input as typing 300 into
    /// a field with Max=255, so it clamps the same way rather than being rejected as unreadable.
    /// The number is compared against the range itself rather than inferred from how the conversion
    /// failed: the fast paths of <see cref="BindConverter"/> (short, int, long) report an overflow as a
    /// plain false, indistinguishable from text that is not a number, while the TypeConverter-backed
    /// types throw. Text that failed for another reason (a fraction typed into an integral field) is
    /// inside the range, so it is still reported as unparsable.
    /// </summary>
    private bool TryGetTypeBoundOf(string? value, CultureInfo culture, out TValue result)
    {
        result = default!;

        // float and double read a number past their range as infinity instead of failing, so only the
        // integral types and decimal can be overflowed by what is typed.
        if (_typeOfValue == typeof(float) || _typeOfValue == typeof(double)) return false;

        const NumberStyles styles = NumberStyles.Float | NumberStyles.AllowThousands;

        var max = GetTypeMaxValue();
        var min = GetTypeMinValue();

        bool isAbove, isBelow;
        if (decimal.TryParse(value, styles, culture, out var number))
        {
            isAbove = number > Convert.ToDecimal(max, CultureInfo.InvariantCulture);
            isBelow = number < Convert.ToDecimal(min, CultureInfo.InvariantCulture);
        }
        else if (double.TryParse(value, styles, culture, out var huge) && double.IsFinite(huge))
        {
            // Beyond decimal's range, which is beyond the range of every type handled here.
            isAbove = huge > 0;
            isBelow = huge < 0;
        }
        else
        {
            return false;
        }

        if (isAbove is false && isBelow is false) return false;

        result = isAbove ? max : min;

        return true;
    }

    private TValue GetTypeMaxValue()
    {
        return _typeOfValue == typeof(byte) ? (TValue)(object)byte.MaxValue
             : _typeOfValue == typeof(sbyte) ? (TValue)(object)sbyte.MaxValue
             : _typeOfValue == typeof(short) ? (TValue)(object)short.MaxValue
             : _typeOfValue == typeof(ushort) ? (TValue)(object)ushort.MaxValue
             : _typeOfValue == typeof(int) ? (TValue)(object)int.MaxValue
             : _typeOfValue == typeof(uint) ? (TValue)(object)uint.MaxValue
             : _typeOfValue == typeof(long) ? (TValue)(object)long.MaxValue
             : _typeOfValue == typeof(ulong) ? (TValue)(object)ulong.MaxValue
             : _typeOfValue == typeof(float) ? (TValue)(object)float.MaxValue
             : _typeOfValue == typeof(decimal) ? (TValue)(object)decimal.MaxValue
             : _typeOfValue == typeof(double) ? (TValue)(object)double.MaxValue
             : _zeroValue;
    }

    private TValue GetTypeMinValue()
    {
        return _typeOfValue == typeof(byte) ? (TValue)(object)byte.MinValue
             : _typeOfValue == typeof(sbyte) ? (TValue)(object)sbyte.MinValue
             : _typeOfValue == typeof(short) ? (TValue)(object)short.MinValue
             : _typeOfValue == typeof(ushort) ? (TValue)(object)ushort.MinValue
             : _typeOfValue == typeof(int) ? (TValue)(object)int.MinValue
             : _typeOfValue == typeof(uint) ? (TValue)(object)uint.MinValue
             : _typeOfValue == typeof(long) ? (TValue)(object)long.MinValue
             : _typeOfValue == typeof(ulong) ? (TValue)(object)ulong.MinValue
             : _typeOfValue == typeof(float) ? (TValue)(object)float.MinValue
             : _typeOfValue == typeof(decimal) ? (TValue)(object)decimal.MinValue
             : _typeOfValue == typeof(double) ? (TValue)(object)double.MinValue
             : _zeroValue;
    }

    /// <summary>
    /// Snaps the value to the nearest multiple of the <see cref="Step"/> when <see cref="SnapToStep"/>
    /// is enabled. The stepping grid is anchored at the <see cref="Min"/> when one is provided (so with
    /// Min=2 and Step=3 the reachable values are 2, 5, 8, ...), otherwise at zero. Values that cannot
    /// be snapped safely (overflow at the extremes of the numeric type) are returned unchanged; the
    /// regular min/max clamping still applies afterwards.
    /// </summary>
    private TValue Snap(TValue value)
    {
        if (SnapToStep is false || value is null) return value;

        try
        {
            if (_typeOfValue == typeof(float) || _typeOfValue == typeof(double))
            {
                var step = Convert.ToDouble(_step);
                if (step <= 0 || double.IsFinite(step) is false) return value;

                var basis = _hasExplicitMin ? Convert.ToDouble(_min) : 0d;
                var snapped = basis + (Math.Round((Convert.ToDouble(value) - basis) / step, MidpointRounding.AwayFromZero) * step);
                if (double.IsFinite(snapped) is false) return value;

                return (TValue)Convert.ChangeType(snapped, _typeOfValue, CultureInfo.InvariantCulture);
            }
            else
            {
                // decimal arithmetic is exact for the fractional steps of the decimal type and spans
                // the full range of every integral type, avoiding any floating-point drift.
                var step = Convert.ToDecimal(_step);
                if (step <= 0) return value;

                var basis = _hasExplicitMin ? Convert.ToDecimal(_min) : 0m;
                var snapped = basis + (Math.Round((Convert.ToDecimal(value) - basis) / step, MidpointRounding.AwayFromZero) * step);

                return (TValue)Convert.ChangeType(snapped, _typeOfValue, CultureInfo.InvariantCulture);
            }
        }
        catch (OverflowException)
        {
            return value;
        }
    }

    private TValue CheckMinAndMax(TValue result)
    {
        if (result is null) return result;

        // Comparer<TValue>.Default uses the numeric type's own IComparable<T> implementation, so the
        // comparison is exact for every supported type (including ulong values beyond long.MaxValue
        // and the full decimal range). The bounds come ordered, which keeps the clamping sensible
        // even when a misconfigured Min is greater than Max (the effective range is simply swapped).
        var comparer = Comparer<TValue>.Default;
        var (min, max) = GetOrderedBounds();

        if (comparer.Compare(result, min) < 0) return min;
        if (comparer.Compare(result, max) > 0) return max;

        return result;
    }

    /// <summary>
    /// Maps every Unicode decimal digit to its Latin equivalent, the Arabic decimal separator to
    /// <paramref name="decimalSeparator"/> (the one of the culture the result is parsed in next) and drops the Arabic
    /// thousands separator.
    /// </summary>
    private static string? NormalizeUnicodeDigits(string? value, string decimalSeparator = ".")
    {
        if (value.HasNoValue()) return value;

        var sb = new System.Text.StringBuilder(value!.Length);
        var changed = false;

        for (var i = 0; i < value!.Length; i++)
        {
            var c = value[i];

            if (c is >= '0' and <= '9' or '.' or '-')
            {
                sb.Append(c);
                continue;
            }

            // Decimal digits in the Unicode supplementary planes (e.g. U+1D7CE..U+1D7FF Mathematical
            // digits) are represented by surrogate pairs, so they must be handled before the single
            // 'char' lookup below which cannot see an astral code point. GetDecimalDigitValue(string,
            // int) understands the surrogate pair when the index points at the high surrogate.
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                var surrogateDigit = CharUnicodeInfo.GetDecimalDigitValue(value, i);
                if (surrogateDigit >= 0)
                {
                    sb.Append((char)('0' + surrogateDigit));
                    changed = true;
                }
                else
                {
                    sb.Append(c);
                    sb.Append(value[i + 1]);
                }

                i++; // the low surrogate has been consumed as part of this code point.
                continue;
            }

            // Any Unicode decimal digit in the BMP (e.g. Persian U+06F0-U+06F9, Arabic-Indic U+0660-U+0669, etc.).
            var digit = CharUnicodeInfo.GetDecimalDigitValue(c);
            if (digit >= 0)
            {
                sb.Append((char)('0' + digit));
                changed = true;
                continue;
            }

            // Decimal separator emitted by Persian/Arabic keyboard layouts.
            if (c is '٫') // U+066B ARABIC DECIMAL SEPARATOR
            {
                sb.Append(decimalSeparator);
                changed = true;
                continue;
            }

            // Thousands/group separator emitted by Persian/Arabic keyboard layouts. It carries no
            // numeric meaning, so it's dropped (analogous to how CleanValue strips the Latin grouping
            // separator) to avoid a silent parse failure on common real-world input like "۱٬۲۳۴".
            if (c is '٬') // U+066C ARABIC THOUSANDS SEPARATOR
            {
                changed = true;
                continue;
            }

            sb.Append(c);
        }

        return changed ? sb.ToString() : value;
    }

    /// <summary>
    /// Maps the formatting culture's group and decimal separators to their invariant equivalents
    /// (group separators get removed, decimal separators become '.'). The group separators must be
    /// handled first: in cultures like German the group separator is '.' itself, which would
    /// otherwise collide with the invariant decimal point.
    /// </summary>
    private string? MapCultureSeparatorsToInvariant(string? value)
    {
        if (value.HasNoValue()) return value;

        var numberFormatInfo = FormatCulture.NumberFormat;
        var result = value!;

        foreach (var groupSeparator in new[] { numberFormatInfo.NumberGroupSeparator, numberFormatInfo.CurrencyGroupSeparator })
        {
            if (groupSeparator.HasValue())
            {
                result = result.Replace(groupSeparator, string.Empty);
            }
        }

        foreach (var decimalSeparator in new[] { numberFormatInfo.NumberDecimalSeparator, numberFormatInfo.CurrencyDecimalSeparator })
        {
            if (decimalSeparator.HasValue() && decimalSeparator != ".")
            {
                result = result.Replace(decimalSeparator, ".");
            }
        }

        return result;
    }

    private static readonly Regex _cleanValueRegex = new(@"-?\d*(?:\.\d*)?", RegexOptions.Compiled);

    private static string? CleanValue(string? value)
    {
        if (value.HasNoValue()) return null;

        var matchCollection = _cleanValueRegex.Matches(value!);

        return string.Join("", matchCollection.Select(m => m.Value));
    }

    /// <summary>
    /// Applies the same digit normalization used for user input (<see cref="DigitsNormalizer"/> or
    /// <see cref="NormalizeDigits"/>) to the numeric string parameters (<see cref="Min"/>,
    /// <see cref="Max"/> and <see cref="Step"/>) so that markup like <c>Min="۱۰"</c> or
    /// <c>Step="۰٫۵"</c> is parsed consistently instead of silently falling back to defaults.
    /// </summary>
    private string? NormalizeNumericParameter(string? value)
    {
        if (DigitsNormalizer is not null)
        {
            return DigitsNormalizer(value);
        }

        if (NormalizeDigits)
        {
            return NormalizeUnicodeDigits(value);
        }

        return value;
    }

    internal void OnSetMin()
    {
        // A TValue the field does not support is never converted to (see the constructor).
        if (_isUnsupportedType) return;

        var min = CleanValue(NormalizeNumericParameter(Min));
        if (TryConvertToValue(min, CultureInfo.InvariantCulture, out TValue? result) && result is not null)
        {
            _min = result;
            _hasExplicitMin = true;
        }
        else
        {
            // An absent or unparsable Min falls back to the type's own minimum, which only acts as an
            // overflow guard - it is not treated as an explicit bound (no aria-valuemin, no Home key
            // jump, no snap anchoring).
            _min = GetTypeMinValue();
            _hasExplicitMin = false;
        }
    }

    internal void OnSetMax()
    {
        // A TValue the field does not support is never converted to (see the constructor).
        if (_isUnsupportedType) return;

        var max = CleanValue(NormalizeNumericParameter(Max));
        if (TryConvertToValue(max, CultureInfo.InvariantCulture, out TValue? result) && result is not null)
        {
            _max = result;
            _hasExplicitMax = true;
        }
        else
        {
            _max = GetTypeMaxValue();
            _hasExplicitMax = false;
        }
    }

    internal void OnSetStep()
    {
        // A TValue the field does not support is never converted to (see the constructor).
        if (_isUnsupportedType) return;

        var step = CleanValue(NormalizeNumericParameter(Step));
        if (TryConvertToValue(step, CultureInfo.InvariantCulture, out TValue? result) && result is not null)
        {
            _step = result;
        }
        else
        {
            // A direct (TValue)(object)1 cast would throw an InvalidCastException for any non-int
            // TValue (an int cannot be unboxed as a double/decimal/...), so the fallback goes through
            // the same converter used by the constructor.
            BindConverter.TryConvertTo("1", CultureInfo.InvariantCulture, out _step!);
        }

        // The precision can be derived from the Step parameter, so it has to be recomputed whenever
        // the Step changes (an explicitly provided Precision parameter still takes precedence).
        OnSetPrecision();
    }

    internal void OnSetPageStep()
    {
        // A TValue the field does not support is never converted to (see the constructor).
        if (_isUnsupportedType) return;

        var pageStep = CleanValue(NormalizeNumericParameter(PageStep));
        if (TryConvertToValue(pageStep, CultureInfo.InvariantCulture, out TValue? result) && result is not null)
        {
            _pageStep = result;
            _hasPageStep = true;
        }
        else
        {
            // No usable PageStep: PageUp/PageDown fall back to 10 times the regular Step.
            _pageStep = default!;
            _hasPageStep = false;
        }
    }

    internal void OnSetPrecision()
    {
        _precision = Precision ?? CalculatePrecision();
    }

    internal void OnSetInputMode()
    {
        _inputMode = InputMode.ToHtmlValue() ?? _defaultInputMode;
    }

    private TValue Normalize(TValue value)
    {
        // No rounding is applied unless an explicit Precision is provided or a fractional Step
        // implies one. Rounding by default would silently mutilate user input (e.g. a plain
        // BitNumberField<double> turning a typed "1.23" into "1").
        if (_precision is not int precision) return value;

        if (value is double doubleValue)
        {
            return (TValue)(object)RoundDouble(doubleValue, precision);
        }

        if (value is float floatValue)
        {
            return (TValue)(object)(float)RoundDouble(floatValue, precision);
        }

        if (value is decimal decimalValue)
        {
            return (TValue)(object)RoundDecimal(decimalValue, precision);
        }

        return value;
    }

    private static double RoundDouble(double value, int precision)
    {
        // Math.Round only accepts 0..15 digits for doubles; a negative precision means rounding to a
        // power of ten (e.g. -1 rounds to the nearest ten), which is done by scaling.
        if (precision >= 0) return Math.Round(value, Math.Min(precision, 15));

        var scale = Math.Pow(10, -precision);

        // An extreme negative precision overflows the scale to infinity, which would turn the scaled
        // rounding into NaN; the original value is kept as is (as RoundDecimal does on overflow).
        if (double.IsFinite(scale) is false) return value;

        return Math.Round(value / scale) * scale;
    }

    private static decimal RoundDecimal(decimal value, int precision)
    {
        if (precision >= 0) return Math.Round(value, Math.Min(precision, 28));

        try
        {
            var scale = (decimal)Math.Pow(10, -precision);
            return Math.Round(value / scale) * scale;
        }
        catch (OverflowException)
        {
            // The scaled rounding went out of the decimal range; the original value is kept as is.
            return value;
        }
    }

    /// <summary>
    /// Derives the rounding precision from the fractional digits of the <see cref="Step"/> parameter
    /// (e.g. a Step of "0.25" implies 2 decimal places). Returns null (no rounding) when no Step is
    /// provided or the Step has no fractional part.
    /// </summary>
    private int? CalculatePrecision()
    {
        var step = NormalizeNumericParameter(Step);
        if (step.HasNoValue()) return null;

        var dotIndex = step!.IndexOf('.');
        if (dotIndex < 0) return null;

        var fractionLength = step.AsSpan(dotIndex + 1).TrimEnd('0').Length;
        return fractionLength == 0 ? null : fractionLength;
    }

    private void NormalizeValue()
    {
        if (Value is null) return;

        var val = Normalize(Value);

        if (EqualityComparer<TValue>.Default.Equals(val, Value)) return;

        Value = val;
    }

    private void HandleOnValueChanged(object? sender, EventArgs args)
    {
        // A value changed while the plain number the browser swapped in is on screen (a step, a parent's new
        // value) is rendered as the plain number it is shown as while focused (see GetInputValueAsString).
        _plainTextSwappedInBrowser = false;

        if (_keepDisplayValueOnNextChange)
        {
            // This change is the one produced by the user input we intentionally preserved
            // (see TryParseValueFromString), so keep the display text for this single change only.
            _keepDisplayValueOnNextChange = false;
        }
        else
        {
            // The value changed from a source other than the preserved user input (e.g. the parent
            // resetting or reloading the bound value), so any preserved display text is now stale and
            // must be discarded to avoid re-showing old user-typed text for a model-driven value.
            ClearPreservedDisplayValue();
        }

        NormalizeValue();
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        OnValueChanged -= HandleOnValueChanged;

        _spinPress.Dispose();

        await base.DisposeAsync(disposing);
    }
}
