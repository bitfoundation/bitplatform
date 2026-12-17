using System.Globalization;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI;

/// <summary>
/// BitDiffViewer shows how one text became another - side by side or inline, highlighted in the language of the text, with
/// the added, removed and changed lines marked and the changed words inside a changed line marked again.
/// </summary>
/// <remarks>
/// The comparison is <see cref="BitDiff.Compare"/>'s, made in .NET as the viewer renders, and so are the highlighting and
/// the rows. An interactive viewer virtualizes its lines (a <see cref="BitVirtualize{TItem}"/> of one row per line of the
/// comparison), so a long text draws only the rows in view - a prerendered one shows its first rows, and the rest as it
/// turns interactive and is scrolled; each row is one line high (<see cref="LineHeight"/>), and each side scrolls sideways
/// on its own, by the scroll bar under it. A viewer rendered by static SSR draws every row, with its long lines wrapped,
/// and needs no script to be read.
/// <br />
/// The viewer is read-only: it shows the texts, never takes typing. Added and removed lines are said in words to a screen
/// reader and drawn with a + or a - beside them, never by their color alone.
/// </remarks>
public partial class BitDiffViewer : BitComponentBase
{
    // A side longer than this is drawn plain: highlighting it would cost more than it is worth (BitCodeEditor's limit).
    internal const int MaxHighlightLength = 2_000_000;

    // The class each kind of token is drawn with, indexed by its kind (BitCodeHighlighter): the three letters BitCodeBlock
    // and BitCodeEditor use too, under the prefix of the viewer.
    private static readonly string?[] _tokenClasses =
    [
        null, "bit-dfv-kwd", "bit-dfv-typ", "bit-dfv-str", "bit-dfv-num", "bit-dfv-cmt", "bit-dfv-fnc", "bit-dfv-opr",
        "bit-dfv-pnc", "bit-dfv-prp", "bit-dfv-tag", "bit-dfv-atr", "bit-dfv-cst", "bit-dfv-ins", "bit-dfv-del",
        "bit-dfv-met", "bit-dfv-lab", "bit-dfv-vrb",
    ];

    // The comparison drawn and what it was made of.
    private BitDiffResult _result = BitDiff.Compare(null, null);
    private string? _comparedOriginal;
    private string? _comparedModified;
    private BitDiffWhitespace _comparedWhitespace;
    private bool _comparedIgnoreCase;
    private bool _compared;
    // A comparison not yet reported through OnChangesComputed, which is raised after the render that draws it.
    private BitDiffResult? _unreported;

    // The two sides as drawn: their lines, highlighting and changed words.
    private _BitDiffViewerSide _original = _BitDiffViewerSide.Empty;
    private _BitDiffViewerSide _modified = _BitDiffViewerSide.Empty;
    private string? _highlightedLanguage;

    // The rows of the comparison in the View they were laid out for.
    private List<_BitDiffViewerRow> _rows = [];
    private BitDiffView _rowsView;
    private BitDiffResult? _rowsResult;

    // The parts of the list the viewer styles: its rows.
    private BitVirtualizeClassStyles _listClasses = new() { Item = "bit-dfv-row" };
    private BitVirtualizeClassStyles? _listStyles;

    // Whether the viewer is rendered by static SSR, where every row is drawn and no script runs.
    private bool _static;
    // The setup of the script, which a dispose waits for: it may still be loading the script.
    private Task? _setup;
    // Whether the View changed since the last render: the scroll bars drawn for it start unscrolled.
    private bool _resyncScroll;
    private readonly Func<_BitDiffViewerRow, IReadOnlyDictionary<string, object>?> _rowAttributes;
    private readonly RenderFragment<_BitDiffViewerRow> _renderRow;



    public BitDiffViewer()
    {
        // Held in fields rather than created per render, so the list keeps being handed the same delegates.
        _rowAttributes = RowAttributes;
        _renderRow = row => builder => BuildRow(builder, row);
    }



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Custom CSS classes for different parts of the diff viewer.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitDiffViewerClassStyles? Classes { get; set; }

    /// <summary>
    /// What the viewer shows in place of the lines when both texts are empty, in place of <see cref="EmptyText"/>.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What the viewer says in place of the lines when both texts are empty.
    /// <br />
    /// The default value is <strong>null</strong>, which uses <see cref="BitStrings.NoItemsFound"/> of
    /// <see cref="BitStrings.Current"/>.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// Compares the texts with the case of their letters ignored: lines that differ only in it are unchanged.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    [Parameter] public bool IgnoreCase { get; set; }

    /// <summary>
    /// The language of the texts, which both sides are highlighted in: the names and aliases of BitCodeBlock and
    /// BitCodeEditor (csharp, js, ts, json, html, xml, razor, css, scss, sql, bash, powershell, python, go, rust, java,
    /// kotlin, yaml, toml, ini, diff). Unset or unknown, the texts are drawn plain.
    /// </summary>
    [Parameter] public string? Language { get; set; }

    /// <summary>
    /// The height of a line, in pixels: every row of the viewer is this high, which is what lets the list draw only the rows
    /// in view of a long comparison.
    /// <br />
    /// The default value is <strong>20</strong>.
    /// </summary>
    [Parameter, ResetStyleBuilder] public float LineHeight { get; set; } = 20f;

    /// <summary>
    /// Shows the line numbers of the texts beside their lines.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter, ResetClassBuilder, ResetStyleBuilder] public bool LineNumbers { get; set; } = true;

    /// <summary>
    /// The modified text: what the original became.
    /// </summary>
    [Parameter] public string? Modified { get; set; }

    /// <summary>
    /// The title of the modified text - a file name, a version - shown above its side, which also names it to a screen
    /// reader.
    /// </summary>
    [Parameter] public string? ModifiedTitle { get; set; }

    /// <summary>
    /// What the viewer says above the lines when the two texts are the same under the options.
    /// <br />
    /// The default value is <strong>null</strong>, which uses the NoChanges of the <see cref="Strings"/> ("No changes").
    /// </summary>
    [Parameter] public string? NoChangesText { get; set; }

    /// <summary>
    /// The callback raised after the viewer has drawn a new comparison - its texts or its options changed - with the
    /// comparison: its changes and the counts of the added and removed lines, for a summary of the app's own.
    /// </summary>
    [Parameter] public EventCallback<BitDiffResult> OnChangesComputed { get; set; }

    /// <summary>
    /// The original text: what the modified one is compared with.
    /// </summary>
    [Parameter] public string? Original { get; set; }

    /// <summary>
    /// The title of the original text - a file name, a version - shown above its side, which also names it to a screen
    /// reader.
    /// </summary>
    [Parameter] public string? OriginalTitle { get; set; }

    /// <summary>
    /// The words of the viewer, to translate or reword them. Without it, the English ones.
    /// </summary>
    [Parameter] public BitDiffViewerStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the diff viewer.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitDiffViewerClassStyles? Styles { get; set; }

    /// <summary>
    /// How the two texts are laid out: side by side, or inline in one column.
    /// <br />
    /// The default value is <see cref="BitDiffView.SideBySide"/>.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitDiffView View { get; set; }

    /// <summary>
    /// How the white space of the lines is compared: all of it (the default), or with the trailing white space, the changes
    /// in its amount, or all of it ignored, as git's --ignore-space-at-eol, -b and -w do. The text shown is never changed.
    /// </summary>
    [Parameter] public BitDiffWhitespace Whitespace { get; set; }



    // The comparison the viewer draws.
    internal BitDiffResult Result => _result;

    private BitDiffViewerStrings Words => Strings ?? BitDiffViewerStrings.Default;

    private float RowHeight => LineHeight >= 1 ? LineHeight : 1f;

    private bool BothEmpty => _result.OriginalLines.Count == 0 && _result.ModifiedLines.Count == 0;

    private string GridLabel => AriaLabel ?? string.Format(CultureInfo.CurrentCulture, Words.Comparison,
                                                           OriginalTitle ?? Words.Original, ModifiedTitle ?? Words.Modified);

    // The id of the grid, which the scroll bars name as what they scroll.
    private string GridId => $"{_Id}-grd";



    protected override string RootElementClass => "bit-dfv";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(View == BitDiffView.Inline ? "bit-dfv-inl" : "bit-dfv-sbs");

        parts.Add(LineNumbers is false, "bit-dfv-nln");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        parts.Add(FormattableString.Invariant($"--bit-dfv-lh:{RowHeight}px"));

        parts.Add(GutterWidth);
    }

    protected override void OnInitialized()
    {
        // Of the two renders that are not interactive, a static one has no render mode, and a prerender has the one of the
        // interactive render that follows it, which draws the rest of the rows.
        _static = IsStaticRender(_js) && AssignedRenderMode is null;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        Compare();

        Highlight();

        LayOutRows();

        _listClasses = new() { Item = Classes?.Row is { Length: > 0 } row ? $"bit-dfv-row {row}" : "bit-dfv-row" };
        _listStyles = Styles?.Row is { Length: > 0 } style ? new() { Item = style } : null;

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (_setup is null && IsDisposed is false)
        {
            _resyncScroll = false;
            _setup = _js.BitDiffViewerSetup(UniqueId, RootElement).AsTask();
            await _setup;
        }
        else if (_resyncScroll && _setup is not null && IsDisposed is false)
        {
            _resyncScroll = false;
            await _js.BitDiffViewerSync(UniqueId);
        }

        if (_unreported is { } result)
        {
            _unreported = null;
            await OnChangesComputed.InvokeAsync(result);
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        if (_setup is { } setup)
        {
            try
            {
                // A setup still loading the script when the viewer goes is waited for: a dispose sent before it ran would
                // find nothing to undo, and the listeners it then added would keep the detached root.
                await setup;
                await _js.BitDiffViewerDispose(UniqueId);
            }
            catch (JSDisconnectedException) { } // the circuit is gone along with the listeners
            catch (OperationCanceledException) { } // the renderer is being torn down along with the component
            catch (ObjectDisposedException) { } // the JS runtime of a WebAssembly host may go first
            catch (JSException) { } // the setup failed, where its failure was reported, and left nothing to undo
        }

        await base.DisposeAsync(disposing);
    }



    // Compares the texts again only when they or the options changed: a viewer re-rendered by its parent keeps its
    // comparison.
    private void Compare()
    {
        if (_compared &&
            string.Equals(_comparedOriginal, Original, StringComparison.Ordinal) &&
            string.Equals(_comparedModified, Modified, StringComparison.Ordinal) &&
            _comparedWhitespace == Whitespace &&
            _comparedIgnoreCase == IgnoreCase) return;

        _compared = true;
        _comparedOriginal = Original;
        _comparedModified = Modified;
        _comparedWhitespace = Whitespace;
        _comparedIgnoreCase = IgnoreCase;

        _result = BitDiff.Compare(Original, Modified, new BitDiffOptions { Whitespace = Whitespace, IgnoreCase = IgnoreCase });
        _unreported = _result;

        // The gutter is as wide as the longest line number of either text.
        ClassBuilder.Reset();
        StyleBuilder.Reset();
    }

    // Each side is highlighted whole, once per comparison and language, so a comment opened on one line still colors the
    // lines after it; the spans are then cut at the line ends as the rows are drawn.
    private void Highlight()
    {
        if (ReferenceEquals(_original.Result, _result) && string.Equals(_highlightedLanguage, Language, StringComparison.Ordinal)) return;

        _highlightedLanguage = Language;
        _original = _BitDiffViewerSide.Create(_result, _result.OriginalLines, _result.OriginalEndsWithNewline, Language, original: true);
        _modified = _BitDiffViewerSide.Create(_result, _result.ModifiedLines, _result.ModifiedEndsWithNewline, Language, original: false);
    }

    // One row per line of the comparison. Side by side, a change's lines are paired, a removed line opposite an added one,
    // and the lines one side has more of are opposite fillers; inline, a change's removed lines come before its added ones.
    private void LayOutRows()
    {
        if (ReferenceEquals(_rowsResult, _result) && _rowsView == View) return;

        // The bars of the new View start unscrolled, so the offsets the script set for the old ones are taken back after
        // the render that draws them.
        if (_rowsResult is not null && _rowsView != View) _resyncScroll = true;

        _rowsResult = _result;
        _rowsView = View;

        var inline = View == BitDiffView.Inline;
        var rows = new List<_BitDiffViewerRow>(Math.Max(_result.OriginalLines.Count, _result.ModifiedLines.Count) + _result.AddedLines);
        int o = 0, m = 0;

        void Unchanged(int until)
        {
            while (o < until)
            {
                rows.Add(new(rows.Count, _BitDiffViewerRowKind.Unchanged, o++, m++, -1));
            }
        }

        var changes = _result.Changes;
        for (var c = 0; c < changes.Count; c++)
        {
            var change = changes[c];
            Unchanged(change.OriginalStart);

            if (inline)
            {
                for (var k = 0; k < change.OriginalCount; k++)
                {
                    rows.Add(new(rows.Count, _BitDiffViewerRowKind.Removed, o + k, -1, c));
                }

                for (var k = 0; k < change.ModifiedCount; k++)
                {
                    rows.Add(new(rows.Count, _BitDiffViewerRowKind.Added, -1, m + k, c));
                }
            }
            else
            {
                var pairs = Math.Min(change.OriginalCount, change.ModifiedCount);
                for (var k = 0; k < Math.Max(change.OriginalCount, change.ModifiedCount); k++)
                {
                    var kind = k < pairs ? _BitDiffViewerRowKind.Changed
                             : change.OriginalCount > change.ModifiedCount ? _BitDiffViewerRowKind.Removed
                             : _BitDiffViewerRowKind.Added;

                    rows.Add(new(rows.Count, kind,
                                 k < change.OriginalCount ? o + k : -1,
                                 k < change.ModifiedCount ? m + k : -1,
                                 c));
                }
            }

            o = change.OriginalStart + change.OriginalCount;
            m = change.ModifiedStart + change.ModifiedCount;
        }

        Unchanged(_result.OriginalLines.Count);

        _rows = rows;
    }

    // A row's place among all the rows, which a screen reader needs where only some of them are drawn.
    private static IReadOnlyDictionary<string, object>? RowAttributes(_BitDiffViewerRow row) =>
        new Dictionary<string, object>(1) { ["aria-rowindex"] = (row.Index + 1).ToString(CultureInfo.InvariantCulture) };

    // How far a side's scroll bar scrolls, in columns: its longest line, or its last one and the note of its missing final
    // line break after it, whichever is wider. The note is drawn in a smaller font, so a column per letter is room enough.
    private int ScrollColumns(_BitDiffViewerSide side) =>
        side.NotesNoNewline ? Math.Max(side.Width, side.LastWidth + 1 + Words.NoNewline.Length) : side.Width;

    private string ScrollLabel(string side) => string.Format(CultureInfo.CurrentCulture, Words.ScrollSideways, side);

    // The width of the line numbers: as many digits as the longest number of either text, and none without them.
    private string GutterWidth
    {
        get
        {
            if (LineNumbers is false) return "--bit-dfv-gw:0ch";

            var max = Math.Max(_result.OriginalLines.Count, _result.ModifiedLines.Count);
            var digits = Math.Max(1, (int)Math.Floor(Math.Log10(Math.Max(1, max))) + 1);
            return FormattableString.Invariant($"--bit-dfv-gw:{digits}ch");
        }
    }

    private void BuildRow(RenderTreeBuilder builder, _BitDiffViewerRow row)
    {
        if (View == BitDiffView.Inline)
        {
            var side = row.Kind == _BitDiffViewerRowKind.Removed ? _original : _modified;
            var line = row.Kind == _BitDiffViewerRowKind.Removed ? row.Original : row.Modified;
            var state = row.Kind switch
            {
                _BitDiffViewerRowKind.Removed => "bit-dfv-rem",
                _BitDiffViewerRowKind.Added => "bit-dfv-add",
                _ => null
            };

            BuildNumber(builder, "bit-dfv-ono", row.Original, null, null, state);
            BuildNumber(builder, "bit-dfv-nno", row.Modified, Marker(row.Kind, original: row.Kind == _BitDiffViewerRowKind.Removed),
                        Spoken(row.Kind, original: row.Kind == _BitDiffViewerRowKind.Removed), state);
            BuildText(builder, "bit-dfv-txt", "i", side, line, state, inserted: row.Kind == _BitDiffViewerRowKind.Added);
            return;
        }

        var oldState = row.Original < 0 ? "bit-dfv-fil" : row.Kind == _BitDiffViewerRowKind.Unchanged ? null : "bit-dfv-rem";
        var newState = row.Modified < 0 ? "bit-dfv-fil" : row.Kind == _BitDiffViewerRowKind.Unchanged ? null : "bit-dfv-add";

        BuildNumber(builder, "bit-dfv-ono", row.Original, row.Original < 0 ? null : Marker(row.Kind, original: true),
                    row.Original < 0 ? null : Spoken(row.Kind, original: true), oldState);
        BuildText(builder, "bit-dfv-old", "o", _original, row.Original, oldState, inserted: false);
        // An unchanged line is said once, before its original side.
        BuildNumber(builder, "bit-dfv-nno", row.Modified,
                    row.Modified < 0 || row.Kind == _BitDiffViewerRowKind.Unchanged ? null : Marker(row.Kind, original: false),
                    row.Modified < 0 || row.Kind == _BitDiffViewerRowKind.Unchanged ? null : Spoken(row.Kind, original: false), newState);
        BuildText(builder, "bit-dfv-new", "n", _modified, row.Modified, newState, inserted: true);
    }

    // The + or - drawn beside a changed line, so a change is never told by its color alone.
    private static string? Marker(_BitDiffViewerRowKind kind, bool original) => kind switch
    {
        _BitDiffViewerRowKind.Unchanged => null,
        _BitDiffViewerRowKind.Removed => "-",
        _BitDiffViewerRowKind.Added => "+",
        _ => original ? "-" : "+"
    };

    private string Spoken(_BitDiffViewerRowKind kind, bool original) => kind switch
    {
        _BitDiffViewerRowKind.Unchanged => Words.Unchanged,
        _BitDiffViewerRowKind.Removed => Words.Removed,
        _BitDiffViewerRowKind.Added => Words.Added,
        _ => original ? Words.Removed : Words.Added
    };

    // A cell of a line number, with the marker and the words a screen reader hears for the line after it.
    private void BuildNumber(RenderTreeBuilder builder, string cellClass, int line, string? marker, string? spoken, string? state)
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "role", "gridcell");
        builder.AddAttribute(2, "style", Styles?.LineNumber);
        builder.AddAttribute(3, "class", Join("bit-dfv-lnc", cellClass, state, Classes?.LineNumber));

        if (spoken is not null)
        {
            builder.OpenElement(4, "span");
            builder.AddAttribute(5, "class", "bit-dfv-srt");
            builder.AddContent(6, spoken);
            builder.CloseElement();
        }

        if (LineNumbers && line >= 0)
        {
            builder.OpenElement(7, "span");
            builder.AddAttribute(8, "class", "bit-dfv-lno");
            builder.AddContent(9, line + 1);
            builder.CloseElement();
        }

        if (marker is not null)
        {
            builder.OpenElement(10, "span");
            builder.AddAttribute(11, "class", "bit-dfv-mrk");
            builder.AddAttribute(12, "aria-hidden", "true");
            builder.AddContent(13, marker);
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    // A cell of a line's text: its highlighted spans, cut at the changed words, which are marked as inserted or deleted.
    private void BuildText(RenderTreeBuilder builder, string cellClass, string scrollSide, _BitDiffViewerSide side, int line, string? state, bool inserted)
    {
        builder.OpenElement(20, "div");
        builder.AddAttribute(21, "role", "gridcell");
        builder.AddAttribute(22, "style", Styles?.Text);
        builder.AddAttribute(23, "class", Join("bit-dfv-cel", cellClass, state, Classes?.Text));
        builder.AddAttribute(24, "data-bit-dfv-side", scrollSide);

        if (line >= 0)
        {
            builder.OpenElement(25, "span");
            builder.AddAttribute(26, "class", "bit-dfv-cod");
            BuildCode(builder, side, line, inserted);

            // The last line of a text with no line break at its end, where that line changed, says so: it is what tells a
            // line that differs only by the break from one that does not.
            if (state is "bit-dfv-rem" or "bit-dfv-add" && line == side.Lines.Count - 1 && side.EndsWithNewline is false)
            {
                builder.OpenElement(27, "span");
                builder.AddAttribute(28, "class", "bit-dfv-eof");
                builder.AddContent(29, Words.NoNewline);
                builder.CloseElement();
            }

            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private static void BuildCode(RenderTreeBuilder builder, _BitDiffViewerSide side, int line, bool inserted)
    {
        var text = side.Lines[line];
        var next = side.FirstToken[line];
        var position = 0;

        for (var r = side.FirstRange[line]; r < side.FirstRange[line + 1]; r++)
        {
            var range = side.Ranges[r];
            var from = Math.Clamp(range.Start, position, text.Length);
            var to = Math.Clamp(range.Start + range.Length, from, text.Length);
            if (to <= from) continue;

            if (from > position)
            {
                BuildTokens(builder, side, line, position, from, ref next);
            }

            builder.OpenElement(30, inserted ? "ins" : "del");
            builder.AddAttribute(31, "class", "bit-dfv-wrd");
            BuildTokens(builder, side, line, from, to, ref next);
            builder.CloseElement();

            position = to;
        }

        if (position < text.Length)
        {
            BuildTokens(builder, side, line, position, text.Length, ref next);
        }
    }

    // Draws the line's text from from to to: the highlighted spans that fall in it, cut at its edges, and the plain text
    // between them. next is the first span not yet drawn in full.
    private static void BuildTokens(RenderTreeBuilder builder, _BitDiffViewerSide side, int line, int from, int to, ref int next)
    {
        var text = side.Lines[line];
        var start = side.Starts[line];
        var tokens = side.Tokens;
        var position = from;

        while (next < tokens.Count && tokens[next].Start < start + to)
        {
            var token = tokens[next];
            var tokenFrom = Math.Max(token.Start - start, position);
            var tokenTo = Math.Min(token.End - start, to);

            if (tokenFrom > position)
            {
                builder.AddContent(40, text[position..tokenFrom]);
            }

            if (tokenTo > tokenFrom)
            {
                builder.OpenElement(41, "span");
                builder.AddAttribute(42, "class", _tokenClasses[token.Kind]);
                builder.AddContent(43, text[tokenFrom..tokenTo]);
                builder.CloseElement();

                position = tokenTo;
            }

            // A span running past the end of the range goes on in the next one.
            if (token.End - start > to) break;

            next++;
        }

        if (position < to)
        {
            builder.AddContent(44, text[position..to]);
        }
    }

    private static string Join(string a, string b, string? c, string? d)
    {
        var classes = string.IsNullOrEmpty(c) ? $"{a} {b}" : $"{a} {b} {c}";
        return string.IsNullOrEmpty(d) ? classes : $"{classes} {d}";
    }
}