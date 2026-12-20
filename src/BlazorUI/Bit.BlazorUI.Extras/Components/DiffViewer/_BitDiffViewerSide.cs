namespace Bit.BlazorUI;

// One side of a BitDiffViewer as it is drawn: the lines of its text, the highlighted spans of the whole text and the first
// of them on each line, the changed words of each line, the width of its longest line, and whether its last line is drawn
// with the note of a missing final line break.
internal sealed class _BitDiffViewerSide
{
    // A tab is drawn four columns wide (the stylesheet's tab-size), which the width of the longest line counts with.
    internal const int TabSize = 4;

    internal static _BitDiffViewerSide Empty { get; } = new(null, [], false, [], [0], [], [], [0], 0, 0, false);

    private _BitDiffViewerSide(BitDiffResult? result, IReadOnlyList<string> lines, bool endsWithNewline, int[] starts,
                               int[] firstToken, List<BitCodeToken> tokens, BitDiffRange[] ranges, int[] firstRange, int width,
                               int lastWidth, bool notesNoNewline)
    {
        Result = result;
        Lines = lines;
        EndsWithNewline = endsWithNewline;
        Starts = starts;
        FirstToken = firstToken;
        Tokens = tokens;
        Ranges = ranges;
        FirstRange = firstRange;
        Width = width;
        LastWidth = lastWidth;
        NotesNoNewline = notesNoNewline;
    }

    // The comparison the side was made of.
    public BitDiffResult? Result { get; }

    public IReadOnlyList<string> Lines { get; }

    public bool EndsWithNewline { get; }

    // Where each line starts in the text the spans were made of: the lines joined by "\n".
    public int[] Starts { get; }

    // The first span that ends after the start of each line.
    public int[] FirstToken { get; }

    public List<BitCodeToken> Tokens { get; }

    // The changed words of the side, in the order of their lines and starts; those of line i are
    // Ranges[FirstRange[i]..FirstRange[i + 1]].
    public BitDiffRange[] Ranges { get; }

    public int[] FirstRange { get; }

    // The width of the longest line, in columns, with tabs expanded.
    public int Width { get; }

    // The width of the last line, in columns, with tabs expanded.
    public int LastWidth { get; }

    // Whether the last line is drawn with the note that the text has no line break at its end: the text has none, and the
    // line is one of a change.
    public bool NotesNoNewline { get; }

    public static _BitDiffViewerSide Create(BitDiffResult result, IReadOnlyList<string> lines, bool endsWithNewline,
                                            string? language, int maxHighlightLength, bool original)
    {
        var count = lines.Count;
        var starts = new int[count];
        var length = 0;
        var width = 0;
        var lastWidth = 0;

        for (var i = 0; i < count; i++)
        {
            starts[i] = length;
            length += lines[i].Length + 1;
            lastWidth = Columns(lines[i]);
            width = Math.Max(width, lastWidth);
        }

        var notesNoNewline = false;
        if (count > 0 && endsWithNewline is false)
        {
            foreach (var change in result.Changes)
            {
                var (start, changed) = original ? (change.OriginalStart, change.OriginalCount) : (change.ModifiedStart, change.ModifiedCount);
                if (changed > 0 && start + changed == count) notesNoNewline = true;
            }
        }

        // Past the limit (zero or less sets none), the side is drawn plain.
        var tokens = count == 0 || (maxHighlightLength > 0 && length - 1 > maxHighlightLength) || string.IsNullOrWhiteSpace(language)
            ? []
            : BitCodeHighlighter.Highlight(string.Join('\n', lines), language);

        var firstToken = new int[count + 1];
        var next = 0;
        for (var i = 0; i < count; i++)
        {
            while (next < tokens.Count && tokens[next].End <= starts[i]) next++;
            firstToken[i] = next;
        }
        firstToken[count] = tokens.Count;

        var ranges = new List<BitDiffRange>();
        foreach (var change in result.Changes)
        {
            ranges.AddRange(original ? change.OriginalWordRanges : change.ModifiedWordRanges);
        }
        ranges.Sort(static (a, b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Start.CompareTo(b.Start));

        var firstRange = new int[count + 1];
        var r = 0;
        for (var i = 0; i <= count; i++)
        {
            while (r < ranges.Count && ranges[r].Line < i) r++;
            firstRange[i] = r;
        }

        return new(result, lines, endsWithNewline, starts, firstToken, tokens, [.. ranges], firstRange, width, lastWidth, notesNoNewline);
    }

    // The columns a line takes: a tab goes on to the next tab stop, and a character drawn two columns wide takes two - one
    // of the wide scripts and forms (IsWide), or one outside the basic plane (an emoji, a rarer ideograph), which is a pair
    // of chars. The estimate errs wide rather than narrow: a column too many is a little more room to scroll into, one too
    // few cuts off the end of the line.
    private static int Columns(string line)
    {
        var columns = 0;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '\t')
            {
                columns = (columns / TabSize + 1) * TabSize;
            }
            else if (char.IsHighSurrogate(c) && i + 1 < line.Length && char.IsLowSurrogate(line[i + 1]))
            {
                columns += 2;
                i++;
            }
            else
            {
                columns += IsWide(c) ? 2 : 1;
            }
        }
        return columns;
    }

    // The characters of the basic plane a monospaced font draws two columns wide (Unicode's East Asian Wide and Fullwidth
    // ones), with the symbols a page may draw as an emoji.
    private static bool IsWide(char c) =>
        c is (>= 'ᄀ' and <= 'ᅟ')    // Hangul Jamo leading consonants
          or (>= '⌚' and <= '⌛')    // watch, hourglass
          or (>= '〈' and <= '〉')    // angle brackets
          or (>= '⏩' and <= '⏳')    // media and clock symbols
          or (>= '☀' and <= '➿')    // miscellaneous symbols, dingbats
          or (>= '⬛' and <= '⭕')    // large squares, star, circle
          or (>= '⺀' and <= '〾')    // CJK and Kangxi radicals, CJK symbols and punctuation
          or (>= 'ぁ' and <= '㏿')    // kana, Bopomofo, Hangul compatibility Jamo, CJK compatibility
          or (>= '㐀' and <= '䶿')    // CJK unified ideographs extension A
          or (>= '一' and <= '鿿')    // CJK unified ideographs
          or (>= 'ꀀ' and <= '꓏')    // Yi
          or (>= 'ꥠ' and <= '꥿')    // Hangul Jamo extended A
          or (>= '가' and <= '힣')    // Hangul syllables
          or (>= '豈' and <= '﫿')    // CJK compatibility ideographs
          or (>= '︐' and <= '︙')    // vertical forms
          or (>= '︰' and <= '﹯')    // CJK compatibility forms, small form variants
          or (>= '＀' and <= '｠')    // fullwidth forms
          or (>= '￠' and <= '￦');   // fullwidth signs
}