using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcNowIndicator
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }

    private double _offsetHours;
    private Timer? _timer;
    private bool _isDisposed;

    protected override void OnInitialized()
    {
        // Without the calendar's state there is no clock to follow, so no timer is started.
        if (State is null)
            return;

        UpdatePosition();

        // Align the first tick to the next clock-minute boundary so the "now" marker doesn't lag
        // by up to ~60s; subsequent ticks fire every minute.
        var now = State.Now;
        var msUntilNextMinute = 60_000 - ((now.Second * 1000) + now.Millisecond);
        var dueTime = TimeSpan.FromMilliseconds(msUntilNextMinute);

        _timer = new Timer(_ =>
        {
            // The timer can fire after disposal; skip queuing work so StateHasChanged isn't called
            // on a disposed component (which throws ObjectDisposedException).
            if (_isDisposed)
                return;

            // Run both the state mutation and the re-render on the renderer's dispatcher so
            // _offsetHours is never modified outside the synchronization context.
            InvokeAsync(() =>
            {
                if (_isDisposed)
                    return;

                UpdatePosition();
                StateHasChanged();
            });
        }, null, dueTime, TimeSpan.FromMinutes(1));
    }

    private void UpdatePosition()
    {
        if (State is null)
            return;

        // Measured from the grid's first rendered hour, so a grid that starts at 08:00 puts the
        // marker where the clock time actually falls instead of an hour-height per skipped hour off.
        _offsetHours = BitFullCalendarHelpers.GetCurrentTimeLineOffsetHours(State.VisibleStartHour, State.Now);
    }

    public void Dispose()
    {
        _isDisposed = true;
        _timer?.Dispose();
    }
}
