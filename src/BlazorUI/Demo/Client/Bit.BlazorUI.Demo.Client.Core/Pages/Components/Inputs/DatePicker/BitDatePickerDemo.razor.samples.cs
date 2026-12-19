namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.DatePicker;

public partial class BitDatePickerDemo
{
    private readonly string example1RazorCode = @"
<BitDatePicker Label=""Basic DatePicker"" />
<BitDatePicker Label=""Disabled"" Disabled />
<BitDatePicker Label=""Required"" Required />
<BitDatePicker Label=""PlaceHolder"" Placeholder=""Select a date"" />
<BitDatePicker Label=""Week numbers"" ShowWeekNumbers />
<BitDatePicker Label=""Highlight months"" HighlightCurrentMonth HighlightSelectedMonth />
<BitDatePicker Label=""TimePicker"" ShowTimePicker />
<BitDatePicker Label=""Show clear button when has a value"" ShowClearButton />
<BitDatePicker Label=""Show close button"" ShowCloseButton />
<BitDatePicker Label=""AutoClose (false)"" AutoClose=""false"" />
<BitDatePicker Label=""AllowDeselect (re-select the selected day to clear)"" AllowDeselect AutoClose=""false"" />
<BitDatePicker Label=""StartingValue: December 2020, 20:45"" ShowTimePicker StartingValue=""startingValue"" />
<BitDatePicker Label=""Custom Today (March 2021)"" Today=""customToday"" />";

    private readonly string example1CsharpCode = @"
private DateTimeOffset? customToday = new DateTimeOffset(2021, 3, 15, 0, 0, 0, DateTimeOffset.Now.Offset);
private DateTimeOffset? startingValue = new DateTimeOffset(2020, 12, 4, 20, 45, 0, DateTimeOffset.Now.Offset);";

    private readonly string example2RazorCode = @"
<BitDatePicker AriaLabel=""Date within 5 days"" MinDate=""DateTimeOffset.Now.AddDays(-5)"" MaxDate=""DateTimeOffset.Now.AddDays(5)"" />
<BitDatePicker AriaLabel=""Date within the months around now"" MinDate=""DateTimeOffset.Now.AddMonths(-2)"" MaxDate=""DateTimeOffset.Now.AddMonths(1)"" />
<BitDatePicker AriaLabel=""Date within the years around now"" MinDate=""DateTimeOffset.Now.AddYears(-5)"" MaxDate=""DateTimeOffset.Now.AddYears(1)"" />

<BitDatePicker Label=""DisablePast (from today on)"" DisablePast />
<BitDatePicker Label=""DisableFuture (up to today)"" DisableFuture />";

    private readonly string example3RazorCode = @"
<BitDatePicker Label=""DisabledDaysOfWeek (weekends)"" DisabledDaysOfWeek=""@weekendDays"" />

<BitDatePicker Label=""DisabledDates (a few upcoming dates)"" DisabledDates=""@disabledDates"" />

<BitDatePicker Label=""IsDateDisabled (odd days)"" IsDateDisabled=""@(d => d.Day % 2 == 1)"" />";
    private readonly string example3CsharpCode = @"
private readonly DayOfWeek[] weekendDays = [DayOfWeek.Friday, DayOfWeek.Saturday];

private readonly DateTimeOffset[] disabledDates =
[
    DateTimeOffset.Now.AddDays(2),
    DateTimeOffset.Now.AddDays(3),
    DateTimeOffset.Now.AddDays(7)
];";

    private readonly string example4RazorCode = @"
<style>
    .sunday-cell {
        color: red;
    }
</style>


<BitDatePicker Label=""HighlightedDates"" HighlightedDates=""@highlightedDates"" />

<BitDatePicker Label=""GetDayClass (Sundays)""
               GetDayClass='@(d => d.DayOfWeek == DayOfWeek.Sunday ? ""sunday-cell"" : null)' />

<BitDatePicker Label=""HighlightToday (false)"" HighlightToday=""false"" />";
    private readonly string example4CsharpCode = @"
private readonly DateTimeOffset[] highlightedDates =
[
    DateTimeOffset.Now.AddDays(1),
    DateTimeOffset.Now.AddDays(5),
    DateTimeOffset.Now.AddDays(10)
];";

    private readonly string example5RazorCode = @"
<BitDatePicker Label=""FirstDayOfWeek (Monday)"" FirstDayOfWeek=""DayOfWeek.Monday"" />

<BitDatePicker Label=""ISO 8601 week numbers""
               ShowWeekNumbers
               FirstDayOfWeek=""DayOfWeek.Monday""
               WeekNumberRule=""CalendarWeekRule.FirstFourDayWeek"" />

<BitDatePicker Label=""ShowOutsideDays (false)"" ShowOutsideDays=""false"" />

<BitDatePicker Label=""FixedWeeks (always six weeks)"" FixedWeeks />

<BitDatePicker Label=""MonthCount (2)"" MonthCount=""2"" ShowMonthPicker=""false"" />

<BitDatePicker Label=""MonthCount (3) with PagedNavigation""
               MonthCount=""3""
               PagedNavigation
               ShowMonthPickerAsOverlay />";

    private readonly string example6RazorCode = @"
<BitDatePicker Label=""ShowMonthPicker"" ShowMonthPicker=""@isMonthPickerVisible"" />
<BitToggleButton OnText=""MonthPicker visible"" OffText=""MonthPicker hidden"" @bind-Checked=""@isMonthPickerVisible"" />

<BitDatePicker Label=""ShowMonthPickerAsOverlay"" ShowMonthPickerAsOverlay=""@showMonthPickerAsOverlay"" />
<BitToggleButton OnText=""Position overlay"" OffText=""Position besides"" @bind-Checked=""@showMonthPickerAsOverlay"" />";
    private readonly string example6CsharpCode = @"
private bool isMonthPickerVisible = true;
private bool showMonthPickerAsOverlay;";

    private readonly string example7RazorCode = @"
<BitDatePicker Label=""Basic time picker (24-hour)"" ShowTimePicker @bind-Value=""@selectedDateTime"" />
<div>Selected DateTime: @selectedDateTime.ToString()</div>

<BitDatePicker Label=""TimeFormat (12-hour with AM/PM)"" ShowTimePicker TimeFormat=""BitTimeFormat.TwelveHours"" />

<BitDatePicker Label=""ShowSeconds (SecondStep 15)"" ShowTimePicker ShowSeconds SecondStep=""15"" />

<BitDatePicker Label=""ShowTimePickerAsOverlay"" ShowTimePicker ShowTimePickerAsOverlay />

<BitDatePicker Label=""Without the now button"" ShowTimePicker ShowNowButton=""false"" />

<BitDatePicker Label=""HourStep 2 & MinuteStep 15"" ShowTimePicker HourStep=""2"" MinuteStep=""15"" />

<BitDatePicker Label=""Working hours only, no lunch hour""
               ShowTimePicker
               MinuteStep=""15""
               MinTime=""TimeSpan.FromHours(9)""
               MaxTime=""new TimeSpan(17, 30, 0)""
               AllowedHours=""@(h => h != 13)"" />

<BitDatePicker Label=""Nothing later than now (MaxDate)"" ShowTimePicker MaxDate=""DateTimeOffset.Now"" />

<BitDatePicker Label=""Slower press-and-hold spin""
               ShowTimePicker
               ContinuousSpinDelay=""800""
               ContinuousSpinInterval=""200"" />";
    private readonly string example7CsharpCode = @"
private DateTimeOffset? selectedDateTime;";

    private readonly string example8RazorCode = @"
<BitDatePicker Label=""DateFormat""
               DateFormat=""dd=MM(yy)""
               Placeholder=""Select a date"" />

<BitDatePicker Label=""Text input allowed""
               AllowTextInput
               DateFormat=""dd/MM/yyyy""
               Placeholder=""Enter a date (dd/MM/yyyy)"" />

<EditForm Model=""typedDateModel"">
    <BitDatePicker Label=""With custom error messages""
                   @bind-Value=""typedDateModel.Date""
                   ShowValidationMessage
                   AllowTextInput
                   DateFormat=""dd/MM/yyyy""
                   MinDate=""DateTimeOffset.Now.AddDays(-5)""
                   MaxDate=""DateTimeOffset.Now.AddDays(5)""
                   DisabledDaysOfWeek=""@weekendDays""
                   InvalidErrorMessage=""The date format must be dd/MM/yyyy.""
                   OutOfRangeErrorMessage=""Only the ±5 days around today are allowed.""
                   DisabledDateErrorMessage=""That day of the week is not available.""
                   Placeholder=""Enter a date (dd/MM/yyyy)"" />
</EditForm>";
    private readonly string example8CsharpCode = @"
public class TypedDateModel
{
    public DateTimeOffset? Date { get; set; }
}

private readonly TypedDateModel typedDateModel = new();
private readonly DayOfWeek[] weekendDays = [DayOfWeek.Friday, DayOfWeek.Saturday];";

    private readonly string example9RazorCode = @"
<BitDatePicker Label=""Two-way binding"" @bind-Value=""@selectedDate"" />
<div>Selected date: @selectedDate.ToString()</div>

<BitDatePicker Label=""DefaultValue & OnChange""
               DefaultValue=""DateTimeOffset.Now""
               OnChange=""v => changedDate = v"" />
<div>Changed date: @(changedDate?.ToString() ?? ""-"")</div>";
    private readonly string example9CsharpCode = @"
private DateTimeOffset? changedDate;
private DateTimeOffset? selectedDate = new DateTimeOffset(2020, 1, 17, 0, 0, 0, DateTimeOffset.Now.Offset);";

    private readonly string example10RazorCode = @"
<BitDatePicker Label=""fa-IR culture with Farsi names""
               GoToTodayTitle=""برو به امروز""
               Culture=""CultureInfoHelper.GetFaIrCultureWithFarsiNames()"" />

<BitDatePicker Label=""fa-IR culture with Fingilish names""
               GoToTodayTitle=""Boro be emrouz""
               Culture=""CultureInfoHelper.GetFaIrCultureWithFingilishNames()"" />

<BitDatePicker Label=""Every title and accessible name translated""
               ShowTimePicker
               ShowWeekNumbers
               ShowClearButton
               ShowCloseButton
               Culture=""CultureInfoHelper.GetFaIrCultureWithFarsiNames()""
               Placeholder=""یک تاریخ انتخاب کنید""
               CalloutAriaLabel=""تقویم""
               SelectedDateAriaAtomic=""تاریخ انتخاب‌شده {0}""
               ClearButtonTitle=""پاک کردن تاریخ""
               CloseButtonTitle=""بستن تقویم""
               GoToTodayTitle=""برو به امروز""
               GoToPrevMonthTitle=""ماه قبل""
               GoToNextMonthTitle=""ماه بعد""
               GoToPrevYearTitle=""سال قبل {0}""
               GoToNextYearTitle=""سال بعد {0}""
               GoToPrevYearRangeTitle=""بازه قبلی {0} - {1}""
               GoToNextYearRangeTitle=""بازه بعدی {0} - {1}""
               MonthPickerToggleTitle=""{0}، تغییر ماه""
               YearPickerToggleTitle=""{0}، تغییر سال""
               YearRangePickerToggleTitle=""{0} - {1}، تغییر ماه""
               WeekNumbersHeaderTitle=""هفته""
               WeekNumberTitle=""هفته {0}""
               NowButtonTitle=""برو به اکنون""
               ShowTimePickerTitle=""نمایش ساعت""
               HideTimePickerTitle=""پنهان کردن ساعت""
               TimePickerHourTitle=""ساعت""
               TimePickerMinuteTitle=""دقیقه""
               TimePickerIncreaseHourTitle=""افزایش ساعت""
               TimePickerDecreaseHourTitle=""کاهش ساعت""
               TimePickerIncreaseMinuteTitle=""افزایش دقیقه""
               TimePickerDecreaseMinuteTitle=""کاهش دقیقه"" />";

    private readonly string example11RazorCode = @"
<BitDatePicker AriaLabel=""Date and time in the local time zone"" @bind-Value=""@timeZoneDate1"" ShowTimePicker />
<div>Selected date: @timeZoneDate1?.ToString()</div>

@{
    TimeZoneInfo? timeZoneInfo = null;
    var allTimeZones = TimeZoneInfo.GetSystemTimeZones();
    if (allTimeZones.Count > 0)
    {
        timeZoneInfo = allTimeZones[0];
    }
}
@if (timeZoneInfo is not null) {
    <div>""@timeZoneInfo.Id"" TimeZone:</div><br/>
    <BitDatePicker AriaLabel=""Date and time in the chosen time zone"" TimeZone=""timeZoneInfo"" @bind-Value=""@timeZoneDate2"" ShowTimePicker />
    <div>Selected date: @timeZoneDate2?.ToString()</div>
}";
    private readonly string example11CsharpCode = @"
private DateTimeOffset? timeZoneDate1;
private DateTimeOffset? timeZoneDate2;";

    private readonly string example12RazorCode = @"
<BitDatePicker Label=""Basic DatePicker"" Standalone />
<BitDatePicker Label=""Disabled"" Disabled Standalone />

<BitDatePicker Label=""Week numbers, highlighted months and a time picker""
               Standalone
               ShowTimePicker
               ShowWeekNumbers
               HighlightCurrentMonth
               HighlightSelectedMonth />";

    private readonly string example13RazorCode = @"
<BitDatePicker @bind-Value=""monthPickerDate""
               Label=""MonthPicker""
               Placeholder=""Select a month""
               Mode=""BitDatePickerMode.MonthPicker"" />
<div>Selected date: @(monthPickerDate?.ToString(""yyyy/MM/dd"") ?? ""None"")</div>

<BitDatePicker Label=""MonthPicker with Min/Max and highlighting""
               Placeholder=""Select a month""
               Mode=""BitDatePickerMode.MonthPicker""
               HighlightCurrentMonth
               HighlightSelectedMonth
               MinDate=""DateTimeOffset.Now.AddMonths(-6)""
               MaxDate=""DateTimeOffset.Now.AddMonths(6)"" />

<BitDatePicker @bind-Value=""yearPickerDate""
               Label=""YearPicker (year of birth)""
               Placeholder=""Select a year""
               Mode=""BitDatePickerMode.YearPicker""
               DisableFuture />
<div>Selected date: @(yearPickerDate?.ToString(""yyyy/MM/dd"") ?? ""None"")</div>

<BitDatePicker Standalone
               Label=""Standalone MonthPicker""
               Mode=""BitDatePickerMode.MonthPicker"" />

<BitDatePicker Standalone
               Label=""Standalone YearPicker""
               Mode=""BitDatePickerMode.YearPicker"" />";
    private readonly string example13CsharpCode = @"
private DateTimeOffset? monthPickerDate;
private DateTimeOffset? yearPickerDate;";

    private readonly string example14RazorCode = @"
<BitDatePicker Label=""Basic"" ReadOnly @bind-Value=""readOnlyDate"" />
<BitDatePicker Label=""Text input allowed"" ReadOnly AllowTextInput @bind-Value=""readOnlyDate"" />
<BitDatePicker Label=""Standalone"" ReadOnly Standalone @bind-Value=""readOnlyDate"" />
<BitDatePicker Label=""Standalone with TimePicker"" ReadOnly ShowTimePicker Standalone @bind-Value=""readOnlyDate"" />";
    private readonly string example14CsharpCode = @"
private DateTimeOffset? readOnlyDate = DateTimeOffset.Now;";

    private readonly string example15RazorCode = @"
<style>
    .day-cell {
        width: 28px;
        height: 28px;
        position: relative;
    }

    .weekend-cell {
        color: red;
    }

    .badge {
        top: 2px;
        right: 2px;
        width: 8px;
        height: 8px;
        position: absolute;
        border-radius: 50%;
        background-color: red;
    }

    .year-suffix {
        position: absolute;
        bottom: 10px;
        right: -12px;
        height: 12px;
        color: gray;
        font-size: 8px;
    }

    .callout-header {
        font-weight: 600;
        text-align: center;
        padding: 0.5rem 1rem;
        border-bottom: 1px solid gray;
    }

    .callout-footer {
        display: flex;
        padding: 0.25rem;
        justify-content: space-around;
        border-top: 1px solid gray;
    }
</style>


<BitDatePicker>
    <LabelTemplate>
        Custom label <BitIcon IconName=""@BitIconName.Calendar"" />
    </LabelTemplate>
</BitDatePicker>

<BitDatePicker Label=""DayCellTemplate"">
    <DayCellTemplate>
        <span class=""day-cell@(context.DayOfWeek == DayOfWeek.Sunday ? "" weekend-cell"" : null)"">
            @context.Day

            @if (context.Day % 5 is 0)
            {
                <span class=""badge""></span>
            }
        </span>
    </DayCellTemplate>
</BitDatePicker>

<BitDatePicker Label=""MonthCellTemplate"">
    <MonthCellTemplate>
        <div style=""padding:3px;color:black;background:@(context.Month == 1 ? ""lightcoral"" : ""yellowgreen"")"">
            @culture.DateTimeFormat.GetAbbreviatedMonthName(context.Month)
        </div>
    </MonthCellTemplate>
</BitDatePicker>

<BitDatePicker Label=""YearCellTemplate"">
    <YearCellTemplate>
        <span style=""position: relative"">
            @context
            <span class=""year-suffix"">AC</span>
        </span>
    </YearCellTemplate>
</BitDatePicker>

<BitDatePicker @ref=""presetsPicker"" @bind-Value=""presetsValue"" Label=""Callout header & footer (presets)"">
    <CalloutHeaderTemplate>
        <div class=""callout-header"">Pick your appointment</div>
    </CalloutHeaderTemplate>
    <CalloutFooterTemplate>
        <div class=""callout-footer"">
            <BitButton Variant=""BitVariant.Text"" OnClick=""() => SelectPreset(0)"">Today</BitButton>
            <BitButton Variant=""BitVariant.Text"" OnClick=""() => SelectPreset(1)"">Tomorrow</BitButton>
            <BitButton Variant=""BitVariant.Text"" OnClick=""() => SelectPreset(7)"">In a week</BitButton>
        </div>
    </CalloutFooterTemplate>
</BitDatePicker>";
    private readonly string example15CsharpCode = @"
private CultureInfo culture = CultureInfo.CurrentUICulture;

private DateTimeOffset? presetsValue;
private BitDatePicker? presetsPicker;

private async Task SelectPreset(int days)
{
    presetsValue = DateTimeOffset.Now.Date.AddDays(days);

    if (presetsPicker is not null)
    {
        await presetsPicker.CloseCalloutAndFocus();
    }
}";

    private readonly string example16RazorCode = @"
<BitDatePicker Label=""Responsive DatePicker""
               Responsive
               ShowWeekNumbers
               Placeholder=""Select a date"" />";

    private readonly string example17RazorCode = @"
<BitDatePicker Label=""OnSelectDate & OnMonthChange""
               OnSelectDate=""v => selectedDateEvent = v""
               OnMonthChange=""v => displayedMonth = v"" />
<div>Selected date: @(selectedDateEvent?.ToString() ?? ""-"")</div>
<div>Displayed month: @(displayedMonth?.ToString(""MMMM yyyy"") ?? ""-"")</div>

<BitDatePicker Label=""OnClick & OnFocusIn & OnFocusOut & OnClear""
               ShowClearButton
               OnClick=""() => clickCount++""
               OnFocusIn=""() => focusInCount++""
               OnFocusOut=""() => focusOutCount++""
               OnClear=""() => clearCount++"" />
<div>Clicked: @clickCount times</div>
<div>Focused in: @focusInCount times</div>
<div>Focused out: @focusOutCount times</div>
<div>Cleared: @clearCount times</div>

<BitDatePicker Label=""OnOpen & OnClose""
               OnOpen=""() => openCount++""
               OnClose=""() => closeCount++"" />
<div>Opened: @openCount times</div>
<div>Closed: @closeCount times</div>";
    private readonly string example17CsharpCode = @"
private int clickCount;
private int clearCount;
private int focusInCount;
private int focusOutCount;
private DateTimeOffset? displayedMonth;
private DateTimeOffset? selectedDateEvent;
private int openCount;
private int closeCount;";

    private readonly string example18RazorCode = @"
<BitDatePicker Label=""Try the keyboard"" ShowWeekNumbers ShowTimePicker />

<BitDatePicker Label=""Try the keyboard (month picker)"" Mode=""BitDatePickerMode.MonthPicker"" />";

    private readonly string example19RazorCode = @"
<EditForm Model=""validationModel"" OnValidSubmit=""HandleValidSubmit"" OnInvalidSubmit=""HandleInvalidSubmit"">
    <DataAnnotationsValidator />

    <BitDatePicker Label=""Required date"" @bind-Value=""validationModel.Date"" ShowValidationMessage />

    <BitButton ButtonType=""BitButtonType.Submit"">Submit</BitButton>
    <BitButton ButtonType=""BitButtonType.Reset"" Variant=""BitVariant.Outline""
               OnClick=""() => { validationModel = new(); SuccessMessage = string.Empty; }"">
        Reset
    </BitButton>
</EditForm>

@if (string.IsNullOrEmpty(SuccessMessage) is false)
{
    <BitMessage Color=""BitColor.Success"">@SuccessMessage</BitMessage>
}


<BitDatePicker Label=""Appointment""
               Description=""Pick a weekday - we are closed on weekends.""
               ErrorMessage=""@appointmentError""
               OnChange=""CheckAppointment"" />

<BitDatePicker Label=""Invalid""
               Invalid
               Description=""Marked invalid by the app.""
               AriaDescription=""Dates are stored in UTC."" />

<BitDatePicker Label=""Templates"" ErrorMessageAriaLabel=""This date is already booked."">
    <DescriptionTemplate>
        Bookings open <b>three months</b> ahead.
    </DescriptionTemplate>
    <ErrorMessageTemplate>
        <b>Booked:</b> this date is already booked.
    </ErrorMessageTemplate>
</BitDatePicker>";
    private readonly string example19CsharpCode = @"
public class BitDatePickerValidationModel
{
    [Required]
    public DateTimeOffset? Date { get; set; }
}

private string SuccessMessage = string.Empty;
private BitDatePickerValidationModel validationModel = new();

private async Task HandleValidSubmit()
{
    SuccessMessage = ""Form Submitted Successfully!"";
    await Task.Delay(3000);
    SuccessMessage = string.Empty;
    StateHasChanged();
}

private void HandleInvalidSubmit()
{
    SuccessMessage = string.Empty;
}

private string? appointmentError;

// Stands in for a check only the server can make.
private void CheckAppointment(DateTimeOffset? date)
{
    appointmentError = date?.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
        ? ""We are closed on weekends - pick a weekday.""
        : null;
}";

    private readonly string example20RazorCode = @"
<BitDatePicker @ref=""programmaticPicker"" @bind-IsOpen=""isCalloutOpen"" Label=""Controlled callout"" />

<div>IsOpen: @isCalloutOpen</div>

<BitButton OnClick=""() => programmaticPicker?.OpenCallout()"">OpenCallout()</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""() => programmaticPicker?.CloseCalloutAndFocus()"">
    CloseCalloutAndFocus()
</BitButton>";
    private readonly string example20CsharpCode = @"
private bool isCalloutOpen;
private BitDatePicker? programmaticPicker;";

    private readonly string example21RazorCode = @"
<BitDatePicker Label=""Underlined"" Underlined />

<BitDatePicker Label=""HasBorder (false)"" HasBorder=""false"" />

<BitDatePicker Label=""IconPlacement (Start)"" IconPlacement=""BitPlacement.Start"" />

<BitDatePicker Label=""IconName"" IconName=""@BitIconName.Calendar"" />

<BitDatePicker Label=""ShowGoToToday (false)"" ShowGoToToday=""false"" />

<BitDatePicker Label=""DropDirection (All sides)"" DropDirection=""BitDropDirection.All"" />";

    private readonly string example22RazorCode = @"
<BitDatePicker Label=""Re-skinned field and calendar""
               ShowWeekNumbers
               HighlightedDates=""@highlightedDates""
               Style=""--bit-DatePicker-input-radius: 1rem;
                      --bit-DatePicker-input-border-color: mediumpurple;
                      --bit-DatePicker-icon-color: mediumpurple;
                      --bit-DatePicker-focus-color: mediumpurple;
                      --bit-DatePicker-callout-radius: 1rem;
                      --bit-DatePicker-day-radius: 0.5rem;
                      --bit-DatePicker-today-radius: 0.5rem;
                      --bit-DatePicker-today-background: mediumpurple;
                      --bit-DatePicker-selected-background: #ede7f6;
                      --bit-DatePicker-highlighted-background: #d1c4e9;"" />

<BitDatePicker Label=""Roomier calendar, same field""
               ShowTimePicker
               Styles=""@(new() { Callout = ""--bit-DatePicker-day-size: 2.75rem;"" +
                                            ""--bit-DatePicker-day-font-size: 1rem;"" +
                                            ""--bit-DatePicker-header-font-size: 1rem;"" +
                                            ""--bit-DatePicker-time-font-size: 1.5rem;"" +
                                            ""--bit-DatePicker-padding: 1rem;"" })"" />";

    private readonly string example23RazorCode = @"
<BitParams Parameters=""@datePickerParams"">
    <BitDatePicker Label=""Start"" />

    <BitDatePicker Label=""End"" />

    <BitDatePicker Label=""Deadline""
                   Placeholder=""Any day of the next year""
                   MinDate=""DateTimeOffset.Now""
                   MaxDate=""DateTimeOffset.Now.AddYears(1)"" />
</BitParams>

<BitDatePicker Label=""Anything"" />";
    private readonly string example23CsharpCode = @"
private readonly List<IBitComponentParams> datePickerParams =
[
    new BitDatePickerParams
    {
        ShowWeekNumbers = true,
        FirstDayOfWeek = DayOfWeek.Monday,
        WeekNumberRule = CalendarWeekRule.FirstFourDayWeek,
        DisabledDaysOfWeek = [DayOfWeek.Saturday, DayOfWeek.Sunday],
        MinDate = DateTimeOffset.Now.AddMonths(-1),
        MaxDate = DateTimeOffset.Now.AddMonths(1),
        Placeholder = ""Select a working day"",
        ShowClearButton = true,
    }
];";

    private readonly string example24RazorCode = @"
<BitDatePicker Label=""Primary"" Color=""BitColor.Primary"" HighlightCurrentMonth />
<BitDatePicker Label=""Secondary"" Color=""BitColor.Secondary"" HighlightCurrentMonth />
<BitDatePicker Label=""Tertiary"" Color=""BitColor.Tertiary"" HighlightCurrentMonth />
<BitDatePicker Label=""Info"" Color=""BitColor.Info"" HighlightCurrentMonth />
<BitDatePicker Label=""Success"" Color=""BitColor.Success"" HighlightCurrentMonth />
<BitDatePicker Label=""Warning"" Color=""BitColor.Warning"" HighlightCurrentMonth />
<BitDatePicker Label=""SevereWarning"" Color=""BitColor.SevereWarning"" HighlightCurrentMonth />
<BitDatePicker Label=""Error"" Color=""BitColor.Error"" HighlightCurrentMonth />
<BitDatePicker Label=""PrimaryBackground"" Color=""BitColor.PrimaryBackground"" HighlightCurrentMonth />
<BitDatePicker Label=""SecondaryBackground"" Color=""BitColor.SecondaryBackground"" HighlightCurrentMonth />
<BitDatePicker Label=""TertiaryBackground"" Color=""BitColor.TertiaryBackground"" HighlightCurrentMonth />
<BitDatePicker Label=""PrimaryForeground"" Color=""BitColor.PrimaryForeground"" HighlightCurrentMonth />
<BitDatePicker Label=""SecondaryForeground"" Color=""BitColor.SecondaryForeground"" HighlightCurrentMonth />
<BitDatePicker Label=""TertiaryForeground"" Color=""BitColor.TertiaryForeground"" HighlightCurrentMonth />
<BitDatePicker Label=""PrimaryBorder"" Color=""BitColor.PrimaryBorder"" HighlightCurrentMonth />
<BitDatePicker Label=""SecondaryBorder"" Color=""BitColor.SecondaryBorder"" HighlightCurrentMonth />
<BitDatePicker Label=""TertiaryBorder"" Color=""BitColor.TertiaryBorder"" HighlightCurrentMonth />";

    private readonly string example25RazorCode = @"
<link rel=""stylesheet"" href=""https://cdnjs.cloudflare.com/ajax/libs/font-awesome/7.0.1/css/all.min.css"" />

<BitDatePicker Label=""Icon (string)"" Icon=""@(""fa-solid fa-calendar-days"")"" />

<BitDatePicker Label=""BitIconInfo.Css"" Icon=""@BitIconInfo.Css(""fa-solid fa-calendar-days"")"" />

<BitDatePicker Label=""BitIconInfo.Fa"" Icon=""@BitIconInfo.Fa(""solid calendar"")"" />


<link rel=""stylesheet"" href=""https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css"" />

<BitDatePicker Label=""Icon (string)"" Icon=""@(""bi bi-calendar3"")"" />

<BitDatePicker Label=""BitIconInfo.Css"" Icon=""@BitIconInfo.Css(""bi bi-calendar3-event"")"" />

<BitDatePicker Label=""BitIconInfo.Bi"" Icon=""@BitIconInfo.Bi(""calendar3"")"" />


<BitDatePicker Label=""Custom nav icons (FA)""
               PrevMonthNavIcon=""@BitIconInfo.Fa(""solid chevron-left"")""
               NextMonthNavIcon=""@BitIconInfo.Fa(""solid chevron-right"")""
               PrevYearNavIcon=""@BitIconInfo.Fa(""solid angles-left"")""
               NextYearNavIcon=""@BitIconInfo.Fa(""solid angles-right"")""
               PrevYearRangeNavIcon=""@BitIconInfo.Fa(""solid angles-left"")""
               NextYearRangeNavIcon=""@BitIconInfo.Fa(""solid angles-right"")""
               GoToTodayIcon=""@BitIconInfo.Fa(""solid calendar-day"")"" />

<BitDatePicker Label=""TimePicker icons (FA)""
               ShowTimePicker
               ShowClearButton
               NowButtonIcon=""@BitIconInfo.Fa(""solid clock"")""
               HideTimePickerIcon=""@BitIconInfo.Fa(""solid calendar"")""
               TimePickerIncreaseHourIcon=""@BitIconInfo.Fa(""solid chevron-up"")""
               TimePickerDecreaseHourIcon=""@BitIconInfo.Fa(""solid chevron-down"")""
               TimePickerIncreaseMinuteIcon=""@BitIconInfo.Fa(""solid chevron-up"")""
               TimePickerDecreaseMinuteIcon=""@BitIconInfo.Fa(""solid chevron-down"")""
               ClearButtonIcon=""@BitIconInfo.Fa(""solid xmark"")"" />

<BitDatePicker Label=""Custom nav icons (Bootstrap)""
               PrevMonthNavIcon=""@BitIconInfo.Bi(""chevron-left"")""
               NextMonthNavIcon=""@BitIconInfo.Bi(""chevron-right"")""
               PrevYearNavIcon=""@BitIconInfo.Bi(""chevron-double-left"")""
               NextYearNavIcon=""@BitIconInfo.Bi(""chevron-double-right"")""
               PrevYearRangeNavIcon=""@BitIconInfo.Bi(""chevron-double-left"")""
               NextYearRangeNavIcon=""@BitIconInfo.Bi(""chevron-double-right"")""
               GoToTodayIcon=""@BitIconInfo.Bi(""calendar-event"")"" />";

    private readonly string example26RazorCode = @"
<BitDatePicker Label=""Small"" Size=""BitSize.Small"" ShowTimePicker />

<BitDatePicker Label=""Medium"" Size=""BitSize.Medium"" ShowTimePicker />

<BitDatePicker Label=""Large"" Size=""BitSize.Large"" ShowTimePicker />";

    private readonly string example27RazorCode = @"
<style>
    .custom-class {
        overflow: hidden;
        margin-inline: 1rem;
        border-radius: 1rem;
        border: 2px solid tomato;
    }

    .custom-class *, .custom-class *::after {
        border: none;
    }


    .custom-root {
        height: 3rem;
        margin: 1rem;
        display: flex;
        align-items: end;
        position: relative;
        border-radius: 0.5rem;
    }

    .custom-label {
        top: 0;
        left: 0;
        z-index: 1;
        padding: 0;
        font-size: 1rem;
        color: dimgray;
        position: absolute;
        transform-origin: top left;
        transform: translate(0, 22px) scale(1);
        transition: color 200ms cubic-bezier(0, 0, 0.2, 1) 0ms, transform 200ms cubic-bezier(0, 0, 0.2, 1) 0ms;
    }

    .custom-label-top {
        transform: translate(0, 1.5px) scale(0.75);
    }

    .custom-input {
        padding: 0;
        font-size: 1rem;
        font-weight: 900;
    }

    .custom-input-container {
        border-radius: 0;
        position: relative;
        border-width: 0 0 1px 0;
    }

    .custom-input-container::after {
        content: '';
        width: 0;
        height: 2px;
        border: none;
        position: absolute;
        inset: 100% 0 0 50%;
        background-color: blueviolet;
        transition: width 0.3s ease, left 0.3s ease;
    }

    .custom-focus .custom-input-container::after {
        left: 0;
        width: 100%;
    }

    .custom-focus .custom-label {
        color: blueviolet;
        transform: translate(0, 1.5px) scale(0.75);
    }

    .custom-day-picker {
        border: 1px solid blueviolet;
        background-color: #211e1b;
        border-end-start-radius: 0.5rem;
        border-start-start-radius: 0.5rem;
    }

    .custom-day-month,
    .custom-next-month,
    .custom-prev-month {
        color: white;
    }

    .custom-day {
        color: blueviolet;
        margin: 0.15rem;
        border-radius: 50%;
        border: 1px solid blueviolet;
    }

    .custom-today-day {
        color: #211e1b;
        background-color: blueviolet;
    }

    .custom-highlighted-day {
        border-color: violet;
        background-color: #ee82ee40;
    }

    .custom-selected-day {
        background-color: violet;
    }

    .custom-week-header {
        color: white;
        margin: 0.15rem;
    }

    .custom-day-header {
        height: 2rem;
        color: white;
        margin: 0.15rem;
        padding-bottom: 0.5rem;
        border-bottom: 1px solid blueviolet;
    }

    .custom-year-picker {
        border: 1px solid #211e1b;
        background-color: blueviolet;
        border-end-end-radius: 0.5rem;
        border-start-end-radius: 0.5rem;
    }
</style>


<BitDatePicker AriaLabel=""Styled date"" Style=""margin: 1rem; box-shadow: dodgerblue 0 0 1rem;"" />

<BitDatePicker AriaLabel=""Classed date"" Class=""custom-class"" />


<BitDatePicker AriaLabel=""Date and time"" ShowTimePicker
               Styles=""@(new() { Root = ""margin-inline: 1rem;"",
                                 Focused = ""--focused-background: #b2b2b25a;"",
                                 Input = ""padding: 0.5rem;"",
                                 InputContainer = ""background: var(--focused-background);"",
                                 Group = ""border: 1px solid mediumseagreen; background: #1c73324d;"",
                                 Divider = ""border-color: mediumseagreen;"",
                                 DayPickerMonth = ""color: darkgreen;"",
                                 TodayDayButton = ""background-color: green;"",
                                 SelectedDayButton = ""background-color: limegreen;"",
                                 TimePickerIncreaseHourButton = ""background-color: limegreen;"",
                                 TimePickerIncreaseMinuteButton = ""background-color: limegreen;"",
                                 TimePickerDecreaseHourButton = ""background-color: limegreen;"",
                                 TimePickerDecreaseMinuteButton = ""background-color: limegreen;"" })"" />

<BitDatePicker @bind-Value=""@classesValue""
               Label=""Select a date""
               HighlightedDates=""@highlightedDates""
               Classes=""@(new() { Root = ""custom-root"",
                                  Focused = ""custom-focus"",
                                  Input = ""custom-input"",
                                  InputContainer = ""custom-input-container"",
                                  Label = $""custom-label{(classesValue is null ? string.Empty : "" custom-label-top"")}"",
                                  DayPickerWrapper = ""custom-day-picker"",
                                  DayButton = ""custom-day"",
                                  TodayDayButton = ""custom-today-day"",
                                  SelectedDayButton = ""custom-selected-day"",
                                  HighlightedDayButton = ""custom-highlighted-day"",
                                  PrevMonthNavButton = ""custom-prev-month"",
                                  NextMonthNavButton = ""custom-next-month"",
                                  DayPickerMonth = ""custom-day-month"",
                                  DayPickerHeader = ""custom-day-header"",
                                  DayNameHeader = ""custom-week-header"",
                                  YearMonthPickerWrapper = ""custom-year-picker"" })"" />";
    private readonly string example27CsharpCode = @"
private DateTimeOffset? classesValue;

private readonly DateTimeOffset[] highlightedDates =
[
    DateTimeOffset.Now.AddDays(1),
    DateTimeOffset.Now.AddDays(5),
    DateTimeOffset.Now.AddDays(10)
];";

    private readonly string example28RazorCode = @"
<BitDatePicker AriaLabel=""تاریخ"" Dir=""BitDir.Rtl"" />";
}
