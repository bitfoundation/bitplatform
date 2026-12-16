namespace Bit.BlazorUI;

/// <summary>
/// How <see cref="BitDiff"/> treats white space when it decides whether two lines are the same. It changes what counts
/// as a change, never the text a change shows.
/// </summary>
public enum BitDiffWhitespace
{
    /// <summary>
    /// Every character counts: a line that differs only in its spaces is a changed line.
    /// </summary>
    Compare,

    /// <summary>
    /// White space at the end of a line does not count, as git's <c>--ignore-space-at-eol</c>.
    /// </summary>
    IgnoreTrailing,

    /// <summary>
    /// Any run of white space equals any other run of it, and white space at the end of a line does not count, as git's
    /// <c>-b</c>: <c>a  b</c> equals <c>a b</c>, but not <c>ab</c>.
    /// </summary>
    IgnoreChanges,

    /// <summary>
    /// No white space counts, as git's <c>-w</c>: <c>a b</c> equals <c>ab</c>.
    /// </summary>
    IgnoreAll
}
