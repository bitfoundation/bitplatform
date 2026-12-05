namespace Bit.BlazorUI;

/// <summary>
/// A problem an app found in the code of a <see cref="BitCodeEditor"/> - an error, a warning, a note or a hint - which the
/// editor underlines, marks in the gutter, and reads out to screen readers at the caret and with F8.
/// </summary>
/// <remarks>
/// Lines and columns count from 1, a column being a character of the line (a tab counting as one). The positions are
/// those of the value the app read: the editor moves a diagnostic with the edits made after it, and drops one whose
/// range is deleted, until the app hands it a new list.
/// </remarks>
public class BitCodeEditorDiagnostic
{
    /// <summary>
    /// The line the problem starts on, from 1.
    /// </summary>
    public int Line { get; set; } = 1;

    /// <summary>
    /// The column the problem starts at, from 1.
    /// </summary>
    public int Column { get; set; } = 1;

    /// <summary>
    /// The line the problem ends on, from 1. Defaults to <see cref="Line"/>.
    /// </summary>
    public int? EndLine { get; set; }

    /// <summary>
    /// The column the problem ends before, from 1: a range from column 5 to column 8 marks columns 5, 6 and 7. Unset, the
    /// range runs to the end of its last line, or, when <see cref="EndLine"/> is unset too, over the word at its start.
    /// </summary>
    public int? EndColumn { get; set; }

    /// <summary>
    /// How serious the problem is, which colors its marks.
    /// </summary>
    public BitCodeEditorDiagnosticSeverity Severity { get; set; } = BitCodeEditorDiagnosticSeverity.Error;

    /// <summary>
    /// What the problem is, as people read it.
    /// </summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// The code that identifies the kind of problem, such as CS0103, shown after the message.
    /// </summary>
    public string? Code { get; set; }
}
