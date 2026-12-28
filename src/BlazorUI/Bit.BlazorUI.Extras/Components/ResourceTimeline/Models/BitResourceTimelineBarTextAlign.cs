using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// Which part of a <see cref="BitResourceTimelineBarPlacedText"/> is at the point it is placed at.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<BitResourceTimelineBarTextAlign>))]
public enum BitResourceTimelineBarTextAlign
{
    /// <summary>The text starts at the point.</summary>
    Start,

    /// <summary>The text is centered on the point.</summary>
    Center,

    /// <summary>The text ends at the point.</summary>
    End
}
