namespace Bit.BlazorUI;

/// <summary>
/// What a person changed of a <see cref="BitKanban{TItem}"/> - its column order, its collapsed columns and swimlanes, and
/// its search text - as a snapshot to store where the app keeps such things, and restore with
/// <see cref="BitKanban{TItem}.ApplyStateAsync"/>. The cards are the app's own data and are not in it.
/// </summary>
public class BitKanbanState
{
    /// <summary>The keys of the columns, in their order.</summary>
    public List<string> ColumnOrder { get; set; } = [];

    /// <summary>The keys of the collapsed columns.</summary>
    public List<string> CollapsedColumns { get; set; } = [];

    /// <summary>The keys of the collapsed swimlanes.</summary>
    public List<string> CollapsedSwimlanes { get; set; } = [];

    /// <summary>The text searched for in the board's search box; null when nothing is.</summary>
    public string? SearchText { get; set; }
}
