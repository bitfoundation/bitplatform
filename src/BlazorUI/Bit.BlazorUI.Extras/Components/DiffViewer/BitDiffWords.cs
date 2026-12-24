using System.Globalization;
using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// The second pass of <see cref="BitDiff"/>: inside a change that replaces lines, the words that differ. The two blocks of
/// lines are split into words, runs of white space, line breaks and single other characters, compared with
/// <see cref="BitDiffMyers"/>, and the words outside the common ones become ranges, one line at a time.
/// </summary>
internal static class BitDiffWords
{
    // Below this share of their words' text in common, two blocks are simply different: marking scattered fragments of
    // them reads worse than marking none.
    private const double MinSimilarity = 0.5;

    // The words of a block past this many characters on a side are not compared: the lines are drawn as changed whole.
    private const int MaxBlockLength = 50_000;

    // The most work one change's words may cost.
    private const long MaxCost = 1_000_000;

    private enum Kind { Word, Space, Newline, Other }

    // A token's columns in its line, and, when the white space inside them does not count, its text without it.
    private readonly record struct Token(int Line, int Start, int Length, Kind Kind, string? Text = null);

    internal static (IReadOnlyList<BitDiffRange> Original, IReadOnlyList<BitDiffRange> Modified) Compare(
        IReadOnlyList<string> originalLines, int originalStart, int originalCount,
        IReadOnlyList<string> modifiedLines, int modifiedStart, int modifiedCount,
        BitDiffOptions options, ref long workLeft, CancellationToken cancellationToken)
    {
        if (workLeft <= 0) return ([], []);

        if (BlockLength(originalLines, originalStart, originalCount) > MaxBlockLength ||
            BlockLength(modifiedLines, modifiedStart, modifiedCount) > MaxBlockLength)
        {
            return ([], []);
        }

        var ignoreAll = options.Whitespace == BitDiffWhitespace.IgnoreAll;
        var aTokens = Tokenize(originalLines, originalStart, originalCount, ignoreAll);
        var bTokens = Tokenize(modifiedLines, modifiedStart, modifiedCount, ignoreAll);

        var ids = new Dictionary<string, int>(options.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var (aSequence, aMap) = Sequence(aTokens, originalLines, options, ids);
        var (bSequence, bMap) = Sequence(bTokens, modifiedLines, options, ids);

        var aChanged = new bool[aSequence.Length];
        var bChanged = new bool[bSequence.Length];
        var cost = Math.Min(MaxCost, workLeft);
        var budget = new BitDiffBudget(cost, cancellationToken);
        var compared = BitDiffMyers.Compare(aSequence, bSequence, ids.Count, aChanged, bChanged, budget);
        workLeft -= cost - budget.Left;
        if (compared is false) return ([], []);

        // Each token's state: null when it takes no part in the comparison (white space the options ignore).
        var aState = State(aTokens.Count, aMap, aChanged);
        var bState = State(bTokens.Count, bMap, bChanged);

        long common = 0, total = 0;
        Measure(aTokens, aState, options.Whitespace, ref common, ref total);
        Measure(bTokens, bState, options.Whitespace, ref common, ref total);
        if (total > 0 && common < MinSimilarity * total) return ([], []);

        return (Ranges(aTokens, aState), Ranges(bTokens, bState));
    }

    private static long BlockLength(IReadOnlyList<string> lines, int start, int count)
    {
        long length = 0;
        for (var i = start; i < start + count; i++) length += lines[i].Length + 1;
        return length;
    }

    // The tokens of the lines. When no white space counts, a line is split as if it had none, so that "a b" is the one
    // word "ab" as the line pass reads it, and each token keeps the columns it spans in the line, the white space inside
    // it included.
    private static List<Token> Tokenize(IReadOnlyList<string> lines, int start, int count, bool ignoreAll)
    {
        var tokens = new List<Token>();
        List<int>? columns = null;
        StringBuilder? sb = null;

        for (var line = start; line < start + count; line++)
        {
            if (line > start) tokens.Add(new(line, 0, 0, Kind.Newline));

            var s = lines[line];
            var stripped = false;
            if (ignoreAll && BitDiff.HasWhitespace(s))
            {
                columns ??= [];
                sb ??= new();
                columns.Clear();
                sb.Clear();
                for (var k = 0; k < s.Length; k++)
                {
                    if (char.IsWhiteSpace(s[k])) continue;

                    sb.Append(s[k]);
                    columns.Add(k);
                }

                s = sb.ToString();
                stripped = true;
            }

            var i = 0;
            while (i < s.Length)
            {
                var c = s[i];
                var from = i;
                Kind kind;
                if (char.IsWhiteSpace(c))
                {
                    while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
                    kind = Kind.Space;
                }
                else if (char.IsLetterOrDigit(c) || c == '_')
                {
                    // A combining mark stays with the letter it is on, so an accented word is one word.
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || IsMark(s[i]))) i++;
                    kind = Kind.Word;
                }
                else
                {
                    i += char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? 2 : 1;
                    kind = Kind.Other;
                }

                tokens.Add(stripped
                    ? new(line, columns![from], columns[i - 1] + 1 - columns[from], kind, s[from..i])
                    : new(line, from, i - from, kind));
            }
        }

        return tokens;
    }

    private static bool IsMark(char c) => CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark
                                                                                or UnicodeCategory.SpacingCombiningMark
                                                                                or UnicodeCategory.EnclosingMark;

    // The ids of the tokens that are compared, and the index of each one's token.
    private static (int[] Sequence, int[] Map) Sequence(List<Token> tokens, IReadOnlyList<string> lines, BitDiffOptions options, Dictionary<string, int> ids)
    {
        var sequence = new List<int>(tokens.Count);
        var map = new List<int>(tokens.Count);
        var ws = options.Whitespace;

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            string key;
            switch (token.Kind)
            {
                case Kind.Newline:
                    key = "\n";
                    break;

                case Kind.Space:
                    if (ws == BitDiffWhitespace.IgnoreAll) continue;
                    var trailing = i + 1 == tokens.Count || tokens[i + 1].Kind == Kind.Newline;
                    if (trailing && ws != BitDiffWhitespace.Compare) continue;
                    key = ws == BitDiffWhitespace.IgnoreChanges ? " " : lines[token.Line].Substring(token.Start, token.Length);
                    break;

                default:
                    key = token.Text ?? lines[token.Line].Substring(token.Start, token.Length);
                    break;
            }

            if (ids.TryGetValue(key, out var id) is false)
            {
                id = ids.Count;
                ids.Add(key, id);
            }

            sequence.Add(id);
            map.Add(i);
        }

        return ([.. sequence], [.. map]);
    }

    private static bool?[] State(int count, int[] map, bool[] changed)
    {
        var state = new bool?[count];
        for (var i = 0; i < map.Length; i++) state[map[i]] = changed[i];
        return state;
    }

    // The characters of the tokens compared (line breaks and the white space the options ignore left out), and how many of
    // them are common. A token counts as long as what was compared of it: a run of white space that equals any other run
    // is one character, and a token with the white space inside it ignored is its text without it.
    private static void Measure(List<Token> tokens, bool?[] state, BitDiffWhitespace whitespace, ref long common, ref long total)
    {
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind == Kind.Newline || state[i] is null) continue;

            var length = token.Kind == Kind.Space && whitespace == BitDiffWhitespace.IgnoreChanges ? 1 : token.Text?.Length ?? token.Length;
            total += length;
            if (state[i] is false) common += length;
        }
    }

    // The changed tokens as ranges of their lines: one range per run of changed tokens, white space between two changed
    // tokens of a line included, ended by a common word, another character or the line's end.
    private static List<BitDiffRange> Ranges(List<Token> tokens, bool?[] state)
    {
        var ranges = new List<BitDiffRange>();
        var open = false;
        int line = 0, start = 0, end = 0;

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];

            if (token.Kind == Kind.Newline)
            {
                Close();
                continue;
            }

            if (state[i] is true)
            {
                if (open && token.Line == line)
                {
                    end = token.Start + token.Length;
                }
                else
                {
                    Close();
                    open = true;
                    line = token.Line;
                    start = token.Start;
                    end = token.Start + token.Length;
                }
            }
            else if (token.Kind != Kind.Space)
            {
                Close();
            }
        }

        Close();
        return ranges;

        void Close()
        {
            if (open) ranges.Add(new(line, start, end - start));
            open = false;
        }
    }
}
