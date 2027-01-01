using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcFilterEvents
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] public BitFullCalendarStrings? Strings { get; set; }
    [CascadingParameter] internal BitFullCalendarColorScheme? ColorScheme { get; set; }

    private string SelectedColorValue => State?.SelectedColors is { Count: 1 } selectedColors
        ? selectedColors[0]
        : string.Empty;

    private void HandleColorChange(ChangeEventArgs e)
    {
        if (State is null)
            return;

        var value = e.Value?.ToString();
        State.SetColorFilter(string.IsNullOrWhiteSpace(value) ? null : value);
    }

    private void HandleAttendeeChange(ChangeEventArgs e)
    {
        if (State is null)
            return;

        var value = e.Value?.ToString();
        State.SetAttendeeFilter(string.IsNullOrWhiteSpace(value) ? null : value);
    }
}
