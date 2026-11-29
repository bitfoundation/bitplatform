namespace Bit.BlazorUI;

/// <summary>
/// The words of the <see cref="BitBlockEditor"/> that a screen reader reads out or the page shows. They default to
/// English; set the ones to localize.
/// </summary>
public class BitBlockEditorStrings
{
    /// <summary>The name of the editor when it has no Label.</summary>
    public string Document { get; set; } = "Document";

    /// <summary>
    /// The name of each block's text: its type ({0}), its position in the document ({1}) and how many blocks the document
    /// has ({2}).
    /// </summary>
    public string BlockPosition { get; set; } = "{0}, block {1} of {2}";

    /// <summary>A paragraph.</summary>
    public string Paragraph { get; set; } = "Paragraph";

    /// <summary>A heading, with its level ({0}).</summary>
    public string Heading { get; set; } = "Heading {0}";

    /// <summary>An item of a bulleted list.</summary>
    public string BulletItem { get; set; } = "Bulleted list item";

    /// <summary>An item of a numbered list.</summary>
    public string NumberedItem { get; set; } = "Numbered list item";

    /// <summary>An item of a task list.</summary>
    public string TaskItem { get; set; } = "Task";

    /// <summary>The checkbox of a task, which ticks it.</summary>
    public string TaskDone { get; set; } = "Done";

    /// <summary>A quote.</summary>
    public string Quote { get; set; } = "Quote";

    /// <summary>A block of code.</summary>
    public string Code { get; set; } = "Code";

    /// <summary>A block of code with its language ({0}).</summary>
    public string CodeLanguage { get; set; } = "Code, {0}";

    /// <summary>An image.</summary>
    public string Image { get; set; } = "Image";

    /// <summary>A divider.</summary>
    public string Divider { get; set; } = "Divider";

    /// <summary>
    /// A block whose type the editor does not know, with its type's name ({0}). It is kept and shown read-only, so saving
    /// the document never drops it.
    /// </summary>
    public string UnknownBlock { get; set; } = "Unsupported block: {0}";

    /// <summary>What is announced when a block turns into another type, with the type it is now ({0}).</summary>
    public string TurnedInto { get; set; } = "Turned into {0}";

    /// <summary>The name of the toolbar shown over selected text.</summary>
    public string TextFormatting { get; set; } = "Text formatting";

    /// <summary>The toolbar button that makes text bold.</summary>
    public string Bold { get; set; } = "Bold";

    /// <summary>The toolbar button that makes text italic.</summary>
    public string Italic { get; set; } = "Italic";

    /// <summary>The toolbar button that underlines text.</summary>
    public string Underline { get; set; } = "Underline";

    /// <summary>The toolbar button that strikes text through.</summary>
    public string StrikeThrough { get; set; } = "Strikethrough";

    /// <summary>The toolbar button that makes text inline code.</summary>
    public string InlineCode { get; set; } = "Inline code";

    /// <summary>The toolbar button that highlights text.</summary>
    public string Highlight { get; set; } = "Highlight";

    /// <summary>The toolbar button that lowers text.</summary>
    public string Subscript { get; set; } = "Subscript";

    /// <summary>The toolbar button that raises text.</summary>
    public string Superscript { get; set; } = "Superscript";

    /// <summary>The toolbar button that links text, and the name of the panel it opens.</summary>
    public string Link { get; set; } = "Link";

    /// <summary>The toolbar button that takes every mark off text.</summary>
    public string ClearFormatting { get; set; } = "Clear formatting";

    /// <summary>The field of the link panel that takes the address.</summary>
    public string LinkAddress { get; set; } = "Link address";

    /// <summary>What the link panel says of an address the editor would not keep.</summary>
    public string LinkInvalid { get; set; } = "Enter a web, email or phone address.";

    /// <summary>The link panel's button that links the text.</summary>
    public string ApplyLink { get; set; } = "Apply";

    /// <summary>The link panel's button that takes the link off.</summary>
    public string RemoveLink { get; set; } = "Remove link";

    /// <summary>The link panel's button that closes it without a change.</summary>
    public string Cancel { get; set; } = "Cancel";

    /// <summary>
    /// The button beside each block that selects it and opens the block menu, with the name of the block's text ({0}, as
    /// <see cref="BlockPosition"/> writes it).
    /// </summary>
    public string BlockHandle { get; set; } = "Actions for {0}";

    /// <summary>The name of the block menu.</summary>
    public string BlockMenu { get; set; } = "Block actions";

    /// <summary>The group of the block menu that turns the selected blocks into another type.</summary>
    public string TurnIntoGroup { get; set; } = "Turn into";

    /// <summary>The block menu's item that turns blocks into items of a bulleted list.</summary>
    public string BulletList { get; set; } = "Bulleted list";

    /// <summary>The block menu's item that turns blocks into items of a numbered list.</summary>
    public string NumberedList { get; set; } = "Numbered list";

    /// <summary>The block menu's item that turns blocks into tasks.</summary>
    public string TaskList { get; set; } = "Task list";

    /// <summary>The block menu's item that copies the selected blocks to right after them.</summary>
    public string Duplicate { get; set; } = "Duplicate";

    /// <summary>The block menu's item that moves the selected blocks up.</summary>
    public string MoveUp { get; set; } = "Move up";

    /// <summary>The block menu's item that moves the selected blocks down.</summary>
    public string MoveDown { get; set; } = "Move down";

    /// <summary>The block menu's item that deletes the selected blocks.</summary>
    public string Delete { get; set; } = "Delete";

    /// <summary>
    /// How several blocks are named in what is announced, with their number ({0}); one block is named by its type.
    /// </summary>
    public string BlockCount { get; set; } = "{0} blocks";

    /// <summary>What is announced when blocks are selected, with the blocks ({0}).</summary>
    public string Selected { get; set; } = "{0} selected";

    /// <summary>What is announced when the selection of blocks is cleared.</summary>
    public string SelectionCleared { get; set; } = "Selection cleared";

    /// <summary>
    /// What is announced when blocks move, with the blocks ({0}), where the first of them is now ({1}) and how many blocks
    /// the document has ({2}).
    /// </summary>
    public string Moved { get; set; } = "Moved {0} to position {1} of {2}";

    /// <summary>What is announced when blocks are nested under the block before them, with the blocks ({0}).</summary>
    public string Indented { get; set; } = "Indented {0}";

    /// <summary>What is announced when blocks come out of their parent, with the blocks ({0}).</summary>
    public string Outdented { get; set; } = "Outdented {0}";

    /// <summary>What is announced when blocks are copied, with the blocks ({0}).</summary>
    public string Duplicated { get; set; } = "Duplicated {0}";

    /// <summary>What is announced when blocks are deleted, with the blocks ({0}).</summary>
    public string Deleted { get; set; } = "Deleted {0}";
}
