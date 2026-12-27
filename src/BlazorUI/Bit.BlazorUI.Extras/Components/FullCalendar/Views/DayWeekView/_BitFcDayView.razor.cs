using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcDayView : IDisposable
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] public BitFullCalendarStrings? Strings { get; set; }
    [CascadingParameter] internal BitFullCalendarChangeNotifier? Notifier { get; set; }
    [CascadingParameter(Name = "OnAddClick")] public EventCallback<BitFullCalendarEvent?> OnAddClick { get; set; }
    [CascadingParameter(Name = "OnEventClick")] public EventCallback<BitFullCalendarEvent> OnEventClick { get; set; }
    [Parameter] public RenderFragment<BitFullCalendarEvent>? EventTemplate { get; set; }
    [Parameter] public List<BitFullCalendarEvent> MultiDayEvents { get; set; } = [];
    [Parameter] public List<BitFullCalendarEvent> SingleDayEvents { get; set; } = [];

    private string? _timeGridScrollSignature;
    private readonly string _scrollContainerId = "bit-bfc-day-timegrid-scroll-" + BitShortId.NewId();
    private Timer? _nowTimer;
    private bool _isDisposed;

    private bool _showAddDialog;
    private DateTime _addStartDate;
    private int _addStartHour;
    private int _addStartMinute;
    private int? _addDurationMinutes;

    private BitFullCalendarEvent? _selectedEvent;
    private int? _dragHour;
    private int? _dragMinute;

    // The hour slots exist only as add/drop targets, so a read-only grid must not expose a focusable
    // no-op button per slot to keyboard and assistive-technology users. A null attribute value is
    // omitted from the rendered markup.
    private string? _slotRole => State?.CanAdd is true ? "button" : null;

    // Roving tabindex: the grid is a single tab stop, and the arrow keys move both the tabbable slot
    // and the focus. Without it a day would put one stop in the tab order per slot - 48 at the
    // default half-hour grid, 96 at a quarter-hour one - and a keyboard user could not tab past it.
    private (int Hour, int Minute)? _focusedSlot;
    private bool _pendingSlotFocus;

    private string SlotElementId(int hour, int minute) => $"{_scrollContainerId}-slot-{hour}-{minute}";

    // The handlers of every slot, kept from one render to the next: a lambda written in the markup is a new delegate on
    // every render, which the renderer takes for a new handler - seven per slot, registered again and sent to the
    // browser with every render of the view. A slot's handlers read the day the view shows when they run.
    private readonly Dictionary<(int Hour, int Minute), SlotHandlers> _slotHandlers = [];
    private string[] _slotTops = [];

    private sealed class SlotHandlers(_BitFcDayView view, int hour, int minute)
    {
        public Action DragEnter { get; } = () => view.OnDragEnterHour(hour, minute);
        public Func<Task> Drop { get; } = () => view.OnDropHour(hour, minute);
        public Action MouseDown { get; } = () => view.OnSlotMouseDown(hour, minute);
        public Action MouseEnter { get; } = () => view.OnSlotMouseEnter(hour, minute);
        public Func<Task> MouseUp { get; } = () => view.OnSlotMouseUpAsync(hour, minute);
        public Func<Task> Click { get; } = () => view.OnHourClickAsync(hour, minute);
        public Func<KeyboardEventArgs, Task> KeyDown { get; } = e => view.OnHourKeyDownAsync(e, hour, minute);
    }

    // The pointer entering a slot is heard only while a range is being picked. A callback with neither a receiver nor a
    // delegate is left out of the markup; a lambda or a null delegate is not - the renderer still registers it with the
    // view as its receiver, and the browser still sends every entry.
    private EventCallback<MouseEventArgs> MouseEnterOf(SlotHandlers handlers)
        => _selectionAnchor is null ? default : EventCallback.Factory.Create<MouseEventArgs>(this, handlers.MouseEnter);

    // The grid's own release and exit end a range being picked, and are heard only then: with none, the pointer leaving
    // the grid rendered the whole view to cancel nothing.
    private EventCallback<MouseEventArgs> RangeSelectionCancel
        => _selectionAnchor is null ? default : EventCallback.Factory.Create<MouseEventArgs>(this, CancelRangeSelection);

    private SlotHandlers SlotHandlersOf(int hour, int minute)
    {
        if (_slotHandlers.TryGetValue((hour, minute), out var handlers)) return handlers;

        return _slotHandlers[(hour, minute)] = new(this, hour, minute);
    }

    // Where each slot of an hour starts, as a percentage of the hour: the same in every hour.
    private string[] SlotTops(int slots)
    {
        if (_slotTops.Length == slots) return _slotTops;

        var tops = new string[slots];
        for (var i = 0; i < slots; i++) tops[i] = (i * 100.0 / slots).ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
        return _slotTops = tops;
    }

    /// <summary>
    /// Shades a slot that falls outside the business hours, so the schedulable part of the day reads
    /// at a glance. Off unless the consumer asked for it.
    /// </summary>
    private string? OffHoursClass(int hour, int minute)
        => State is not null
           && State.HighlightBusinessHours
           && State.IsBusinessTime(State.SelectedDate.Date.AddHours(hour).AddMinutes(minute)) is false
            ? "bit-bfc-slot-off"
            : null;

    /// <summary>
    /// True when a remembered slot still exists in the grid being rendered. The visible hour window
    /// and the slot duration are settings the user can change while the view is open, which would
    /// otherwise leave the tab stop on an hour or a minute the grid no longer draws - and the grid
    /// with no tab stop at all.
    /// </summary>
    private bool IsSlotInGrid((int Hour, int Minute) slot)
        => State is not null
           && slot.Hour >= State.VisibleStartHour
           && slot.Hour < State.VisibleEndHour
           && Array.IndexOf(State.SlotMinutes, slot.Minute) >= 0;

    private (int Hour, int Minute) RovingSlot =>
        _focusedSlot is { } slot && IsSlotInGrid(slot)
            ? slot
            : State is null ? default : (State.VisibleStartHour, State.SlotMinutes[0]);

    private string? SlotTabIndex(int hour, int minute)
    {
        if (State is null || State.CanAdd is false)
            return null;

        return RovingSlot == (hour, minute) ? "0" : "-1";
    }

    /// <summary>
    /// Moves the roving slot by <paramref name="delta"/> slots along the time axis, clamped to the
    /// grid, and remembers that the focus has to follow on the next render.
    /// </summary>
    private void MoveRovingSlot(int delta)
    {
        if (State is null)
            return;

        var slots = State.SlotMinutes;
        var (hour, minute) = RovingSlot;
        var index = Array.IndexOf(slots, minute);
        if (index < 0) index = 0;

        var absolute = ((hour - State.VisibleStartHour) * slots.Length) + index + delta;
        var total = State.VisibleHourCount * slots.Length;
        absolute = Math.Clamp(absolute, 0, total - 1);

        SetRovingSlot(State.VisibleStartHour + (absolute / slots.Length), slots[absolute % slots.Length]);
    }

    private void SetRovingSlot(int hour, int minute)
    {
        _focusedSlot = (hour, minute);
        _pendingSlotFocus = true;
    }

    // Range selection: pressing on a slot and dragging over its neighbours picks the span the new
    // event should cover. A press and release on the SAME slot is left to the click handler, which
    // is the path a plain click has always taken, so a single slot is never handled twice.
    private int? _selectionAnchor;
    private int? _selectionFocus;

    private int SlotIndex(int hour, int minute)
    {
        if (State is null)
            return 0;

        var slots = State.SlotMinutes;
        var minuteIndex = Array.IndexOf(slots, minute);
        if (minuteIndex < 0) minuteIndex = 0;
        return ((hour - State.VisibleStartHour) * slots.Length) + minuteIndex;
    }

    private (int Hour, int Minute) SlotAt(int index)
    {
        if (State is null)
            return default;

        var slots = State.SlotMinutes;
        var total = State.VisibleHourCount * slots.Length;
        index = Math.Clamp(index, 0, Math.Max(0, total - 1));
        return (State.VisibleStartHour + (index / slots.Length), slots[index % slots.Length]);
    }

    private bool CanSelectRange => State is not null && State.CanAdd && State.AllowRangeSelection;

    private bool IsSlotSelected(int hour, int minute)
    {
        if (_selectionAnchor is not { } anchor || _selectionFocus is not { } focus)
            return false;

        var index = SlotIndex(hour, minute);
        return index >= Math.Min(anchor, focus) && index <= Math.Max(anchor, focus);
    }

    private void OnSlotMouseDown(int hour, int minute)
    {
        if (CanSelectRange is false)
            return;

        _selectionAnchor = _selectionFocus = SlotIndex(hour, minute);
    }

    private void OnSlotMouseEnter(int hour, int minute)
    {
        if (_selectionAnchor is null)
            return;

        _selectionFocus = SlotIndex(hour, minute);
    }

    private async Task OnSlotMouseUpAsync(int hour, int minute)
    {
        if (State is null || _selectionAnchor is not { } anchor)
            return;

        var focus = SlotIndex(hour, minute);
        _selectionAnchor = null;
        _selectionFocus = null;

        // One slot means a plain click, which the click handler already covers.
        if (focus == anchor)
            return;

        var first = Math.Min(anchor, focus);
        var last = Math.Max(anchor, focus);
        var (startHour, startMinute) = SlotAt(first);
        await OpenAddForRangeAsync(startHour, startMinute, (last - first + 1) * State.SlotDurationMinutes);
    }

    private void CancelRangeSelection()
    {
        _selectionAnchor = null;
        _selectionFocus = null;
    }

    private async Task OpenAddForRangeAsync(int hour, int minute, int durationMinutes)
    {
        if (State is null || State.CanAdd is false)
            return;

        if (OnAddClick.HasDelegate)
        {
            await OnAddClick.InvokeAsync(
                BitFullCalendarHelpers.CreateDraftEventForTimeSlot(State.SelectedDate, hour, minute, durationMinutes));
            return;
        }

        _addStartDate = State.SelectedDate;
        _addStartHour = hour;
        _addStartMinute = minute;
        _addDurationMinutes = durationMinutes;
        _showAddDialog = true;
    }

    protected override void OnInitialized()
    {
        // Without the calendar's state there is no panel to keep fresh, so no timer is started.
        if (State is null)
            return;

        // The "Happening now" panel and the hour labels next to the current time are derived from the
        // calendar's clock; refresh as it shows a new minute so they don't go stale during long sessions
        // and the labels keep up with the current-time line. The callback can fire after disposal, so
        // guard against re-rendering a disposed component.
        _nowTimer = new Timer(_ =>
        {
            if (_isDisposed)
                return;
            InvokeAsync(() =>
            {
                if (_isDisposed)
                    return;
                StateHasChanged();
            });
        }, null, BitFullCalendarHelpers.GetTimeToNextMinute(State.Now), TimeSpan.FromMinutes(1));
    }

    private async Task SelectEvent(BitFullCalendarEvent ev)
    {
        if (OnEventClick.HasDelegate)
        {
            await OnEventClick.InvokeAsync(ev);
            return;
        }
        _selectedEvent = ev;
    }
    private void CloseEventDetails() => _selectedEvent = null;

    private async Task OnHourClickAsync(int hour, int minute = 0)
    {
        if (State is null || State.CanAdd is false)
            return;

        if (OnAddClick.HasDelegate)
        {
            var draft = BitFullCalendarHelpers.CreateDraftEventForTimeSlot(
                State.SelectedDate, hour, minute, State.SlotDurationMinutes);
            await OnAddClick.InvokeAsync(draft);
            return;
        }

        _addStartDate = State.SelectedDate;
        _addStartHour = hour;
        _addStartMinute = minute;
        // A plain click covers one slot; only a dragged range carries its own length.
        _addDurationMinutes = null;
        _showAddDialog = true;
    }

    private async Task OnHourKeyDownAsync(KeyboardEventArgs e, int hour, int minute = 0)
    {
        if (State is null)
            return;

        // The slot the key came from is the one the roving tabindex should sit on, whatever the
        // previous arrow keys had selected.
        switch (e.Key)
        {
            case "Enter" or " " or "Spacebar":
                // Ignore auto-repeat so a held key only creates a single draft event.
                if (e.Repeat is false)
                    await OnHourClickAsync(hour, minute);
                return;

            case "ArrowDown":
                SetRovingSlot(hour, minute);
                MoveRovingSlot(1);
                return;

            case "ArrowUp":
                SetRovingSlot(hour, minute);
                MoveRovingSlot(-1);
                return;

            case "PageDown":
                SetRovingSlot(hour, minute);
                MoveRovingSlot(State.SlotMinutes.Length);
                return;

            case "PageUp":
                SetRovingSlot(hour, minute);
                MoveRovingSlot(-State.SlotMinutes.Length);
                return;

            case "Home":
                SetRovingSlot(State.VisibleStartHour, State.SlotMinutes[0]);
                return;

            case "End":
                SetRovingSlot(State.VisibleEndHour - 1, State.SlotMinutes[^1]);
                return;
        }
    }

    private string? HourSlotAriaLabel(int hour, int minute = 0)
    {
        // The slot is inert in read-only mode, so it carries no label to announce.
        if (State is null || Strings is null || State.CanAdd is false)
            return null;

        var start = State.SelectedDate.Date.AddHours(hour).AddMinutes(minute);
        return $"{Strings.AddEventHoverHint}, {BitFullCalendarHelpers.FormatTime(start, State.Use24HourFormat, State.Culture)}"
               + State.DescribeBackground(start, start.AddMinutes(State.SlotDurationMinutes));
    }

    private async Task OnDropHour(int hour, int minute)
    {
        _dragHour = null;
        _dragMinute = null;
        if (State is null || Notifier is null)
            return;

        await Notifier.HandleDropAsync(State.SelectedDate, hour, minute);
    }

    private void OnDragEnterHour(int hour, int minute)
    {
        if (State is null || !State.IsDragging)
            return;

        _dragHour = hour;
        _dragMinute = minute;
    }

    private string GetHourDropClass(int hour, int minute)
    {
        if (State is null || !State.IsDragging)
            return string.Empty;

        // The first slot of an hour keeps the "hour" highlight (it shades the top of the row); every
        // later slot in the same hour uses the plain block highlight.
        return _dragHour == hour && _dragMinute == minute
            ? (minute == 0 ? "bit-bfc-drop-preview-hour" : "bit-bfc-drop-preview-half")
            : string.Empty;
    }

    private string? BuildTimeGridScrollSignature() => State is null ? null :
        FormattableString.Invariant($"{State.SelectedDate:yyyy-MM-dd}|{State.StartOfDayHour}|{State.VisibleStartHour}|{State.VisibleEndHour}");

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Without the calendar's state nothing was rendered to focus or scroll.
        if (State is null)
            return;

        // The arrow keys only moved the tabbable slot; the focus has to follow it here, once the
        // new tabindex has actually been rendered.
        if (_pendingSlotFocus)
        {
            _pendingSlotFocus = false;
            var (hour, minute) = RovingSlot;
            await BitFcFocusInterop.TryFocusAsync(JS, SlotElementId(hour, minute));
        }

        var sig = BuildTimeGridScrollSignature();
        if (sig == _timeGridScrollSignature)
            return;

        // The grid's first row is VisibleStartHour, so the scroll offset is measured from there
        // rather than from midnight.
        if (await BitFcTimeGridScrollInterop.TryScrollToStartOfDayAsync(
                JS,
                _scrollContainerId,
                State.StartOfDayHour - State.VisibleStartHour))
            _timeGridScrollSignature = sig;
    }

    public void Dispose()
    {
        _isDisposed = true;
        _nowTimer?.Dispose();
    }
}
