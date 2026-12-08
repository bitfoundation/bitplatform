namespace Bit.BlazorUI;

/// <summary>
/// A column of a <see cref="BitKanban{TItem}"/>: the cards whose <see cref="BitKanban{TItem}.ColumnKey"/> is its
/// <see cref="Key"/> are shown in it, in the order of the board's items.
/// </summary>
public class BitKanbanColumn
{
    /// <summary>
    /// The key the cards of the column have (see <see cref="BitKanban{TItem}.ColumnKey"/>), such as a status.
    /// </summary>
    public string Key { get; set; } = "";

    /// <summary>
    /// What the column is called: shown in its header and naming its list for screen readers. Defaults to its key.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// The most cards the column should hold: one over it is marked, its count shows the limit, and a card dropped into
    /// it says so; with <see cref="BitKanban{TItem}.StrictWipLimits"/> a column at its limit takes no more. None by default.
    /// </summary>
    public int? WipLimit { get; set; }
}
