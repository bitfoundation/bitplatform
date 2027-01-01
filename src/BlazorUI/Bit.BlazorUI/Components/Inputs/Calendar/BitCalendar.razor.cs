using System.Text;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// BitCalendar is a fully-featured inline calendar for browsing and selecting a single date, or a date and time when the built-in time picker is enabled.
/// It offers day, month and year grids - each of them operated with the arrow keys the way the WAI-ARIA grid pattern prescribes - day events with a details
/// dialog, flexible day/week rules, header and footer slots, three sizes, and any culture and time zone, including the non-Gregorian ones.
/// </summary>
public partial class BitCalendar : BitInputBase<DateTimeOffset?>
{
    private const int DEFAULT_WEEK_COUNT = 6;
    private const int DEFAULT_DAY_COUNT_PER_WEEK = 7;
    private const int MAX_MONTH_COUNT = 3;



    private int _currentYear;
    private int _currentMonth;
    private int _monthCount = 1;
    private bool _showYearPicker;
    private bool _showTimePicker;
    private bool _showMonthPicker;
    private bool _showEventModal;
    private DateTime? _focusedDate;
    private int? _focusedYearCell;
    private int? _focusedMonthCell;
    private string? _focusElementIdAfterRender;
    private bool _focusTimePickerAfterRender;
    private bool _eventModalFocusTrapped;
    private bool _eventModalFocusStored;
    private DateOnly _eventModalDate;
    private HashSet<DateTime> _disabledDates = [];
    private HashSet<DateTime> _highlightedDates = [];
    private HashSet<DayOfWeek> _disabledDaysOfWeek = [];
    private Dictionary<DateOnly, List<BitCalendarEvent>> _eventsByDate = [];
    private int _yearPickerEndYear;
    private int _yearPickerStartYear;
    private ElementReference _inputTimeHourRef = default!;
    private TimeZoneInfo _timeZone = TimeZoneInfo.Local;
    private CultureInfo _culture = CultureInfo.CurrentUICulture;
    private readonly BitDayCells _dayCells = new();
    private readonly BitSpinPress _spinPress = new();

    // One grid, one title and one (year, month) pair per rendered month: a calendar showing a quarter at a
    // time is the same day picker three times over, and everything each of them draws is read out of these
    // by the index of its pane. The first of them is the month the navigation, the month picker and the
    // year picker all work on - the rest follow it.
    private string[] _monthTitles = [string.Empty];
    private (int Year, int Month)[] _monthsOfView = [default];
    private DateTime?[][,] _daysOfMonths = [new DateTime?[DEFAULT_WEEK_COUNT, DEFAULT_DAY_COUNT_PER_WEEK]];

    // The parts of the event dialog that have to name one another: the surface the focus is trapped in and
    // restored from, and the heading it takes its accessible name from.
    private string _eventDialogId => $"{_Id}-event-dialog";
    private string _eventDialogTitleId => $"{_Id}-event-dialog-title";
    // The hidden text that describes the days grid of a Required calendar as required.
    private string _RequiredId => $"{_Id}-required";
    private string _ErrorId => $"{_Id}-error";
    private string _ErrorLabelId => $"{_Id}-error-label";
    private bool _hasLiveRegion;



    private int _hour;
    private int _hourBeforeInput;
    private int? _hourBeforeEdit; // null once the edit is committed
    private int _hourView
    {
        get
        {
            if (TimeFormat == BitTimeFormat.TwelveHours)
            {
                if (_hour > 12)
                {
                    return _hour - 12;
                }

                if (_hour == 0)
                {
                    return 12;
                }
            }

            return _hour;
        }
        set
        {
            if (Disabled || ReadOnly) return;

            _hourBeforeInput = _hour;
            _hourBeforeEdit ??= _hour;

            // The field is bound on every keystroke, so what lands here is whatever has been typed so far -
            // the first digit of a two-digit hour among it. It is only brought into the day here; the
            // HourStep grid is laid over it once the field is committed (HandleOnTimeInputChange), which is
            // what lets 12 be typed into a picker whose step is 3.
            if (TimeFormat == BitTimeFormat.TwelveHours)
            {
                // A value typed into the hour is an hour of the clock face (1-12), so it lands in the half of
                // the day the picker is already on: typing 5 into an afternoon time means 17:00, not a silent
                // flip to the morning - which half the time is in is what the AM/PM pair is there to change.
                // Both 12 and 0 mean the top of the clock, which is hour zero of the half.
                _hour = BitTimeSteps.Wrap(value, 12) + (_hour >= 12 ? 12 : 0);
            }
            else
            {
                _hour = Math.Clamp(value, 0, 23);
            }

            UpdateTime();
        }
    }

    private int _minute;
    private int _minuteBeforeInput;
    private int? _minuteBeforeEdit; // null once the edit is committed
    private int _minuteView
    {
        get => _minute;
        set
        {
            if (Disabled || ReadOnly) return;

            // Brought into the hour here and held to the MinuteStep grid on commit, for the same reason the
            // hour above is.
            _minuteBeforeInput = _minute;
            _minuteBeforeEdit ??= _minute;
            _minute = Math.Clamp(value, 0, 59);

            UpdateTime();
        }
    }



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the calendar component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple calendar components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitCalendarParams.ParamName)]
    public BitCalendarParams? CascadingParameters { get; set; }



    /// <summary>
    /// Whether selecting the already selected day deselects it, clearing the value.
    /// </summary>
    [Parameter] public bool AllowDeselect { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitCalendar component.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitCalendarClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the calendar that applies to the today day button, the highlighted current month,
    /// the selected AM/PM button, and the event indicators.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Calendar-*</c> today, focus and event color variables; left unset,
    /// the calendar is primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The delay in milliseconds before the hour/minute of the time picker starts changing continuously while an
    /// increase/decrease button is held down.
    /// </summary>
    [Parameter] public int ContinuousSpinDelay { get; set; } = 400;

    /// <summary>
    /// The interval in milliseconds between two consecutive changes while an increase/decrease
    /// button is held down.
    /// </summary>
    [Parameter] public int ContinuousSpinInterval { get; set; } = 75;

    /// <summary>
    /// CultureInfo for the Calendar.
    /// </summary>
    [Parameter, ResetClassBuilder]
    [CallOnSet(nameof(OnSetParameters))]
    public CultureInfo? Culture { get; set; }

    /// <summary>
    /// The format of the date in the Calendar.
    /// </summary>
    [Parameter] public string? DateFormat { get; set; }

    /// <summary>
    /// Used to customize how content inside the day cell is rendered.
    /// </summary>
    [Parameter] public RenderFragment<DateTimeOffset>? DayCellTemplate { get; set; }

    /// <summary>
    /// The list of dates that are disabled (not selectable) in the calendar, in addition to MinDate and MaxDate.
    /// </summary>
    [Parameter] public IEnumerable<DateTimeOffset>? DisabledDates { get; set; }

    /// <summary>
    /// The days of the week that are disabled (not selectable) in the calendar (e.g. weekends).
    /// </summary>
    [Parameter] public IEnumerable<DayOfWeek>? DisabledDaysOfWeek { get; set; }

    /// <summary>
    /// Disables every day after today, exactly as a <see cref="MaxDate"/> of now would.
    /// When both are set, the earlier of the two bounds wins.
    /// </summary>
    /// <remarks>
    /// Today stays selectable, and a time picker on screen is held to the hours of it up to this very
    /// minute: the bound is an instant, so a calendar refusing the future refuses the rest of today too.
    /// </remarks>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool DisableFuture { get; set; }

    /// <summary>
    /// Disables every day before today, exactly as a <see cref="MinDate"/> of now would.
    /// When both are set, the later of the two bounds wins.
    /// </summary>
    /// <remarks>
    /// Today stays selectable, and a time picker on screen is held to the hours of it from this very
    /// minute on: the bound is an instant, so a calendar refusing the past refuses this morning too.
    /// </remarks>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool DisablePast { get; set; }

    /// <summary>
    /// The message shown under the pickers when the app itself rejected the date (a server that refused it, a rule
    /// spanning two fields). Setting it marks the calendar invalid on its own - the same look and the same
    /// aria-invalid attribute <see cref="Invalid"/> gives it - and the message is referenced by the days grid through
    /// aria-describedby and announced by a live region the moment it shows up.
    /// </summary>
    /// <remarks>
    /// A calendar inside an <c>EditForm</c> already gets its messages from the cascading EditContext, which
    /// <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is set - or
    /// the <c>ValidationMessage</c> component shows wherever the page puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the calendar the moment the rejection
    /// shows up - in place of the default "Invalid input" for a template, and only when it is set for the forced
    /// state, whose reason is usually explained (and announced) elsewhere - and the days grid references it through
    /// aria-describedby, so the same reason is read out on every later focus too. A plain <see cref="ErrorMessage"/>
    /// is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a template
    /// switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the error message, which replaces the plain <see cref="ErrorMessage"/> text and marks
    /// the calendar invalid in the same way. It replaces the message for a screen reader as well: a template is free
    /// to render anything at all, so the live region announces <see cref="ErrorMessageAriaLabel"/> for it, or a bare
    /// "Invalid input" when that is not set.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// The title (tooltip) and the accessible name of the close button of the event details dialog.
    /// </summary>
    [Parameter] public string EventDetailsCloseButtonTitle { get; set; } = "Close";

    /// <summary>
    /// The list of events to display on calendar days. The events of a day are ordered the way an agenda of it
    /// is: the all-day ones (which carry no start time) first, then the rest by the time they start at.
    /// </summary>
    [Parameter] public IEnumerable<BitCalendarEvent>? Events { get; set; }

    /// <summary>
    /// Used to customize how an event is rendered in the details dialog, in place of its title, its time and
    /// its body - the place for a link to whatever the event stands for in the application.
    /// </summary>
    [Parameter] public RenderFragment<BitCalendarEvent>? EventTemplate { get; set; }

    /// <summary>
    /// The text shown before the start time of an event when only a start time is present (e.g. "From 09:00").
    /// </summary>
    [Parameter] public string EventTimeFromText { get; set; } = "From";

    /// <summary>
    /// The text shown before the end time of an event when only an end time is present (e.g. "Until 17:00").
    /// </summary>
    [Parameter] public string EventTimeUntilText { get; set; } = "Until";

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
    /// Rendered under the pickers, inside the root of the calendar: the place for the actions a calendar is
    /// often given of its own, such as a Clear button or a summary of the selection.
    /// </summary>
    [Parameter] public RenderFragment? FooterTemplate { get; set; }

    /// <summary>
    /// Custom function to provide additional CSS classes for each day button of the calendar.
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
    /// Gets or sets the icon to display in the GoToToday button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="GoToTodayIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? GoToTodayIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the GoToToday button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? GoToTodayIconName { get; set; }

    /// <summary>
    /// The title of the GoToToday button (tooltip).
    /// </summary>
    [Parameter] public string GoToTodayTitle { get; set; } = "Go to today";

    /// <summary>
    /// Rendered above the pickers, inside the root of the calendar: the place for a caption or a legend of
    /// its own, before the day, month and year grids.
    /// </summary>
    [Parameter] public RenderFragment? HeaderTemplate { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the HideTimePicker button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="HideTimePickerIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? HideTimePickerIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the HideTimePicker button from the built-in Fluent UI icons.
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
    /// The list of dates that are highlighted (marked) in the day picker.
    /// </summary>
    [Parameter] public IEnumerable<DateTimeOffset>? HighlightedDates { get; set; }

    /// <summary>
    /// Whether the month picker should highlight the selected month.
    /// </summary>
    [Parameter] public bool HighlightSelectedMonth { get; set; }

    /// <summary>
    /// Whether the day picker should highlight today's day. It only affects the visual style of the day
    /// cell; the accessibility attributes still report the day as the current date.
    /// </summary>
    [Parameter] public bool HighlightToday { get; set; } = true;

    /// <summary>
    /// The step, in hours, the spin buttons of the time picker move the hour by.
    /// </summary>
    /// <remarks>
    /// A step greater than 1 lays a grid over the day that every hour the picker produces sits on, starting at
    /// midnight, so a picker that only accepts times on a three-hour grid can say so. The buttons, the keys and
    /// what is typed into the hour are all held to it. Values below 1 are treated as 1.
    /// </remarks>
    [Parameter] public int HourStep { get; set; } = 1;

    /// <summary>
    /// Marks the calendar as invalid without an <c>EditContext</c> having said so, giving it the same look and the
    /// same aria-invalid attribute a failed validation does. Setting <see cref="ErrorMessage"/> implies it. It says
    /// nothing more to a screen reader unless <see cref="ErrorMessageAriaLabel"/> gives it a reason to announce.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// The custom validation error message for the invalid value.
    /// </summary>
    [Parameter] public string? InvalidErrorMessage { get; set; }

    /// <summary>
    /// Custom function to determine if a specific date is disabled (not selectable) in the calendar.
    /// </summary>
    [Parameter] public Func<DateTimeOffset, bool>? IsDateDisabled { get; set; }

    /// <summary>
    /// The maximum allowable date of the calendar.
    /// </summary>
    /// <remarks>
    /// The days after it are ruled out as a whole, and the day it itself falls on stays selectable. Where a
    /// time picker is on screen, the time it carries bounds the hours of that day too, so the calendar
    /// cannot produce an instant past the bound.
    /// </remarks>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public DateTimeOffset? MaxDate { get; set; }

    /// <summary>
    /// The minimum allowable date of the calendar.
    /// </summary>
    /// <inheritdoc cref="MaxDate" path="/remarks"/>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public DateTimeOffset? MinDate { get; set; }

    /// <summary>
    /// The step, in minutes, the spin buttons of the time picker move the minute by.
    /// </summary>
    /// <remarks>
    /// A step greater than 1 lays a grid over the hour that every minute the picker produces sits on, starting
    /// at the top of the hour, which is what turns it into a five-minute or quarter-hour picker. The buttons,
    /// the keys and what is typed into the minute are all held to it. Values below 1 are treated as 1.
    /// </remarks>
    [Parameter] public int MinuteStep { get; set; } = 1;

    /// <summary>
    /// Used to customize how content inside the month cell is rendered.
    /// </summary>
    [Parameter] public RenderFragment<DateTimeOffset>? MonthCellTemplate { get; set; }

    /// <summary>
    /// The number of consecutive months rendered side by side in the day picker (1 to 3), which turns the
    /// calendar into a view of a whole season - the arrow keys, the selection and the events carry on
    /// across the months of it.
    /// </summary>
    /// <remarks>
    /// More than one month always renders six week rows, so the months keep an even height next to each
    /// other, and never renders the days of the adjacent months, since each of them is a day of the pane
    /// beside it. The months stack instead of overflowing when the width they are given cannot fit them.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    [CallOnSet(nameof(OnSetParameters))]
    public int MonthCount { get; set; } = 1;

    /// <summary>
    /// The title of the month picker's toggle (tooltip).
    /// </summary>
    [Parameter] public string MonthPickerToggleTitle { get; set; } = "{0}, change month";

    /// <summary>
    /// Gets or sets the icon to display in the Go to next month button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="NextMonthNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? NextMonthNavIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the Go to next month button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? NextMonthNavIconName { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the Go to next year button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="NextYearNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? NextYearNavIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the Go to next year button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? NextYearNavIconName { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the Go to next year range button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="NextYearRangeNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? NextYearRangeNavIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the Go to next year range button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? NextYearRangeNavIconName { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the now button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="NowButtonIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? NowButtonIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the now button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? NowButtonIconName { get; set; }

    /// <summary>
    /// The title of the now button (tooltip).
    /// </summary>
    [Parameter] public string NowButtonTitle { get; set; } = "Go to now";

    /// <summary>
    /// Callback for when the displayed month of the day picker changes.
    /// The argument is the first day of the newly displayed month.
    /// </summary>
    [Parameter] public EventCallback<DateTimeOffset> OnMonthChange { get; set; }

    /// <summary>
    /// Callback for when the user selects a date.
    /// </summary>
    [Parameter] public EventCallback<DateTimeOffset?> OnSelectDate { get; set; }

    /// <summary>
    /// Whether the previous and next navigation buttons move the calendar by all of its rendered months
    /// instead of one, so consecutive pages of a multi-month calendar never overlap.
    /// It has no effect when <see cref="MonthCount"/> renders a single month.
    /// </summary>
    [Parameter] public bool PagedNavigation { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the Go to previous month button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="PrevMonthNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PrevMonthNavIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the Go to previous month button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? PrevMonthNavIconName { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the Go to previous year button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="PrevYearNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PrevYearNavIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the Go to previous year button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? PrevYearNavIconName { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the Go to previous year range button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="PrevYearRangeNavIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PrevYearRangeNavIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the Go to previous year range button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? PrevYearRangeNavIconName { get; set; }

    /// <summary>
    /// The template of the text a screen reader is given when the selection changes, where {0} is the selected
    /// date written with the <see cref="DateFormat"/>. Nothing is announced while no date is selected.
    /// </summary>
    [Parameter] public string SelectedDateAriaAtomic { get; set; } = "Selected date {0}";

    /// <summary>
    /// Whether clicking a day that carries events opens the dialog listing them.
    /// The day is selected either way; turning this off leaves the events to the indicator, the tooltip and
    /// whatever the page itself shows for the selected day.
    /// </summary>
    [Parameter] public bool ShowEventDetails { get; set; } = true;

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
    /// Show month picker on top of date picker when visible.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool ShowMonthPickerAsOverlay { get; set; }

    /// <summary>
    /// Whether the now button should be shown or not.
    /// </summary>
    [Parameter] public bool ShowNowButton { get; set; } = true;

    /// <summary>
    /// Whether the days of the previous and next months should be shown in the day picker.
    /// It has no effect when <see cref="MonthCount"/> renders more than one month, since those days would
    /// then show up in two grids at once.
    /// </summary>
    [Parameter] public bool ShowOutsideDays { get; set; } = true;

    /// <summary>
    /// Whether the time picker should be shown or not.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool ShowTimePicker { get; set; }

    /// <summary>
    /// Show time picker on top of date picker when visible.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public bool ShowTimePickerAsOverlay { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the ShowTimePicker button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="ShowTimePickerIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? ShowTimePickerIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the ShowTimePicker button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? ShowTimePickerIconName { get; set; }

    /// <summary>
    /// The title of the ShowTimePicker button (tooltip).
    /// </summary>
    [Parameter] public string ShowTimePickerTitle { get; set; } = "Show time picker";

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations, the
    /// one the calendar gives a text it cannot read (<see cref="InvalidErrorMessage"/>) or those of any other
    /// validator of the form - under the pickers, where <see cref="ErrorMessage"/> goes, so an <c>EditForm</c> needs
    /// no <c>ValidationMessage</c> component beside the calendar. The days grid references them through
    /// aria-describedby, so they are read out whenever the grid is entered.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it
    /// is set. Unlike an ErrorMessage, the messages are not announced through the live region: a submit validates
    /// every field of the form at once, and a message from each of them read out in a row would bury the form under
    /// its own errors - the field that takes the focus says what is wrong with it. A calendar that validates nothing
    /// (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// Whether the week number (weeks 1 to 53) should be shown before each week row.
    /// </summary>
    [Parameter] public bool ShowWeekNumbers { get; set; }

    /// <summary>
    /// The size of the calendar, which scales its cells and their text.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-Calendar-day-size</c> and <c>--bit-Calendar-day-font-size</c>; left
    /// unset, the calendar is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Specifies the date and time of the calendar when it is showing without any selected value.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public DateTimeOffset? StartingValue { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitCalendar component.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitCalendarClassStyles? Styles { get; set; }

    /// <summary>
    /// The time format of the time-picker, 24H or 12H.
    /// </summary>
    [Parameter] public BitTimeFormat TimeFormat { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the decrease-hour button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="TimePickerDecreaseHourIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? TimePickerDecreaseHourIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the decrease-hour button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? TimePickerDecreaseHourIconName { get; set; }

    /// <summary>
    /// The title (tooltip) and the accessible name of the time-picker's decrease-hour button.
    /// </summary>
    [Parameter] public string TimePickerDecreaseHourTitle { get; set; } = "Decrease hour";

    /// <summary>
    /// Gets or sets the icon to display in the decrease-minute button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="TimePickerDecreaseMinuteIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? TimePickerDecreaseMinuteIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the decrease-minute button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? TimePickerDecreaseMinuteIconName { get; set; }

    /// <summary>
    /// The title (tooltip) and the accessible name of the time-picker's decrease-minute button.
    /// </summary>
    [Parameter] public string TimePickerDecreaseMinuteTitle { get; set; } = "Decrease minute";

    /// <summary>
    /// The title (tooltip) and the accessible name of the time-picker's hour input.
    /// </summary>
    [Parameter] public string TimePickerHourTitle { get; set; } = "Hour";

    /// <summary>
    /// Gets or sets the icon to display in the increase-hour button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="TimePickerIncreaseHourIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? TimePickerIncreaseHourIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the increase-hour button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? TimePickerIncreaseHourIconName { get; set; }

    /// <summary>
    /// The title (tooltip) and the accessible name of the time-picker's increase-hour button.
    /// </summary>
    [Parameter] public string TimePickerIncreaseHourTitle { get; set; } = "Increase hour";

    /// <summary>
    /// Gets or sets the icon to display in the increase-minute button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="TimePickerIncreaseMinuteIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? TimePickerIncreaseMinuteIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the increase-minute button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? TimePickerIncreaseMinuteIconName { get; set; }

    /// <summary>
    /// The title (tooltip) and the accessible name of the time-picker's increase-minute button.
    /// </summary>
    [Parameter] public string TimePickerIncreaseMinuteTitle { get; set; } = "Increase minute";

    /// <summary>
    /// The title (tooltip) and the accessible name of the time-picker's minute input.
    /// </summary>
    [Parameter] public string TimePickerMinuteTitle { get; set; } = "Minute";

    /// <summary>
    /// The time zone the calendar reads its value, Today and the Min/Max dates in, and writes a picked date in.
    /// Defaults to TimeZoneInfo.Local, which is the server's zone in a server-rendered app.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetParameters))]
    public TimeZoneInfo? TimeZone { get; set; }

    /// <summary>
    /// Overrides the current date and time considered as "today" and "now" in the calendar (useful for testing or custom time providers).
    /// </summary>
    /// <remarks>
    /// A calendar with no value opens on the month of it. A later change - a time provider ticking past midnight -
    /// moves the day highlighted as today without paging the calendar away from the month on screen.
    /// </remarks>
    [Parameter] public DateTimeOffset? Today { get; set; }

    /// <summary>
    /// The rule used to calculate the week numbers. Defaults to the FirstFullWeek rule.
    /// </summary>
    [Parameter] public CalendarWeekRule? WeekNumberRule { get; set; }

    /// <summary>
    /// The accessible name of the column header above the week numbers, which shows a number sign (#).
    /// </summary>
    [Parameter] public string WeekNumbersHeaderTitle { get; set; } = "Week";

    /// <summary>
    /// The title of the week number (tooltip).
    /// </summary>
    [Parameter] public string WeekNumberTitle { get; set; } = "Week number {0}";

    /// <summary>
    /// Used to customize how content inside the year cell is rendered.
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



    protected override string RootElementClass { get; } = "bit-cal";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default from
        // a choice: the public --bit-Calendar-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-cal"));

        parts.Add(BitCssClasses.Size(Size, "bit-cal"));

        // A strip of months is given the width of all of them, so it says it is one: what it is given is not
        // always what it asks for, and the months then stack instead of overflowing whatever holds them.
        parts.Add(Math.Clamp(MonthCount, 1, MAX_MONTH_COUNT) > 1, "bit-cal-mcv");

        // A culture that writes right to left implies the direction of the calendar as well, so one that was
        // given no explicit Dir still lays itself out the way its culture reads.
        parts.Add(BitCssClasses.CultureRtl(Dir, _culture));
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        // The cascade is read here as well as in OnParametersSet because the view the calendar opens on is built
        // while initializing, which is before OnParametersSet has run for the first time - a cascaded Today (which
        // rebuilds nothing when it changes, so a ticking time provider never pages the calendar away from the month
        // on screen) applied only there would arrive after the month it opens on was settled by the real clock.
        CascadingParameters?.UpdateParameters(this);

        SetDefaultValue();

        OnValueChanged += HandleOnValueChanged;

        OnSetParameters();

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The live region of the error is only rendered for a calendar that is wired to say something through it - one whose
        // ErrorMessage, ErrorMessageTemplate or ErrorMessageAriaLabel is written at all, even as a null for now - so a form
        // full of plain ones does not carry an empty region per field. A label a BitParams hands down is not written by the
        // markup, yet it is said out of the region the moment Invalid turns on, so holding one wires it too. Once there the
        // region stays, since it has to be on the page before the text meant to be announced out of it.
        // A text a BitParams hands down before there is a region is held back until the region is on the page.
        _hasLiveRegion = _hasLiveRegion
                         || HasNotBeenSet(nameof(ErrorMessage)) is false
                         || HasNotBeenSet(nameof(ErrorMessageTemplate)) is false
                         || HasNotBeenSet(nameof(ErrorMessageAriaLabel)) is false
                         || HoldLiveText(LiveErrorText)
                         || ErrorMessageAriaLabel.HasValue();

        base.OnParametersSet();

        BuildEventsLookup();
        BuildDatesLookups();

        // The dialog lists the events of its day, so it goes away with the last of them - a page that clears
        // the events of the visible month is not left with an empty dialog over its calendar.
        if (_showEventModal && GetEventModalEvents().Count == 0)
        {
            CloseEventModal();
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            try
            {
                // Prevents the default behavior (scrolling) of the navigation keys handled by the
                // day buttons' keydown handlers, since Blazor cannot conditionally preventDefault per key.
                await _js.BitCalendarsSetup(_Id);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        // The cell the keyboard moved to, which can be in a month - or in a whole picker - that was not on
        // screen when the key was pressed, so the focus is placed after the render that brought it there.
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

            await _inputTimeHourRef.FocusSafelyAsync();
        }

        await SyncEventDialogFocus();
    }

    /// <summary>
    /// Gives focus to the calendar: the day of the day grid that is in the tab sequence, or the month, the
    /// year or the hour input when the day grid is not the picker on screen.
    /// </summary>
    /// <remarks>
    /// The calendar renders no input element of its own - what the keyboard operates is a grid of buttons -
    /// so this overrides the base implementation rather than focusing a field.
    /// </remarks>
    public override ValueTask FocusAsync() => FocusAsync(false);

    /// <inheritdoc cref="FocusAsync()"/>
    /// <param name="preventScroll">Whether the browser should refrain from scrolling the newly focused cell
    /// into view.</param>
    public override async ValueTask FocusAsync(bool preventScroll)
    {
        MoveFocusToTheVisiblePicker();

        if (_focusElementIdAfterRender.HasValue())
        {
            var elementId = _focusElementIdAfterRender!;
            _focusElementIdAfterRender = null;

            try
            {
                await _js.BitCalendarsFocusCell(elementId, preventScroll);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here

            return;
        }

        if (_focusTimePickerAfterRender is false) return;

        _focusTimePickerAfterRender = false;

        try
        {
            await _inputTimeHourRef.FocusAsync(preventScroll);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // Whether the app shows a message of its own, which is one half of what the error line is rendered for.
    private bool HasErrorMessage => ErrorMessageTemplate is not null || ErrorMessage.HasValue();

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app
    // has no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && HasErrorMessage is false ? FieldValidationMessage : null;

    // Whether the error line is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => HasErrorMessage || ShownValidationMessage is not null;

    // A rejection the app decided on its own, which the EditContext knows nothing about. A message is one: a field
    // that says what is wrong with its value is a field saying the value is wrong.
    protected override bool HasError => Invalid || HasErrorMessage;

    // Whether ErrorMessageAriaLabel speaks for the rejection on screen: a template, which wins over a plain message
    // (see the markup) and is free to render anything at all, or the forced state without a message. A whitespace
    // label is no label - announcing it would leave the field sounding accepted.
    private bool HasErrorAriaLabel => ErrorMessageAriaLabel.HasValue()
                                      && (ErrorMessageTemplate is not null || (Invalid && ErrorMessage.HasNoValue()));

    // What the live region says of the rejection, always matching what is on screen: a plain message is its own text,
    // while a template has none on this side of the DOM, so it is announced as "Invalid input" rather than left in
    // silence. The forced state is the one rejection only announced with a label of its own, its reason being
    // explained - and announced - elsewhere.
    private string? LiveErrorText => HasErrorAriaLabel ? ErrorMessageAriaLabel
                                     : ErrorMessageTemplate is not null ? BitStrings.Current.InvalidInput
                                     : ErrorMessage.HasValue() ? ErrorMessage
                                     : null;

    // The id of what says why the value is wrong, for the aria-describedby. A label stands in for a template, which
    // may well be a bare icon with no text to describe the field with at all; the label of the forced state gives way
    // to a message of the EditContext on screen, which is the text the reader can see.
    private string? ErrorDescriptionId => HasErrorAriaLabel && (HasErrorMessage || ShownValidationMessage is null) ? _ErrorLabelId
                                          : HasErrorLine ? _ErrorId
                                          : null;

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out DateTimeOffset? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (value.HasNoValue())
        {
            result = null;
            validationErrorMessage = null;
            return true;
        }

        if (DateTime.TryParseExact(value, DateFormat ?? _culture.DateTimeFormat.ShortDatePattern, _culture, DateTimeStyles.None, out DateTime parsedValue))
        {
            result = new DateTimeOffset(parsedValue, _timeZone.GetUtcOffset(parsedValue));
            validationErrorMessage = null;
            return true;
        }

        result = default;
        validationErrorMessage = InvalidErrorMessage.HasValue() ? InvalidErrorMessage! : $"The {DisplayName ?? FieldIdentifier.FieldName} field is not valid.";
        return false;
    }

    protected override string? FormatValueAsString(DateTimeOffset? value)
    {
        return value.HasValue
            ? TimeZoneInfo.ConvertTime(value.Value, _timeZone).ToString(DateFormat ?? _culture.DateTimeFormat.ShortDatePattern, _culture)
            : null;
    }

    // The value as a form posts it: the whole date and time with its offset (ISO 8601), whatever the culture. The text of
    // the value is for a reader, and leaves the time out.
    private string? FieldValue => CurrentValue is { } value
        ? TimeZoneInfo.ConvertTime(value, _timeZone).ToString("O", CultureInfo.InvariantCulture)
        : null;



    // A value the user just picked is not a parameter change: the pickers that are on screen stay on screen.
    // Recomputing them here would close the time picker overlay on the first press of a spin button, and take
    // the month overlay away from under a selection made in it.
    private void HandleOnValueChanged(object? sender, EventArgs args)
    {
        OnSetParameters(resetPickers: false);
    }

    // Internal rather than private so that BitCalendarParams can run the pass again after it has filled in the
    // parameters the view is built from: the cascade reaches the component after OnInitialized has already run it.
    internal void OnSetParameters() => OnSetParameters(true);

    private void OnSetParameters(bool resetPickers)
    {
        if (resetPickers)
        {
            _showTimePicker = ShowTimePicker && ShowTimePickerAsOverlay is false;
            _showMonthPicker = _showTimePicker is false && ShowMonthPicker && ShowMonthPickerAsOverlay is false;
        }

        _timeZone = TimeZone ?? TimeZoneInfo.Local;
        _culture = Culture ?? CultureInfo.CurrentUICulture;
        _monthCount = Math.Clamp(MonthCount, 1, MAX_MONTH_COUNT);

        var value = CurrentValue.GetValueOrDefault(StartingValue.GetValueOrDefault(GetNow()));

        // Everything the calendar shows - the month it opens on, the time in the time picker - belongs to the
        // TimeZone of the component, not to the offset the value happens to carry.
        var dateTime = GetDateTime(value);

        // The bounds rule out days rather than instants, the way every other comparison against them does, so
        // a value falling on the MinDate's or the MaxDate's own day is already in range: comparing the two as
        // instants would pull today's midnight up to a DisablePast bound of now and overwrite the time of day
        // with the bound's on every value the user picks.
        var minDate = GetMinDate();
        if (minDate.HasValue && GetDateTime(minDate.Value).Date > dateTime.Date)
        {
            dateTime = GetDateTime(minDate.Value);
        }

        var maxDate = GetMaxDate();
        if (maxDate.HasValue && GetDateTime(maxDate.Value).Date < dateTime.Date)
        {
            dateTime = GetDateTime(maxDate.Value);
        }

        _hour = CurrentValue.HasValue || StartingValue.HasValue ? dateTime.Hour : 0;
        _minute = CurrentValue.HasValue || StartingValue.HasValue ? dateTime.Minute : 0;

        // A value falling inside the months already on screen leaves the view where it is: a calendar
        // showing a season is not paged by picking a day of its second or its third month.
        if (_monthCount > 1 && _monthsOfView.Length == _monthCount && IsInDisplayedMonths(dateTime.Date))
        {
            GenerateMonthData(_currentYear, _currentMonth);
        }
        else
        {
            GenerateCalendarData(dateTime);
        }
    }

    private async Task SelectDate(DateTime selectedDate)
    {
        if (ReadOnly) return;
        if (Disabled || InvalidValueBinding()) return;
        if (IsDayDisabled(selectedDate)) return;

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        // Selecting the selected day again deselects it (AllowDeselect), leaving the calendar on the month
        // the user is looking at rather than jumping back onto today the way an emptied value otherwise would.
        if (AllowDeselect && IsSelectedDate(selectedDate))
        {
            // Emptying the value runs the whole of OnSetParameters, which rebuilds the view around today (or
            // around StartingValue) - the displayed month, the range the year picker offers and the time in
            // the time picker alike. None of that is what the user asked for by clearing a day, so all of it
            // is put back: what a deselection changes is the value and nothing else.
            var hour = _hour;
            var minute = _minute;
            var yearPickerEndYear = _yearPickerEndYear;
            var yearPickerStartYear = _yearPickerStartYear;

            _focusedDate = selectedDate;

            CurrentValue = null;

            _hour = hour;
            _minute = minute;
            _currentYear = previousYear;
            _currentMonth = previousMonth;
            _yearPickerEndYear = yearPickerEndYear;
            _yearPickerStartYear = yearPickerStartYear;

            GenerateMonthData(_currentYear, _currentMonth);

            await OnSelectDate.InvokeAsync(CurrentValue);

            return;
        }

        _focusedDate = selectedDate;

        // The time the picker is holding travels onto the day being selected, where a bound carrying a time
        // of day can allow less of it than the day it came from did - the morning of a calendar bounded at
        // "now", for one. So it arrives inside what this day allows rather than pushing the value past it.
        ClampTimeToBounds(selectedDate);

        selectedDate = selectedDate.AddHours(_hour);
        selectedDate = selectedDate.AddMinutes(_minute);

        CurrentValue = new DateTimeOffset(selectedDate, _timeZone.GetUtcOffset(selectedDate));

        // A day of a month the view already shows leaves the view where it is - which is what keeps a
        // multi-month calendar still while its second and third months are picked from. Only a day outside
        // of them, one of the adjacent months filling the grid, scrolls the calendar onto its own month.
        if (IsInDisplayedMonths(selectedDate.Date) is false)
        {
            _currentYear = _culture.DateTimeFormat.Calendar.GetYear(selectedDate);
            _currentMonth = _culture.DateTimeFormat.Calendar.GetMonth(selectedDate);
        }

        if (_currentYear != previousYear || _currentMonth != previousMonth)
        {
            _focusElementIdAfterRender = GetDayButtonId(_focusedDate.Value);
        }

        GenerateMonthData(_currentYear, _currentMonth);

        await OnSelectDate.InvokeAsync(CurrentValue);

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private async Task SelectMonth(int month)
    {
        if (Disabled) return;
        if (IsMonthOutOfMinAndMaxDate(month)) return;

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        _currentMonth = month;
        _focusedMonthCell = month;

        GenerateMonthData(_currentYear, _currentMonth);

        if (ShowMonthPickerAsOverlay || (ShowTimePicker && ShowTimePickerAsOverlay is false))
        {
            ToggleMonthPickerOverlay();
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

        ClampCurrentMonthToYear();

        GenerateMonthData(_currentYear, _currentMonth);

        ToggleBetweenMonthAndYearPicker();

        // The year that was activated goes away with the year grid, so the focus is handed to the month grid
        // that replaces it - otherwise a keyboard selection drops the focus onto the body.
        FocusMonthCell(GetFocusableMonth());

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private void ToggleBetweenMonthAndYearPicker()
    {
        if (Disabled) return;

        _showYearPicker = !_showYearPicker;

        // The grid that comes into view starts its roving tabindex over, on the month or the year the
        // calendar is actually displaying, rather than on wherever the keyboard left it last time.
        _focusedYearCell = null;
        _focusedMonthCell = null;
    }

    private async Task HandleMonthChange(bool isNext)
    {
        if (Disabled) return;
        if (CanChangeMonth(isNext) is false) return;

        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        // With PagedNavigation the calendar moves a whole page of months at once, but never past the point
        // where the single-month navigation would have stopped.
        var steps = PagedNavigation ? _monthCount : 1;

        for (var i = 0; i < steps; i++)
        {
            if (i > 0 && CanChangeMonth(isNext) is false) break;

            (_currentYear, _currentMonth) = AddCalendarMonths(_currentYear, _currentMonth, isNext ? 1 : -1);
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

        ClampCurrentMonthToYear();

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

        // The month and the year the roving tabindex was left on are not the ones on screen any more, so the
        // grids start it over on what they now display.
        _focusedYearCell = null;
        _focusedMonthCell = null;

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private void HandleNowButtonClick()
    {
        if (Disabled) return;
        if (ReadOnly) return;

        var now = GetToday();

        _hour = now.Hour;
        _minute = now.Minute;

        // "Now" is a time like any other the picker produces, so the bounds have the same say over it.
        ClampTimeToBounds();

        UpdateTime();
    }

    private void GenerateCalendarData(DateTime dateTime)
    {
        var calendar = _culture.DateTimeFormat.Calendar;

        // A date the culture's calendar does not support has no year or month to be read off it, so the view
        // opens on the nearest date it does - the Hebrew calendar of .NET, for one, starts in 1583.
        if (dateTime < calendar.MinSupportedDateTime)
        {
            dateTime = calendar.MinSupportedDateTime;
        }
        else if (dateTime > calendar.MaxSupportedDateTime)
        {
            dateTime = calendar.MaxSupportedDateTime;
        }

        _currentMonth = calendar.GetMonth(dateTime);
        _currentYear = calendar.GetYear(dateTime);

        _yearPickerStartYear = _currentYear - 1;
        _yearPickerEndYear = _currentYear + 10;

        GenerateMonthData(_currentYear, _currentMonth);
    }

    // Fills the grid of every rendered month, starting from the given one.
    private void GenerateMonthData(int year, int month)
    {
        // The last page of a multi-month view is a full one. A start so late that the months following it
        // are past the end of the calendar would repeat the last of them - two panes of the same month,
        // down to the ids of its days - so the view is pulled back far enough to hold as many as it shows.
        if (_monthCount > 1)
        {
            var (maxYear, maxMonth) = GetMaxCalendarYearMonth();
            var (latestStartYear, latestStartMonth) = AddCalendarMonths(maxYear, maxMonth, -(_monthCount - 1));

            if (CompareYearMonth(year, month, latestStartYear, latestStartMonth) > 0)
            {
                (year, month) = (latestStartYear, latestStartMonth);
                (_currentYear, _currentMonth) = (year, month);
            }
        }

        if (_daysOfMonths.Length != _monthCount)
        {
            _daysOfMonths = new DateTime?[_monthCount][,];
            for (var i = 0; i < _monthCount; i++)
            {
                _daysOfMonths[i] = new DateTime?[DEFAULT_WEEK_COUNT, DEFAULT_DAY_COUNT_PER_WEEK];
            }

            _monthTitles = new string[_monthCount];
            _monthsOfView = new (int, int)[_monthCount];
        }

        for (var i = 0; i < _monthCount; i++)
        {
            var (y, m) = AddCalendarMonths(year, month, i);

            GenerateSingleMonthData(i, y, m);
        }
    }

    // Walks the (year, month) pair the given number of months forward or backward, through the months of
    // the culture's own calendar: a leap year of the Hebrew calendar has thirteen of them, so the count of
    // each year is asked for rather than assumed. A pair that walks off the supported range comes back
    // resting on its edge, the way every other move of the calendar does.
    private (int Year, int Month) AddCalendarMonths(int year, int month, int offset)
    {
        var (minYear, minMonth) = GetMinCalendarYearMonth();
        var (maxYear, maxMonth) = GetMaxCalendarYearMonth();

        for (var i = 0; i < Math.Abs(offset); i++)
        {
            if (offset > 0)
            {
                if (year > maxYear || (year == maxYear && month >= maxMonth)) return (maxYear, maxMonth);

                if (month < GetMonthsInYear(year))
                {
                    month++;
                }
                else
                {
                    year++;
                    month = 1;
                }
            }
            else
            {
                if (year < minYear || (year == minYear && month <= minMonth)) return (minYear, minMonth);

                if (month > 1)
                {
                    month--;
                }
                else
                {
                    year--;
                    month = GetMonthsInYear(year);
                }
            }
        }

        return (year, month);
    }

    private void GenerateSingleMonthData(int monthIndex, int year, int month)
    {
        _monthsOfView[monthIndex] = (year, month);
        _monthTitles[monthIndex] = $"{GetMonthName(year, month)} {year}";

        var days = _daysOfMonths[monthIndex];
        var calendar = _culture.DateTimeFormat.Calendar;
        int daysInMonth = calendar.GetDaysInMonth(year, month);
        int firstDayOfWeek = (int)GetFirstDayOfWeek();
        int dayOfWeek;

        var firstDayOfMonth = TryCreateDate(year, month, 1);
        if (firstDayOfMonth.HasValue)
        {
            dayOfWeek = (int)calendar.GetDayOfWeek(firstDayOfMonth.Value);
        }
        else
        {
            // The first supported month of a calendar does not have to start at its first day (the minimum
            // of the Hebrew calendar falls in the middle of a month), so the weekday of the unrepresentable
            // first day is walked back from the first day the calendar does support.
            var minDate = calendar.MinSupportedDateTime;
            dayOfWeek = ((int)calendar.GetDayOfWeek(minDate) - (calendar.GetDayOfMonth(minDate) - 1)) % 7;
            if (dayOfWeek < 0)
            {
                dayOfWeek += 7;
            }
        }

        // Adjust dayOfWeek to match the culture's first day of week
        dayOfWeek = (dayOfWeek - firstDayOfWeek + 7) % 7;

        // The adjacent months are kept as plain year/month numbers of the culture's own calendar: a DateTime
        // built out of them would be a Gregorian date of a year that calendar never had, and a thirteenth
        // month - which a leap year of the Hebrew calendar does have - has no Gregorian counterpart at all.
        int monthsInYear = calendar.GetMonthsInYear(year);

        int previousYear = month == 1 ? year - 1 : year;
        int previousMonth;
        int daysInPreviousMonth;
        if (previousYear < GetMinCalendarYearMonth().Year)
        {
            // The year before the calendar's first year cannot be asked anything - every one of its days
            // comes out as an empty cell anyway, so any day numbers at all do for the counting.
            previousMonth = 1;
            daysInPreviousMonth = dayOfWeek;
        }
        else
        {
            previousMonth = month == 1 ? calendar.GetMonthsInYear(previousYear) : month - 1;
            daysInPreviousMonth = calendar.GetDaysInMonth(previousYear, previousMonth);
        }

        int nextYear = month == monthsInYear ? year + 1 : year;
        int nextMonth = month == monthsInYear ? 1 : month + 1;

        int day = daysInPreviousMonth - dayOfWeek + 1;

        for (int j = 0; j < dayOfWeek; j++)
        {
            days[0, j] = TryCreateDate(previousYear, previousMonth, day);
            day++;
        }

        day = 1;
        var ended = false;
        // Months of unequal height would make a multi-month strip ragged, so the six rows are always laid
        // out there even when FixedWeeks is off.
        var fixedWeeks = FixedWeeks || _monthCount > 1;
        for (int i = 0; i < DEFAULT_WEEK_COUNT; i++)
        {
            for (int j = 0; j < DEFAULT_DAY_COUNT_PER_WEEK; j++)
            {
                if (i == 0 && j < dayOfWeek) continue;

                if (day <= daysInMonth)
                {
                    days[i, j] = TryCreateDate(year, month, day);
                    day++;
                }
                else
                {
                    if (j == 0 && fixedWeeks is false)
                    {
                        ended = true;
                    }
                    days[i, j] = ended ? null : TryCreateDate(nextYear, nextMonth, day - daysInMonth);
                    day++;
                }
            }
        }
    }

    // A day at the very edge of the calendar - the days around its first and last supported months - cannot
    // be represented as a DateTime at all, so it becomes an empty cell instead of an exception.
    private DateTime? TryCreateDate(int year, int month, int day)
    {
        try
        {
            return new DateTime(year, month, day, _culture.DateTimeFormat.Calendar);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    // The first day of a month at the very edge of the calendar's supported range does not have to be
    // representable (the range of the Hebrew calendar starts in the middle of a month), so the nearest day
    // the calendar does support stands in for it.
    private DateTime GetFirstDayOfMonthOrClamp(int year, int month)
    {
        var date = TryCreateDate(year, month, 1);
        if (date.HasValue) return date.Value;

        var calendar = _culture.DateTimeFormat.Calendar;
        var (minYear, minMonth) = GetMinCalendarYearMonth();

        return year == minYear && month <= minMonth
            ? calendar.MinSupportedDateTime.Date
            : calendar.MaxSupportedDateTime.Date;
    }

    // DateTime is bounded to the years 1 through 9999 of the Gregorian calendar, and some calendars support
    // even less, so everything the navigation can reach is bounded by the calendar's own range the same way
    // MinDate and MaxDate bound it.
    private (int Year, int Month) GetMinCalendarYearMonth()
    {
        var calendar = _culture.DateTimeFormat.Calendar;
        var minDate = calendar.MinSupportedDateTime;

        return (calendar.GetYear(minDate), calendar.GetMonth(minDate));
    }

    /// <inheritdoc cref="GetMinCalendarYearMonth"/>
    private (int Year, int Month) GetMaxCalendarYearMonth()
    {
        var calendar = _culture.DateTimeFormat.Calendar;
        var maxDate = calendar.MaxSupportedDateTime;

        return (calendar.GetYear(maxDate), calendar.GetMonth(maxDate));
    }

    private int GetMonthsInCurrentYear()
    {
        // Not every calendar has twelve months: a leap year of the Hebrew calendar has thirteen.
        return GetMonthsInYear(_currentYear);
    }

    /// <inheritdoc cref="GetMonthsInCurrentYear"/>
    private int GetMonthsInYear(int year)
    {
        return _culture.DateTimeFormat.Calendar.GetMonthsInYear(year);
    }

    // The month names go through BitMonthNames, which spells them the way the culture's formatter spells the date
    // being shown (the shift of a thirteen-name Hebrew table in a common year).
    private string GetMonthName(int year, int month) => BitMonthNames.GetMonthName(_culture, year, month);

    private string GetAbbreviatedMonthName(int year, int month) => BitMonthNames.GetAbbreviatedMonthName(_culture, year, month);

    private bool IsWeekRowEmpty(int monthIndex, int weekIndex)
    {
        for (var day = 0; day < DEFAULT_DAY_COUNT_PER_WEEK; day++)
        {
            if (_daysOfMonths[monthIndex][weekIndex, day].HasValue) return false;
        }

        return true;
    }

    // Moving to another year of a calendar whose years do not all have the same number of months (the Hebrew
    // one) can leave the displayed month past the end of the year that is now displayed - and moving to the
    // first or the last supported year can leave it past the supported part of that year.
    private void ClampCurrentMonthToYear()
    {
        var monthsInYear = GetMonthsInCurrentYear();

        if (_currentMonth > monthsInYear)
        {
            _currentMonth = monthsInYear;
        }

        var (minCalendarYear, minCalendarMonth) = GetMinCalendarYearMonth();
        if (_currentYear == minCalendarYear && _currentMonth < minCalendarMonth)
        {
            _currentMonth = minCalendarMonth;
        }

        var (maxCalendarYear, maxCalendarMonth) = GetMaxCalendarYearMonth();
        if (_currentYear == maxCalendarYear && _currentMonth > maxCalendarMonth)
        {
            _currentMonth = maxCalendarMonth;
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

    // The single letter each weekday column is headed with, taken off the culture's shortest day name. A
    // culture is free to leave those empty, which would be an index out of range, and the first character of
    // one that is written as a surrogate pair is two of them - half of it is not a character at all.
    private static string GetNarrowDayName(string name)
    {
        if (name.HasNoValue()) return string.Empty;

        return char.IsHighSurrogate(name[0]) && name.Length > 1 ? name[..2] : name[..1];
    }

    private int GetWeekNumber(int monthIndex, int weekIndex)
    {
        // The first cells of the week can be empty at the very edge of the calendar's supported range, so the
        // number of the week is read off the first day of it that actually exists.
        var date = _daysOfMonths[monthIndex][weekIndex, 0];
        for (var day = 1; date.HasValue is false && day < DEFAULT_DAY_COUNT_PER_WEEK; day++)
        {
            date = _daysOfMonths[monthIndex][weekIndex, day];
        }

        return _culture.DateTimeFormat.Calendar.GetWeekOfYear(date!.Value, WeekNumberRule ?? CalendarWeekRule.FirstFullWeek, GetFirstDayOfWeek());
    }

    private void ToggleMonthPickerOverlay()
    {
        _showMonthPicker = !_showMonthPicker;

        // Each toggle swaps one whole picker for another, taking the button that was activated out of the DOM
        // with it, so the focus has to be handed over to the picker that takes its place.
        _focusedYearCell = null;
        _focusedMonthCell = null;

        MoveFocusToTheVisiblePicker();
    }

    private void ToggleTimePickerOverlay()
    {
        _showTimePicker = !_showTimePicker;

        // Opened, it takes the focus even where the day grid stays on screen beside it: it is what was asked for, and the
        // Escape that hides it is heard from inside it.
        if (_showTimePicker)
        {
            _focusElementIdAfterRender = null;
            _focusTimePickerAfterRender = true;
            return;
        }

        MoveFocusToTheVisiblePicker();
    }

    // A picker laid over the day grid is a surface the keyboard was sent into, so Escape is what leaves it -
    // the same way it leaves every other dismissible surface in the library - and the day grid underneath
    // takes the focus back. A picker that sits beside the day grid is not covering anything and stays put.
    private void DismissMonthPickerOverlay()
    {
        if (MonthPickerIsOverlay is false) return;

        ToggleMonthPickerOverlay();
    }

    // Whether the month picker takes the place of the day grid rather than sitting beside it - laid over it, or
    // swapped in for it beside a time picker - the one rule DismissMonthPickerOverlay and YearMonthPickerActsOnEscape
    // both go by.
    private bool MonthPickerIsOverlay => ShowMonthPickerAsOverlay || (ShowTimePicker && ShowTimePickerAsOverlay is false);

    // Whether a plain Escape in the month and year picker does something, the one rule HandleYearMonthPickerKeyDown and
    // YearMonthPickerEscapeClaim both go by: the year grid always goes back to the month grid, and the month grid is
    // left only where it takes the place of the day grid (DismissMonthPickerOverlay).
    private bool YearMonthPickerActsOnEscape => Disabled is false && (_showYearPicker || MonthPickerIsOverlay);

    // When HandleYearMonthPickerKeyDown acts on Escape, written onto the picker's wrapper for Utils.claimEscape, so a
    // dialog around the calendar stays open on that press, while a month picker beside the day grid leaves it to the
    // dialog.
    private string? YearMonthPickerEscapeClaim => YearMonthPickerActsOnEscape ? "claim" : null;

    // Escape leaves the year grid the way it was reached: back to the months of the year it is showing, and from
    // there - a second Escape - out of the overlay entirely. Answered on the wrapper rather than on the cells, so it
    // does the same from the header's buttons, and once per press. Only the plain key, the one the wrapper claims
    // (YearMonthPickerEscapeClaim): an Escape with a modifier is left to the surface around the calendar.
    private void HandleYearMonthPickerKeyDown(KeyboardEventArgs e)
    {
        if (e.IsPlainEscape() is false) return;
        if (YearMonthPickerActsOnEscape is false) return;

        if (_showYearPicker)
        {
            ToggleBetweenMonthAndYearPicker();
            FocusMonthCell(GetFocusableMonth());
        }
        else
        {
            DismissMonthPickerOverlay();
        }
    }

    // Whether a plain Escape in the time picker hides it, the one rule HandleTimePickerKeyDown and
    // TimePickerEscapeClaim both go by: only a time picker laid over the day grid is left with the key.
    private bool TimePickerHidesOnEscape => Disabled is false && ShowTimePickerAsOverlay;

    // When HandleTimePickerKeyDown acts on Escape, written onto the time picker for Utils.claimEscape, so a dialog
    // around the calendar stays open on the press that hides the overlay, and only on that press.
    private string? TimePickerEscapeClaim => TimePickerHidesOnEscape ? "claim" : null;

    /// <inheritdoc cref="DismissMonthPickerOverlay"/>
    private void HandleTimePickerKeyDown(KeyboardEventArgs e)
    {
        // Only the plain key, the one the time picker claims (TimePickerEscapeClaim): an Escape with a modifier is
        // left to the surface around the calendar.
        if (e.IsPlainEscape() is false) return;
        if (TimePickerHidesOnEscape is false) return;

        ToggleTimePickerOverlay();
    }

    private void MoveFocusToTheVisiblePicker()
    {
        if (DayPickerIsVisible())
        {
            _focusedDate = GetFocusableDay();
            _focusElementIdAfterRender = GetDayButtonId(_focusedDate.Value);
        }
        else if (MonthPickerIsVisible() && _showYearPicker is false)
        {
            FocusMonthCell(GetFocusableMonth());
        }
        else if (MonthPickerIsVisible())
        {
            FocusYearCell(GetFocusableYear());
        }
        else if (_showTimePicker)
        {
            // Nothing but the time picker is left on screen, so its hour input is where the focus goes.
            _focusTimePickerAfterRender = true;
        }
    }

    private bool CanChangeMonth(bool isNext)
    {
        if (Disabled) return false;

        if (isNext)
        {
            // What the next button runs into is the last month of the view rather than the first: a
            // calendar showing a quarter has already reached the bound once its third pane is on it.
            var (lastYear, lastMonth) = GetLastDisplayedMonth();

            var (maxCalendarYear, maxCalendarMonth) = GetMaxCalendarYearMonth();
            if (CompareYearMonth(lastYear, lastMonth, maxCalendarYear, maxCalendarMonth) >= 0) return false;

            var max = GetMaxDate();
            if (max.HasValue)
            {
                var maxDate = GetDateTime(max.Value);
                var maxDateYear = _culture.DateTimeFormat.Calendar.GetYear(maxDate);
                var maxDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(maxDate);

                if (CompareYearMonth(lastYear, lastMonth, maxDateYear, maxDateMonth) >= 0) return false;
            }
        }
        else
        {
            var (minCalendarYear, minCalendarMonth) = GetMinCalendarYearMonth();
            if (CompareYearMonth(_currentYear, _currentMonth, minCalendarYear, minCalendarMonth) <= 0) return false;

            var min = GetMinDate();
            if (min.HasValue)
            {
                var minDate = GetDateTime(min.Value);
                var minDateYear = _culture.DateTimeFormat.Calendar.GetYear(minDate);
                var minDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(minDate);

                if (CompareYearMonth(_currentYear, _currentMonth, minDateYear, minDateMonth) <= 0) return false;
            }
        }

        return true;
    }

    // The month of the last pane of the day picker, which is the one the next button runs into.
    private (int Year, int Month) GetLastDisplayedMonth()
    {
        return _monthCount == 1 ? (_currentYear, _currentMonth) : AddCalendarMonths(_currentYear, _currentMonth, _monthCount - 1);
    }

    // Two months of the same calendar in order, so a bound that falls anywhere before or after the view -
    // not only on the very month it is showing - stops the navigation.
    private static int CompareYearMonth(int year, int month, int otherYear, int otherMonth)
    {
        return year != otherYear ? year.CompareTo(otherYear) : month.CompareTo(otherMonth);
    }

    private bool CanChangeYear(bool isNext)
    {
        if (Disabled) return false;

        if (isNext && _currentYear >= GetMaxCalendarYearMonth().Year) return false;
        if (isNext is false && _currentYear <= GetMinCalendarYearMonth().Year) return false;

        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        return (
                (isNext && maxDate.HasValue && _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(maxDate.Value)) == _currentYear) ||
                (isNext is false && minDate.HasValue && _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(minDate.Value)) == _currentYear)
               ) is false;
    }

    private bool CanChangeYearRange(bool isNext)
    {
        if (Disabled) return false;

        if (isNext && GetMaxCalendarYearMonth().Year < _yearPickerStartYear + 12) return false;
        if (isNext is false && GetMinCalendarYearMonth().Year >= _yearPickerStartYear) return false;

        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        return (
                (isNext && maxDate.HasValue && _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(maxDate.Value)) < _yearPickerStartYear + 12) ||
                (isNext is false && minDate.HasValue && _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(minDate.Value)) >= _yearPickerStartYear)
               ) is false;
    }

    private DateTimeOffset GetNow()
    {
        return Today ?? DateTimeOffset.Now;
    }

    // DisablePast and DisableFuture bound the selectable days by today exactly the way MinDate and MaxDate
    // do, so every consumer of the allowed range reads the bounds through these two accessors. Where both
    // apply, the narrower of the two wins. Today itself stays selectable under either of them, since every
    // comparison below weighs a whole day rather than an instant.
    private DateTimeOffset? GetMinDate()
    {
        if (DisablePast is false) return MinDate;

        var now = GetNow();

        return MinDate.HasValue && MinDate.Value > now ? MinDate : now;
    }

    /// <inheritdoc cref="GetMinDate"/>
    private DateTimeOffset? GetMaxDate()
    {
        if (DisableFuture is false) return MaxDate;

        var now = GetNow();

        return MaxDate.HasValue && MaxDate.Value < now ? MaxDate : now;
    }

    // Every caller weighs a day of the calendar, so the comparison is day against day: a MinDate that carries
    // a time of day rules out the days before it, not the day it itself falls on.
    private bool IsWeekDayOutOfMinAndMaxDate(DateTime date)
    {
        var maxDate = GetMaxDate();
        if (maxDate.HasValue)
        {
            if (date.Date > GetDateTime(maxDate.Value).Date) return true;
        }

        var minDate = GetMinDate();
        if (minDate.HasValue)
        {
            if (date.Date < GetDateTime(minDate.Value).Date) return true;
        }

        return false;
    }

    private bool IsMonthOutOfMinAndMaxDate(int month)
    {
        // The supported range of the calendar itself bounds the selection the same way MinDate and MaxDate do:
        // a month past its edge has no representable days at all.
        var (minCalendarYear, minCalendarMonth) = GetMinCalendarYearMonth();
        if (_currentYear < minCalendarYear || (_currentYear == minCalendarYear && month < minCalendarMonth)) return true;

        var (maxCalendarYear, maxCalendarMonth) = GetMaxCalendarYearMonth();
        if (_currentYear > maxCalendarYear || (_currentYear == maxCalendarYear && month > maxCalendarMonth)) return true;

        var max = GetMaxDate();
        if (max.HasValue)
        {
            var maxDate = GetDateTime(max.Value);
            var maxDateYear = _culture.DateTimeFormat.Calendar.GetYear(maxDate);
            var maxDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(maxDate);

            if (_currentYear > maxDateYear || (_currentYear == maxDateYear && month > maxDateMonth)) return true;
        }

        var min = GetMinDate();
        if (min.HasValue)
        {
            var minDate = GetDateTime(min.Value);
            var minDateYear = _culture.DateTimeFormat.Calendar.GetYear(minDate);
            var minDateMonth = _culture.DateTimeFormat.Calendar.GetMonth(minDate);

            if (_currentYear < minDateYear || (_currentYear == minDateYear && month < minDateMonth)) return true;
        }

        return false;
    }

    private bool IsYearOutOfMinAndMaxDate(int year)
    {
        var maxDate = GetMaxDate();
        var minDate = GetMinDate();

        // The years outside of the calendar's own supported range are as unselectable as the ones outside of
        // MinDate and MaxDate - the year picker can show them at the edges of its ranges.
        return year < GetMinCalendarYearMonth().Year
            || year > GetMaxCalendarYearMonth().Year
            || (maxDate.HasValue && year > _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(maxDate.Value)))
            || (minDate.HasValue && year < _culture.DateTimeFormat.Calendar.GetYear(GetDateTime(minDate.Value)));
    }

    private (string? style, string? klass) GetDayButtonCss(DateTime date, DateTime today, bool isSelected, bool isInMonth)
    {
        // Most days have neither, so nothing is put together for them.
        string? klass = null;
        string? style = null;

        if (isSelected)
        {
            klass += " bit-cal-dbs";

            if (Classes?.SelectedDayButton is not null)
            {
                klass = $"{klass} {Classes?.SelectedDayButton}";
            }

            style = JoinStyles(style, Styles?.SelectedDayButton);
        }

        //Isn't in the month of this pane
        if (isInMonth is false)
        {
            klass += " bit-cal-dbo";
        }

        //Is highlighted
        if (_highlightedDates.Contains(date.Date))
        {
            klass += " bit-cal-dhl";

            if (Classes?.HighlightedDayButton is not null)
            {
                klass = $"{klass} {Classes?.HighlightedDayButton}";
            }

            style = JoinStyles(style, Styles?.HighlightedDayButton);
        }

        //Is today
        if (HighlightToday && isInMonth && date == today.Date)
        {
            klass += " bit-cal-dtd";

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

        // The style of every day comes last so it wins over the state specific ones, and it goes through the
        // same appender so it is separated from them by a semicolon.
        style = JoinStyles(style, Styles?.DayButton);

        return (style, klass);
    }

    private string GetMonthCellCssClass(int monthIndex, int todayYear, int todayMonth)
    {
        var className = new StringBuilder();
        if (HighlightCurrentMonth && todayMonth == monthIndex && todayYear == _currentYear)
        {
            className.Append(" bit-cal-pcm");
        }

        if (HighlightSelectedMonth && _currentMonth == monthIndex)
        {
            className.Append(" bit-cal-psm");
        }

        return className.ToString();
    }

    private DateTimeOffset GetDateTimeOfDayCell(DateTime date)
    {
        return new(date, _timeZone.GetUtcOffset(date));
    }

    private DateTimeOffset GetDateTimeOfMonthCell(int monthIndex)
    {
        var date = GetFirstDayOfMonthOrClamp(_currentYear, monthIndex);
        return new(date, _timeZone.GetUtcOffset(date));
    }

    private bool IsSelectedDate(DateTime date)
    {
        if (CurrentValue is null) return false;

        return date == GetDateTime(CurrentValue.Value).Date;
    }

    private void UpdateTime()
    {
        if (CurrentValue.HasValue is false) return;

        var currentValue = GetDateTime(CurrentValue.Value);
        var currentValueYear = _culture.DateTimeFormat.Calendar.GetYear(currentValue);
        var currentValueMonth = _culture.DateTimeFormat.Calendar.GetMonth(currentValue);
        var currentValueDay = _culture.DateTimeFormat.Calendar.GetDayOfMonth(currentValue);

        var date = _culture.DateTimeFormat.Calendar.ToDateTime(currentValueYear, currentValueMonth, currentValueDay, _hour, _minute, 0, 0);
        CurrentValue = new(date, _timeZone.GetUtcOffset(date));
    }

    private void BuildEventsLookup()
    {
        // The events of a day read as its agenda, so they are ordered the way one is: the all-day ones (which
        // carry no start time) first, then the rest by the time they start at.
        _eventsByDate = Events is null
            ? []
            : Events.GroupBy(e => e.Date)
                    .ToDictionary(g => g.Key, g => g.OrderBy(e => e.StartTime ?? TimeOnly.MinValue).ToList());
    }

    private void BuildDatesLookups()
    {
        _disabledDates = DisabledDates is null ? [] : DisabledDates.Select(d => GetDateTime(d).Date).ToHashSet();
        _highlightedDates = HighlightedDates is null ? [] : HighlightedDates.Select(d => GetDateTime(d).Date).ToHashSet();
        _disabledDaysOfWeek = DisabledDaysOfWeek is null ? [] : DisabledDaysOfWeek.ToHashSet();
    }

    private bool IsDayDisabled(DateTime date)
    {
        if (IsWeekDayOutOfMinAndMaxDate(date)) return true;

        if (_disabledDaysOfWeek.Contains(date.DayOfWeek)) return true;

        if (_disabledDates.Contains(date.Date)) return true;

        if (IsDateDisabled is not null && IsDateDisabled(GetDateTimeOfDayCell(date))) return true;

        return false;
    }

    private DateTime GetToday()
    {
        return GetDateTime(Today ?? DateTimeOffset.Now);
    }

    // Whether the date is a day of the month the given pane of the day picker is headed with, rather than one
    // of the adjacent months that fill the first and the last row of its grid.
    private bool IsInMonth(DateTime date, int monthIndex)
    {
        var (year, month) = _monthsOfView[monthIndex];

        return _culture.DateTimeFormat.Calendar.GetYear(date) == year && _culture.DateTimeFormat.Calendar.GetMonth(date) == month;
    }

    /// <inheritdoc cref="IsInMonth"/>
    private bool IsInDisplayedMonths(DateTime date)
    {
        for (var monthIndex = 0; monthIndex < _monthCount; monthIndex++)
        {
            if (IsInMonth(date, monthIndex)) return true;
        }

        return false;
    }

    private string GetDayButtonId(DateTime date)
    {
        return _dayCells.GetTexts(date, _Id, _culture).Id;
    }

    private string GetMonthButtonId(int month)
    {
        return FormattableString.Invariant($"{_Id}-month-{month:D2}");
    }

    // The id of the title of the month shown at the given index, which names the days grid of that month - or null
    // where the title is the button that toggles the month picker, which the markup renders in its place, so the
    // grid is never labelled by an id that was not rendered. A title that is only text names the grid it heads: the
    // grid carries the disabled state of the calendar, so its name is read as a part of the control that is
    // unavailable rather than as text of its own, and the title of a disabled calendar is let off the contrast of
    // body text the way the rest of the calendar is (WCAG 1.4.3). The toggle is a control with a name of its own,
    // so the grid keeps its aria-label beside one. BitDatePicker and BitDateRangePicker do the same.
    private string? GetMonthTitleId(int monthIndex)
    {
        if (monthIndex == 0 && ShowMonthPicker && (ShowMonthPickerAsOverlay || (ShowTimePicker && ShowTimePickerAsOverlay is false))) return null;

        return FormattableString.Invariant($"{_Id}-title-{monthIndex}");
    }

    private string GetYearButtonId(int year)
    {
        return FormattableString.Invariant($"{_Id}-year-{year:D4}");
    }

    // A day of the previous or the next month is a day of the pane beside it in a multi-month view, so it is
    // never drawn twice: what fills the first and the last row of every grid there is an empty cell.
    private bool ShowOutsideDaysOfMonth() => ShowOutsideDays && _monthCount == 1;

    // The single day of the grid that is in the tab sequence (the roving tabindex of the APG grid pattern):
    // the one the keyboard last landed on, otherwise the selection, otherwise today, and as a last resort the
    // first day that can actually be selected - the grid must never be unreachable.
    private DateTime GetFocusableDay()
    {
        if (_focusedDate.HasValue && IsInDisplayedMonths(_focusedDate.Value) && IsDayDisabled(_focusedDate.Value) is false) return _focusedDate.Value;

        if (CurrentValue.HasValue)
        {
            var selectedDate = GetDateTime(CurrentValue.Value).Date;
            if (IsInDisplayedMonths(selectedDate) && IsDayDisabled(selectedDate) is false) return selectedDate;
        }

        var today = GetToday().Date;
        if (IsInDisplayedMonths(today) && IsDayDisabled(today) is false) return today;

        for (var monthIndex = 0; monthIndex < _monthCount; monthIndex++)
        {
            for (var week = 0; week < DEFAULT_WEEK_COUNT; week++)
            {
                for (var day = 0; day < DEFAULT_DAY_COUNT_PER_WEEK; day++)
                {
                    var date = _daysOfMonths[monthIndex][week, day];
                    if (date.HasValue && IsInMonth(date.Value, monthIndex) && IsDayDisabled(date.Value) is false) return date.Value;
                }
            }
        }

        // A month can be disabled from end to end, and a disabled day is not focusable anyway - but the
        // tabindex still has to land on a day of a month of the view itself: the days around them are either
        // not rendered as buttons at all (ShowOutsideDays turned off) or belong to the pane next door.
        for (var monthIndex = 0; monthIndex < _monthCount; monthIndex++)
        {
            for (var week = 0; week < DEFAULT_WEEK_COUNT; week++)
            {
                for (var day = 0; day < DEFAULT_DAY_COUNT_PER_WEEK; day++)
                {
                    var date = _daysOfMonths[monthIndex][week, day];
                    if (date.HasValue && IsInMonth(date.Value, monthIndex)) return date.Value;
                }
            }
        }

        return today;
    }

    // The single month of the month grid that is in the tab sequence: the one the keyboard last landed on,
    // otherwise the month the calendar displays, and as a last resort the first month the Min/Max range
    // allows - a month is always returned, so the grid is reachable even when every month is disabled.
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

        return Math.Clamp(_currentMonth, 1, monthsInYear);
    }

    // The same roving tabindex for the year grid. The displayed year is not always inside the range the year
    // picker shows (browsing the ranges moves the range alone), so the first year of the range is what the tab
    // sequence falls back to.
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

        // Escape is the wrapper's (HandleYearMonthPickerKeyDown), and answers nothing below either.
        if (e.Key is "Escape") return;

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
        var monthsInYear = GetMonthsInCurrentYear();
        var month = from + step;

        while (month >= 1 && month <= monthsInYear)
        {
            if (IsMonthOutOfMinAndMaxDate(month) is false) return month;

            month += step;
        }

        return null;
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

    // The year grid answers the same keys, one row being four years wide, and PageUp/PageDown moving to the
    // adjacent range of years.
    private async Task HandleYearKeyDown(KeyboardEventArgs e, int year)
    {
        if (Disabled) return;

        // Escape is the wrapper's (HandleYearMonthPickerKeyDown), and answers nothing below either.
        if (e.Key is "Escape") return;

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
        var year = from + step;

        while (year >= _yearPickerStartYear && year <= _yearPickerEndYear)
        {
            if (IsYearOutOfMinAndMaxDate(year) is false) return year;

            year += step;
        }

        return null;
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

    private async Task HandleDayKeyDown(KeyboardEventArgs e, DateTime date)
    {
        if (Disabled) return;

        var isRtl = await IsRtlArrowAsync(_js, e.Key);

        DateTime? target = e.Key switch
        {
            "ArrowLeft" => FindEnabledDay(date, isRtl ? 1 : -1),
            "ArrowRight" => FindEnabledDay(date, isRtl ? -1 : 1),
            "ArrowUp" => FindEnabledDay(date, -7),
            "ArrowDown" => FindEnabledDay(date, 7),
            "Home" => FindEnabledDayTowards(GetStartOfWeek(date), date),
            "End" => FindEnabledDayTowards(GetEndOfWeek(date), date),
            "PageUp" => FindEnabledDayTowards(e.ShiftKey ? TryAddYears(date, -1) : TryAddMonths(date, -1), date),
            "PageDown" => FindEnabledDayTowards(e.ShiftKey ? TryAddYears(date, 1) : TryAddMonths(date, 1), date),
            _ => null
        };

        if (target.HasValue is false) return;

        await MoveFocusToDay(target.Value);
    }

    // The direction the calendar knows it is laid out in: the one it was given, or the one its culture implies - and
    // null when it is the page's or the content's to say, which only the browser knows.
    internal override bool? ExplicitRtl => BitCssClasses.ExplicitRtl(Dir, _culture);

    // A step that runs off the end of what a DateTime, or of what the culture's own calendar, can represent
    // has nowhere to land - so it is refused rather than thrown, and the key simply moves the focus nowhere.
    // The days at the very edge of the range are reachable all the same: every step that does land is taken.
    private static DateTime? TryAddDays(DateTime date, int days)
    {
        try
        {
            return date.AddDays(days);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    /// <inheritdoc cref="TryAddDays"/>
    private DateTime? TryAddMonths(DateTime date, int months)
    {
        try
        {
            return _culture.DateTimeFormat.Calendar.AddMonths(date, months);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <inheritdoc cref="TryAddDays"/>
    private DateTime? TryAddYears(DateTime date, int years)
    {
        try
        {
            return _culture.DateTimeFormat.Calendar.AddYears(date, years);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private DateTime? FindEnabledDay(DateTime from, int stepDays)
    {
        var date = from;

        for (var i = 0; i < 366; i++)
        {
            var next = TryAddDays(date, stepDays);
            if (next.HasValue is false) return null;

            date = next.Value;

            if (IsWeekDayOutOfMinAndMaxDate(date)) return null;

            if (IsDayDisabled(date) is false) return date;
        }

        return null;
    }

    private DateTime? FindEnabledDayTowards(DateTime? target, DateTime origin)
    {
        if (target.HasValue is false) return null;

        var step = target.Value < origin ? 1 : -1;
        var date = target.Value;

        // Both ends are days the calendar can represent, so every day walked between them is one too.
        while (date != origin)
        {
            if (IsDayDisabled(date) is false) return date;

            date = date.AddDays(step);
        }

        return null;
    }

    private DateTime? GetStartOfWeek(DateTime date)
    {
        var diff = ((int)date.DayOfWeek - (int)GetFirstDayOfWeek() + 7) % 7;

        return TryAddDays(date, -diff);
    }

    /// <inheritdoc cref="GetStartOfWeek"/>
    private DateTime? GetEndOfWeek(DateTime date)
    {
        var start = GetStartOfWeek(date);

        return start.HasValue ? TryAddDays(start.Value, 6) : null;
    }

    private async Task MoveFocusToDay(DateTime target)
    {
        var previousYear = _currentYear;
        var previousMonth = _currentMonth;

        // A day the view already shows is reached without moving the calendar - the arrow keys cross from
        // one month of a multi-month view into the next without paging it. A day outside of the view scrolls
        // it by the least that brings the day into it: onto its month going back, onto the page ending with
        // its month going forward, so the day the keyboard lands on is where it was reached from.
        if (IsInDisplayedMonths(target) is false)
        {
            var year = _culture.DateTimeFormat.Calendar.GetYear(target);
            var month = _culture.DateTimeFormat.Calendar.GetMonth(target);

            (_currentYear, _currentMonth) = CompareYearMonth(year, month, _currentYear, _currentMonth) < 0
                ? (year, month)
                : AddCalendarMonths(year, month, -(_monthCount - 1));

            GenerateMonthData(_currentYear, _currentMonth);
        }

        _focusedDate = target;
        _focusElementIdAfterRender = GetDayButtonId(target);

        await NotifyMonthChange(previousYear, previousMonth);
    }

    private async Task NotifyMonthChange(int previousYear, int previousMonth)
    {
        if (previousYear == _currentYear && previousMonth == _currentMonth) return;
        if (OnMonthChange.HasDelegate is false) return;

        var date = GetFirstDayOfMonthOrClamp(_currentYear, _currentMonth);

        await OnMonthChange.InvokeAsync(new(date, _timeZone.GetUtcOffset(date)));
    }

    // How many dots a day can wear before the row of them stops saying anything a shorter row does not.
    private const int MAX_EVENT_INDICATORS = 3;

    private static IEnumerable<BitCalendarEvent> GetIndicatorEvents(IReadOnlyList<BitCalendarEvent> events)
    {
        return events.Take(MAX_EVENT_INDICATORS);
    }

    // An event of its own color paints its dot with it; one without takes whatever the calendar's event color
    // is: an explicit Color, otherwise --bit-Calendar-event-color, otherwise the primary role.
    private static string? GetEventIndicatorColorClass(BitCalendarEvent evt)
    {
        return evt.Color.HasValue ? BitCssClasses.Color(evt.Color, "bit-cal-evi") : null;
    }

    // The card of an event in the details dialog is painted with the same color as its dot, so the stripe
    // down its side is the dot said again beside what the dot stood for.
    private static string? GetEventItemColorClass(BitCalendarEvent evt)
    {
        return evt.Color.HasValue ? BitCssClasses.Color(evt.Color, "bit-cal-emi") : null;
    }

    private IReadOnlyList<BitCalendarEvent> GetDayEvents(DateTime date)
    {
        var dateOnly = DateOnly.FromDateTime(date);

        return _eventsByDate.TryGetValue(dateOnly, out var list) ? list : Array.Empty<BitCalendarEvent>();
    }

    // The time of an event is written the way its culture writes a time of day - with its separators, its
    // order and its designators (see BitTimePatterns) - rather than with a pattern hardcoded here, which
    // would spell the same time differently from every picker on the same page. The parts are padded, so
    // the times of a list of events line up under one another however wide each of them is.
    private string FormatEventTime(TimeOnly time)
    {
        return time.ToString(BitTimePatterns.GetTimePattern(_culture, TimeFormat, withSeconds: false, padded: true), _culture);
    }

    private string FormatEventModalDate(DateOnly date)
    {
        return date.ToDateTime(TimeOnly.MinValue).ToString(DateFormat ?? _culture.DateTimeFormat.ShortDatePattern, _culture);
    }

    // The events of a day as one line each, for the native tooltip of its cell.
    private string GetEventTooltip(IReadOnlyList<BitCalendarEvent> events)
    {
        return GetEventSummary(events, "\n");
    }

    private async Task HandleDayClick(DateTime date, IReadOnlyList<BitCalendarEvent> events)
    {
        if (ShowEventDetails && events.Count > 0)
        {
            OpenEventModal(date);

            // Opening the details of the day the value is already on is a second look at its events, not a
            // second press of a toggle: the day stays selected, so its dialog can be opened as often as the
            // user likes. Without this, AllowDeselect would empty the value on every other look.
            if (AllowDeselect && IsSelectedDate(date)) return;
        }

        await SelectDate(date);
    }

    private void OpenEventModal(DateTime date)
    {
        _eventModalDate = DateOnly.FromDateTime(date);
        _showEventModal = true;
    }

    // Only the day is held, never the events of it: the events the dialog lists are read from the lookup on
    // every render, so a page that loads them for the visible month while the dialog is open shows what it
    // loaded rather than what the day held when it was opened.
    private IReadOnlyList<BitCalendarEvent> GetEventModalEvents()
    {
        return _eventsByDate.TryGetValue(_eventModalDate, out var list) ? list : [];
    }

    private void CloseEventModal()
    {
        _showEventModal = false;
    }

    // Escape closes the dialog, the way every dismissible surface in the library is left, and hands the
    // keyboard back to the day that opened it (SyncEventDialogFocus).
    // Only the plain key, the one the dialog claims: an Escape with a modifier is left to the surface around it.
    private void HandleEventDialogKeyDown(KeyboardEventArgs e)
    {
        if (e.IsPlainEscape() is false) return;

        CloseEventModal();
    }

    // The dialog takes the keyboard over while it is open: the focus is recorded and moved into it, Tab is kept
    // cycling inside it, and closing it puts the focus back on the day cell it was opened from. Driven from
    // OnAfterRenderAsync rather than from the open and close handlers, since the surface has to be in the DOM
    // before the focus can be placed in it and gone from it before the focus can be handed back.
    private async Task SyncEventDialogFocus()
    {
        if (IsDisposed) return;

        if (_showEventModal)
        {
            if (_eventModalFocusTrapped) return;

            _eventModalFocusTrapped = true;
            _eventModalFocusStored = true;

            try
            {
                await _js.BitUtilsStoreFocus(_eventDialogId);
                await _js.BitUtilsSetupFocusTrap(_eventDialogId);
                await _js.BitUtilsFocusFirstElement(_eventDialogId);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here

            return;
        }

        if (_eventModalFocusTrapped is false) return;

        _eventModalFocusTrapped = false;

        try
        {
            await _js.BitUtilsDisposeFocusTrap(_eventDialogId);

            if (_eventModalFocusStored)
            {
                _eventModalFocusStored = false;

                await _js.BitUtilsRestoreFocus(_eventDialogId);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // What a screen reader is told a day is: the date, and the events it carries - the indicator dot and the
    // tooltip that report them to everyone else are both invisible to it. The label replaces the content of the
    // button, so the events cannot simply be added to the markup inside it.
    private string GetDayAriaLabel(DateTime date, IReadOnlyList<BitCalendarEvent> events)
    {
        var label = _dayCells.GetTexts(date, _Id, _culture).Name;

        if (events.Count == 0) return label;

        return $"{label}, {GetEventSummary(events, ", ")}";
    }

    private string GetEventSummary(IReadOnlyList<BitCalendarEvent> events, string separator)
    {
        return string.Join(separator, events.Select(e =>
            e.StartTime.HasValue ? $"{e.Title} ({FormatEventTime(e.StartTime.Value)})" : e.Title));
    }

    private DateTime GetDateTime(DateTimeOffset dateTimeOffset)
    {
        return _dayCells.ToZone(dateTimeOffset, _timeZone);
    }

    private void HandleOnAmClick()
    {
        if (ReadOnly) return;
        if (Disabled) return;

        _hour %= 12;  // "12:-- am" is "00:--" in 24h

        // Half a day is a wide move, so it can land outside of what a bound on this day allows.
        ClampTimeToBounds();

        UpdateTime();
    }

    private void HandleOnPmClick()
    {
        if (ReadOnly) return;
        if (Disabled) return;

        if (_hour <= 12) // "12:-- pm" is "12:--" in 24h
        {
            _hour += 12;
        }

        _hour %= 24;

        ClampTimeToBounds();

        UpdateTime();
    }

    private bool? IsAm()
    {
        if (CurrentValue.HasValue is false) return null;

        return _hour >= 0 && _hour < 12; // am is 00:00 to 11:59
    }

    private async Task HandleOnPointerDown(bool isNext, bool isHour)
    {
        if (ReadOnly) return;
        if (Disabled) return;

        // Recorded before the step is taken, so a release handled while the step is pending - should it ever
        // await anything - keeps the hold below from starting (see BitSpinPress).
        _spinPress.Press();

        ChangeTime(isNext, isHour);

        if (IsDisposed) return;

        _spinPress.Hold(ContinuousSpinDelay, token => InvokeAsync(() => ContinuousChangeTime(isNext, isHour, token)));
    }

    // A loop rather than a call that ends in another one of itself: a button held for a few seconds is
    // hundreds of ticks, and every one of them would otherwise leave a frame of its own alive until the whole
    // chain unwinds at the end of the press.
    private async Task ContinuousChangeTime(bool isNext, bool isHour, CancellationToken token)
    {
        while (token.IsCancellationRequested is false && IsDisposed is false)
        {
            var partBeforeStep = isHour ? _hour : _minute;

            ChangeTime(isNext, isHour);

            if (token.IsCancellationRequested || IsDisposed) return;

            // A tick that moved nothing will not move anything on the next one either - a step of a whole
            // range leaves a single value on the grid - so the held button has run out of room. Without this
            // it would spend the rest of the press re-rendering a value that never changes again.
            if ((isHour ? _hour : _minute) == partBeforeStep) return;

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

    private void ChangeTime(bool isNext, bool isHour)
    {
        if (isHour)
        {
            ChangeHour(isNext);
        }
        else
        {
            ChangeMinute(isNext);
        }
    }

    // The press is over and nothing on screen says so, so the event renders nothing: every pass of the pointer over a
    // spin button ends here.
    private void HandleOnPointerUpOrOut()
    {
        SkipEventRender();

        _spinPress.Release();
    }

    // The step lays a grid over the day rather than adding itself to whatever the hour happens to be, so every
    // hour the buttons produce is a multiple of it - a bound value between two grid points moves onto the next
    // one, and a step that does not divide the day wraps to the top of the grid instead of drifting off it.
    private void ChangeHour(bool isNext)
    {
        _hour = BitTimeSteps.StepToAllowed(_hour, isNext, 24, IsHourAllowed) ?? _hour;

        // Stepping onto the hour a bound falls in can leave the minute past the bound, so it comes along.
        _minute = BitTimeSteps.FindNearestAllowed(_minute, 60, IsMinuteAllowed) ?? _minute;

        UpdateTime();
    }

    /// <inheritdoc cref="ChangeHour"/>
    private void ChangeMinute(bool isNext)
    {
        _minute = BitTimeSteps.StepToAllowed(_minute, isNext, 60, IsMinuteAllowed) ?? _minute;

        UpdateTime();
    }

    // The grid HourStep and MinuteStep lay over the day and over the hour, which everything that moves the
    // time - the spin buttons, the keys, what is typed - is held to, so no two of them can disagree about
    // which times the picker offers.
    private bool IsHourOnGrid(int hour) => BitTimeSteps.IsOnGrid(hour, HourStep, 0, 24);

    /// <inheritdoc cref="IsHourOnGrid"/>
    private bool IsMinuteOnGrid(int minute) => BitTimeSteps.IsOnGrid(minute, MinuteStep, 0, 60);

    // MinDate and MaxDate rule out whole days everywhere else in the calendar and the very hours of one day
    // here: the day a bound falls on stays selectable, but only from the time of day the bound carries. So
    // the time picker of a calendar bounded at "now" cannot be wound back into this morning, the way its day
    // grid cannot be wound back to yesterday. Everything that moves the time is held to it alongside the
    // step grid, since both are simply which times this picker offers.
    private bool IsHourAllowed(int hour)
    {
        if (IsHourOnGrid(hour) is false) return false;

        var (min, max) = GetTimeBounds();

        if (min.HasValue && hour < min.Value.Hours) return false;
        if (max.HasValue && hour > max.Value.Hours) return false;

        return true;
    }

    /// <inheritdoc cref="IsHourAllowed"/>
    private bool IsMinuteAllowed(int minute)
    {
        if (IsMinuteOnGrid(minute) is false) return false;

        var (min, max) = GetTimeBounds();

        // Only the hour a bound falls in is bounded by its minutes: every later hour of the day the minimum
        // falls on, and every earlier one of the day the maximum does, is in range from end to end.
        if (min.HasValue && _hour == min.Value.Hours && minute < min.Value.Minutes) return false;
        if (max.HasValue && _hour == max.Value.Hours && minute > max.Value.Minutes) return false;

        return true;
    }

    /// <inheritdoc cref="IsHourAllowed"/>
    private (TimeSpan? Min, TimeSpan? Max) GetTimeBounds()
    {
        // The picker writes into the value, so the day it is setting the time of is the day the value is on.
        // Without one it produces nothing and nothing constrains it.
        return CurrentValue.HasValue ? GetTimeBounds(GetDateTime(CurrentValue.Value).Date) : (null, null);
    }

    /// <inheritdoc cref="IsHourAllowed"/>
    private (TimeSpan? Min, TimeSpan? Max) GetTimeBounds(DateTime day)
    {
        TimeSpan? min = null;
        TimeSpan? max = null;

        // Only a calendar carrying a time picker picks a time at all. Without one the time of the value is
        // whatever it was given rather than something the user chose here, and a day bound rules out days:
        // pulling today's midnight up to this very minute would hand the same minute to every later day
        // picked afterwards, none of it ever shown.
        if (ShowTimePicker is false) return (min, max);

        var minDate = GetMinDate();
        if (minDate.HasValue)
        {
            // The seconds of a bound are dropped rather than rounded up, so the minute it falls in - the one
            // a bound of "now" is in - is a minute the picker can still be set to.
            var date = GetDateTime(minDate.Value);
            if (date.Date == day.Date)
            {
                min = new TimeSpan(date.Hour, date.Minute, 0);
            }
        }

        var maxDate = GetMaxDate();
        if (maxDate.HasValue)
        {
            var date = GetDateTime(maxDate.Value);
            if (date.Date == day.Date)
            {
                max = new TimeSpan(date.Hour, date.Minute, 0);
            }
        }

        return (min, max);
    }

    /// <inheritdoc cref="ClampTimeToBounds(DateTime)"/>
    private void ClampTimeToBounds()
    {
        if (CurrentValue.HasValue is false) return;

        ClampTimeToBounds(GetDateTime(CurrentValue.Value).Date);
    }

    // The time brought into what the bounds allow on the given day. The bound itself is where an out of
    // range time lands, whether or not it sits on the step grid: a time the application declared is a time
    // the picker may produce.
    private void ClampTimeToBounds(DateTime day)
    {
        var (min, max) = GetTimeBounds(day);

        if (min.HasValue is false && max.HasValue is false) return;

        var time = new TimeSpan(_hour, _minute, 0);

        if (min.HasValue && time < min.Value)
        {
            _hour = min.Value.Hours;
            _minute = min.Value.Minutes;
        }
        else if (max.HasValue && time > max.Value)
        {
            _hour = max.Value.Hours;
            _minute = max.Value.Minutes;
        }
    }

    // A committed hour or minute - the field left, Enter pressed, an arrow key or a spinner of the number
    // input stepped, each of which fires a change of its own - is held to the HourStep/MinuteStep grid, so
    // the two halves of the same control cannot disagree about which times the picker offers. The value
    // typed on the way there was left alone (see the setters above), so the grid never rewrites a half-typed
    // number; the value the editing started from is what tells a move of exactly one - an arrow key - from
    // a number that was typed, so a step of a sparser grid moves on rather than sitting still.
    private void HandleOnTimeInputChange(bool isHour)
    {
        if (Disabled || ReadOnly) return;

        // A typed number is brought inside the bounds before the grid has its say: distance on a clock is
        // measured around it, so the allowed value nearest to a number below the minimum can be the one late
        // on the other side of the day - while what was meant is plainly the earliest time on offer.
        ClampTimeToBounds();

        if (isHour)
        {
            _hour = BitTimeSteps.FindAllowedNear(_hour, _hourBeforeInput, 24, IsHourAllowed) ?? _hour;
            _minute = BitTimeSteps.FindNearestAllowed(_minute, 60, IsMinuteAllowed) ?? _minute;
            _hourBeforeEdit = null;
        }
        else
        {
            _minute = BitTimeSteps.FindAllowedNear(_minute, _minuteBeforeInput, 60, IsMinuteAllowed) ?? _minute;
            _minuteBeforeEdit = null;
        }

        UpdateTime();
    }

    // WebKit fires no change event for a field whose text was rewritten since it was typed, and the render that answers
    // a keystroke does that to a number the clock has no place for. So an edit still uncommitted as the field is left is
    // committed here. In the other engines the change event has come first, and has left nothing to commit.
    private void HandleOnTimeInputBlur(bool isHour)
    {
        var before = isHour ? _hourBeforeEdit : _minuteBeforeEdit;

        if (before is null || before == (isHour ? _hour : _minute))
        {
            // Nothing was typed, or it was typed back.
            if (isHour) _hourBeforeEdit = null; else _minuteBeforeEdit = null;
            SkipEventRender();
            return;
        }

        HandleOnTimeInputChange(isHour);
    }

    // The hour and the minute answer PageUp and PageDown with the same step the spin buttons next to them
    // move by, so the time can be set without leaving the keyboard or the field.
    private void HandleOnTimeInputKeyDown(KeyboardEventArgs e, bool isHour)
    {
        if (Disabled || ReadOnly) return;

        if (e.Key is not ("PageUp" or "PageDown")) return;

        ChangeTime(e.Key is "PageUp", isHour);
    }

    // Which of the pickers is on screen is the calendar's own business: what the day picker, the month and
    // year picker and the time picker leave room for one another depends on which of them are shown at all,
    // which of them are laid over the others, and which of the overlays is currently up.
    private bool DayPickerIsVisible()
    {
        if (_showMonthPicker is false && _showTimePicker is false) return true;

        if (_showMonthPicker is false)
        {
            if (_showTimePicker)
            {
                return ShowTimePickerAsOverlay is false;
            }
        }
        else
        {
            if (_showTimePicker)
            {
                return ShowMonthPickerAsOverlay is false && ShowTimePickerAsOverlay;
            }
            else
            {
                return ShowMonthPickerAsOverlay is false;
            }
        }

        return false;
    }

    private bool MonthPickerIsVisible()
    {
        if (_showMonthPicker is false) return false;

        return (ShowMonthPickerAsOverlay is false && ShowTimePickerAsOverlay is false) ||
               (_showTimePicker && ShowMonthPickerAsOverlay && ShowTimePickerAsOverlay is false) ||
               (_showTimePicker is false && (ShowMonthPickerAsOverlay is false && ShowTimePickerAsOverlay is false) is false);

    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _spinPress.Dispose();
        OnValueChanged -= HandleOnValueChanged;

        try
        {
            await _js.BitCalendarsDispose(_Id);

            if (_eventModalFocusTrapped)
            {
                _eventModalFocusTrapped = false;

                await _js.BitUtilsDisposeFocusTrap(_eventDialogId);
            }

            if (_eventModalFocusStored)
            {
                _eventModalFocusStored = false;

                await _js.BitUtilsForgetFocus(_eventDialogId);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        await base.DisposeAsync(disposing);
    }



    // Calendars.ts finds the root by its id.
    internal override bool _NeedsRootId => true;
}
