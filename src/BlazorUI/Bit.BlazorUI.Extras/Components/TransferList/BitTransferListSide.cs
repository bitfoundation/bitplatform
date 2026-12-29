namespace Bit.BlazorUI;

/// <summary>
/// One of the two lists of a <see cref="BitTransferList{TItem, TValue}"/>.
/// </summary>
public enum BitTransferListSide
{
    /// <summary>
    /// The list of the items that can still be chosen.
    /// </summary>
    Source,

    /// <summary>
    /// The list of the chosen items, which are the value of the transfer list.
    /// </summary>
    Target,
}
