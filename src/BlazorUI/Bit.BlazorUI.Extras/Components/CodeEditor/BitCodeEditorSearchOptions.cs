namespace Bit.BlazorUI;

/// <summary>
/// How <see cref="BitCodeEditor.FindAsync"/>, <see cref="BitCodeEditor.ReplaceAsync"/> and
/// <see cref="BitCodeEditor.ReplaceAllAsync"/> read the text they are given.
/// </summary>
public class BitCodeEditorSearchOptions
{
    /// <summary>
    /// Whether upper and lower case letters are told apart.
    /// </summary>
    public bool MatchCase { get; set; }

    /// <summary>
    /// Whether the text is read as a JavaScript regular expression. A replacement can then name what the expression
    /// captured: $1, $&lt;name&gt;, $&amp;. An expression that is not valid finds nothing.
    /// </summary>
    public bool Regex { get; set; }

    /// <summary>
    /// Whether only whole words match: neither end of a match may be next to a letter, a digit or an underscore.
    /// </summary>
    public bool WholeWord { get; set; }
}
