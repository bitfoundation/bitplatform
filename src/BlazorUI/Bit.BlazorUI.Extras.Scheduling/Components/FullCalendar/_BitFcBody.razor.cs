using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcBody
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] internal BitFcParts? Parts { get; set; }

    [Parameter] public RenderFragment<BitFullCalendarEvent>? DayEventTemplate { get; set; }

    [Parameter] public bool Loading { get; set; }

    [Parameter] public RenderFragment<BitFullCalendarEvent>? MonthEventTemplate { get; set; }

    [Parameter] public RenderFragment<BitFullCalendarEvent>? TimelineEventTemplate { get; set; }

    [Parameter] public RenderFragment<BitFullCalendarEvent>? WeekEventTemplate { get; set; }

    // The tab strips render only with the toolbar, the view strip only with more than one view and the mode strip
    // only while Timeline is reachable - and the panel role is worth stating only when a tab actually controls it.
    private bool _HasViewTabs => Parts?.HideHeader is false && State?.AvailableViews.Count > 1;
    private bool _HasModeTabs => Parts?.HideHeader is false && State?.IsTimelineModeAvailable is true;
    private bool _IsTabPanel => _HasViewTabs || _HasModeTabs;

    private string? _LabelledBy => State is null || Parts is null ? null : BitStringJoin.Join(' ',
        _HasModeTabs ? Parts.ModeTabId(State.Mode) : null,
        _HasViewTabs ? Parts.ViewTabId(State.View) : null) ?? string.Empty;

    private List<BitFullCalendarEvent> _singleDayEvents = [];
    private List<BitFullCalendarEvent> _multiDayEvents = [];
    private List<BitFullCalendarEvent> _timelineEvents = [];

    protected override void OnInitialized()
    {
        if (State is null)
            return;

        State.OnStateChanged += Refresh;
        ComputeEvents();
    }

    private void Refresh()
    {
        ComputeEvents();
        InvokeAsync(StateHasChanged);
    }

    private void ComputeEvents()
    {
        if (State is null)
            return;

        // The split decides which surface renders an event: the hour grid, or the all-day row above
        // it. An event explicitly marked all-day joins the multi-day bucket even when it covers a
        // single date, so it is never placed on the time axis.
        // Lists of their own on every change: the views keep what they worked out by the lists they are handed.
        _singleDayEvents = [];
        _multiDayEvents = [];
        foreach (var ev in State.Events) (ev.IsAllDayOrMultiDay ? _multiDayEvents : _singleDayEvents).Add(ev);
        _timelineEvents = [.. State.Events];
    }

    public void Dispose()
    {
        if (State is not null)
            State.OnStateChanged -= Refresh;
    }
}
