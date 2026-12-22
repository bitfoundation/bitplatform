namespace Bit.BlazorUI;

/// <summary>
/// How a <see cref="BitDiffViewer"/> lays out the two texts it compares.
/// </summary>
public enum BitDiffView
{
    /// <summary>
    /// The original on the start side and the modified on the end side, a line of one opposite its line of the other, with
    /// an empty filler opposite a line the other side does not have, so the unchanged lines stay level.
    /// </summary>
    SideBySide,

    /// <summary>
    /// One column: the removed lines of a change above its added ones, with the line numbers of both texts beside them.
    /// </summary>
    Inline
}