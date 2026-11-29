namespace Bit.BlazorUI;

/// <summary>
/// The commands <see cref="BitBlockEditor.ExecuteCommandAsync(BitBlockEditorCommand, string?)"/> runs on the block that
/// holds the caret (or the last one that held it).
/// </summary>
/// <remarks>
/// The inline commands act on the text selected in that block, or the last selection it held. On a caret, a mark is set
/// for the text typed there next. A block of code has no formatting, so they do nothing there. The block commands act on
/// the selected blocks while blocks are selected (<see cref="TurnInto"/> on each of them, the others on the selection as a
/// whole, which has to be a run of siblings to move or nest).
/// </remarks>
public enum BitBlockEditorCommand
{
    /// <summary>Makes the selected text bold, or takes the bold off where all of it is bold.</summary>
    Bold,

    /// <summary>Makes the selected text italic, or takes the italic off where all of it is italic.</summary>
    Italic,

    /// <summary>Underlines the selected text, or takes the underline off. It is written as <c>ins</c>, Markdown's <c>++x++</c>.</summary>
    Underline,

    /// <summary>Strikes the selected text through, or takes the line off.</summary>
    StrikeThrough,

    /// <summary>Makes the selected text inline code, or takes it out of code. Inline code holds no other mark.</summary>
    InlineCode,

    /// <summary>Lowers the selected text, or takes it back; it is never raised and lowered at once.</summary>
    Subscript,

    /// <summary>Raises the selected text, or takes it back; it is never raised and lowered at once.</summary>
    Superscript,

    /// <summary>Highlights the selected text (<c>mark</c>, Markdown's <c>==x==</c>), or takes the highlight off.</summary>
    Highlight,

    /// <summary>
    /// Links the selected text to the address the value holds; on a caret in a link, changes its address, and on a
    /// caret anywhere else, puts the address in as the text it links. An address typed without its scheme
    /// (<c>example.com</c>) is taken as https, and one the editor would not keep (<c>javascript:</c>) changes nothing.
    /// With no value, the link panel opens to ask for the address.
    /// </summary>
    CreateLink,

    /// <summary>Takes off every link the selection touches, or the one the caret is in, keeping their text.</summary>
    Unlink,

    /// <summary>Takes every mark off the selected text, keeping its links.</summary>
    RemoveFormat,

    /// <summary>
    /// Turns the block into another type. The value names it, with an argument after a colon: <c>paragraph</c>,
    /// <c>heading:1</c> to <c>heading:6</c>, <c>listItem</c> (a bullet), <c>listItem:ordered</c>, <c>listItem:task</c>,
    /// <c>quote</c>, <c>code</c> or <c>code:csharp</c>, <c>divider</c>, or the name of an app's own type.
    /// </summary>
    TurnInto,

    /// <summary>
    /// Moves the block, with the blocks nested in it, up past the block before it: into it, after its children, when
    /// that one nests and holds blocks, and out of its parent at the start of a nested list.
    /// </summary>
    MoveUp,

    /// <summary>
    /// Moves the block, with the blocks nested in it, down past the block after it: into it, before its children, when
    /// that one nests and holds blocks, and out of its parent at the end of a nested list.
    /// </summary>
    MoveDown,

    /// <summary>Nests the block under the block before it, when that one nests (a list item).</summary>
    Indent,

    /// <summary>Brings a nested block out of its parent one level; the blocks after it stay under it when it nests.</summary>
    Outdent,

    /// <summary>Copies the block, with the blocks nested in it, to right after it.</summary>
    Duplicate,

    /// <summary>Deletes the block, with the blocks nested in it.</summary>
    Delete,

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
