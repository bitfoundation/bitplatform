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
}
