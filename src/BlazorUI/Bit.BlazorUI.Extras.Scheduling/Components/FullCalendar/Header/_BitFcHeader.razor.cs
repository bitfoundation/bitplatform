using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcHeader
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] public BitFullCalendarStrings? Strings { get; set; }
    [CascadingParameter] public BitFullCalendarSettings? Settings { get; set; }
    [CascadingParameter] internal BitFcParts? Parts { get; set; }
    [CascadingParameter(Name = "HideFilters")] public bool HideFilters { get; set; }
    [CascadingParameter(Name = "HideSettings")] public bool HideSettings { get; set; }
    [CascadingParameter(Name = "OnAddClick")] public EventCallback<BitFullCalendarEvent?> OnAddClick { get; set; }

    private bool _showAddDialog;

    private async Task OnAddEventClick()
    {
        if (State is null || State.CanAdd is false)
            return;

        if (OnAddClick.HasDelegate)
        {
            // One slot long, like every other draft (the built-in dialog, a month day, a grid slot).
            var draft = BitFullCalendarHelpers.CreateDraftEventForTimeSlot(
                State.SelectedDate,
                State.StartOfDayHour,
                0,
                State.SlotDurationMinutes);
            await OnAddClick.InvokeAsync(draft);
        }
        else
            _showAddDialog = true;
    }

    protected override void OnInitialized()
    {
        if (State is not null)
            State.OnStateChanged += Refresh;
    }

    private void Refresh() => InvokeAsync(StateHasChanged);

    public void Dispose()
    {
        if (State is not null)
            State.OnStateChanged -= Refresh;
    }
}
