namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.Calendar;

public partial class BitCalendarDemo
{
    /// <summary>The topic the address names (/components/calendar/{Topic}); null for the overview.</summary>
    [Parameter] public string? Topic { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AllowDeselect",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether selecting the already selected day deselects it, clearing the value. The calendar stays on the month the day was deselected in.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitCalendarClassStyles",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the BitCalendar.",
            Href = "#calendar-class-styles",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the calendar that applies to the today day button, the highlighted current month, the selected AM/PM button, and the event indicators. An explicit value wins over the --bit-Calendar-* today, focus and event color variables; left unset, the calendar is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "ContinuousSpinDelay",
            Type = "int",
            DefaultValue = "400",
            Description = "The delay in milliseconds before the hour/minute starts changing continuously while an increase/decrease button of the time picker is held down.",
        },
        new()
        {
            Name = "ContinuousSpinInterval",
            Type = "int",
            DefaultValue = "75",
            Description = "The interval in milliseconds between two consecutive changes while an increase/decrease button of the time picker is held down.",
        },
        new()
        {
            Name = "Culture",
            Type = "CultureInfo",
            DefaultValue = "System.Globalization.CultureInfo.CurrentUICulture",
            Description = "The culture the calendar reads its month and day names, first day of the week, date format, AM/PM designators, calendar system and right-to-left direction from. Defaults to CultureInfo.CurrentUICulture. It does not translate the *Title texts."
        },
        new()
        {
            Name = "DateFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = "The format the selected date is written in as text (and such a text is parsed with): the screen-reader announcement of a selection and the heading of the event details dialog. Defaults to the short date pattern of the Culture."
        },
        new()
        {
            Name = "DayCellTemplate",
            Type = "RenderFragment<DateTimeOffset>?",
            DefaultValue = "null",
            Description = "Used to customize how content inside the day cell is rendered. The context is the day at midnight in the TimeZone; the cell stays the calendar's button, with its states, its event dots and its accessible name (the full date)."
        },
        new()
        {
            Name = "DisabledDates",
            Type = "IEnumerable<DateTimeOffset>?",
            DefaultValue = "null",
            Description = "The list of dates that are disabled (not selectable) in the calendar, in addition to MinDate and MaxDate. Compared by day in the TimeZone; the time of day is ignored."
        },
        new()
        {
            Name = "DisabledDaysOfWeek",
            Type = "IEnumerable<DayOfWeek>?",
            DefaultValue = "null",
            Description = "The days of the week that are disabled (not selectable) in the calendar (e.g. weekends)."
        },
        new()
        {
            Name = "DisableFuture",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables every day after today, exactly as a MaxDate of now would. When both are set, the earlier of the two bounds wins. Today stays selectable, and a time picker on screen is held to the hours of it up to this very minute.",
        },
        new()
        {
            Name = "DisablePast",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables every day before today, exactly as a MinDate of now would. When both are set, the later of the two bounds wins. Today stays selectable, and a time picker on screen is held to the hours of it from this very minute on.",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "A line under the pickers, ahead of the footer, saying why the value was rejected - by a server, a rule spanning two fields - which marks the calendar invalid in the same way Invalid does. The days grid is described by it, and a live region announces it the moment it shows up. Inside an EditForm, ShowValidationMessage shows the messages of the cascading EditContext in this same place while it is not set.",
        },
        new()
        {
            Name = "ErrorMessageAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text a screen reader is given for a rejection with no text of its own: an ErrorMessageTemplate, in place of the default \"Invalid input\", or the forced Invalid state, which is only announced when this is set. The days grid references it through its aria-describedby as well. A plain ErrorMessage is its own text and never uses it.",
        },
        new()
        {
            Name = "ErrorMessageTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom content of the error message, replacing the plain ErrorMessage text and marking the calendar invalid in the same way. It is announced through ErrorMessageAriaLabel, or as \"Invalid input\" when that is not set.",
        },
        new()
        {
            Name = "EventDetailsCloseButtonTitle",
            Type = "string",
            DefaultValue = "Close",
            Description = "The title (tooltip) and the accessible name of the close button of the event details dialog."
        },
        new()
        {
            Name = "Events",
            Type = "IEnumerable<BitCalendarEvent>?",
            DefaultValue = "null",
            Description = "The list of events to display on calendar days. Days with events show an indicator dot that reveals a tooltip on hover and a details dialog on click. The events of a day are ordered the way an agenda of it is: the all-day ones first, then the rest by the time they start at.",
            Href = "#calendar-event",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "EventTemplate",
            Type = "RenderFragment<BitCalendarEvent>?",
            DefaultValue = "null",
            Description = "Used to customize how an event is rendered in the details dialog, in place of its title, its time and its body - the place for a link to whatever the event stands for in the application.",
            Href = "#calendar-event",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "EventTimeFromText",
            Type = "string",
            DefaultValue = "From",
            Description = "The text shown before the start time of an event when only a start time is present (e.g. \"From 09:00\"). Supports localization."
        },
        new()
        {
            Name = "EventTimeUntilText",
            Type = "string",
            DefaultValue = "Until",
            Description = "The text shown before the end time of an event when only an end time is present (e.g. \"Until 17:00\"). Supports localization."
        },
        new()
        {
            Name = "FirstDayOfWeek",
            Type = "DayOfWeek?",
            DefaultValue = "null",
            Description = "Overrides the first day of the week in the day picker. If not set, the first day of the week of the Culture is used."
        },
        new()
        {
            Name = "FixedWeeks",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the day picker should always render six weeks, filling the extra rows with the days of the adjacent months, to keep the calendar height fixed while navigating between months. It is always on when MonthCount renders more than one month, so the months keep an even height next to each other."
        },
        new()
        {
            Name = "FooterTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Rendered under the pickers, inside the root of the calendar: the place for the actions a calendar is often given of its own, such as a Clear button or a summary of the selection."
        },
        new()
        {
            Name = "GetDayClass",
            Type = "Func<DateTimeOffset, string?>?",
            DefaultValue = "null",
            Description = "Custom function to provide additional CSS classes for each day button of the calendar. Called with the day at midnight in the TimeZone, for every day drawn on every render."
        },
        new()
        {
            Name = "GoToNextMonthTitle",
            Type = "string",
            DefaultValue = "Go to next month",
            Description = "The title (tooltip) and the accessible name of the Go to next month button."
        },
        new()
        {
            Name = "GoToNextYearRangeTitle",
            Type = "string",
            DefaultValue = "Next year range {0} - {1}",
            Description = "The title (tooltip) and the accessible name of the Go to next year range button, where {0} and {1} are the first and last years of the next range."
        },
        new()
        {
            Name = "GoToNextYearTitle",
            Type = "string",
            DefaultValue = "Go to next year {0}",
            Description = "The title (tooltip) and the accessible name of the Go to next year button of the month picker, where {0} is the next year."
        },
        new()
        {
            Name = "GoToPrevMonthTitle",
            Type = "string",
            DefaultValue = "Go to previous month",
            Description = "The title (tooltip) and the accessible name of the Go to previous month button."
        },
        new()
        {
            Name = "GoToPrevYearRangeTitle",
            Type = "string",
            DefaultValue = "Previous year range {0} - {1}",
            Description = "The title (tooltip) and the accessible name of the Go to previous year range button, where {0} and {1} are the first and last years of the previous range."
        },
        new()
        {
            Name = "GoToPrevYearTitle",
            Type = "string",
            DefaultValue = "Go to previous year {0}",
            Description = "The title (tooltip) and the accessible name of the Go to previous year button of the month picker, where {0} is the previous year."
        },
        new()
        {
            Name = "GoToTodayIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the GoToToday button using custom CSS classes for external icon libraries. Takes precedence over GoToTodayIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "GoToTodayIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the GoToToday button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "GoToTodayTitle",
            Type = "string",
            DefaultValue = "Go to today",
            Description = "The title (tooltip) and the accessible name of the GoToToday button."
        },
        new()
        {
            Name = "HeaderTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Rendered above the pickers, inside the root of the calendar: the place for a caption or a legend of its own, before the day, month and year grids."
        },
        new()
        {
            Name = "HideTimePickerIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the HideTimePicker button using custom CSS classes for external icon libraries. Takes precedence over HideTimePickerIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "HideTimePickerIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the HideTimePicker button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "HideTimePickerTitle",
            Type = "string",
            DefaultValue = "Hide time picker",
            Description = "The title (tooltip) and the accessible name of the button that closes the overlay time picker."
        },
        new()
        {
            Name = "HighlightCurrentMonth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the month picker should highlight the month of today (or of Today) while its year is on screen, painted with the Color."
        },
        new()
        {
            Name = "HighlightedDates",
            Type = "IEnumerable<DateTimeOffset>?",
            DefaultValue = "null",
            Description = "The list of dates that are highlighted (marked) in the day picker, without disabling them. Compared by day in the TimeZone; the time of day is ignored."
        },
        new()
        {
            Name = "HighlightSelectedMonth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the month picker should highlight the month on screen (the displayed month, not the month of the value)."
        },
        new()
        {
            Name = "HighlightToday",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the day picker should highlight today's day. It only affects the visual style of the day cell; the accessibility attributes still report the day as the current date."
        },
        new()
        {
            Name = "HourStep",
            Type = "int",
            DefaultValue = "1",
            Description = "The step, in hours, the spin buttons move the hour by. A step greater than 1 lays a grid over the day, starting at midnight, that every hour the picker produces sits on. The buttons, the keys and what is typed into the hour are all held to it.",
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the calendar as invalid, giving a value rejected by something other than the cascading EditContext the same look and the same aria-invalid that a failing data annotation gives it. Pair it with ErrorMessage to say what is wrong; a message on its own already implies this state.",
        },
        new()
        {
            Name = "InvalidErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The custom validation error message for a value given as text that cannot be parsed with the DateFormat, in place of \"The {field} field is not valid.\"."
        },
        new()
        {
            Name = "IsDateDisabled",
            Type = "Func<DateTimeOffset, bool>?",
            DefaultValue = "null",
            Description = "Custom function to determine if a specific date is disabled (not selectable) in the calendar. Called with the day at midnight in the TimeZone, for every day drawn on every render."
        },
        new()
        {
            Name = "MaxDate",
            Type = "DateTimeOffset?",
            DefaultValue = "null",
            Description = "The maximum allowable date of the calendar. The days after it are ruled out as a whole, and the day it itself falls on stays selectable; where a time picker is on screen, the time the bound carries bounds the hours of that day too."
        },
        new()
        {
            Name = "MinDate",
            Type = "DateTimeOffset?",
            DefaultValue = "null",
            Description = "The minimum allowable date of the calendar. The days before it are ruled out as a whole, and the day it itself falls on stays selectable; where a time picker is on screen, the time the bound carries bounds the hours of that day too."
        },
        new()
        {
            Name = "MinuteStep",
            Type = "int",
            DefaultValue = "1",
            Description = "The step, in minutes, the spin buttons move the minute by. A step greater than 1 lays a grid over the hour, starting at the top of it, that every minute the picker produces sits on - which is what turns it into a five-minute or quarter-hour picker. The buttons, the keys and what is typed into the minute are all held to it.",
        },
        new()
        {
            Name = "MonthCellTemplate",
            Type = "RenderFragment<DateTimeOffset>?",
            DefaultValue = "null",
            Description = "Used to customize how content inside the month cell is rendered. The context is the first day of the month in the year on screen; the cell is named by the text the template shows, with the full month name as its title."
        },
        new()
        {
            Name = "MonthCount",
            Type = "int",
            DefaultValue = "1",
            Description = "The number of consecutive months rendered side by side in the day picker (1 to 3), which turns the calendar into a view of a whole season - the arrow keys, the selection and the events carry on across the months of it. More than one month always renders six week rows and never the days of the adjacent months, and the months stack instead of overflowing when the width they are given cannot fit them.",
        },
        new()
        {
            Name = "MonthPickerToggleTitle",
            Type = "string",
            DefaultValue = "{0}, change month",
            Description = "The title (tooltip) and the accessible name of the month title button that opens the month picker when it is an overlay, where {0} is the month title."
        },
        new()
        {
            Name = "NextMonthNavIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the Go to next month button using custom CSS classes for external icon libraries. Takes precedence over NextMonthNavIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "NextMonthNavIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the Go to next month button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "NextYearNavIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the Go to next year button using custom CSS classes for external icon libraries. Takes precedence over NextYearNavIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "NextYearNavIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the Go to next year button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "NextYearRangeNavIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the Go to next year range button using custom CSS classes for external icon libraries. Takes precedence over NextYearRangeNavIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "NextYearRangeNavIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the Go to next year range button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "NowButtonIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the now button using custom CSS classes for external icon libraries. Takes precedence over NowButtonIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "NowButtonIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the now button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "NowButtonTitle",
            Type = "string",
            DefaultValue = "Go to now",
            Description = "The title (tooltip) and the accessible name of the now button."
        },
        new()
        {
            Name = "OnMonthChange",
            Type = "EventCallback<DateTimeOffset>",
            Description = "Callback for when the displayed month of the day picker changes. The argument is the first day of the newly displayed month."
        },
        new()
        {
            Name = "OnSelectDate",
            Type = "EventCallback<DateTimeOffset?>",
            Description = "Callback for when the user selects a date, with the new value - null when AllowDeselect clears it. It is not raised for a value set from code."
        },
        new()
        {
            Name = "PagedNavigation",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the previous and next navigation buttons move the calendar by all of its rendered months instead of one, so consecutive pages of a multi-month calendar never overlap. It has no effect when MonthCount renders a single month.",
        },
        new()
        {
            Name = "PrevMonthNavIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the Go to previous month button using custom CSS classes for external icon libraries. Takes precedence over PrevMonthNavIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "PrevMonthNavIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the Go to previous month button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "PrevYearNavIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the Go to previous year button using custom CSS classes for external icon libraries. Takes precedence over PrevYearNavIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "PrevYearNavIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the Go to previous year button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "PrevYearRangeNavIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the Go to previous year range button using custom CSS classes for external icon libraries. Takes precedence over PrevYearRangeNavIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "PrevYearRangeNavIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the Go to previous year range button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "SelectedDateAriaAtomic",
            Type = "string",
            DefaultValue = "Selected date {0}",
            Description = "The template of the text a screen reader is given when the selection changes, where {0} is the selected date written with the DateFormat. Nothing is announced while no date is selected."
        },
        new()
        {
            Name = "ShowEventDetails",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether clicking a day that carries events opens the modal dialog listing them. The day is selected either way; turning this off leaves the events to the indicator, the tooltip and whatever the page itself shows for the selected day."
        },
        new()
        {
            Name = "ShowGoToToday",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the GoToToday button should be shown or not. The button only brings the view back to the month of today; it never selects a day."
        },
        new()
        {
            Name = "ShowMonthPicker",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the month picker is shown or hidden. Hidden, the arrows are the only way to change the month."
        },
        new()
        {
            Name = "ShowMonthPickerAsOverlay",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the month picker is laid over the day grid, opened from the month title, instead of being shown beside it."
        },
        new()
        {
            Name = "ShowNowButton",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the now button of the time picker should be shown or not. The button sets the hour and minute to now, kept inside the bounds, without changing the day."
        },
        new()
        {
            Name = "ShowOutsideDays",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the days of the previous and next months should be shown in the day picker. It has no effect when MonthCount renders more than one month, since those days would then show up in two grids at once."
        },
        new()
        {
            Name = "ShowTimePicker",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the time picker should be shown or not. Beside the day grid it takes the place of the month picker, which then opens from the month title. With no value it only holds the time the next picked day takes."
        },
        new()
        {
            Name = "ShowTimePickerAsOverlay",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the time picker is laid over the day grid, opened from a clock button, instead of being shown beside it."
        },
        new()
        {
            Name = "ShowTimePickerIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the ShowTimePicker button using custom CSS classes for external icon libraries. Takes precedence over ShowTimePickerIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "ShowTimePickerIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the ShowTimePicker button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "ShowTimePickerTitle",
            Type = "string",
            DefaultValue = "Show time picker",
            Description = "The title (tooltip) and the accessible name of the clock button that opens the overlay time picker."
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the pickers, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the calendar. The days grid references them through aria-describedby, so they are read out whenever the grid is entered; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage or ErrorMessageTemplate of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "ShowWeekNumbers",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the week number (weeks 1 to 53) should be shown before each week row."
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the calendar, which scales its cells and their text. An explicit value wins over the --bit-Calendar-day-size and --bit-Calendar-day-font-size variables; left unset, the calendar is medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum",
        },
        new()
        {
            Name = "StartingValue",
            Type = "DateTimeOffset?",
            DefaultValue = "null",
            Description = "Specifies the date and time of the calendar when it is showing without any selected value: the month it opens on and the time the time picker starts from. It never sets the value.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitCalendarClassStyles",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the BitCalendar.",
            Href = "#calendar-class-styles",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "TimeFormat",
            Type = "BitTimeFormat",
            DefaultValue = "BitTimeFormat.TwentyFourHours",
            Description = "The time format of the time-picker, 24H or 12H. TwelveHours adds an AM/PM pair written with the designators of the Culture; the value is the same either way.",
            LinkType = LinkType.Link,
            Href = "#time-format-enum"
        },
        new()
        {
            Name = "TimePickerDecreaseHourIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the decrease-hour button using custom CSS classes for external icon libraries. Takes precedence over TimePickerDecreaseHourIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "TimePickerDecreaseHourIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the decrease-hour button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "TimePickerDecreaseHourTitle",
            Type = "string",
            DefaultValue = "Decrease hour",
            Description = "The title (tooltip) and the accessible name of the time-picker's decrease-hour button."
        },
        new()
        {
            Name = "TimePickerDecreaseMinuteIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the decrease-minute button using custom CSS classes for external icon libraries. Takes precedence over TimePickerDecreaseMinuteIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "TimePickerDecreaseMinuteIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the decrease-minute button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "TimePickerDecreaseMinuteTitle",
            Type = "string",
            DefaultValue = "Decrease minute",
            Description = "The title (tooltip) and the accessible name of the time-picker's decrease-minute button."
        },
        new()
        {
            Name = "TimePickerHourTitle",
            Type = "string",
            DefaultValue = "Hour",
            Description = "The title (tooltip) and the accessible name of the time-picker's hour input."
        },
        new()
        {
            Name = "TimePickerIncreaseHourIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the increase-hour button using custom CSS classes for external icon libraries. Takes precedence over TimePickerIncreaseHourIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "TimePickerIncreaseHourIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the increase-hour button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "TimePickerIncreaseHourTitle",
            Type = "string",
            DefaultValue = "Increase hour",
            Description = "The title (tooltip) and the accessible name of the time-picker's increase-hour button."
        },
        new()
        {
            Name = "TimePickerIncreaseMinuteIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display in the increase-minute button using custom CSS classes for external icon libraries. Takes precedence over TimePickerIncreaseMinuteIconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info"
        },
        new()
        {
            Name = "TimePickerIncreaseMinuteIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display in the increase-minute button from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography"
        },
        new()
        {
            Name = "TimePickerIncreaseMinuteTitle",
            Type = "string",
            DefaultValue = "Increase minute",
            Description = "The title (tooltip) and the accessible name of the time-picker's increase-minute button."
        },
        new()
        {
            Name = "TimePickerMinuteTitle",
            Type = "string",
            DefaultValue = "Minute",
            Description = "The title (tooltip) and the accessible name of the time-picker's minute input."
        },
        new()
        {
            Name = "TimeZone",
            Type = "TimeZoneInfo?",
            DefaultValue = "null",
            Description = "The time zone the days, today, the bounds and the time picker are read in, and a picked value is written in (with the zone's offset on that day). Defaults to TimeZoneInfo.Local, which is the server's zone in an app rendered on the server."
        },
        new()
        {
            Name = "Today",
            Type = "DateTimeOffset?",
            DefaultValue = "null",
            Description = "Overrides the current date and time considered as \"today\" and \"now\" in the calendar (useful for testing or custom time providers). A calendar with no value opens on the month of it; a later change moves the day highlighted as today without paging the calendar away from the month on screen."
        },
        new()
        {
            Name = "WeekNumberRule",
            Type = "CalendarWeekRule?",
            DefaultValue = "null",
            Description = "The rule used to calculate the week numbers shown by ShowWeekNumbers, with the culture's calendar and the first day of the week. Defaults to the FirstFullWeek rule."
        },
        new()
        {
            Name = "WeekNumbersHeaderTitle",
            Type = "string",
            DefaultValue = "Week",
            Description = "The accessible name of the column header above the week numbers, which shows a number sign (#)."
        },
        new()
        {
            Name = "WeekNumberTitle",
            Type = "string",
            DefaultValue = "Week number {0}",
            Description = "The title (tooltip) and the accessible name of each week number, where {0} is the number."
        },
        new()
        {
            Name = "YearCellTemplate",
            Type = "RenderFragment<int>?",
            DefaultValue = "null",
            Description = "Used to customize how content inside the year cell is rendered. The context is the year number in the culture's calendar."
        },
        new()
        {
            Name = "YearPickerToggleTitle",
            Type = "string",
            DefaultValue = "{0}, change year",
            Description = "The title (tooltip) and the accessible name of the year title button of the month picker that opens the year grid, where {0} is the year."
        },
        new()
        {
            Name = "YearRangePickerToggleTitle",
            Type = "string",
            DefaultValue = "{0} - {1}, change month",
            Description = "The title (tooltip) and the accessible name of the range title button of the year grid, which goes back to the month grid, where {0} and {1} are the first and last years of the range."
        }
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitTimeFormat(),
        DemoSharedEnums.BitSize()
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "calendar-class-styles",
            Title = "BitCalendarClassStyles",
            Parameters =
            [
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the BitCalendar."
                },
                new()
                {
                    Name = "Container",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the main container of the BitCalendar."
                },
                new()
                {
                    Name = "Header",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the wrapper of the HeaderTemplate of the BitCalendar."
                },
                new()
                {
                    Name = "Footer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the wrapper of the FooterTemplate of the BitCalendar."
                },
                new()
                {
                    Name = "ErrorMessageContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message container of the calendar.",
                },
                new()
                {
                    Name = "ErrorMessage",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message text of the calendar.",
                },
                new()
                {
                    Name = "DayPickerWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the day-picker's wrapper of the BitCalendar."
                },
                new()
                {
                    Name = "DayPickerHeader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the day-picker's header of the BitCalendar."
                },
                new()
                {
                    Name = "DayPickerMonth",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the day-picker's month of the BitCalendar."
                },
                new()
                {
                    Name = "DayPickerNavWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the wrapper of the day-picker's nav buttons of the BitCalendar."
                },
                new()
                {
                    Name = "PrevMonthNavButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to previous month button of the BitCalendar."
                },
                new()
                {
                    Name = "PrevMonthNavIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to previous month icon of the BitCalendar."
                },
                new()
                {
                    Name = "GoToTodayButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to today button of the BitCalendar."
                },
                new()
                {
                    Name = "GoToTodayIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to today icon of the BitCalendar."
                },
                new()
                {
                    Name = "NowButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to now button of the BitCalendar."
                },
                new()
                {
                    Name = "NowButtonIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to now icon of the BitCalendar."
                },
                new()
                {
                    Name = "HideTimePickerButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the hide time-picker button of the BitCalendar."
                },
                new()
                {
                    Name = "HideTimePickerIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the hide time-picker icon of the BitCalendar."
                },
                new()
                {
                    Name = "NextMonthNavButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to next month button of the BitCalendar."
                },
                new()
                {
                    Name = "NextMonthNavIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to next month icon of the BitCalendar."
                },
                new()
                {
                    Name = "DaysGrid",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the days' grid of the BitCalendar."
                },
                new()
                {
                    Name = "DaysHeaderRow",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the header row of the days of the BitCalendar."
                },
                new()
                {
                    Name = "WeekNumbersHeader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the header of the week numbers of the BitCalendar."
                },
                new()
                {
                    Name = "DayNameHeader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the weekday-name headers of the BitCalendar."
                },
                new()
                {
                    Name = "DaysRow",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each row of the days of the BitCalendar."
                },
                new()
                {
                    Name = "WeekNumber",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the week number of the BitCalendar."
                },
                new()
                {
                    Name = "DayButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each day button of the BitCalendar."
                },
                new()
                {
                    Name = "TodayDayButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for today day button of the BitCalendar."
                },
                new()
                {
                    Name = "SelectedDayButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for selected day button of the BitCalendar."
                },
                new()
                {
                    Name = "HighlightedDayButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for highlighted day buttons of the BitCalendar."
                },
                new()
                {
                    Name = "TimeInputContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's input container of the BitCalendar."
                },
                new()
                {
                    Name = "HourInputContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's hour input container of the BitCalendar."
                },
                new()
                {
                    Name = "MinuteInputContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's minute input container of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's wrapper of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerHourInput",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's hour input of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerHourMinuteSeparator",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's hour/minute separator of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerMinuteInput",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's minute input of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerIncreaseHourButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's increase hour button of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerIncreaseHourIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's increase hour icon of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerDecreaseHourButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's decrease hour button of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerDecreaseHourIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's decrease hour icon of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerIncreaseMinuteButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's increase minute button of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerIncreaseMinuteIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's increase minute icon of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerDecreaseMinuteButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's decrease minute button of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerDecreaseMinuteIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's decrease minute icon of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerAmPmContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's Am Pm container of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerAmButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's Am button of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerPmButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's Pm button of the BitCalendar."
                },
                new()
                {
                    Name = "Divider",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the main divider of the BitCalendar."
                },
                new()
                {
                    Name = "YearMonthPickerWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the year-month-picker's wrapper of the BitCalendar."
                },
                new()
                {
                    Name = "MonthPickerHeader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the month-picker's header of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerHeader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the time-picker's header of the BitCalendar."
                },
                new()
                {
                    Name = "YearPickerToggleButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the year-picker's toggle button of the BitCalendar."
                },
                new()
                {
                    Name = "ShowTimePickerButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the show time-picker button of the BitCalendar."
                },
                new()
                {
                    Name = "ShowTimePickerIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the show time-picker icon of the BitCalendar."
                },
                new()
                {
                    Name = "MonthPickerNavWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the wrapper of the month-picker's nav buttons of the BitCalendar."
                },
                new()
                {
                    Name = "TimePickerNavWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the wrapper of the time-picker's nav buttons of the BitCalendar."
                },
                new()
                {
                    Name = "PrevYearNavButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to previous year button of the BitCalendar."
                },
                new()
                {
                    Name = "PrevYearNavIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to previous year icon of the BitCalendar."
                },
                new()
                {
                    Name = "NextYearNavButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to next year button of the BitCalendar."
                },
                new()
                {
                    Name = "NextYearNavIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to next year icon of the BitCalendar."
                },
                new()
                {
                    Name = "MonthsRow",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each row of the months of the BitCalendar."
                },
                new()
                {
                    Name = "MonthButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each month button of the BitCalendar."
                },
                new()
                {
                    Name = "YearPickerHeader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the year-picker's header of the BitCalendar."
                },
                new()
                {
                    Name = "MonthPickerToggleButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the month-picker's toggle button of the BitCalendar."
                },
                new()
                {
                    Name = "YearPickerNavWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the wrapper of the year-picker nav buttons of the BitCalendar."
                },
                new()
                {
                    Name = "PrevYearRangeNavButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to previous year-range button of the BitCalendar."
                },
                new()
                {
                    Name = "PrevYearRangeNavIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to previous year-range icon of the BitCalendar."
                },
                new()
                {
                    Name = "NextYearRangeNavButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to next year-range button of the BitCalendar."
                },
                new()
                {
                    Name = "NextYearRangeNavIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Go to next year-range icon of the BitCalendar."
                },
                new()
                {
                    Name = "YearsRow",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each row of the years of the BitCalendar."
                },
                new()
                {
                    Name = "YearButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each year button of the BitCalendar."
                },
                new()
                {
                    Name = "EventIndicators",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the row of event indicator dots on a day of the BitCalendar."
                },
                new()
                {
                    Name = "EventIndicator",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each event indicator dot of the BitCalendar."
                },
                new()
                {
                    Name = "EventModalOverlay",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the event modal overlay of the BitCalendar."
                },
                new()
                {
                    Name = "EventModalContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the event modal container of the BitCalendar."
                },
                new()
                {
                    Name = "EventModalHeader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the event modal header of the BitCalendar."
                },
                new()
                {
                    Name = "EventModalCloseButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the event modal close button of the BitCalendar."
                },
                new()
                {
                    Name = "EventList",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the list of events in the event modal of the BitCalendar."
                },
                new()
                {
                    Name = "EventItem",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each event item in the event modal of the BitCalendar."
                },
                new()
                {
                    Name = "EventItemTitle",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the event item title in the event modal of the BitCalendar."
                },
                new()
                {
                    Name = "EventItemTime",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the event item time range in the event modal of the BitCalendar."
                },
                new()
                {
                    Name = "EventItemBody",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the event item body in the event modal of the BitCalendar."
                }
            ]
        },
        new()
        {
            Id = "calendar-event",
            Title = "BitCalendarEvent",
            Parameters =
            [
                new()
                {
                    Name = "Title",
                    Type = "string",
                    DefaultValue = "",
                    Description = "The title of the event."
                },
                new()
                {
                    Name = "Body",
                    Type = "string",
                    DefaultValue = "",
                    Description = "The full body/description text of the event."
                },
                new()
                {
                    Name = "Date",
                    Type = "DateOnly",
                    DefaultValue = "default",
                    Description = "The date on which the event occurs."
                },
                new()
                {
                    Name = "Color",
                    Type = "BitColor?",
                    DefaultValue = "null",
                    Description = "The color of the indicator dot the event puts on its day. Without one the dot takes the color of the calendar itself.",
                    LinkType = LinkType.Link,
                    Href = "#color-enum"
                },
                new()
                {
                    Name = "StartTime",
                    Type = "TimeOnly?",
                    DefaultValue = "null",
                    Description = "The optional start time of the event."
                },
                new()
                {
                    Name = "EndTime",
                    Type = "TimeOnly?",
                    DefaultValue = "null",
                    Description = "The optional end time of the event."
                }
            ]
        },
        new()
        {
            Id = "bit-icon-info",
            Title = "BitIconInfo",
            Parameters =
            [
               new()
               {
                   Name = "Name",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the name of the icon."
               },
               new()
               {
                   Name = "BaseClass",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the base CSS class for the icon. For built-in Fluent UI icons, this defaults to \"bit-icon\". For external icon libraries like FontAwesome, you might set this to \"fa\" or leave empty."
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the CSS class prefix used before the icon name. For built-in Fluent UI icons, this defaults to \"bit-icon--\". For external icon libraries, you might set this to \"fa-\" or leave empty."
               },
            ]
        },
    ];




    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "FocusAsync",
            Type = "ValueTask",
            Description = "Gives focus to the calendar: the day of the day grid that is in the tab sequence, or the month, the year or the hour input when the day grid is not the picker on screen.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-Calendar-background",
            DefaultValue = "transparent",
            Description = "Background behind the whole calendar, including the area around the pickers.",
        },
        new()
        {
            Name = "--bit-Calendar-radius",
            DefaultValue = "--bit-shp-radius-control",
            Description = "Corner radius of the calendar, which the overlay of the event details dialog follows.",
        },
        new()
        {
            Name = "--bit-Calendar-padding",
            DefaultValue = "8px * 1.5 (the spacing unit)",
            Description = "Padding of each picker pane - the day grid, the month and year grids, the time picker - and of the HeaderTemplate and FooterTemplate wrappers.",
        },
        new()
        {
            Name = "--bit-Calendar-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text color of the cells, the headers and the navigation buttons. The selected day, today and a disabled cell paint their own through the variables below.",
        },
        new()
        {
            Name = "--bit-Calendar-divider-color",
            DefaultValue = "--bit-clr-brd-sec",
            Description = "Color of the rule between the panes, of the one beside the week numbers, and of the borders inside the event details dialog.",
        },
        new()
        {
            Name = "--bit-Calendar-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Color of the keyboard focus ring drawn around every cell and button of the calendar. The Color parameter wins over it, and so does an invalid value, which draws the ring in --bit-clr-err-focus. While it is unset, every focus ring held off its element is the library's own --bit-shd-focus-ring; the ones drawn flush against a cell or a field keep this color.",
        },
        new()
        {
            Name = "--bit-Calendar-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "Text color of a disabled cell, and of every part of a calendar whose Disabled is true.",
        },
        new()
        {
            Name = "--bit-Calendar-invalid-color",
            DefaultValue = "--bit-clr-err / --bit-clr-err-focus / --bit-clr-err-fg",
            Description = "Outline around the pickers and focus ring of an invalid calendar, and its error message.",
        },
        new()
        {
            Name = "--bit-Calendar-hover-background",
            DefaultValue = "--bit-clr-bg-pri-hover",
            Description = "Background of a cell or button on hover (pointer devices only).",
        },
        new()
        {
            Name = "--bit-Calendar-active-background",
            DefaultValue = "--bit-clr-bg-pri-active",
            Description = "Background of a cell or button while pressed.",
        },
        new()
        {
            Name = "--bit-Calendar-day-size",
            DefaultValue = "8px * 3.5 (the spacing unit)",
            Description = "Width and height of a day cell. The week numbers, the weekday headers, the empty cells and the navigation buttons all take it, so the whole day grid stays in step. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Calendar-day-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of the day cells and of the headers and week numbers that line up with them. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Calendar-day-radius",
            DefaultValue = "--bit-shp-radius-control",
            Description = "Corner radius of a day cell, which the month, year, navigation and time-picker buttons share. Set it to 999px for round days.",
        },
        new()
        {
            Name = "--bit-Calendar-outside-day-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Text color of a day of the previous or next month while ShowOutsideDays is on.",
        },
        new()
        {
            Name = "--bit-Calendar-selected-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Background of the selected day, and of the displayed month while HighlightSelectedMonth is on.",
        },
        new()
        {
            Name = "--bit-Calendar-selected-color",
            DefaultValue = "--bit-Calendar-color",
            Description = "Text color of the selected day, for a filled selection that needs its own contrast.",
        },
        new()
        {
            Name = "--bit-Calendar-selected-border-color",
            DefaultValue = "--bit-clr-brd-pri",
            Description = "Color of the ring drawn around the selected day. Set it to transparent for a selection carried by its background alone.",
        },
        new()
        {
            Name = "--bit-Calendar-today-background",
            DefaultValue = "--bit-clr-pri",
            Description = "Background of today, of the current month while HighlightCurrentMonth is on, and of the AM/PM button that is in force. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Calendar-today-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Text color of today, of the highlighted current month and of the AM/PM button that is in force. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Calendar-today-hover-background",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Background of today on hover (pointer devices only), which the highlighted current month and the AM/PM button that is in force share. Set it alongside --bit-Calendar-today-background so the hover does not fall back to the primary color. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Calendar-today-active-background",
            DefaultValue = "--bit-clr-pri-active",
            Description = "Background of today while pressed, which the AM/PM button that is in force shares. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Calendar-today-radius",
            DefaultValue = "--bit-shp-radius-full",
            Description = "Corner radius of today, which is a circle by default.",
        },
        new()
        {
            Name = "--bit-Calendar-highlighted-background",
            DefaultValue = "--bit-clr-bg-ter",
            Description = "Background of a day listed in HighlightedDates.",
        },
        new()
        {
            Name = "--bit-Calendar-week-number-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Text color of a week number.",
        },
        new()
        {
            Name = "--bit-Calendar-week-number-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Background of the week-number column.",
        },
        new()
        {
            Name = "--bit-Calendar-event-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Color of an indicator dot whose event named no Color of its own. On today it falls to the on-color instead, which is what reads against the cell. The Color parameter wins over it; an event's own Color wins over both.",
        },
        new()
        {
            Name = "--bit-Calendar-event-size",
            DefaultValue = "8px * 0.5 (the spacing unit)",
            Description = "Diameter of each indicator dot on a day that carries events.",
        },
        new()
        {
            Name = "--bit-Calendar-event-gap",
            DefaultValue = "8px * 0.25 (the spacing unit)",
            Description = "Space between the dots of a day that carries more than one event.",
        },
    ];




    private DateTimeOffset? selectedDate = new DateTimeOffset(2023, 8, 19, 0, 0, 0, DateTimeOffset.Now.Offset);

    private DateTimeOffset? deselectableDate = DateTimeOffset.Now;

    private DateTimeOffset? footerDate;

    // Two days on from today, so the sample below shows the filled selection and the square today as two
    // different cells rather than as one cell wearing both.
    private DateTimeOffset? cssVarsDate = DateTimeOffset.Now.AddDays(2);

    private DateTimeOffset? onSelectDate;

    private void HandleOnSelectDate(DateTimeOffset? date)
    {
        onSelectDate = date;
    }

    private string? openedEvent;
    private string eventsOfSelectedDay = "-";

    private void HandleOnEventDayClick(DateTimeOffset? date)
    {
        if (date is null)
        {
            eventsOfSelectedDay = "-";
            return;
        }

        var day = DateOnly.FromDateTime(date.Value.DateTime);
        var titles = calendarEvents.Where(e => e.Date == day).Select(e => e.Title).ToArray();

        eventsOfSelectedDay = titles.Length == 0 ? "none" : string.Join(", ", titles);
    }

    private List<BitCalendarEvent> calendarEvents =
    [
        new() { Title = "Team standup",
                Body = "Daily sync with the engineering team.",
                Date = DateOnly.FromDateTime(DateTime.Today),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(9, 30) },
        new() { Title = "Product review",
                Body = "Quarterly product review \u2014 prepare slides beforehand.",
                Date = DateOnly.FromDateTime(DateTime.Today),
                StartTime = new TimeOnly(14, 0),
                EndTime = new TimeOnly(15, 0) },
        new() { Title = "All-day workshop",
                Body = "Full-day frontend architecture workshop.",
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(3)) },
        new() { Title = "Retro",
                Body = "Sprint retrospective.",
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(3)),
                StartTime = new TimeOnly(16, 0),
                EndTime = new TimeOnly(17, 0) },
        new() { Title = "Client call",
                Body = "Introductory call with the new client.",
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(7)),
                StartTime = new TimeOnly(11, 30) }
    ];

    // The same week seen through a page that sorts its events by kind, so each dot says which kind it is.
    private List<BitCalendarEvent> coloredEvents =
    [
        new() { Title = "Release 2.4",
                Body = "Ship the release once the pipeline is green.",
                Color = BitColor.Success,
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(1)) },
        new() { Title = "On-call handover",
                Color = BitColor.Warning,
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
                StartTime = new TimeOnly(10, 0) },
        new() { Title = "Incident review",
                Color = BitColor.Error,
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
                StartTime = new TimeOnly(15, 0),
                EndTime = new TimeOnly(16, 0) },
        new() { Title = "Design sync",
                Color = BitColor.Info,
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(4)),
                StartTime = new TimeOnly(13, 0) }
    ];

    private CultureInfo culture = CultureInfo.CurrentUICulture;

    private bool showMonthPicker = true;
    private bool showMonthPickerAsOverlay;

    private DateTimeOffset? seasonDate;

    private readonly BitCalendarParams[] calendarParams =
    [
        new()
        {
            ShowWeekNumbers = true,
            FirstDayOfWeek = DayOfWeek.Monday,
            WeekNumberRule = CalendarWeekRule.FirstFourDayWeek,
            HighlightCurrentMonth = true,
            MinDate = DateTimeOffset.Now.AddMonths(-1),
            MaxDate = DateTimeOffset.Now.AddMonths(1),
        }
    ];

    private DateTimeOffset? selectedDateTime = DateTimeOffset.Now;
    private DateTimeOffset? boundedDateTime = DateTime.Today.AddHours(12);
    private DateTimeOffset boundedMinDate = DateTime.Today.AddHours(9).AddMinutes(30);
    private DateTimeOffset boundedMaxDate = DateTime.Today.AddDays(2).AddHours(17);
    private DateTimeOffset? startingValue = new DateTimeOffset(2020, 12, 4, 20, 45, 0, DateTimeOffset.Now.Offset);
    private DateTimeOffset? customToday = new DateTimeOffset(2021, 3, 15, 0, 0, 0, DateTimeOffset.Now.Offset);

    private DayOfWeek[] weekendDays = [DayOfWeek.Saturday, DayOfWeek.Sunday];

    private DateTimeOffset[] disabledDates =
    [
        DateTimeOffset.Now.AddDays(1),
        DateTimeOffset.Now.AddDays(2),
        DateTimeOffset.Now.AddDays(5)
    ];

    private DateTimeOffset[] highlightedDates =
    [
        DateTimeOffset.Now.AddDays(3),
        DateTimeOffset.Now.AddDays(7),
        DateTimeOffset.Now.AddDays(14)
    ];

    private DateTimeOffset? displayedMonth;

    private void HandleOnMonthChange(DateTimeOffset month)
    {
        displayedMonth = month;
    }

    private DateTimeOffset? timeZoneDate1;
    private DateTimeOffset? timeZoneDate2;

    private string SuccessMessage = string.Empty;
    private BitCalendarValidationModel validationModel = new();

    private async Task HandleValidSubmit()
    {
        SuccessMessage = "Form was submitted successfully!";
        await Task.Delay(3000);
        SuccessMessage = string.Empty;
        StateHasChanged();
    }

    private void HandleInvalidSubmit()
    {
        SuccessMessage = string.Empty;
    }

    private DateTimeOffset? appointmentDate = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private string? AppointmentError => appointmentDate?.DayOfWeek is DayOfWeek.Monday
                                            ? "The office is closed on Mondays. Pick another day."
                                            : null;
}
