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
    /// a header naming the two texts, then a hunk per group of changes with the unchanged lines around them. Empty when
    /// the texts are identical.
    /// </summary>
    /// <remarks>
    /// It is a patch of the texts as they were compared, with their line breaks all <c>\n</c>: every line it writes ends
    /// with <c>\n</c>, whatever line break the texts used, and a change of line breaks alone is no change. Apply it to the
    /// original with its line breaks turned into <c>\n</c> (or with a tool told to ignore them, as
    /// <c>git apply --ignore-whitespace</c>). The lines a white-space option or <see cref="BitDiffOptions.IgnoreCase"/>
    /// called equal are written as the original has them.
    /// </remarks>
    /// <param name="contextLines">How many unchanged lines to show around each change; changes closer than twice that
    /// share a hunk.</param>
    /// <param name="originalName">The name the header gives the original text, such as <c>a/Program.cs</c>. A name with
    /// a quote, a backslash or a control character is written quoted, as git writes it.</param>
    /// <param name="modifiedName">The name the header gives the modified text, such as <c>b/Program.cs</c>.</param>
    public string ToUnifiedDiff(int contextLines = 3, string originalName = "original", string modifiedName = "modified")
    {
        if (Changes.Count == 0) return "";

        var changes = PatchChanges();

        // More context than there are lines shows them all, and keeps the sums below from overflowing.
        contextLines = Math.Clamp(contextLines, 0, Math.Max(OriginalLines.Count, ModifiedLines.Count));

        var sb = new StringBuilder();
        AppendHeader(sb, "--- ", originalName);
        AppendHeader(sb, "+++ ", modifiedName);

        var first = 0;
        while (first < changes.Count)
        {
            var last = first;
            while (last + 1 < changes.Count &&
                   changes[last + 1].OriginalStart - (changes[last].OriginalStart + changes[last].OriginalCount) <= 2L * contextLines)
            {
                last++;
            }

            var head = changes[first];
            var tail = changes[last];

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
                var change = changes[c];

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

    // The changes the patch writes: the result's, plus an unchanged line that ends with a line break in one text and not
    // in the other - the last line of a text with none at its end, which the white-space options call equal to the same
    // line with one - written as a change of its own, joined to the changes it touches, so that the patch gives the
    // modified text's line break.
    private List<(int OriginalStart, int OriginalCount, int ModifiedStart, int ModifiedCount)> PatchChanges()
    {
        var changes = new List<(int OriginalStart, int OriginalCount, int ModifiedStart, int ModifiedCount)>(Changes.Count + 1);
        foreach (var change in Changes)
        {
            changes.Add((change.OriginalStart, change.OriginalCount, change.ModifiedStart, change.ModifiedCount));
        }

        if (OriginalEndsWithNewline is false && OriginalLines.Count > 0) AddBreakChange(OriginalLines.Count - 1, original: true);
        if (ModifiedEndsWithNewline is false && ModifiedLines.Count > 0) AddBreakChange(ModifiedLines.Count - 1, original: false);

        return changes;

        void AddBreakChange(int line, bool original)
        {
            // The line of the other text this one pairs up with, unless a change takes it.
            var offset = 0;
            foreach (var c in changes)
            {
                var start = original ? c.OriginalStart : c.ModifiedStart;
                var count = original ? c.OriginalCount : c.ModifiedCount;
                if (line < start) break;
                if (line < start + count) return;

                offset = original ? c.ModifiedStart + c.ModifiedCount - (c.OriginalStart + c.OriginalCount)
                                  : c.OriginalStart + c.OriginalCount - (c.ModifiedStart + c.ModifiedCount);
            }

            var i = original ? line : line + offset;
            var j = original ? line + offset : line;
            var originalBreak = i != OriginalLines.Count - 1 || OriginalEndsWithNewline;
            var modifiedBreak = j != ModifiedLines.Count - 1 || ModifiedEndsWithNewline;
            if (originalBreak == modifiedBreak) return;

            var added = (OriginalStart: i, OriginalCount: 1, ModifiedStart: j, ModifiedCount: 1);
            var k = 0;
            while (k < changes.Count && changes[k].OriginalStart <= i) k++;

            if (k > 0 && changes[k - 1].OriginalStart + changes[k - 1].OriginalCount == i)
            {
                var prev = changes[k - 1];
                added = (prev.OriginalStart, prev.OriginalCount + 1, prev.ModifiedStart, prev.ModifiedCount + 1);
                changes.RemoveAt(--k);
            }

            if (k < changes.Count && changes[k].OriginalStart == i + 1)
            {
                var next = changes[k];
                added = (added.OriginalStart, added.OriginalCount + next.OriginalCount, added.ModifiedStart, added.ModifiedCount + next.ModifiedCount);
                changes.RemoveAt(k);
            }

            changes.Insert(k, added);
        }
    }

    // A header line as git writes it: the name quoted, with C escapes, when it holds a quote, a backslash or a control
    // character, and followed by a tab when it holds a space, so that a reader of the patch knows where it ends.
    private static void AppendHeader(StringBuilder sb, string prefix, string? name)
    {
        name ??= "";
        sb.Append(prefix);

        var quote = false;
        foreach (var c in name)
        {
            if (c == '"' || c == '\\' || char.IsControl(c))
            {
                quote = true;
                break;
            }
        }

        if (quote)
        {
            sb.Append('"');
            foreach (var c in name)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\a': sb.Append("\\a"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\v': sb.Append("\\v"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\r': sb.Append("\\r"); break;
                    default:
                        if (char.IsControl(c))
                        {
                            foreach (var b in Encoding.UTF8.GetBytes(c.ToString()))
                            {
                                sb.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                            }
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }
        else
        {
            sb.Append(name);
        }

        if (name.Contains(' ')) sb.Append('\t');
        sb.Append('\n');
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
