namespace Bit.BlazorUI;

/// <summary>
/// A card of a <see cref="BitKanban{TItem}"/> was moved, within its column or into another one.
/// </summary>
public class BitKanbanMoveEventArgs<TItem>
{
    /// <summary>The card that was moved (the one dragged, when a selection was).</summary>
    public TItem Item { get; init; } = default!;

    /// <summary>
    /// Every card the move took, in their new order: a selection dragged together (see
    /// <see cref="BitKanban{TItem}.MultiDrag"/>), or just <see cref="Item"/>.
    /// </summary>
    public IReadOnlyList<TItem> Items { get; init; } = [];

    /// <summary>The key of the column the card was in.</summary>
    public string FromColumn { get; init; } = "";

    /// <summary>The key of the column the card is in now.</summary>
    public string ToColumn { get; init; } = "";

    /// <summary>
    /// The key of the swimlane the card was in; null on a board without swimlanes (see
    /// <see cref="BitKanban{TItem}.Swimlanes"/>).
    /// </summary>
    public string? FromSwimlane { get; init; }

    /// <summary>The key of the swimlane the card is in now; null on a board without swimlanes.</summary>
    public string? ToSwimlane { get; init; }

    /// <summary>Where the card was among the cards of its column (in its swimlane, with swimlanes), from 0.</summary>
    public int OldIndex { get; init; }

    /// <summary>Where the card is now among the cards of its new column (in its new swimlane, with swimlanes), from 0.</summary>
    public int NewIndex { get; init; }

    /// <summary>What moved it: the mouse, a finger, a pen or the keyboard.</summary>
    public BitSortableInput Input { get; init; }
}
