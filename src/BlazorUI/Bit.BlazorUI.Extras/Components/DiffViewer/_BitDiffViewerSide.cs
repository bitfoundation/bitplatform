using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Bit.BlazorUI;

// One side of a BitDiffViewer as it is drawn: the lines of its text, the highlighted spans of the whole text and the first
// of them on each line, the changed words of each line, the width of its longest line, and whether its last line is drawn
// with the note of a missing final line break. Its widths and highlighting may be found a part at a time (WorkFor), the
// highlighting from the first line on: a line whose spans are not all found yet is drawn in the colors it had on the side
// before (ColorsOf), or plain, and noted, so it is drawn again once they are, as the side is once its width changes.
internal sealed class _BitDiffViewerSide
{
    // A tab is drawn four columns wide (the stylesheet's tab-size), which the width of the longest line counts with.
    internal const int TabSize = 4;

    // How much of the text a step of WorkFor highlights, by default, and how many lines it measures, before it looks at the
    // time.
    internal const int HighlightStep = 1024;
    private const int MeasureStep = 512;

    internal static _BitDiffViewerSide Empty { get; } = new(null, [], false, [], [0], null, [], [0], 0, false);

    // The highlighting still being made, null once it is done or when the side is drawn plain; the lines whose spans have
    // all been found; the first span not yet known to end before the next of them; the first line drawn before its spans
    // were found since the last TakeRedraw; the lines measured and the widest of them; and whether Width changed since the
    // last TakeRedraw.
    private BitCodeHighlighter.Highlighting? _highlighting;
    private int _highlightedLines;
    private int _nextToken;
    private int _firstEarlyDrawn = int.MaxValue;
    private int _measuredLines;
    private int _measuredWidth;
    private bool _resized;

    // The text the side was made of and how it is highlighted, by which the next side tells what it can take over.
    private string? _text;
    private string? _language;
    private int _maxHighlightLength;

    // The side drawn before this one, whose colors the lines keep until their own spans are found; none once they are.
    private _BitDiffViewerSide? _before;

    private _BitDiffViewerSide(BitDiffResult? result, IReadOnlyList<string> lines, bool endsWithNewline, int[] starts,
                               int[] firstToken, BitCodeHighlighter.Highlighting? highlighting, BitDiffRange[] ranges,
                               int[] firstRange, int lastWidth, bool notesNoNewline)
    {
        Result = result;
        Lines = lines;
        EndsWithNewline = endsWithNewline;
        Starts = starts;
        FirstToken = firstToken;
        Ranges = ranges;
        FirstRange = firstRange;
        LastWidth = lastWidth;
        NotesNoNewline = notesNoNewline;

        _highlighting = highlighting;
        if (highlighting is null) _highlightedLines = lines.Count;
    }

    // The comparison the side was made of.
    public BitDiffResult? Result { get; }

    public IReadOnlyList<string> Lines { get; }

    public bool EndsWithNewline { get; }

    // Where each line starts in the text the spans were made of: the lines joined by "\n".
    public int[] Starts { get; }

    // The first span that ends after the start of each line, of the lines highlighted (IsHighlighted).
    public int[] FirstToken { get; }

    public List<BitCodeToken> Tokens { get; private init; } = [];

    // The changed words of the side, in the order of their lines and starts; those of line i are
    // Ranges[FirstRange[i]..FirstRange[i + 1]].
    public BitDiffRange[] Ranges { get; }

    public int[] FirstRange { get; }

    // The width of the longest line, in columns, with tabs expanded. Until every line is measured, no less than the side
    // before was wide, so what is scrolled sideways stays where it is.
    public int Width { get; private set; }

    // The width of the last line, in columns, with tabs expanded.
    public int LastWidth { get; }

    // Whether the last line is drawn with the note that the text has no line break at its end: the text has none, and the
    // line is one of a change.
    public bool NotesNoNewline { get; }

    // Whether some of the side's widths or spans are still to be found.
    public bool Pending => _measuredLines < Lines.Count || _highlighting is not null;

    // How many lines, from the first, have all their spans found.
    public int HighlightedLines => _highlightedLines;

    public bool IsHighlighted(int line) => line < _highlightedLines;

    // The side whose spans a line is drawn with, and the line of the same text there: this one, once the line's spans are
    // all found. Before that the line is noted as drawn early, and drawn as it was on the side before, where it is found at
    // the same place from the start or from the end - as a line is above and below one change - or plain: null.
    public (_BitDiffViewerSide Side, int Line)? ColorsOf(int line)
    {
        if (IsHighlighted(line)) return (this, line);

        _firstEarlyDrawn = Math.Min(_firstEarlyDrawn, line);
        if (_before is not { } before) return null;

        if (before.Colors(line, Lines[line])) return (before, line);

        var fromEnd = line + before.Lines.Count - Lines.Count;
        return before.Colors(fromEnd, Lines[line]) ? (before, fromEnd) : null;
    }

    private bool Colors(int line, string text) => line >= 0 && line < _highlightedLines && Lines[line] == text;

    // Whether the side is to be drawn again: its width changed, or a line drawn early has its spans now. The lines that
    // are still drawn early then note themselves anew.
    public bool TakeRedraw()
    {
        if (_resized is false && _firstEarlyDrawn >= _highlightedLines) return false;

        _resized = false;
        _firstEarlyDrawn = int.MaxValue;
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
                _measuredWidth = Math.Max(_measuredWidth, Columns(Lines[_measuredLines]));
            }

            if (_measuredWidth > Width || (_measuredLines == Lines.Count && _measuredWidth != Width))
            {
                Width = _measuredWidth;
                _resized = true;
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
            _before = null;
        }
    }

    // highlightedLines: how many lines, from the first, are highlighted before the side is returned; the rest, and then the
    // widths of the lines too, are left to WorkFor. text: the text the lines were split from, read whole rather than a line
    // at a time where it can be. before: the side drawn before this one. Of the same text, its widths are taken over, and in
    // the same language its spans too - the other side of a change taken or reverted is as it was - and what was still to be
    // found of them is found on from there; of another text or language, its colors stand in for the ones still to be found.
    public static _BitDiffViewerSide Create(BitDiffResult result, IReadOnlyList<string> lines, bool endsWithNewline,
                                            string? language, int maxHighlightLength, bool original,
                                            int highlightedLines = int.MaxValue, string? text = null,
                                            _BitDiffViewerSide? before = null)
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
        var sameText = before is not null && text is not null && before.Lines.Count == count && string.Equals(before._text, text, StringComparison.Ordinal);
        var measuredLines = count;
        int width, measuredWidth;
        if (sameText)
        {
            width = before!.Width;
            measuredWidth = before._measuredWidth;
            measuredLines = before._measuredLines;
        }
        else if (highlightedLines < count)
        {
            width = Math.Max(longest, before?.Width ?? 0);
            measuredWidth = 0;
            measuredLines = 0;
        }
        else if (whole is not null && whole.AsSpan().IndexOfAnyExceptInRange('\n', '\u10FF') < 0)
        {
            width = measuredWidth = longest;
        }
        else
        {
            width = 0;
            foreach (var line in all) width = Math.Max(width, Columns(line));
            measuredWidth = width;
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
        var sameSpans = sameText && before!._maxHighlightLength == maxHighlightLength && string.Equals(before._language, language, StringComparison.Ordinal);
        var highlighting = sameSpans ? before!._highlighting
                         : count == 0 || (maxHighlightLength > 0 && length - 1 > maxHighlightLength) ||
                           BitCodeLanguages.Find(language) is not { } codeLanguage ? null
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

        var side = new _BitDiffViewerSide(result, lines, endsWithNewline, starts, sameSpans ? before!.FirstToken : new int[count + 1],
                                          highlighting, sorted, firstRange, count == 0 ? 0 : Columns(lines[count - 1]), notesNoNewline)
        {
            Tokens = sameSpans ? before!.Tokens : highlighting?.Tokens ?? [],
            Width = width,
            _measuredWidth = measuredWidth,
            _measuredLines = measuredLines,
            _text = text,
            _language = language,
            _maxHighlightLength = maxHighlightLength,
        };

        if (sameSpans)
        {
            side._highlightedLines = before!._highlightedLines;
            side._nextToken = before._nextToken;
        }

        // The last side highlighted whole, rather than one a newer change overtook on the way, so no more than one is kept.
        if (highlighting is not null) side._before = before is { _highlighting: not null, _before: { } finished } ? finished : before;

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