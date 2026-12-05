namespace Bit.BlazorUI;

/// <summary>
/// How serious a <see cref="BitCodeEditorDiagnostic"/> is.
/// </summary>
public enum BitCodeEditorDiagnosticSeverity
{
    /// <summary>
    /// Code that does not work: a red wavy underline and a round marker in the gutter.
    /// </summary>
    Error,

    /// <summary>
    /// Code that works but probably not as meant: an amber wavy underline and a diamond marker in the gutter.
    /// </summary>
    Warning,

    /// <summary>
    /// Something worth knowing: a blue wavy underline and a ring in the gutter.
    /// </summary>
    Info,

    /// <summary>
    /// A suggestion: a faint dotted underline and no marker in the gutter.
    /// </summary>
    Hint
}
