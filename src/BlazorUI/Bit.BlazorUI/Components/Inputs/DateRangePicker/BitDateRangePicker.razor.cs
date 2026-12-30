using System.Text;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// A BitDateRangePicker offers a drop-down control that’s optimized for picking two dates from a calendar view where contextual information like the day of the week or fullness of the calendar is important.
/// </summary>
public partial class BitDateRangePicker : BitInputBase<BitDateRangePickerValue?>
{
    private const int MAX_WIDTH = 470;
    private const int MONTH_WIDTH = 240;
    private const int PRESETS_WIDTH = 130;
    private const int MAX_MONTH_COUNT = 3;
    private const int DEFAULT_WEEK_COUNT = 6;
    private const int DEFAULT_DAY_COUNT_PER_WEEK = 7;
    private const int MAX_EXCLUDED_SCAN_DAYS = 1100;



    private bool _hasFocus;
    private bool _internalIsOpenChange;
    private int _currentYear;
    private int _currentMonth;
    private int _yearPickerEndYear;
    private int _yearPickerStartYear;
    private bool _focusAfterRender;
    private int? _focusedYearCell;
    private int? _focusedMonthCell;
    private bool _focusTimePickerAfterRender;
    private string? _focusElementIdAfterRender;

    // Whether the end time on screen is one the user set while the range had no end date yet. Every change of the
    // value re-derives the four time fields from it, and with no end date to read the end time from, that would
    // put a time the user chose for the end back to the starting one before the end day it is meant for is picked.
    private bool _endTimeChosen;
    private DateTime? _focusedDate;
    private DateTime? _hoveredDate;
    private HashSet<DateTime> _disabledDates = [];
    private HashSet<DateTime> _highlightedDates = [];
    private HashSet<DayOfWeek> _disabledDaysOfWeek = [];
    private bool _showMonthPicker = true;
    private bool _isTimePickerOverlayOnTop;
    private bool _isMonthPickerOverlayOnTop;
    private bool _showTimePickerAsOverlayInternal;
    private bool _showMonthPickerAsOverlayInternal;
    // Whether the container of a standalone picker is too narrow for its panes side by side, as the script last measured
    // them in the layout below (WatchWidth).
    private bool _isTooNarrow;
    private (BitSize?, BitTimeFormat, string, int, bool, bool, bool, bool)? _watchedLayout;
    // Whether the call that starts or ends the watch was lost, so the next render makes it again.
    private bool _isWatchLost;
    private BitDateRangePickerPreset? _selectedPreset;
    private bool _valueSnapshotTaken;
    private BitDateRangePickerValue? _valueSnapshot;
    private TimeZoneInfo _timeZone = TimeZoneInfo.Local;
    private CultureInfo _culture = CultureInfo.CurrentUICulture;
    private readonly BitDayCells _dayCells = new();
    private readonly BitSpinPress _spinPress = new();
    private DotNetObjectReference<BitDateRangePicker>? _dotnetObj;
    // Whether the grids are in the callout: only while it is open (BitPopupContent).
    private readonly BitPopupContent _calloutContent = new();

    // The closest excluded day on each side of the picked start date, which bounds how far the range
    // can reach with ExcludeDisabledDates on without rescanning the span for every rendered cell.
    private DateTime? _excludedLowerBound;
    private DateTime? _excludedUpperBound;

    // The number of months actually rendered side by side, which drops back to a single month
    // when the viewport cannot fit the requested MonthCount.
    private int _monthCount = 1;
    private int _fittingMonthCount = MAX_MONTH_COUNT;
    private string[] _monthTitles = [string.Empty];
    private DateTime?[][,] _daysOfMonths = [new DateTime?[DEFAULT_WEEK_COUNT, DEFAULT_DAY_COUNT_PER_WEEK]];

    private string? _labelId;
    private string? _inputId;
    private string _headerId = string.Empty;
    private string _footerId = string.Empty;
    private string _actionsId = string.Empty;
    private string _calloutId = string.Empty;
    private string _overlayId = string.Empty;
    private string _DateRangePickerId => field ??= $"DateRangePicker-{UniqueId}";
    private string _errorId = string.Empty;
    private string _errorLabelId = string.Empty;
    private bool _hasLiveRegion;
    private ElementReference _startTimeHourInputRef = default!;



    private int _startTimeHour;
    private int _startTimeHourView
    {
        get
        {
            if (TimeFormat == BitTimeFormat.TwelveHours)
            {
                if (_startTimeHour > 12)
                {
                    return _startTimeHour - 12;
                }

                if (_startTimeHour == 0)
                {
                    return 12;
                }
            }

            return _startTimeHour;
        }
        set
        {
            if (value > 23)
            {
                value = 23;
            }
            else if (value < 0)
            {
                value = 0;
            }

            if (TimeFormat == BitTimeFormat.TwelveHours && value <= 12)
            {
                // The input carries the 12-hour face value, so it has to be mapped back into the
                // 24-hour hour without flipping the currently selected AM/PM period.
                value %= 12;

                if (IsAm(_startTimeHour) is false)
                {
                    value += 12;
                }
            }

            if (CanChangeTime(startTimeHour: value) is false) return;

            _startTimeHour = value;

            UpdateTime();
        }
    }

    private int _startTimeMinute;
    private int _startTimeMinuteView
    {
        get => _startTimeMinute;
        set
        {
            if (value > 59)
            {
                value = 59;
            }
            else if (value < 0)
            {
                value = 0;
            }

            if (CanChangeTime(startTimeMinute: value) is false) return;

            _startTimeMinute = value;

            UpdateTime();
        }
    }

    private int _endTimeHour;
    private int _endTimeHourView
    {
        get
        {
            if (TimeFormat == BitTimeFormat.TwelveHours)
            {
                if (_endTimeHour > 12)
                {
                    return _endTimeHour - 12;
                }

                if (_endTimeHour == 0)
                {
                    return 12;
                }
            }

            return _endTimeHour;
        }
        set
        {
            if (value > 23)
            {
                value = 23;
            }
            else if (value < 0)
            {
                value = 0;
            }

            if (TimeFormat == BitTimeFormat.TwelveHours && value <= 12)
            {
                // The input carries the 12-hour face value, so it has to be mapped back into the
                // 24-hour hour without flipping the currently selected AM/PM period.
                value %= 12;

                if (IsAm(_endTimeHour) is false)
                {
                    value += 12;
                }
            }

            if (CanChangeTime(endTimeHour: value) is false) return;

            _endTimeHour = value;

            UpdateTime(endTimeChanged: true);
        }
    }

    private int _endTimeMinute;
    private int _endTimeMinuteView
    {
        get => _endTimeMinute;
        set
        {

            if (value > 59)
            {
                value = 59;
            }
            else if (value < 0)
            {
                value = 0;
            }

            if (CanChangeTime(endTimeMinute: value) is false) return;

            _endTimeMinute = value;

            UpdateTime(endTimeChanged: true);
        }
    }



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the DateRangePicker component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple DateRangePicker
    /// components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitDateRangePickerParams.ParamName)]
    public BitDateRangePickerParams? CascadingParameters { get; set; }



    /// <summary>
    /// Whether or not the DateRangePicker allows string date inputs. A typed range is validated against
    /// every restriction the calendar enforces (MinDate, MaxDate, MinRange, MaxRange, the disabled days
    /// and ExcludeDisabledDates), so an out-of-bounds range is rejected as an invalid value.
    /// </summary>
    [Parameter] public bool AllowTextInput { get; set; }

    /// <summary>
    /// The text of the button that commits the picked range, rendered while <see cref="AutoApply"/> is off.
    /// </summary>
    [Parameter] public string ApplyButtonText { get; set; } = "Apply";

    /// <summary>
    /// Whether every pick is applied to the value as it is made. Turning it off makes the callout a
    /// transaction: it renders a Cancel and an Apply button, and the range the callout was opened on is
    /// put back unless Apply commits the new one. The picks still reach the value while the callout is
    /// open - that is what the calendar, the presets and the time picker all read - so an application
    /// watching the value sees the range being built and then either kept or rolled back.
    /// </summary>
    /// <remarks>
    /// It has no effect on a <see cref="Standalone"/> picker, which has no callout to commit or discard,
    /// and it overrides <see cref="AutoClose"/>, since the callout has to stay open for its Apply button.
    /// </remarks>
    [Parameter] public bool AutoApply { get; set; } = true;

    /// <summary>
    /// Whether the DateRangePicker closes automatically after selecting the second value.
    /// </summary>
    /// <remarks>
    /// Ignored while <see cref="AutoApply"/> is off: the callout then waits for its Apply button.
    /// </remarks>
    [Parameter] public bool AutoClose { get; set; } = true;

    /// <summary>
    /// Whether the input of the picker gets the focus as soon as it renders for the first time.
    /// </summary>
    /// <remarks>
    /// A standalone picker carries its value in a hidden input nobody is meant to land on, so it has nothing
    /// to place the focus on and the parameter does nothing there.
    /// </remarks>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Aria label of the DateRangePicker's callout for screen readers.
    /// </summary>
    [Parameter] public string CalloutAriaLabel { get; set; } = "Calendar";

    /// <summary>
    /// Custom template to render at the bottom of the DateRangePicker's callout, below everything it holds
    /// (e.g. preset buttons that set the value from the code).
    /// </summary>
    [Parameter] public RenderFragment? CalloutFooterTemplate { get; set; }

    /// <summary>
    /// Custom template to render at the top of the DateRangePicker's callout, above everything it holds.
    /// </summary>
    [Parameter] public RenderFragment? CalloutHeaderTemplate { get; set; }

    /// <summary>
    /// Capture and render additional html attributes for the DateRangePicker's callout.
    /// </summary>
    [Parameter] public Dictionary<string, object> CalloutHtmlAttributes { get; set; } = [];

    /// <summary>
    /// The text of the button that discards the picked range, rendered while <see cref="AutoApply"/> is off.
    /// </summary>
    [Parameter] public string CancelButtonText { get; set; } = "Cancel";

    /// <summary>
    /// Custom CSS classes for different parts of the BitDateRangePicker component.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitDateRangePickerClassStyles? Classes { get; set; }

    /// <summary>
    /// The icon to display inside the clear button.
    /// Takes precedence over <see cref="ClearButtonIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? ClearButtonIcon { get; set; }

    /// <summary>
    /// The name of the clear button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? ClearButtonIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the clear button.
    /// </summary>
    [Parameter] public string ClearButtonTitle { get; set; } = "Clear the selected date range";

    /// <summary>
    /// The icon to display inside the close button.
    /// Takes precedence over <see cref="CloseButtonIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? CloseButtonIcon { get; set; }

    /// <summary>
    /// The name of the close button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? CloseButtonIconName { get; set; }

    /// <summary>
    /// The title of the close button (tooltip).
    /// </summary>
    [Parameter] public string CloseButtonTitle { get; set; } = "Close date range picker";

    /// <summary>
    /// The general color of the DateRangePicker that applies to the today day button, the selected range,
    /// the highlighted current month and the selected AM/PM buttons.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-DateRangePicker-*</c> accent, text, hover, active, range and focus
    /// color variables; left unset, the DateRangePicker is primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The delay in milliseconds before the hour/minute starts changing continuously while an
    /// increase/decrease button of the time picker is held down.
    /// </summary>
    [Parameter] public int ContinuousSpinDelay { get; set; } = 400;

    /// <summary>
    /// The interval in milliseconds between two consecutive changes while an increase/decrease
    /// button of the time picker is held down.
    /// </summary>
    [Parameter] public int ContinuousSpinInterval { get; set; } = 75;

    /// <summary>
    /// CultureInfo for the DateRangePicker.
    /// </summary>
    [Parameter, ResetClassBuilder]
    [CallOnSet(nameof(OnSetParameters))]
    public CultureInfo? Culture { get; set; }

    /// <summary>
    /// The format of the date in the DateRangePicker.
    /// </summary>
    [Parameter] public string? DateFormat { get; set; }

    /// <summary>
    /// Custom template to render the day cells of the DateRangePicker.
    /// </summary>
    [Parameter] public RenderFragment<DateTimeOffset>? DayCellTemplate { get; set; }

    /// <summary>
    /// The custom validation error message for a typed range that the DateRangePicker does not allow to be
    /// selected, through <see cref="DisabledDates"/>, <see cref="DisabledDaysOfWeek"/> or
    /// <see cref="IsDateDisabled"/>.
    /// </summary>
    [Parameter] public string? DisabledDateErrorMessage { get; set; }

    /// <summary>
    /// The list of dates that are disabled (not selectable) in the DateRangePicker, in addition to MinDate and MaxDate.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public IEnumerable<DateTimeOffset>? DisabledDates { get; set; }

    /// <summary>
    /// The days of the week that are disabled (not selectable) in the DateRangePicker (e.g. weekends).
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public IEnumerable<DayOfWeek>? DisabledDaysOfWeek { get; set; }

    /// <summary>
    /// Disables every day after today, exactly as a <see cref="MaxDate"/> of today would.
    /// When both are set, the earlier of the two bounds wins.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool DisableFuture { get; set; }

    /// <summary>
    /// Disables every day before today, exactly as a <see cref="MinDate"/> of today would.
    /// When both are set, the later of the two bounds wins.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool DisablePast { get; set; }

    /// <summary>
    /// Determines the allowed drop directions of the callout.
    /// </summary>
    [Parameter] public BitDropDirection DropDirection { get; set; } = BitDropDirection.TopAndBottom;

    /// <summary>
    /// The icon to display inside the end time-picker's decrease-hour button.
    /// Takes precedence over <see cref="EndTimeDecreaseHourIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? EndTimeDecreaseHourIcon { get; set; }

    /// <summary>
    /// The name of the end time-picker's decrease-hour button icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? EndTimeDecreaseHourIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the end time-picker's decrease-hour button.
    /// </summary>
    [Parameter] public string EndTimeDecreaseHourTitle { get; set; } = "Decrease end hour";

    /// <summary>
    /// The icon to display inside the end time-picker's decrease-minute button.
    /// Takes precedence over <see cref="EndTimeDecreaseMinuteIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? EndTimeDecreaseMinuteIcon { get; set; }

    /// <summary>
    /// The name of the end time-picker's decrease-minute button icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? EndTimeDecreaseMinuteIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the end time-picker's decrease-minute button.
    /// </summary>
    [Parameter] public string EndTimeDecreaseMinuteTitle { get; set; } = "Decrease end minute";

    /// <summary>
    /// The aria-label of the end time-picker's hour input.
    /// </summary>
    [Parameter] public string EndTimeHourInputAriaLabel { get; set; } = "End hour";

    /// <summary>
    /// The icon to display inside the end time-picker's increase-hour button.
    /// Takes precedence over <see cref="EndTimeIncreaseHourIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? EndTimeIncreaseHourIcon { get; set; }

    /// <summary>
    /// The name of the end time-picker's increase-hour button icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? EndTimeIncreaseHourIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the end time-picker's increase-hour button.
    /// </summary>
    [Parameter] public string EndTimeIncreaseHourTitle { get; set; } = "Increase end hour";

    /// <summary>
    /// The icon to display inside the end time-picker's increase-minute button.
    /// Takes precedence over <see cref="EndTimeIncreaseMinuteIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? EndTimeIncreaseMinuteIcon { get; set; }

    /// <summary>
    /// The name of the end time-picker's increase-minute button icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? EndTimeIncreaseMinuteIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the end time-picker's increase-minute button.
    /// </summary>
    [Parameter] public string EndTimeIncreaseMinuteTitle { get; set; } = "Increase end minute";

    /// <summary>
    /// The aria-label of the end time-picker's minute input.
    /// </summary>
    [Parameter] public string EndTimeMinuteInputAriaLabel { get; set; } = "End minute";

    /// <summary>
    /// The message shown below the DateRangePicker when its range was rejected by the app itself (a server
    /// response, a rule spanning two fields). Setting it marks the DateRangePicker invalid on its own - the same
    /// look and the same aria-invalid attribute <see cref="Invalid"/> gives it - and the message is referenced
    /// by the input through aria-describedby and announced by a live region the moment it shows up.
    /// </summary>
    /// <remarks>
    /// A DateRangePicker inside an <c>EditForm</c> already gets its messages from the cascading EditContext,
    /// which <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it
    /// is set - or the <c>ValidationMessage</c> component shows wherever the page puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the DateRangePicker the moment
    /// the rejection shows up - in place of the default "Invalid input" for a template, and only when it is set
    /// for the forced state, whose reason is usually explained (and announced) elsewhere - and the input
    /// references it through its aria-describedby attribute, so the same reason is read out on every later
    /// focus too. A plain <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a
    /// template switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the error message, which replaces the plain <see cref="ErrorMessage"/> text and
    /// marks the DateRangePicker invalid in the same way. It replaces the message for a screen reader as well: a
    /// template is free to render anything at all, so the live region announces
    /// <see cref="ErrorMessageAriaLabel"/> for it, or a bare "Invalid input" when that is not set.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Whether the disabled days are excluded from the selected range. By default a range simply spans over
    /// the disabled days between its two ends. When enabled, once the start date is picked every day whose
    /// range would contain a disabled day becomes unselectable, so the produced range never covers one.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool ExcludeDisabledDates { get; set; }

    /// <summary>
    /// Overrides the first day of the week in the day picker. If not set, the first day of the week of the Culture is used.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public DayOfWeek? FirstDayOfWeek { get; set; }

    /// <summary>
    /// Whether the day picker should always render six weeks, filling the extra rows with the days of the adjacent months,
    /// to keep the calendar height fixed while navigating between months. It is always on when <see cref="MonthCount"/>
    /// renders more than one month, so the months keep an even height next to each other.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool FixedWeeks { get; set; }

    /// <summary>
    /// Custom function to provide additional CSS classes for each day button of the DateRangePicker.
    /// </summary>
    [Parameter] public Func<DateTimeOffset, string?>? GetDayClass { get; set; }

    /// <summary>
    /// The title of the Go to next month button (tooltip).
    /// </summary>
    [Parameter] public string GoToNextMonthTitle { get; set; } = "Go to next month";

    /// <summary>
    /// The title of the Go to next year range button (tooltip).
    /// </summary>
    [Parameter] public string GoToNextYearRangeTitle { get; set; } = "Next year range {0} - {1}";

    /// <summary>
    /// The title of the Go to next year button (tooltip).
    /// </summary>
    [Parameter] public string GoToNextYearTitle { get; set; } = "Go to next year {0}";

    /// <summary>
    /// The title of the Go to previous month button (tooltip).
    /// </summary>
    [Parameter] public string GoToPrevMonthTitle { get; set; } = "Go to previous month";

    /// <summary>
    /// The title of the Go to previous year range button (tooltip).
    /// </summary>
    [Parameter] public string GoToPrevYearRangeTitle { get; set; } = "Previous year range {0} - {1}";

    /// <summary>
    /// The title of the Go to previous year button (tooltip).
    /// </summary>
    [Parameter] public string GoToPrevYearTitle { get; set; } = "Go to previous year {0}";

    /// <summary>
    /// The icon to display inside the GoToToday button.
    /// Takes precedence over <see cref="GoToTodayIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? GoToTodayIcon { get; set; }

    /// <summary>
    /// The name of the GoToToday button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? GoToTodayIconName { get; set; }

    /// <summary>
    /// The title of the GoToToday button (tooltip).
    /// </summary>
    [Parameter] public string GoToTodayTitle { get; set; } = "Go to today";

    /// <summary>
    /// Determines if the DateRangePicker has a border.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool HasBorder { get; set; } = true;

    /// <summary>
    /// The icon to display inside the HideTimePicker button.
    /// Takes precedence over <see cref="HideTimePickerIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? HideTimePickerIcon { get; set; }

    /// <summary>
    /// The name of the HideTimePicker button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? HideTimePickerIconName { get; set; }

    /// <summary>
    /// The title of the HideTimePicker button (tooltip).
    /// </summary>
    [Parameter] public string HideTimePickerTitle { get; set; } = "Hide time picker";

    /// <summary>
    /// Whether the month picker should highlight the current month.
    /// </summary>
    [Parameter] public bool HighlightCurrentMonth { get; set; }

    /// <summary>
    /// The list of dates that are highlighted (marked) in the day picker of the DateRangePicker.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public IEnumerable<DateTimeOffset>? HighlightedDates { get; set; }

    /// <summary>
    /// Whether the month picker should highlight the selected month.
    /// </summary>
    [Parameter] public bool HighlightSelectedMonth { get; set; }

    /// <summary>
    /// Whether the day picker should highlight today's day. It only affects the visual style of the
    /// day cell; the accessibility attributes still report the day as the current date.
    /// </summary>
    [Parameter] public bool HighlightToday { get; set; } = true;

    /// <summary>
    /// The step, in hours, the spin buttons of the time picker move the hour by.
    /// </summary>
    /// <remarks>
    /// A step greater than 1 lays a grid over the day that every hour the buttons produce sits on, starting at
    /// midnight, so a picker that only accepts times on a three-hour grid can say so. A time entered as text is
    /// not held to it. Values below 1 are treated as 1.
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
    /// Bootstrap: Icon="BitIconInfo.Bi("calendar3")"
    /// FontAwesome: Icon="BitIconInfo.Fa("solid calendar")"
    /// Custom CSS: Icon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.CalendarMirrored</c>).
    /// <br />
    /// Browse available names in <c>BitIconName</c> of the <c>Bit.BlazorUI.Icons</c> nuget package or the gallery:
    /// <see href="https://blazorui.bitplatform.dev/iconography"/>.
    /// <br />
    /// For external icon libraries, use <see cref="Icon"/> instead.
    /// </remarks>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// Determines the side of the input the DateRangePicker's icon is rendered on (default is the end side).
    /// </summary>
    /// <remarks>
    /// Only <see cref="BitPlacement.Start"/> and <see cref="BitPlacement.End"/> mean anything here; every
    /// other placement leaves the icon on the end side. The side follows the reading direction: Start is the
    /// left of an LTR input and the right of an RTL one.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement IconPlacement { get; set; } = BitPlacement.End;

    /// <summary>
    /// Custom template for the DateRangePicker's icon.
    /// </summary>
    [Parameter] public RenderFragment? IconTemplate { get; set; }

    /// <summary>
    /// Marks the DateRangePicker as invalid without an <c>EditContext</c> having said so, giving it the same
    /// look and the same aria-invalid attribute an invalid bound value does. Setting <see cref="ErrorMessage"/>
    /// implies it. It says nothing more to a screen reader unless
    /// <see cref="ErrorMessageAriaLabel"/> gives it a reason to announce.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// The custom validation error message for the invalid value.
    /// </summary>
    [Parameter] public string? InvalidErrorMessage { get; set; }

    /// <summary>
    /// Custom function to determine if a specific date is disabled (not selectable) in the DateRangePicker.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public Func<DateTimeOffset, bool>? IsDateDisabled { get; set; }

    /// <summary>
    /// Whether or not the DateRangePicker's callout is open.
    /// </summary>
    [Parameter, TwoWayBound, ResetClassBuilder]
    [CallOnSet(nameof(OnSetIsOpen))]
    public bool IsOpen { get; set; }

    /// <summary>
    /// The text of the DateRangePicker's label.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// Custom template for the DateRangePicker's label.
    /// </summary>
    [Parameter] public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// The maximum date allowed for the DateRangePicker.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public DateTimeOffset? MaxDate { get; set; }

    /// <summary>
    /// The longest span the selected range is allowed to cover, in days and times alike.
    /// </summary>
    /// <remarks>
    /// The day grid is bounded by it in whole days, equally far either side of the picked start date, and
    /// the time picker refuses a time that would push the span past it - so a MaxRange shorter than a day
    /// leaves the day the range started on as the only one it can end on, with the hours inside that day
    /// the time picker's to enforce.
    /// </remarks>
    [Parameter] public TimeSpan? MaxRange { get; set; }

    /// <summary>
    /// The minimum date allowed for the DateRangePicker.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public DateTimeOffset? MinDate { get; set; }

    /// <summary>
    /// The minimum number of days that the selected range must span in the DateRangePicker.
    /// Only the days part of the provided TimeSpan is considered.
    /// </summary>
    [Parameter] public TimeSpan? MinRange { get; set; }

    /// <summary>
    /// The step, in minutes, the spin buttons of the time picker move the minute by.
    /// </summary>
    /// <remarks>
    /// A step greater than 1 lays a grid over the hour that every minute the buttons produce sits on, starting
    /// at the top of the hour, which is what turns it into a five-minute or quarter-hour picker. A time entered
    /// as text is not held to it. Values below 1 are treated as 1.
    /// </remarks>
    [Parameter] public int MinuteStep { get; set; } = 1;

    /// <summary>
    /// Custom template to render the month cells of the DateRangePicker.
    /// </summary>
    [Parameter] public RenderFragment<DateTimeOffset>? MonthCellTemplate { get; set; }

    /// <summary>
    /// The number of consecutive months rendered side by side in the day picker (1 to 3), which makes
    /// picking a range that spans two months a single move. It falls back to a single month whenever
    /// the viewport is not wide enough to fit them all.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public int MonthCount { get; set; } = 1;

    /// <summary>
    /// The title of the month picker's toggle (tooltip).
    /// </summary>
    [Parameter] public string MonthPickerToggleTitle { get; set; } = "{0}, change month";

    /// <summary>
    /// The icon to display inside the next-month navigation button.
    /// Takes precedence over <see cref="NextMonthNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? NextMonthNavIcon { get; set; }

    /// <summary>
    /// The name of the next-month navigation button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? NextMonthNavIconName { get; set; }

    /// <summary>
    /// The icon to display inside the next-year navigation button.
    /// Takes precedence over <see cref="NextYearNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? NextYearNavIcon { get; set; }

    /// <summary>
    /// The name of the next-year navigation button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? NextYearNavIconName { get; set; }

    /// <summary>
    /// The icon to display inside the next-year-range navigation button.
    /// Takes precedence over <see cref="NextYearRangeNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? NextYearRangeNavIcon { get; set; }

    /// <summary>
    /// The name of the next-year-range navigation button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? NextYearRangeNavIconName { get; set; }

    /// <summary>
    /// The text rendered in place of a date that has not been picked yet, which is also the token
    /// accepted back for an open-ended range when <see cref="AllowTextInput"/> is enabled.
    /// </summary>
    [Parameter] public string NoDateText { get; set; } = "---";

    /// <summary>
    /// The callback for when the picked range is committed by the Apply button of a picker that does not
    /// <see cref="AutoApply"/>.
    /// </summary>
    [Parameter] public EventCallback<BitDateRangePickerValue?> OnApply { get; set; }

    /// <summary>
    /// The callback for when the picked range is discarded by the Cancel button of a picker that does not
    /// <see cref="AutoApply"/>. A callout dismissed any other way rolls the range back just the same, but
    /// reports itself through <see cref="OnClose"/> alone.
    /// </summary>
    [Parameter] public EventCallback OnCancel { get; set; }

    /// <summary>
    /// Callback for when the value is cleared using the clear button.
    /// </summary>
    [Parameter] public EventCallback OnClear { get; set; }

    /// <summary>
    /// The callback for clicking on the DateRangePicker's input.
    /// </summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>
    /// The callback for when the callout of the DateRangePicker is closed.
    /// </summary>
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>
    /// The callback for focusing the DateRangePicker's input.
    /// </summary>
    [Parameter] public EventCallback OnFocus { get; set; }

    /// <summary>
    /// The callback for when the focus moves into the DateRangePicker's input.
    /// </summary>
    [Parameter] public EventCallback OnFocusIn { get; set; }

    /// <summary>
    /// The callback for when the focus moves out of the DateRangePicker's input.
    /// </summary>
    [Parameter] public EventCallback OnFocusOut { get; set; }

    /// <summary>
    /// Callback for when the displayed month of the day picker changes.
    /// The argument is the first day of the newly displayed month.
    /// </summary>
    [Parameter] public EventCallback<DateTimeOffset> OnMonthChange { get; set; }

    /// <summary>
    /// The callback for when the callout of the DateRangePicker is opened.
    /// </summary>
    [Parameter] public EventCallback OnOpen { get; set; }

    /// <summary>
    /// The callback for when a preset is selected. The argument is the selected preset.
    /// </summary>
    [Parameter] public EventCallback<BitDateRangePickerPreset> OnPresetSelect { get; set; }

    /// <summary>
    /// The callback for when the user picks a day in the calendar, reporting the range as it stands after
    /// the pick - a range with only its start date set while the second day is still to be chosen.
    /// </summary>
    [Parameter] public EventCallback<BitDateRangePickerValue?> OnSelectDate { get; set; }

    /// <summary>
    /// The custom validation error message for a range entered as text that breaks the bounds, the
    /// disabled days, or <see cref="MinRange"/> and <see cref="MaxRange"/>.
    /// </summary>
    [Parameter] public string? OutOfRangeErrorMessage { get; set; }

    /// <summary>
    /// Whether the previous and next navigation buttons move the calendar by all of its rendered months
    /// instead of one, so consecutive pages of a multi-month calendar never overlap.
    /// It has no effect when <see cref="MonthCount"/> renders a single month.
    /// </summary>
    [Parameter] public bool PagedNavigation { get; set; }

    /// <summary>
    /// The placeholder text of the DateRangePicker's input.
    /// </summary>
    [Parameter] public string Placeholder { get; set; } = string.Empty;

    /// <summary>
    /// The list of shortcuts, rendered next to the calendar, that fill the DateRangePicker
    /// with a predefined range (e.g. "Last 7 days").
    /// </summary>
    [Parameter] public IEnumerable<BitDateRangePickerPreset>? Presets { get; set; }

    /// <summary>
    /// The aria label of the presets' container for screen readers.
    /// </summary>
    [Parameter] public string PresetsAriaLabel { get; set; } = "Predefined date ranges";

    /// <summary>
    /// The icon to display inside the previous-month navigation button.
    /// Takes precedence over <see cref="PrevMonthNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PrevMonthNavIcon { get; set; }

    /// <summary>
    /// The name of the previous-month navigation button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? PrevMonthNavIconName { get; set; }

    /// <summary>
    /// The icon to display inside the previous-year navigation button.
    /// Takes precedence over <see cref="PrevYearNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PrevYearNavIcon { get; set; }

    /// <summary>
    /// The name of the previous-year navigation button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? PrevYearNavIconName { get; set; }

    /// <summary>
    /// The icon to display inside the previous-year-range navigation button.
    /// Takes precedence over <see cref="PrevYearRangeNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PrevYearRangeNavIcon { get; set; }

    /// <summary>
    /// The name of the previous-year-range navigation button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? PrevYearRangeNavIconName { get; set; }

    /// <summary>
    /// Enables the responsive mode in small screens.
    /// </summary>
    [Parameter] public bool Responsive { get; set; }

    /// <summary>
    /// The aria-atomic live text announcing the currently selected date range, formatted with the value of the input.
    /// </summary>
    [Parameter] public string SelectedDateAriaAtomic { get; set; } = "Selected date range {0}";

    /// <summary>
    /// Whether the clear button should be shown or not when the DateRangePicker has a value.
    /// </summary>
    [Parameter] public bool ShowClearButton { get; set; }

    /// <summary>
    /// Whether the DateRangePicker's close button should be shown or not.
    /// </summary>
    [Parameter] public bool ShowCloseButton { get; set; }

    /// <summary>
    /// Whether the GoToToday button should be shown or not.
    /// </summary>
    [Parameter] public bool ShowGoToToday { get; set; } = true;

    /// <summary>
    /// Whether the month picker is shown or hidden.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool ShowMonthPicker { get; set; } = true;

    /// <summary>
    /// Show month picker on top of date range picker when visible.
    /// </summary>
    /// <remarks>
    /// The picker does this on its own where the month picker does not fit beside the days: in a callout on a narrow
    /// viewport, and in a <see cref="Standalone"/> picker whose container is too narrow.
    /// </remarks>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool ShowMonthPickerAsOverlay { get; set; }

    /// <summary>
    /// Whether the days of the previous and next months, filling the first and last week rows, should be rendered.
    /// It has no effect when <see cref="MonthCount"/> renders more than one month, since those days would then
    /// show up in two grids at once.
    /// </summary>
    [Parameter] public bool ShowOutsideDays { get; set; } = true;

    /// <summary>
    /// Whether or not render the time-picker.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool ShowTimePicker { get; set; }

    /// <summary>
    /// Show the time picker as an overlay on top of the date range picker when visible.
    /// </summary>
    /// <remarks>
    /// The picker does this on its own where the time picker does not fit beside the days: in a callout on a narrow
    /// viewport, and in a <see cref="Standalone"/> picker whose container is too narrow.
    /// </remarks>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool ShowTimePickerAsOverlay { get; set; }

    /// <summary>
    /// The icon to display inside the ShowTimePicker button.
    /// Takes precedence over <see cref="ShowTimePickerIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? ShowTimePickerIcon { get; set; }

    /// <summary>
    /// The name of the ShowTimePicker button's icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? ShowTimePickerIconName { get; set; }

    /// <summary>
    /// The title of the ShowTimePicker button (tooltip).
    /// </summary>
    [Parameter] public string ShowTimePickerTitle { get; set; } = "Show time picker";

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations, the
    /// one the DateRangePicker gives a typed text it refuses (<see cref="InvalidErrorMessage"/>,
    /// <see cref="OutOfRangeErrorMessage"/> or <see cref="DisabledDateErrorMessage"/>), or those of any other validator
    /// of the form - under the DateRangePicker, where <see cref="ErrorMessage"/> goes, so an <c>EditForm</c> needs no
    /// <c>ValidationMessage</c> component beside the field. The input (the calendar, with <see cref="Standalone"/>)
    /// references them through its aria-describedby attribute, so they are read out whenever it takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through the live region of the DateRangePicker: a
    /// submit validates every field of the form at once, and a message from each of them read out in a row would bury
    /// the form under its own errors - the field that takes the focus says what is wrong with it. A DateRangePicker
    /// that validates nothing (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// Whether the week number (weeks 1 to 53) should be shown before each week row.
    /// </summary>
    [Parameter] public bool ShowWeekNumbers { get; set; }

    /// <summary>
    /// Sets the preset size (Small, Medium, Large) of the field, the calendar cells and the label.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-DateRangePicker-*</c> size variables (input height and font size,
    /// label font size, day size and font size); left unset, the DateRangePicker is medium unless those variables
    /// say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Whether the DateRangePicker is rendered standalone or with the input component and callout.
    /// </summary>
    [Parameter, ResetClassBuilder]
    [CallOnSet(nameof(OnSetParameters))]
    public bool Standalone { get; set; }

    /// <summary>
    /// Specifies the date and time of the date and time picker when it is opened without any selected value.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public BitDateRangePickerValue? StartingValue { get; set; }

    /// <summary>
    /// The icon to display inside the start time-picker's decrease-hour button.
    /// Takes precedence over <see cref="StartTimeDecreaseHourIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? StartTimeDecreaseHourIcon { get; set; }

    /// <summary>
    /// The name of the start time-picker's decrease-hour button icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? StartTimeDecreaseHourIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the start time-picker's decrease-hour button.
    /// </summary>
    [Parameter] public string StartTimeDecreaseHourTitle { get; set; } = "Decrease start hour";

    /// <summary>
    /// The icon to display inside the start time-picker's decrease-minute button.
    /// Takes precedence over <see cref="StartTimeDecreaseMinuteIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? StartTimeDecreaseMinuteIcon { get; set; }

    /// <summary>
    /// The name of the start time-picker's decrease-minute button icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? StartTimeDecreaseMinuteIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the start time-picker's decrease-minute button.
    /// </summary>
    [Parameter] public string StartTimeDecreaseMinuteTitle { get; set; } = "Decrease start minute";

    /// <summary>
    /// The aria-label of the start time-picker's hour input.
    /// </summary>
    [Parameter] public string StartTimeHourInputAriaLabel { get; set; } = "Start hour";

    /// <summary>
    /// The icon to display inside the start time-picker's increase-hour button.
    /// Takes precedence over <see cref="StartTimeIncreaseHourIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? StartTimeIncreaseHourIcon { get; set; }

    /// <summary>
    /// The name of the start time-picker's increase-hour button icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? StartTimeIncreaseHourIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the start time-picker's increase-hour button.
    /// </summary>
    [Parameter] public string StartTimeIncreaseHourTitle { get; set; } = "Increase start hour";

    /// <summary>
    /// The icon to display inside the start time-picker's increase-minute button.
    /// Takes precedence over <see cref="StartTimeIncreaseMinuteIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? StartTimeIncreaseMinuteIcon { get; set; }

    /// <summary>
    /// The name of the start time-picker's increase-minute button icon from the built-in Fluent UI icon set.
    /// </summary>
    [Parameter] public string? StartTimeIncreaseMinuteIconName { get; set; }

    /// <summary>
    /// The title and the aria-label of the start time-picker's increase-minute button.
    /// </summary>
    [Parameter] public string StartTimeIncreaseMinuteTitle { get; set; } = "Increase start minute";

    /// <summary>
    /// The aria-label of the start time-picker's minute input.
    /// </summary>
    [Parameter] public string StartTimeMinuteInputAriaLabel { get; set; } = "Start minute";

    /// <summary>
    /// Custom CSS styles for different parts of the BitDateRangePicker component.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitDateRangePickerClassStyles? Styles { get; set; }

    /// <summary>
    /// Time format of the time-pickers, 24H or 12H.
    /// </summary>
    [Parameter] public BitTimeFormat TimeFormat { get; set; }

    /// <summary>
    /// TimeZone for the DateRangePicker.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public TimeZoneInfo? TimeZone { get; set; }

    /// <summary>
    /// Overrides the date considered as today by the DateRangePicker, which is <c>DateTimeOffset.Now</c> by default.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public DateTimeOffset? Today { get; set; }

    /// <summary>
    /// Whether or not the Text field of the DateRangePicker is underlined.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Underlined { get; set; }

    /// <summary>
    /// The string format used to show the DateRangePicker's value in its input.
    /// </summary>
    [Parameter] public string ValueFormat { get; set; } = "Start: {0} - End: {1}";

    /// <summary>
    /// The rule used to calculate the week numbers. If not set, <c>CalendarWeekRule.FirstFullWeek</c> is used.
    /// </summary>
    [Parameter] public CalendarWeekRule? WeekNumberRule { get; set; }

    /// <summary>
    /// The accessible name of the header cell above the week numbers column, which shows a number sign (#).
    /// </summary>
    [Parameter] public string WeekNumbersHeaderTitle { get; set; } = "Week";

    /// <summary>
    /// The title of the week number (tooltip).
    /// </summary>
    [Parameter] public string WeekNumberTitle { get; set; } = "Week number {0}";

    /// <summary>
    /// Custom template to render the year cells of the DateRangePicker.
    /// </summary>
    [Parameter] public RenderFragment<int>? YearCellTemplate { get; set; }

    /// <summary>
    /// The title of the year picker's toggle (tooltip).
    /// </summary>
    [Parameter] public string YearPickerToggleTitle { get; set; } = "{0}, change year";

    /// <summary>
    /// The title of the year range picker's toggle (tooltip).
    /// </summary>
    [Parameter] public string YearRangePickerToggleTitle { get; set; } = "{0} - {1}, change month";



    [JSInvokable("OnWidthChange")]
    public Task _OnWidthChange(bool isTooNarrow, bool isFocusInSidePane)
    {
        // A resize reported before the teardown reaches the script is of a picker that is going away.
        if (IsDisposing) return Task.CompletedTask;

        SetIsTooNarrow(isTooNarrow, isFocusInSidePane);

        return Task.CompletedTask;
    }

    [JSInvokable("CloseCallout")]
    public async Task _CloseCalloutBeforeAnotherCalloutIsOpened()
    {
        // An outer callout cleared as it goes away along with the picker dismisses this one too, which is no close
        // to report or to revert the range for: the picker is going with it.
        if (IsDisposing) return;
        if (Standalone) return;
        if (Disabled) return;

        if (await AssignIsOpenInternal(false) is false) return;

        RevertToValueSnapshot();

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
        // A swipe that ends while the picker is being disposed still asks for a close, of a callout going away with it.
        if (IsDisposing) return;

        await CloseCallout();
        await InvokeAsync(StateHasChanged);
    }



    // The callout is a transaction while AutoApply is off. The picks still reach the value as they are
    // made - the calendar, the presets and the time picker are all driven by it, and a draft of their own
    // would be a second source of truth - so what the transaction holds is the range the callout was
    // opened on, to put back if nothing commits the new one.
    private void CaptureValueSnapshot()
    {
        if (AutoApply || Standalone) return;

        _valueSnapshot = CurrentValue is null
                         ? null
                         : new BitDateRangePickerValue { StartDate = CurrentValue.StartDate, EndDate = CurrentValue.EndDate };
        _valueSnapshotTaken = true;
    }

    private void ReleaseValueSnapshot()
    {
        _valueSnapshot = null;
        _valueSnapshotTaken = false;
    }

    private void RevertToValueSnapshot()
    {
        if (_valueSnapshotTaken is false) return;

        var snapshot = _valueSnapshot;

        ReleaseValueSnapshot();

        if (IsSameRange(snapshot, CurrentValue)) return;

        CurrentValue = snapshot;
    }

    private static bool IsSameRange(BitDateRangePickerValue? left, BitDateRangePickerValue? right)
    {
        if (left is null || right is null) return left is null && right is null;

        return left.StartDate == right.StartDate && left.EndDate == right.EndDate;
    }

    // The Apply and Cancel buttons are the callout's own, so a standalone picker - which has no callout to
    // commit or discard - never renders them however AutoApply is set.
    private bool ShowActionButtons() => AutoApply is false && Standalone is false;

    // A range with one end picked and the other still to come is the transient state of the day grid, not
    // something to commit; a cleared value is.
    private bool IsApplyDisabled()
    {
        if (Disabled || ReadOnly) return true;

        return CurrentValue is not null && CurrentValue.StartDate.HasValue != CurrentValue.EndDate.HasValue;
    }

    private async Task HandleOnApplyButtonClick()
    {
        if (IsApplyDisabled()) return;

        // Released before the close, so the close leaves the committed range alone.
        ReleaseValueSnapshot();

        await OnApply.InvokeAsync(CurrentValue);

        await CloseCalloutAndRestoreFocus();

        // A refused close (a one-way bound IsOpen) leaves the callout open without a transaction around it,
        // so it is opened again on what was just committed - what the next close has to put back.
        if (IsOpen)
        {
            CaptureValueSnapshot();
        }
    }

    private async Task HandleOnCancelButtonClick()
    {
        if (Disabled) return;

        await OnCancel.InvokeAsync();

        // Discarding the picks is what Cancel does, so it happens whether or not the close goes through -
        // the close reverts nothing afterwards, since the snapshot is released with it.
        RevertToValueSnapshot();

        await CloseCalloutAndRestoreFocus();

        if (IsOpen)
        {
            CaptureValueSnapshot();
        }
    }

    /// <summary>
    /// Opens the callout of the DateRangePicker, exactly like clicking on its input.
    /// </summary>
    public Task OpenCallout()
    {
        return Open(clicked: false);
    }

    /// <summary>
    /// Closes the callout of the DateRangePicker.
    /// </summary>
    public async Task CloseCallout()
    {
        if (Standalone) return;
        if (Disabled) return;

        _hoveredDate = null;

        if (await AssignIsOpenInternal(false) is false) return;

        RevertToValueSnapshot();

        await ToggleCallout();

        await OnClose.InvokeAsync();

        StateHasChanged();
    }



    protected override string RootElementClass => "bit-dtrp";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default from
        // a choice: the public --bit-DateRangePicker-* variables restyle the default and never an explicit value.
        parts.Add(GetColorClass());

        parts.Add(GetSizeClass());

        parts.Add(BitCssClasses.CultureRtl(Dir, _culture));

        parts.Add(IconPlacement is BitPlacement.Start, "bit-dtrp-lic");

        parts.Add(Underlined, "bit-dtrp-und");

        parts.Add(HasBorder is false, "bit-dtrp-nbd");

        parts.Add(Standalone, "bit-dtrp-sta");

        if (_hasFocus)
        {
            parts.Add($"bit-dtrp-foc {Classes?.Focused}");
        }

        // The callout takes the keyboard focus with it, so the input alone cannot mark the picker as
        // active while its calendar is on screen. Standalone has no input to mark in the first place.
        parts.Add(IsOpen && Standalone is false, "bit-dtrp-opn");

        parts.Add(Disabled is false && Required, "bit-dtrp-req");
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

    protected override void OnInitialized()
    {
        // The cascade is read here as well as in OnParametersSet because the whole calendar view is built
        // while initializing, which is before OnParametersSet has run for the first time - a cascaded
        // Culture or MonthCount applied only there would arrive after the view it shapes was settled.
        CascadingParameters?.UpdateParameters(this);

        _labelId = $"{_DateRangePickerId}-label";
        _headerId = $"{_DateRangePickerId}-header";
        _footerId = $"{_DateRangePickerId}-footer";
        _actionsId = $"{_DateRangePickerId}-actions";
        _calloutId = $"{_DateRangePickerId}-callout";
        _overlayId = $"{_DateRangePickerId}-overlay";
        _inputId = $"{_DateRangePickerId}-input";
        _errorId = $"{_DateRangePickerId}-error";
        _errorLabelId = $"{_DateRangePickerId}-error-label";

        SetDefaultValue();

        OnValueChanged += HandleOnValueChanged;

        OnSetParameters();

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The live region of the error is only rendered for a picker that is wired to say something through it - one
        // whose ErrorMessage, ErrorMessageTemplate or ErrorMessageAriaLabel is written at all, even as a null for now -
        // so a form full of plain pickers does not carry an empty one per picker. A label a BitParams hands down is not
        // written by the markup, yet it is said out of the region the moment Invalid turns on, so holding one wires the
        // picker too. Once there it stays, since it has to be on the page before the text meant to be announced out of it.
        _hasLiveRegion |= HasNotBeenSet(nameof(ErrorMessage)) is false
                          || HasNotBeenSet(nameof(ErrorMessageTemplate)) is false
                          || HasNotBeenSet(nameof(ErrorMessageAriaLabel)) is false
                          || ErrorMessageAriaLabel.HasValue()
                          || ErrorLiveText is not null;

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        _calloutContent.AfterRender();

        if (firstRender)
        {
            _dotnetObj = DotNetObjectReference.Create(this);

            try
            {
                // Prevents the default behavior (scrolling the page) of the keys handled by the keydown
                // handlers of the day buttons and of the field, since Blazor cannot conditionally
                // preventDefault per key. A standalone picker has no field to pass along: what it carries
                // instead is a hidden input nobody can land on.
                await _js.BitCalendarsSetup(_calloutId, Standalone ? null : _DateRangePickerId);

                // The swipe dismisses the callout, and standalone there is no callout to dismiss.
                if (Responsive && Standalone is false)
                {
                    await _js.BitSwipesSetup(
                        id: _calloutId,
                        trigger: 0.25m,
                        position: BitPlacement.Top,
                        isRtl: ExplicitRtl,
                        orientationLock: BitSwipeOrientation.Vertical,
                        dotnetObj: _dotnetObj);
                }
                // The autofocus attribute is only honored by the browser for an element that is part of the
                // initial document, which the input of an interactively rendered picker is not, so the focus
                // is placed from here instead. A standalone picker carries the value in a hidden input nobody
                // is meant to land on, so it has nothing to focus.
                // It is placed ahead of an initial IsOpen: a focus() brings the field into view, and a field it
                // scrolls the page to would otherwise be moved out from under the callout just placed against it.
                if (AutoFocus && Disabled is false && Standalone is false)
                {
                    await InputElement.FocusSafelyAsync();
                }

                // An initial IsOpen fired the OnSetIsOpen hook before the first render, when there was no
                // callout element to toggle yet, so the open state is applied here instead - with the focus
                // handling and the event of the hook, so a picker that starts open and one opened from the
                // outside a moment later end up in the same state.
                // It is brought to the state every other path opens it onto as well: without that, the month count
                // is never fitted to the viewport and, beside a time picker, the callout opens on the time picker
                // alone, with neither the day grid nor the month grid on screen.
                if (IsOpen && Standalone is false)
                {
                    CaptureValueSnapshot();

                    await PrepareCalloutForOpen();
                    StateHasChanged();

                    await ToggleCallout();

                    if (AllowTextInput is false)
                    {
                        MoveFocusToTheVisiblePicker();
                        StateHasChanged();
                    }

                    await OnOpen.InvokeAsync();
                }
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        await WatchWidth();

        if (_focusAfterRender)
        {
            // Consumed even without a focused date, so it cannot linger and fire on a later render.
            _focusAfterRender = false;

            if (_focusedDate.HasValue)
            {
                try
                {
                    await _js.BitCalendarsFocusCell(GetDayButtonId(_focusedDate.Value));
                }
                catch (JSDisconnectedException) { } // we can ignore this exception here
            }
        }

        if (_focusElementIdAfterRender.HasValue())
        {
            var elementId = _focusElementIdAfterRender!;
            _focusElementIdAfterRender = null;

            try
            {
                await _js.BitCalendarsFocusCell(elementId);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        if (_focusTimePickerAfterRender)
        {
            _focusTimePickerAfterRender = false;

            await _startTimeHourInputRef.FocusSafelyAsync();
        }
    }

    protected override bool TryParseValueFromString(
        string? value,
        [MaybeNullWhen(false)] out BitDateRangePickerValue? result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (value.HasNoValue())
        {
            result = null;
            validationErrorMessage = null;
            return true;
        }

        if (TryParseRange(value!, out var parsedValue) is false)
        {
            result = default;
            validationErrorMessage = InvalidErrorMessage.HasValue()
                ? InvalidErrorMessage!
                : $"The {DisplayName ?? FieldIdentifier.FieldName} field is not valid.";
            return false;
        }

        // Text is the only way a range the calendar itself refuses can reach the component, so a range that
        // reads correctly but breaks the bounds, the disabled days or the min/max range is reported as the
        // restriction problem it is rather than as an unreadable one - the two are different mistakes.
        if (IsRangeWithinRestrictions(parsedValue!) is false)
        {
            result = default;

            // A day the application has blocked (DisabledDates, DisabledDaysOfWeek, IsDateDisabled) is
            // reported apart from a range that simply falls outside the bounds, so the two can be worded
            // differently - the first is a day that is never available, the second a limit to respect.
            validationErrorMessage = RangeTouchesABlockedDay(parsedValue!)
                ? (DisabledDateErrorMessage.HasValue()
                    ? DisabledDateErrorMessage!
                    : $"The {DisplayName ?? FieldIdentifier.FieldName} field contains a date that is not available.")
                : (OutOfRangeErrorMessage.HasValue()
                    ? OutOfRangeErrorMessage!
                    : $"The {DisplayName ?? FieldIdentifier.FieldName} field is out of the allowed range.");
            return false;
        }

        result = parsedValue;
        validationErrorMessage = null;
        return true;
    }

    protected override string? FormatValueAsString(BitDateRangePickerValue? value)
    {
        if (value is null) return null;
        if (value.StartDate.HasValue is false && value.EndDate.HasValue is false) return null;

        return string.Format(_culture, ValueFormat, FormatDate(value.StartDate), FormatDate(value.EndDate));
    }

    // The text of the input is the same wall clock the calendar shows, so a date is written in the TimeZone of the
    // component rather than in whatever offset the value happens to carry - BitDatePicker writes its own the same way.
    // It is formatted as a DateTimeOffset in that zone, so a format printing the offset (zzz, K) prints the zone's offset
    // at that instant, never the offset of the machine the app runs on.
    private string FormatDate(DateTimeOffset? date)
    {
        return date.HasValue
                ? TimeZoneInfo.ConvertTime(date.Value, _timeZone).ToString(DateFormat ?? GetDefaultDateFormat(), _culture)
                : NoDateText;
    }

    // Splits the incoming text with the literal parts of the ValueFormat and parses the two
    // remaining date tokens with the DateFormat (or the culture's default pattern).
    private bool TryParseRange(string value, out BitDateRangePickerValue? result)
    {
        result = null;

        var startIndex = ValueFormat.IndexOf("{0}", StringComparison.Ordinal);
        var endIndex = ValueFormat.IndexOf("{1}", StringComparison.Ordinal);

        if (startIndex < 0 || endIndex < 0 || endIndex < startIndex) return false;

        var prefix = ValueFormat[..startIndex];
        var separator = ValueFormat[(startIndex + 3)..endIndex];
        var suffix = ValueFormat[(endIndex + 3)..];

        if (separator.Length == 0) return false;

        var text = value.Trim();

        if (prefix.Length > 0)
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) is false) return false;
            text = text[prefix.Length..];
        }

        if (suffix.Length > 0)
        {
            if (text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) is false) return false;
            text = text[..^suffix.Length];
        }

        var separatorIndex = text.IndexOf(separator, StringComparison.OrdinalIgnoreCase);
        if (separatorIndex < 0) return false;

        var startText = text[..separatorIndex];
        var endText = text[(separatorIndex + separator.Length)..];

        DateTimeOffset? startDate = null;
        if (IsEmptyDateToken(startText) is false)
        {
            if (TryParseDate(startText, out var parsedStartDate) is false) return false;

            startDate = parsedStartDate;
        }

        DateTimeOffset? endDate = null;
        if (IsEmptyDateToken(endText) is false)
        {
            if (TryParseDate(endText, out var parsedEndDate) is false) return false;

            endDate = parsedEndDate;
        }

        // A text that is nothing but the literal parts of the format holds no date at all, so it is
        // invalid input rather than an empty range.
        if (startDate.HasValue is false && endDate.HasValue is false) return false;

        if (startDate.HasValue && endDate.HasValue && endDate < startDate)
        {
            (startDate, endDate) = (endDate, startDate);
        }

        result = new BitDateRangePickerValue { StartDate = startDate, EndDate = endDate };
        return true;
    }

    private bool IsEmptyDateToken(string text)
    {
        text = text.Trim();

        return text.Length == 0 || string.Equals(text, NoDateText, StringComparison.OrdinalIgnoreCase);
    }

    private bool TryParseDate(string text, out DateTimeOffset result)
    {
        result = default;

        text = text.Trim();
        if (text.Length == 0) return false;

        var parsed = DateTime.TryParseExact(text, DateFormat ?? GetDefaultDateFormat(), _culture, DateTimeStyles.None, out DateTime parsedValue);

        // When a custom DateFormat is not set and the time picker is enabled, the default pattern
        // includes the time portion. Fall back to a date-only parse so users can still type a bare
        // date (e.g. via AllowTextInput) without being forced to include the time.
        if (parsed is false && DateFormat is null && ShowTimePicker)
        {
            parsed = DateTime.TryParseExact(text, _culture.DateTimeFormat.ShortDatePattern, _culture, DateTimeStyles.None, out parsedValue);
        }

        if (parsed is false) return false;

        result = new DateTimeOffset(parsedValue, _timeZone.GetUtcOffset(parsedValue));
        return true;
    }

    private string GetDefaultDateFormat()
    {
        var pattern = _culture.DateTimeFormat.ShortDatePattern;

        if (ShowTimePicker)
        {
            pattern = $"{pattern} {GetTimePattern()}";
        }

        return pattern;
    }

    // The pattern of the time of day, in the clock format of the component, built out of the patterns of
    // the culture (see BitTimePatterns) so every picker writes a time the same way.
    private string GetTimePattern() => BitTimePatterns.GetTimePattern(_culture, TimeFormat, withSeconds: false);



    private void OnSetIsOpen()
    {
        // Captured now: the lambda below runs later, so a rapid second change to IsOpen before it has run
        // must not make both invocations act on the same (latest) state.
        var isOpen = IsOpen;

        // The internal open/close flows toggle the callout themselves right after assigning IsOpen, so they
        // can await the toggle and order their focus work after it. The hook only toggles for a change pushed
        // from the outside through the IsOpen parameter, which otherwise has no path to the JS side that
        // actually shows and hides the callout. Before the first render there is no element to toggle (and
        // during prerendering not even a JS runtime to call); an initial IsOpen is applied by OnAfterRenderAsync.
        if (_internalIsOpenChange || IsRendered is false || Standalone) return;

        _ = InvokeAsync(async () =>
        {
            if (isOpen)
            {
                CaptureValueSnapshot();

                await PrepareCalloutForOpen();

                StateHasChanged();
            }

            if (isOpen is false)
            {
                RevertToValueSnapshot();
            }

            await ToggleCallout();

            // The callout holds the tab order while it is open, so an open pushed in from the outside has
            // to move the focus into it exactly as a click on the field does - otherwise the focus is left
            // on the page behind an overlay that it can no longer reach. It moves once the callout is shown:
            // a cell of a callout still hidden takes no focus (see Open).
            if (isOpen && AllowTextInput is false)
            {
                MoveFocusToTheVisiblePicker();
                StateHasChanged();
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

    private Task HandleOnClick() => Open(clicked: true);

    // Opens the callout the way a click on the field does. `clicked` says the user is on the field already - it was
    // clicked, or a key was pressed in it - rather than having it opened through OpenCallout from anywhere else.
    private async Task Open(bool clicked)
    {
        if (Standalone) return;
        if (Disabled) return;

        var wasOpen = IsOpen;

        if (await AssignIsOpenInternal(true) is false) return;

        if (wasOpen is false)
        {
            CaptureValueSnapshot();
        }

        await PrepareCalloutForOpen();

        // The callout is a dialog, so the keyboard focus moves into it (below, once it is shown). An editable
        // input keeps the focus instead, since the user may well want to go on typing the range.
        if (AllowTextInput)
        {
            // A click that landed on the icon rather than on the input never moved the focus into the
            // field, so the picker would open with none of the focus cues the very same click on the
            // input two pixels away produces. A field the user is on is not scrolled to; one opened through
            // OpenCallout may be anywhere on the page, and the focus brings it into view.
            if (clicked)
            {
                await InputElement.FocusClickedSafelyAsync();
            }
            else
            {
                await InputElement.FocusSafelyAsync();
            }
        }

        StateHasChanged();

        // A click on the field of an already open picker is not a second opening: the callout is shown and
        // positioned, and reporting it open again would have the application counting one opening per click.
        if (wasOpen is false)
        {
            await ToggleCallout();

            await OnOpen.InvokeAsync();
        }

        // The focus moves into the callout only once it is shown. Asked for before, it is placed by the render that
        // follows - which under WebAssembly runs before the toggle has shown the callout, and a cell of a hidden
        // callout takes no focus.
        if (AllowTextInput is false)
        {
            MoveFocusToTheVisiblePicker();
            StateHasChanged();
        }

        await OnClick.InvokeAsync();
    }

    // Everything the callout has to be brought to before it is shown: the pickers back at their starting
    // view, the month count and the overlay decisions remade against the width available right now, and the
    // calendar moved onto the current value. Every path that opens the callout runs it, so a click, a call
    // to OpenCallout and an IsOpen pushed in from the outside all open onto the same state - skipping it
    // leaves, among other things, the full month count laid out side by side on a viewport too narrow for it.
    private async Task PrepareCalloutForOpen()
    {
        ResetPickersState();

        var bodyWidth = await _js.BitUtilsGetBodyWidth();

        // The extra months are the first thing to go on a narrow viewport, and only what is left
        // decides whether the month and time pickers still have to collapse into overlays.
        _fittingMonthCount = MAX_MONTH_COUNT;
        while (_fittingMonthCount > 1 && bodyWidth < GetMaxWidth(_fittingMonthCount))
        {
            _fittingMonthCount--;
        }

        var fittingMonthCount = Math.Min(Math.Clamp(MonthCount, 1, MAX_MONTH_COUNT), _fittingMonthCount);
        if (fittingMonthCount != _monthCount)
        {
            _monthCount = fittingMonthCount;
            GenerateMonthData(_currentYear, _currentMonth);
        }

        var notEnoughWidthAvailable = bodyWidth < GetMaxWidth();

        if (_showMonthPickerAsOverlayInternal is false)
        {
            _showMonthPickerAsOverlayInternal = ShowMonthPicker && notEnoughWidthAvailable;
        }

        if (_showMonthPickerAsOverlayInternal)
        {
            _isMonthPickerOverlayOnTop = false;
        }

        if (_showTimePickerAsOverlayInternal is false)
        {
            _showTimePickerAsOverlayInternal = notEnoughWidthAvailable;
        }

        if (_showTimePickerAsOverlayInternal)
        {
            _isTimePickerOverlayOnTop = false;
        }

        if (_showMonthPickerAsOverlayInternal is false &&
            _showTimePickerAsOverlayInternal is false &&
            ShowTimePicker && ShowMonthPicker)
        {
            _showMonthPickerAsOverlayInternal = true;
        }

        if (CurrentValue is not null)
        {
            CheckCurrentCalendarMatchesCurrentValue();
        }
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

    private void HandleOnChange(ChangeEventArgs e)
    {
        if (Disabled || InvalidValueBinding()) return;
        if (AllowTextInput is false || ReadOnly) return;

        var now = Today ?? DateTimeOffset.Now;
        var oldStartValue = CurrentValue?.StartDate.GetValueOrDefault(now) ?? now;
        var oldEndValue = CurrentValue?.EndDate.GetValueOrDefault(now) ?? now;

        CurrentValueAsString = e.Value?.ToString();

        if (CurrentValue is null) return;

        var curStartValue = CurrentValue.StartDate.GetValueOrDefault(now);
        var curEndValue = CurrentValue.EndDate.GetValueOrDefault(now);

        if (IsOpen && (oldStartValue != curStartValue || oldEndValue != curEndValue))
        {
            CheckCurrentCalendarMatchesCurrentValue();

            if (curStartValue.Year != oldStartValue.Year || curEndValue.Year != oldEndValue.Year)
            {
                _currentYear = _culture.DateTimeFormat.Calendar.GetYear(curStartValue.DateTime);
                ChangeYearRanges(_currentYear - 1);
            }
        }
    }

    private async Task HandleOnClearButtonClick()
    {
        if (ReadOnly) return;
        if (Disabled) return;

        // Clearing the value runs OnSetParameters, which puts the four time fields back to the ones
        // of StartingValue (or to the defaults) and re-applies the MaxRange clamp on its own.
        CurrentValue = null;

        _hoveredDate = null;
        _focusedDate = null;

        await InputElement.FocusSafelyAsync();

        await OnClear.InvokeAsync();
    }

    private void HandleOnValueChanged(object? sender, EventArgs args)
    {
        // Any change coming from anywhere but a preset button leaves no preset applied.
        // SelectPreset re-marks its own preset right after assigning the value.
        _selectedPreset = null;

        OnSetParameters();
    }

    // Internal rather than private so that BitDateRangePickerParams can run the pass again after it has
    // filled in the parameters the view is built from: the cascade reaches the component after
    // OnInitialized has already run it.
    internal void OnSetParameters()
    {
        // The bounds are read in the time zone of the component, so the time zone is settled first.
        _timeZone = TimeZone ?? TimeZoneInfo.Local;
        _culture = Culture ?? CultureInfo.CurrentUICulture;
        _monthCount = Math.Min(Math.Clamp(MonthCount, 1, MAX_MONTH_COUNT), _fittingMonthCount);

        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        BuildDatesLookups();

        // An open-ended range holding only an end date has no start to precede, so the guard below
        // only applies once a start date exists.
        if (CurrentValue?.StartDate is not null)
        {
            var startDateTime = CurrentValue.StartDate.Value;
            if (minDate.HasValue && minDate > startDateTime)
            {
                startDateTime = minDate.GetValueOrDefault(DateTimeOffset.Now);
            }

            if (maxDate.HasValue && maxDate < startDateTime)
            {
                startDateTime = maxDate.GetValueOrDefault(DateTimeOffset.Now);
            }

            if (CurrentValue.EndDate.HasValue && CurrentValue.EndDate < startDateTime)
            {
                // Replaces the value instead of clearing the end date in place, so the instance
                // handed in through the Value binding is never mutated behind the consumer's back.
                CurrentValue = new BitDateRangePickerValue { StartDate = CurrentValue.StartDate };
            }
        }

        BuildExcludedBounds();

        var startDateHasValue = CurrentValue?.StartDate.HasValue ?? false;
        var endDateHasValue = CurrentValue?.EndDate.HasValue ?? false;
        var startingValueStartDateHasValue = StartingValue?.StartDate.HasValue ?? false;
        var startingValueEndDateHasValue = StartingValue?.EndDate.HasValue ?? false;

        // The time fields belong to the TimeZone of the component, as the days do, not to the offset the value
        // happens to carry: read otherwise, a value given in another offset shows one day with another day's time.
        _startTimeHour = startDateHasValue
                          ? GetDateTime(CurrentValue!.StartDate!.Value).Hour
                          : (startingValueStartDateHasValue
                             ? GetDateTime(StartingValue!.StartDate!.Value).Hour
                             : 0);
        _startTimeMinute = startDateHasValue
                            ? GetDateTime(CurrentValue!.StartDate!.Value).Minute
                            : (startingValueStartDateHasValue
                                ? GetDateTime(StartingValue!.StartDate!.Value).Minute
                                : 0);

        // An end date holds the end time from now on, so a time chosen before it was picked has done its job; a
        // value with no date at all - cleared, or rolled back by Cancel or Escape - has no range left to keep it for.
        if (endDateHasValue || startDateHasValue is false)
        {
            _endTimeChosen = false;
        }

        // With no end date to read it from, the end time is the one the user set for the end day still to be
        // picked, or else the starting one.
        if (_endTimeChosen is false)
        {
            _endTimeHour = endDateHasValue
                            ? GetDateTime(CurrentValue!.EndDate!.Value).Hour
                            : (startingValueEndDateHasValue
                               ? GetDateTime(StartingValue!.EndDate!.Value).Hour
                               : 23);
            _endTimeMinute = endDateHasValue
                              ? GetDateTime(CurrentValue!.EndDate!.Value).Minute
                              : (startingValueEndDateHasValue
                                 ? GetDateTime(StartingValue!.EndDate!.Value).Minute
                                 : 59);
        }

        if (endDateHasValue is false && MaxRange.HasValue && MaxRange.Value.TotalHours < 24)
        {
            // With no end date picked yet, the end time is pulled back just far enough for the
            // time-only span to fit a sub-day MaxRange, leaving an already fitting time untouched.
            var maxRangeTotalMinutes = (int)MaxRange.Value.TotalMinutes;
            var startTotalMinutes = (_startTimeHour * 60) + _startTimeMinute;
            var endTotalMinutes = (_endTimeHour * 60) + _endTimeMinute;

            if (Math.Abs(endTotalMinutes - startTotalMinutes) > maxRangeTotalMinutes)
            {
                endTotalMinutes = Math.Min(startTotalMinutes + maxRangeTotalMinutes, (24 * 60) - 1);
                _endTimeHour = endTotalMinutes / 60;
                _endTimeMinute = endTotalMinutes % 60;
            }
        }

        // Read in the TimeZone the day cells are rendered in, or a start near midnight opens the month next to the one
        // holding the day that is marked as selected.
        var calendarDate = startDateHasValue
                           ? GetDateTime(CurrentValue!.StartDate!.Value)
                           : (startingValueStartDateHasValue
                             ? GetDateTime(StartingValue!.StartDate!.Value)
                             : GetToday());

        // With several months on screen the start date is very often already one of them, and
        // rebasing the grid on its month would slide the whole calendar for no reason.
        var startDateIsAlreadyVisible = _monthCount > 1 &&
                                        _daysOfMonths.Length == _monthCount &&
                                        startDateHasValue &&
                                        IsInRenderedMonths(GetDateTime(CurrentValue!.StartDate!.Value).Date);

        if (startDateIsAlreadyVisible)
        {
            GenerateMonthData(_currentYear, _currentMonth);
        }
        else
        {
            GenerateCalendarData(calendarDate);
        }

        if (Standalone)
        {
            ResetPickersStateOfStandalone();

            if (CurrentValue is not null)
            {
                CheckCurrentCalendarMatchesCurrentValue();
            }
        }
    }

    private async Task SelectDate(DateTime selectedDate)
    {
        if (ReadOnly) return;
        if (Disabled || InvalidValueBinding()) return;
        if (IsDayDisabled(selectedDate)) return;

        _hoveredDate = null;
        _focusedDate = selectedDate;

        var pickedDay = selectedDate.Date;

        // Works on a copy so the instance handed in through the Value binding is never mutated in place.
        var curValue = CurrentValue is null
                        ? new BitDateRangePickerValue()
                        : new BitDateRangePickerValue { StartDate = CurrentValue.StartDate, EndDate = CurrentValue.EndDate };

        // reset the current state if both start and end dates have values!
        if (curValue.StartDate.HasValue && curValue.EndDate.HasValue)
        {
            curValue.StartDate = null;
            curValue.EndDate = null;
        }

        var completesRange = curValue.StartDate.HasValue;

        var hour = completesRange ? _endTimeHour : _startTimeHour;
        var minute = completesRange ? _endTimeMinute : _startTimeMinute;

        selectedDate = selectedDate.AddHours(hour);
        selectedDate = selectedDate.AddMinutes(minute);

        var selectedDateTimeOffset = new DateTimeOffset(selectedDate, _timeZone.GetUtcOffset(selectedDate));
        if (completesRange)
        {
            curValue.EndDate = selectedDateTimeOffset;
        }
        else
        {
            curValue.StartDate = selectedDateTimeOffset;
        }

        if (curValue.EndDate.HasValue && curValue.StartDate > curValue.EndDate)
        {
            if (curValue.StartDate!.Value.Date == curValue.EndDate.Value.Date)
            {
                (_endTimeHour, _startTimeHour) = (_startTimeHour, _endTimeHour);
                (_endTimeMinute, _startTimeMinute) = (_startTimeMinute, _endTimeMinute);

                (curValue.EndDate, curValue.StartDate) = (curValue.StartDate, curValue.EndDate);
            }
            else
            {
                // A day picked before the start is the start of the range and the day picked first its end, each at
                // the time of the end it now is - the start time on the earlier day, the end time on the later one -
                // so a range picked backwards covers exactly what the same two days picked forwards do, rather than
                // carrying the end time onto its first day and the start time onto its last.
                var startDateTime = curValue.EndDate.Value.DateTime.Date.AddHours(_startTimeHour).AddMinutes(_startTimeMinute);
                var endDateTime = curValue.StartDate.Value.DateTime.Date.AddHours(_endTimeHour).AddMinutes(_endTimeMinute);

                curValue.StartDate = new DateTimeOffset(startDateTime, _timeZone.GetUtcOffset(startDateTime));
                curValue.EndDate = new DateTimeOffset(endDateTime, _timeZone.GetUtcOffset(endDateTime));
            }
        }

        if (curValue.EndDate.HasValue && MaxRange.HasValue)
        {
            var maxDate = new DateTimeOffset(GetMaxEndDate(curValue.StartDate), curValue.EndDate.Value.Offset);

            if (maxDate < curValue.EndDate)
            {
                _endTimeHour = maxDate.Hour;
                _endTimeMinute = maxDate.Minute;
                curValue.EndDate = maxDate;
            }
        }

        // The value is set before the callout closes: closing it takes round trips on a Blazor Server app, and a form
        // submitted meanwhile, or an OnClose handler reading the bound value, would still get a range without its end.
        var pickedValue = new BitDateRangePickerValue
        {
            StartDate = curValue.StartDate,
            EndDate = curValue.EndDate
        };
        CurrentValue = pickedValue;

        // The days ExcludeDisabledDates puts out of reach follow the start just picked (or are lifted by the end), now
        // rather than at the next parameter set: the focus below and the render read them.
        BuildExcludedBounds();

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        // Keeps the clicked day visible without dragging the grid away from where it already is:
        // only a day of an adjacent month (rendered as an outside day) moves the calendar, and the
        // year has to travel with the month so a December-to-January pick does not jump a year back.
        if (IsInRenderedMonths(selectedDate) is false)
        {
            _currentYear = _culture.DateTimeFormat.Calendar.GetYear(selectedDate);
            _currentMonth = _culture.DateTimeFormat.Calendar.GetMonth(selectedDate);
        }

        GenerateMonthData(_currentYear, _currentMonth);

        // A one-way bound IsOpen cannot be closed by the selection, so the callout stays open on the
        // range that was just completed instead - the selection itself still goes through. A callout
        // waiting for its Apply button stays open for the same reason.
        if (completesRange && AutoClose && AutoApply && Standalone is false &&
            (IsOpenHasBeenSet is false || IsOpenChanged.HasDelegate))
        {
            await AssignIsOpenInternal(false);

            await ToggleCallout();

            await OnClose.InvokeAsync();

            // The day that was activated is inside the callout that just closed, so the focus has to be
            // handed back to the input - otherwise a keyboard selection drops the focus onto the body.
            if (IsOpen is false)
            {
                await InputElement.FocusSafelyAsync();
            }
        }

        await NotifyMonthChange(previousYear, previousMonth);

        // With a MinRange, the start just picked disables its own day and the days around it until the end is picked,
        // and a disabled button cannot keep the focus: the browser drops it onto the body, outside the open callout,
        // and a keyboard user loses their place. It moves to the nearest day that can close the range instead - one
        // on screen when there is one, so a click does not slide the calendar away.
        if (completesRange is false && CurrentValue?.StartDate is not null && CurrentValue.EndDate.HasValue is false && IsDayDisabled(pickedDay))
        {
            var later = FindEnabledDay(pickedDay, 1);
            var earlier = FindEnabledDay(pickedDay, -1);

            if (later.HasValue && IsInRenderedMonths(later.Value))
            {
                _focusedDate = later;
                _focusAfterRender = true;
            }
            else if (earlier.HasValue && IsInRenderedMonths(earlier.Value))
            {
                _focusedDate = earlier;
                _focusAfterRender = true;
            }
            else if ((later ?? earlier) is { } offScreen)
            {
                await MoveFocusToDay(offScreen);
            }
        }

        // The range picked rather than CurrentValue, which a page that has not taken the new value yet may have set
        // back while the callout was closing.
        await OnSelectDate.InvokeAsync(pickedValue);
    }

    private async Task SelectPreset(BitDateRangePickerPreset preset)
    {
        if (ReadOnly) return;
        if (Disabled || preset.IsDisabled || InvalidValueBinding()) return;

        var presetValue = preset.ValueProvider is not null ? preset.ValueProvider() : preset.Value;
        if (presetValue is null) return;

        var startDate = presetValue.StartDate;
        var endDate = presetValue.EndDate;

        // A preset reaching outside the Min/Max bounds (or holding a blocked day as an end) is
        // rejected rather than clamped, since a shifted variant of the advertised range would not
        // be the range its button promised. IsDayExcluded compares exactly like the day grid does,
        // so a preset can never apply a day the grid itself disables.
        if ((startDate.HasValue && IsDayExcluded(GetDateTime(startDate.Value).Date)) ||
            (endDate.HasValue && IsDayExcluded(GetDateTime(endDate.Value).Date))) return;

        if (startDate.HasValue && endDate.HasValue && MaxRange.HasValue)
        {
            var maxEndDate = new DateTimeOffset(GetMaxEndDate(startDate), endDate.Value.Offset);

            if (maxEndDate < endDate)
            {
                // The four time fields are re-derived from the assigned value right after, so only
                // the date needs the clamp here.
                endDate = maxEndDate;
            }
        }

        // The blocked days reject the preset the same way the Min/Max bounds above do: a range whose
        // ends cannot be picked from the day grid must not be applied by a shortcut either. The check
        // runs after the MaxRange clamp so it judges the range that would actually be applied.
        var presetStartDate = startDate.HasValue ? GetDateTime(startDate.Value).Date : (DateTime?)null;
        var presetEndDate = endDate.HasValue ? GetDateTime(endDate.Value).Date : (DateTime?)null;

        if (presetStartDate.HasValue && IsDayBlocked(presetStartDate.Value)) return;
        if (presetEndDate.HasValue && IsDayBlocked(presetEndDate.Value)) return;

        if (presetStartDate.HasValue && presetEndDate.HasValue)
        {
            if (IsShorterThanMinRange(presetStartDate.Value, presetEndDate.Value)) return;

            if (ExcludeDisabledDates && RangeCoversBlockedDay(presetStartDate.Value, presetEndDate.Value)) return;
        }

        _hoveredDate = null;
        _focusedDate = startDate.HasValue ? GetDateTime(startDate.Value).Date : null;

        CurrentValue = new BitDateRangePickerValue
        {
            StartDate = startDate,
            EndDate = endDate
        };

        // A ValueProvider is re-evaluated on every call and a relative range therefore never compares
        // equal to the stored value down to the tick, so the applied preset is remembered instead.
        _selectedPreset = preset;

        CheckCurrentCalendarMatchesCurrentValue();

        await OnPresetSelect.InvokeAsync(preset);

        // A one-way bound IsOpen cannot be closed by the preset, so the callout stays open on the range
        // the preset just applied instead - the preset itself still goes through. A callout waiting for
        // its Apply button stays open for the same reason.
        if (AutoClose && AutoApply && Standalone is false &&
            (IsOpenHasBeenSet is false || IsOpenChanged.HasDelegate))
        {
            await AssignIsOpenInternal(false);

            await ToggleCallout();

            await OnClose.InvokeAsync();

            // The preset that was activated is inside the callout that just closed, so the focus goes back to the input.
            if (IsOpen is false)
            {
                await InputElement.FocusSafelyAsync();
            }
        }
    }

    private bool IsPresetSelected(BitDateRangePickerPreset preset)
    {
        if (CurrentValue is null) return false;

        if (ReferenceEquals(preset, _selectedPreset)) return true;

        // A ValueProvider is not evaluated here since it can be non-deterministic, so such a preset
        // only appears selected through _selectedPreset above.
        if (preset.Value is null) return false;

        return preset.Value.StartDate == CurrentValue.StartDate && preset.Value.EndDate == CurrentValue.EndDate;
    }

    private async Task HandleOnInputKeyDown(KeyboardEventArgs e)
    {
        if (Standalone) return;
        if (Disabled) return;

        if (e.Key == "Escape")
        {
            await CloseCalloutAndRestoreFocus();

            return;
        }

        // The input is a combobox, so it must be able to open its dialog from the keyboard too.
        // Enter and Space are left to the browser whenever the text input is editable.
        if (IsOpen is false && (e.Key is "ArrowDown" || ((e.Key is "Enter" or " ") && AllowTextInput is false)))
        {
            await Open(clicked: true);
        }
    }

    private async Task SelectMonth(int month)
    {
        if (Disabled) return;
        if (IsMonthOutOfMinAndMaxDate(month)) return;

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        _currentMonth = month;

        GenerateMonthData(_currentYear, _currentMonth);

        if (_showMonthPickerAsOverlayInternal || ShowTimePicker)
        {
            ToggleMonthPickerOverlay();
        }
        else
        {
            FocusMonthCell(month);
        }

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private async Task SelectYear(int year)
    {
        if (Disabled) return;
        if (IsYearOutOfMinAndMaxDate(year)) return;

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        _currentYear = year;

        ChangeYearRanges(_currentYear - 1);

        GenerateMonthData(_currentYear, _currentMonth);

        ToggleBetweenMonthAndYearPicker();

        // The year that was activated goes away with the year grid, so the focus is handed to the month
        // grid that replaces it - otherwise a keyboard selection drops the focus onto the body.
        FocusMonthCell(GetFocusableMonth());

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private void ToggleBetweenMonthAndYearPicker()
    {
        if (Disabled) return;

        // The year navigation of the month picker moves _currentYear without touching the year
        // picker's range, so the range is realigned whenever it no longer contains the current year.
        if (_showMonthPicker && (_currentYear < _yearPickerStartYear || _currentYear > _yearPickerEndYear))
        {
            ChangeYearRanges(_currentYear - 1);
        }

        _showMonthPicker = !_showMonthPicker;

        // The grid that comes into view starts its roving tabindex over, on the month or the year the
        // calendar is actually displaying, rather than on wherever the keyboard left it last time.
        _focusedYearCell = null;
        _focusedMonthCell = null;

        // The toggle that was activated goes away with the grid it headed, so the focus is handed to the grid
        // that takes its place - otherwise it drops onto the body, out of the callout that is still open.
        if (_showMonthPicker)
        {
            FocusMonthCell(GetFocusableMonth());
        }
        else
        {
            FocusYearCell(GetFocusableYear());
        }
    }

    private async Task HandleMonthChange(bool isNext)
    {
        if (Disabled) return;
        if (CanChangeMonth(isNext) is false) return;

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        // With PagedNavigation the calendar moves a whole page of months at once, but never past the
        // point where the single-month navigation would have stopped.
        var steps = PagedNavigation ? _monthCount : 1;

        for (var i = 0; i < steps; i++)
        {
            if (i > 0 && CanChangeMonth(isNext) is false) break;

            (_currentYear, _currentMonth) = AddMonths(_currentYear, _currentMonth, isNext ? 1 : -1);
        }

        GenerateMonthData(_currentYear, _currentMonth);

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private async Task HandleYearChange(bool isNext)
    {
        if (Disabled) return;
        if (CanChangeYear(isNext) is false) return;

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        _currentYear += isNext ? +1 : -1;

        GenerateMonthData(_currentYear, _currentMonth);

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private void HandleYearRangeChange(bool isNext)
    {
        if (Disabled) return;
        if (CanChangeYearRange(isNext) is false) return;

        var fromYear = _yearPickerStartYear + (isNext ? +12 : -12);

        ChangeYearRanges(fromYear);
    }

    private async Task HandleGoToToday()
    {
        if (Disabled) return;

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        GenerateCalendarData(GetToday());

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private void GenerateCalendarData(DateTime dateTime)
    {
        _currentMonth = _culture.DateTimeFormat.Calendar.GetMonth(dateTime);
        _currentYear = _culture.DateTimeFormat.Calendar.GetYear(dateTime);

        _yearPickerStartYear = _currentYear - 1;
        _yearPickerEndYear = _currentYear + 10;

        GenerateMonthData(_currentYear, _currentMonth);
    }

    // Fills the grid of every rendered month, starting from the given one.
    private void GenerateMonthData(int year, int month)
    {
        if (_daysOfMonths.Length != _monthCount)
        {
            _daysOfMonths = new DateTime?[_monthCount][,];
            for (var i = 0; i < _monthCount; i++)
            {
                _daysOfMonths[i] = new DateTime?[DEFAULT_WEEK_COUNT, DEFAULT_DAY_COUNT_PER_WEEK];
            }

            _monthTitles = new string[_monthCount];
        }

        for (var i = 0; i < _monthCount; i++)
        {
            var (y, m) = AddMonths(year, month, i);

            GenerateSingleMonthData(i, y, m);
        }
    }

    // Walks the (year, month) pair the given number of months forward or backward, in the months of the
    // culture's own calendar - not every year of every calendar has twelve of them (a leap year of the
    // Hebrew calendar has thirteen) - and stops at the first and the last month that calendar supports,
    // since a year outside its range cannot even be asked how many months it has.
    private (int year, int month) AddMonths(int year, int month, int offset)
    {
        var calendar = _culture.DateTimeFormat.Calendar;
        var (minYear, minMonth) = GetMinCalendarYearMonth();
        var (maxYear, maxMonth) = GetMaxCalendarYearMonth();

        while (offset > 0)
        {
            if (year > maxYear || (year == maxYear && month >= maxMonth)) break;

            if (month < calendar.GetMonthsInYear(year))
            {
                month++;
            }
            else
            {
                year++;
                month = 1;
            }

            offset--;
        }

        while (offset < 0)
        {
            if (year < minYear || (year == minYear && month <= minMonth)) break;

            if (month > 1)
            {
                month--;
            }
            else
            {
                year--;
                month = calendar.GetMonthsInYear(year);
            }

            offset++;
        }

        return (year, month);
    }

    private (int Year, int Month) GetMinCalendarYearMonth()
    {
        var calendar = _culture.DateTimeFormat.Calendar;
        var minDate = calendar.MinSupportedDateTime;

        return (calendar.GetYear(minDate), calendar.GetMonth(minDate));
    }

    private (int Year, int Month) GetMaxCalendarYearMonth()
    {
        var calendar = _culture.DateTimeFormat.Calendar;
        var maxDate = calendar.MaxSupportedDateTime;

        return (calendar.GetYear(maxDate), calendar.GetMonth(maxDate));
    }

    // The month names go through BitMonthNames, which spells them the way the culture's formatter spells the date
    // being shown (the shift of a thirteen-name Hebrew table in a common year).
    private string GetMonthName(int year, int month) => BitMonthNames.GetMonthName(_culture, year, month);

    private string GetAbbreviatedMonthName(int year, int month) => BitMonthNames.GetAbbreviatedMonthName(_culture, year, month);

    private void GenerateSingleMonthData(int monthIndex, int year, int month)
    {
        _monthTitles[monthIndex] = $"{GetMonthName(year, month)} {year}";

        var days = _daysOfMonths[monthIndex];
        var calendar = _culture.DateTimeFormat.Calendar;
        var firstDayOfMonth = new DateTime(year, month, 1, calendar);
        int daysInMonth = calendar.GetDaysInMonth(year, month);
        int dayOfWeek = (int)calendar.GetDayOfWeek(firstDayOfMonth);
        int firstDayOfWeek = (int)GetFirstDayOfWeek();

        // Adjust dayOfWeek to match the culture's first day of week
        dayOfWeek = (dayOfWeek - firstDayOfWeek + 7) % 7;

        // The adjacent months are kept as plain year/month numbers of the culture's own calendar: a
        // DateTime built out of them would be a Gregorian date of a year that calendar never had, and a
        // thirteenth month - which a leap year of the Hebrew calendar does have - has no Gregorian
        // counterpart to build at all.
        int monthsInYear = calendar.GetMonthsInYear(year);

        int previousYear = month == 1 ? year - 1 : year;
        int previousMonth = month == 1 ? calendar.GetMonthsInYear(previousYear) : month - 1;
        int daysInPreviousMonth = calendar.GetDaysInMonth(previousYear, previousMonth);

        int nextYear = month == monthsInYear ? year + 1 : year;
        int nextMonth = month == monthsInYear ? 1 : month + 1;

        int day = daysInPreviousMonth - dayOfWeek + 1;

        for (int j = 0; j < dayOfWeek; j++)
        {
            days[0, j] = new(previousYear, previousMonth, day, calendar);
            day++;
        }

        day = 1;
        var ended = false;
        for (int i = 0; i < DEFAULT_WEEK_COUNT; i++)
        {
            for (int j = 0; j < DEFAULT_DAY_COUNT_PER_WEEK; j++)
            {
                if (i == 0 && j < dayOfWeek) continue;

                if (day <= daysInMonth)
                {
                    days[i, j] = new(year, month, day, calendar);
                    day++;
                }
                else
                {
                    // Months of unequal height would make a multi-month strip ragged, so the six
                    // rows are always laid out there even when FixedWeeks is off.
                    if (j == 0 && FixedWeeks is false && _monthCount == 1)
                    {
                        ended = true;
                    }
                    days[i, j] = ended
                                 ? null
                                 : new(nextYear, nextMonth, day - daysInMonth, calendar);
                    day++;
                }
            }
        }
    }

    private void ChangeYearRanges(int fromYear)
    {
        _yearPickerStartYear = fromYear;
        _yearPickerEndYear = fromYear + 11;
    }

    private int GetDayOfCurrentMonth(DateTime date)
    {
        return _culture.DateTimeFormat.Calendar.GetDayOfMonth(date);
    }

    private bool IsGoToTodayButtonDisabled(int todayYear, int todayMonth, bool showYearPicker = false)
    {
        if (Disabled) return true;

        if (showYearPicker)
        {
            return _yearPickerStartYear == todayYear - 1
                && _yearPickerEndYear == todayYear + 10
                && todayMonth == _currentMonth
                && todayYear == _currentYear;
        }
        else
        {
            return todayMonth == _currentMonth
                && todayYear == _currentYear;
        }
    }

    private DayOfWeek GetFirstDayOfWeek()
    {
        return FirstDayOfWeek ?? _culture.DateTimeFormat.FirstDayOfWeek;
    }

    private DayOfWeek GetDayOfWeek(int index)
    {
        int dayOfWeek = (int)GetFirstDayOfWeek() + index;

        if (dayOfWeek > 6)
        {
            dayOfWeek -= 7;
        }

        return (DayOfWeek)dayOfWeek;
    }

    private int GetWeekNumber(int monthIndex, int weekIndex)
    {
        return _culture.DateTimeFormat.Calendar.GetWeekOfYear(_daysOfMonths[monthIndex][weekIndex, 0]!.Value,
                                               WeekNumberRule ?? CalendarWeekRule.FirstFullWeek,
                                               GetFirstDayOfWeek());
    }

    private void ToggleMonthPickerOverlay()
    {
        _isMonthPickerOverlayOnTop = !_isMonthPickerOverlayOnTop;

        // The grid that comes into view starts its roving tabindex over, on the month or the year the
        // calendar is actually displaying, rather than on wherever the keyboard left it last time.
        _focusedYearCell = null;
        _focusedMonthCell = null;

        MoveFocusToTheVisiblePicker();
    }

    private void ToggleTimePickerOverlay()
    {
        _isTimePickerOverlayOnTop = !_isTimePickerOverlayOnTop;

        MoveFocusToTheVisiblePicker();
    }

    private bool CanChangeMonth(bool isNext)
    {
        if (Disabled) return false;

        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        if (isNext && maxDate.HasValue)
        {
            var maxDateYear = _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(maxDate.Value));
            var maxDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(GetDateTime(maxDate.Value));

            if (maxDateYear == _currentYear && maxDateMonth == _currentMonth) return false;
        }


        if (isNext is false && minDate.HasValue)
        {
            var minDateYear = _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(minDate.Value));
            var minDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(GetDateTime(minDate.Value));

            if (minDateYear == _currentYear && minDateMonth == _currentMonth) return false;
        }

        if (HasMaxRangeDayBounds())
        {
            if (isNext)
            {
                var maxDateYear = _culture.DateTimeFormat.Calendar.GetYear(GetMaxEndDay());
                var maxDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(GetMaxEndDay());

                if (maxDateYear == _currentYear && maxDateMonth == _currentMonth) return false;
            }
            else
            {
                var minDateYear = _culture.DateTimeFormat.Calendar.GetYear(GetMinEndDay());
                var minDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(GetMinEndDay());

                if (minDateYear == _currentYear && minDateMonth == _currentMonth) return false;
            }
        }

        return true;
    }

    private bool CanChangeYear(bool isNext)
    {
        if (Disabled) return false;

        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        if (isNext)
        {
            var isInMaxDateYear = maxDate.HasValue &&
                                  _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(maxDate.Value)) == _currentYear;
            if (isInMaxDateYear) return false;

            var isInMaxDayRangeYear = HasMaxRangeDayBounds() &&
                                      (_culture.DateTimeFormat.Calendar.GetYear(GetMaxEndDay()) == _currentYear ||
                                       _culture.DateTimeFormat.Calendar.GetYear(GetMinEndDay()) == _currentYear);

            return isInMaxDayRangeYear is false;
        }
        else
        {
            var isInMinDateYear = minDate.HasValue &&
                                  _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(minDate.Value)) == _currentYear;
            if (isInMinDateYear) return false;

            var isInMaxDayRangeYear = HasMaxRangeDayBounds() &&
                                      (_culture.DateTimeFormat.Calendar.GetYear(GetMaxEndDay()) == _currentYear ||
                                       _culture.DateTimeFormat.Calendar.GetYear(GetMinEndDay()) == _currentYear);

            return isInMaxDayRangeYear is false;
        }
    }

    private bool CanChangeYearRange(bool isNext)
    {
        if (Disabled) return false;

        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        if (isNext)
        {
            var isInMaxDateYearRange = maxDate.HasValue &&
                                       _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(maxDate.Value)) < _yearPickerStartYear + 12;
            if (isInMaxDateYearRange) return false;

            var isInMaxDayRangeYearRange = HasMaxRangeDayBounds() &&
                                           (_culture.DateTimeFormat.Calendar.GetYear(GetMaxEndDay()) < _yearPickerStartYear + 12 ||
                                            _culture.DateTimeFormat.Calendar.GetYear(GetMinEndDay()) < _yearPickerStartYear + 12);

            return isInMaxDayRangeYearRange is false;
        }
        else
        {
            var isInMinDateYearRange = minDate.HasValue &&
                                       _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(minDate.Value)) >= _yearPickerStartYear;
            if (isInMinDateYearRange) return false;

            var isInMaxDayRangeYearRange = HasMaxRangeDayBounds() &&
                                           (_culture.DateTimeFormat.Calendar.GetYear(GetMaxEndDay()) >= _yearPickerStartYear ||
                                            _culture.DateTimeFormat.Calendar.GetYear(GetMinEndDay()) >= _yearPickerStartYear);

            return isInMaxDayRangeYearRange is false;
        }
    }

    private DateTimeOffset GetNow()
    {
        return Today ?? DateTimeOffset.Now;
    }

    // Today as a whole day in the time zone of the component: the days it is compared against carry no
    // time of day, so a bound taken from the current instant would place today on the wrong side of it.
    private (DateTimeOffset start, DateTimeOffset end) GetTodayBounds()
    {
        var today = GetDateTime(GetNow()).Date;

        var start = new DateTimeOffset(today, _timeZone.GetUtcOffset(today));

        return (start, start.AddDays(1).AddTicks(-1));
    }

    // DisablePast and DisableFuture bound the selectable days by today exactly the way MinDate and MaxDate
    // do, so every consumer of the allowed range reads the bounds through these two accessors. Where both
    // apply, the narrower of the two wins. Today itself stays selectable under either of them.
    private DateTimeOffset? GetMinDate()
    {
        if (DisablePast is false) return MinDate;

        var startOfToday = GetTodayBounds().start;

        return MinDate.HasValue && MinDate.Value > startOfToday ? MinDate : startOfToday;
    }

    /// <inheritdoc cref="GetMinDate"/>
    private DateTimeOffset? GetMaxDate()
    {
        if (DisableFuture is false) return MaxDate;

        var endOfToday = GetTodayBounds().end;

        return MaxDate.HasValue && MaxDate.Value < endOfToday ? MaxDate : endOfToday;
    }

    private bool IsWeekDayOutOfMinAndMaxDate(DateTime date)
    {
        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        if (maxDate.HasValue)
        {
            if (date > GetDateTime(maxDate.Value)) return true;
        }

        if (minDate.HasValue)
        {
            if (date < GetDateTime(minDate.Value)) return true;
        }

        if (HasMaxRangeDayBounds())
        {
            if (date > GetMaxEndDay()) return true;

            if (date < GetMinEndDay()) return true;
        }

        if (IsInMinRangeOfStartDate(date)) return true;

        return false;
    }

    // While only the start date is picked, every day closer to it than MinRange cannot close the range.
    private bool IsInMinRangeOfStartDate(DateTime date)
    {
        if (MinRange.HasValue is false) return false;

        var minRangeDays = (int)MinRange.Value.TotalDays;
        if (minRangeDays <= 0) return false;

        if (CurrentValue?.StartDate is null || CurrentValue.EndDate.HasValue) return false;

        var startDate = GetDateTime(CurrentValue.StartDate.Value).Date;

        return Math.Abs((date.Date - startDate).TotalDays) < minRangeDays;
    }

    private void BuildDatesLookups()
    {
        _disabledDates = DisabledDates is null ? [] : DisabledDates.Select(d => GetDateTime(d).Date).ToHashSet();
        _highlightedDates = HighlightedDates is null ? [] : HighlightedDates.Select(d => GetDateTime(d).Date).ToHashSet();
        _disabledDaysOfWeek = DisabledDaysOfWeek is null ? [] : DisabledDaysOfWeek.ToHashSet();
    }

    // The days blocked on their own, without the range-relative rules (MinRange, MaxRange and
    // ExcludeDisabledDates) that only make sense once a start date is picked.
    private bool IsDayExcluded(DateTime date)
    {
        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        if (maxDate.HasValue && date > GetDateTime(maxDate.Value)) return true;

        if (minDate.HasValue && date < GetDateTime(minDate.Value)) return true;

        return IsDayBlocked(date);
    }

    // The days blocked by the date-level rules alone (DisabledDaysOfWeek, DisabledDates and
    // IsDateDisabled), without the Min/Max bounds of the calendar.
    private bool IsDayBlocked(DateTime date)
    {
        if (_disabledDaysOfWeek.Contains(date.DayOfWeek)) return true;

        if (_disabledDates.Contains(date.Date)) return true;

        if (IsDateDisabled is not null && IsDateDisabled(GetDateTimeOfDayCell(date))) return true;

        return false;
    }

    // Whether any day strictly between the two ends of the range is blocked, which a range must not
    // cover when ExcludeDisabledDates is on. The walk is bounded like the excluded-bounds scan.
    private bool RangeCoversBlockedDay(DateTime startDate, DateTime endDate)
    {
        var date = startDate;

        for (var i = 0; i < MAX_EXCLUDED_SCAN_DAYS; i++)
        {
            date = date.AddDays(1);

            if (date >= endDate) return false;

            if (IsDayBlocked(date)) return true;
        }

        return false;
    }

    // Whether the two ends of the range sit closer to each other than MinRange allows.
    private bool IsShorterThanMinRange(DateTime startDate, DateTime endDate)
    {
        if (MinRange.HasValue is false) return false;

        var minRangeDays = (int)MinRange.Value.TotalDays;

        return minRangeDays > 0 && (endDate - startDate).TotalDays < minRangeDays;
    }

    // A typed range has to honor every restriction the calendar itself enforces (the Min/Max bounds,
    // the blocked days as its ends, MinRange, MaxRange and ExcludeDisabledDates), so no range that
    // could not be picked from the day grid can slip in through the text input.
    private bool IsRangeWithinRestrictions(BitDateRangePickerValue range)
    {
        DateTime? startDate = range.StartDate.HasValue ? GetDateTime(range.StartDate.Value).Date : null;
        DateTime? endDate = range.EndDate.HasValue ? GetDateTime(range.EndDate.Value).Date : null;

        if (startDate.HasValue && IsDayExcluded(startDate.Value)) return false;

        if (endDate.HasValue && IsDayExcluded(endDate.Value)) return false;

        if (startDate.HasValue is false || endDate.HasValue is false) return true;

        if (IsShorterThanMinRange(startDate.Value, endDate.Value)) return false;

        if (MaxRange.HasValue && range.EndDate!.Value - range.StartDate!.Value > MaxRange.Value) return false;

        if (ExcludeDisabledDates && RangeCoversBlockedDay(startDate.Value, endDate.Value)) return false;

        return true;
    }

    // Whether what a range breaks is one of the explicitly blocked days rather than one of the bounds.
    private bool RangeTouchesABlockedDay(BitDateRangePickerValue range)
    {
        DateTime? startDate = range.StartDate.HasValue ? GetDateTime(range.StartDate.Value).Date : null;
        DateTime? endDate = range.EndDate.HasValue ? GetDateTime(range.EndDate.Value).Date : null;

        if (startDate.HasValue && IsDayBlocked(startDate.Value)) return true;

        if (endDate.HasValue && IsDayBlocked(endDate.Value)) return true;

        if (startDate.HasValue is false || endDate.HasValue is false) return false;

        return ExcludeDisabledDates && RangeCoversBlockedDay(startDate.Value, endDate.Value);
    }

    private bool IsDayDisabled(DateTime date)
    {
        if (IsWeekDayOutOfMinAndMaxDate(date)) return true;

        if (IsDayExcluded(date)) return true;

        if (RangeWouldCoverAnExcludedDay(date)) return true;

        return false;
    }

    // With ExcludeDisabledDates on, a day cannot close the range when any day between it and the
    // already picked start date is excluded, so the produced range never covers a disabled day.
    private bool RangeWouldCoverAnExcludedDay(DateTime date)
    {
        if (ExcludeDisabledDates is false) return false;

        if (CurrentValue?.StartDate is null || CurrentValue.EndDate.HasValue) return false;

        if (_excludedUpperBound.HasValue && date.Date > _excludedUpperBound.Value) return true;

        if (_excludedLowerBound.HasValue && date.Date < _excludedLowerBound.Value) return true;

        return false;
    }

    // Walks outwards from the start date once, instead of rescanning the whole span for every cell.
    private void BuildExcludedBounds()
    {
        _excludedLowerBound = null;
        _excludedUpperBound = null;

        if (ExcludeDisabledDates is false) return;

        if (CurrentValue?.StartDate is null || CurrentValue.EndDate.HasValue) return;

        // MinDate and MaxDate stop the walk instead of bounding the range, so with nothing else
        // excluding days there is nothing to look for.
        if (_disabledDates.Count == 0 && _disabledDaysOfWeek.Count == 0 && IsDateDisabled is null) return;

        var startDate = GetDateTime(CurrentValue.StartDate.Value).Date;

        _excludedUpperBound = FindNearestExcludedDay(startDate, 1);
        _excludedLowerBound = FindNearestExcludedDay(startDate, -1);
    }

    private DateTime? FindNearestExcludedDay(DateTime startDate, int step)
    {
        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        var date = startDate;

        for (var i = 0; i < MAX_EXCLUDED_SCAN_DAYS; i++)
        {
            date = date.AddDays(step);

            // Everything past the calendar's own bounds is unreachable anyway, so the walk can stop there.
            if (step > 0 && maxDate.HasValue && date > GetDateTime(maxDate.Value)) return null;
            if (step < 0 && minDate.HasValue && date < GetDateTime(minDate.Value)) return null;

            if (IsDayExcluded(date)) return date;
        }

        return null;
    }

    private DateTime GetToday()
    {
        return GetDateTime(Today ?? DateTimeOffset.Now);
    }

    // The first character of a shortest day name can be a surrogate pair, which indexing with [0] would split in half.
    private static string GetFirstTextElement(string value)
    {
        return value.Length == 0 ? value : StringInfo.GetNextTextElement(value, 0);
    }

    private bool IsInMonth(DateTime date, int monthIndex)
    {
        var (year, month) = AddMonths(_currentYear, _currentMonth, monthIndex);

        return _culture.DateTimeFormat.Calendar.GetYear(date) == year && _culture.DateTimeFormat.Calendar.GetMonth(date) == month;
    }

    // Whether the day belongs to any of the rendered months.
    private bool IsInRenderedMonths(DateTime date)
    {
        for (var i = 0; i < _monthCount; i++)
        {
            if (IsInMonth(date, i)) return true;
        }

        return false;
    }

    // The outside days of the adjacent months would appear in two grids at once when more than one
    // month is rendered, so they are dropped to keep every rendered day (and its id) unique.
    private bool ShowOutsideDaysInternal => ShowOutsideDays && _monthCount == 1;

    private string GetDayButtonId(DateTime date)
    {
        return _dayCells.GetTexts(date, _DateRangePickerId, _culture).Id;
    }

    private bool IsDayRendered(DateTime date, int monthIndex)
    {
        return ShowOutsideDaysInternal || IsInMonth(date, monthIndex);
    }

    private DateTime GetFocusableDay()
    {
        if (_focusedDate.HasValue && IsFocusable(_focusedDate.Value)) return _focusedDate.Value;

        if (CurrentValue?.StartDate is not null)
        {
            var startDate = GetDateTime(CurrentValue.StartDate.Value).Date;
            if (IsFocusable(startDate)) return startDate;
        }

        var today = GetToday().Date;
        if (IsFocusable(today)) return today;

        for (var monthIndex = 0; monthIndex < _monthCount; monthIndex++)
        {
            for (var week = 0; week < DEFAULT_WEEK_COUNT; week++)
            {
                for (var day = 0; day < DEFAULT_DAY_COUNT_PER_WEEK; day++)
                {
                    var date = _daysOfMonths[monthIndex][week, day];
                    if (date.HasValue && IsFocusable(date.Value)) return date.Value;
                }
            }
        }

        // Only an in-month cell can carry the tabindex, so the last resort still has to be one of them.
        for (var week = 0; week < DEFAULT_WEEK_COUNT; week++)
        {
            for (var day = 0; day < DEFAULT_DAY_COUNT_PER_WEEK; day++)
            {
                var date = _daysOfMonths[0][week, day];
                if (date.HasValue && IsInMonth(date.Value, 0)) return date.Value;
            }
        }

        return today;
    }

    private bool IsFocusable(DateTime date)
    {
        return IsInRenderedMonths(date) && IsDayDisabled(date) is false;
    }

    private string GetMonthButtonId(int month)
    {
        return FormattableString.Invariant($"{_DateRangePickerId}-month-{month:D2}");
    }

    // The id of the title of the month shown at the given index, which names the days grid of that month - or null
    // where the title is the button that toggles the month picker, which the markup renders in its place: see
    // BitCalendar.GetMonthTitleId.
    private string? GetMonthTitleId(int monthIndex)
    {
        if (monthIndex == 0 && ShowMonthPicker && (_showMonthPickerAsOverlayInternal || (ShowTimePicker && _showTimePickerAsOverlayInternal is false))) return null;

        return FormattableString.Invariant($"{_DateRangePickerId}-title-{monthIndex}");
    }

    private string GetYearButtonId(int year)
    {
        return FormattableString.Invariant($"{_DateRangePickerId}-year-{year:D4}");
    }

    private int GetMonthsInCurrentYear()
    {
        // Not every calendar has twelve months: a leap year of the Hebrew calendar has thirteen.
        return _culture.DateTimeFormat.Calendar.GetMonthsInYear(_currentYear);
    }

    // The single month of the month grid that is in the tab sequence (the roving tabindex of the APG
    // grid pattern): the one the keyboard last landed on, otherwise the month the calendar displays,
    // and as a last resort the first month the Min/Max range allows - the grid must never be
    // unreachable, so a month is always returned even when every one of them is disabled.
    private int GetFocusableMonth()
    {
        var monthsInYear = GetMonthsInCurrentYear();

        if (_focusedMonthCell.HasValue &&
            _focusedMonthCell.Value >= 1 && _focusedMonthCell.Value <= monthsInYear &&
            IsMonthOutOfMinAndMaxDate(_focusedMonthCell.Value) is false) return _focusedMonthCell.Value;

        if (_currentMonth >= 1 && _currentMonth <= monthsInYear &&
            IsMonthOutOfMinAndMaxDate(_currentMonth) is false) return _currentMonth;

        for (var month = 1; month <= monthsInYear; month++)
        {
            if (IsMonthOutOfMinAndMaxDate(month) is false) return month;
        }

        return 1;
    }

    // The same for the year grid. The displayed year is not always inside the range on screen, since
    // browsing the ranges moves the range alone, so it needs a fallback of its own.
    private int GetFocusableYear()
    {
        if (_focusedYearCell.HasValue &&
            _focusedYearCell.Value >= _yearPickerStartYear && _focusedYearCell.Value <= _yearPickerEndYear &&
            IsYearOutOfMinAndMaxDate(_focusedYearCell.Value) is false) return _focusedYearCell.Value;

        if (_currentYear >= _yearPickerStartYear && _currentYear <= _yearPickerEndYear &&
            IsYearOutOfMinAndMaxDate(_currentYear) is false) return _currentYear;

        for (var year = _yearPickerStartYear; year <= _yearPickerEndYear; year++)
        {
            if (IsYearOutOfMinAndMaxDate(year) is false) return year;
        }

        return _yearPickerStartYear;
    }

    // The month grid answers the same keys as the day grid, one row being four months wide, and
    // PageUp/PageDown moving to the same month of the adjacent year.
    private async Task HandleMonthKeyDown(KeyboardEventArgs e, int month)
    {
        if (Disabled) return;

        if (e.Key is "Escape")
        {
            await CloseCalloutAndRestoreFocus();
            return;
        }

        if (e.Key is "PageUp" or "PageDown")
        {
            var isNext = e.Key is "PageDown";

            if (CanChangeYear(isNext) is false) return;

            await HandleYearChange(isNext);

            FocusMonthCell(GetFocusableMonth());
            return;
        }

        var isRtl = await IsRtlArrowAsync(_js, e.Key);

        int? target = e.Key switch
        {
            "ArrowLeft" => FindEnabledMonth(month, isRtl ? 1 : -1),
            "ArrowRight" => FindEnabledMonth(month, isRtl ? -1 : 1),
            "ArrowUp" => FindEnabledMonth(month, -4),
            "ArrowDown" => FindEnabledMonth(month, 4),
            "Home" => FindEnabledMonthFrom(1, 1),
            "End" => FindEnabledMonthFrom(GetMonthsInCurrentYear(), -1),
            _ => null
        };

        if (target.HasValue is false) return;

        FocusMonthCell(target.Value);
    }

    private void FocusMonthCell(int month)
    {
        _focusedMonthCell = month;
        _focusElementIdAfterRender = GetMonthButtonId(month);
    }

    private int? FindEnabledMonth(int from, int step)
    {
        return FindEnabledMonthFrom(from + step, step);
    }

    private int? FindEnabledMonthFrom(int from, int step)
    {
        var monthsInYear = GetMonthsInCurrentYear();
        var month = from;

        while (month >= 1 && month <= monthsInYear)
        {
            if (IsMonthOutOfMinAndMaxDate(month) is false) return month;

            month += step;
        }

        return null;
    }

    // The year grid answers the same keys, one row being four years wide, and PageUp/PageDown moving to
    // the adjacent range of years.
    private async Task HandleYearKeyDown(KeyboardEventArgs e, int year)
    {
        if (Disabled) return;

        if (e.Key is "Escape")
        {
            await CloseCalloutAndRestoreFocus();
            return;
        }

        if (e.Key is "PageUp" or "PageDown")
        {
            var isNext = e.Key is "PageDown";

            if (CanChangeYearRange(isNext) is false) return;

            HandleYearRangeChange(isNext);

            _focusedYearCell = null;
            FocusYearCell(GetFocusableYear());
            return;
        }

        var isRtl = await IsRtlArrowAsync(_js, e.Key);

        int? target = e.Key switch
        {
            "ArrowLeft" => FindEnabledYear(year, isRtl ? 1 : -1),
            "ArrowRight" => FindEnabledYear(year, isRtl ? -1 : 1),
            "ArrowUp" => FindEnabledYear(year, -4),
            "ArrowDown" => FindEnabledYear(year, 4),
            "Home" => FindEnabledYearFrom(_yearPickerStartYear, 1),
            "End" => FindEnabledYearFrom(_yearPickerEndYear, -1),
            _ => null
        };

        if (target.HasValue is false) return;

        FocusYearCell(target.Value);
    }

    private void FocusYearCell(int year)
    {
        _focusedYearCell = year;
        _focusElementIdAfterRender = GetYearButtonId(year);
    }

    private int? FindEnabledYear(int from, int step)
    {
        return FindEnabledYearFrom(from + step, step);
    }

    private int? FindEnabledYearFrom(int from, int step)
    {
        var year = from;

        while (year >= _yearPickerStartYear && year <= _yearPickerEndYear)
        {
            if (IsYearOutOfMinAndMaxDate(year) is false) return year;

            year += step;
        }

        return null;
    }

    // Each toggle and each activation swaps one whole picker for another, taking the element that was
    // activated out of the DOM with it, so the focus has to be handed over to the picker that takes its
    // place - otherwise it drops onto the body, outside the dialog that is still open.
    private void MoveFocusToTheVisiblePicker()
    {
        if (ShowDayPicker())
        {
            _focusedDate = GetFocusableDay();
            _focusAfterRender = true;
        }
        else if (MonthPickerIsVisible() && _showMonthPicker)
        {
            FocusMonthCell(GetFocusableMonth());
        }
        else if (MonthPickerIsVisible())
        {
            FocusYearCell(GetFocusableYear());
        }
        else if (ShowTimePicker)
        {
            // Nothing but the time picker is left on screen, so its start hour input is where the focus goes.
            _focusTimePickerAfterRender = true;
        }
    }

    // Escape dismisses the callout from anywhere inside it and hands the focus back to the input,
    // which is where the modal dialog pattern requires the focus to return.
    private async Task CloseCalloutAndRestoreFocus()
    {
        if (Standalone) return;
        if (IsOpen is false) return;

        await CloseCallout();

        // A refused close (a one-way bound IsOpen) leaves the callout open, so the focus stays in it.
        if (IsOpen) return;

        await InputElement.FocusSafelyAsync();
    }

    // Escape closes the callout from anywhere inside it, as the dialog pattern requires.
    private async Task HandleOnCalloutKeyDown(KeyboardEventArgs e)
    {
        if (Disabled) return;
        if (e.Key != "Escape") return;

        await CloseCalloutAndRestoreFocus();
    }

    private async Task HandleDayKeyDown(KeyboardEventArgs e, DateTime date)
    {
        if (Disabled) return;

        if (e.Key is "Escape")
        {
            await CloseCalloutAndRestoreFocus();
            return;
        }

        var isRtl = await IsRtlArrowAsync(_js, e.Key);

        DateTime? target = e.Key switch
        {
            "ArrowLeft" => FindEnabledDay(date, isRtl ? 1 : -1),
            "ArrowRight" => FindEnabledDay(date, isRtl ? -1 : 1),
            "ArrowUp" => FindEnabledDay(date, -7),
            "ArrowDown" => FindEnabledDay(date, 7),
            "Home" => FindEnabledDayTowards(GetStartOfWeek(date), date),
            "End" => FindEnabledDayTowards(GetStartOfWeek(date).AddDays(6), date),
            "PageUp" => FindEnabledDayTowards(e.ShiftKey ? _culture.DateTimeFormat.Calendar.AddYears(date, -1) : _culture.DateTimeFormat.Calendar.AddMonths(date, -1), date),
            "PageDown" => FindEnabledDayTowards(e.ShiftKey ? _culture.DateTimeFormat.Calendar.AddYears(date, 1) : _culture.DateTimeFormat.Calendar.AddMonths(date, 1), date),
            _ => null
        };

        if (target.HasValue is false) return;

        await MoveFocusToDay(target.Value);
    }

    private DateTime? FindEnabledDay(DateTime from, int stepDays)
    {
        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        var date = from;

        for (var i = 0; i < 366; i++)
        {
            date = date.AddDays(stepDays);

            // Only the calendar's own bounds end the walk. Days disabled by anything else
            // (MinRange, DisabledDates, IsDateDisabled, …) are skipped over instead.
            if (stepDays > 0 && maxDate.HasValue && date > GetDateTime(maxDate.Value)) return null;
            if (stepDays < 0 && minDate.HasValue && date < GetDateTime(minDate.Value)) return null;

            if (IsDayDisabled(date) is false) return date;
        }

        return null;
    }

    private DateTime? FindEnabledDayTowards(DateTime target, DateTime origin)
    {
        var step = target < origin ? 1 : -1;
        var date = target;

        while (date != origin)
        {
            if (IsDayDisabled(date) is false) return date;

            date = date.AddDays(step);
        }

        return null;
    }

    private bool IsRtl()
    {
        return BitCssClasses.IsRtl(Dir, _culture);
    }

    // The direction the picker knows it is laid out in: the one it was given, or the one its culture implies - and
    // null when it is the page's or the content's to say, which only the browser knows.
    internal override bool? ExplicitRtl => BitCssClasses.ExplicitRtl(Dir, _culture);


    private DateTime GetStartOfWeek(DateTime date)
    {
        var diff = ((int)date.DayOfWeek - (int)GetFirstDayOfWeek() + 7) % 7;

        return date.AddDays(-diff);
    }

    private async Task MoveFocusToDay(DateTime target)
    {
        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        if (IsInRenderedMonths(target) is false)
        {
            var year = _culture.DateTimeFormat.Calendar.GetYear(target);
            var month = _culture.DateTimeFormat.Calendar.GetMonth(target);

            // A target past the last rendered month only has to scroll far enough to become the last
            // one, so the months already on screen keep as much of their place as they can.
            var movingForward = (year, month).CompareTo((_currentYear, _currentMonth)) > 0;

            (_currentYear, _currentMonth) = movingForward
                                            ? AddMonths(year, month, -(_monthCount - 1))
                                            : (year, month);

            GenerateMonthData(_currentYear, _currentMonth);
        }

        _focusedDate = target;
        _focusAfterRender = true;

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private async Task NotifyMonthChange(int previousYear, int previousMonth)
    {
        if (previousYear == _currentYear && previousMonth == _currentMonth) return;
        if (OnMonthChange.HasDelegate is false) return;

        var date = _culture.DateTimeFormat.Calendar.ToDateTime(_currentYear, _currentMonth, 1, 0, 0, 0, 0);

        await OnMonthChange.InvokeAsync(new(date, _timeZone.GetUtcOffset(date)));
    }

    // Whether the days between the start picked and the day pointed at are shown as the range they would make, which is
    // the one thing the pointer over the days changes: the grid listens to it only then.
    private bool HasRangePreview => Disabled is false && ReadOnly is false && CurrentValue is { StartDate: not null, EndDate: null };

    private void HandleOnDayPointerEnter(DateTime date)
    {
        if (HasRangePreview is false || _hoveredDate == date || IsDayDisabled(date))
        {
            SkipEventRender();
            return;
        }

        _hoveredDate = date;
    }

    private void HandleOnDaysPointerLeave()
    {
        if (_hoveredDate is null)
        {
            SkipEventRender();
            return;
        }

        _hoveredDate = null;
    }

    // The prospective range shown while only the start date is picked: the day the pointer is over, or -
    // with no pointer in the grid - the day the arrow keys have moved the focus to, so a keyboard user is
    // shown the same range a pointer user is before committing to it.
    private bool IsInHoverRange(DateTime date)
    {
        // A picker that cannot be changed has no prospective range to show.
        if (HasRangePreview is false) return false;

        var previewDate = _hoveredDate ?? _focusedDate;

        if (previewDate.HasValue is false) return false;

        var startDate = GetDateTime(CurrentValue.StartDate.Value).Date;
        var hoveredDate = previewDate.Value.Date;

        return date.Date >= (startDate < hoveredDate ? startDate : hoveredDate) &&
               date.Date <= (startDate < hoveredDate ? hoveredDate : startDate);
    }

    private string GetSizeClass()
    {
        return BitCssClasses.Size(Size, "bit-dtrp");
    }

    private string GetColorClass()
    {
        return BitCssClasses.Color(Color, "bit-dtrp");
    }

    private bool IsMonthOutOfMinAndMaxDate(int month)
    {
        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        if (maxDate.HasValue)
        {
            var maxDateYear = _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(maxDate.Value));
            var maxDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(GetDateTime(maxDate.Value));

            if (_currentYear > maxDateYear || (_currentYear == maxDateYear && month > maxDateMonth)) return true;
        }

        if (minDate.HasValue)
        {
            var minDateYear = _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(minDate.Value));
            var minDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(GetDateTime(minDate.Value));

            if (_currentYear < minDateYear || (_currentYear == minDateYear && month < minDateMonth)) return true;
        }

        if (HasMaxRangeDayBounds())
        {
            var maxEndDate = GetMaxEndDay();
            var maxDateYear = _culture.DateTimeFormat.Calendar.GetYear(maxEndDate);
            var maxDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(maxEndDate);

            if (_currentYear > maxDateYear || (_currentYear == maxDateYear && month > maxDateMonth)) return true;

            var minEndDate = GetMinEndDay();
            var minDateYear = _culture.DateTimeFormat.Calendar.GetYear(minEndDate);
            var minDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(minEndDate);

            if (_currentYear < minDateYear || (_currentYear == minDateYear && month < minDateMonth)) return true;
        }

        return false;
    }

    private bool IsYearOutOfMinAndMaxDate(int year)
    {
        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        return (maxDate.HasValue && year > _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(maxDate.Value))) ||
               (minDate.HasValue && year < _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(minDate.Value))) ||
               (HasMaxRangeDayBounds() &&
                (year > _culture.DateTimeFormat.Calendar.GetYear(GetMaxEndDay()) || year < _culture.DateTimeFormat.Calendar.GetYear(GetMinEndDay())));
    }

    private void CheckCurrentCalendarMatchesCurrentValue()
    {
        if (CurrentValue is null) return;
        if (CurrentValue.StartDate.HasValue is false) return;

        // In the TimeZone the day cells are rendered in, like the selection they highlight.
        var currentValue = GetDateTime(CurrentValue.StartDate.Value);
        var currentValueYear = _culture.DateTimeFormat.Calendar.GetYear(currentValue);
        var currentValueMonth = _culture.DateTimeFormat.Calendar.GetMonth(currentValue);

        // Any of the rendered months showing the start date is enough, so the grid is only rebased
        // when the start date would otherwise be off screen.
        if (IsInRenderedMonths(currentValue.Date)) return;

        if (currentValueYear != _currentYear || currentValueMonth != _currentMonth)
        {
            _currentYear = currentValueYear;
            _currentMonth = currentValueMonth;
            GenerateMonthData(_currentYear, _currentMonth);
        }
    }

    private (string? style, string? klass) GetDayButtonCss(DateTime date, DateTime today, bool isInMonth)
    {
        // Most days have neither, so nothing is put together for them.
        string? klass = null;
        string? style = null;

        var isStartDaySelectedDate = IsStartDaySelectedDate(date);
        var isEndDaySelectedDate = IsEndDaySelectedDate(date);

        if (isStartDaySelectedDate)
        {
            klass += " bit-dtrp-dss";

            if (Classes?.StartDayButton is not null)
            {
                klass = $"{klass} {Classes?.StartDayButton}";
            }

            style = JoinStyles(style, Styles?.StartDayButton);

            if (Classes?.StartAndEndSelectionDays is not null)
            {
                klass = $"{klass} {Classes?.StartAndEndSelectionDays}";
            }

            style = JoinStyles(style, Styles?.StartAndEndSelectionDays);
        }

        if (isEndDaySelectedDate)
        {
            klass += " bit-dtrp-dse";

            if (Classes?.EndDayButton is not null)
            {
                klass = $"{klass} {Classes?.EndDayButton}";
            }

            style = JoinStyles(style, Styles?.EndDayButton);

            if (Classes?.StartAndEndSelectionDays is not null)
            {
                klass = $"{klass} {Classes?.StartAndEndSelectionDays}";
            }

            style = JoinStyles(style, Styles?.StartAndEndSelectionDays);

            if (IsEqualStartAndEndDaySelectedDate(date))
            {
                klass += " bit-dtrp-dsse";
            }
        }

        if (isStartDaySelectedDate is false && isEndDaySelectedDate is false && IsBetweenTwoSelectedDate(date))
        {
            klass += " bit-dtrp-dsb";

            if (Classes?.SelectedDayButtons is not null)
            {
                klass = $"{klass} {Classes?.SelectedDayButtons}";
            }

            style = JoinStyles(style, Styles?.SelectedDayButtons);
        }

        //Is in the prospective range being hovered
        if (isStartDaySelectedDate is false && IsInHoverRange(date))
        {
            klass += " bit-dtrp-dhr";

            if (Classes?.HoveredDayButtons is not null)
            {
                klass = $"{klass} {Classes?.HoveredDayButtons}";
            }

            style = JoinStyles(style, Styles?.HoveredDayButtons);
        }

        //Isn't in the month of its own grid
        if (isInMonth is false)
        {
            klass += " bit-dtrp-dbo";
        }

        //Is highlighted
        if (_highlightedDates.Contains(date.Date))
        {
            klass += " bit-dtrp-dhl";

            if (Classes?.HighlightedDayButton is not null)
            {
                klass = $"{klass} {Classes?.HighlightedDayButton}";
            }

            style = JoinStyles(style, Styles?.HighlightedDayButton);
        }

        //Is today
        if (HighlightToday && isInMonth && date == today.Date)
        {
            klass += " bit-dtrp-dtd";

            if (Classes?.TodayDayButton is not null)
            {
                klass = $"{klass} {Classes?.TodayDayButton}";
            }

            style = JoinStyles(style, Styles?.TodayDayButton);
        }

        var customClass = GetDayClass?.Invoke(GetDateTimeOfDayCell(date));
        if (customClass.HasValue())
        {
            klass = $"{klass} {customClass}";
        }

        // The style of every day comes last so it wins over the state specific ones, and it goes
        // through the same appender so it is separated from them by a semicolon.
        style = JoinStyles(style, Styles?.DayButton);

        return (style, klass);
    }

    private string GetMonthCellCssClass(int monthIndex, int todayYear, int todayMonth)
    {
        var className = new StringBuilder();
        if (HighlightCurrentMonth && todayMonth == monthIndex && todayYear == _currentYear)
        {
            className.Append(" bit-dtrp-pcm");
        }

        if (HighlightSelectedMonth && _currentMonth == monthIndex)
        {
            className.Append(" bit-dtrp-psm");
        }

        return className.ToString();
    }

    private DateTimeOffset GetDateTimeOfDayCell(DateTime date)
    {
        return new(date, _timeZone.GetUtcOffset(date));
    }

    private DateTimeOffset GetDateTimeOfMonthCell(int monthIndex)
    {
        var date = _culture.DateTimeFormat.Calendar.ToDateTime(_currentYear, monthIndex, 1, 0, 0, 0, 0);
        return new(date, _timeZone.GetUtcOffset(date));
    }

    private bool IsBetweenTwoSelectedDate(DateTime date)
    {
        if (CurrentValue is null) return false;
        if (CurrentValue.StartDate.HasValue is false ||
            CurrentValue.EndDate.HasValue is false) return false;

        return date >= GetDateTime(CurrentValue.StartDate.Value).Date &&
               date <= GetDateTime(CurrentValue.EndDate.Value).Date;
    }

    private bool IsStartDaySelectedDate(DateTime date)
    {
        if (CurrentValue is null) return false;
        if (CurrentValue.StartDate.HasValue is false) return false;

        return date == GetDateTime(CurrentValue.StartDate.Value).Date;
    }

    private bool IsEndDaySelectedDate(DateTime date)
    {
        if (CurrentValue is null) return false;
        if (CurrentValue.EndDate.HasValue is false) return false;

        return date == GetDateTime(CurrentValue.EndDate.Value).Date;
    }

    private bool IsEqualStartAndEndDaySelectedDate(DateTime date)
    {
        if (CurrentValue is null) return false;
        if (CurrentValue.StartDate.HasValue is false || CurrentValue.EndDate.HasValue is false) return false;

        var endDate = GetDateTime(CurrentValue.EndDate.Value).Date;

        return GetDateTime(CurrentValue.StartDate.Value).Date == endDate && date == endDate;
    }

    private void UpdateTime(bool endTimeChanged = false)
    {
        // An end time set before its end day is picked waits for that day, rather than being put back to the
        // starting one by the next change of the value (see OnSetParameters).
        if (endTimeChanged && CurrentValue?.EndDate.HasValue is not true)
        {
            _endTimeChosen = true;
        }

        if (CurrentValue is null) return;
        if (CurrentValue.StartDate.HasValue is false && CurrentValue.EndDate.HasValue is false) return;

        var isEndGreaterInOneDayRange = CurrentValue.StartDate.HasValue &&
                                        CurrentValue.EndDate.HasValue &&
                                        CurrentValue.StartDate!.Value.Date == CurrentValue.EndDate!.Value.Date &&
                                        new TimeSpan(_startTimeHour, _startTimeMinute, 0) > new TimeSpan(_endTimeHour, _endTimeMinute, 0);

        if (isEndGreaterInOneDayRange)
        {
            _startTimeHour = _endTimeHour;
            _startTimeMinute = _endTimeMinute;
        }

        CurrentValue = new BitDateRangePickerValue
        {
            StartDate = GetDateTimeOffset(CurrentValue.StartDate, _startTimeHour, _startTimeMinute),
            EndDate = GetDateTimeOffset(CurrentValue.EndDate, _endTimeHour, _endTimeMinute)
        };
    }

    private DateTimeOffset? GetDateTimeOffset(DateTimeOffset? date, int hour, int minute)
    {
        if (date.HasValue is false) return null;

        var dateTime = GetDateTime(date.Value);
        var year = _culture.DateTimeFormat.Calendar.GetYear(dateTime);
        var month = _culture.DateTimeFormat.Calendar.GetMonth(dateTime);
        var day = _culture.DateTimeFormat.Calendar.GetDayOfMonth(dateTime);

        var resultDate = _culture.DateTimeFormat.Calendar.ToDateTime(year, month, day, hour, minute, 0, 0);
        return new(resultDate, _timeZone.GetUtcOffset(resultDate));
    }

    private DateTime GetDateTime(DateTimeOffset dateTimeOffset)
    {
        return _dayCells.ToZone(dateTimeOffset, _timeZone);
    }

    // The native number input already answers the arrow keys, but it steps by one and knows nothing of
    // HourStep/MinuteStep, so the paging keys drive the component's own stepping instead.
    private async Task HandleOnTimeInputKeyDown(KeyboardEventArgs e, bool isHour, bool isStartTime)
    {
        if (Disabled || ReadOnly) return;

        if (e.Key is not ("PageUp" or "PageDown")) return;

        await ChangeTime(e.Key is "PageUp", isHour, isStartTime);
    }

    private void HandleOnAmClick(bool isStartTime)
    {
        if (ReadOnly) return;
        if (Disabled) return;

        if (isStartTime)
        {
            _startTimeHour %= 12;  // "12:-- am" is "00:--" in 24h
        }
        else
        {
            _endTimeHour %= 12;  // "12:-- am" is "00:--" in 24h
        }

        UpdateTime(endTimeChanged: isStartTime is false);
    }

    private void HandleOnPmClick(bool isStartTime)
    {
        if (ReadOnly) return;
        if (Disabled) return;

        if (isStartTime)
        {
            if (_startTimeHour <= 12) // "12:-- pm" is "12:--" in 24h
            {
                _startTimeHour += 12;
            }

            _startTimeHour %= 24;
        }
        else
        {
            if (_endTimeHour <= 12) // "12:-- pm" is "12:--" in 24h
            {
                _endTimeHour += 12;
            }

            _endTimeHour %= 24;
        }

        UpdateTime(endTimeChanged: isStartTime is false);
    }

    // Reflects the hour the time picker is currently showing, so the AM/PM pair stays in sync with
    // the inputs even before a date is picked and the value is still null.
    private bool IsAm(int hour)
    {
        return hour is >= 0 and < 12; // am is 00:00 to 11:59
    }

    private async Task HandleOnPointerDown(bool isNext, bool isHour, bool isStartTime)
    {
        if (ReadOnly) return;
        if (Disabled) return;

        // Recorded before the step is taken, so a release handled while the step is pending keeps the hold
        // below from starting (see BitSpinPress).
        _spinPress.Press();

        await ChangeTime(isNext, isHour, isStartTime);

        if (IsDisposed) return;

        _spinPress.Hold(ContinuousSpinDelay,
                        token => InvokeAsync(() => ContinuousChangeTime(isNext, isHour, isStartTime, token)));
    }

    // A press of a spin button that came from the keyboard rather than from a pointer: Enter and the space bar fire a
    // click and no pointer event at all, so without this the buttons would be reachable by keyboard and do nothing. A
    // click that follows a real press carries the number of that press in its detail, which is what tells the two
    // apart - and keeps a pointer press from stepping the time twice.
    private async Task HandleOnSpinClick(MouseEventArgs e, bool isNext, bool isHour, bool isStartTime)
    {
        if (e.Detail != 0) return;
        if (ReadOnly) return;
        if (Disabled) return;

        await ChangeTime(isNext, isHour, isStartTime);
    }

    // A loop rather than a call that ends in another one of itself: a button held for a few seconds is
    // hundreds of ticks, and every one of them would otherwise leave a frame of its own alive until the whole
    // chain unwinds at the end of the press.
    private async Task ContinuousChangeTime(bool isNext, bool isHour, bool isStartTime, CancellationToken token)
    {
        while (token.IsCancellationRequested is false && IsDisposed is false)
        {
            var partBeforeStep = GetTimePart(isHour, isStartTime);

            await ChangeTime(isNext, isHour, isStartTime);

            if (token.IsCancellationRequested || IsDisposed) return;

            // A tick that moved nothing will not move anything on the next one either - a step of a whole
            // range leaves a single value on the grid - so the held button has run out of room. Without this
            // it would spend the rest of the press re-rendering a value that never changes again.
            if (GetTimePart(isHour, isStartTime) == partBeforeStep) return;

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

    private int GetTimePart(bool isHour, bool isStartTime)
    {
        if (isStartTime) return isHour ? _startTimeHour : _startTimeMinute;

        return isHour ? _endTimeHour : _endTimeMinute;
    }

    private async Task ChangeTime(bool isNext, bool isHour, bool isStartTime)
    {
        if (isHour)
        {
            ChangeHour(isNext, isStartTime);
        }
        else
        {
            ChangeMinute(isNext, isStartTime);
        }
    }

    // The press is over and nothing on screen says so, so the event renders nothing: every pass of the pointer over a
    // spin button ends here.
    private void HandleOnPointerUpOrOut()
    {
        SkipEventRender();

        _spinPress.Release();
    }

    private void ChangeHour(bool isNext, bool isStartTime)
    {
        if (isStartTime)
        {
            _startTimeHour = ChangeHour(_startTimeHour, isNext);
        }
        else
        {
            _endTimeHour = ChangeHour(_endTimeHour, isNext);
        }

        UpdateTime(endTimeChanged: isStartTime is false);
    }

    // The step lays a grid over the day rather than adding itself to whatever the hour happens to be, so every
    // hour the buttons produce is a multiple of it - a bound value between two grid points moves onto the next
    // one, and a step that does not divide the day wraps to the top of the grid instead of drifting off it.
    private int ChangeHour(int hour, bool isNext)
    {
        return BitTimeSteps.StepToAllowed(hour, isNext, 24, h => BitTimeSteps.IsOnGrid(h, HourStep, 0, 24)) ?? hour;
    }

    private void ChangeMinute(bool isNext, bool isStartTime)
    {
        if (isStartTime)
        {
            _startTimeMinute = ChangeMinute(_startTimeMinute, isNext);
        }
        else
        {
            _endTimeMinute = ChangeMinute(_endTimeMinute, isNext);
        }

        UpdateTime(endTimeChanged: isStartTime is false);
    }

    /// <inheritdoc cref="ChangeHour(int, bool)"/>
    private int ChangeMinute(int minute, bool isNext)
    {
        return BitTimeSteps.StepToAllowed(minute, isNext, 60, m => BitTimeSteps.IsOnGrid(m, MinuteStep, 0, 60)) ?? minute;
    }

    private bool ShowDayPicker()
    {
        if (ShowMonthPicker is false)
        {
            return _showTimePickerAsOverlayInternal is false || _isTimePickerOverlayOnTop is false;
        }

        if (ShowTimePicker)
        {
            if (ShowTimePickerAsOverlay)
            {
                return _showMonthPickerAsOverlayInternal is false ||
                       (_showMonthPickerAsOverlayInternal &&
                        _isMonthPickerOverlayOnTop is false &&
                        _isTimePickerOverlayOnTop is false);
            }
            else
            {
                return _showMonthPickerAsOverlayInternal &&
                       _isMonthPickerOverlayOnTop is false &&
                       (_showTimePickerAsOverlayInternal is false ||
                        _isMonthPickerOverlayOnTop is false &&
                        _isTimePickerOverlayOnTop is false);
            }
        }
        else
        {
            return _showMonthPickerAsOverlayInternal is false ||
                   (_showMonthPickerAsOverlayInternal && _isMonthPickerOverlayOnTop is false);
        }
    }

    private bool MonthPickerIsVisible()
    {
        if (ShowMonthPicker is false) return false;

        if (ShowTimePicker)
        {
            if (ShowTimePickerAsOverlay)
            {
                return (_showMonthPickerAsOverlayInternal is false ||
                        (_showMonthPickerAsOverlayInternal && _isMonthPickerOverlayOnTop)) &&
                       _isTimePickerOverlayOnTop is false;
            }
            else
            {
                return (_showMonthPickerAsOverlayInternal && _isMonthPickerOverlayOnTop) ||
                       (_showTimePickerAsOverlayInternal && _isMonthPickerOverlayOnTop && _isTimePickerOverlayOnTop is false);
            }
        }
        else
        {
            return _showMonthPickerAsOverlayInternal is false || (_showMonthPickerAsOverlayInternal && _isMonthPickerOverlayOnTop);
        }
    }

    private bool CanChangeTime(int? startTimeHour = null, int? startTimeMinute = null, int? endTimeHour = null, int? endTimeMinute = null)
    {
        if (MaxRange.HasValue is false) return true;

        var startTime = new TimeSpan(startTimeHour ?? _startTimeHour, startTimeMinute ?? _startTimeMinute, 0);
        var endTime = new TimeSpan(endTimeHour ?? _endTimeHour, endTimeMinute ?? _endTimeMinute, 0);
        var currentValueHasValue = CurrentValue?.StartDate is not null && CurrentValue.EndDate.HasValue;

        if (currentValueHasValue && CurrentValue!.StartDate!.Value.Date == CurrentValue.EndDate!.Value.Date && startTime > endTime)
        {
            return false;
        }

        if (currentValueHasValue)
        {
            var startDate = ChangeTimeInDateTimeOffset(CurrentValue!.StartDate!.Value, startTimeHour, startTimeMinute);
            var endDate = ChangeTimeInDateTimeOffset(CurrentValue!.EndDate!.Value, endTimeHour, endTimeMinute);

            // The span the proposed times would produce is what MaxRange bounds, so it is judged
            // directly instead of against bounds anchored on the current start date, which a series
            // of small changes could walk past.
            return startDate <= endDate && endDate - startDate <= MaxRange.Value;
        }

        // While the dates of the range are not picked yet, only a sub-day MaxRange can be violated
        // by the times alone: with a whole day available the times always fit inside it.
        if (MaxRange.Value.TotalHours >= 24) return true;

        var maxRangeTotalMinutes = new TimeSpan(MaxRange.Value.Hours, MaxRange.Value.Minutes, MaxRange.Value.Seconds).TotalMinutes;

        // A span of exactly MaxRange is still within it, matching the boundary the spinner buttons enforce.
        return maxRangeTotalMinutes >= Math.Abs((startTime - endTime).TotalMinutes);
    }

    private DateTimeOffset ChangeTimeInDateTimeOffset(DateTimeOffset dateTime, int? hour, int? minute)
    {
        return new DateTimeOffset(dateTime.Year,
                                  dateTime.Month,
                                  dateTime.Day,
                                  hour ?? dateTime.Hour,
                                  minute ?? dateTime.Minute,
                                  dateTime.Second,
                                  dateTime.Offset);
    }

    private bool IsIncreaseOrDecreaseButtonDisabled(bool isNext, bool isHour, bool isStartTime)
    {
        if (Disabled) return true;
        if (MaxRange.HasValue is false) return false;

        var startTimeHour = _startTimeHour;
        var endTimeHour = _endTimeHour;
        var startTimeMinute = _startTimeMinute;
        var endTimeMinute = _endTimeMinute;
        if (isHour)
        {
            if (isStartTime)
            {
                startTimeHour = ChangeHour(startTimeHour, isNext);
            }
            else
            {
                endTimeHour = ChangeHour(endTimeHour, isNext);
            }
        }
        else
        {
            if (isStartTime)
            {
                startTimeMinute = ChangeMinute(startTimeMinute, isNext);
            }
            else
            {
                endTimeMinute = ChangeMinute(endTimeMinute, isNext);
            }
        }

        return IsButtonDisabled(startTimeHour, startTimeMinute, endTimeHour, endTimeMinute);
    }

    private bool IsAmPmButtonDisabled(bool isAm, bool isStartTime)
    {
        if (MaxRange.HasValue is false) return false;

        var startTimeHour = _startTimeHour;
        var endTimeHour = _endTimeHour;

        if (isStartTime)
        {
            if (isAm)
            {
                startTimeHour %= 12;  // "12:-- am" is "00:--" in 24h
            }
            else
            {
                if (startTimeHour <= 12) // "12:-- pm" is "12:--" in 24h
                {
                    startTimeHour += 12;
                }

                startTimeHour %= 24;
            }
        }
        else
        {
            if (isAm)
            {
                endTimeHour %= 12;  // "12:-- am" is "00:--" in 24h
            }
            else
            {
                if (endTimeHour <= 12) // "12:-- pm" is "12:--" in 24h
                {
                    endTimeHour += 12;
                }

                endTimeHour %= 24;
            }
        }

        return IsButtonDisabled(startTimeHour, _startTimeMinute, endTimeHour, _endTimeMinute);
    }

    private bool IsButtonDisabled(int startTimeHour, int startTimeMinute, int endTimeHour, int endTimeMinute)
    {
        if (MaxRange.HasValue is false) return false;

        var startTime = new TimeSpan(startTimeHour, startTimeMinute, 0);
        var endTime = new TimeSpan(endTimeHour, endTimeMinute, 0);

        if (CurrentValue?.StartDate is not null && CurrentValue.EndDate.HasValue)
        {
            var startDate = ChangeTimeInDateTimeOffset(CurrentValue!.StartDate!.Value, startTimeHour, startTimeMinute);
            var endDate = ChangeTimeInDateTimeOffset(CurrentValue!.EndDate!.Value, endTimeHour, endTimeMinute);
            if (startDate > endDate)
            {
                return true;
            }

            // The span the proposed times would produce is what MaxRange bounds, so it is judged
            // directly instead of against bounds anchored on the current start date, which a series
            // of small changes could walk past.
            return endDate - startDate > MaxRange.Value;
        }

        // While the dates of the range are not picked yet, only a sub-day MaxRange can be violated
        // by the times alone: with a whole day available the times always fit inside it.
        if (MaxRange.Value.TotalHours >= 24) return false;

        var maxRangeTotalMinutes = new TimeSpan(MaxRange.Value.Hours, MaxRange.Value.Minutes, MaxRange.Value.Seconds).TotalMinutes;
        return maxRangeTotalMinutes < Math.Abs((startTime - endTime).TotalMinutes);
    }

    // The instant the range may reach, which is what an end date picked past it is clamped back to.
    private DateTime GetMaxEndDate(DateTimeOffset? startDate = null)
    {
        return (startDate ?? CurrentValue!.StartDate!.Value).DateTime.AddDays(MaxRange!.Value.TotalDays);
    }

    // The last and the first DAY the range is allowed to end on, which is what the day grid, the month and
    // year grids and the navigation buttons are bounded by. Whole days rather than the instants above: a
    // day is picked at midnight, so measuring it against an instant a few hours into the day would disable
    // the very day the range started on - and a MaxRange shorter than a day would then have no day left to
    // end on at all, while the hours inside that day are the time picker's to enforce. The day is the one
    // the reachable instant falls on, not the start's day plus the whole days of MaxRange: a MaxRange of
    // 1.5 days from 20:00 reaches 08:00 two days later, so that second day must stay pickable.
    private DateTime GetMaxEndDay()
    {
        return GetDateTime(CurrentValue!.StartDate!.Value).AddDays(MaxRange!.Value.TotalDays).Date;
    }

    /// <inheritdoc cref="GetMaxEndDay"/>
    private DateTime GetMinEndDay()
    {
        return GetDateTime(CurrentValue!.StartDate!.Value).AddDays(-MaxRange!.Value.TotalDays).Date;
    }

    // Whether the day the range can end on is bounded at all right now: only while a start date is picked
    // and the end date is still to come does MaxRange have a second end to keep within reach of the first.
    private bool HasMaxRangeDayBounds()
    {
        return MaxRange.HasValue && CurrentValue?.StartDate is not null && CurrentValue.EndDate.HasValue is false;
    }

    private void ResetPickersState()
    {
        // A callout is fitted to the viewport as it opens; a standalone picker folds by the width of its container.
        var isTooNarrow = Standalone && _isTooNarrow;

        _hoveredDate = null;
        _showMonthPicker = true;
        _isMonthPickerOverlayOnTop = false;
        _showMonthPickerAsOverlayInternal = ShowMonthPicker && (ShowMonthPickerAsOverlay || isTooNarrow);
        _isTimePickerOverlayOnTop = false;
        _showTimePickerAsOverlayInternal = ShowTimePickerAsOverlay || isTooNarrow;

        // The month picker always gives way to a time picker shown beside the days of a standalone picker.
        if (Standalone &&
            _showMonthPickerAsOverlayInternal is false &&
            _showTimePickerAsOverlayInternal is false &&
            ShowTimePicker && ShowMonthPicker)
        {
            _showMonthPickerAsOverlayInternal = true;
        }
    }

    // A standalone picker stays on screen while its value, its parameters and its container change, so a time picker the
    // user has opened over the days is left open: every step of the time in it is a change of the value.
    private void ResetPickersStateOfStandalone()
    {
        var isTimePickerOnTop = _isTimePickerOverlayOnTop;

        ResetPickersState();

        _isTimePickerOverlayOnTop = isTimePickerOnTop && _showTimePickerAsOverlayInternal && ShowTimePicker;
    }

    private async Task<bool> ToggleCallout()
    {
        if (Standalone) return false;
        if (Disabled || IsDisposed) return false;
        if (_dotnetObj is null) return false;

        // The callout is shown and placed around the grids, which a closed picker leaves out of its markup, so an opening
        // waits for the render that puts them back in.
        if (IsOpen)
        {
            await _calloutContent.RenderAsync(StateHasChanged);

            if (IsDisposed) return false;
        }

        return await _js.BitCalloutToggleCallout(
            dotnetObj: _dotnetObj,
            componentId: _DateRangePickerId,
            component: null,
            calloutId: _calloutId,
            callout: null,
            overlayId: _overlayId,
            isCalloutOpen: IsOpen,
            responsiveMode: Responsive ? BitResponsiveMode.Top : BitResponsiveMode.None,
            dropDirection: DropDirection,
            // The same direction the callout renders in (bit-dtrp-rtl covers the culture-implied RTL
            // as well), so the positioning matches the layout; one only the page or the content decides is
            // read off the picker.
            isRtl: ExplicitRtl,
            scrollContainerId: "",
            scrollOffset: 0,
            headerId: CalloutHeaderTemplate is not null ? _headerId : "",
            footerId: ShowActionButtons()
                      ? _actionsId
                      : (CalloutFooterTemplate is not null ? _footerId : ""),
            setCalloutWidth: false,
            fixedCalloutWidth: false,
            maxWindowWidth: 0,
            // A floating callout is a modal dialog: the tab order is held inside it, and the focus moving on from
            // both the field and the callout - a Tab or Shift+Tab from a field that keeps the focus while it is
            // open - dismisses it rather than leaving it open behind its overlay.
            trapFocus: true,
            dismissOnFocusLeave: true,
            rootId: _Id);
    }

    // The presets panel and every extra month widen the callout, so the threshold that decides
    // whether the pickers have to collapse into overlays has to account for them.
    private int GetMaxWidth(int? monthCount = null)
    {
        // The cells of a small calendar are narrower and those of a large one wider, so the threshold
        // that decides whether the pickers have to collapse into overlays moves with the size.
        var scale = Size switch
        {
            BitSize.Small => 0.9,
            BitSize.Large => 1.15,
            _ => 1
        };

        var width = (int)((MAX_WIDTH + (((monthCount ?? _monthCount) - 1) * MONTH_WIDTH)) * scale);

        return Presets is not null && Presets.Any() ? width + PRESETS_WIDTH : width;
    }

    // What decides how wide the panes of a standalone picker are side by side, or null where there is nothing to fold
    // away: a picker with a callout is fitted to the viewport as it opens (PrepareCalloutForOpen), and one whose month and
    // time pickers are overlays already, or are not there, has a single pane.
    private (BitSize?, BitTimeFormat, string, int, bool, bool, bool, bool)? GetLayoutToWatch()
    {
        if (Standalone is false) return null;

        var canFold = (ShowMonthPicker && ShowMonthPickerAsOverlay is false) ||
                      (ShowTimePicker && ShowTimePickerAsOverlay is false);
        if (canFold is false) return null;

        // Of a month picker and a time picker shown beside the days, the time picker is the one that is there.
        return (Size, TimeFormat, _culture.Name, _monthCount, ShowWeekNumbers, ShowMonthPicker, ShowTimePicker && ShowTimePickerAsOverlay is false, Presets is not null && Presets.Any());
    }

    // The room a standalone picker has is that of its container, and the width of its panes that of their content, which
    // only the browser knows, so the script measures the two and watches them.
    private async Task WatchWidth()
    {
        if (_dotnetObj is null || IsDisposing) return;

        var layout = GetLayoutToWatch();
        if (layout == _watchedLayout && _isWatchLost is false) return;

        // The panes are measured side by side, so a folded picker of a new layout is laid out that way first, and the
        // render of it comes back here.
        if (_isTooNarrow && layout is not null)
        {
            SetIsTooNarrow(false);
            return;
        }

        _watchedLayout = layout;
        _isWatchLost = false;

        try
        {
            SetIsTooNarrow(await _js.BitCalendarsWatchWidth(_calloutId, _dotnetObj, layout is not null));
        }
        catch (Exception ex) when (ex is JSDisconnectedException or OperationCanceledException)
        {
            // The connection dropped, or the call was not answered in time: the script may or may not have got it.
            _isWatchLost = true;
        }
    }

    private void SetIsTooNarrow(bool isTooNarrow, bool isFocusInSidePane = false)
    {
        if (IsDisposing || _isTooNarrow == isTooNarrow) return;

        _isTooNarrow = isTooNarrow;

        if (Standalone is false) return;

        var showMonthPicker = _showMonthPicker;
        var isMonthPickerOnTop = _isMonthPickerOverlayOnTop;

        ResetPickersStateOfStandalone();

        // Beside a time picker the month picker takes the place of the days at every width, so it is left open there, and
        // on the grid it shows.
        if (isMonthPickerOnTop && ShowMonthPicker && ShowTimePicker && ShowTimePickerAsOverlay is false)
        {
            _isMonthPickerOverlayOnTop = true;
        }

        _showMonthPicker = showMonthPicker || MonthPickerIsVisible() is false;

        // Folding takes the month and time pickers out of the DOM, and the focus with them if it is in one.
        if (isTooNarrow && isFocusInSidePane)
        {
            MoveFocusToTheVisiblePicker();
        }

        StateHasChanged();
    }

    private string GetCalloutCssClasses()
    {
        // The callout is rendered outside of the root element (and is relocated to the body while it is
        // open), so the custom properties of an explicit color and size have to be declared on it as well -
        // nothing the root's own bit-dtrp-* classes declare cascades down to it.
        List<string> classes = ["bit-dtrp-cal"];

        classes.AddIfHasValue(GetColorClass());
        classes.AddIfHasValue(GetSizeClass());

        if (Disabled)
        {
            // The callout renders outside of the root element, so it needs the disabled marker of its own.
            classes.Add("bit-dis");
        }

        if (Standalone)
        {
            classes.Add("bit-dtrp-sta");
        }

        if (ReadOnly)
        {
            // The callout is rendered outside of the root element, so it needs its own read-only marker to
            // stop the days, the presets and the time buttons from advertising a change that is ignored.
            classes.Add("bit-dtrp-rol");
        }

        if (Classes?.Callout is not null)
        {
            classes.Add(Classes.Callout);
        }

        // The responsive class hides the callout off the top of a small screen until the JS that opens it slides
        // it in. A standalone picker never goes through that - it has no callout to open - so carrying the class
        // would leave the calendar out of sight, out of the accessibility tree and out of the tab order on a
        // narrow viewport.
        if (Responsive && Standalone is false)
        {
            classes.Add("bit-dtrp-res");
        }

        if (IsRtl())
        {
            classes.Add("bit-dtrp-rtl");
        }

        return string.Join(' ', classes).Trim();
    }

    private bool HasErrorMessage => ErrorMessage.HasValue() || ErrorMessageTemplate is not null;

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app
    // has no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && HasErrorMessage is false ? FieldValidationMessage : null;

    // Whether the error line under the field is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => HasErrorMessage || ShownValidationMessage is not null;

    // A rejection the app decided on its own, which the EditContext knows nothing about. A message is one:
    // a field that says what is wrong with its range is a field saying the range is wrong.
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

    // The element the rejection is described by: a label stands in for a template on focus as well, which may
    // well be a bare icon with no text to describe the field with at all. The forced state's label gives way to a
    // message of the EditContext on screen, which is the text the reader can see.
    private string? ErrorDescriptionId => HasErrorAriaLabel && (HasErrorMessage || ShownValidationMessage is null) ? _errorLabelId
                                          : HasErrorLine ? _errorId
                                          : null;

    // What is wrong with the range first, then whatever description the app splatted onto the input itself,
    // which is carried over rather than replaced: aria-describedby is a space separated list of IDREFs.
    private string? GetInputDescribedBy()
    {
        return JoinTokenLists(
            ErrorDescriptionId,
            GetSplattedInputAttribute("aria-describedby"));
    }

    // The callout and the overlay are rendered outside the root element and relocated to the body while the
    // callout is open; Callouts.ts carries what the root and its ancestors declare into them (a public
    // --bit-DateRangePicker-* variable set on an ancestor or through its class, in Style or in Styles.Root), so it
    // reaches them like any inherited value. The display is written here rather than in the stylesheet because
    // it is what the component toggles the layer with.
    private string GetOverlayStyles()
    {
        return $"display:{(IsOpen ? "block" : "none")};{Styles?.Overlay}";
    }

    // The public custom properties of the component, which are what its stylesheet reads with a fallback.
    private readonly BitPublicCssVariables _standaloneCssVariables = new("--bit-DateRangePicker-");

    // A standalone calendar is never opened as a callout, so it is never relocated either, and the chain Callouts.ts
    // carries the root's declarations through is never built for it: it stays where it is rendered, a sibling of
    // the root. What an ancestor declares still reaches it, as it shares the root's ancestors, but what the Style of
    // the instance and Styles.Root declare does not, so their public --bit-DateRangePicker-* declarations are copied
    // onto the calendar by hand - ahead of its own style, which therefore still wins.
    private string? GetStandaloneStyles(string? style)
    {
        return Standalone ? _standaloneCssVariables.Prepend(Style, Styles?.Root, style) : style;
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await base.DisposeAsync(disposing);

        _spinPress.Dispose();
        _calloutContent.Release();
        OnValueChanged -= HandleOnValueChanged;

        // Disposed only once the callout and the swipe listeners are gone: until then a pointer event still reaches
        // OnStart, OnMove, OnEnd or OnClose through the reference.
        await _dotnetObj.DisposeAfterAsync(async () =>
        {
            await _js.BitCalendarsDispose(_calloutId);
            await _js.BitCalloutClearCallout(_calloutId);
            await _js.BitSwipesDispose(_calloutId);
        });
        _dotnetObj = null;
    }



    // The callout finds the root by its id (rootId) to carry its variables and theme to the popup.
    internal override bool _NeedsRootId => true;
}
