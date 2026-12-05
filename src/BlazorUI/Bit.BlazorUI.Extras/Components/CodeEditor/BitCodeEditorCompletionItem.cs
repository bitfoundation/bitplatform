namespace Bit.BlazorUI;

/// <summary>
/// A suggestion the <see cref="BitCodeEditor"/> offers in its completion list: what it shows, what accepting it inserts,
/// and what it is.
/// </summary>
public class BitCodeEditorCompletionItem
{
    /// <summary>
    /// What the list shows, and what what is typed is matched against.
    /// </summary>
    public string Label { get; set; } = "";

    /// <summary>
    /// What accepting the suggestion inserts in place of the word before the caret. Defaults to <see cref="Label"/>.
    /// </summary>
    public string? InsertText { get; set; }

    /// <summary>
    /// What the suggestion is, which picks its icon in the list.
    /// </summary>
    public BitCodeEditorCompletionKind Kind { get; set; } = BitCodeEditorCompletionKind.Text;

    /// <summary>
    /// A short note shown beside the label, such as a type or a signature.
    /// </summary>
    public string? Detail { get; set; }

    /// <summary>
    /// A longer description, shown under the list while the suggestion is the active one.
    /// </summary>
    public string? Documentation { get; set; }
}
