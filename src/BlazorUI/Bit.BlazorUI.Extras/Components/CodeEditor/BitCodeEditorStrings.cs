namespace Bit.BlazorUI;

/// <summary>
/// The words of <see cref="BitCodeEditor"/> that screen readers read out, in English by default.
/// </summary>
public class BitCodeEditorStrings
{
    /// <summary>The name of the editor when it has no Label or AriaLabel.</summary>
    public string Editor { get; set; } = "Code editor";

    /// <summary>The description of the editor, with the name of its language ({0}).</summary>
    public string LanguageDescription { get; set; } = "{0} code";

    /// <summary>How to leave the editor while Tab indents, part of its description.</summary>
    public string TabHint { get; set; } = "Tab indents. Press Escape, then Tab, to move on.";
}
