namespace Bit.BlazorUI;

/// <summary>
/// A range of lines of a <see cref="BitCodeEditor"/> that can be folded, beside the ones the editor finds in the code:
/// folded, its first line stays shown and the lines after it, up to its last, are hidden.
/// </summary>
public class BitCodeEditorFoldRange
{
    /// <summary>
    /// The line the range starts on, from 1, which stays shown while it is folded.
    /// </summary>
    public int StartLine { get; set; } = 1;

    /// <summary>
    /// The last line the range hides, from 1; it must be after <see cref="StartLine"/>.
    /// </summary>
    public int EndLine { get; set; } = 1;
}
