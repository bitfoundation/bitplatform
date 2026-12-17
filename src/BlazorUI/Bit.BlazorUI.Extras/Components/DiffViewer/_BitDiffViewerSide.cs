namespace Bit.BlazorUI;

// One side of a BitDiffViewer as it is drawn: the lines of its text, the highlighted spans of the whole text and the first
// of them on each line, the changed words of each line, and the width of its longest line.
internal sealed class _BitDiffViewerSide
{
    // A tab is drawn four columns wide (the stylesheet's tab-size), which the width of the longest line counts with.
    internal const int TabSize = 4;

    internal static _BitDiffViewerSide Empty { get; } = new(null, [], false, [], [0], [], [], [0], 0);

    private _BitDiffViewerSide(BitDiffResult? result, IReadOnlyList<string> lines, bool endsWithNewline, int[] starts,
                               int[] firstToken, List<BitCodeToken> tokens, BitDiffRange[] ranges, int[] firstRange, int width)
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

    public static _BitDiffViewerSide Create(BitDiffResult result, IReadOnlyList<string> lines, bool endsWithNewline,
                                            string? language, bool original)
    {
        var count = lines.Count;
        var starts = new int[count];
        var length = 0;
        var width = 0;

        for (var i = 0; i < count; i++)
        {
            starts[i] = length;
            length += lines[i].Length + 1;
            width = Math.Max(width, Columns(lines[i]));
        }

        var tokens = count == 0 || length - 1 > BitDiffViewer.MaxHighlightLength || string.IsNullOrWhiteSpace(language)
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

        return new(result, lines, endsWithNewline, starts, firstToken, tokens, [.. ranges], firstRange, width);
    }

    // The columns a line takes, its tabs going on to the next tab stop.
    private static int Columns(string line)
    {
        var columns = 0;
        foreach (var c in line)
        {
            columns = c == '\t' ? (columns / TabSize + 1) * TabSize : columns + 1;
        }
        return columns;
    }
}