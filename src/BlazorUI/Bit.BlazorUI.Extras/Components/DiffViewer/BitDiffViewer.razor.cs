using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI;

/// <summary>
/// BitDiffViewer shows how one text became another - side by side or inline, highlighted in the language of the text, with
/// the added, removed and changed lines marked and the changed words inside a changed line marked again.
/// </summary>
/// <remarks>
/// The comparison is <see cref="BitDiff.Compare"/>'s, made in .NET, and so are the highlighting and the rows. Two long
/// texts (over 100,000 characters together) are compared and highlighted away from the render by an interactive viewer -
/// on a thread of the pool on a server or in a Hybrid app, in slices the browser paints between on WebAssembly - which says
/// "Comparing..." meanwhile, and keeps drawing the comparison before; newer texts cancel the comparison of older ones. On
/// WebAssembly the comparison is drawn with only its first lines highlighted, and the lines after them get their colors as
/// they are found, in slices of a few milliseconds.
/// An interactive viewer virtualizes its lines (a <see cref="BitVirtualize{TItem}"/> of one row per line of the
/// comparison), so a long text draws only the rows in view - a prerendered one shows its first rows, and the rest as it
/// turns interactive and is scrolled; each row is one line high (<see cref="LineHeight"/>), and each side scrolls sideways
/// on its own, by the scroll bar under it, unless <see cref="WordWrap"/> wraps the lines. A viewer rendered by static SSR
/// draws every row, with its long lines wrapped, and needs no script to be read.
/// <br />
/// The viewer is read-only: it shows the texts, never takes typing. Added and removed lines are said in words to a screen
/// reader and drawn with a + or a - beside them, never by their color alone.
/// </remarks>
public partial class BitDiffViewer : BitComponentBase
{
    // The default of MaxHighlightLength: BitCodeEditor's limit.
    internal const int DefaultMaxHighlightLength = 2_000_000;

    // The length of the two texts together past which an interactive viewer compares and highlights them away from the
    // render (about 2,500 lines of 40 characters): below it, the work takes a few milliseconds even on WebAssembly.
    internal const int AwayLength = 100_000;

    // On WebAssembly, the lines of each side highlighted with the comparison, so its top is drawn in color (rows of later
    // lines, as folded runs may bring up, get theirs a little after), and the most characters of them, which only very long
    // lines have more of; how long each slice of the rest of the highlighting runs after it is drawn; how long after a
    // redraw the next one waits while only some of the lines drawn without their colors have them, as each draws every row
    // in view again; and how long the slices wait after a step to a change, a fold opened or a row focused, so they don't
    // hold up what the user asked for - but no longer than the limit in all, so a user stepping on and on gets the colors
    // too.
    private const int FirstScreenLines = 100;
    private const int FirstScreenLength = 20_000;
    private static readonly TimeSpan WorkSlice = TimeSpan.FromMilliseconds(8);
    private static readonly TimeSpan PartialRedrawPause = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan WorkPauseAfterAction = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan WorkPauseLimit = TimeSpan.FromSeconds(1);

    // How many of a fold's lines a step down or up shows; a fold hiding no more than this shows them all at once.
    internal const int ExpandStep = 20;

    // The fewest lines a fold hides: one row standing for one line would hide nothing.
    private const int MinFoldedLines = 2;

    // The class each kind of token is drawn with, indexed by its kind (BitCodeHighlighter): the three letters BitCodeBlock
    // and BitCodeEditor use too, under the prefix of the viewer.
    private static readonly string?[] _tokenClasses =
    [
        null, "bit-dfv-kwd", "bit-dfv-typ", "bit-dfv-str", "bit-dfv-num", "bit-dfv-cmt", "bit-dfv-fnc", "bit-dfv-opr",
        "bit-dfv-pnc", "bit-dfv-prp", "bit-dfv-tag", "bit-dfv-atr", "bit-dfv-cst", "bit-dfv-ins", "bit-dfv-del",
        "bit-dfv-met", "bit-dfv-lab", "bit-dfv-vrb",
    ];

    // The comparison drawn and the texts it was made of.
    private BitDiffResult _result = BitDiff.Compare(null, null);
    private string? _comparedOriginal;
    private string? _comparedModified;
    // What the latest comparison was asked for: its texts and options. A comparison made away from the render may still be
    // making it, while the one drawn is older.
    private string? _requestedOriginal;
    private string? _requestedModified;
    private BitDiffWhitespace _requestedWhitespace;
    private bool _requestedIgnoreCase;
    private long _requestedMaxCost;
    private bool _requested;
    // A comparison not yet reported through OnChangesComputed, which is raised after the render that draws it.
    private BitDiffResult? _unreported;

    // The two sides as drawn: their lines, highlighting and changed words.
    private _BitDiffViewerSide _original = _BitDiffViewerSide.Empty;
    private _BitDiffViewerSide _modified = _BitDiffViewerSide.Empty;
    private string? _highlightedLanguage;
    private int _highlightedMax;

    // The work done away from the render for long texts - a comparison and the highlighting of its sides, or the
    // highlighting alone - which newer work cancels, whether it compares, the language and the limit it highlights with,
    // and the signal that its comparison is drawn (or that it ended before), which the highlighting after it doesn't hold
    // up; none while null.
    private CancellationTokenSource? _away;
    private bool _awayCompares;
    private string? _awayLanguage;
    private int _awayMax;
    private TaskCompletionSource? _awayDrawn;

    // When the user last stepped to a change, opened a fold or focused a row (a Stopwatch timestamp).
    private long _lastAction;

    // The rows of the comparison in the View and the folding they were laid out for, the folds among them, and the first
    // row of each change.
    private List<_BitDiffViewerRow> _rows = [];
    private List<_BitDiffViewerFold> _folds = [];
    private int[] _changeRows = [];
    private BitDiffView _rowsView;
    private BitDiffResult? _rowsResult;
    private bool _rowsCollapse;
    private int _rowsContext;
    // Set when a fold was opened, which lays the rows out again for the same comparison and options.
    private bool _rowsStale;

    // The unchanged lines a fold was opened on, as stretches of the original's lines from Start up to End, sorted and apart.
    // Kept by line rather than by run, so they stay shown where an action merges two runs into one or moves a run. A new
    // comparison folds them all again.
    private readonly List<(int Start, int End)> _revealed = [];

    // The row the user is on - where the focus went in the grid last, or where the last move to a change landed - which the
    // next move to a change starts from; -1 for none yet.
    private int _currentRow = -1;
    // The row a move or an opened fold sent the focus to, until the script says the focus got there (or anywhere else):
    // a key pressed meanwhile was pressed on the row the focus is leaving, so it goes on from the current row instead.
    private int _focusPending = -1;
    // A row to make the grid's current one once the render that draws it has been made (an opened fold, an action), and
    // whether the focus goes to it.
    private int _pendingActivation = -1;
    private bool _pendingActivationFocus;
    // Set by an action on a change, for the comparison of the texts it makes (Original, Modified): the original's line from
    // which the lines shown of the folded runs move, and by how many lines (a take changes the original's lines; a revert
    // moves none). The lines shown are kept for that comparison alone: other texts - the app's own, handed in meanwhile -
    // fold every run again, as any new comparison does.
    private (int From, int Delta, string? Original, string? Modified)? _shownShift;
    // Set while an action hands its text out and the texts are compared again: a second one meanwhile would be built from
    // the text the first one is changing, and undo it.
    private bool _acting;
    // What the live region says, and which of two spellings of it was said last: the same words twice in a row are said
    // again only when they differ, so every other announcement ends in a no-break space.
    private string? _announcement;
    private bool _announcedAlt;

    // The parts of the list the viewer styles: its rows.
    private BitVirtualizeClassStyles _listClasses = new() { Item = "bit-dfv-row" };
    private BitVirtualizeClassStyles? _listStyles;

    // Whether the viewer is rendered by static SSR, where every row is drawn and no script runs; and whether it is
    // interactive, which a prerender is not either: only an interactive viewer works away from the render, as a render
    // that is not would be sent before the work is done.
    private bool _static;
    private bool _interactive;
    // Whether the lines wrapped in the last render, whose scroll bars a switch adds or takes away.
    private bool _drawnWrap;
    // The setup of the script, which a dispose waits for: it may still be loading the script.
    private Task? _setup;
    private DotNetObjectReference<BitDiffViewer>? _dotnetObj;
    private BitVirtualize<_BitDiffViewerRow>? _list;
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
    /// The default values of the parameters of the diff viewer, cascaded through a <see cref="BitParams"/>. A value set
    /// on the diff viewer itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitDiffViewerParams.ParamName)]
    public BitDiffViewerParams? CascadingParameters { get; set; }



    /// <summary>
    /// What the user can do with each change, from the buttons on its first row: revert it (the modified text takes the
    /// original's lines back) and take it (the original text takes the modified's lines). The new text goes out through
    /// <see cref="ModifiedChanged"/> or <see cref="OriginalChanged"/>, and the texts are compared again. A button is shown
    /// for a side the app binds (<c>@bind-Modified</c> for Revert, <c>@bind-Original</c> for Take), or leaves unset; a side
    /// handed one way stays as it is given. Disabled, the buttons are drawn disabled; rendered by static SSR, there are none.
    /// <br />
    /// The default value is <see cref="BitDiffActions.None"/>.
    /// </summary>
    [Parameter] public BitDiffActions Actions { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the diff viewer.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitDiffViewerClassStyles? Classes { get; set; }

    /// <summary>
    /// Folds the runs of unchanged lines away: a run is cut to the <see cref="ContextLines"/> next to the changes around it,
    /// and one row stands for the rest ("42 unchanged lines"), which shows them again on a click or Enter - all of them, or
    /// 20 more at a time down from the lines above it or up from the lines below it. A viewer rendered by static SSR, where
    /// nothing could show them again, folds nothing.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    [Parameter] public bool CollapseUnchanged { get; set; }

    /// <summary>
    /// How many unchanged lines stay in view next to each change while <see cref="CollapseUnchanged"/> folds the rest.
    /// <br />
    /// The default value is <strong>3</strong>.
    /// </summary>
    [Parameter] public int ContextLines { get; set; } = 3;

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
    /// How much work the comparison of the lines may do before it settles for a simpler answer (the MaxCost of
    /// <see cref="BitDiffOptions"/>): two long texts with little in common cost the most, and past the limit the rest of
    /// them is shown as one changed block, with a notice saying so. Zero or less sets no limit.
    /// <br />
    /// The default value is <see cref="BitDiffOptions.DefaultMaxCost"/>, sized for a WebAssembly client; a viewer on a
    /// server compares long texts away from the render, and can afford more.
    /// </summary>
    [Parameter] public long MaxCost { get; set; } = BitDiffOptions.DefaultMaxCost;

    /// <summary>
    /// The longest text, in characters, that is highlighted: a longer side is drawn as plain text, which keeps a very large
    /// comparison quick to draw. Zero or less highlights a text of any length.
    /// <br />
    /// The default value is <strong>2,000,000</strong>.
    /// </summary>
    [Parameter] public int MaxHighlightLength { get; set; } = DefaultMaxHighlightLength;

    /// <summary>
    /// The modified text: what the original became. Bind it (<c>@bind-Modified</c>) for the Revert of
    /// <see cref="Actions"/>, which changes it.
    /// </summary>
    [Parameter, TwoWayBound] public string? Modified { get; set; }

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
    /// comparison: its changes and the counts of the added and removed lines, for a summary of the app's own. On
    /// WebAssembly, the lines of long texts past the first ones may still get their colors after it.
    /// </summary>
    [Parameter] public EventCallback<BitDiffResult> OnChangesComputed { get; set; }

    /// <summary>
    /// The original text: what the modified one is compared with. Bind it (<c>@bind-Original</c>) for the Take of
    /// <see cref="Actions"/>, which changes it.
    /// </summary>
    [Parameter, TwoWayBound] public string? Original { get; set; }

    /// <summary>
    /// The title of the original text - a file name, a version - shown above its side, which also names it to a screen
    /// reader.
    /// </summary>
    [Parameter] public string? OriginalTitle { get; set; }

    /// <summary>
    /// Shows the summary above the lines: how many changes there are and how many lines were added and removed, and the
    /// buttons that go to the previous and the next change (as Shift+F7 and F7 do).
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ShowSummary { get; set; } = true;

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

    /// <summary>
    /// Wraps the long lines at the edge of their side rather than scrolling the side sideways: a row is then as high as the
    /// longer of its two lines, and the list measures its rows as they are drawn.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool WordWrap { get; set; }



    /// <summary>
    /// Goes to the next change after the row the user is on (the first one when there is none yet, and from the last on to
    /// the first): scrolls it into view, makes its first row the grid's current one and announces it to screen readers, as
    /// F7 does. The focus stays where it is.
    /// </summary>
    public Task GoToNextChangeAsync() => GoToChangeAsync(next: true, fromRow: -1, focus: false);

    /// <summary>
    /// Goes to the previous change before the row the user is on (the last one when there is none yet, and from the first
    /// back to the last), as Shift+F7 does. The focus stays where it is.
    /// </summary>
    public Task GoToPreviousChangeAsync() => GoToChangeAsync(next: false, fromRow: -1, focus: false);

    /// <summary>
    /// The text of a change's lines on one side - the original's (<paramref name="original"/>) or the modified's - with
    /// the line breaks between them as they are written and none after the last; empty for a side the change has no lines
    /// of. <see langword="null"/> when there is no such change.
    /// </summary>
    /// <param name="change">The index of the change in the Changes of the comparison, from 0.</param>
    /// <param name="original">The original's lines rather than the modified's.</param>
    public string? GetChangeText(int change, bool original = false)
    {
        if (change < 0 || change >= _result.Changes.Count) return null;

        var c = _result.Changes[change];

        return original ? _BitDiffViewerEdit.Text(_comparedOriginal, c.OriginalStart, c.OriginalCount)
                        : _BitDiffViewerEdit.Text(_comparedModified, c.ModifiedStart, c.ModifiedCount);
    }

    /// <summary>
    /// Reverts a change, as its Revert button does: the modified text takes the original's lines back, goes out through
    /// <see cref="ModifiedChanged"/>, and the texts are compared again. It works whatever <see cref="Actions"/> allows,
    /// and the focus stays where it is. Returns whether the text changed: not for an index with no change, nor for a
    /// Modified handed one way (with no ModifiedChanged), nor while another action is still handing its text out, which
    /// would be undone by one built from the text before it, nor while long texts are still being compared. A text handed out stays changed, and counts, even when the
    /// viewer is gone before it could compare the texts again.
    /// </summary>
    /// <param name="change">The index of the change in the Changes of the comparison, from 0.</param>
    public Task<bool> RevertChangeAsync(int change) => ActAsync(_result, change, revert: true, focus: false);

    /// <summary>
    /// Takes a change, as its Take button does: the original text takes the modified's lines, goes out through
    /// <see cref="OriginalChanged"/>, and the texts are compared again. It works whatever <see cref="Actions"/> allows,
    /// and the focus stays where it is. Returns whether the text changed: not for an index with no change, nor for an
    /// Original handed one way (with no OriginalChanged), nor while another action is still handing its text out, which
    /// would be undone by one built from the text before it, nor while long texts are still being compared. A text handed out stays changed, and counts, even when the
    /// viewer is gone before it could compare the texts again.
    /// </summary>
    /// <param name="change">The index of the change in the Changes of the comparison, from 0.</param>
    public Task<bool> TakeChangeAsync(int change) => ActAsync(_result, change, revert: false, focus: false);



    /// <summary>F7 (next) or Shift+F7, pressed on the row (-1 for none) and with the focus in the grid or not.</summary>
    [JSInvokable("GoToChange")]
    public Task _GoToChange(bool next, int row, bool focus)
    {
        if (IsDisposing) return Task.CompletedTask;

        return GoToChangeAsync(next, row, focus);
    }

    /// <summary>Enter on the row of a fold, which shows all its lines.</summary>
    [JSInvokable("Expand")]
    public void _Expand(int row)
    {
        if (IsDisposing) return;

        for (var i = 0; i < _folds.Count; i++)
        {
            if (_folds[i].Row != row) continue;

            Expand(i, _BitDiffViewerExpansion.All);
            return;
        }
    }

    /// <summary>The focus moved to the row: the next move to a change starts from there.</summary>
    [JSInvokable("RowFocused")]
    public void _RowFocused(int row)
    {
        if (IsDisposing) return;

        _lastAction = Stopwatch.GetTimestamp();
        _focusPending = -1;

        if (row >= 0 && row < _rows.Count)
        {
            _currentRow = row;
        }
    }



    // The comparison the viewer draws.
    internal BitDiffResult Result => _result;

    // The live region's last words, for the tests.
    internal string? Announcement => _announcement?.TrimEnd(' ');

    private BitDiffViewerStrings Words => Strings ?? BitDiffViewerStrings.Default;

    private float RowHeight => LineHeight >= 1 ? LineHeight : 1f;

    private bool BothEmpty => _result.OriginalLines.Count == 0 && _result.ModifiedLines.Count == 0;

    // Whether newer texts are being compared away from the render: the comparison drawn meanwhile is the one before them.
    private bool Comparing => _away is not null && _awayCompares;

    private string GridLabel => AriaLabel ?? string.Format(CultureInfo.CurrentCulture, Words.Comparison,
                                                           OriginalTitle ?? Words.Original, ModifiedTitle ?? Words.Modified);

    // The id of the grid, which the scroll bars name as what they scroll.
    private string GridId => $"{_Id}-grd";

    // The id of what describes the grid: the summary, and the keys of the changes where they work.
    private string DescriptionId => $"{_Id}-dsc";

    private string ChangeCountText => _result.Changes.Count == 1 ? Words.OneChange : Format(Words.ChangeCount, _result.Changes.Count);

    private string LineCountsText => Format(Words.LineCounts, _result.AddedLines, _result.RemovedLines);

    private string Description
    {
        get
        {
            if (Comparing) return Words.Comparing;

            if (_result.Identical) return NoChangesText ?? Words.NoChanges;

            var summary = $"{ChangeCountText}, {LineCountsText}.";
            return _static ? summary : $"{summary} {Words.KeysHint}";
        }
    }



    protected override string RootElementClass => "bit-dfv";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(View == BitDiffView.Inline ? "bit-dfv-inl" : "bit-dfv-sbs");

        parts.Add(LineNumbers is false, "bit-dfv-nln");

        parts.Add(WordWrap, "bit-dfv-wrp");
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
        var notInteractive = IsStaticRender(_js);
        _static = notInteractive && AssignedRenderMode is null;
        _interactive = notInteractive is false;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        // Before anything below reads the parameters a BitParams may fill in.
        CascadingParameters?.UpdateParameters(this);

        Compare();

        Highlight();

        LayOutRows();

        // The bars of the side scroll come and go with the wrapping: the offsets the script set for the old ones are taken
        // back after the render that draws the new ones (or none).
        if (_drawnWrap != WordWrap)
        {
            _drawnWrap = WordWrap;
            _resyncScroll = true;
        }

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
            _dotnetObj ??= DotNetObjectReference.Create(this);
            _setup = _js.BitDiffViewerSetup(UniqueId, RootElement, _dotnetObj).AsTask();
            await _setup;
        }
        else if (_resyncScroll && _setup is not null && IsDisposed is false)
        {
            _resyncScroll = false;
            await _js.BitDiffViewerSync(UniqueId);
        }

        // A fold just opened: its first line shown (or what is left of it) becomes the current row once the list has the
        // new rows, which this render handed it.
        if (_pendingActivation >= 0 && _list is not null && IsDisposed is false)
        {
            var row = _pendingActivation;
            _pendingActivation = -1;
            await _list.ActivateIndexAsync(row, _pendingActivationFocus);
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

        // Nothing is left to draw the work done away from the render in.
        CancelAway();

        // The script's listeners still call back through the reference until they are removed.
        await _dotnetObj.DisposeAfterAsync(async () =>
        {
            if (_setup is not { } setup) return;

            try
            {
                // A setup still loading the script when the viewer goes is waited for: a dispose sent before it ran would
                // find nothing to undo, and the listeners it then added would keep the detached root.
                await setup;
                await _js.BitDiffViewerDispose(UniqueId);
            }
            catch (JSException) { } // the setup failed, where its failure was reported, and left nothing to undo
        });

        await base.DisposeAsync(disposing);
    }



    // Compares the texts again only when they or the options changed: a viewer re-rendered by its parent keeps its
    // comparison. Long texts are compared away from the render by an interactive viewer, which draws the comparison before
    // them until it is done; newer texts cancel it.
    private void Compare()
    {
        var maxCost = MaxCost;
        if (_requested &&
            string.Equals(_requestedOriginal, Original, StringComparison.Ordinal) &&
            string.Equals(_requestedModified, Modified, StringComparison.Ordinal) &&
            _requestedWhitespace == Whitespace &&
            _requestedIgnoreCase == IgnoreCase &&
            _requestedMaxCost == maxCost) return;

        _requested = true;
        _requestedOriginal = Original;
        _requestedModified = Modified;
        _requestedWhitespace = Whitespace;
        _requestedIgnoreCase = IgnoreCase;
        _requestedMaxCost = maxCost;

        // Whatever is still being done for older texts would be drawn over these.
        CancelAway();

        var options = new BitDiffOptions { Whitespace = Whitespace, IgnoreCase = IgnoreCase, MaxCost = maxCost };

        if (IsLong(Original, Modified))
        {
            StartAway(compare: true, Original, Modified, options);
            return;
        }

        Draw(BitDiff.Compare(Original, Modified, options), Original, Modified);
    }

    // The comparison to draw, and the texts it was made of.
    private void Draw(BitDiffResult result, string? original, string? modified)
    {
        _result = result;
        _comparedOriginal = original;
        _comparedModified = modified;
        _unreported = result;

        // A move to a change asked for meanwhile said they were still being compared, which is over.
        if (Announcement == Words.Comparing) _announcement = null;

        // The gutter is as wide as the longest line number of either text.
        ClassBuilder.Reset();
        StyleBuilder.Reset();
    }

    // Each side is highlighted whole, once per comparison, language and limit, so a comment opened on one line still colors
    // the lines after it; the spans are then cut at the line ends as the rows are drawn. Long texts are highlighted away
    // from the render by an interactive viewer, which draws them as they were meanwhile; a comparison under way highlights
    // what it compares, and highlights it again if the language or the limit changed before it was drawn.
    private void Highlight()
    {
        var max = MaxHighlightLength;
        if (_away is not null)
        {
            if (_awayCompares || (string.Equals(_awayLanguage, Language, StringComparison.Ordinal) && _awayMax == max)) return;

            // What is left of the work is highlighting for an older language or limit.
            CancelAway();
        }

        if (ReferenceEquals(_original.Result, _result) && _original.Pending is false && _modified.Pending is false && string.Equals(_highlightedLanguage, Language, StringComparison.Ordinal) &&
            _highlightedMax == max) return;

        if (IsLong(_comparedOriginal, _comparedModified))
        {
            StartAway(compare: false, _comparedOriginal, _comparedModified, null);
            return;
        }

        _highlightedLanguage = Language;
        _highlightedMax = max;
        _original = _BitDiffViewerSide.Create(_result, _result.OriginalLines, _result.OriginalEndsWithNewline, Language, max, original: true, text: _comparedOriginal);
        _modified = _BitDiffViewerSide.Create(_result, _result.ModifiedLines, _result.ModifiedEndsWithNewline, Language, max, original: false, text: _comparedModified);
    }

    // Whether the texts are long enough to be worked on away from the render, which only an interactive viewer does.
    private bool IsLong(string? original, string? modified) =>
        _interactive && (long)(original?.Length ?? 0) + (modified?.Length ?? 0) > AwayLength;

    private void StartAway(bool compare, string? original, string? modified, BitDiffOptions? options)
    {
        var cts = new CancellationTokenSource();
        // Its continuations run inline, so an action ends in the turn that draws its comparison: a key pressed as that shows
        // comes after it. Whatever else ends the wait does so through Release.
        var drawn = new TaskCompletionSource();
        _away = cts;
        _awayCompares = compare;
        _awayLanguage = Language;
        _awayMax = MaxHighlightLength;
        _awayDrawn = drawn;
        _ = WorkAwayAsync(compare ? null : _result, original, modified, options, Language, MaxHighlightLength, cts, drawn);
    }

    private void CancelAway()
    {
        if (_away is not { } cts) return;

        var drawn = _awayDrawn;
        _away = null;
        _awayDrawn = null;
        cts.Cancel();
        cts.Dispose();
        Release(drawn);
    }

    // Ends the wait for work that will not be drawn, in a turn of its own: the action waiting would otherwise go on in the
    // middle of what canceled the work.
    private static void Release(TaskCompletionSource? drawn)
    {
        if (drawn is null || drawn.Task.IsCompleted) return;

        ThreadPool.QueueUserWorkItem(static drawn => drawn.TrySetResult(), drawn, preferLocal: false);
    }

    // Compares long texts (unless the comparison is given) and highlights their sides away from the render: on a thread of
    // the pool where there is one, and on WebAssembly, which has one thread, in slices with a pause before each, in which
    // the browser paints and takes input - the comparison, with the first screen of each side highlighted; then, once it is
    // drawn, the widths of the lines and the rest of the highlighting, a side at a time from the first line on, the lines
    // drawn plain or in their older colors meanwhile drawn again once theirs is done. The comparison of the lines is the
    // longest slice, and the MaxCost bounds it. Only the latest work is drawn: newer work cancels this, and what it finds
    // after being canceled is dropped.
    private async Task WorkAwayAsync(BitDiffResult? given, string? original, string? modified, BitDiffOptions? options,
                                     string? language, int max, CancellationTokenSource cts, TaskCompletionSource drawn)
    {
        var token = cts.Token;
        // The sides drawn until this work is, from which it takes over what is still so.
        var (originalBefore, modifiedBefore) = (_original, _modified);

        try
        {
            BitDiffResult result;
            _BitDiffViewerSide originalSide, modifiedSide;

            if (OperatingSystem.IsBrowser())
            {
                await Task.Delay(1, token);
                result = given ?? BitDiff.Compare(original, modified, options, token);

                await Task.Delay(1, token);
                originalSide = _BitDiffViewerSide.Create(result, result.OriginalLines, result.OriginalEndsWithNewline, language, max, original: true,
                                                         highlightedLines: FirstScreenLines, text: original, before: originalBefore, highlightedLength: FirstScreenLength);

                await Task.Delay(1, token);
                modifiedSide = _BitDiffViewerSide.Create(result, result.ModifiedLines, result.ModifiedEndsWithNewline, language, max, original: false,
                                                         highlightedLines: FirstScreenLines, text: modified, before: modifiedBefore, highlightedLength: FirstScreenLength);
            }
            else
            {
                (result, originalSide, modifiedSide) = await Task.Run(() =>
                {
                    var r = given ?? BitDiff.Compare(original, modified, options, token);
                    token.ThrowIfCancellationRequested();
                    var o = _BitDiffViewerSide.Create(r, r.OriginalLines, r.OriginalEndsWithNewline, language, max, original: true, text: original, before: originalBefore);
                    token.ThrowIfCancellationRequested();
                    var m = _BitDiffViewerSide.Create(r, r.ModifiedLines, r.ModifiedEndsWithNewline, language, max, original: false, text: modified, before: modifiedBefore);
                    return (r, o, m);
                }, token);
            }

            var current = false;
            await InvokeAsync(() =>
            {
                if (token.IsCancellationRequested || ReferenceEquals(_away, cts) is false || IsDisposed) return;

                current = true;

                if (given is null)
                {
                    Draw(result, original, modified);
                }

                // The comparison is drawn: what may be left is the widths of the lines and the highlighting.
                _awayCompares = false;
                _original = originalSide;
                _modified = modifiedSide;
                originalSide.Drawn();
                modifiedSide.Drawn();
                _highlightedLanguage = language;
                _highlightedMax = max;

                if (originalSide.Pending is false && modifiedSide.Pending is false)
                {
                    FinishAway(cts);
                }
                else
                {
                    // Newer work takes the place of what is left, if the language or the limit changed meanwhile.
                    Highlight();
                }

                LayOutRows();
                StateHasChanged();
                drawn.TrySetResult();
            });

            var paused = TimeSpan.Zero;
            var redrawn = Stopwatch.GetTimestamp();
            while (current && (originalSide.Pending || modifiedSide.Pending))
            {
                await Task.Delay(1, token);

                // Only the highlighting waits: before the lines are measured, the ends of long ones cannot be scrolled to.
                var sinceAction = Stopwatch.GetElapsedTime(_lastAction);
                if (sinceAction < WorkPauseAfterAction && paused < WorkPauseLimit &&
                    originalSide.WidthPending is false && modifiedSide.WidthPending is false)
                {
                    var pause = WorkPauseAfterAction - sinceAction;
                    paused += pause;
                    await Task.Delay(pause, token);
                    continue;
                }

                await InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested || ReferenceEquals(_away, cts) is false || IsDisposed)
                    {
                        current = false;
                        return;
                    }

                    // A side's width changed, or lines drawn before their spans were found have them now: they are drawn
                    // again, in a slice of their own.
                    var widths = WordWrap is false;
                    var partial = Stopwatch.GetElapsedTime(redrawn) >= PartialRedrawPause;
                    if (originalSide.TakeRedraw(widths, partial) | modifiedSide.TakeRedraw(widths, partial))
                    {
                        StateHasChanged();
                        redrawn = Stopwatch.GetTimestamp();
                        return;
                    }

                    _BitDiffViewerSide.Next(originalSide, modifiedSide).WorkFor(WorkSlice);

                    if (originalSide.Pending || modifiedSide.Pending) return;

                    FinishAway(cts);

                    if (originalSide.TakeRedraw(widths) | modifiedSide.TakeRedraw(widths))
                    {
                        StateHasChanged();
                    }
                });
            }
        }
        catch (OperationCanceledException) { } // newer work took its place, or the viewer is gone
        catch (ObjectDisposedException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // A viewer gone has nowhere to report it; nothing awaits this task.
            if (IsDisposed) return;

            await InvokeAsync(() =>
            {
                if (ReferenceEquals(_away, cts) is false) return;

                _away = null;
                _awayDrawn = null;
                cts.Dispose();
            });

            await DispatchExceptionAsync(ex);
        }
        finally
        {
            Release(drawn);
        }
    }

    // The work away from the render is done and drawn. The language or the limit may have changed while it was being done,
    // and then the sides are highlighted again.
    private void FinishAway(CancellationTokenSource cts)
    {
        _away = null;
        _awayDrawn = null;
        cts.Dispose();

        Highlight();
    }

    // One row per line of the comparison. Side by side, a change's lines are paired, a removed line opposite an added one,
    // and the lines one side has more of are opposite fillers; inline, a change's removed lines come before its added ones.
    // With CollapseUnchanged, a run of unchanged lines keeps its ContextLines next to the changes around it (and what was
    // shown of it since), and one row stands for the rest. Rendered statically, nothing could show a fold's lines again,
    // so every line is drawn.
    private void LayOutRows()
    {
        var collapse = CollapseUnchanged && _static is false;
        var context = Math.Max(0, ContextLines);

        if (_rowsStale is false && ReferenceEquals(_rowsResult, _result) && _rowsView == View &&
            _rowsCollapse == collapse && _rowsContext == context) return;

        // The bars of the new View start unscrolled, so the offsets the script set for the old ones are taken back after
        // the render that draws them.
        if (_rowsResult is not null && _rowsView != View) _resyncScroll = true;

        // A new comparison folds every run again, and so does folding turned on again - but the one of the texts an action
        // on a change made keeps the lines shown, moved with the original's lines. They are unchanged lines, so none of them
        // is one of the change's: each stretch is wholly before the lines the change replaced or wholly after them.
        if (ReferenceEquals(_rowsResult, _result) is false || (collapse && _rowsCollapse is false))
        {
            if (_shownShift is { } shift && ReferenceEquals(_rowsResult, _result) is false && collapse && _rowsCollapse &&
                string.Equals(_comparedOriginal, shift.Original, StringComparison.Ordinal) &&
                string.Equals(_comparedModified, shift.Modified, StringComparison.Ordinal))
            {
                for (var i = 0; shift.Delta != 0 && i < _revealed.Count; i++)
                {
                    var (start, end) = _revealed[i];
                    if (start >= shift.From) _revealed[i] = (start + shift.Delta, end + shift.Delta);
                }
            }
            else
            {
                _revealed.Clear();
            }
        }

        if (ReferenceEquals(_rowsResult, _result) is false) _shownShift = null;

        _rowsStale = false;
        _rowsResult = _result;
        _rowsView = View;
        _rowsCollapse = collapse;
        _rowsContext = context;
        // The rows are numbered anew, so the row the user was on is not known any more (an opened fold says it again).
        _currentRow = -1;
        _focusPending = -1;

        var inline = View == BitDiffView.Inline;
        var rows = new List<_BitDiffViewerRow>(Math.Max(_result.OriginalLines.Count, _result.ModifiedLines.Count) + _result.AddedLines);
        var folds = new List<_BitDiffViewerFold>();
        var changes = _result.Changes;
        var changeRows = new int[changes.Count];
        var lineCount = _result.OriginalLines.Count;
        int o = 0, m = 0;
        // The first stretch of shown lines that does not end above the run being laid out: the runs come in order.
        var revealed = 0;

        void Unchanged(int until)
        {
            while (o < until)
            {
                rows.Add(new(rows.Count, _BitDiffViewerRowKind.Unchanged, o++, m++, -1));
            }
        }

        // The unchanged lines up to the original's line until: all of them, or folded. first and last say the run has no
        // change above it to keep lines under, or none below it to keep lines over - told by the changes around it, not
        // by where it starts in the original: the run after lines inserted at the top of the texts starts at its first
        // line too, and the one before lines added at their end ends at its last. Between its context lines, every stretch
        // of lines not shown since that is long enough to fold is one fold: a run two runs merged into may have two.
        void Run(int until, bool first, bool last)
        {
            if (collapse && until - o >= MinFoldedLines)
            {
                var start = o;
                var from = first ? o : (int)Math.Min((long)o + context, until);
                var to = last ? until : (int)Math.Max(from, (long)until - context);

                while (revealed < _revealed.Count && _revealed[revealed].End <= from) revealed++;

                for (int i = revealed, position = from; position < to; i++)
                {
                    var end = i < _revealed.Count ? Math.Clamp(_revealed[i].Start, position, to) : to;
                    var hidden = end - position;

                    if (hidden >= MinFoldedLines)
                    {
                        Unchanged(position);
                        folds.Add(new(rows.Count, o, m, hidden, Down: first is false || position > start, Up: last is false || end < until));
                        rows.Add(new(rows.Count, _BitDiffViewerRowKind.Fold, o, m, folds.Count - 1));
                        o += hidden;
                        m += hidden;
                    }

                    position = i < _revealed.Count ? Math.Max(end, _revealed[i].End) : to;
                }
            }

            Unchanged(until);
        }

        for (var c = 0; c < changes.Count; c++)
        {
            var change = changes[c];
            Run(change.OriginalStart, first: c == 0, last: false);
            changeRows[c] = rows.Count;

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

        Run(lineCount, first: changes.Count == 0, last: true);

        _rows = rows;
        _folds = folds;
        _changeRows = changeRows;
    }

    // Goes to the change after (or before) the row the user is on: the row given, else the current one. The change's first
    // row becomes the grid's current one, scrolled to the middle of the view, and the live region says which change it is.
    private async Task GoToChangeAsync(bool next, int fromRow, bool focus)
    {
        if (_static || IsDisposed) return;

        _lastAction = Stopwatch.GetTimestamp();

        var count = _changeRows.Length;
        if (count == 0)
        {
            // The first texts, or ones after two equal ones, may still be being compared: they may well differ.
            Announce(Comparing ? Words.Comparing : NoChangesText ?? Words.NoChanges);
            StateHasChanged();
            return;
        }

        var from = fromRow >= 0 && fromRow < _rows.Count && _focusPending < 0 ? fromRow : _currentRow;
        var target = -1;

        if (next)
        {
            for (var c = 0; c < count; c++)
            {
                if (_changeRows[c] > from) { target = c; break; }
            }
        }
        else
        {
            for (var c = count - 1; c >= 0; c--)
            {
                if (_changeRows[c] < from) { target = c; break; }
            }
        }

        // Past the last change on to the first, or back from the first to the last; with no row yet, previous starts at the
        // last change without having gone round.
        var wrapped = target < 0 && from >= 0;
        if (target < 0)
        {
            target = next ? 0 : count - 1;
        }

        var row = _changeRows[target];
        _currentRow = row;
        _focusPending = focus ? row : -1;

        var words = Format(Words.ChangeAnnouncement, target + 1, count, DescribeChange(_result.Changes[target]));
        Announce(wrapped ? $"{words} {(next ? Words.WrappedToFirst : Words.WrappedToLast)}" : words);
        StateHasChanged();

        if (_list is not null)
        {
            await _list.ActivateIndexAsync(row, focus, BitScrollAlignment.Center);
        }
    }

    // The lines of a change, as a move to it says them: "lines 10 to 12 removed, line 10 added".
    private string DescribeChange(BitDiffChange change)
    {
        string? removed = change.OriginalCount switch
        {
            0 => null,
            1 => Format(Words.LineRemoved, change.OriginalStart + 1),
            _ => Format(Words.LinesRemoved, change.OriginalStart + 1, change.OriginalStart + change.OriginalCount)
        };

        string? added = change.ModifiedCount switch
        {
            0 => null,
            1 => Format(Words.LineAdded, change.ModifiedStart + 1),
            _ => Format(Words.LinesAdded, change.ModifiedStart + 1, change.ModifiedStart + change.ModifiedCount)
        };

        return removed is null ? added ?? string.Empty : added is null ? removed : $"{removed}, {added}";
    }

    // Shows a fold's lines: all of them, or a step more down from the lines above it or up from the lines below it. The
    // first line shown (or the fold, where some are still hidden) becomes the current row, with the focus: the press came
    // from the grid, and the button it came from may be gone.
    private void Expand(int index, _BitDiffViewerExpansion how)
    {
        if (_static || index < 0 || index >= _folds.Count) return;

        _lastAction = Stopwatch.GetTimestamp();

        var fold = _folds[index];
        var end = fold.Original + fold.Count;
        var step = Math.Min(ExpandStep, fold.Count);

        switch (how)
        {
            case _BitDiffViewerExpansion.All: Reveal(fold.Original, end); break;
            case _BitDiffViewerExpansion.Down: Reveal(fold.Original, fold.Original + step); break;
            default: Reveal(end - step, end); break;
        }

        _rowsStale = true;
        LayOutRows();

        // What is left of the fold: the lines of it still hidden, where they are enough to fold.
        var left = -1;
        for (var i = 0; i < _folds.Count; i++)
        {
            if (_folds[i].Original >= fold.Original && _folds[i].Original < end) { left = i; break; }
        }

        var revealed = fold.Count - (left >= 0 ? _folds[left].Count : 0);
        var row = left >= 0 ? _folds[left].Row : fold.Row;

        _currentRow = row;
        _focusPending = row;
        _pendingActivation = row;
        _pendingActivationFocus = true;
        Announce(Format(Words.UnchangedLinesShown, revealed));
        StateHasChanged();
    }

    // Marks the original's lines from start up to end as shown, merged with the stretches next to them or over them.
    private void Reveal(int start, int end)
    {
        if (end <= start) return;

        var i = 0;
        while (i < _revealed.Count && _revealed[i].End < start) i++;

        while (i < _revealed.Count && _revealed[i].Start <= end)
        {
            start = Math.Min(start, _revealed[i].Start);
            end = Math.Max(end, _revealed[i].End);
            _revealed.RemoveAt(i);
        }

        _revealed.Insert(i, (start, end));
    }

    // Whether the side a Revert (the modified) or a Take (the original) changes can change: bound, or left unset. A side
    // handed one way stays as it is given, so it has no button.
    private bool CanRevert => (Actions & BitDiffActions.Revert) != 0 && (ModifiedChanged.HasDelegate || ModifiedHasBeenSet is false);
    private bool CanTake => (Actions & BitDiffActions.Take) != 0 && (OriginalChanged.HasDelegate || OriginalHasBeenSet is false);

    // A button of a change, pressed: the press acts on the comparison the button was drawn for, never on a newer one whose
    // changes are numbered differently.
    private async Task OnActionClick(BitDiffResult result, int change, bool revert)
    {
        if (Disabled || (revert ? CanRevert : CanTake) is false) return;

        await ActAsync(result, change, revert, focus: true);
    }

    // Reverts a change (the modified text takes the original's lines back) or takes it (the original takes the modified's):
    // the new text goes out through the bound text's callback, the texts are compared again, and the row now showing the
    // change's first line becomes the current one, with the focus when the press came from the grid (its button is gone).
    // One action at a time: while one hands its text out, which a bound text's callback may take its time over, the texts
    // are not compared again yet, so a second one would be built from the same old text and undo the first - it is refused.
    private async Task<bool> ActAsync(BitDiffResult result, int index, bool revert, bool focus)
    {
        if (_acting || Comparing || _static || IsDisposed || ReferenceEquals(result, _result) is false) return false;
        if (index < 0 || index >= result.Changes.Count) return false;

        var change = result.Changes[index];
        var text = revert
            ? _BitDiffViewerEdit.Replace(_comparedModified, change.ModifiedStart, change.ModifiedCount, _comparedOriginal, change.OriginalStart, change.OriginalCount)
            : _BitDiffViewerEdit.Replace(_comparedOriginal, change.OriginalStart, change.OriginalCount, _comparedModified, change.ModifiedStart, change.ModifiedCount);

        // The texts the action makes, which its comparison is made of.
        var (ownOriginal, ownModified) = revert ? (_comparedOriginal, text) : (text, _comparedModified);

        _acting = true;
        try
        {
            // The runs after the change move in the original by as many lines as a take puts in more than it takes out.
            _shownShift = revert ? (0, 0, ownOriginal, ownModified)
                                 : (change.OriginalStart + change.OriginalCount, change.ModifiedCount - change.OriginalCount, ownOriginal, ownModified);

            var assigned = revert ? await AssignModified(text) : await AssignOriginal(text);
            if (assigned is false) return false;

            // The text has been handed out, and stays changed: a viewer gone (or going) meanwhile only has nothing left to
            // draw it in, and would start work nothing cancels.
            if (IsDisposing) return true;

            // A bound text has been handed back by now, and compared; an unset one is compared here.
            Compare();

            // Long texts are compared away from the render: the action is done once the comparison that is drawn is -
            // its own, which keeps what was shown of the folds too, or that of newer texts the app handed in meanwhile,
            // which canceled it - while its highlighting may go on.
            while (_awayDrawn?.Task is { IsCompleted: false } drawn)
            {
                await drawn;
                if (IsDisposing) return true;
            }

            Highlight();
            LayOutRows();
        }
        finally
        {
            _shownShift = null;
            _acting = false;
        }

        // Newer texts the app handed in meanwhile are still being compared: their rows are not known yet.
        var row = Comparing ? -1 : RowOfOriginalLine(change.OriginalStart);
        if (row >= 0)
        {
            _currentRow = row;
            _focusPending = focus ? row : -1;
            _pendingActivation = row;
            _pendingActivationFocus = focus;
        }

        Announce(Format(revert ? Words.ChangeReverted : Words.ChangeTaken, index + 1));
        StateHasChanged();

        return true;
    }

    // The row that shows the original's line (or the fold that hides it), else the first one after it, else the last row.
    private int RowOfOriginalLine(int line)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (row.Kind == _BitDiffViewerRowKind.Fold)
            {
                if (line < row.Original + _folds[row.Change].Count) return i;
            }
            else if (row.Original >= line)
            {
                return i;
            }
        }

        return _rows.Count - 1;
    }

    // Puts the words in the live region, spelled apart from the last ones so the same words are said again.
    private void Announce(string words)
    {
        _announcedAlt = !_announcedAlt;
        _announcement = _announcedAlt ? words : $"{words} ";
    }

    private static string Format(string format, params object[] args) => string.Format(CultureInfo.CurrentCulture, format, args);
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
        if (row.Kind == _BitDiffViewerRowKind.Fold)
        {
            BuildFold(builder, row.Change);
            return;
        }

        // The first row of a change carries its buttons, where Actions asks for them: the Take in the original's text (it
        // changes the original), the Revert in the modified's (it changes the modified), and both in the one text inline.
        // None while newer texts are compared: the changes drawn are not theirs, and an action on one is refused.
        var first = _static is false && Comparing is false && row.Change >= 0 && _changeRows[row.Change] == row.Index;
        var take = first && CanTake ? row.Change : -1;
        var revert = first && CanRevert ? row.Change : -1;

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
            BuildText(builder, "bit-dfv-txt", "i", side, line, state, inserted: row.Kind == _BitDiffViewerRowKind.Added, revert, take);
            return;
        }

        var oldState = row.Original < 0 ? "bit-dfv-fil" : row.Kind == _BitDiffViewerRowKind.Unchanged ? null : "bit-dfv-rem";
        var newState = row.Modified < 0 ? "bit-dfv-fil" : row.Kind == _BitDiffViewerRowKind.Unchanged ? null : "bit-dfv-add";

        BuildNumber(builder, "bit-dfv-ono", row.Original, row.Original < 0 ? null : Marker(row.Kind, original: true),
                    row.Original < 0 ? null : Spoken(row.Kind, original: true), oldState);
        BuildText(builder, "bit-dfv-old", "o", _original, row.Original, oldState, inserted: false, revert: -1, take);
        // An unchanged line is said once, before its original side.
        BuildNumber(builder, "bit-dfv-nno", row.Modified,
                    row.Modified < 0 || row.Kind == _BitDiffViewerRowKind.Unchanged ? null : Marker(row.Kind, original: false),
                    row.Modified < 0 || row.Kind == _BitDiffViewerRowKind.Unchanged ? null : Spoken(row.Kind, original: false), newState);
        BuildText(builder, "bit-dfv-new", "n", _modified, row.Modified, newState, inserted: true, revert, take: -1);
    }

    // A button of a change: its word drawn, the change it acts on in its name. Out of the tab order until the focus is on
    // its row (the script), so the grid stays one tab stop and Tab from a change's first row reaches its buttons.
    private void BuildAction(RenderTreeBuilder builder, int change, bool revert)
    {
        var disabled = Disabled;
        var label = Format(revert ? Words.RevertChange : Words.TakeChange, change + 1);
        var result = _result;

        builder.OpenElement(80, "button");
        builder.AddAttribute(81, "type", "button");
        builder.AddAttribute(82, "tabindex", "-1");
        builder.AddAttribute(83, "style", Styles?.Action);
        builder.AddAttribute(84, "class", string.IsNullOrEmpty(Classes?.Action)
                                              ? (revert ? "bit-dfv-act bit-dfv-arv" : "bit-dfv-act bit-dfv-atk")
                                              : (revert ? $"bit-dfv-act bit-dfv-arv {Classes.Action}" : $"bit-dfv-act bit-dfv-atk {Classes.Action}"));
        builder.AddAttribute(85, "aria-label", label);
        builder.AddAttribute(86, "title", label);
        builder.AddAttribute(87, "disabled", disabled);
        builder.AddAttribute(88, "aria-disabled", disabled ? "true" : null);
        builder.AddAttribute(89, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => OnActionClick(result, change, revert)));
        builder.AddContent(90, revert ? Words.Revert : Words.Take);
        builder.CloseElement();
    }

    // The row of a fold: one cell across the row, with the buttons that show a step more of its lines in the column of the
    // line numbers, then the count of the lines it hides, a button that shows them all. The buttons are out of the tab
    // order: the row is the grid's stop, and Enter on it shows every line. A static render folds nothing (LayOutRows).
    private void BuildFold(RenderTreeBuilder builder, int index)
    {
        var fold = _folds[index];

        builder.OpenElement(50, "div");
        builder.AddAttribute(51, "role", "gridcell");
        builder.AddAttribute(52, "style", Styles?.Fold);
        builder.AddAttribute(53, "class", string.IsNullOrEmpty(Classes?.Fold) ? "bit-dfv-fld" : $"bit-dfv-fld {Classes.Fold}");

        builder.OpenElement(54, "span");
        builder.AddAttribute(55, "class", "bit-dfv-fxs");
        if (fold.Count > ExpandStep)
        {
            if (fold.Down)
            {
                BuildFoldButton(builder, index, _BitDiffViewerExpansion.Down, "bit-dfv-fxb", Format(Words.ExpandDown, ExpandStep), "↓");
            }

            if (fold.Up)
            {
                BuildFoldButton(builder, index, _BitDiffViewerExpansion.Up, "bit-dfv-fxb", Format(Words.ExpandUp, ExpandStep), "↑");
            }
        }
        builder.CloseElement();

        BuildFoldButton(builder, index, _BitDiffViewerExpansion.All, "bit-dfv-fal", Format(Words.ShowUnchangedLines, fold.Count),
                        Format(Words.UnchangedLines, fold.Count));

        builder.CloseElement();
    }

    // A button of a fold. A step's button shows an arrow and is named by its title; the button showing every line shows
    // their count, which its name starts from.
    private void BuildFoldButton(RenderTreeBuilder builder, int index, _BitDiffViewerExpansion how, string cssClass, string label, string content)
    {
        builder.OpenElement(60, "button");
        builder.AddAttribute(61, "type", "button");
        builder.AddAttribute(62, "tabindex", "-1");
        builder.AddAttribute(63, "class", cssClass);
        builder.AddAttribute(64, "aria-label", label);
        builder.AddAttribute(65, "title", label);
        builder.AddAttribute(66, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => Expand(index, how)));

        if (how == _BitDiffViewerExpansion.All)
        {
            builder.AddContent(67, content);
        }
        else
        {
            builder.OpenElement(68, "span");
            builder.AddAttribute(69, "aria-hidden", "true");
            builder.AddContent(70, content);
            builder.CloseElement();
        }

        builder.CloseElement();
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
    private void BuildText(RenderTreeBuilder builder, string cellClass, string scrollSide, _BitDiffViewerSide side, int line, string? state, bool inserted, int revert, int take)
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

        if (take >= 0 || revert >= 0)
        {
            builder.OpenElement(32, "span");
            builder.AddAttribute(33, "class", "bit-dfv-acs");

            if (take >= 0)
            {
                BuildAction(builder, take, revert: false);
            }

            if (revert >= 0)
            {
                BuildAction(builder, revert, revert: true);
            }

            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private static void BuildCode(RenderTreeBuilder builder, _BitDiffViewerSide side, int line, bool inserted)
    {
        var text = side.Lines[line];
        var position = 0;

        // A line whose spans are not all found yet is drawn with those of the side before, or plain, and again once they are.
        var (colors, colorsLine) = side.ColorsOf(line) ?? (_BitDiffViewerSide.Empty, 0);
        var tokens = colors.Tokens;
        var start = tokens.Count > 0 ? colors.Starts[colorsLine] : 0;
        var next = colors.FirstToken[colorsLine];

        for (var r = side.FirstRange[line]; r < side.FirstRange[line + 1]; r++)
        {
            var range = side.Ranges[r];
            var from = Math.Clamp(range.Start, position, text.Length);
            var to = Math.Clamp(range.Start + range.Length, from, text.Length);
            if (to <= from) continue;

            if (from > position)
            {
                BuildTokens(builder, text, tokens, start, position, from, ref next);
            }

            builder.OpenElement(30, inserted ? "ins" : "del");
            builder.AddAttribute(31, "class", "bit-dfv-wrd");
            BuildTokens(builder, text, tokens, start, from, to, ref next);
            builder.CloseElement();

            position = to;
        }

        if (position < text.Length)
        {
            BuildTokens(builder, text, tokens, start, position, text.Length, ref next);
        }
    }

    // Draws the line's text from from to to: the highlighted spans that fall in it, cut at its edges, and the plain text
    // between them. start is where the line starts in the text of the spans, and next the first span not yet drawn in full.
    private static void BuildTokens(RenderTreeBuilder builder, string text, List<BitCodeToken> tokens, int start, int from, int to, ref int next)
    {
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
