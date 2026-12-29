using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// A text drawn at a point of its own around a <see cref="BitResourceTimelineAllocation"/> bar or one of its
/// <see cref="BitResourceTimelineBarSection"/>s, rather than at one of the positions of
/// <see cref="BitResourceTimelineBarTexts"/>. Any number of them can be given, each with its own color, font and offset.
/// <para>
/// A text at the <see cref="BitResourceTimelineBarTextSide.Top"/> or <see cref="BitResourceTimelineBarTextSide.Bottom"/>
/// is placed along the bar (or section) by <see cref="Time"/>, or else by <see cref="Percent"/>, or else at its center.
/// Those at the <see cref="BitResourceTimelineBarTextSide.Start"/> or <see cref="BitResourceTimelineBarTextSide.End"/>
/// are set one after the other in list order, away from the bar (or section).
/// </para>
/// </summary>
public class BitResourceTimelineBarPlacedText : BitResourceTimelineBarText
{
    /// <summary>
    /// The side of the bar or section the text is drawn at. Defaults to <see cref="BitResourceTimelineBarTextSide.Top"/>.
    /// </summary>
    public BitResourceTimelineBarTextSide Side { get; set; } = BitResourceTimelineBarTextSide.Top;

    /// <summary>
    /// Which part of the text is at its point: its start, center or end. Has no effect at the start and end sides.
    /// Defaults to <see cref="BitResourceTimelineBarTextAlign.Center"/>.
    /// </summary>
    public BitResourceTimelineBarTextAlign Align { get; set; } = BitResourceTimelineBarTextAlign.Center;

    /// <summary>
    /// The time the text is placed at. Wins over <see cref="Percent"/>. Clamped to the bar or section. Has no effect at
    /// the start and end sides. An absolute time, so moving the bar leaves the text at it.
    /// </summary>
    [JsonConverter(typeof(BitResourceTimelineNullableUnixMillisecondsConverter))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? Time { get; set; }

    /// <summary>
    /// The point the text is placed at as a percentage (0-100) of the duration of the bar or section, measured from its
    /// start. Used when <see cref="Time"/> is null; the center (50) when both are. Has no effect at the start and end
    /// sides.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Percent { get; set; }
}
