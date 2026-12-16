using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// What <see cref="BitDiff"/> found between two texts: their lines and the changes that turn the original into the
/// modified one.
/// </summary>
public sealed class BitDiffResult
{
    internal BitDiffResult(IReadOnlyList<string> originalLines, bool originalEndsWithNewline,
                           IReadOnlyList<string> modifiedLines, bool modifiedEndsWithNewline,
                           IReadOnlyList<BitDiffChange> changes, bool approximate)
    {
        OriginalLines = originalLines;
        OriginalEndsWithNewline = originalEndsWithNewline;
        ModifiedLines = modifiedLines;
        ModifiedEndsWithNewline = modifiedEndsWithNewline;
        Changes = changes;
        Approximate = approximate;

        foreach (var change in changes)
        {
            AddedLines += change.ModifiedCount;
            RemovedLines += change.OriginalCount;
        }
    }



    /// <summary>
    /// How many lines the changes put into the modified text, counting each line of a replacement.
    /// </summary>
    public int AddedLines { get; }

    /// <summary>
    /// Whether the comparison reached <see cref="BitDiffOptions.MaxCost"/> and reported what it had left to compare as one
    /// changed block. The changes are still correct, applied to the original they give the modified text, but they are not
    /// the smallest set.
    /// </summary>
    public bool Approximate { get; }

    /// <summary>
    /// The changes, in the order of the lines they touch. Empty when the texts are the same under the options.
    /// </summary>
    public IReadOnlyList<BitDiffChange> Changes { get; }

    /// <summary>
    /// Whether the texts are the same under the options of the comparison: a difference the options ignore (white space,
    /// letter case, line endings) leaves two texts identical.
    /// </summary>
    public bool Identical => Changes.Count == 0;

    /// <summary>
    /// Whether the modified text ends with a line break. When only one of the texts does and white space is compared, their
    /// last lines differ.
    /// </summary>
    public bool ModifiedEndsWithNewline { get; }

    /// <summary>
    /// The lines of the modified text, without their line breaks.
    /// </summary>
    public IReadOnlyList<string> ModifiedLines { get; }

    /// <summary>
    /// Whether the original text ends with a line break.
    /// </summary>
    public bool OriginalEndsWithNewline { get; }

    /// <summary>
    /// The lines of the original text, without their line breaks. A line ends at <c>\r\n</c>, <c>\n</c> or <c>\r</c>, and a
    /// text that ends with a line break has no empty line after it.
    /// </summary>
    public IReadOnlyList<string> OriginalLines { get; }

    /// <summary>
    /// How many lines the changes take out of the original text, counting each line of a replacement.
    /// </summary>
    public int RemovedLines { get; }



    /// <summary>
    /// The changes written as a unified diff, the form <c>git diff</c> prints and <c>git apply</c> and <c>patch</c> read:
    /// a header naming the two texts, then a hunk per group of changes with the unchanged lines around them. Lines end
    /// with <c>\n</c>. Empty when the texts are identical.
    /// </summary>
    /// <param name="contextLines">How many unchanged lines to show around each change; changes closer than twice that
    /// share a hunk.</param>
    /// <param name="originalName">The name the header gives the original text, such as <c>a/Program.cs</c>.</param>
    /// <param name="modifiedName">The name the header gives the modified text, such as <c>b/Program.cs</c>.</param>
    public string ToUnifiedDiff(int contextLines = 3, string originalName = "original", string modifiedName = "modified")
    {
        if (Changes.Count == 0) return "";

        contextLines = Math.Max(0, contextLines);

        var sb = new StringBuilder();
        sb.Append("--- ").Append(originalName).Append('\n');
        sb.Append("+++ ").Append(modifiedName).Append('\n');

        var first = 0;
        while (first < Changes.Count)
        {
            var last = first;
            while (last + 1 < Changes.Count &&
                   Changes[last + 1].OriginalStart - (Changes[last].OriginalStart + Changes[last].OriginalCount) <= 2 * contextLines)
            {
                last++;
            }

            var head = Changes[first];
            var tail = Changes[last];

            var originalFrom = Math.Max(0, head.OriginalStart - contextLines);
            var originalTo = Math.Min(OriginalLines.Count, tail.OriginalStart + tail.OriginalCount + contextLines);
            var modifiedFrom = head.ModifiedStart - (head.OriginalStart - originalFrom);
            var modifiedTo = tail.ModifiedStart + tail.ModifiedCount + (originalTo - (tail.OriginalStart + tail.OriginalCount));

            sb.Append("@@ -").Append(BitDiff.HunkRange(originalFrom, originalTo - originalFrom))
              .Append(" +").Append(BitDiff.HunkRange(modifiedFrom, modifiedTo - modifiedFrom))
              .Append(" @@\n");

            var line = originalFrom;
            for (var c = first; c <= last; c++)
            {
                var change = Changes[c];

                for (; line < change.OriginalStart; line++) AppendLine(sb, ' ', OriginalLines, line, OriginalEndsWithNewline);

                for (var i = 0; i < change.OriginalCount; i++) AppendLine(sb, '-', OriginalLines, change.OriginalStart + i, OriginalEndsWithNewline);

                for (var i = 0; i < change.ModifiedCount; i++) AppendLine(sb, '+', ModifiedLines, change.ModifiedStart + i, ModifiedEndsWithNewline);

                line = change.OriginalStart + change.OriginalCount;
            }

            for (; line < originalTo; line++) AppendLine(sb, ' ', OriginalLines, line, OriginalEndsWithNewline);

            first = last + 1;
        }

        return sb.ToString();
    }

    private static void AppendLine(StringBuilder sb, char marker, IReadOnlyList<string> lines, int index, bool endsWithNewline)
    {
        sb.Append(marker).Append(lines[index]).Append('\n');

        if (index == lines.Count - 1 && endsWithNewline is false)
        {
            sb.Append("\\ No newline at end of file\n");
        }
    }
}
