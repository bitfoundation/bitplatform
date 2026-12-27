using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcTimeColumn
{
    [CascadingParameter] public BitFullCalendarState? State { get; set; }

    /// <summary>
    /// Where the current time is drawn beside the labels, in hours from the first one; null where it is not (the week
    /// view draws it inside today's column).
    /// </summary>
    [Parameter] public double? NowOffsetHours { get; set; }
}
