namespace Bit.BlazorUI;

/// <summary>
/// Custom CSS classes/styles for different parts of the <see cref="BitCodeEditor"/>.
/// </summary>
public class BitCodeEditorClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitCodeEditor.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the label of the BitCodeEditor.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the box holding the gutter and the code.
    /// </summary>
    public string? Body { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the gutter beside the code, which holds the line numbers.
    /// </summary>
    public string? Gutter { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the text area the code is typed into. Its text is drawn by the highlighted layer
    /// under it, so a change of its font, size, line height or padding goes in the editor's CSS variables instead.
    /// </summary>
    public string? Input { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the error message (the ErrorMessage parameter) of the BitCodeEditor.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the search panel, drawn over the top corner of the code while it is open.
    /// </summary>
    public string? SearchPanel { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the tooltip that shows the message of a diagnostic, under the pointer or after F8.
    /// </summary>
    public string? Tooltip { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the list of completions, shown at the caret while it is open.
    /// </summary>
    public string? Completions { get; set; }
}
