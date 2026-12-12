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

    /// <summary>
    /// The name of the text of a block nested in another: its type ({0}), how deep it is ({1}, 2 for a child of a block
    /// at the top), its position in the document ({2}) and how many blocks the document has ({3}).
    /// </summary>
    public string NestedBlockPosition { get; set; } = "{0}, level {1}, block {2} of {3}";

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
    /// The name of a block with no text while blocks are selected (an empty paragraph, list item, quote or code block),
    /// unless it shows a placeholder, which names it then.
    /// </summary>
    public string EmptyBlock { get; set; } = "Empty";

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

    /// <summary>The tooltip of the button beside each block, which the pointer drags the block by and clicks for its menu.</summary>
    public string HandleTip { get; set; } = "Drag to move, click for actions";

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

    /// <summary>What is announced when the pointer picks a block up by its handle, with the block ({0}).</summary>
    public string PickedUp { get; set; } = "Picked up {0}";

    /// <summary>
    /// What is announced when a block dragged by the pointer goes back where it was (Escape, or a release outside the
    /// document), with the block ({0}).
    /// </summary>
    public string PutBack { get; set; } = "{0} put back";

    /// <summary>The name of the slash menu's filter box and of its list of block types.</summary>
    public string SlashMenu { get; set; } = "Block types";

    /// <summary>What the slash menu's filter box shows while it is empty.</summary>
    public string SlashPlaceholder { get; set; } = "Filter block types…";

    /// <summary>What the slash menu says when no block type matches its filter.</summary>
    public string SlashNoResults { get; set; } = "No matching block type";

    /// <summary>What is announced when the slash menu inserts a block, with its type ({0}).</summary>
    public string Inserted { get; set; } = "Inserted {0}";

    /// <summary>The button an image with no address shows, which opens the image panel.</summary>
    public string AddImage { get; set; } = "Add an image";

    /// <summary>The block menu's item that opens the image panel on a selected image.</summary>
    public string EditImage { get; set; } = "Edit image";

    /// <summary>The field of the image panel that takes the image's address.</summary>
    public string ImageAddress { get; set; } = "Image address";

    /// <summary>The field of the image panel that takes the image's alternative text, which screen readers read out.</summary>
    public string ImageAlt { get; set; } = "Alternative text";

    /// <summary>The field of the image panel that takes the caption shown under the image.</summary>
    public string ImageCaption { get; set; } = "Caption";

    /// <summary>The field of the image panel that takes the image's width, in pixels.</summary>
    public string ImageWidth { get; set; } = "Width in pixels";

    /// <summary>The image panel's button that picks an image file to upload.</summary>
    public string UploadImage { get; set; } = "Upload an image";

    /// <summary>The image panel's button that applies what it holds to the image.</summary>
    public string ApplyImage { get; set; } = "Apply";

    /// <summary>What the image panel says of an address the editor would not show.</summary>
    public string ImageInvalid { get; set; } = "Enter the web address of an image, or upload one.";

    /// <summary>What is said of an image file larger than the editor takes, with its name ({0}) and the limit ({1}).</summary>
    public string ImageTooLarge { get; set; } = "\"{0}\" is larger than {1}.";

    /// <summary>What is said of a file that is not an image the editor takes, with its name ({0}).</summary>
    public string ImageUnsupported { get; set; } = "\"{0}\" is not a PNG, JPEG, GIF, WebP or SVG image.";

    /// <summary>What is said when the app's upload of an image failed or gave no address, with its name ({0}).</summary>
    public string ImageUploadFailed { get; set; } = "Uploading \"{0}\" failed.";

    /// <summary>What is announced as an image starts uploading, with its name ({0}).</summary>
    public string ImageUploading { get; set; } = "Uploading \"{0}\"…";

    /// <summary>What is announced when an image is added to the document.</summary>
    public string ImageAdded { get; set; } = "Image added";

    /// <summary>What is announced when the image panel changes an image.</summary>
    public string ImageUpdated { get; set; } = "Image updated";
}
