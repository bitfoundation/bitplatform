using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// The texts drawn around a <see cref="BitResourceTimelineAllocation"/> bar, or around one of its
/// <see cref="BitResourceTimelineBarSection"/>s, one per position. A position left null draws nothing. For texts at any
/// other point, see <see cref="BitResourceTimelineBarPlacedText"/>.
/// <para>
/// The top and bottom texts sit on a line just above and just below the main bar (past the icons positioned above or
/// below it): the start ones aligned with the bar's start edge, the center ones centered on it, the end ones aligned
/// with its end edge. The <see cref="Start"/> and <see cref="End"/> texts sit on the bar's center line, just before its
/// start and just after its end (past any delay bar and the icons outside that end). The before and after texts are on
/// the lines of the top and bottom ones, past the start and end edges.
/// </para>
/// <para>
/// Around a section, the positions are those of the section's own edges and center, so its <see cref="Start"/> and
/// <see cref="End"/> texts are drawn over the bar where the section does not reach the bar's edge.
/// </para>
/// <para>
/// The three texts of a line are drawn only where they do not overlap: on a bar too narrow for all of them, the center
/// one is drawn, then the start one where it clears it, then the end one where it clears both, and the before and after
/// ones last. With
/// <see cref="BitResourceTimelineOptions.StickyBarLabels"/>, the center one slides between the start and end ones
/// where there is room for it. With <see cref="BitResourceTimelineOptions.AlwaysShowBarTexts"/>, all three are drawn
/// even on bars narrower than <see cref="BitResourceTimelineOptions.MinBarWidthForLabels"/>, side by side. Each
/// text stays at its own bar; <see cref="BitResourceTimelineOptions.StackOnLabelCollision"/> and
/// <see cref="BitResourceTimelineOptions.StackLabelClearance"/> decide whether bars are stacked to keep theirs apart.
/// </para>
/// <para>
/// The first text of <see cref="TopCenter"/>, <see cref="TopStart"/>, <see cref="TopEnd"/>, <see cref="Start"/>,
/// <see cref="End"/>, <see cref="BottomCenter"/>, <see cref="BottomStart"/>, <see cref="BottomEnd"/>,
/// <see cref="TopBefore"/>, <see cref="TopAfter"/>, <see cref="BottomBefore"/> and <see cref="BottomAfter"/>, in that
/// order, is the bar's label in its default tooltip and its accessible name. The texts of a section never are.
/// </para>
/// </summary>
public class BitResourceTimelineBarTexts
{
    /// <summary>
    /// The text drawn above the bar, aligned with its start edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? TopStart { get; set; }

    /// <summary>
    /// The text drawn above the bar, centered on it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? TopCenter { get; set; }

    /// <summary>
    /// The text drawn above the bar, aligned with its end edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? TopEnd { get; set; }

    /// <summary>
    /// The text drawn on the bar's center line just before its start edge (past its start delay bar and the icons
    /// outside its start).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? Start { get; set; }

    /// <summary>
    /// The text drawn on the bar's center line just after its end edge (past its end delay bar and the icons outside
    /// its end). With <see cref="BitResourceTimelineOptions.CollapseMatchingEdgeLabels"/>, it may be drawn once for this
    /// bar and the next one when it says the same as that bar's <see cref="Start"/> text.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? End { get; set; }

    /// <summary>
    /// The text drawn under the bar, aligned with its start edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? BottomStart { get; set; }

    /// <summary>
    /// The text drawn under the bar, centered on it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? BottomCenter { get; set; }

    /// <summary>
    /// The text drawn under the bar, aligned with its end edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? BottomEnd { get; set; }

    /// <summary>
    /// The text drawn on the line above the bar, ending just before its start edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? TopBefore { get; set; }

    /// <summary>
    /// The text drawn on the line above the bar, starting just after its end edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? TopAfter { get; set; }

    /// <summary>
    /// The text drawn on the line below the bar, ending just before its start edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? BottomBefore { get; set; }

    /// <summary>
    /// The text drawn on the line below the bar, starting just after its end edge.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineBarText? BottomAfter { get; set; }
}
