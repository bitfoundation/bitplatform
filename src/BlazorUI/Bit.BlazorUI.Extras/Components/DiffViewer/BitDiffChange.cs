namespace Bit.BlazorUI;

/// <summary>
/// One change found by <see cref="BitDiff"/>: a run of lines of the original text replaced by a run of lines of the
/// modified one, either of which may be empty.
/// </summary>
/// <remarks>
/// Lines are counted from 0, as indexes of <see cref="BitDiffResult.OriginalLines"/> and
/// <see cref="BitDiffResult.ModifiedLines"/>. A change that adds lines has an <see cref="OriginalCount"/> of 0, and its
/// <see cref="OriginalStart"/> is the original line the added ones go before; one that removes lines is the same the
/// other way round. The lines between two changes are the same in both texts, one for one.
/// </remarks>
public sealed class BitDiffChange
{
    internal BitDiffChange(int originalStart, int originalCount, int modifiedStart, int modifiedCount,
                           IReadOnlyList<BitDiffRange> originalWordRanges, IReadOnlyList<BitDiffRange> modifiedWordRanges)
    {
        OriginalStart = originalStart;
        OriginalCount = originalCount;
        ModifiedStart = modifiedStart;
        ModifiedCount = modifiedCount;
        OriginalWordRanges = originalWordRanges;
        ModifiedWordRanges = modifiedWordRanges;
    }



    /// <summary>
    /// What the change does: adds lines, removes them, or replaces them.
    /// </summary>
    public BitDiffChangeKind Kind => OriginalCount == 0 ? BitDiffChangeKind.Added
                                   : ModifiedCount == 0 ? BitDiffChangeKind.Removed
                                   : BitDiffChangeKind.Modified;

    /// <summary>
    /// How many lines of the original text the change takes away.
    /// </summary>
    public int OriginalCount { get; }

    /// <summary>
    /// The first line of the original text the change takes away, from 0; for a change that only adds lines, the
    /// original line they go before.
    /// </summary>
    public int OriginalStart { get; }

    /// <summary>
    /// The words of the original lines that differ from the modified ones, for a <see cref="BitDiffChangeKind.Modified"/>
    /// change whose two sides have most of their text in common. Empty otherwise, and when
    /// <see cref="BitDiffOptions.CompareWords"/> is off: the whole lines are then simply different.
    /// </summary>
    public IReadOnlyList<BitDiffRange> OriginalWordRanges { get; }

    /// <summary>
    /// How many lines of the modified text the change puts in.
    /// </summary>
    public int ModifiedCount { get; }

    /// <summary>
    /// The first line of the modified text the change puts in, from 0; for a change that only removes lines, the modified
    /// line that follows where they were.
    /// </summary>
    public int ModifiedStart { get; }

    /// <summary>
    /// The words of the modified lines that differ from the original ones; see <see cref="OriginalWordRanges"/>.
    /// </summary>
    public IReadOnlyList<BitDiffRange> ModifiedWordRanges { get; }



    /// <summary>
    /// The change as a unified diff's hunk header writes its two ranges, counting lines from 1: <c>-3,2 +3,4</c>.
    /// </summary>
    public override string ToString() => FormattableString.Invariant($"-{BitDiff.HunkRange(OriginalStart, OriginalCount)} +{BitDiff.HunkRange(ModifiedStart, ModifiedCount)}");
}
