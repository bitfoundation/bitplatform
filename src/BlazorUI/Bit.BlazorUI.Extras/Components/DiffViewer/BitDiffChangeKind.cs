namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitDiffChange"/> does to the original text.
/// </summary>
public enum BitDiffChangeKind
{
    /// <summary>
    /// Lines the modified text has and the original does not.
    /// </summary>
    Added,

    /// <summary>
    /// Lines the original text has and the modified does not.
    /// </summary>
    Removed,

    /// <summary>
    /// Lines of the original replaced by other lines in the modified text.
    /// </summary>
    Modified
}
