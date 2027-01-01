using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The side of a bar, or of a section of it, a <see cref="BitResourceTimelineBarPlacedText"/> is drawn at.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<BitResourceTimelineBarTextSide>))]
public enum BitResourceTimelineBarTextSide
{
    /// <summary>Above the bar.</summary>
    Top,

    /// <summary>Below the bar.</summary>
    Bottom,

    /// <summary>Before the start of the bar or section, on the bar's center line.</summary>
    Start,

    /// <summary>After the end of the bar or section, on the bar's center line.</summary>
    End
}
