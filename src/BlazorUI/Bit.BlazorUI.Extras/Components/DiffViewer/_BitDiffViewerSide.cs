using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Bit.BlazorUI;

// One side of a BitDiffViewer as it is drawn: the lines of its text, the highlighted spans of the whole text and the first
// of them on each line, the changed words of each line, the width of its longest line, and whether its last line is drawn
// with the note of a missing final line break. Its widths and highlighting may be found a part at a time (WorkFor), the
// highlighting from the first line on: a line whose spans are not all found yet is drawn plain, and noted, so it is drawn
// again once they are, as the side is once it turns out wider.
internal sealed class _BitDiffViewerSide
{
    // A tab is drawn four columns wide (the stylesheet's tab-size), which the width of the longest line counts with.
    internal const int TabSize = 4;

    // How much of the text a step of WorkFor highlights, by default, and how many lines it measures, before it looks at the
    // time.
    internal const int HighlightStep = 1024;
    private const int MeasureStep = 512;

    internal static _BitDiffViewerSide Empty { get; } = new(null, [], false, [], [0], null, [], [0], 0, 0, 0, false);

    // The highlighting still being made, null once it is done or when the side is drawn plain; the lines whose spans have
    // all been found; the first span not yet known to end before the next of them; the first line drawn plain since the
    // last TakeRedraw; the lines whose widths are counted in Width; and whether it grew since the last TakeRedraw.
    private BitCodeHighlighter.Highlighting? _highlighting;
    private int _highlightedLines;
    private int _nextToken;
    private int _firstPlainDrawn = int.MaxValue;
    private int _measuredLines;
    private bool _widened;

    private _BitDiffViewerSide(BitDiffResult? result, IReadOnlyList<string> lines, bool endsWithNewline, int[] starts,
                               int[] firstToken, BitCodeHighlighter.Highlighting? highlighting, BitDiffRange[] ranges,
                               int[] firstRange, int width, int lastWidth, int measuredLines, bool notesNoNewline)
    {
        Result = result;
        Lines = lines;
        EndsWithNewline = endsWithNewline;
        Starts = starts;
        FirstToken = firstToken;
        Tokens = highlighting?.Tokens ?? [];
        Ranges = ranges;
        FirstRange = firstRange;
        Width = width;
        LastWidth = lastWidth;
        NotesNoNewline = notesNoNewline;

        _highlighting = highlighting;
        if (highlighting is null) _highlightedLines = lines.Count;
        _measuredLines = measuredLines;
    }

    // The comparison the side was made of.
    public BitDiffResult? Result { get; }

    public IReadOnlyList<string> Lines { get; }

    public bool EndsWithNewline { get; }

    // Where each line starts in the text the spans were made of: the lines joined by "\n".
    public int[] Starts { get; }

    // The first span that ends after the start of each line, of the lines highlighted (IsHighlighted).
    public int[] FirstToken { get; }

    public List<BitCodeToken> Tokens { get; }

    // The changed words of the side, in the order of their lines and starts; those of line i are
    // Ranges[FirstRange[i]..FirstRange[i + 1]].
    public BitDiffRange[] Ranges { get; }

    public int[] FirstRange { get; }

    // The width of the longest line, in columns, with tabs expanded.
    public int Width { get; private set; }

    // The width of the last line, in columns, with tabs expanded.
    public int LastWidth { get; private set; }

    // Whether the last line is drawn with the note that the text has no line break at its end: the text has none, and the
    // line is one of a change.
    public bool NotesNoNewline { get; }

    // Whether some of the side's widths or spans are still to be found.
    public bool Pending => _measuredLines < Lines.Count || _highlighting is not null;

    // How many lines, from the first, have all their spans found.
    public int HighlightedLines => _highlightedLines;

    public bool IsHighlighted(int line) => line < _highlightedLines;

    // A line drawn before its spans were found, plain.
    public void NotePlainDrawn(int line) => _firstPlainDrawn = Math.Min(_firstPlainDrawn, line);

    // Whether the side is to be drawn again: it turned out wider, or a line drawn plain has its spans now. The lines that
    // are still drawn plain then note themselves anew.
    public bool TakeRedraw()
    {
        if (_widened is false && _firstPlainDrawn >= _highlightedLines) return false;

        _widened = false;
        _firstPlainDrawn = int.MaxValue;
        return true;
    }

    // Measures the widths of the lines, then highlights on, for about the time given - in steps of about as many
    // characters - or to the end.
    public void WorkFor(TimeSpan time, int step = HighlightStep)
    {
        var start = Stopwatch.GetTimestamp();

        while (_measuredLines < Lines.Count)
        {
            var end = Math.Min(Lines.Count, _measuredLines + MeasureStep);
            for (; _measuredLines < end; _measuredLines++)
            {
                var columns = Columns(Lines[_measuredLines]);
                if (columns > Width)
                {
                    Width = columns;
                    _widened = true;
                }

                if (_measuredLines == Lines.Count - 1 && columns > LastWidth)
                {
                    LastWidth = columns;
                    _widened = true;
                }
            }

            if (Stopwatch.GetElapsedTime(start) >= time) return;
        }

        while (_highlighting is { } highlighting)
        {
            highlighting.Continue(highlighting.Position + Math.Max(1, step));
            Advance();

            if (Stopwatch.GetElapsedTime(start) >= time) return;
        }
    }

    // Takes in the lines the highlighting has passed the end of: no span found later starts before where it stopped.
    private void Advance()
    {
        if (_highlighting is not { } highlighting) return;

        var tokens = highlighting.Tokens;
        var position = highlighting.Position;

        while (_highlightedLines < Lines.Count && Starts[_highlightedLines] + Lines[_highlightedLines].Length <= position)
        {
            while (_nextToken < tokens.Count && tokens[_nextToken].End <= Starts[_highlightedLines]) _nextToken++;
            FirstToken[_highlightedLines] = _nextToken;
            _highlightedLines++;
        }

        if (highlighting.Done)
        {
            FirstToken[Lines.Count] = tokens.Count;
            _highlighting = null;
        }
    }

    // highlightedLines: how many lines, from the first, are highlighted before the side is returned; the rest, and then the
    // widths of the lines too, are left to WorkFor. text: the text the lines were split from, read whole rather than a line
    // at a time where it can be.
    public static _BitDiffViewerSide Create(BitDiffResult result, IReadOnlyList<string> lines, bool endsWithNewline,
                                            string? language, int maxHighlightLength, bool original,
                                            int highlightedLines = int.MaxValue, string? text = null)
    {
        var count = lines.Count;
        ReadOnlySpan<string> all = lines is List<string> list ? CollectionsMarshal.AsSpan(list) : lines.ToArray();
        var starts = new int[count];
        var length = 0;
        var longest = 0;

        for (var i = 0; i < all.Length; i++)
        {
            var lineLength = all[i].Length;
            starts[i] = length;
            length += lineLength + 1;
            longest = Math.Max(longest, lineLength);
        }

        // The text the lines were split from, where each of them ended in "\n": the lines joined by "\n", and a line break
        // after the last one where the text has it.
        var whole = count > 0 && text is not null && text.Length - (endsWithNewline ? 1 : 0) == length - 1 ? text : null;
        for (var i = 0; whole is not null && i < count - (endsWithNewline ? 0 : 1); i++)
        {
            if (whole[starts[i] + all[i].Length] != '\n') whole = null;
        }

        // A tab and a character IsWide could count twice (none of them is below U+1100) are the only ones not one column
        // wide: in a text with neither, each line is as wide as it is long, which one look over the whole text tells. Where
        // the widths are left to WorkFor, no line is narrower than it is long meanwhile.
        var measuredLines = count;
        int width, lastWidth;
        if (highlightedLines < count || (whole is not null && whole.AsSpan().IndexOfAnyExceptInRange('\n', '\u10FF') < 0))
        {
            width = longest;
            lastWidth = lines[count - 1].Length;
            if (highlightedLines < count) measuredLines = 0;
        }
        else
        {
            width = 0;
            lastWidth = 0;
            for (var i = 0; i < count; i++)
            {
                lastWidth = Columns(lines[i]);
                width = Math.Max(width, lastWidth);
            }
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
        var highlighting = count == 0 || (maxHighlightLength > 0 && length - 1 > maxHighlightLength) ||
                           BitCodeLanguages.Find(language) is not { } codeLanguage
            ? null
            : new BitCodeHighlighter.Highlighting(whole is null ? string.Join('\n', lines) : endsWithNewline ? whole[..^1] : whole, codeLanguage);

        var ranges = new List<BitDiffRange>();
        foreach (var change in result.Changes)
        {
            ranges.AddRange(original ? change.OriginalWordRanges : change.ModifiedWordRanges);
        }
        ranges.Sort(static (a, b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Start.CompareTo(b.Start));

        BitDiffRange[] sorted = [.. ranges];
        var firstRange = new int[count + 1];
        var r = 0;
        for (var i = 0; i <= count; i++)
        {
            while (r < sorted.Length && sorted[r].Line < i) r++;
            firstRange[i] = r;
        }

        var side = new _BitDiffViewerSide(result, lines, endsWithNewline, starts, new int[count + 1], highlighting, sorted,
                                          firstRange, width, lastWidth, measuredLines, notesNoNewline);

        if (highlighting is not null && highlightedLines > 0)
        {
            var last = Math.Min(highlightedLines, count) - 1;
            highlighting.Continue(highlightedLines >= count ? int.MaxValue : starts[last] + lines[last].Length);
            side.Advance();
        }

        return side;
    }

    // The columns a line takes: a tab goes on to the next tab stop, and a character drawn two columns wide takes two - one
    // of the wide scripts and forms (IsWide), or one outside the basic plane (an emoji, a rarer ideograph), which is a pair
    // of chars. The estimate errs wide rather than narrow: a column too many is a little more room to scroll into, one too
    // few cuts off the end of the line.
    private static int Columns(string line)
    {
        // Most lines have no tab and no character IsWide could count twice (none of them is below U+1100).
        if (line.AsSpan().IndexOfAnyExceptInRange(' ', '\u10FF') < 0) return line.Length;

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