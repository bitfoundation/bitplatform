namespace Bit.BlazorUI;

/// <summary>
/// Where a search of the <see cref="BitCodeEditor"/> stands: how many matches the code holds and which one is selected.
/// </summary>
/// <param name="Count">How many matches the code holds.</param>
/// <param name="Index">The 1-based position of the selected match among them, or 0 when none is selected.</param>
/// <param name="Start">Where the selected match starts in the value, in characters (a line break counting as one), or -1.</param>
/// <param name="Length">How long the selected match is, in characters.</param>
/// <param name="InvalidPattern">Whether the text was read as a regular expression that is not valid, which finds nothing.</param>
public readonly record struct BitCodeEditorSearchResult(int Count, int Index, int Start, int Length, bool InvalidPattern)
{
    /// <summary>
    /// A search that found nothing.
    /// </summary>
    public static BitCodeEditorSearchResult None { get; } = new(0, 0, -1, 0, false);

    /// <summary>
    /// Whether the code holds at least one match.
    /// </summary>
    public bool HasMatches => Count > 0;
}
