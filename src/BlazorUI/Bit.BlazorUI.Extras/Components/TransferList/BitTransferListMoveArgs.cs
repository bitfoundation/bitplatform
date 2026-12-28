namespace Bit.BlazorUI;

/// <summary>
/// The arguments of the <see cref="BitTransferList{TItem, TValue}.OnMove"/> callback: which items moved, and where to.
/// </summary>
public class BitTransferListMoveArgs<TItem> where TItem : class
{
    /// <summary>
    /// The items that move, in the order they had in the list they leave.
    /// </summary>
    public IReadOnlyList<TItem> Items { get; init; } = [];

    /// <summary>
    /// The list they move to: <see cref="BitTransferListSide.Target"/> when they are chosen, and
    /// <see cref="BitTransferListSide.Source"/> when they no longer are.
    /// </summary>
    public BitTransferListSide To { get; init; }
}
