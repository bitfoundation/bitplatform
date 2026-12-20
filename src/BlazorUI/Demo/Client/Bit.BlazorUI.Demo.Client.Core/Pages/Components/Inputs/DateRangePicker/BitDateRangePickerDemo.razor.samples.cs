namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.DateRangePicker;

public partial class BitDateRangePickerDemo
{
    private readonly string example1RazorCode = @"
<BitDateRangePicker Label=""Basic DateRangePicker"" />
<BitDateRangePicker Label=""Disabled"" Disabled />
<BitDateRangePicker Label=""Required"" Required />
<BitDateRangePicker Label=""PlaceHolder"" Placeholder=""Select a date range"" />
<BitDateRangePicker Label=""Week numbers"" ShowWeekNumbers />
<BitDateRangePicker Label=""Highlight months"" HighlightCurrentMonth HighlightSelectedMonth />
<BitDateRangePicker Label=""TimePicker"" ShowTimePicker />
<BitDateRangePicker Label=""Custom Icon"" IconName=""@BitIconName.Airplane"" />
<BitDateRangePicker Label=""Left icon"" IconPlacement=""BitPlacement.Start"" />
<BitDateRangePicker Label=""Underlined"" Underlined />
<BitDateRangePicker Label=""Without border"" HasBorder=""false"" />
<BitDateRangePicker Label=""DropDirection: All"" DropDirection=""BitDropDirection.All"" />
<BitDateRangePicker Label=""Disabled AutoClose"" AutoClose=""false"" />
<BitDateRangePicker Label=""Show clear button when has a value"" ShowClearButton ClearButtonTitle=""Clear the dates"" />
<BitDateRangePicker Label=""Hidden month picker"" ShowMonthPicker=""false"" />
<BitDateRangePicker Label=""StartingValue: December 2020, Start Time: 10:12, End Time: 16:59"" ShowTimePicker StartingValue=""startingValue"" />";
    private readonly string example1CsharpCode = @"
private BitDateRangePickerValue? startingValue = new()
{
    StartDate = new DateTimeOffset(2020, 12, 4, 10, 12, 0, DateTimeOffset.Now.Offset),
    EndDate = new DateTimeOffset(2020, 12, 4, 16, 59, 0, DateTimeOffset.Now.Offset),
};";

    private readonly string example2RazorCode = @"
<BitDateRangePicker Label=""Common ranges"" Presets=""presets"" @bind-Value=""presetsValue""
                    OnPresetSelect=""@(preset => lastSelectedPreset = preset.Text)"" />
<div>Selected: <b>@(presetsValue?.StartDate?.ToString(""d"") ?? ""-"") → @(presetsValue?.EndDate?.ToString(""d"") ?? ""-"")</b></div>
<div>Last selected preset: <b>@(lastSelectedPreset ?? ""-"")</b></div>

<BitDateRangePicker Label=""Presets in standalone mode"" Presets=""presets"" Standalone />";
    private readonly string example2CsharpCode = @"
private string? lastSelectedPreset;
private BitDateRangePickerValue? presetsValue;

private readonly BitDateRangePickerPreset[] presets =
[
    new()
    {
        Text = ""Today"",
        ValueProvider = () => new() { StartDate = DateTimeOffset.Now.Date, EndDate = DateTimeOffset.Now.Date }
    },
    new()
    {
        Text = ""Yesterday"",
        ValueProvider = () => new() { StartDate = DateTimeOffset.Now.Date.AddDays(-1), EndDate = DateTimeOffset.Now.Date.AddDays(-1) }
    },
    new()
    {
        Text = ""Last 7 days"",
        ValueProvider = () => new() { StartDate = DateTimeOffset.Now.Date.AddDays(-6), EndDate = DateTimeOffset.Now.Date }
    },
    new()
    {
        Text = ""Last 30 days"",
        ValueProvider = () => new() { StartDate = DateTimeOffset.Now.Date.AddDays(-29), EndDate = DateTimeOffset.Now.Date }
    },
    new()
    {
        Text = ""This month"",
        ValueProvider = () =>
        {
            var now = DateTimeOffset.Now.Date;
            var firstDay = new DateTime(now.Year, now.Month, 1);
            return new() { StartDate = firstDay, EndDate = firstDay.AddMonths(1).AddDays(-1) };
        }
    },
    new()
    {
        Text = ""Coming soon"",
        IsDisabled = true,
        Title = ""This preset is not available yet""
    },
];";

    private readonly string example3RazorCode = @"
<BitDateRangePicker AriaLabel=""Range within 5 days"" MinDate=""DateTimeOffset.Now.AddDays(-5)"" MaxDate=""DateTimeOffset.Now.AddDays(5)"" />
<BitDateRangePicker AriaLabel=""Range within the months around now"" MinDate=""DateTimeOffset.Now.AddMonths(-2)"" MaxDate=""DateTimeOffset.Now.AddMonths(1)"" />
<BitDateRangePicker AriaLabel=""Range within the years around now"" MinDate=""DateTimeOffset.Now.AddYears(-5)"" MaxDate=""DateTimeOffset.Now.AddYears(1)"" />

<BitDateRangePicker AriaLabel=""Range from today on"" DisablePast />
<BitDateRangePicker AriaLabel=""Range up to today"" DisableFuture />
<BitDateRangePicker AriaLabel=""Range of at most 2 days, 4 hours and 30 minutes"" MaxRange=""new TimeSpan(2, 4, 30, 0)"" ShowTimePicker />
<BitDateRangePicker AriaLabel=""Range of at most 6 hours"" MaxRange=""TimeSpan.FromHours(6)"" ShowTimePicker />
<BitDateRangePicker AriaLabel=""Range of at least 3 days"" MinRange=""TimeSpan.FromDays(3)"" />
<BitDateRangePicker AriaLabel=""Range of 2 to 7 days"" MinRange=""TimeSpan.FromDays(2)"" MaxRange=""TimeSpan.FromDays(7)"" />";

    private readonly string example4RazorCode = @"
<BitDateRangePicker AriaLabel=""Range of weekdays"" DisabledDaysOfWeek=""@([DayOfWeek.Saturday, DayOfWeek.Sunday])"" />

<BitDateRangePicker AriaLabel=""Range with disabled dates"" DisabledDates=""disabledDates"" />

<BitDateRangePicker AriaLabel=""Range from today on"" IsDateDisabled=""@(date => date.Date < DateTimeOffset.Now.Date)"" />

<BitDateRangePicker AriaLabel=""Range without the disabled dates"" DisabledDates=""disabledDates"" ExcludeDisabledDates />";
    private readonly string example4CsharpCode = @"
private readonly DateTimeOffset[] disabledDates =
[
    DateTimeOffset.Now.AddDays(2),
    DateTimeOffset.Now.AddDays(3),
    DateTimeOffset.Now.AddDays(8),
];";

    private readonly string example5RazorCode = @"
<style>
    .custom-friday {
        color: white;
        background-color: blueviolet;
    }
</style>


<BitDateRangePicker AriaLabel=""Range with highlighted dates"" HighlightedDates=""highlightedDates"" />

<BitDateRangePicker AriaLabel=""Range with Fridays marked"" GetDayClass=""@(date => date.DayOfWeek == DayOfWeek.Friday ? ""custom-friday"" : null)"" />";
    private readonly string example5CsharpCode = @"
private readonly DateTimeOffset[] highlightedDates =
[
    DateTimeOffset.Now.AddDays(1),
    DateTimeOffset.Now.AddDays(2),
    DateTimeOffset.Now.AddDays(3),
];";

    private readonly string example6RazorCode = @"
<BitDateRangePicker Label=""FirstDayOfWeek: Monday"" FirstDayOfWeek=""DayOfWeek.Monday"" />

<BitDateRangePicker Label=""ShowOutsideDays: false"" ShowOutsideDays=""false"" />

<BitDateRangePicker Label=""FixedWeeks (always six rows)"" FixedWeeks />

<BitDateRangePicker Label=""WeekNumberRule: FirstFourDayWeek""
                    ShowWeekNumbers
                    FirstDayOfWeek=""DayOfWeek.Monday""
                    WeekNumberRule=""System.Globalization.CalendarWeekRule.FirstFourDayWeek"" />

<BitDateRangePicker Label=""Today: 2020/12/04"" Today=""new DateTimeOffset(2020, 12, 4, 0, 0, 0, DateTimeOffset.Now.Offset)"" />

<BitDateRangePicker Label=""HighlightToday: false"" HighlightToday=""false"" />

<BitDateRangePicker Label=""ShowMonthPickerAsOverlay"" ShowMonthPickerAsOverlay />

<BitDateRangePicker Label=""ShowGoToToday: false, with a close button"" ShowGoToToday=""false"" ShowCloseButton />";

    private readonly string example7RazorCode = @"
<BitDateRangePicker Label=""Two months"" MonthCount=""2"" @bind-Value=""monthCountValue"" />
<div>Selected: <b>@(monthCountValue?.StartDate?.ToString(""d"") ?? ""-"") → @(monthCountValue?.EndDate?.ToString(""d"") ?? ""-"")</b></div>

<BitDateRangePicker Label=""Two months with presets"" MonthCount=""2"" Presets=""presets"" />

<BitDateRangePicker Label=""Three months with week numbers"" MonthCount=""3"" ShowWeekNumbers />

<BitDateRangePicker Label=""Two months with paged navigation"" MonthCount=""2"" PagedNavigation />

<BitDateRangePicker Label=""Two months in standalone mode"" MonthCount=""2"" Standalone />";
    private readonly string example7CsharpCode = @"
private BitDateRangePickerValue? monthCountValue;";

    private readonly string example8RazorCode = @"
<BitDateRangePicker ShowTimePicker
                    Label=""12-hour clock""
                    TimeFormat=""BitTimeFormat.TwelveHours"" />

<BitDateRangePicker ShowTimePicker
                    Label=""HourStep = 2""
                    HourStep=""2"" />

<BitDateRangePicker ShowTimePicker
                    Label=""MinuteStep = 15, with a faster press-and-hold""
                    MinuteStep=""15""
                    ContinuousSpinDelay=""250""
                    ContinuousSpinInterval=""40"" />

<BitDateRangePicker ShowTimePicker
                    Label=""Times on top of the calendar""
                    ShowTimePickerAsOverlay />";

    private readonly string example9RazorCode = @"
<BitDateRangePicker Label=""DateFormat: 'dd=MM(yy)'"" DateFormat=""dd=MM(yy)"" />
<BitDateRangePicker Label=""ValueFormat: 'Dep: {0}, Arr: {1}'"" ValueFormat=""Dep: {0}, Arr: {1}"" />
<BitDateRangePicker Label=""NoDateText: 'open ended'"" NoDateText=""open ended"" ValueFormat=""{0} - {1}"" />
<BitDateRangePicker Label=""Default format with the time picker"" ShowTimePicker />";

    private readonly string example10RazorCode = @"
<BitDateRangePicker Label=""Text input allowed""
                    AllowTextInput
                    DateFormat=""dd/MM/yyyy""
                    ValueFormat=""{0} - {1}""
                    Placeholder=""dd/MM/yyyy - dd/MM/yyyy"" />

<BitDateRangePicker Label=""Custom invalid error message""
                    AllowTextInput
                    DateFormat=""dd/MM/yyyy""
                    ValueFormat=""{0} - {1}""
                    InvalidErrorMessage=""The entered date range is not valid.""
                    Placeholder=""dd/MM/yyyy - dd/MM/yyyy"" />

<BitDateRangePicker Label=""Text input with MaxRange: 7 days""
                    AllowTextInput
                    MaxRange=""TimeSpan.FromDays(7)""
                    DateFormat=""dd/MM/yyyy""
                    ValueFormat=""{0} - {1}""
                    Placeholder=""dd/MM/yyyy - dd/MM/yyyy"" />";

    private readonly string example11RazorCode = @"
<BitDateRangePicker AriaLabel=""Date range"" @bind-Value=""@selectedDateRange"" />
<div>From: <b>@selectedDateRange?.StartDate.ToString()</b></div>
<div>To: <b>@selectedDateRange?.EndDate.ToString()</b></div>";
    private readonly string example11CsharpCode = @"
private BitDateRangePickerValue? selectedDateRange = new()
{
    StartDate = new DateTimeOffset(2020, 1, 17, 0, 0, 0, DateTimeOffset.Now.Offset),
    EndDate = new DateTimeOffset(2020, 1, 25, 0, 0, 0, DateTimeOffset.Now.Offset)
};";

    private readonly string example12RazorCode = @"
<BitDateRangePicker Label=""Pick, then apply""
                    AutoApply=""false""
                    ShowClearButton
                    Presets=""presets""
                    @bind-Value=""applyValue""
                    OnApply=""@(v => applyOutcome = $""Applied {Fmt(v)}"")""
                    OnCancel=""@(() => applyOutcome = ""Cancelled"")"" />

<div>Current value: <b>@Fmt(applyValue)</b></div>
<div>Last outcome: <b>@(applyOutcome ?? ""-"")</b></div>";
    private readonly string example12CsharpCode = @"
private string? applyOutcome;
private BitDateRangePickerValue? applyValue;

private static string Fmt(BitDateRangePickerValue? value)
{
    return $""{value?.StartDate?.ToString(""d"") ?? ""-""} to {value?.EndDate?.ToString(""d"") ?? ""-""}"";
}";

    private readonly string example13RazorCode = @"
<BitDateRangePicker Label=""Watch the log"" ShowClearButton
                    @bind-Value=""eventsValue""
                    OnSelectDate=""LogSelectDate""
                    OnChange=""LogChange""
                    OnMonthChange=""LogMonthChange""
                    OnClear=""LogClear""
                    OnOpen=""LogOpen""
                    OnClose=""LogClose"" />

<BitButton Variant=""BitVariant.Outline"" Size=""BitSize.Small"" OnClick=""() => eventLog.Clear()"">Clear log</BitButton>

@foreach (var entry in eventLog)
{
    <div>@entry</div>
}";
    private readonly string example13CsharpCode = @"
private BitDateRangePickerValue? eventsValue;
private readonly List<string> eventLog = [];

private void Log(string message)
{
    eventLog.Insert(0, message);

    if (eventLog.Count > 8)
    {
        eventLog.RemoveAt(eventLog.Count - 1);
    }
}

private static string Fmt(BitDateRangePickerValue? value)
{
    return $""{value?.StartDate?.ToString(""d"") ?? ""-""} to {value?.EndDate?.ToString(""d"") ?? ""-""}"";
}

private void LogSelectDate(BitDateRangePickerValue? value) => Log($""OnSelectDate: {Fmt(value)}"");
private void LogChange(BitDateRangePickerValue? value) => Log($""OnChange: {Fmt(value)}"");
private void LogMonthChange(DateTimeOffset date) => Log($""OnMonthChange: {date:yyyy/MM}"");
private void LogClear() => Log(""OnClear"");
private void LogOpen() => Log(""OnOpen"");
private void LogClose() => Log(""OnClose"");";

    private readonly string example14RazorCode = @"
<BitDateRangePicker Label=""fa-IR culture with Farsi names""
                    GoToTodayTitle=""برو به امروز""
                    ValueFormat=""شروع: {0}, پایان: {1}""
                    Culture=""CultureInfoHelper.GetFaIrCultureWithFarsiNames()"" />

<BitDateRangePicker Label=""fa-IR culture with Fingilish names""
                    GoToTodayTitle=""Boro be emrouz""
                    ValueFormat=""Shoro: {0}, Payan: {1}""
                    Culture=""CultureInfoHelper.GetFaIrCultureWithFingilishNames()"" />";

    private readonly string example15RazorCode = @"
<BitDateRangePicker AriaLabel=""Range in the local time zone"" @bind-Value=""@timeZoneDateRange1"" ShowTimePicker />
<div>Selected date range: from @(timeZoneDateRange1?.StartDate?.ToString() ?? ""-"") to @(timeZoneDateRange1?.EndDate?.ToString() ?? ""-"")</div>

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
    <BitDateRangePicker AriaLabel=""Range in the chosen time zone"" TimeZone=""timeZoneInfo"" @bind-Value=""@timeZoneDateRange2"" ShowTimePicker />
    <div>Selected date range: from @(timeZoneDateRange2?.StartDate?.ToString() ?? ""-"") to @(timeZoneDateRange2?.EndDate?.ToString() ?? ""-"")</div>
}";
    private readonly string example15CsharpCode = @"
private BitDateRangePickerValue? timeZoneDateRange1 = new();
private BitDateRangePickerValue? timeZoneDateRange2 = new();";

    private readonly string example16RazorCode = @"
<BitDateRangePicker Label=""Basic DatePicker"" Standalone />
<BitDateRangePicker Label=""Disabled"" Disabled Standalone />
<BitDateRangePicker Label=""Week numbers"" ShowWeekNumbers Standalone />
<BitDateRangePicker Label=""Highlight months"" HighlightCurrentMonth HighlightSelectedMonth Standalone />
<BitDateRangePicker Label=""TimePicker"" ShowTimePicker Standalone />";

    private readonly string example17RazorCode = @"
<BitDateRangePicker Label=""Basic"" ReadOnly @bind-Value=""readOnlyDateRange"" />
<BitDateRangePicker Label=""Text input allowed"" ReadOnly AllowTextInput @bind-Value=""readOnlyDateRange"" />
<BitDateRangePicker Label=""Standalone"" ReadOnly Standalone @bind-Value=""readOnlyDateRange"" />
<BitDateRangePicker Label=""Standalone with TimePicker"" ReadOnly ShowTimePicker Standalone @bind-Value=""readOnlyDateRange"" />";
    private readonly string example17CsharpCode = @"
private BitDateRangePickerValue? readOnlyDateRange = new()
{
    StartDate = new DateTimeOffset(2024, 12, 8, 12, 15, 0, DateTimeOffset.Now.Offset),
    EndDate = new DateTimeOffset(2024, 12, 12, 16, 45, 0, DateTimeOffset.Now.Offset),
};";

    private readonly string example18RazorCode = @"
<BitDateRangePicker>
    <LabelTemplate>
        Custom label <BitIcon IconName=""@BitIconName.Calendar"" />
    </LabelTemplate>
</BitDateRangePicker>

<BitDateRangePicker Label=""DayCellTemplate"">
    <DayCellTemplate>
        <span class=""day-cell@(context.DayOfWeek == DayOfWeek.Sunday ? "" weekend-cell"" : null)"">
            @context.Day

            @if (context.Day % 5 is 0)
            {
                <span class=""badge""></span>
            }
        </span>
    </DayCellTemplate>
</BitDateRangePicker>

<BitDateRangePicker Label=""MonthCellTemplate"">
    <MonthCellTemplate>
        <div style=""width:28px;padding:3px;color:black;background:@(context.Month == 1 ? ""lightcoral"" : ""yellowgreen"")"">
            @culture.DateTimeFormat.GetAbbreviatedMonthName(context.Month)
        </div>
    </MonthCellTemplate>
</BitDateRangePicker>

<BitDateRangePicker Label=""YearCellTemplate"">
    <YearCellTemplate>
        <span style=""position: relative"">
            @context
            <span class=""year-suffix"">AC</span>
        </span>
    </YearCellTemplate>
</BitDateRangePicker>

<BitDateRangePicker Label=""Callout header & footer"">
    <CalloutHeaderTemplate>
        <div style=""padding:0.5rem"">Pick a range</div>
    </CalloutHeaderTemplate>
    <CalloutFooterTemplate>
        <div style=""padding:0.5rem"">Dates are local</div>
    </CalloutFooterTemplate>
</BitDateRangePicker>";
    private readonly string example18CsharpCode = @"
private CultureInfo culture = CultureInfo.CurrentUICulture;";

    private readonly string example19RazorCode = @"
<BitDateRangePicker Label=""Responsive DateRangePicker""
                    Responsive
                    ShowWeekNumbers
                    Placeholder=""Select a date range"" />";

    private readonly string example20RazorCode = @"
<EditForm Model=""validationModel"" OnValidSubmit=""HandleValidSubmit"" OnInvalidSubmit=""HandleInvalidSubmit"">
    <DataAnnotationsValidator />

    <BitDateRangePicker Label=""Date range"" @bind-Value=""validationModel.DateRange"" ShowValidationMessage />

    <BitButton ButtonType=""BitButtonType.Submit"">Submit</BitButton>
    <BitButton ButtonType=""BitButtonType.Reset"" Variant=""BitVariant.Outline""
               OnClick=""() => { validationModel = new(); successMessage = string.Empty; }"">
        Reset
    </BitButton>
</EditForm>

@if (string.IsNullOrEmpty(successMessage) is false)
{
    <BitMessage Color=""BitColor.Success"">@successMessage</BitMessage>
}

<EditForm Model=""customMessagesModel"">
    <BitDateRangePicker Label=""Custom messages""
                        @bind-Value=""customMessagesModel.DateRange""
                        ShowValidationMessage
                        AllowTextInput
                        DateFormat=""dd/MM/yyyy""
                        ValueFormat=""{0} - {1}""
                        MaxRange=""TimeSpan.FromDays(7)""
                        DisabledDaysOfWeek=""@([DayOfWeek.Saturday, DayOfWeek.Sunday])""
                        InvalidErrorMessage=""Write the range as dd/MM/yyyy - dd/MM/yyyy.""
                        DisabledDateErrorMessage=""Weekends are not bookable.""
                        OutOfRangeErrorMessage=""A booking cannot be longer than a week.""
                        Placeholder=""dd/MM/yyyy - dd/MM/yyyy"" />
</EditForm>


<BitDateRangePicker Label=""Stay""
                    @bind-Value=""stayRange""
                    ErrorMessage=""@GetStayError()"" />

<BitDateRangePicker Label=""Marked invalid, explained elsewhere"" Invalid />

<BitDateRangePicker Label=""Conference days""
                    ErrorMessageAriaLabel=""Those days are fully booked."">
    <ErrorMessageTemplate>
        Those days are fully booked.
        <BitLink Href=""https://bitplatform.dev"" Target=""_blank"">Join the waiting list</BitLink>
    </ErrorMessageTemplate>
</BitDateRangePicker>";
    private readonly string example20CsharpCode = @"
public class FormValidationDateRangePickerModel
{
    [Required(ErrorMessage = ""The date range is required."")]
    [CompleteDateRange(ErrorMessage = ""Both the start and the end dates are required."")]
    public BitDateRangePickerValue? DateRange { get; set; }
}

// The end date of a BitDateRangePickerValue stays null while only the first date has been picked.
public class CompleteDateRangeAttribute : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is not BitDateRangePickerValue range) return true;

        return range.StartDate.HasValue && range.EndDate.HasValue;
    }
}

private string successMessage = string.Empty;
private FormValidationDateRangePickerModel validationModel = new();
private FormValidationDateRangePickerModel customMessagesModel = new();

private void HandleValidSubmit()
{
    successMessage = ""Form Submitted Successfully!"";
}

private void HandleInvalidSubmit()
{
    successMessage = string.Empty;
}

private BitDateRangePickerValue? stayRange = new()
{
    StartDate = new DateTimeOffset(DateTime.Today.AddDays(7)),
    EndDate = new DateTimeOffset(DateTime.Today.AddDays(8)),
};

private string? GetStayError()
{
    if (stayRange?.StartDate is not { } start || stayRange.EndDate is not { } end) return null;

    return (end - start).TotalDays < 2 ? ""A stay must be at least two nights."" : null;
}";

    private readonly string example21RazorCode = @"
<BitDateRangePicker AriaLabel=""Stay dates""
                    Placeholder=""No visible label, named for screen readers""
                    ShowClearButton
                    ShowTimePicker
                    CalloutAriaLabel=""Stay dates calendar""
                    ClearButtonTitle=""Clear the stay dates""
                    GoToTodayTitle=""Jump to today""
                    GoToPrevMonthTitle=""Previous month""
                    GoToNextMonthTitle=""Next month""
                    SelectedDateAriaAtomic=""Stay selected: {0}""
                    StartTimeHourInputAriaLabel=""Check-in hour""
                    StartTimeMinuteInputAriaLabel=""Check-in minute""
                    EndTimeHourInputAriaLabel=""Check-out hour""
                    EndTimeMinuteInputAriaLabel=""Check-out minute"" />";

    private readonly string example22RazorCode = @"
<BitButton OnClick=""() => isOpen = true"">Open the calendar</BitButton>

<BitDateRangePicker Label=""Two-way bound IsOpen"" @bind-IsOpen=""isOpen"" @bind-Value=""isOpenValue"" />

<div>The callout is <b>@(isOpen ? ""open"" : ""closed"")</b></div>


<BitButton Variant=""BitVariant.Outline"" OnClick=""OpenFromCode"">OpenCallout()</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""CloseFromCode"">CloseCallout()</BitButton>

<BitDateRangePicker @ref=""calloutPicker"" Label=""Driven by its component reference"" />";
    private readonly string example22CsharpCode = @"
private bool isOpen;
private BitDateRangePickerValue? isOpenValue;
private BitDateRangePicker? calloutPicker;

private async Task OpenFromCode()
{
    if (calloutPicker is not null)
    {
        await calloutPicker.OpenCallout();
    }
}

private async Task CloseFromCode()
{
    if (calloutPicker is not null)
    {
        await calloutPicker.CloseCallout();
    }
}";

    private readonly string example23RazorCode = @"
<BitParams Parameters=""@dateRangePickerParams"">
    <BitDateRangePicker Label=""Departure & return"" />

    <BitDateRangePicker Label=""Second trip"" />

    <BitDateRangePicker Label=""One month of its own, and no presets"" MonthCount=""1"" Presets=""@(Array.Empty<BitDateRangePickerPreset>())"" />
</BitParams>

<BitDateRangePicker Label=""Untouched by it"" />";
    private readonly string example23CsharpCode = @"
private readonly IBitComponentParams[] dateRangePickerParams =
[
    new BitDateRangePickerParams
    {
        MonthCount = 2,
        ShowClearButton = true,
        FirstDayOfWeek = DayOfWeek.Monday,
        MinDate = DateTimeOffset.Now.Date,
        MaxRange = TimeSpan.FromDays(30),
        Placeholder = ""Pick your dates"",
        Presets =
        [
            new() { Text = ""Next 7 days"", ValueProvider = () => new() { StartDate = DateTimeOffset.Now.Date, EndDate = DateTimeOffset.Now.Date.AddDays(6) } },
            new() { Text = ""Next 14 days"", ValueProvider = () => new() { StartDate = DateTimeOffset.Now.Date, EndDate = DateTimeOffset.Now.Date.AddDays(13) } },
        ]
    }
];";

    private readonly string example24RazorCode = @"
<BitDateRangePicker Label=""Primary"" Color=""BitColor.Primary"" ShowTimePicker />
<BitDateRangePicker Label=""Secondary"" Color=""BitColor.Secondary"" />
<BitDateRangePicker Label=""Tertiary"" Color=""BitColor.Tertiary"" />
<BitDateRangePicker Label=""Info"" Color=""BitColor.Info"" />
<BitDateRangePicker Label=""Success"" Color=""BitColor.Success"" />
<BitDateRangePicker Label=""Warning"" Color=""BitColor.Warning"" />
<BitDateRangePicker Label=""SevereWarning"" Color=""BitColor.SevereWarning"" />
<BitDateRangePicker Label=""Error"" Color=""BitColor.Error"" />";

    private readonly string example25RazorCode = @"
<link rel=""stylesheet"" href=""https://cdnjs.cloudflare.com/ajax/libs/font-awesome/7.0.1/css/all.min.css"" />

<BitDateRangePicker Label=""FontAwesome (string)"" Icon=""@(""fa-solid fa-calendar-days"")"" />

<BitDateRangePicker Label=""FontAwesome (Css)"" Icon=""@BitIconInfo.Css(""fa-solid fa-calendar-week"")"" />

<BitDateRangePicker Label=""FontAwesome (Fa)"" Icon=""@BitIconInfo.Fa(""solid calendar"")"" />


<link rel=""stylesheet"" href=""https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css"" />

<BitDateRangePicker Label=""Bootstrap (string)"" Icon=""@(""bi bi-calendar3"")"" />

<BitDateRangePicker Label=""Bootstrap (Css)"" Icon=""@BitIconInfo.Css(""bi bi-calendar-range"")"" />

<BitDateRangePicker Label=""Bootstrap (Bi)"" Icon=""@BitIconInfo.Bi(""calendar3"")"" />


<BitDateRangePicker Label=""Custom nav icons (FA)""
                   PrevMonthNavIcon=""@BitIconInfo.Fa(""solid chevron-left"")""
                   NextMonthNavIcon=""@BitIconInfo.Fa(""solid chevron-right"")""
                   PrevYearNavIcon=""@BitIconInfo.Fa(""solid angles-left"")""
                   NextYearNavIcon=""@BitIconInfo.Fa(""solid angles-right"")""
                   PrevYearRangeNavIcon=""@BitIconInfo.Fa(""solid angles-left"")""
                   NextYearRangeNavIcon=""@BitIconInfo.Fa(""solid angles-right"")""
                   GoToTodayIcon=""@BitIconInfo.Fa(""solid calendar-day"")"" />

<BitDateRangePicker Label=""TimePicker icons (FA)""
                   ShowTimePicker
                   ShowClearButton
                   ShowTimePickerAsOverlay
                   HideTimePickerIcon=""@BitIconInfo.Fa(""solid calendar"")""
                   ShowTimePickerIcon=""@BitIconInfo.Fa(""solid clock"")""
                   ClearButtonIcon=""@BitIconInfo.Fa(""solid xmark"")""
                   StartTimeIncreaseHourIcon=""@BitIconInfo.Fa(""solid chevron-up"")""
                   StartTimeDecreaseHourIcon=""@BitIconInfo.Fa(""solid chevron-down"")""
                   StartTimeIncreaseMinuteIcon=""@BitIconInfo.Fa(""solid chevron-up"")""
                   StartTimeDecreaseMinuteIcon=""@BitIconInfo.Fa(""solid chevron-down"")""
                   EndTimeIncreaseHourIcon=""@BitIconInfo.Fa(""solid chevron-up"")""
                   EndTimeDecreaseHourIcon=""@BitIconInfo.Fa(""solid chevron-down"")""
                   EndTimeIncreaseMinuteIcon=""@BitIconInfo.Fa(""solid chevron-up"")""
                   EndTimeDecreaseMinuteIcon=""@BitIconInfo.Fa(""solid chevron-down"")"" />


<BitDateRangePicker Label=""Custom nav icons (Bootstrap)""
                   PrevMonthNavIcon=""@BitIconInfo.Bi(""chevron-left"")""
                   NextMonthNavIcon=""@BitIconInfo.Bi(""chevron-right"")""
                   PrevYearNavIcon=""@BitIconInfo.Bi(""chevron-double-left"")""
                   NextYearNavIcon=""@BitIconInfo.Bi(""chevron-double-right"")""
                   PrevYearRangeNavIcon=""@BitIconInfo.Bi(""chevron-double-left"")""
                   NextYearRangeNavIcon=""@BitIconInfo.Bi(""chevron-double-right"")""
                   GoToTodayIcon=""@BitIconInfo.Bi(""calendar-event"")"" />";

    private readonly string example26RazorCode = @"
<BitDateRangePicker Label=""Small"" Size=""BitSize.Small"" />
<BitDateRangePicker Label=""Medium (default)"" Size=""BitSize.Medium"" />
<BitDateRangePicker Label=""Large"" Size=""BitSize.Large"" ShowWeekNumbers />

<BitDateRangePicker Label=""Small, standalone, with presets"" Size=""BitSize.Small"" Standalone Presets=""presets"" />";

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

    .custom-selected-day {
        background-color: violet;
    }

    .custom-hovered-days {
        background-color: #9726ff2e;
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

    .custom-start-end {
        color: black;
        background-color: blueviolet;
    }

    .custom-selected-days {
        background-color: #9726ff5e;
    }

    .custom-year-picker {
        border: 1px solid #9726ff5e;
        background-color: blueviolet;
        border-end-end-radius: 0.5rem;
        border-start-end-radius: 0.5rem;
    }
</style>


<BitDateRangePicker AriaLabel=""Styled range"" Style=""margin: 1rem; box-shadow: dodgerblue 0 0 1rem;"" />

<BitDateRangePicker AriaLabel=""Classed range"" Class=""custom-class"" />


<BitDateRangePicker AriaLabel=""Date and time range"" ShowTimePicker
                    Styles=""@(new() { Root = ""margin-inline: 1rem;"",
                                      Focused = ""--focused-background: #b2b2b25a;"",
                                      Input = ""padding: 0.5rem;"",
                                      InputContainer = ""background: var(--focused-background);"",
                                      Group = ""border: 1px solid mediumseagreen; background: #1c73324d;"",
                                      Divider = ""border-color: mediumseagreen;"",
                                      DayPickerMonth = ""color: darkgreen;"",
                                      TodayDayButton = ""background-color: green;"",
                                      HoveredDayButtons = ""background-color: #b4f5b47a;"",
                                      SelectedDayButtons = ""background-color: #36fa368c;"",
                                      EndTimeInputContainer = ""margin-top: 0.5rem;"",
                                      StartAndEndSelectionDays = ""background-color: limegreen;"",
                                      StartTimeIncreaseHourButton = ""background-color: limegreen;"",
                                      StartTimeIncreaseMinuteButton = ""background-color: limegreen;"",
                                      StartTimeDecreaseHourButton = ""background-color: limegreen;"",
                                      StartTimeDecreaseMinuteButton = ""background-color: limegreen;"",
                                      EndTimeIncreaseHourButton = ""background-color: limegreen;"",
                                      EndTimeIncreaseMinuteButton = ""background-color: limegreen;"",
                                      EndTimeDecreaseHourButton = ""background-color: limegreen;"",
                                      EndTimeDecreaseMinuteButton = ""background-color: limegreen;"" })"" />

<BitDateRangePicker @bind-Value=""@classesValue""
                    Label=""Select a date""
                    Classes=""@(new() { Root = ""custom-root"",
                                       Focused = ""custom-focus"",
                                       Input = ""custom-input"",
                                       InputContainer = ""custom-input-container"",
                                       Label = $""custom-label{(classesValue is null ? string.Empty : "" custom-label-top"")}"",
                                       Callout = ""custom-callout"",
                                       DayPickerWrapper = ""custom-day-picker"",
                                       DayButton = ""custom-day"",
                                       TodayDayButton = ""custom-today-day"",
                                       StartAndEndSelectionDays = ""custom-start-end"",
                                       SelectedDayButtons = ""custom-selected-days"",
                                       HoveredDayButtons = ""custom-hovered-days"",
                                       PrevMonthNavButton = ""custom-prev-month"",
                                       NextMonthNavButton = ""custom-next-month"",
                                       DayPickerMonth = ""custom-day-month"",
                                       DayPickerHeader = ""custom-day-header"",
                                       WeekNumbersHeader = ""custom-week-header"",
                                       YearMonthPickerWrapper = ""custom-year-picker"" })"" />

@* CSS variables *@

<BitDateRangePicker Label=""One Style, field and calendar""
                    Style=""--bit-DateRangePicker-input-radius: 2rem; --bit-DateRangePicker-color: var(--bit-clr-suc); --bit-DateRangePicker-text-color: var(--bit-clr-suc-text); --bit-DateRangePicker-hover-color: var(--bit-clr-suc-hover); --bit-DateRangePicker-focus-color: var(--bit-clr-suc-focus); --bit-DateRangePicker-label-color: var(--bit-clr-suc);"" />

<BitDateRangePicker Label=""Roomier calendar, through Styles.Callout""
                    Styles=""@(new() { Callout = ""--bit-DateRangePicker-day-size: 2.5rem; --bit-DateRangePicker-day-radius: 50%; --bit-DateRangePicker-today-radius: 50%; --bit-DateRangePicker-range-radius: 1.25rem; --bit-DateRangePicker-calendar-padding: 1rem;"" })"" />";
    private readonly string example27CsharpCode = @"
private BitDateRangePickerValue? classesValue;";

    private readonly string example28RazorCode = @"
<BitDateRangePicker AriaLabel=""بازه تاریخ"" Dir=""BitDir.Rtl"" />";
}
