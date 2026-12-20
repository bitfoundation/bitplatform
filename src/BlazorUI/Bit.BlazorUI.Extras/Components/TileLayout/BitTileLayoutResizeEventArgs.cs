namespace Bit.BlazorUI;

/// <summary>
/// A tile of a <see cref="BitTileLayout{TItem}"/> was resized: it spans other columns and rows.
/// </summary>
public class BitTileLayoutResizeEventArgs<TItem>
{
    /// <summary>The tile that was resized.</summary>
    public TItem Item { get; init; } = default!;

    /// <summary>The columns it spanned.</summary>
    public int OldColumnSpan { get; init; }

    /// <summary>The rows it spanned.</summary>
    public int OldRowSpan { get; init; }

    /// <summary>The columns it spans now.</summary>
    public int NewColumnSpan { get; init; }

    /// <summary>The rows it spans now.</summary>
    public int NewRowSpan { get; init; }

    /// <summary>What resized it: the mouse, a finger, a pen or the keyboard.</summary>
    public BitSortableInput Input { get; init; }
}