using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcEventBullet
{
    // Read for its notification alone: of what the calendar cascades, only the state renders a part again.
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] internal BitFullCalendarColorScheme? ColorScheme { get; set; }

    [Parameter] public string? Color { get; set; }
}
