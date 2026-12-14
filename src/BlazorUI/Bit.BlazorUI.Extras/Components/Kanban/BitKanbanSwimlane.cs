namespace Bit.BlazorUI;

/// <summary>
/// A swimlane of a <see cref="BitKanban{TItem}"/>: a row across every column holding the cards whose
/// <see cref="BitKanban{TItem}.SwimlaneKey"/> is its <see cref="Key"/>, such as a team's or a priority's.
/// </summary>
public class BitKanbanSwimlane
{
    /// <summary>
    /// The key the cards of the swimlane have (see <see cref="BitKanban{TItem}.SwimlaneKey"/>), such as a team.
    /// </summary>
    public string Key { get; set; } = "";

    /// <summary>
    /// What the swimlane is called: shown in its header, and in the name of each of its cells for screen readers.
    /// Defaults to its key.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Whether the swimlane is collapsed to its header, its cards hidden; it takes no card while it is. The board's
    /// collapse button (see <see cref="BitKanban{TItem}.Collapsible"/>) changes it.
    /// </summary>
    public bool Collapsed { get; set; }
}
