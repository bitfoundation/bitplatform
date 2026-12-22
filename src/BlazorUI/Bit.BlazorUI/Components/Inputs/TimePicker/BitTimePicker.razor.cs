using System.Globalization;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal enum BitTimePickerTimeUnit { Hour, Minute, Second }

/// <summary>
/// A BitTimePicker offers a drop-down control that's optimized for picking a single time of day using hour and minute
/// spin buttons, with optional seconds, 12/24-hour formats, culture-aware formatting and parsing, stepping in
/// intervals, min/max bounds and custom allowed-value rules, and an inline (standalone) rendering.
/// </summary>
public partial class BitTimePicker : BitInputBase<TimeSpan?>
{
    private bool _hasFocus;
    private string? _labelId;
    private string? _inputId;
    private string? _abortControllerId;
    private bool _internalIsOpenChange;
    private string _headerId = string.Empty;
    private string _footerId = string.Empty;
    private string _calloutId = string.Empty;
    private string _overlayId = string.Empty;
    private string _hourInputId = string.Empty;
    private string _TimePickerId => field ??= $"BitTimePicker-{UniqueId}";
    private string _errorId = string.Empty;
    private string _errorLabelId = string.Empty;
    private string _descriptionId = string.Empty;
    private string _ariaDescriptionId = string.Empty;
    private string _prefixId = string.Empty;
    private string _suffixId = string.Empty;
    private ElementReference _calloutRef = default!;
    private ElementReference _inputHourRef = default!;
    private ElementReference _inputMinuteRef = default!;
    private ElementReference _inputSecondRef = default!;
    private CultureInfo _culture = CultureInfo.CurrentUICulture;
    private readonly BitSpinPress _spinPress = new();
    private DotNetObjectReference<BitTimePicker> _dotnetObj = default!;
    // Whether the time inputs are in the callout: only while it is open (BitPopupContent).
    private readonly BitPopupContent _calloutContent = new();
    private int? _typedDigit;
    private int _typedDigitCount;
    private BitTimePickerTimeUnit? _focusedUnit;
    private Dictionary<string, object>? _calloutHtmlAttributes;



    private int? _hour;
    private string? _hourView
    {
        get
        {
            if (TimeFormat == BitTimeFormat.TwelveHours)
            {
                if (_hour > 12)
                {
                    return (_hour - 12)?.ToString("D2");
                }

                if (_hour == 0)
                {
                    return "12";
                }
            }

            return _hour?.ToString("D2");
        }
        set
        {
            var typedDigit = TakeTypedDigit();

            if (IsInteractive is false) return;
            if (int.TryParse(value, out int val) is false) return;

            SeedFromStartingValue();

            int candidate;
            int? allowed;

            if (TimeFormat == BitTimeFormat.TwelveHours)
            {
                // A typed value is an hour of the clock face (1-12), so it lands in the half of the day the
                // picker is already on: typing 5 into an afternoon value means 17:00, not a silent flip to
                // the morning. Both 12 and 0 mean the top of the clock, which is hour zero of the half.
                var offset = _hour is >= 12 ? 12 : 0;

                candidate = (((val % 12) + 12) % 12) + offset;
                allowed = SnapHourInHalf(candidate, _hour);
            }
            else
            {
                candidate = Math.Clamp(val, 0, 23);
                allowed = BitTimeSteps.FindAllowedNear(candidate, _hour, 24, IsHourAllowed);
            }

            if (allowed.HasValue is false)
            {
                UndoSeed();
                return;
            }

            _hour = allowed;

            _ = UpdateCurrentValue();

            AdvanceAfterTyping(BitTimePickerTimeUnit.Hour, typedDigit, TimeFormat == BitTimeFormat.TwelveHours ? 12 : 23);
        }
    }

    private int? _minute;
    private string? _minuteView
    {
        get => _minute?.ToString("D2");
        set
        {
            var typedDigit = TakeTypedDigit();

            if (IsInteractive is false) return;
            if (int.TryParse(value, out int val) is false) return;

            SeedFromStartingValue();

            var allowed = BitTimeSteps.FindAllowedNear(Math.Clamp(val, 0, 59), _minute, 60, IsMinuteAllowed);
            if (allowed.HasValue is false)
            {
                UndoSeed();
                return;
            }

            _minute = allowed;

            _ = UpdateCurrentValue();

            AdvanceAfterTyping(BitTimePickerTimeUnit.Minute, typedDigit, 59);
        }
    }

    private int? _second;
    private string? _secondView
    {
        get => _second?.ToString("D2");
        set
        {
            // Taken off even though the last input has nowhere to advance to, so a digit typed here is not
            // left pending for the next input event.
            _ = TakeTypedDigit();

            if (IsInteractive is false) return;
            if (int.TryParse(value, out int val) is false) return;

            SeedFromStartingValue();

            var allowed = BitTimeSteps.FindAllowedNear(Math.Clamp(val, 0, 59), _second, 60, IsSecondAllowed);
            if (allowed.HasValue is false)
            {
                UndoSeed();
                return;
            }

            _second = allowed;

            _ = UpdateCurrentValue();
        }
    }



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the TimePicker component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple time picker components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitTimePickerParams.ParamName)]
    public BitTimePickerParams? CascadingParameters { get; set; }



    /// <summary>
    /// The hours that can be selected, on top of what <see cref="MinTime"/> and <see cref="MaxTime"/> already allow.
    /// </summary>
    /// <remarks>
    /// The predicate receives an hour of the day (0-23), whichever <see cref="TimeFormat"/> the picker is in,
    /// and returns whether it can be picked. The spin buttons skip over the hours it rejects, a typed one snaps
    /// to the nearest it accepts, and a time entered as text that lands on one fails validation. The bounds are
    /// applied after it, so where the two disagree the bounds win.
    /// </remarks>
    [Parameter] public Func<int, bool>? AllowedHours { get; set; }

    /// <summary>
    /// The minutes that can be selected, on top of what <see cref="MinTime"/> and <see cref="MaxTime"/> already allow.
    /// </summary>
    /// <remarks>
    /// The predicate receives a minute of the hour (0-59) and returns whether it can be picked. The spin buttons
    /// skip over the minutes it rejects, a typed one snaps to the nearest it accepts, and a time entered as text
    /// that lands on one fails validation. The bounds are applied after it, so where the two disagree the bounds win.
    /// </remarks>
    [Parameter] public Func<int, bool>? AllowedMinutes { get; set; }

    /// <summary>
    /// The seconds that can be selected, on top of what <see cref="MinTime"/> and <see cref="MaxTime"/> already allow.
    /// </summary>
    /// <remarks>
    /// The predicate receives a second of the minute (0-59) and returns whether it can be picked. The spin buttons
    /// skip over the seconds it rejects, a typed one snaps to the nearest it accepts, and a time entered as text
    /// that lands on one fails validation. The bounds are applied after it, so where the two disagree the bounds win.
    /// </remarks>
    [Parameter] public Func<int, bool>? AllowedSeconds { get; set; }

    /// <summary>
    /// Whether the TimePicker allows input a time string directly or not
    /// </summary>
    [Parameter] public bool AllowTextInput { get; set; }

    /// <summary>
    /// The text tied to the TimePicker as its accessible description without being shown on the screen,
    /// which is what lets a field carry an instruction too long to put next to it. It is read after
    /// <see cref="Description"/>, so the two can be used together.
    /// </summary>
    [Parameter] public string? AriaDescription { get; set; }

    /// <summary>
    /// Moves the focus on to the next time input once the one being typed into cannot take another digit -
    /// after two digits, or after one no second digit could extend (a 3 in the hour of a 24-hour picker).
    /// </summary>
    /// <remarks>
    /// The hour hands on to the minute, and the minute to the second when <see cref="ShowSeconds"/> is set, so a
    /// whole time is typed as one run of digits. The last input keeps the focus.
    /// </remarks>
    [Parameter] public bool AutoAdvance { get; set; }

    /// <summary>
    /// Closes the callout once a selection is complete, which is when the now button has set the whole time
    /// at once. The spin buttons and the time inputs change one part at a time, so they leave it open.
    /// A standalone picker has no callout to close, so it ignores this.
    /// </summary>
    [Parameter] public bool AutoClose { get; set; }

    /// <summary>
    /// Whether the input of the TimePicker gets the focus as soon as it renders for the first time.
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Aria label for time picker popup for screen reader users. A standalone picker with a
    /// <see cref="Label"/> or <see cref="LabelTemplate"/> is named by that label instead.
    /// </summary>
    [Parameter] public string CalloutAriaLabel { get; set; } = "Clock";

    /// <summary>
    /// Custom template to render at the bottom of the TimePicker's callout, below the time inputs and the
    /// action buttons (e.g. preset buttons that set the value from the code).
    /// </summary>
    [Parameter] public RenderFragment? CalloutFooterTemplate { get; set; }

    /// <summary>
    /// Custom template to render at the top of the TimePicker's callout, above the time inputs.
    /// </summary>
    [Parameter] public RenderFragment? CalloutHeaderTemplate { get; set; }

    /// <summary>
    /// Capture and render additional attributes in addition to the main callout's parameters
    /// </summary>
    [Parameter] public Dictionary<string, object> CalloutHtmlAttributes { get; set; } = [];

    /// <summary>
    /// Custom CSS classes for different parts of the BitTimePicker component.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitTimePickerClassStyles? Classes { get; set; }

    /// <summary>
    /// Gets or sets the icon of the clear button of the input, shown when <see cref="ShowInputClearButton"/>
    /// is set, using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="ClearButtonIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? ClearButtonIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the clear button of the input from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? ClearButtonIconName { get; set; }

    /// <summary>
    /// The text of the clear button of the callout, shown when <see cref="ShowClearButton"/> is set.
    /// </summary>
    [Parameter] public string ClearButtonText { get; set; } = "Clear";

    /// <summary>
    /// The title of the clear button of the input (tooltip and aria-label), shown when
    /// <see cref="ShowInputClearButton"/> is set.
    /// </summary>
    [Parameter] public string ClearButtonTitle { get; set; } = "Clear the selected time";

    /// <summary>
    /// Gets or sets the close button icon using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="CloseButtonIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? CloseButtonIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the close button icon from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? CloseButtonIconName { get; set; }

    /// <summary>
    /// The title of the close button (tooltip).
    /// </summary>
    [Parameter] public string CloseButtonTitle { get; set; } = "Close time picker";

    /// <summary>
    /// The general color of the TimePicker, which applies to the selected AM/PM button, the now and clear
    /// action buttons, and the focus indicator of the input.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-TimePicker-*</c> accent, on-color, hover, active and focus color
    /// variables; left unset, the TimePicker is primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The delay in milliseconds before the time part starts changing continuously while an
    /// increase/decrease button is held down.
    /// </summary>
    [Parameter] public int ContinuousSpinDelay { get; set; } = 400;

    /// <summary>
    /// The interval in milliseconds between two consecutive changes while an increase/decrease
    /// button is held down.
    /// </summary>
    [Parameter] public int ContinuousSpinInterval { get; set; } = 75;

    /// <summary>
    /// CultureInfo for the TimePicker
    /// </summary>
    [Parameter, ResetClassBuilder]
    [CallOnSet(nameof(OnSetCulture))]
    public CultureInfo? Culture { get; set; }

    /// <summary>
    /// Gets or sets the decrease hour button icon using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="DecreaseHourIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? DecreaseHourIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the decrease hour button icon from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? DecreaseHourIconName { get; set; }

    /// <summary>
    /// The title of the decrease hour button (tooltip and aria-label).
    /// </summary>
    [Parameter] public string DecreaseHourTitle { get; set; } = "Decrease hour";

    /// <summary>
    /// Gets or sets the decrease minute button icon using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="DecreaseMinuteIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? DecreaseMinuteIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the decrease minute button icon from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? DecreaseMinuteIconName { get; set; }

    /// <summary>
    /// The title of the decrease minute button (tooltip and aria-label).
    /// </summary>
    [Parameter] public string DecreaseMinuteTitle { get; set; } = "Decrease minute";

    /// <summary>
    /// Gets or sets the decrease second button icon using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="DecreaseSecondIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? DecreaseSecondIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the decrease second button icon from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? DecreaseSecondIconName { get; set; }

    /// <summary>
    /// The title of the decrease second button (tooltip and aria-label).
    /// </summary>
    [Parameter] public string DecreaseSecondTitle { get; set; } = "Decrease second";

    /// <summary>
    /// The helper text of the TimePicker, rendered under the field. The input references it through its
    /// aria-describedby, so a screen reader reads it along with the picker instead of leaving it as text
    /// that only happens to sit nearby.
    /// </summary>
    [Parameter] public string? Description { get; set; }

    /// <summary>
    /// The custom template for the helper text of the TimePicker, which replaces <see cref="Description"/>.
    /// It is tied to the picker as its accessible description in the same way.
    /// </summary>
    [Parameter] public RenderFragment? DescriptionTemplate { get; set; }

    /// <summary>
    /// Disables every time of day after the current time, exactly as a <see cref="MaxTime"/> of now would.
    /// When both are set, the earlier of the two bounds wins.
    /// </summary>
    /// <remarks>
    /// The current time is taken to the precision the picker shows - to the minute unless
    /// <see cref="ShowSeconds"/> is set - so the minute that is running is still one that can be picked.
    /// </remarks>
    [Parameter] public bool DisableFuture { get; set; }

    /// <summary>
    /// Disables every time of day before the current time, exactly as a <see cref="MinTime"/> of now would.
    /// When both are set, the later of the two bounds wins.
    /// </summary>
    /// <inheritdoc cref="DisableFuture" path="/remarks"/>
    [Parameter] public bool DisablePast { get; set; }

    /// <summary>
    /// The custom validation error message for a time entered as text that
    /// <see cref="AllowedHours"/>, <see cref="AllowedMinutes"/> or <see cref="AllowedSeconds"/> rejects.
    /// </summary>
    [Parameter] public string? DisallowedTimeErrorMessage { get; set; }

    /// <summary>
    /// Determines the allowed drop directions of the callout.
    /// </summary>
    [Parameter] public BitDropDirection DropDirection { get; set; } = BitDropDirection.TopAndBottom;

    /// <summary>
    /// The error message rendered under the field, which also marks the picker invalid.
    /// </summary>
    /// <remarks>
    /// It is meant for a rejection the app itself knows about (a server response, a rule spanning two
    /// fields). A picker inside an <c>EditForm</c> already gets its messages from the cascading
    /// EditContext, which <see cref="ShowValidationMessage"/> shows in this same place - giving way to this
    /// message while it is set - or the <c>ValidationMessage</c> component shows wherever the page puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the picker the moment the
    /// rejection shows up - in place of the default "Invalid input" for a template, and only when it is set for
    /// the forced state, whose reason is usually explained (and announced) elsewhere - and the input
    /// references it through its aria-describedby attribute, so the same reason is read out on every later
    /// focus too. A plain <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a
    /// template switching to another reason is only announced again when this text switches along with it.
    /// Cascaded through <see cref="BitParams"/> it reaches every picker under it, whatever its template says,
    /// so set it there only as a generic replacement for "Invalid input" in the language of the page.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the error message, which replaces the plain <see cref="ErrorMessage"/> text
    /// and marks the picker invalid in the same way. It replaces the message for a screen reader as well: a template
    /// is free to render anything at all, so the live region announces <see cref="ErrorMessageAriaLabel"/> for
    /// it, or a bare "Invalid input" when that is not set.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Determines if the TimePicker has a border.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool HasBorder { get; set; } = true;

    /// <summary>
    /// The aria-label of the hour input.
    /// </summary>
    [Parameter] public string HourInputAriaLabel { get; set; } = "Hour";

    /// <summary>
    /// The step, in hours, the spin buttons and the keyboard move the hour by.
    /// </summary>
    /// <remarks>
    /// A step greater than 1 lays a grid over the day that every hour the controls produce sits on, so a picker
    /// that only accepts times on a three-hour grid can say so. The grid starts at the hour of <see cref="MinTime"/>,
    /// and at midnight where there is none. A time entered as text is not held to it - a step is the granularity
    /// the controls move in, and a typed time inside the range is a time the person meant. Values below 1 are
    /// treated as 1.
    /// </remarks>
    [Parameter] public int HourStep { get; set; } = 1;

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
    /// Gets or sets the name of the icon to display from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.Clock</c>).
    /// <br />
    /// Browse available names in <c>BitIconName</c> of the <c>Bit.BlazorUI.Icons</c> nuget package or the gallery:
    /// <see href="https://blazorui.bitplatform.dev/iconography"/>.
    /// <br />
    /// The value is case-sensitive and must match a valid icon identifier.
    /// If not set or set to <c>null</c>, the default Clock icon will be rendered.
    /// <br />
    /// For external icon libraries, use <see cref="Icon"/> instead.
    /// </remarks>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// Determines the side of the input the TimePicker's icon is rendered on (default is the end side).
    /// </summary>
    /// <remarks>
    /// Only <see cref="BitPlacement.Start"/> and <see cref="BitPlacement.End"/> mean anything here; every
    /// other placement leaves the icon on the end side. The side follows the reading direction: Start is the
    /// left of an LTR input and the right of an RTL one.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement IconPlacement { get; set; } = BitPlacement.End;

    /// <summary>
    /// Custom TimePicker icon template
    /// </summary>
    [Parameter] public RenderFragment? IconTemplate { get; set; }

    /// <summary>
    /// Gets or sets the increase hour button icon using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IncreaseHourIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? IncreaseHourIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the increase hour button icon from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? IncreaseHourIconName { get; set; }

    /// <summary>
    /// The title of the increase hour button (tooltip and aria-label).
    /// </summary>
    [Parameter] public string IncreaseHourTitle { get; set; } = "Increase hour";

    /// <summary>
    /// Gets or sets the increase minute button icon using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IncreaseMinuteIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? IncreaseMinuteIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the increase minute button icon from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? IncreaseMinuteIconName { get; set; }

    /// <summary>
    /// The title of the increase minute button (tooltip and aria-label).
    /// </summary>
    [Parameter] public string IncreaseMinuteTitle { get; set; } = "Increase minute";

    /// <summary>
    /// Gets or sets the increase second button icon using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IncreaseSecondIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? IncreaseSecondIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the increase second button icon from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? IncreaseSecondIconName { get; set; }

    /// <summary>
    /// The title of the increase second button (tooltip and aria-label).
    /// </summary>
    [Parameter] public string IncreaseSecondTitle { get; set; } = "Increase second";

    /// <summary>
    /// Marks the TimePicker as invalid without an <c>EditContext</c> having said so, which is what a
    /// rejection the app decided on its own (a server response, a rule spanning two fields) needs. It
    /// gives the picker the same look and the same aria-invalid attribute an invalid bound value does.
    /// Setting <see cref="ErrorMessage"/> implies it. It says nothing more to a screen reader unless
    /// <see cref="ErrorMessageAriaLabel"/> gives it a reason to announce.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// The custom validation error message for the invalid value.
    /// </summary>
    [Parameter] public string? InvalidErrorMessage { get; set; }

    /// <summary>
    /// Reverses the direction the mouse wheel moves a time input in.
    /// </summary>
    /// <inheritdoc cref="NoMouseWheel" path="/remarks"/>
    [Parameter] public bool InvertMouseWheel { get; set; }

    /// <summary>
    /// Whether or not this TimePicker is open
    /// </summary>
    [Parameter, ResetClassBuilder, ResetStyleBuilder, TwoWayBound]
    [CallOnSet(nameof(OnSetIsOpen))]
    public bool IsOpen { get; set; }

    /// <summary>
    /// Label for the TimePicker
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// Shows the custom label for text field
    /// </summary>
    [Parameter] public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// The maximum time of day that can be selected.
    /// </summary>
    /// <remarks>
    /// A value outside of a day (negative or over 23:59:59) is clamped into one before it is applied.
    /// </remarks>
    [Parameter] public TimeSpan? MaxTime { get; set; }

    /// <summary>
    /// The minimum time of day that can be selected.
    /// </summary>
    /// <inheritdoc cref="MaxTime" path="/remarks"/>
    [Parameter] public TimeSpan? MinTime { get; set; }

    /// <summary>
    /// The aria-label of the minute input.
    /// </summary>
    [Parameter] public string MinuteInputAriaLabel { get; set; } = "Minute";

    /// <summary>
    /// The step, in minutes, the spin buttons and the keyboard move the minute by.
    /// </summary>
    /// <remarks>
    /// A step greater than 1 lays a grid over the hour that every minute the controls produce sits on, which is
    /// what turns the picker into a five-minute or quarter-hour one. The grid starts at the minute of
    /// <see cref="MinTime"/>, and at the top of the hour where there is none. A time entered as text is not held
    /// to it. Values below 1 are treated as 1.
    /// </remarks>
    [Parameter] public int MinuteStep { get; set; } = 1;

    /// <summary>
    /// Disables changing the time inputs with the mouse wheel entirely.
    /// </summary>
    /// <remarks>
    /// By default Shift+wheel over a focused time input moves it by its step - the same move the spin buttons
    /// make. The wheel alone is left to scroll the page, and a merely hovered input never reacts to it.
    /// </remarks>
    [Parameter] public bool NoMouseWheel { get; set; }

    /// <summary>
    /// The current time of day the picker works with in place of the clock's, for the now button and for
    /// <see cref="DisablePast"/> and <see cref="DisableFuture"/>. Mostly useful to pin "now" down in tests and
    /// demos; left unset, the clock is read in the <see cref="TimeZone"/> of the picker.
    /// </summary>
    [Parameter] public TimeSpan? Now { get; set; }

    /// <summary>
    /// The text of the now button, shown when <see cref="ShowNowButton"/> is set.
    /// </summary>
    [Parameter] public string NowButtonText { get; set; } = "Now";

    /// <summary>
    /// Callback for when the value is cleared using the clear button.
    /// </summary>
    [Parameter] public EventCallback OnClear { get; set; }

    /// <summary>
    /// Callback for when clicking on TimePicker input
    /// </summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>
    /// Callback for when the callout of the TimePicker is closed.
    /// </summary>
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>
    /// Callback for when focus moves into the input.
    /// </summary>
    [Parameter] public EventCallback OnFocus { get; set; }

    /// <summary>
    /// Callback for when focus moves into the TimePicker input.
    /// </summary>
    [Parameter] public EventCallback OnFocusIn { get; set; }

    /// <summary>
    /// Callback for when focus moves out the TimePicker input.
    /// </summary>
    [Parameter] public EventCallback OnFocusOut { get; set; }

    /// <summary>
    /// Callback for when the callout of the TimePicker is opened.
    /// </summary>
    [Parameter] public EventCallback OnOpen { get; set; }

    /// <summary>
    /// Callback for when the time changes.
    /// </summary>
    [Parameter] public EventCallback<TimeSpan?> OnSelectTime { get; set; }

    /// <summary>
    /// The custom validation error message for a time entered as text that falls outside of
    /// <see cref="MinTime"/> and <see cref="MaxTime"/>.
    /// </summary>
    [Parameter] public string? OutOfRangeErrorMessage { get; set; }

    /// <summary>
    /// Placeholder text for the TimePicker.
    /// </summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>
    /// The text displayed flush with the start of the field, before the input. It is not part of the value.
    /// </summary>
    [Parameter] public string? Prefix { get; set; }

    /// <summary>
    /// The custom content displayed at the start of the field, which replaces <see cref="Prefix"/>.
    /// </summary>
    [Parameter] public RenderFragment? PrefixTemplate { get; set; }

    /// <summary>
    /// Enables the responsive mode in small screens
    /// </summary>
    [Parameter] public bool Responsive { get; set; }

    /// <summary>
    /// The aria-label of the second input.
    /// </summary>
    [Parameter] public string SecondInputAriaLabel { get; set; } = "Second";

    /// <summary>
    /// The step, in seconds, the spin buttons and the keyboard move the second by.
    /// </summary>
    /// <remarks>
    /// A step greater than 1 lays a grid over the minute that every second the controls produce sits on. The grid
    /// starts at the second of <see cref="MinTime"/>, and at the top of the minute where there is none. A time
    /// entered as text is not held to it. Values below 1 are treated as 1.
    /// </remarks>
    [Parameter] public int SecondStep { get; set; } = 1;

    /// <summary>
    /// Shows the clear button among the action buttons of the callout, which clears the selected value.
    /// </summary>
    /// <remarks>
    /// <see cref="ShowInputClearButton"/> puts the same action in the field itself, where it can be
    /// reached without opening the callout first.
    /// </remarks>
    [Parameter] public bool ShowClearButton { get; set; }

    /// <summary>
    /// Whether the BitTimePicker's close button should be shown or not.
    /// </summary>
    [Parameter] public bool ShowCloseButton { get; set; }

    /// <summary>
    /// Shows a clear button inside the field once a time is selected, so the value can be taken back
    /// without opening the callout. It is not rendered while the picker is read-only or standalone -
    /// a standalone picker has no field to put it in, and its callout clear button is always on screen.
    /// </summary>
    [Parameter] public bool ShowInputClearButton { get; set; }

    /// <summary>
    /// Whether the BitTimePicker's now button should be shown or not.
    /// </summary>
    [Parameter] public bool ShowNowButton { get; set; }

    /// <summary>
    /// Whether the BitTimePicker shows the seconds input or not.
    /// </summary>
    [Parameter] public bool ShowSeconds { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations, the
    /// one the picker gives a typed text it refuses (<see cref="InvalidErrorMessage"/>,
    /// <see cref="OutOfRangeErrorMessage"/> or <see cref="DisallowedTimeErrorMessage"/>), or those of any other
    /// validator of the form - under the picker, where <see cref="ErrorMessage"/> goes, so an <c>EditForm</c> needs no
    /// <c>ValidationMessage</c> component beside the field. The input (the hour input, with <see cref="Standalone"/>)
    /// references them through its aria-describedby attribute, so they are read out whenever it takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through the live region of the picker: a submit
    /// validates every field of the form at once, and a message from each of them read out in a row would bury the
    /// form under its own errors - the field that takes the focus says what is wrong with it. A picker that validates
    /// nothing (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the TimePicker, which scales the input, the label, the time inputs and the spin buttons.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-TimePicker-*</c> size variables (height, font size, icon size, label
    /// and description font sizes, cell size, and the cell, separator, spin, meridiem and action font sizes); left
    /// unset, the TimePicker is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Whether the BitTimePicker is rendered standalone or with the input component and callout.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Standalone { get; set; }

    /// <summary>
    /// The time an empty TimePicker starts from, instead of midnight.
    /// </summary>
    /// <remarks>
    /// It is not a value: an untouched picker stays empty and its inputs stay blank. It is only where the
    /// first change lands - stepping the hour of an empty picker whose starting value is 09:30 selects
    /// 10:30 rather than 01:00 - so a picker that mostly gets times around the working day does not have
    /// to be stepped there from midnight every time.
    /// </remarks>
    [Parameter] public TimeSpan? StartingValue { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitTimePicker component.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitTimePickerClassStyles? Styles { get; set; }

    /// <summary>
    /// The text displayed flush with the end of the field, after the icon. It is not part of the value.
    /// </summary>
    [Parameter] public string? Suffix { get; set; }

    /// <summary>
    /// The custom content displayed at the end of the field, which replaces <see cref="Suffix"/>.
    /// </summary>
    [Parameter] public RenderFragment? SuffixTemplate { get; set; }

    /// <summary>
    /// The time format of the time-picker, 24H or 12H.
    /// </summary>
    [Parameter] public BitTimeFormat TimeFormat { get; set; }

    /// <summary>
    /// The time zone the clock is read in for the now button and for <see cref="DisablePast"/> and
    /// <see cref="DisableFuture"/>. Defaults to the local time zone - which, in a server-side rendered app, is
    /// the server's rather than the user's.
    /// </summary>
    [Parameter] public TimeZoneInfo? TimeZone { get; set; }

    /// <summary>
    /// Whether or not the Text field of the TimePicker is underlined.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Underlined { get; set; }

    /// <summary>
    /// The format of the time in the time-picker
    /// </summary>
    [Parameter] public string? ValueFormat { get; set; }

    // The callout attributes the BitTimePickerParams of this pass cascades, which those of CalloutHtmlAttributes win
    // over. Held apart from that dictionary, which is the app's own and never written into, and dropped on every pass
    // so a params object that stops supplying one leaves nothing of it behind.
    internal Dictionary<string, object>? CascadedCalloutHtmlAttributes { get; set; }



    /// <summary>
    /// The id of the input element of the TimePicker.
    /// </summary>
    public string? InputId => _inputId;



    [JSInvokable("CloseCallout")]
    public async Task _CloseCalloutBeforeAnotherCalloutIsOpened()
    {
        if (Standalone) return;
        if (Disabled) return;
        if (IsOpen is false) return;

        if (await AssignIsOpenInternal(false) is false) return;

        // The callout has already been dismissed on the JS side - another callout opening in its place, the page
        // moving under it, the focus moving on from both the field and it - so the focus is on its way somewhere
        // else, and this is the one close that must not pull it back onto the field.
        await OnClose.InvokeAsync();

        StateHasChanged();
    }

    [JSInvokable("OnStart")]
    public Task _OnStart(decimal startX, decimal startY) => Task.CompletedTask;

    [JSInvokable("OnMove")]
    public Task _OnMove(decimal diffX, decimal diffY) => Task.CompletedTask;

    [JSInvokable("OnEnd")]
    public Task _OnEnd(decimal diffX, decimal diffY) => Task.CompletedTask;

    [JSInvokable("OnClose")]
    public async Task _OnClose()
    {
        await CloseCallout();
        await InvokeAsync(StateHasChanged);
    }

    // A whole time pasted into one of the time inputs, which is read the way a typed time is - in either clock
    // format, with or without its seconds - and then lands on the nearest time the controls could have been
    // moved to, exactly as a part typed into its own input does. Text that is no time is ignored.
    [JSInvokable("OnPaste")]
    public async Task _OnPaste(string? text)
    {
        if (IsInteractive is false) return;
        if (text.HasNoValue()) return;

        if (DateTime.TryParseExact(text!.Trim(), GetParseFormats(), _culture, DateTimeStyles.AllowWhiteSpaces, out var parsed) is false) return;

        var time = parsed.TimeOfDay;

        _hour = time.Hours;
        _minute = time.Minutes;
        // A picker that does not show the seconds should not hold a hidden value the input cannot display.
        _second = ShowSeconds ? time.Seconds : 0;

        await UpdateCurrentValue();

        await InvokeAsync(StateHasChanged);
    }



    /// <summary>
    /// Opens the callout of the TimePicker, doing nothing when it is already open or when the picker is
    /// standalone and has no callout to open.
    /// </summary>
    public async Task OpenCallout()
    {
        if (Standalone) return;
        if (Disabled) return;

        // Assigning the same state over again counts as a change, so an open that is already open would
        // report itself a second time. Every path into here has to be able to fire without checking first:
        // a second ArrowDown on an editable field, a click that lands on the picker again.
        if (IsOpen) return;

        if (await AssignIsOpenInternal(true) is false) return;

        await ToggleCallout();

        await OnOpen.InvokeAsync();

        await FocusHourInput();
    }

    /// <summary>
    /// Closes the callout of the TimePicker, leaving the focus wherever it is.
    /// </summary>
    public Task DismissCallout() => CloseCallout(restoreFocus: false);

    /// <inheritdoc />
    /// <remarks>
    /// A standalone picker carries its value in a hidden input nobody can see or tab to, so the focus goes on
    /// the hour input - the first part of the picker that is actually on the screen.
    /// </remarks>
    public override ValueTask FocusAsync() => Standalone ? _inputHourRef.FocusAsync() : base.FocusAsync();

    /// <inheritdoc />
    /// <inheritdoc cref="FocusAsync()" path="/remarks"/>
    public override ValueTask FocusAsync(bool preventScroll)
    {
        return Standalone ? _inputHourRef.FocusAsync(preventScroll) : base.FocusAsync(preventScroll);
    }



    protected override string RootElementClass => "bit-tpc";

    // The callout takes elements out of the field when it opens, so as long as it is up the field is still the
    // control being operated: an open callout counts as focus of the picker and keeps the focused class and
    // style on it until the callout is closed again.
    private bool HasFocus => _hasFocus || (IsOpen && Standalone is false);

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // A culture that writes right to left implies the direction of the picker as well, so a picker
        // that was given no explicit Dir still lays itself out the way its culture reads.
        parts.Add(BitCssClasses.CultureRtl(Dir, _culture));

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default from
        // a choice: the public --bit-TimePicker-* variables restyle the default and never an explicit value.
        parts.Add(GetColorClass());

        parts.Add(GetSizeClass());

        parts.Add(IconPlacement is BitPlacement.Start, "bit-tpc-lic");

        parts.Add(Underlined, "bit-tpc-und");

        parts.Add(HasBorder is false, "bit-tpc-nbd");

        parts.Add(Standalone, "bit-tpc-sta");

        if (HasFocus)
        {
            parts.Add($"bit-tpc-foc {Classes?.Focused}");
        }

        parts.Add(Disabled is false && Required, "bit-tpc-req");

        // A read-only picker is not a switched off one: the buttons of the callout carry the disabled
        // attribute there only to keep them from being pressed, and this class takes the look of one back
        // off them.
        parts.Add(Disabled is false && ReadOnly, "bit-tpc-rdl");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (HasFocus)
        {
            parts.Add(Styles?.Focused);
        }
    }

    protected override void OnInitialized()
    {
        _labelId = $"{_TimePickerId}-label";
        _inputId = $"{_TimePickerId}-input";
        _headerId = $"{_TimePickerId}-header";
        _footerId = $"{_TimePickerId}-footer";
        _calloutId = $"{_TimePickerId}-callout";
        _overlayId = $"{_TimePickerId}-overlay";
        _hourInputId = $"{_TimePickerId}-hour-input";
        _errorId = $"{_TimePickerId}-error";
        _errorLabelId = $"{_TimePickerId}-error-label";
        _descriptionId = $"{_TimePickerId}-description";
        _ariaDescriptionId = $"{_TimePickerId}-aria-description";
        _prefixId = $"{_TimePickerId}-prefix";
        _suffixId = $"{_TimePickerId}-suffix";

        SetDefaultValue();

        SetTimeParts(CurrentValue);

        OnValueChanged += HandleOnValueChanged;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        CascadedCalloutHtmlAttributes = null;

        CascadingParameters?.UpdateParameters(this);

        _calloutHtmlAttributes = MergeAttributes(CalloutHtmlAttributes, CascadedCalloutHtmlAttributes);

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        _calloutContent.AfterRender();

        if (firstRender is false) return;

        _dotnetObj = DotNetObjectReference.Create(this);

        try
        {
            // The swipe-to-dismiss gesture belongs to the sheet the responsive mode turns the callout into,
            // so a picker that never becomes a sheet does not get a gesture that would close it out of nowhere.
            if (Responsive && Standalone is false)
            {
                await _js.BitSwipesSetup(_calloutId, 0.25m, BitPlacement.Top, ExplicitRtl, BitSwipeOrientation.Vertical, _dotnetObj);

                // The setup is a round trip, so the picker can be gone by the time it comes back - at a point
                // where DisposeAsync had nothing to tear down yet. The gesture it registered would outlive the
                // component otherwise, so it is torn down here instead.
                if (IsDisposed)
                {
                    await _js.BitSwipesDispose(_calloutId);
                    return;
                }
            }

            if (IsDisposed) return;

            // Prevents the default behavior (scrolling the page) of the keys the field and the parts of the
            // callout are worked with, since Blazor cannot conditionally preventDefault per key.
            // A standalone picker has no field to pass along: what it carries instead is a hidden input nobody
            // can land on, so there are no field keys to cancel the defaults of.
            _abortControllerId = await _js.BitTimePickerSetup(_calloutRef,
                                                             Standalone ? null : InputElement,
                                                             _dotnetObj);

            // The setup is a round trip, so the picker can be gone by the time the controller id comes back -
            // at a point where DisposeAsync had nothing to abort yet. The listeners it registered would
            // outlive the component otherwise, so they are torn down here instead.
            if (IsDisposed)
            {
                await _js.BitTimePickerDispose(_abortControllerId);
                return;
            }

            // The autofocus attribute is only honored by the browser for an element that is part of the
            // initial document, which the input of an interactively rendered picker is not. A standalone
            // picker carries the value in a hidden input nobody is meant to land on, so the hour input - the
            // first part that is actually on the screen - takes the focus in its place.
            // It is placed ahead of an initial IsOpen: a focus() brings the field into view, and a field it scrolls
            // the page to would otherwise be moved out from under the callout just placed against it.
            if (AutoFocus && Disabled is false)
            {
                await (Standalone ? _inputHourRef : InputElement).FocusSafelyAsync();
            }

            // An initial IsOpen fired the OnSetIsOpen hook before the first render, when there was no
            // callout element to toggle yet, so the open state is applied here instead.
            if (IsOpen && Standalone is false)
            {
                await ToggleCallout();
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TimeSpan? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (value.HasNoValue())
        {
            _hour = null;
            _minute = null;
            _second = null;
            result = null;
            validationErrorMessage = null;
            return true;
        }

        if (DateTime.TryParseExact(value, GetParseFormats(), _culture, DateTimeStyles.AllowWhiteSpaces, out DateTime parsedValue) is false)
        {
            result = default;
            validationErrorMessage = InvalidErrorMessage.HasValue()
                ? InvalidErrorMessage!
                : $"The {DisplayName ?? FieldIdentifier.FieldName} field is not valid.";
            return false;
        }

        var time = parsedValue.TimeOfDay;

        // A time typed by hand is the only way a value the picker itself refuses can reach the component,
        // so it is reported rather than quietly accepted - and rather than snapped, since text that parses
        // to a refused time is a mistake to report, not a nearby intention to guess at.
        if (IsWithinBounds(time) is false)
        {
            result = default;
            validationErrorMessage = OutOfRangeErrorMessage.HasValue()
                ? OutOfRangeErrorMessage!
                : $"The {DisplayName ?? FieldIdentifier.FieldName} field is out of the allowed range.";
            return false;
        }

        if (IsTimeAllowed(time) is false)
        {
            result = default;
            validationErrorMessage = DisallowedTimeErrorMessage.HasValue()
                ? DisallowedTimeErrorMessage!
                : $"The {DisplayName ?? FieldIdentifier.FieldName} field is not an allowed time.";
            return false;
        }

        result = time;
        SetTimeParts(time);
        validationErrorMessage = null;
        return true;
    }

    protected override string? FormatValueAsString(TimeSpan? value)
    {
        if (value.HasValue is false) return null;

        DateTime time = DateTime.Today.Add(NormalizeToDay(value.Value));
        return time.ToString(GetValueFormat(), _culture);
    }



    private async Task HandleOnFocusIn()
    {
        if (Disabled) return;

        _hasFocus = true;
        ClassBuilder.Reset();
        StyleBuilder.Reset();
        await OnFocusIn.InvokeAsync();
    }

    private async Task HandleOnFocusOut()
    {
        if (Disabled) return;

        _hasFocus = false;
        ClassBuilder.Reset();
        StyleBuilder.Reset();
        await OnFocusOut.InvokeAsync();
    }

    private async Task HandleOnFocus()
    {
        if (Disabled) return;

        _hasFocus = true;
        ClassBuilder.Reset();
        StyleBuilder.Reset();
        await OnFocus.InvokeAsync();
    }

    // The callout takes the focus when it opens, so closing it has to hand the focus back rather than let it
    // fall onto the document. Only the closes the person themselves asked for restore it; a close driven from
    // code leaves the focus wherever that code put it.
    private Task CloseCallout() => CloseCallout(restoreFocus: true);

    private async Task CloseCallout(bool restoreFocus)
    {
        if (Standalone) return;
        if (Disabled) return;

        // A close that has nothing to close must stay silent, since Escape, the key that dismisses the picker,
        // reaches here whether or not it was open at the time.
        if (IsOpen is false) return;

        if (await AssignIsOpenInternal(false) is false) return;

        await ToggleCallout();

        await OnClose.InvokeAsync();

        if (restoreFocus)
        {
            await FocusInput();
        }
    }

    private async Task ToggleCallout()
    {
        if (Standalone) return;
        if (Disabled || IsDisposed) return;

        // The callout is shown and placed around the time inputs, which a closed picker leaves out of its markup, so an
        // opening waits for the render that puts them back in.
        if (IsOpen)
        {
            await _calloutContent.RenderAsync(StateHasChanged);

            if (IsDisposed) return;
        }

        await _js.BitCalloutToggleCallout(
            dotnetObj: _dotnetObj,
            componentId: _TimePickerId,
            component: null,
            calloutId: _calloutId,
            callout: null,
            overlayId: _overlayId,
            isCalloutOpen: IsOpen,
            responsiveMode: Responsive ? BitResponsiveMode.Top : BitResponsiveMode.None,
            dropDirection: DropDirection,
            // The same direction the callout renders in (the bit-tpc-rtl class covers the culture-implied
            // RTL as well), so the positioning matches the layout; one only the page or the content decides
            // is read off the picker.
            isRtl: ExplicitRtl,
            scrollContainerId: string.Empty,
            scrollOffset: 0,
            headerId: CalloutHeaderTemplate is not null ? _headerId : string.Empty,
            footerId: CalloutFooterTemplate is not null ? _footerId : string.Empty,
            setCalloutWidth: true,
            fixedCalloutWidth: false,
            maxWindowWidth: 0,
            // A floating callout is a modal dialog: the tab order is held inside it, and the focus moving on from
            // both the field and the callout - a Tab or Shift+Tab from a field that keeps the focus while it is
            // open - dismisses it rather than leaving it open behind its overlay.
            trapFocus: true,
            // No rootId: the callout is rendered inside the root, so the root is one of the ancestors the chain
            // Callouts.ts relocates it into copies anyway.
            dismissOnFocusLeave: true);
    }

    // What was typed into the field while it left the value alone: a time that does not parse yet, or one NoValidate
    // does not reject. The field shows it over the text of the value until the value moves, as CurrentValueAsString
    // alone does not under NoValidate, so the render that follows a key never takes back what was typed.
    private string? _typedText;

    private string? InputText => _typedText ?? CurrentValueAsString;

    private async Task HandleOnInputText(string? text)
    {
        var value = CurrentValue;

        var change = HandleOnChange(new ChangeEventArgs { Value = text });

        // Read before the change is awaited, since the render the event is followed by runs as it awaits.
        _typedText = value == CurrentValue ? text : null;

        await change;
    }

    private async Task HandleOnChange(ChangeEventArgs e)
    {
        if (Disabled || ReadOnly || InvalidValueBinding()) return;
        if (AllowTextInput is false) return;

        CurrentValueAsString = e.Value?.ToString();
        await OnSelectTime.InvokeAsync(CurrentValue);
    }

    // The handler of the field itself, which is the only thing OnClick reports: opening the callout from code
    // through OpenCallout is not a click on it, so it does not raise one.
    private async Task HandleOnClick()
    {
        if (Disabled) return;

        await OpenCallout();

        await OnClick.InvokeAsync();
    }

    private async Task HandleOnInputKeyDown(KeyboardEventArgs e)
    {
        if (Disabled) return;
        if (Standalone) return;

        switch (e.Key)
        {
            case "Escape":
                await CloseCallout();
                break;

            case "ArrowDown":
            case "ArrowUp":
                // Alt+Down to open and Alt+Up to close is the convention every major picker follows; a plain
                // arrow also opens, so the callout is never more than one unmodified keystroke away.
                if (e.AltKey && e.Key == "ArrowUp")
                {
                    await CloseCallout();
                }
                else
                {
                    await OpenCallout();
                }
                break;

            case "Enter":
            case " ":
                // The editable input owns those two keys - Enter submits the form it sits in and the space bar
                // types a space - so only a read-only input opens the callout with them.
                if (AllowTextInput is false)
                {
                    await OpenCallout();
                }
                break;
        }
    }

    // The dialog convention: Escape dismisses the popup from anywhere inside of it and hands the focus back
    // to the field. The keydown bubbles up here from whichever part of the callout holds it.
    private async Task HandleOnCalloutKeyDown(KeyboardEventArgs e)
    {
        if (Disabled) return;

        if (e.Key == "Escape")
        {
            await CloseCallout();
        }
    }

    // The keys of the spin button pattern. The arrow keys make the move the spin buttons make - one step,
    // wrapping around and skipping what is not allowed - rather than the one the number input would make by
    // itself, which stops at its min and max and, on the clock face of a 12-hour hour, reads the 12 it lands on
    // from 11 as the top of the same half of the day: 11 AM would step up to midnight. PageUp and PageDown make
    // a larger move of several steps, and Home and End jump to the ends of what can be selected. Enter takes
    // the time that is on the inputs and puts the focus back on the field, the way a dialog is accepted rather
    // than dismissed.
    private async Task HandleOnTimeInputKeyDown(KeyboardEventArgs e, BitTimePickerTimeUnit unit)
    {
        // Recorded before anything is awaited, so it is in place by the time the input event of the same key
        // reaches the setter of the part.
        _typedDigit = e.Key is { Length: 1 } && char.IsAsciiDigit(e.Key[0]) && e.CtrlKey is false && e.AltKey is false && e.MetaKey is false
            ? e.Key[0] - '0'
            : null;

        if (Disabled) return;

        // Closing is not a change, so it stays open to a picker that only shows its value. Alt+Up closes the
        // popup from inside it as it does from the field, and with Alt held neither arrow is a step.
        if (e.Key == "Enter" || (e.AltKey && e.Key == "ArrowUp"))
        {
            await CloseCallout();
            return;
        }

        if (e.AltKey && e.Key == "ArrowDown") return;

        if (IsInteractive is false) return;

        switch (e.Key)
        {
            case "ArrowUp":
                await ChangeTime(isNext: true, unit);
                break;

            case "ArrowDown":
                await ChangeTime(isNext: false, unit);
                break;

            case "PageUp":
                await ChangeTime(isNext: true, unit, PAGE_STEPS);
                break;

            case "PageDown":
                await ChangeTime(isNext: false, unit, PAGE_STEPS);
                break;

            case "Home":
                await MoveToEdge(unit, first: true);
                break;

            case "End":
                await MoveToEdge(unit, first: false);
                break;

            default:
                // The half of the day is set from the keyboard the way every desktop clock field does it,
                // with the first letter of the designator of the culture - "a"/"p" in English, and whatever
                // the culture writes AM and PM with elsewhere - so reaching the other half does not mean
                // tabbing over to the two buttons that show it. A modified key (Ctrl+A, Cmd+P, ...) is a
                // shortcut of the browser or the page, not a designator.
                if (TimeFormat == BitTimeFormat.TwelveHours && e.Key.Length == 1 && e.CtrlKey is false && e.MetaKey is false && e.AltKey is false)
                {
                    var pm = MatchesMeridiem(e.Key, pm: true);

                    if (pm || MatchesMeridiem(e.Key, pm: false))
                    {
                        await MoveToHalf(pm);
                    }
                }
                break;
        }
    }

    // Whether a typed character is the one the culture starts its AM or its PM designator with. A culture
    // that leaves a designator empty says nothing about that half, so nothing matches it.
    private bool MatchesMeridiem(string key, bool pm)
    {
        var designator = pm ? _culture.DateTimeFormat.PMDesignator : _culture.DateTimeFormat.AMDesignator;

        if (designator.HasNoValue()) return false;

        return string.Compare(key, 0, designator, 0, 1, _culture, CompareOptions.IgnoreCase) == 0;
    }

    // The first or the last value the unit can be set to, which is the first one its predicate accepts from
    // either end of the clock face; the bounds are applied by the update that follows.
    private async Task MoveToEdge(BitTimePickerTimeUnit unit, bool first)
    {
        SeedFromStartingValue();

        switch (unit)
        {
            case BitTimePickerTimeUnit.Hour:
                // In the 12-hour format the ends of the hour input are the ends of the half of the day it
                // is in, so Home and End do not carry a morning time into the afternoon.
                if (TimeFormat == BitTimeFormat.TwelveHours)
                {
                    var start = _hour is >= 12 ? 12 : 0;
                    var inHalf = BitTimeSteps.FindAllowedFrom(first ? 0 : 11, first, 12, h => IsHourAllowed(start + h));
                    if (inHalf.HasValue is false)
                    {
                        UndoSeed();
                        return;
                    }
                    _hour = start + inHalf.Value;
                }
                else
                {
                    var hour = BitTimeSteps.FindAllowedFrom(first ? 0 : 23, first, 24, IsHourAllowed);
                    if (hour.HasValue is false)
                    {
                        UndoSeed();
                        return;
                    }
                    _hour = hour;
                }
                break;

            case BitTimePickerTimeUnit.Minute:
                var minute = BitTimeSteps.FindAllowedFrom(first ? 0 : 59, first, 60, IsMinuteAllowed);
                if (minute.HasValue is false)
                {
                    UndoSeed();
                    return;
                }
                _minute = minute;
                break;

            case BitTimePickerTimeUnit.Second:
                var second = BitTimeSteps.FindAllowedFrom(first ? 0 : 59, first, 60, IsSecondAllowed);
                if (second.HasValue is false)
                {
                    UndoSeed();
                    return;
                }
                _second = second;
                break;
        }

        await UpdateCurrentValue();
    }

    // Internal rather than private so that BitTimePickerParams can run it again after it has filled the
    // Culture in: the cascade reaches the component after the CallOnSet hook has already run.
    internal void OnSetCulture()
    {
        _culture = Culture ?? CultureInfo.CurrentUICulture;
    }

    private void OnSetIsOpen()
    {
        // Captured now: the lambda below runs later, so a rapid second change to IsOpen before it has
        // run must not make both invocations act on the same (latest) state.
        var isOpen = IsOpen;

        // The internal open/close flows toggle the callout themselves right after assigning IsOpen, so they
        // can await the toggle and order their focus work after it. The hook only toggles for a change pushed
        // from the outside through the IsOpen parameter, which otherwise has no path to the JS side that
        // actually shows and hides the callout. Before the first render there is no element to toggle (and
        // during prerendering not even a JS runtime to call); an initial IsOpen is applied by OnAfterRenderAsync.
        if (_internalIsOpenChange || IsRendered is false || Standalone) return;

        _ = InvokeAsync(async () =>
        {
            await ToggleCallout();

            // The callout holds the tab order while it is open, so an open pushed in from the outside has to
            // move the focus into it exactly as a click on the field does - otherwise the focus is left on the
            // page behind an overlay that it can no longer reach. FocusHourInput leaves an editable field
            // alone, where the text the person came to type has to keep the focus.
            if (isOpen)
            {
                await FocusHourInput();
            }

            await (isOpen ? OnOpen.InvokeAsync() : OnClose.InvokeAsync());
        });
    }

    // The flows that follow AssignIsOpen with their own awaited ToggleCallout mark the change as internal,
    // so the OnSetIsOpen hook does not toggle the callout a second time.
    private async Task<bool> AssignIsOpenInternal(bool value)
    {
        _internalIsOpenChange = true;
        try
        {
            return await AssignIsOpen(value);
        }
        finally
        {
            _internalIsOpenChange = false;
        }
    }

    private async Task FocusInput()
    {
        if (Standalone || IsRendered is false || IsDisposed) return;

        await InputElement.FocusSafelyAsync();
    }

    // The time inputs are the part of an opened picker the keyboard acts on, so the first of them takes the
    // focus - unless the input is editable, where the text the person came to type has to keep it.
    private async Task FocusHourInput()
    {
        if (AllowTextInput || IsRendered is false || IsDisposed) return;

        await _inputHourRef.FocusSafelyAsync();
    }

    private async Task UpdateCurrentValue()
    {
        // A change of any part always produces a time: the parts that have not been touched yet fall back to
        // zero rather than holding the value at null until every one of them has been set by hand. The seconds
        // of a bound value are carried through even on a picker that does not show them, so stepping an hour
        // does not quietly throw away a part of the value it was given.
        if (_hour.HasValue is false && _minute.HasValue is false && _second.HasValue is false)
        {
            CurrentValue = null;
        }
        else
        {
            NormalizeParts();

            CurrentValue = new TimeSpan(_hour!.Value, _minute!.Value, _second!.Value);
        }

        await OnSelectTime.InvokeAsync(CurrentValue);
    }

    private Task HandleOnAmClick() => MoveToHalf(pm: false);

    private Task HandleOnPmClick() => MoveToHalf(pm: true);

    // "12:-- am" is "00:--" and "12:-- pm" is "12:--" in 24h, so the meridiem is the twelve-hour offset the
    // hour of the day is carried across - and an hour already in the target half stays exactly where it is,
    // noon included. An empty picker has no hour to carry, so the buttons leave it empty - unless a starting
    // value says where an empty picker begins, which is the hour they then carry across.
    private async Task MoveToHalf(bool pm)
    {
        if (IsInteractive is false) return;

        SeedFromStartingValue();

        if (_hour.HasValue is false) return;

        var target = (_hour.Value % 12) + (pm ? 12 : 0);

        var allowed = SnapHourInHalf(target, current: null);
        if (allowed.HasValue is false)
        {
            UndoSeed();
            return;
        }

        _hour = allowed;

        await UpdateCurrentValue();
    }

    private async Task HandleOnNowClick()
    {
        if (IsInteractive is false) return;

        var now = GetNow();

        // The button picks the time the picker itself could have been moved to: the current time snapped to
        // the nearest the constraints accept. Each part is judged against the parts already picked rather than
        // against what the inputs still hold, since a bound that bites inside an hour makes the minutes it
        // leaves depend on the hour being landed on.
        var hour = BitTimeSteps.FindNearestAllowed(now.Hours, 24, IsHourAllowed);
        if (hour.HasValue is false) return;

        var minute = BitTimeSteps.FindNearestAllowed(now.Minutes, 60, m => IsMinuteAllowed(m, hour));
        if (minute.HasValue is false) return;

        // A picker that does not show the seconds should not hold a hidden value the input cannot display.
        var second = ShowSeconds
            ? BitTimeSteps.FindNearestAllowed(now.Seconds, 60, s => IsSecondAllowed(s, hour, minute))
            : 0;
        if (second.HasValue is false) return;

        _hour = hour;
        _minute = minute;
        _second = second;

        await UpdateCurrentValue();

        // The button sets every part at once, so the selection it makes is already complete.
        if (AutoClose && Standalone is false)
        {
            await CloseCallout();
        }
    }

    // The time of day the picker takes for "now": the one the application pinned down, otherwise the clock read
    // in the time zone of the picker - which is not the server's own local time just because that is where the
    // component happens to run.
    private TimeSpan GetNow()
    {
        if (Now.HasValue) return NormalizeToDay(Now.Value);

        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZone ?? TimeZoneInfo.Local).TimeOfDay;
    }

    private async Task HandleOnClearClick()
    {
        if (IsInteractive is false) return;

        _typedText = null;
        _hour = null;
        _minute = null;
        _second = null;

        // Text the picker refused is kept on the input exactly as it was typed, and the value it failed to
        // produce is already null - so clearing the value alone would change nothing and leave the rejected
        // text sitting in the field. Clearing the string is what takes it off, along with the validation
        // message it produced.
        if (AllowTextInput && CurrentValueAsString.HasValue())
        {
            await SetCurrentValueAsStringAsync(null);
        }

        await UpdateCurrentValue();

        await OnClear.InvokeAsync();
    }

    private void HandleOnValueChanged(object? sender, EventArgs args)
    {
        _typedText = null;

        SetTimeParts(CurrentValue);
    }

    // Where an empty picker begins: the parts of the starting value, so the first change made to it lands
    // around there instead of around midnight. Without a starting value an empty picker stays empty, and a
    // picker that already holds a time is left alone.
    private void SeedFromStartingValue()
    {
        if (StartingValue.HasValue is false) return;

        if (_hour.HasValue || _minute.HasValue || _second.HasValue) return;

        SetTimeParts(StartingValue);
    }

    // Seeding leaves the parts holding a time the value itself has not been given: every flow that seeds only
    // reaches the value through UpdateCurrentValue, so parts without a value are a seed nothing committed yet.
    private bool HasUncommittedSeed => CurrentValue.HasValue is false
                                    && (_hour.HasValue || _minute.HasValue || _second.HasValue);

    // A change that aborts hands the seed it took back. The starting value is where an empty picker begins,
    // not a time it was given, so a change the constraints refused must leave the inputs as empty as it found
    // them rather than showing a time the value does not have.
    private void UndoSeed()
    {
        if (HasUncommittedSeed is false) return;

        SetTimeParts(null);
    }

    private bool? IsAm()
    {
        if (_hour.HasValue is false) return null;

        return _hour.Value < 12; // am is 00:00 to 11:59
    }

    private void HandleOnHourFocus() => HandleOnTimeInputFocus(BitTimePickerTimeUnit.Hour);

    private void HandleOnMinuteFocus() => HandleOnTimeInputFocus(BitTimePickerTimeUnit.Minute);

    private void HandleOnSecondFocus() => HandleOnTimeInputFocus(BitTimePickerTimeUnit.Second);

    // Every input starts its own run of digits, however it was reached - by Tab, by the pointer, or by the
    // advance of the one before it. Its text is selected by the script as the focus lands (see TimePicker.ts)
    // rather than from here a round trip later, when the focus may already have moved on.
    private void HandleOnTimeInputFocus(BitTimePickerTimeUnit unit)
    {
        _focusedUnit = unit;
        _typedDigitCount = 0;
    }

    private void HandleOnTimeInputBlur()
    {
        _focusedUnit = null;
    }

    // The digit the last keydown typed, taken once by the input event it produces. A number input also changes
    // with the arrow keys and the wheel, which are no typing, so only a change announced by a digit key counts
    // towards the advance.
    private int? TakeTypedDigit()
    {
        var digit = _typedDigit;
        _typedDigit = null;
        return digit;
    }

    // A part is complete once another digit could not extend it: after its second digit, or after a first one
    // that no second could keep in range - a 3 in the hour of a 24-hour picker is already 03.
    private void AdvanceAfterTyping(BitTimePickerTimeUnit unit, int? typedDigit, int max)
    {
        if (AutoAdvance is false || typedDigit.HasValue is false) return;

        _typedDigitCount++;

        if (_typedDigitCount < 2 && typedDigit.Value * 10 <= max) return;

        _typedDigitCount = 0;

        ElementReference? next = unit switch
        {
            BitTimePickerTimeUnit.Hour => _inputMinuteRef,
            BitTimePickerTimeUnit.Minute when ShowSeconds => _inputSecondRef,
            _ => null
        };

        if (next.HasValue is false) return;

        _ = FocusTimeInput(next.Value);
    }

    private async Task FocusTimeInput(ElementReference input)
    {
        if (IsRendered is false || IsDisposed) return;

        await input.FocusSafelyAsync();
    }

    private async Task HandleOnTimeInputWheel(WheelEventArgs e, BitTimePickerTimeUnit unit)
    {
        if (IsWheelSpinEnabled is false) return;

        // The wheel only moves the input the user is actually on. Reacting to a merely hovered one - or to a
        // scroll that carries no modifier - would silently change the time while the page is being scrolled.
        if (e.ShiftKey is false || _focusedUnit != unit) return;

        // Shift turns a vertical wheel into a horizontal one on macOS and in Chromium, so the movement can
        // arrive in DeltaX with DeltaY left at 0.
        var delta = e.DeltaY != 0 ? e.DeltaY : e.DeltaX;
        if (delta == 0) return;

        await ChangeTime((delta < 0) != InvertMouseWheel, unit);
    }

    // Rendered onto the time inputs as a data attribute rather than pushed over interop, so the script that has
    // to cancel the browser's own Shift+wheel scrolling reads the current state straight off the element.
    private bool IsWheelSpinEnabled => IsInteractive && NoMouseWheel is false;

    // The wheel only moves the input that has the focus, so only that one listens to it: a page scrolled over an open
    // picker sends nothing to .NET. The focus handlers render, which is what binds and unbinds it.
    private bool ListensToWheel(BitTimePickerTimeUnit unit) => _focusedUnit == unit && IsWheelSpinEnabled;

    // How many steps PageUp and PageDown move a time input by: the larger move of the spin button pattern.
    private const int PAGE_STEPS = 5;

    private async Task ChangeTime(bool isNext, BitTimePickerTimeUnit unit, int steps = 1)
    {
        SeedFromStartingValue();

        for (var i = 0; i < steps; i++)
        {
            switch (unit)
            {
                case BitTimePickerTimeUnit.Hour:
                    _hour = BitTimeSteps.StepToAllowed(_hour, isNext, 24, IsHourAllowed) ?? _hour;
                    break;

                case BitTimePickerTimeUnit.Minute:
                    _minute = BitTimeSteps.StepToAllowed(_minute, isNext, 60, IsMinuteAllowed) ?? _minute;
                    break;

                case BitTimePickerTimeUnit.Second:
                    _second = BitTimeSteps.StepToAllowed(_second, isNext, 60, IsSecondAllowed) ?? _second;
                    break;
            }
        }

        await UpdateCurrentValue();
    }

    // The search stays inside the half of the day the hour is in, so snapping never flips a morning time into
    // an afternoon one behind the person's back.
    private int? SnapHourInHalf(int hour, int? current)
    {
        var start = hour >= 12 ? 12 : 0;

        // An hour in the other half is no anchor for the direction of the change, since the change is the
        // jump between the halves itself.
        int? currentInHalf = current.HasValue && (current.Value >= 12) == (start == 12) ? current.Value - start : null;

        var nearest = BitTimeSteps.FindAllowedNear(hour - start, currentInHalf, 12, h => IsHourAllowed(start + h));

        return nearest.HasValue ? start + nearest.Value : null;
    }

    // Where the grids of the steps start: the minimum the application declared, so a picker whose range begins
    // at 09:07 can still be set to 09:07. Not the effective bound, which DisablePast moves along with the clock
    // and which would drag the grid with it, leaving the selectable times a different set every minute.
    private TimeSpan? GridAnchor => BitTimeSteps.ClampToDay(MinTime);

    // What the hour can be set to, which is every constraint of the picker at once: the step lays a grid over
    // the day that the hour sits on, the predicate of the application has its say, and the bounds cut the ends
    // off. Everything that moves the hour - the spin buttons, the keyboard, the now button, a typed hour -
    // asks this one question, so none of them can land somewhere another one would refuse.
    private bool IsHourAllowed(int hour)
    {
        if (hour is < 0 or > 23) return false;

        if (BitTimeSteps.IsOnGrid(hour, HourStep, GridAnchor?.Hours ?? 0, 24) is false) return false;

        if (AllowedHours is not null && AllowedHours(hour) is false) return false;

        var min = MinBound;
        var max = MaxBound;

        if (min.HasValue && hour < min.Value.Hours) return false;

        if (max.HasValue && hour > max.Value.Hours) return false;

        return true;
    }

    /// <inheritdoc cref="IsHourAllowed"/>
    private bool IsMinuteAllowed(int minute) => IsMinuteAllowed(minute, _hour);

    private bool IsMinuteAllowed(int minute, int? hour)
    {
        if (minute is < 0 or > 59) return false;

        if (BitTimeSteps.IsOnGrid(minute, MinuteStep, GridAnchor?.Minutes ?? 0, 60) is false) return false;

        if (AllowedMinutes is not null && AllowedMinutes(minute) is false) return false;

        // The bounds only bite inside their own hour: every minute of an hour that is strictly within the
        // range is selectable, and no minute of an hour outside of it is - which the hour has already refused.
        if (hour.HasValue is false) return true;

        var min = MinBound;
        var max = MaxBound;

        if (min.HasValue && hour == min.Value.Hours && minute < min.Value.Minutes) return false;

        if (max.HasValue && hour == max.Value.Hours && minute > max.Value.Minutes) return false;

        return true;
    }

    /// <inheritdoc cref="IsHourAllowed"/>
    private bool IsSecondAllowed(int second) => IsSecondAllowed(second, _hour, _minute);

    private bool IsSecondAllowed(int second, int? hour, int? minute)
    {
        if (second is < 0 or > 59) return false;

        if (BitTimeSteps.IsOnGrid(second, SecondStep, GridAnchor?.Seconds ?? 0, 60) is false) return false;

        if (AllowedSeconds is not null && AllowedSeconds(second) is false) return false;

        // As with the minutes, the bounds only bite inside the minute they fall in.
        if (hour.HasValue is false || minute.HasValue is false) return true;

        var min = MinBound;
        var max = MaxBound;

        if (min.HasValue && hour == min.Value.Hours && minute == min.Value.Minutes
                         && second < min.Value.Seconds) return false;

        if (max.HasValue && hour == max.Value.Hours && minute == max.Value.Minutes
                         && second > max.Value.Seconds) return false;

        return true;
    }

    // Whether a whole time is one the picker itself could have been moved to. The parts are asked about each
    // other rather than about whatever is on the inputs, since the time being judged is not the one they hold.
    private bool IsTimeAllowed(TimeSpan time)
    {
        return AllowedHours?.Invoke(time.Hours) is not false
            && AllowedMinutes?.Invoke(time.Minutes) is not false
            && AllowedSeconds?.Invoke(time.Seconds) is not false;
    }

    // Every part brought onto a value the picker accepts, from the hour down. A part that was never touched
    // starts at zero rather than holding the whole value at null, and the parts below the one that just moved
    // follow it: a bound that bites inside an hour leaves a minute selectable in one hour and refused in the
    // next, so an hour that moves has to take the minute with it rather than produce a time out of range.
    private void NormalizeParts()
    {
        _hour ??= 0;
        _minute ??= 0;
        _second ??= 0;

        var min = MinBound;
        var max = MaxBound;

        if (IsHourAllowed(_hour.Value) is false)
        {
            _hour = SnapIntoRange(_hour.Value, min?.Hours, max?.Hours, true, true, 24, IsHourAllowed) ?? _hour;
        }

        if (IsMinuteAllowed(_minute.Value) is false)
        {
            _minute = SnapIntoRange(_minute.Value, min?.Minutes, max?.Minutes,
                                    _hour == min?.Hours, _hour == max?.Hours, 60, IsMinuteAllowed) ?? _minute;
        }

        if (IsSecondAllowed(_second.Value) is false)
        {
            _second = SnapIntoRange(_second.Value, min?.Seconds, max?.Seconds,
                                    _hour == min?.Hours && _minute == min?.Minutes,
                                    _hour == max?.Hours && _minute == max?.Minutes, 60, IsSecondAllowed) ?? _second;
        }
    }

    // A part that has fallen out of the range moves to the end of the range it fell out of rather than to
    // whichever accepted value happens to be nearest: dropping below the minute the range starts at is a move
    // to that minute, not a wrap to the far end of the hour. The ends only bite where the parts above the one
    // being moved are the ones the bound falls in, which is what the two flags say.
    private static int? SnapIntoRange(int value, int? min, int? max, bool atMin, bool atMax, int range, Func<int, bool> isAllowed)
    {
        if (atMin && min.HasValue && value < min.Value) return BitTimeSteps.FindAllowedFrom(min.Value, true, range, isAllowed);

        if (atMax && max.HasValue && value > max.Value) return BitTimeSteps.FindAllowedFrom(max.Value, false, range, isAllowed);

        return BitTimeSteps.FindNearestAllowed(value, range, isAllowed);
    }

    private async Task HandleOnPointerDown(bool isNext, BitTimePickerTimeUnit unit)
    {
        if (IsInteractive is false) return;

        // Recorded before the step is taken: the step awaits the OnSelectTime of the consumer, and a release
        // handled while that is pending has to keep the hold below from starting (see BitSpinPress).
        _spinPress.Press();

        await ChangeTime(isNext, unit);

        if (IsDisposed) return;

        _spinPress.Hold(ContinuousSpinDelay, token => InvokeAsync(() => ContinuousChangeTime(isNext, unit, token)));
    }

    // The keyboard fires no pointer events on a button, only the click - which a pointer press also fires
    // after it has already stepped once and started the press-and-hold. A keyboard "click" is told apart by
    // its detail of zero, so each source steps exactly once.
    private async Task HandleOnSpinClick(MouseEventArgs e, bool isNext, BitTimePickerTimeUnit unit)
    {
        if (e.Detail != 0) return;
        if (IsInteractive is false) return;

        await ChangeTime(isNext, unit);
    }

    // A loop rather than a call that ends in another one of itself: a button held for a few seconds is
    // hundreds of ticks, and every one of them would otherwise leave a frame of its own alive until the whole
    // chain unwinds at the end of the press.
    private async Task ContinuousChangeTime(bool isNext, BitTimePickerTimeUnit unit, CancellationToken token)
    {
        while (token.IsCancellationRequested is false && IsDisposed is false)
        {
            if (IsInteractive is false) return;

            var partBeforeStep = GetTimePart(unit);

            await ChangeTime(isNext, unit);

            if (token.IsCancellationRequested || IsDisposed) return;

            // A tick that moved nothing will not move anything on the next one either - the constraints of
            // the picker can leave a part with a single selectable value, or with none - so the held button
            // has run out of room. Without this it would spend the rest of the press re-rendering a value
            // that never changes again.
            if (GetTimePart(unit) == partBeforeStep) return;

            StateHasChanged();

            try
            {
                await Task.Delay(Math.Max(1, ContinuousSpinInterval), token);
            }
            catch (OperationCanceledException)
            {
                // The button was released while the next tick was pending; ending the loop here stops the
                // spin right away instead of waiting the interval out first.
                return;
            }
        }
    }

    private int? GetTimePart(BitTimePickerTimeUnit unit) => unit switch
    {
        BitTimePickerTimeUnit.Hour => _hour,
        BitTimePickerTimeUnit.Minute => _minute,
        _ => _second
    };

    // The press is over and nothing on screen says so, so the event renders nothing: every pass of the pointer over a
    // spin button ends here.
    private void HandleOnPointerUpOrOut()
    {
        SkipEventRender();

        _spinPress.Release();
    }

    // Whether the picker currently accepts a change, which is what every pointer, keyboard and button path is
    // gated on so none of them has to repeat the three states that close the picker to the user.
    private bool IsInteractive => Disabled is false && ReadOnly is false && InvalidValueBinding() is false;

    private bool HasActions => ShowNowButton || ShowClearButton;

    private bool StandaloneHasLabel => Standalone && (LabelTemplate is not null || Label.HasValue());

    // The element carrying _descriptionId is only rendered when there is something to put in it, so the
    // id is only referenced when it points at something.
    private bool HasDescription => DescriptionTemplate is not null || Description.HasValue();

    // The same, for the element carrying _errorId.
    private bool HasErrorMessage => ErrorMessage.HasValue() || ErrorMessageTemplate is not null;

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app
    // has no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && HasErrorMessage is false ? FieldValidationMessage : null;

    // Whether the error line under the field is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => HasErrorMessage || ShownValidationMessage is not null;

    // A rejection the app decided on its own, which the EditContext knows nothing about. A message is
    // one: a field that says what is wrong with its value is a field saying the value is wrong.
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

    // Every piece of text that describes the field rather than names it, in reading order: what is wrong
    // with the value first, then the visible helper text, then the one written for a screen reader alone.
    // The text addons of the field come last: a "UTC" beside the time is context a sighted user reads along
    // with it. A template is arbitrary markup, which is left to its author to label.
    // A standalone picker renders no field, so it has no addons to point at.
    private string? DescribedBy
    {
        get
        {
            var hasField = Standalone is false;

            return JoinTokenLists(
                // A label stands in for the template on focus as well, which may well be a bare icon with
                // no text to describe the field with at all. The forced state's label gives way to a message of
                // the EditContext on screen, which is the text the reader can see.
                HasErrorAriaLabel && (HasErrorMessage || ShownValidationMessage is null) ? _errorLabelId
                    : HasErrorLine ? _errorId
                    : null,
                HasDescription ? _descriptionId : null,
                AriaDescription.HasValue() ? _ariaDescriptionId : null,
                hasField && PrefixTemplate is null && Prefix.HasValue() ? _prefixId : null,
                hasField && SuffixTemplate is null && Suffix.HasValue() ? _suffixId : null);
        }
    }

    // The clear button of the field, which is the same action as the one in the callout: a click on it
    // must not also open the popup the click on the field around it would.
    private async Task HandleOnInputClearClick()
    {
        if (IsInteractive is false) return;

        await HandleOnClearClick();

        await FocusInput();
    }

    // The clear button of the callout disables itself once there is nothing left to clear, and a button disabled
    // under the focus drops it onto the document - out of the dialog the focus is held in, where Escape no longer
    // reaches the picker. The hour input, the first part of the time just cleared, takes the focus before that.
    private async Task HandleOnCalloutClearClick()
    {
        if (IsInteractive is false) return;

        await HandleOnClearClick();

        await FocusTimeInput(_inputHourRef);
    }

    // The string rather than the value, so a picker holding text it refused - which has no value at all -
    // still offers the one control that takes that text back off the field.
    private bool HasValueToClear => CurrentValueAsString.HasValue();

    private bool ShowsInputClearButton => ShowInputClearButton
                                       && Standalone is false
                                       && ReadOnly is false
                                       && Disabled is false
                                       && HasValueToClear;

    // The format the value is written in: the one the application asked for, otherwise the pattern of the
    // culture, rewritten into the clock format of the picker - so a time is written with the separators,
    // the order and the designators of the culture rather than a pattern hardcoded here. The parts are
    // padded, so the field spells the time the same way the two-digit inputs of the callout do.
    private string GetValueFormat()
    {
        if (ValueFormat.HasValue()) return ValueFormat!;

        return BitTimePatterns.GetTimePattern(_culture, TimeFormat, ShowSeconds, padded: true);
    }

    // What a typed time is read with. A format the application set is taken literally - it asked for that
    // one - but the default is only how the picker writes a time, not the only way a person may write it:
    // the other clock format, and either of them with or without the seconds, are the same time spelled
    // differently, so they are accepted as well and rewritten into the canonical format afterwards. The
    // patterns here are the narrow ones, which accept a part written with or without its leading zero -
    // the padded ones the field is written with would accept nothing but a padded value.
    private string[] GetParseFormats()
    {
        if (ValueFormat.HasValue()) return [ValueFormat!];

        List<string> formats = [];

        void Add(string format)
        {
            if (formats.Contains(format)) return;

            formats.Add(format);
        }

        Add(BitTimePatterns.GetTimePattern(_culture, TimeFormat, ShowSeconds, padded: true));
        Add(BitTimePatterns.GetTimePattern(_culture, TimeFormat, ShowSeconds));
        Add(BitTimePatterns.GetTimePattern(_culture, TimeFormat, ShowSeconds is false));
        Add(BitTimePatterns.GetTimePattern(_culture, OtherTimeFormat, ShowSeconds));
        Add(BitTimePatterns.GetTimePattern(_culture, OtherTimeFormat, ShowSeconds is false));

        // The bare spellings on top of the patterns of the culture, so a time typed with a plain colon
        // still lands in a picker whose culture separates the parts with something else.
        Add("H:mm");
        Add("H:mm:ss");
        Add("h:mm tt");
        Add("h:mm:ss tt");

        return [.. formats];
    }

    private BitTimeFormat OtherTimeFormat => TimeFormat == BitTimeFormat.TwelveHours
        ? BitTimeFormat.TwentyFourHours
        : BitTimeFormat.TwelveHours;

    // Every part of the picker works on a time of day, so a value that is not one - a negative span, or one
    // of a day or more - is read as the time of day it lands on rather than rendered as a broken part.
    private static TimeSpan NormalizeToDay(TimeSpan time)
    {
        var ticks = time.Ticks % TimeSpan.TicksPerDay;

        return TimeSpan.FromTicks(ticks < 0 ? ticks + TimeSpan.TicksPerDay : ticks);
    }

    private void SetTimeParts(TimeSpan? value)
    {
        if (value.HasValue is false)
        {
            _hour = null;
            _minute = null;
            _second = null;
            return;
        }

        var time = NormalizeToDay(value.Value);

        _hour = time.Hours;
        _minute = time.Minutes;
        _second = time.Seconds;
    }

    private bool IsRtl() => BitCssClasses.IsRtl(Dir, _culture);

    // The direction the picker knows it is laid out in: the one it was given, or the one its culture implies - and
    // null when it is the page's or the content's to say, which only the browser knows.
    internal override bool? ExplicitRtl => BitCssClasses.ExplicitRtl(Dir, _culture);

    private string GetColorClass()
    {
        return BitCssClasses.Color(Color, "bit-tpc");
    }

    private string GetSizeClass()
    {
        return BitCssClasses.Size(Size, "bit-tpc");
    }

    // The bounds are times of day, so one that falls outside of a day is pulled back into one before anything
    // is compared against it. Without it the typed input would compare the whole span while the spin buttons
    // work on the parts of it, and the two would disagree about the same value. Disabling the past or the
    // future puts the current time in as a bound of its own, and where the two overlap the narrower one wins.
    private TimeSpan? MinBound
    {
        get
        {
            var min = BitTimeSteps.ClampToDay(MinTime);

            if (DisablePast is false) return min;

            var now = NowBound();

            return (min.HasValue && min.Value > now) ? min : now;
        }
    }

    /// <inheritdoc cref="MinBound"/>
    private TimeSpan? MaxBound
    {
        get
        {
            var max = BitTimeSteps.ClampToDay(MaxTime);

            if (DisableFuture is false) return max;

            var now = NowBound();

            return (max.HasValue && max.Value < now) ? max : now;
        }
    }

    // The current time at the precision the picker works in, so the minute that is running is still one that
    // can be picked: a bound of 10:30:45 would leave 10:30 in the past on a picker that cannot pick seconds.
    private TimeSpan NowBound()
    {
        var now = GetNow();

        return ShowSeconds
            ? new TimeSpan(now.Hours, now.Minutes, now.Seconds)
            : new TimeSpan(now.Hours, now.Minutes, 0);
    }

    // Only the bounds are enforced on typed text, not the steps: a step is the granularity the spin buttons
    // move in, and a typed time that is inside the range is a time the person meant.
    private bool IsWithinBounds(TimeSpan time)
    {
        var min = MinBound;
        var max = MaxBound;

        if (min.HasValue && time < min.Value) return false;

        if (max.HasValue && time > max.Value) return false;

        return true;
    }

    // The callout and the overlay are rendered inside the root and relocated to the body while the callout is
    // open; Callouts.ts moves them into a copy of the chain of ancestors they leave, the root among them, so a
    // public --bit-TimePicker-* variable set on an ancestor or through its class, in Style or in Styles.Root reaches
    // them like any inherited value. The display is written here rather than in the stylesheet because it is
    // what the component toggles the layer with.
    private string GetOverlayStyles()
    {
        return $"display:{(IsOpen ? "block" : "none")};{Styles?.Overlay}";
    }

    private string GetCalloutCssClasses()
    {
        // The callout is rendered inside the root, but while it is open it is relocated into a copy of the root
        // that leaves the library's own classes behind (see mirroredClasses in Callouts.ts), so the root's color
        // and size classes never reach it there. An explicit color and size are declared on the callout itself,
        // which is what gives it the custom properties of its color and size wherever it is.
        List<string> classes = ["bit-tpc-cal"];

        classes.AddIfHasValue(GetColorClass());
        classes.AddIfHasValue(GetSizeClass());

        if (Classes?.Callout is not null)
        {
            classes.Add(Classes.Callout);
        }

        // The responsive mode turns the callout into a sheet that slides in from the top of the screen,
        // which a standalone picker - part of the page, with no callout to slide anywhere - would only be
        // hidden by.
        if (Responsive && Standalone is false)
        {
            classes.Add("bit-tpc-res");
        }

        if (IsRtl())
        {
            classes.Add("bit-tpc-rtl");
        }

        // The buttons of a read-only picker all sit in the callout, which is moved out of the root while it
        // is open, so the class that keeps them from looking disabled has to be repeated here.
        if (Disabled is false && ReadOnly)
        {
            classes.Add("bit-tpc-rdl");
        }

        return string.Join(' ', classes).Trim();
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await base.DisposeAsync(disposing);

        _spinPress.Dispose();
        _calloutContent.Release();
        OnValueChanged -= HandleOnValueChanged;

        try
        {
            await _js.BitTimePickerDispose(_abortControllerId);
            await _js.BitCalloutClearCallout(_calloutId);
            await _js.BitSwipesDispose(_calloutId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        finally
        {
            // Owned here rather than left to the JS side, which only holds the reference while a callout or a
            // swipe gesture is set up - leaking it in every other case.
            _dotnetObj?.Dispose();
        }
    }
}
