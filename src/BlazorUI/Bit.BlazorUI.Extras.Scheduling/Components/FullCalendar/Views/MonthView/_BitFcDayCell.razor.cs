using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcDayCell
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] public BitFullCalendarStrings? Strings { get; set; }
    [CascadingParameter] internal BitFullCalendarChangeNotifier? Notifier { get; set; }
    [CascadingParameter] internal BitFcParts? Parts { get; set; }
    [CascadingParameter] internal BitFullCalendarColorScheme? ColorScheme { get; set; }
    [CascadingParameter(Name = "OnAddClick")] public EventCallback<BitFullCalendarEvent?> OnAddClick { get; set; }
    [CascadingParameter(Name = "OnEventClick")] public EventCallback<BitFullCalendarEvent> OnEventClick { get; set; }
    /// <summary>DOM id of the cell's roving tab stop - its add button, or the day number of a read-only month - so the
    /// month view can move focus onto it.</summary>
    [Parameter] public string? AddButtonId { get; set; }

    [Parameter] public BitFullCalendarCell? Cell { get; set; }

    /// <summary>
    /// The cell's events, each in its row, as the month view works them out for every cell at once; without them the
    /// cell finds its own among <see cref="Events"/>.
    /// </summary>
    [Parameter] public List<(BitFullCalendarEvent Event, int Position, bool IsMultiDay)>? CellEvents { get; set; }

    [Parameter] public Dictionary<string, int> EventPositions { get; set; } = new();

    [Parameter] public List<BitFullCalendarEvent> Events { get; set; } = [];

    [Parameter] public RenderFragment<BitFullCalendarEvent>? EventTemplate { get; set; }

    /// <summary>
    /// True for the cell in the grid's trailing column, which drops its column separator. The view
    /// marks it because the grid is not always seven wide: a work week narrows it and the
    /// week-number rail adds a leading child to every row.
    /// </summary>
    [Parameter] public bool LastColumn { get; set; }

    /// <summary>Raised for every key pressed on the cell's roving tab stop, together with this cell's date.</summary>
    [Parameter] public EventCallback<(DateTime Date, KeyboardEventArgs Args)> OnCellKeyDown { get; set; }

    /// <summary>
    /// True for the first day a week row shows (its leading column, or the first day after the blanked days of a
    /// neighbouring month), where a multi-day event that began earlier starts the row's run of its bar.
    /// </summary>
    [Parameter] public bool RowStart { get; set; }

    /// <summary>
    /// True while this cell owns the month grid's single tab stop. The month view moves it with the
    /// arrow keys so the grid never puts one stop in the tab order per day.
    /// </summary>
    [Parameter] public bool TabStop { get; set; }

    private bool _showEventList;

    private List<BitFullCalendarEvent> GetWholeDayBackground(bool isBlank)
        => isBlank || Cell is null || State is null ? [] : State.GetWholeDayBackground(Cell.Date);
    private bool _showAddDialog;
    private DateTime _addDraftStart;
    private BitFullCalendarEvent? _selectedEvent;

    private async Task ShowEventDetails(BitFullCalendarEvent ev)
    {
        if (OnEventClick.HasDelegate)
        {
            await OnEventClick.InvokeAsync(ev);
            return;
        }
        _selectedEvent = ev;
    }
    private void CloseEventDetails() => _selectedEvent = null;

    /// <summary>
    /// Opens this single day from its number. The date moves in every case; the view only follows
    /// when the consumer left the day view in the allowed set.
    /// </summary>
    private void GoToDayView()
    {
        if (Cell is null || State is null || State.IsDateInAllowedRange(Cell.Date) is false)
            return;

        State.SetSelectedDate(Cell.Date);
        if (State.IsViewAvailable(BitFullCalendarView.Day))
            State.SetView(BitFullCalendarView.Day);
    }

    private async Task OnCellClick()
    {
        // A date outside the allowed window is not navigable, so the whole click is inert there.
        if (Cell is null || State is null || State.IsDateInAllowedRange(Cell.Date) is false)
            return;

        State.SetSelectedDate(Cell.Date);

        // Selecting the date above is navigation and stays available in read-only mode; only the
        // add affordance behind the same click is suppressed.
        if (State.CanAdd is false)
            return;

        // Build the draft once and use it for both the external add handler and the built-in dialog
        // fallback so they always agree on the start date/time. Seed from the calendar's start-of-day
        // hour (matching the other month-view add entry points) instead of DateTime.Now.Hour.
        var draft = BitFullCalendarHelpers.CreateDraftEventForTimeSlot(
            Cell.Date, State.StartOfDayHour, 0, State.SlotDurationMinutes);

        if (OnAddClick.HasDelegate)
        {
            await OnAddClick.InvokeAsync(draft);
        }
        else
        {
            _addDraftStart = draft.StartDate;
            _showAddDialog = true;
        }
    }

    /// <summary>
    /// True for the segment that starts a run of <paramref name="ev"/>'s bar in this week row: its own first day, the row's
    /// first shown day, or the first shown day after its start when the start falls on a hidden weekday.
    /// </summary>
    private bool IsLeadSegment(BitFullCalendarEvent ev, string position)
    {
        if (RowStart || position is "first" or "none" || Cell is null || State is null)
            return true;

        var previousShown = Cell.Date.Date.AddDays(-1);
        for (var i = 0; i < 6 && State.HiddenDays.Contains(previousShown.DayOfWeek); i++)
            previousShown = previousShown.AddDays(-1);

        return ev.StartDate.Date > previousShown;
    }

    private string GetBadgePosition(BitFullCalendarEvent ev, DateTime cellDate)
    {
        if (ev.IsSingleDay) return "none";
        if (ev.StartDate.Date == cellDate.Date) return "first";
        // Treat a 00:00 end as ending the previous day (exclusive midnight), consistent with
        // GetMonthCellEvents, so the badge on the true last day is marked "last" rather than "middle".
        var lastDate = BitFullCalendarHelpers.GetInclusiveEndDate(ev);
        if (lastDate == cellDate.Date) return "last";
        return "middle";
    }

    private async Task OnDrop()
    {
        if (State is null || Notifier is null)
            return;

        if (Cell is null)
        {
            State.EndDrag();
            return;
        }

        // Dropping onto a date the calendar cannot navigate to would move the event out of sight,
        // so the gesture is dropped (and reported) instead of committed.
        if (State.IsDateInAllowedRange(Cell.Date) is false)
        {
            State.EndDrag();
            Notifier.ReportRefusal(BitFullCalendarChangeRefusal.OutOfRange);
            return;
        }

        await Notifier.HandleDropAsync(Cell.Date);
    }
}
