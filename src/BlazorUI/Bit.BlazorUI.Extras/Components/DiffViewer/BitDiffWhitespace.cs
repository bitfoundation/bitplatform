namespace Bit.BlazorUI;

/// <summary>
/// How <see cref="BitDiff"/> treats white space when it decides whether two lines are the same. It changes what counts
/// as a change, never the text a change shows.
/// </summary>
/// <remarks>
/// The modes that ignore white space follow git's options of the same purpose without being the same: white space here is
/// every character .NET calls white space (<see cref="char.IsWhiteSpace(char)"/>), the no-break space and the other
/// Unicode spaces included, where git knows only the ASCII ones.
/// </remarks>
public enum BitDiffWhitespace
{
    /// <summary>
    /// Every character counts: a line that differs only in its spaces is a changed line.
    /// </summary>
    Compare,

    /// <summary>
    /// White space at the end of a line does not count, after git's <c>--ignore-space-at-eol</c>.
    /// </summary>
    IgnoreTrailing,

    /// <summary>
    /// Any run of white space equals any other run of it, and white space at the end of a line does not count, after git's
    /// <c>-b</c>: <c>a  b</c> equals <c>a b</c>, but not <c>ab</c>.
    /// </summary>
    IgnoreChanges,

    /// <summary>
    /// No white space counts, after git's <c>-w</c>: <c>a b</c> equals <c>ab</c>.
    /// </summary>
    IgnoreAll
}
