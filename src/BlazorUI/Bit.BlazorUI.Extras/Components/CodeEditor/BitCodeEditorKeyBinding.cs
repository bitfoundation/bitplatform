namespace Bit.BlazorUI;

/// <summary>
/// The keys of a command of <see cref="BitCodeEditor"/>, in place of its own (see <see cref="BitCodeEditor.KeyBindings"/>).
/// </summary>
public class BitCodeEditorKeyBinding
{
    /// <summary>
    /// The command the keys run.
    /// </summary>
    public BitCodeEditorCommand Command { get; set; }

    /// <summary>
    /// The keys, as modifiers and a key joined by plus signs: "Ctrl+Shift+K", "Alt+ArrowUp", "F9", "Ctrl+Space". The
    /// modifiers are Ctrl (Ctrl, or Cmd on Apple platforms), Meta (Cmd alone), Alt and Shift; the key is a character or a
    /// key's name. Null or empty takes the command's keys away, so no key runs it.
    /// </summary>
    public string? Keys { get; set; }
}
