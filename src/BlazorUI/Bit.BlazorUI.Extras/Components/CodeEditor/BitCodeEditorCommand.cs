namespace Bit.BlazorUI;

/// <summary>
/// A command of <see cref="BitCodeEditor"/> that keys run, which <see cref="BitCodeEditorKeyBinding"/> binds to other keys
/// or to none. Cmd stands for Ctrl on Apple platforms.
/// </summary>
public enum BitCodeEditorCommand
{
    /// <summary>Undoes the last step of the history (Ctrl+Z).</summary>
    Undo,

    /// <summary>Redoes the step undone last (Ctrl+Y and Ctrl+Shift+Z).</summary>
    Redo,

    /// <summary>Opens the search panel (Ctrl+F).</summary>
    Find,

    /// <summary>Opens the search panel with its replace box (Ctrl+H, and Cmd+Option+F on a Mac).</summary>
    Replace,

    /// <summary>Selects the next match of the search, or opens the panel (F3).</summary>
    FindNext,

    /// <summary>Selects the previous match of the search, or opens the panel (Shift+F3).</summary>
    FindPrevious,

    /// <summary>Comments or uncomments the selected lines (Ctrl+/).</summary>
    ToggleComment,

    /// <summary>Puts the caret at the bracket matching the one beside it (Ctrl+Shift+\).</summary>
    GoToBracket,

    /// <summary>Folds the innermost range the caret's line is in (Ctrl+Shift+[).</summary>
    Fold,

    /// <summary>Unfolds the folds on the caret's line (Ctrl+Shift+]).</summary>
    Unfold,

    /// <summary>Indents the selected lines by one level (Ctrl+]).</summary>
    Indent,

    /// <summary>Outdents the selected lines by one level (Ctrl+[).</summary>
    Outdent,

    /// <summary>Moves the selected lines up a line (Alt+Up).</summary>
    MoveLinesUp,

    /// <summary>Moves the selected lines down a line (Alt+Down).</summary>
    MoveLinesDown,

    /// <summary>Puts a copy of the selected lines above them (Shift+Alt+Up).</summary>
    CopyLinesUp,

    /// <summary>Puts a copy of the selected lines below them (Shift+Alt+Down).</summary>
    CopyLinesDown,

    /// <summary>Opens the completions at the caret (Ctrl+Space).</summary>
    TriggerCompletions,

    /// <summary>Puts the caret at the next diagnostic (F8).</summary>
    NextDiagnostic,

    /// <summary>Puts the caret at the previous diagnostic (Shift+F8).</summary>
    PreviousDiagnostic,

    /// <summary>Selects the word at the caret, then the next occurrence of the selection too (Ctrl+D).</summary>
    AddNextOccurrence,

    /// <summary>Adds a caret on the line above the highest one (Ctrl+Alt+Up).</summary>
    AddCaretAbove,

    /// <summary>Adds a caret on the line below the lowest one (Ctrl+Alt+Down).</summary>
    AddCaretBelow,
}
