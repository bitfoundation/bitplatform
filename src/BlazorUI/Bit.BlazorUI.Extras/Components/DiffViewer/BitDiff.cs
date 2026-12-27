using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// Compares two texts line by line and finds the changes that turn the original into the modified one, with the words
/// that differ inside each changed line. It renders nothing: BitDiffViewer draws what it finds, and an app can use it on
/// its own to count changes, to write a patch (<see cref="BitDiffResult.ToUnifiedDiff"/>) or to decide whether there is
/// anything to show.
/// </summary>
/// <remarks>
/// <para>
/// The comparison is Myers' O(ND) difference algorithm, the one <c>git diff</c> uses by default, over the lines; it finds
/// the fewest added and removed lines. Where several equally small answers exist (an inserted function that could be
/// reported as starting one closing brace early), an added or removed block is slid to end before a blank line or the
/// end of the text, and to start at its least indented line, as people read code.
/// </para>
/// <para>
/// It never fails on its input: a null text is an empty one, and line endings (<c>\r\n</c>, <c>\n</c>, <c>\r</c>) never
/// count. Its cost grows with the length of the texts times the number of changes, so <see cref="BitDiffOptions.MaxCost"/>
/// bounds it, and a canceled <see cref="CancellationToken"/> stops it with an <see cref="OperationCanceledException"/>,
/// one canceled before the call included: it never returns a result once the token is canceled.
/// </para>
/// </remarks>
public static class BitDiff
{
    // The candidate positions of a block that can slide, counted back from its lowest one, which are scored.
    private const int MaxSlideCandidates = 100;



    /// <summary>
    /// Compares two texts line by line.
    /// </summary>
    /// <param name="original">The text before the changes. Null is an empty text.</param>
    /// <param name="modified">The text after the changes. Null is an empty text.</param>
    /// <param name="options">How to compare; the defaults compare every character and find the changed words.</param>
    /// <param name="cancellationToken">Stops a long comparison with an <see cref="OperationCanceledException"/>.</param>
    public static BitDiffResult Compare(string? original, string? modified, BitDiffOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new BitDiffOptions();
        cancellationToken.ThrowIfCancellationRequested();

        var (aLines, aNewline) = SplitLines(original);

        var ids = new Dictionary<string, int>(options.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var a = LineIds(aLines, aNewline, options.Whitespace, ids);
        var (bLines, bNewline, b) = SplitLinesAlong(modified, aLines, aNewline, a, options.Whitespace, ids);
        cancellationToken.ThrowIfCancellationRequested();

        var aChanged = new bool[a.Length];
        var bChanged = new bool[b.Length];
        var budget = new BitDiffBudget(options.MaxCost, cancellationToken);
        var exact = BitDiffMyers.Compare(a, b, ids.Count, aChanged, bChanged, budget);

        var spans = Collect(aChanged, bChanged);
        Slide(spans, a, b, aLines, bLines);

        // What the words of all the changes may cost together: as much again as the lines.
        var wordWorkLeft = options.MaxCost <= 0 ? long.MaxValue : options.MaxCost;

        var changes = new List<BitDiffChange>(spans.Count);
        foreach (var span in spans)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<BitDiffRange> originalWords = [], modifiedWords = [];
            if (options.CompareWords && span.OriginalCount > 0 && span.ModifiedCount > 0)
            {
                (originalWords, modifiedWords) = BitDiffWords.Compare(aLines, span.OriginalStart, span.OriginalCount,
                                                                      bLines, span.ModifiedStart, span.ModifiedCount,
                                                                      options, ref wordWorkLeft, cancellationToken);
            }

            changes.Add(new(span.OriginalStart, span.OriginalCount, span.ModifiedStart, span.ModifiedCount, originalWords, modifiedWords));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new(aLines, aNewline, bLines, bNewline, changes, exact is false);
    }



    // A hunk header's range of lines, counted from 1: "3,2", "3" for one line, and "2,0" (the line before) for none.
    internal static string HunkRange(int start, int count) => count switch
    {
        0 => start.ToString(CultureInfo.InvariantCulture) + ",0",
        1 => (start + 1).ToString(CultureInfo.InvariantCulture),
        _ => FormattableString.Invariant($"{start + 1},{count}")
    };

    internal static (List<string> Lines, bool EndsWithNewline) SplitLines(string? text)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return (lines, false);

        // The text four chars at a time, a stretch of them skipped at once where none is below U+000E, as no line break is:
        // quicker on WebAssembly's interpreter than a char at a time. Subtracting 0x000E from each char borrows from its top
        // bit only where it is below.
        var fours = MemoryMarshal.Cast<char, ulong>(text.AsSpan());

        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            while ((i & 3) == 0 && i / 4 < fours.Length &&
                   ((fours[i / 4] - 0x000E_000E_000E_000EUL) & ~fours[i / 4] & 0x8000_8000_8000_8000UL) == 0)
            {
                i += 4;
            }

            if (i == text.Length) break;

            var c = text[i];
            if (c != '\n' && c != '\r') continue;

            lines.Add(text[start..i]);
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            start = i + 1;
        }

        if (start < text.Length)
        {
            lines.Add(text[start..]);
            return (lines, false);
        }

        return (lines, true);
    }

    // The modified text's lines and their ids, read along the original's lines: where the text goes on with the chars of
    // the original's line across from it and a line break, it takes that line and its id rather than cutting it out of the
    // text and looking it up, as most lines of two versions of a text do. The lines are lined up by the last one found on
    // only one line of the original. The rest are split and looked up as SplitLines and LineIds do.
    private static (List<string> Lines, bool EndsWithNewline, int[] Ids) SplitLinesAlong(string? text, List<string> original,
                                                                                        bool originalEndsWithNewline, int[] originalIds,
                                                                                        BitDiffWhitespace whitespace, Dictionary<string, int> ids)
    {
        if (string.IsNullOrEmpty(text)) return ([], false, []);

        // Most often about as many lines as the original's, and never more than the text has characters.
        var capacity = Math.Min(original.Count, text.Length);
        var lines = new List<string>(capacity);
        var lineIds = new List<int>(capacity);

        // The original's line with each of its ids, -2 for an id of more than one of its lines.
        var lineOf = new int[ids.Count];
        Array.Fill(lineOf, -1);
        for (var i = 0; i < originalIds.Length; i++) lineOf[originalIds[i]] = lineOf[originalIds[i]] == -1 ? i : -2;

        // The original's last line is never taken where no line break follows it, which its id tells (LineIds).
        var takable = originalEndsWithNewline ? original.Count : Math.Max(0, original.Count - 1);
        StringBuilder? sb = null;
        var shift = 0;
        var start = 0;

        while (start < text.Length)
        {
            var across = lines.Count + shift;
            if ((uint)across < (uint)takable)
            {
                var line = original[across];
                var after = start + line.Length;
                if (after < text.Length && text[after] is '\n' or '\r' && SameChars(text.AsSpan(start, line.Length), line))
                {
                    lines.Add(line);
                    lineIds.Add(originalIds[across]);
                    start = NextLine(text, after);
                    continue;
                }
            }

            var end = text.AsSpan(start).IndexOfAny('\n', '\r');
            end = end < 0 ? text.Length : start + end;

            var cut = text[start..end];
            var key = Normalize(cut, whitespace, ref sb);
            if (whitespace == BitDiffWhitespace.Compare && end == text.Length)
            {
                key += "\n";
            }

            ref var id = ref CollectionsMarshal.GetValueRefOrAddDefault(ids, key, out var known);
            if (known is false) id = ids.Count - 1;

            if (id < lineOf.Length && lineOf[id] >= 0) shift = lineOf[id] - lines.Count;
            lines.Add(cut);
            lineIds.Add(id);
            start = end == text.Length ? end : NextLine(text, end);
        }

        return (lines, text[^1] is '\n' or '\r', [.. lineIds]);
    }

    // Where the line after the line break at a position starts: "\r\n" is one break.
    private static int NextLine(string text, int lineBreak) =>
        text[lineBreak] == '\r' && lineBreak + 1 < text.Length && text[lineBreak + 1] == '\n' ? lineBreak + 2 : lineBreak + 1;

    // Whether chars are those of a line as long, read four at a time: quicker on WebAssembly's interpreter than a span's
    // SequenceEqual. They start anywhere in their text, so the reads are unaligned ones.
    private static bool SameChars(ReadOnlySpan<char> chars, string line)
    {
        ref var start = ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(chars));
        ref var lineStart = ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(line.AsSpan()));
        var fours = line.Length / 4;
        for (var i = 0; i < fours; i++)
        {
            if (Unsafe.ReadUnaligned<ulong>(ref Unsafe.AddByteOffset(ref start, (nint)i * sizeof(ulong))) !=
                Unsafe.ReadUnaligned<ulong>(ref Unsafe.AddByteOffset(ref lineStart, (nint)i * sizeof(ulong)))) return false;
        }

        for (var i = fours * 4; i < line.Length; i++)
        {
            if (chars[i] != line[i]) return false;
        }

        return true;
    }

    // Each line's id: equal ids for the lines the options call equal. While white space counts, the last line of a text
    // with no line break at its end differs from the same line with one, as in git.
    private static int[] LineIds(List<string> lines, bool endsWithNewline, BitDiffWhitespace whitespace, Dictionary<string, int> ids)
    {
        var result = new int[lines.Count];
        StringBuilder? sb = null;

        for (var i = 0; i < lines.Count; i++)
        {
            var key = Normalize(lines[i], whitespace, ref sb);
            if (whitespace == BitDiffWhitespace.Compare && i == lines.Count - 1 && endsWithNewline is false)
            {
                key += "\n";
            }

            // One lookup, which hashes the line once, whether or not it is new.
            ref var id = ref CollectionsMarshal.GetValueRefOrAddDefault(ids, key, out var known);
            if (known is false) id = ids.Count - 1;

            result[i] = id;
        }

        return result;
    }

    private static string Normalize(string line, BitDiffWhitespace whitespace, ref StringBuilder? sb)
    {
        switch (whitespace)
        {
            case BitDiffWhitespace.IgnoreTrailing:
                return TrimEnd(line);

            case BitDiffWhitespace.IgnoreChanges:
            {
                line = TrimEnd(line);
                if (HasWhitespace(line) is false) return line;

                sb ??= new StringBuilder();
                sb.Clear();
                var inSpace = false;
                foreach (var c in line)
                {
                    if (char.IsWhiteSpace(c))
                    {
                        if (inSpace is false) sb.Append(' ');
                        inSpace = true;
                    }
                    else
                    {
                        sb.Append(c);
                        inSpace = false;
                    }
                }

                return sb.ToString();
            }

            case BitDiffWhitespace.IgnoreAll:
            {
                if (HasWhitespace(line) is false) return line;

                sb ??= new StringBuilder();
                sb.Clear();
                foreach (var c in line)
                {
                    if (char.IsWhiteSpace(c) is false) sb.Append(c);
                }

                return sb.ToString();
            }

            default:
                return line;
        }
    }

    private static string TrimEnd(string line)
    {
        var end = line.Length;
        while (end > 0 && char.IsWhiteSpace(line[end - 1])) end--;
        return end == line.Length ? line : line[..end];
    }

    internal static bool HasWhitespace(string line)
    {
        foreach (var c in line)
        {
            if (char.IsWhiteSpace(c)) return true;
        }

        return false;
    }

    private struct Span
    {
        public int OriginalStart;
        public int OriginalCount;
        public int ModifiedStart;
        public int ModifiedCount;
    }

    // The changes, from the marks: the unmarked lines of the two texts pair up one for one, in order, and each run of
    // marked lines between two pairs is one change.
    private static List<Span> Collect(bool[] aChanged, bool[] bChanged)
    {
        var spans = new List<Span>();
        int i = 0, j = 0;

        while (i < aChanged.Length || j < bChanged.Length)
        {
            if (i < aChanged.Length && j < bChanged.Length && aChanged[i] is false && bChanged[j] is false)
            {
                i++;
                j++;
                continue;
            }

            int si = i, sj = j;
            while (i < aChanged.Length && aChanged[i]) i++;
            while (j < bChanged.Length && bChanged[j]) j++;

            // Cannot happen: the unmarked lines of both texts are as many. Guards the loop all the same.
            if (i == si && j == sj) break;

            spans.Add(new Span { OriginalStart = si, OriginalCount = i - si, ModifiedStart = sj, ModifiedCount = j - sj });
        }

        return spans;
    }

    // Slides each block that only adds or only removes lines to where people expect it, among the positions with the
    // same lines: ending before a blank line or the end of the text, starting at its least indented line, and otherwise as
    // low as it goes. A block never slides into a neighbouring change, so the changes stay apart.
    private static void Slide(List<Span> spans, int[] a, int[] b, List<string> aLines, List<string> bLines)
    {
        for (var s = 0; s < spans.Count; s++)
        {
            var span = spans[s];
            var added = span.OriginalCount == 0;
            if (added == (span.ModifiedCount == 0)) continue;

            var ids = added ? b : a;
            var lines = added ? bLines : aLines;
            var position = added ? span.ModifiedStart : span.OriginalStart;
            var length = added ? span.ModifiedCount : span.OriginalCount;

            // The unchanged lines around the block, which it may move through and keep one of when a change is beyond.
            var low = 0;
            if (s > 0)
            {
                var prev = spans[s - 1];
                low = (added ? prev.ModifiedStart + prev.ModifiedCount : prev.OriginalStart + prev.OriginalCount) + 1;
            }

            var high = ids.Length;
            if (s + 1 < spans.Count)
            {
                var next = spans[s + 1];
                high = (added ? next.ModifiedStart : next.OriginalStart) - 1;
            }

            var top = position;
            while (top > low && ids[top - 1] == ids[top + length - 1]) top--;

            var bottom = position;
            while (bottom + length < high && ids[bottom] == ids[bottom + length]) bottom++;

            if (top == bottom) continue;

            var best = bottom;
            var bestEndsBeforeBlank = false;
            var bestIndent = int.MaxValue;
            for (var p = bottom; p >= top && p > bottom - MaxSlideCandidates; p--)
            {
                var endsBeforeBlank = p + length == lines.Count || IsBlank(lines[p + length]);
                var indent = FirstIndent(lines, p, length);

                if ((endsBeforeBlank && bestEndsBeforeBlank is false) ||
                    (endsBeforeBlank == bestEndsBeforeBlank && indent < bestIndent))
                {
                    best = p;
                    bestEndsBeforeBlank = endsBeforeBlank;
                    bestIndent = indent;
                }
            }

            var shift = best - position;
            if (shift == 0) continue;

            span.OriginalStart += shift;
            span.ModifiedStart += shift;
            spans[s] = span;
        }
    }

    private static bool IsBlank(string line)
    {
        foreach (var c in line)
        {
            if (char.IsWhiteSpace(c) is false) return false;
        }

        return true;
    }

    // The indentation of the block's first line that is not blank, a tab counting as four columns; 0 for a blank block.
    private static int FirstIndent(List<string> lines, int start, int length)
    {
        for (var i = start; i < start + length; i++)
        {
            var line = lines[i];
            if (IsBlank(line)) continue;

            var indent = 0;
            foreach (var c in line)
            {
                if (c == ' ') indent++;
                else if (c == '\t') indent += 4;
                else break;
            }

            return indent;
        }

        return 0;
    }
}
