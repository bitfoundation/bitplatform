using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcWeekViewMultiDayEventsRow
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter(Name = "OnEventClick")] public EventCallback<BitFullCalendarEvent> OnEventClick { get; set; }
    [Parameter] public DateTime Date { get; set; }
    [Parameter] public RenderFragment<BitFullCalendarEvent>? EventTemplate { get; set; }
    [Parameter] public List<BitFullCalendarEvent> MultiDayEvents { get; set; } = [];

    private DateTime[] _weekDays = [];
    private List<BitFullCalendarEvent> _weekEvents = [];
    private Dictionary<BitFullCalendarEvent, int> _eventRows = new();
    private Dictionary<(DateTime Day, int Row), BitFullCalendarEvent> _cellLookup = new();
    private int _rowCount;
    private BitFullCalendarEvent? _selectedEvent;

    protected override void OnParametersSet()
    {
        if (State is null)
            return;

        // The week shape has to come from the calendar's own culture, first-day override, and hidden
        // days - reading the ambient culture here would misalign this row against the grid below it
        // whenever the two differ.
        _weekDays = BitFullCalendarHelpers.GetWeekDates(Date, State.Culture, State.FirstDayOfWeekOverride, State.HiddenDays, State.WeekDayCount);
        _weekEvents = BitFullCalendarHelpers.GetEventsForWeek(MultiDayEvents, Date, State.Culture, State.FirstDayOfWeekOverride, State.WeekDayCount, State.HiddenDays)
            .Where(e => e.IsAllDayOrMultiDay)
            .OrderByDescending(e => (e.EndDate - e.StartDate).TotalDays)
            .ThenBy(e => e.StartDate)
            .ToList();

        _eventRows = new Dictionary<BitFullCalendarEvent, int>();
        var rowUsageByDay = _weekDays.ToDictionary(d => d.Date, _ => new HashSet<int>());
        var nextFreeRowByDay = _weekDays.ToDictionary(d => d.Date, _ => 0);

        foreach (var ev in _weekEvents)
        {
            var evEndInclusive = BitFullCalendarHelpers.GetInclusiveEndDate(ev);
            var evDays = _weekDays
                .Where(d => ev.StartDate.Date <= d.Date && evEndInclusive >= d.Date)
                .ToList();

            // An event whose adjusted range maps to no visible week day must not be assigned a
            // row: All(...) over an empty set is vacuously true and would allocate a phantom row.
            if (evDays.Count == 0)
                continue;

            for (int row = evDays.Max(d => nextFreeRowByDay[d.Date]); ; row++)
            {
                if (evDays.All(d => !rowUsageByDay[d.Date].Contains(row)))
                {
                    _eventRows[ev] = row;
                    foreach (var d in evDays)
                    {
                        var usedRows = rowUsageByDay[d.Date];
                        usedRows.Add(row);
                        while (usedRows.Contains(nextFreeRowByDay[d.Date]))
                            nextFreeRowByDay[d.Date]++;
                    }
                    break;
                }
            }
        }

        _rowCount = _eventRows.Count > 0 ? _eventRows.Values.Max() + 1 : 0;

        // Precompute (day, row) -> event so the render loop is an O(1) lookup instead of a
        // FirstOrDefault scan per cell.
        _cellLookup = new Dictionary<(DateTime, int), BitFullCalendarEvent>();
        foreach (var ev in _weekEvents)
        {
            // Only events that were actually assigned a row participate in the cell lookup;
            // events skipped above (no visible week day) have no entry in _eventRows.
            if (!_eventRows.TryGetValue(ev, out var row))
                continue;
            var evEndInclusive = BitFullCalendarHelpers.GetInclusiveEndDate(ev);
            foreach (var d in _weekDays)
            {
                if (ev.StartDate.Date <= d.Date && evEndInclusive >= d.Date)
                    _cellLookup[(d.Date, row)] = ev;
            }
        }
    }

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
}
