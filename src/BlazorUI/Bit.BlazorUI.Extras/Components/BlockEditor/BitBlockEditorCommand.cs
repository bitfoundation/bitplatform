namespace Bit.BlazorUI;

/// <summary>
/// The commands <see cref="BitBlockEditor.ExecuteCommandAsync(BitBlockEditorCommand, string?)"/> runs on the block that
/// holds the caret (or the last one that held it).
/// </summary>
public enum BitBlockEditorCommand
{
    /// <summary>
    /// Turns the block into another type. The value names it, with an argument after a colon: <c>paragraph</c>,
    /// <c>heading:1</c> to <c>heading:6</c>, <c>listItem</c> (a bullet), <c>listItem:ordered</c>, <c>listItem:task</c>,
    /// <c>quote</c>, <c>code</c> or <c>code:csharp</c>, <c>divider</c>, or the name of an app's own type.
    /// </summary>
    TurnInto,

    /// <summary>
    /// Inserts a new, empty block after the block. The value names its type, as <see cref="TurnInto"/>'s does; a
    /// paragraph when it is null. The caret goes into a block of text or code; a block with no text of its own (a
    /// divider) is followed by a paragraph the editor adds, which takes the caret.
    /// </summary>
    InsertBlock,

    /// <summary>Takes back the last change.</summary>
    Undo,

    /// <summary>Puts back the last change taken back.</summary>
    Redo
}
