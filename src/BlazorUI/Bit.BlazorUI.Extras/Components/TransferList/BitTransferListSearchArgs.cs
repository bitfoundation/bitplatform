namespace Bit.BlazorUI;

/// <summary>
/// The arguments of the <see cref="BitTransferList{TItem, TValue}.OnSearch"/> callback: what is searched for, and in which
/// list.
/// </summary>
public class BitTransferListSearchArgs
{
    /// <summary>
    /// The list that is searched.
    /// </summary>
    public BitTransferListSide Side { get; init; }

    /// <summary>
    /// The text that is searched for, without the spaces around it. It is empty once the search is cleared.
    /// </summary>
    public string Text { get; init; } = "";
}
