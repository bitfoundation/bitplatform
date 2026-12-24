namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitDiffViewer"/> lets the user do with each change, from the buttons on its first row: revert it, take
/// it, both or neither.
/// </summary>
[Flags]
public enum BitDiffActions
{
    /// <summary>
    /// No buttons: the viewer only shows the changes (the default).
    /// </summary>
    None = 0,

    /// <summary>
    /// A button that reverts the change: the modified text takes the original's lines back, through ModifiedChanged.
    /// </summary>
    Revert = 1,

    /// <summary>
    /// A button that takes the change: the original text takes the modified's lines, through OriginalChanged.
    /// </summary>
    Take = 2,

    /// <summary>
    /// Both buttons.
    /// </summary>
    All = Revert | Take
}