namespace Bit.BlazorUI;

/// <summary>
/// How <see cref="BitDiff.Compare(string?, string?, BitDiffOptions?, System.Threading.CancellationToken)"/> compares two
/// texts.
/// </summary>
public class BitDiffOptions
{
    /// <summary>
    /// The default limit of <see cref="MaxCost"/>: about 30 ms of search on .NET on a desktop, and a few hundred on a
    /// WebAssembly client, which runs it several times slower.
    /// </summary>
    public const long DefaultMaxCost = 4_000_000;



    /// <summary>
    /// Whether the words that differ inside a changed line are found as well, as
    /// <see cref="BitDiffChange.OriginalWordRanges"/> and <see cref="BitDiffChange.ModifiedWordRanges"/>. Defaults to true.
    /// </summary>
    public bool CompareWords { get; set; } = true;

    /// <summary>
    /// Whether a letter in upper case equals the same letter in lower case.
    /// </summary>
    public bool IgnoreCase { get; set; }

    /// <summary>
    /// How much work the comparison of the lines may do before it settles for a simpler answer, counted in the steps of
    /// its search. A few edits in a long text cost little; two long texts with little in common cost the most. Past the
    /// limit, what is left to compare is reported as one changed block, which is correct but not the smallest set of
    /// changes, and <see cref="BitDiffResult.Approximate"/> is true. The words of the changes (<see cref="CompareWords"/>)
    /// may cost as much again, all of them together: past that, the changes left are reported with no words of their own.
    /// Zero or less sets no limit. Defaults to <see cref="DefaultMaxCost"/>.
    /// </summary>
    public long MaxCost { get; set; } = DefaultMaxCost;

    /// <summary>
    /// How white space counts when two lines are compared. Defaults to <see cref="BitDiffWhitespace.Compare"/>.
    /// </summary>
    public BitDiffWhitespace Whitespace { get; set; }
}
