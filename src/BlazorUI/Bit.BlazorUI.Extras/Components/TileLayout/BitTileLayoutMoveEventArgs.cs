namespace Bit.BlazorUI;

/// <summary>
/// A tile of a <see cref="BitTileLayout{TItem}"/> was moved to another place in the order of the tiles.
/// </summary>
public class BitTileLayoutMoveEventArgs<TItem>
{
    /// <summary>The tile that was moved.</summary>
    public TItem Item { get; init; } = default!;

    /// <summary>Where the tile was in the order, from 0.</summary>
    public int OldIndex { get; init; }

    /// <summary>Where the tile is now in the order, from 0.</summary>
    public int NewIndex { get; init; }

    /// <summary>What moved it: the mouse, a finger, a pen or the keyboard.</summary>
    public BitSortableInput Input { get; init; }
}