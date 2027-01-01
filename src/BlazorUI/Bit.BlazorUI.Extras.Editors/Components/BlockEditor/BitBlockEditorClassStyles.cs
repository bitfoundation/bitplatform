namespace Bit.BlazorUI;

/// <summary>
/// Custom CSS classes/styles for different parts of the <see cref="BitBlockEditor"/>.
/// </summary>
public class BitBlockEditorClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitBlockEditor.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the label of the BitBlockEditor.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the element holding the blocks of the BitBlockEditor.
    /// </summary>
    public string? Document { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the error message (the ErrorMessage parameter) of the BitBlockEditor.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each block of the BitBlockEditor: the shell holding its marker, its text or view,
    /// and its children.
    /// </summary>
    public string? Block { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the editable text of each text and code block of the BitBlockEditor.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the marker before a list item of the BitBlockEditor: its bullet, its number or its
    /// task checkbox.
    /// </summary>
    public string? Marker { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the element holding the children of a nesting block of the BitBlockEditor.
    /// </summary>
    public string? Children { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the toolbar the BitBlockEditor shows over selected text.
    /// </summary>
    public string? Toolbar { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each button of the toolbar of the BitBlockEditor.
    /// </summary>
    public string? ToolbarButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the panel of the BitBlockEditor that asks for a link's address.
    /// </summary>
    public string? LinkPanel { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each selected block of the BitBlockEditor, added to its <see cref="Block"/> ones.
    /// </summary>
    public string? SelectedBlock { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the block of the BitBlockEditor the pointer drags, added to its <see cref="Block"/>
    /// ones while it is dragged.
    /// </summary>
    public string? DraggedBlock { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the button beside each block of the BitBlockEditor that selects it and opens the
    /// block menu.
    /// </summary>
    public string? Handle { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the block menu of the BitBlockEditor.
    /// </summary>
    public string? Menu { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each item of the block menu of the BitBlockEditor.
    /// </summary>
    public string? MenuItem { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the slash menu of the BitBlockEditor: the filter box and the list of block types a
    /// slash typed in a text opens.
    /// </summary>
    public string? SlashMenu { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the panel of the BitBlockEditor that edits an image: its address, its upload, its
    /// alternative text, its caption and its width.
    /// </summary>
    public string? ImagePanel { get; set; }
}
