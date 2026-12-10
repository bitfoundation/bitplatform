namespace Bit.BlazorUI;

/// <summary>
/// What made a <see cref="BitCodeEditor"/> ask for completions.
/// </summary>
public enum BitCodeEditorCompletionTrigger
{
    /// <summary>
    /// A letter, a digit or an underscore was typed, and the editor waited the CompletionDelay.
    /// </summary>
    Typing,

    /// <summary>
    /// One of the CompletionTriggers characters was typed, such as a dot.
    /// </summary>
    Character,

    /// <summary>
    /// Ctrl+Space asked for them.
    /// </summary>
    Invoked
}
