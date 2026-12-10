namespace Bit.BlazorUI;

/// <summary>
/// Where the <see cref="BitCodeEditor"/> asks its CompletionProvider for suggestions: the code, the caret and the word
/// before it, and what made it ask.
/// </summary>
public class BitCodeEditorCompletionContext
{
    /// <summary>
    /// The code, as the editor holds it (its line breaks as \n).
    /// </summary>
    public string Text { get; init; } = "";

    /// <summary>
    /// Where the caret is in <see cref="Text"/>, in characters.
    /// </summary>
    public int Position { get; init; }

    /// <summary>
    /// The line of the caret, from 1.
    /// </summary>
    public int Line { get; init; } = 1;

    /// <summary>
    /// The column of the caret, from 1.
    /// </summary>
    public int Column { get; init; } = 1;

    /// <summary>
    /// The part of the word before the caret (letters, digits and underscores), which accepting a suggestion replaces;
    /// empty after a trigger character or a space.
    /// </summary>
    public string Word { get; init; } = "";

    /// <summary>
    /// What made the editor ask.
    /// </summary>
    public BitCodeEditorCompletionTrigger Trigger { get; init; }

    /// <summary>
    /// The character typed, when <see cref="Trigger"/> is <see cref="BitCodeEditorCompletionTrigger.Character"/>.
    /// </summary>
    public string? TriggerCharacter { get; init; }
}
