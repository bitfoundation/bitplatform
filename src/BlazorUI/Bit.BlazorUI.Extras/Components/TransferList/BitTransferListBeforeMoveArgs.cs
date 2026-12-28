namespace Bit.BlazorUI;

/// <summary>
/// The arguments of the <see cref="BitTransferList{TItem, TValue}.OnBeforeMove"/> callback, which is asked before items
/// move from one list to the other.
/// </summary>
public class BitTransferListBeforeMoveArgs<TItem> : BitTransferListMoveArgs<TItem> where TItem : class
{
    /// <summary>
    /// Set to <c>true</c> to leave the items where they are: nothing changes, and
    /// <see cref="BitTransferList{TItem, TValue}.OnMove"/> is not raised.
    /// </summary>
    public bool Cancel { get; set; }
}
