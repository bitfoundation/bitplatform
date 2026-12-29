namespace Bit.BlazorUI;

/// <summary>
/// Where the selected ones of the chosen items of a <see cref="BitTransferList{TItem, TValue}"/> go within their list. It is
/// no nested type of the component, which a Native AOT app would warn about.
/// </summary>
internal enum BitTransferListOrder
{
    Top,
    Up,
    Down,
    Bottom,
}
