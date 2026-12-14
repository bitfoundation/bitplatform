namespace Bit.BlazorUI;

/// <summary>
/// A column of a <see cref="BitKanban{TItem}"/> was moved to another place among the columns (see
/// <see cref="BitKanban{TItem}.ReorderColumns"/>).
/// </summary>
public class BitKanbanColumnMoveEventArgs
{
    /// <summary>The column that was moved.</summary>
    public BitKanbanColumn Column { get; init; } = default!;

    /// <summary>Where the column was among the columns, from 0.</summary>
    public int OldIndex { get; init; }

    /// <summary>Where the column is now among the columns, from 0.</summary>
    public int NewIndex { get; init; }

    /// <summary>What moved it: the mouse, a finger, a pen or the keyboard.</summary>
    public BitSortableInput Input { get; init; }
}
