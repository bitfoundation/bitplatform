namespace Bit.BlazorUI;

/// <summary>
/// A run of characters within one line of a text compared by <see cref="BitDiff"/>: the words that differ inside a
/// <see cref="BitDiffChangeKind.Modified"/> change.
/// </summary>
/// <param name="Line">The line, as an index of <see cref="BitDiffResult.OriginalLines"/> or <see cref="BitDiffResult.ModifiedLines"/>, from 0.</param>
/// <param name="Start">The first character of the run within the line, from 0.</param>
/// <param name="Length">How many characters the run has.</param>
public readonly record struct BitDiffRange(int Line, int Start, int Length);
