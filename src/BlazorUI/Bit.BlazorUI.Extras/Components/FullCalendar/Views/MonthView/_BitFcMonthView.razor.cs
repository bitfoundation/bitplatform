using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcMonthView
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] public BitFullCalendarStrings? Strings { get; set; }
    [Parameter] public RenderFragment<BitFullCalendarEvent>? EventTemplate { get; set; }
    [Parameter] public List<BitFullCalendarEvent> MultiDayEvents { get; set; } = [];
    [Parameter] public List<BitFullCalendarEvent> SingleDayEvents { get; set; } = [];

    private readonly string _gridId = "bit-bfc-month-grid-" + BitShortId.NewId();

    // The events of every day of the grid, worked out once from the lists the calendar hands in (new ones on every change
    // of its state), the month and the settings they are laid out by: every render of the month used to lay all the
    // events out again, and each of its 42 cells to go through all of them for its own.
    private static readonly List<(BitFullCalendarEvent Event, int Position, bool IsMultiDay)> NoCellEvents = [];
    private (List<BitFullCalendarEvent> Multi, int MultiCount, List<BitFullCalendarEvent> Single, int SingleCount,
             DateTime First, DateTime Last, DateTime Month, System.Globalization.CultureInfo Culture, int Max)? _cellEventsKey;
    private Dictionary<DateTime, List<(BitFullCalendarEvent Event, int Position, bool IsMultiDay)>> _cellEvents = [];

    private Dictionary<DateTime, List<(BitFullCalendarEvent Event, int Position, bool IsMultiDay)>> CellEventsOf(List<BitFullCalendarCell> cells)
    {
        if (State is null || cells.Count == 0) return [];

        var culture = State.Culture;
        (List<BitFullCalendarEvent> Multi, int MultiCount, List<BitFullCalendarEvent> Single, int SingleCount,
         DateTime First, DateTime Last, DateTime Month, System.Globalization.CultureInfo Culture, int Max) key =
            (MultiDayEvents, MultiDayEvents.Count, SingleDayEvents, SingleDayEvents.Count, cells[0].Date.Date, cells[^1].Date.Date,
             BitFullCalendarHelpers.StartOfCulturalMonth(State.SelectedDate, culture), culture, State.MaxEventsPerDayCell);
        if (_cellEventsKey is { } last
            && ReferenceEquals(last.Multi, key.Multi) && last.MultiCount == key.MultiCount
            && ReferenceEquals(last.Single, key.Single) && last.SingleCount == key.SingleCount
            && last.First == key.First && last.Last == key.Last && last.Month == key.Month
            && ReferenceEquals(last.Culture, key.Culture) && last.Max == key.Max)
        {
            return _cellEvents;
        }

        var positions = BitFullCalendarHelpers.CalculateMonthEventPositions(MultiDayEvents, SingleDayEvents, State.SelectedDate, culture, State.MaxEventsPerDayCell);
        _cellEvents = BitFullCalendarHelpers.GetMonthCellEventsByDay(cells[0].Date, cells[^1].Date, [.. MultiDayEvents, .. SingleDayEvents],
                                                                     positions, State.MaxEventsPerDayCell);
        _cellEventsKey = key;
        return _cellEvents;
    }

    // Roving tabindex: the month grid is a single tab stop, and the arrow keys move both the
    // tabbable cell and the focus. Without it every one of the ~42 cells would sit in the tab order.
    private List<BitFullCalendarCell> _cells = [];
    private int _columnCount = 7;
    private DateTime? _focusedDate;
    private bool _pendingCellFocus;

    /// <summary>
    /// The cell that owns the tab stop: the one the arrow keys landed on, else the first day of the
    /// month being shown, else the first rendered cell.
    /// </summary>
    private DateTime RovingDate
    {
        get
        {
            if (_focusedDate is { } focused && _cells.Any(c => c.Date.Date == focused.Date && IsFocusable(c)))
                return focused.Date;

            var firstFocusable = _cells.FirstOrDefault(c => c.CurrentMonth && IsFocusable(c))
                                 ?? _cells.FirstOrDefault(IsFocusable);
            return (firstFocusable ?? _cells.FirstOrDefault())?.Date.Date ?? State?.Today ?? default;
        }
    }

    /// <summary>
    /// True when a cell actually renders the stop the roving tabindex moves between - its add button, or in a
    /// read-only calendar its day number: a blanked day borrowed from a neighbouring month, or one the date bounds
    /// made inert, renders neither.
    /// </summary>
    private bool IsFocusable(BitFullCalendarCell cell)
        => State is not null
           && (cell.CurrentMonth || State.ShowNonCurrentDates)
           && State.IsDateInAllowedRange(cell.Date);

    private string CellButtonId(DateTime date) => FormattableString.Invariant($"{_gridId}-{date:yyyyMMdd}");

    /// <summary>
    /// Opens a week from its number on the rail. The date moves in every case; the view only follows
    /// when the consumer left the week view in the allowed set.
    /// </summary>
    private void GoToWeek(DateTime date)
    {
        if (State is null || State.IsDateInAllowedRange(date) is false)
            return;

        State.SetSelectedDate(date);
        if (State.IsViewAvailable(BitFullCalendarView.Week))
            State.SetView(BitFullCalendarView.Week);
    }

    private void OnCellKeyDown((DateTime Date, KeyboardEventArgs Args) payload)
    {
        if (State is null)
            return;

        // PageUp and PageDown turn the month (Shift: the year) and keep the day, the way every date grid pages.
        if (payload.Args.Key is "PageUp" or "PageDown")
        {
            var sign = payload.Args.Key == "PageDown" ? 1 : -1;
            var calendar = State.Culture.DateTimeFormat.Calendar;
            try
            {
                FocusDateBeyondGrid(payload.Args.ShiftKey
                                        ? calendar.AddYears(payload.Date, sign)
                                        : calendar.AddMonths(payload.Date, sign), sign);
            }
            catch (ArgumentOutOfRangeException)
            {
                // Paging past the first or the last date the calendar system supports goes nowhere.
            }
            return;
        }

        // Enter and Space are the button's own activation keys, so they are left alone.
        var delta = payload.Args.Key switch
        {
            // The arrow keys follow the reading direction, which the grid flips in right-to-left.
            "ArrowRight" => State.IsRtl ? -1 : 1,
            "ArrowLeft" => State.IsRtl ? 1 : -1,
            "ArrowDown" => _columnCount,
            "ArrowUp" => -_columnCount,
            _ => 0
        };

        var index = _cells.FindIndex(c => c.Date.Date == payload.Date.Date);
        if (index < 0)
            return;

        var target = payload.Args.Key switch
        {
            // Home and End walk to the ends of the cell's own week row.
            "Home" => index - (index % _columnCount),
            "End" => index - (index % _columnCount) + _columnCount - 1,
            _ => delta == 0 ? -1 : index + delta
        };

        if (target < 0 && delta == 0)
            return;

        var isHomeOrEnd = payload.Args.Key is "Home" or "End";

        // A cell that renders no add button owns no tab stop, so the walk steps over it in the
        // direction it was already going instead of stranding the focus on an inert cell - except
        // Home and End, which walk back toward the cell they started from to stay in its row.
        var step = target - index;
        if (step != 0)
        {
            var direction = isHomeOrEnd ? -Math.Sign(step) : Math.Sign(step);
            while (target >= 0 && target < _cells.Count && target != index && IsFocusable(_cells[target]) is false)
                target += direction;
        }

        if (target >= 0 && target < _cells.Count && IsFocusable(_cells[target]))
        {
            if (target == index)
                return;

            _focusedDate = _cells[target].Date.Date;
            _pendingCellFocus = true;
            StateHasChanged();
            return;
        }

        // An arrow that runs off the grid (or into the blank days a hidden neighbouring month leaves) carries on
        // into the next or the previous month, the way the dates themselves do.
        if (isHomeOrEnd is false)
        {
            var forward = delta > 0;
            var days = Math.Abs(delta) == _columnCount ? 7 : 1;
            FocusDateBeyondGrid(payload.Date.AddDays(forward ? days : -days), forward ? 1 : -1);
        }
    }

    /// <summary>
    /// Brings the month of <paramref name="date"/> into view and focuses its day: a hidden weekday moves on to the next
    /// shown one in <paramref name="direction"/>, and a date outside the allowed window goes nowhere.
    /// </summary>
    private void FocusDateBeyondGrid(DateTime date, int direction)
    {
        if (State is null)
            return;

        date = date.Date;
        for (var i = 0; i < 7 && State.HiddenDays.Contains(date.DayOfWeek); i++)
            date = date.AddDays(direction);

        if (State.IsDateInAllowedRange(date) is false)
            return;

        _focusedDate = date;
        _pendingCellFocus = true;
        State.SetSelectedDate(date);
        StateHasChanged();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The arrow keys only moved the tabbable cell; the focus has to follow it here, once the
        // new tabindex has actually been rendered.
        if (_pendingCellFocus is false || State is null)
            return;

        _pendingCellFocus = false;
        await BitFcFocusInterop.TryFocusAsync(JS, CellButtonId(RovingDate));
    }
}
