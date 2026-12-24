using System.Buffers;

namespace Bit.BlazorUI;

/// <summary>
/// BitAiCodeBlockView shows a block of code with a header naming its language or file, a copy button, and syntax
/// highlighting.
/// </summary>
/// <remarks>
/// Highlighting is deferred while the block is still streaming. Re-tokenising a growing block on every delta is wasted
/// work, and colors that shift as the lexer changes its mind about an unterminated string are worse than no colors at
/// all; the block is highlighted once, the moment <see cref="Streaming"/> turns false - a long one on an interactive page
/// over the frames that follow, a slice of its lines a frame from the top, so its highlighting is never one long task.
/// <br />
/// The colors of the tokens are read from the theme - each one a role color tuned to be read on the page, so they
/// follow the preset and the color scheme - and every one of them can be restyled through its public
/// "--bit-AiCodeBlockView-*-color" variable. <see cref="BitAiUiOptions.ShowCodeCopy"/> and
/// <see cref="BitAiUiOptions.ShowLineNumbers"/> turn the copy button and the line numbers on and off for every block at
/// once.
/// </remarks>
public partial class BitAiCodeBlockView : BitAiComponentBase
{
    private IReadOnlyList<BitAiCodeToken> _tokens = [];
    private string? _tokenizedFor;
    private string? _tokenizedLanguage;
    private readonly RenderFragment _renderCode;

    // The code with every line ending a "\n" (see NormalizeLineEndings), and the Code it was made from.
    private string _code = string.Empty;
    private string? _codeFor;
    // The whole lines of the code being streamed, kept from one render to the next, the code they were split from and
    // their length (see BuildStreamedLines).
    private readonly List<string> _streamedLines = [];
    private string? _streamedFrom;
    private int _streamedLength;
    // The line endings other than LF that ReplaceLineEndings replaces: CR, FF, NEL, LS and PS (see NormalizeLineEndings).
    private static readonly SearchValues<char> OtherLineEndings = SearchValues.Create([(char)0x0D, (char)0x0C, (char)0x85, (char)0x2028, (char)0x2029]);
    // What the block was last drawn from (see ShouldRender), noted as each render starts.
    private RenderInputs _renderedFrom;

    // A long block that streamed into an interactive page is highlighted a slice at a time once it closes (see
    // HighlightLater): its lines, each drawn by a host of its own, how many of them carry their tokens so far, the token
    // the next one starts from, whether the code has been tokenized yet, and whether a render has been asked for to take
    // the next step. A version of everything the lines read but their own content moves with every render that is not
    // such a step, so a change of the classes, the styles or the options reaches every line.
    private List<CodeLine>? _lines;
    private int _linesHighlighted;
    private int _nextToken;
    private bool _linesTokenized;
    private bool _highlightStepDue;
    private object? _lineContext;
    private BitAiMarkdownBlockDrawing? _drawLine;
    private bool _streamed;



    public BitAiCodeBlockView()
    {
        // Held in a field rather than created per render, so the diff keeps being handed the same delegate.
        _renderCode = BuildCode;
    }



    // Whether the scrolling box this view draws has been reported to the page's watch (BitAiScrollStops).
    private BitAiScrollBoxReport _scrollBox;

    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the code block component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings (whether the header bar is shown, the classes
    /// and styles of the parts) to be applied to multiple code block components through the <see cref="BitParams"/>
    /// component.
    /// </remarks>
    [CascadingParameter(Name = BitAiCodeBlockViewParams.ParamName)]
    public BitAiCodeBlockViewParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the code block.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiCodeBlockViewClassStyles? Classes { get; set; }

    /// <summary>
    /// The source to display.
    /// </summary>
    [Parameter] public string Code { get; set; } = string.Empty;

    /// <summary>
    /// A file name shown in the header in place of the language.
    /// </summary>
    [Parameter] public string? FileName { get; set; }

    /// <summary>
    /// The language identifier used to pick a highlighter, also shown in the header when there is no file name.
    /// </summary>
    [Parameter] public string? Language { get; set; }

    /// <summary>
    /// Shows the header bar with the language and the copy button.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ShowHeader { get; set; } = true;

    /// <summary>
    /// Whether the block is still receiving content, which holds the highlighting back until it is complete.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    [Parameter] public bool Streaming { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the code block.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiCodeBlockViewClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aicbv";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The body is a box the code scrolls in (data-bit-ai-scroll), which takes a tab stop while it has something to scroll.
        await _scrollBox.ReportAsync(_js);

        // The next step of the highlighting of a block that has just closed, a frame later (see HighlightLater).
        if (_lines is not null && _linesHighlighted < _lines.Count && _highlightStepDue is false)
        {
            _highlightStepDue = true;
            RequestRender();
        }
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        NormalizeLineEndings();
        Tokenize();

        base.OnParametersSet();
    }

    // A block of a finished answer keeps its code, but every render of the Markdown view that hosts it - each frame of the
    // answer it is part of while that streams - hands it a parameter pass (the options and the class parts are
    // references), which drew every line and token of it again. It is drawn again only when something it draws from
    // changed: the code, the file name, the language, the header, whether it streams, the class and style parts, a
    // params cascade, or a parameter, attribute or option of the base.
    // A step of the highlighting of a block that has just closed is drawn too.
    protected override bool ShouldRender() => base.ShouldRender() && (_highlightStepDue || CurrentInputs() != _renderedFrom || DrawnBaseChanged());

    private RenderInputs CurrentInputs() => new(Code, FileName, Language, ShowHeader, Streaming, Classes, Styles, CascadingParameters);

    // Called as each render starts, the first included, which ShouldRender is not asked about.
    private void NoteRenderInputs()
    {
        var inputs = CurrentInputs();
        if (inputs != _renderedFrom || DrawnBaseChanged()) _lineContext = new();

        _renderedFrom = inputs;
        NoteDrawnBase();

        if (_highlightStepDue)
        {
            _highlightStepDue = false;
            HighlightNextStep();
        }
    }

    // The class and style parts and the cascade are compared as references; the parameters of the base and the options
    // are BitAiComponentBase's (DrawnBaseChanged).
    private readonly record struct RenderInputs(string? Code, string? FileName, string? Language, bool ShowHeader, bool Streaming,
                                                object? Classes, object? Styles, object? CascadingParameters);



    // A line ending of "\r\n" written into the block keeps its "\r" as a character of the text, and an engine that copies
    // a selection of it turns that and the "\n" into a break each (Firefox), doubling every line. So the code is drawn and
    // highlighted with "\n" alone - once per Code, not per render. The copy button copies the Code as it was given.
    private void NormalizeLineEndings()
    {
        if (ReferenceEquals(_codeFor, Code)) return;

        _codeFor = Code;

        // Code that has no line ending but "\n" - nearly all of it - is taken as it is, rather than copied whole on every
        // frame it streams. The others are every line ending ReplaceLineEndings replaces.
        var code = Code ?? string.Empty;
        _code = code.AsSpan().IndexOfAny(OtherLineEndings) < 0 ? code : code.ReplaceLineEndings("\n");
    }

    private void Tokenize()
    {
        if (Streaming)
        {
            _tokens = [];
            _tokenizedFor = null;
            _lines = null;
            _streamed = true;
            return;
        }

        if (ReferenceEquals(_tokenizedFor, _code) && _tokenizedLanguage == Language) return;

        _tokenizedFor = _code;
        _tokenizedLanguage = Language;

        if (HighlightLater())
        {
            _tokens = [];
            return;
        }

        _lines = null;
        _streamed = false;
        _tokens = BitAiSyntaxHighlighter.Highlight(_code, Language);
    }

    // A long block highlighted at once as it closes was the longest task of a streamed answer: the 300 lines of the
    // performance scenario (13.7 KB) took 34-45 ms to tokenize and some 320 ms more to draw their 3,300 token spans in
    // a browser running .NET, in one task, as the last of the answer arrived. So a block longer than a few lines that
    // streamed into an interactive page - prerendered, it has no frames to come - is drawn as it streamed, a line at a
    // time, each line behind a host of its own (see BitAiMarkdownBlockHost) that draws it once, and highlighted over
    // the next frames: the code tokenized in one, then a slice of lines in each, about SliceTokens tokens' worth, from
    // the top. Each step is a render of its own on the frame clock (RequestRender), and only the lines it highlights
    // are drawn again. A short block, or one handed in whole, is highlighted at once.
    private bool HighlightLater()
    {
        if ((_streamed || _lines is not null) is false) return false;
        if (_code.Length <= HighlightAtOnceLength || BitAiLanguageRegistry.Find(Language) is null || IsStaticRender(_js)) return false;

        _lines = [];
        var start = 0;
        while (start < _code.Length)
        {
            var newline = _code.IndexOf('\n', start);
            var end = newline < 0 ? _code.Length : newline + 1;
            _lines.Add(new CodeLine(_code[start..end], start, end, FirstToken: -1));
            start = end;
        }

        _linesHighlighted = 0;
        _nextToken = 0;
        _linesTokenized = false;
        _streamed = false;
        return true;
    }

    // One step of the highlighting of a block that has just closed: the tokens of the whole code, then a slice of lines.
    private void HighlightNextStep()
    {
        if (_lines is null || _linesHighlighted >= _lines.Count) return;

        if (_linesTokenized is false)
        {
            _tokens = BitAiSyntaxHighlighter.Highlight(_code, Language);
            _linesTokenized = true;
            return;
        }

        var budget = SliceTokens;
        while (_linesHighlighted < _lines.Count && budget > 0)
        {
            var line = _lines[_linesHighlighted];

            // The first token ending inside the line or after it: one that began on an earlier line and runs on into
            // this one (a comment, a string) is drawn from where the line starts.
            while (_nextToken < _tokens.Count && _tokens[_nextToken].Start + _tokens[_nextToken].Length <= line.Start) _nextToken++;

            var first = _nextToken;
            while (_nextToken < _tokens.Count && _tokens[_nextToken].Start + _tokens[_nextToken].Length <= line.End)
            {
                _nextToken++;
                budget--;
            }

            _lines[_linesHighlighted++] = line with { FirstToken = first };
            budget--;
        }
    }

    // The code a block holds that is still highlighted at once as it closes: a few lines' worth.
    private const int HighlightAtOnceLength = 1_500;

    // About the tokens a step of the highlighting draws: some 30 ms in a browser running .NET.
    private const int SliceTokens = 300;

    // A line of a block highlighted a slice at a time (with its line ending), where it lies in the code, and the first
    // token of it once it is highlighted (-1 until then). A line highlighted is another instance, which its host draws.
    private sealed record CodeLine(string Text, int Start, int End, int FirstToken);

    private void BuildCode(RenderTreeBuilder builder)
    {
        var code = _code;
        var tokenIndex = 0;

        if (_lines is { } lines)
        {
            ForgetStreamedLines();

            builder.OpenRegion(8);
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];

                builder.OpenComponent<BitAiMarkdownBlockHost>(9);
                builder.AddComponentParameter(10, nameof(BitAiMarkdownBlockHost.Block), line);
                builder.AddComponentParameter(11, nameof(BitAiMarkdownBlockHost.Context), _lineContext);
                builder.AddComponentParameter(12, nameof(BitAiMarkdownBlockHost.Draw), _drawLine ??= BuildLine);
                builder.CloseComponent();
            }
            builder.CloseRegion();
            return;
        }

        if (Options.ShowLineNumbers is false)
        {
            if (_tokens.Count == 0)
            {
                if (Streaming)
                {
                    BuildStreamedLines(builder, code);
                    return;
                }

                ForgetStreamedLines();
                builder.AddContent(0, code);
                return;
            }

            builder.OpenRegion(1);
            BuildRange(builder, code, 0, code.Length, ref tokenIndex);
            builder.CloseRegion();
            return;
        }

        // Each line is a span of its own that the stylesheet numbers with a counter. The line break stays inside the
        // span it ends, so the text copied out of the block is exactly the code, and the numbers - generated content -
        // are never part of it.
        var customLineClass = Classes?.Line;
        var lineClass = customLineClass.HasValue() ? $"bit-aicbv-lin {customLineClass}" : "bit-aicbv-lin";
        var start = 0;

        do
        {
            var newline = code.IndexOf('\n', start);
            var end = newline < 0 ? code.Length : newline + 1;

            builder.OpenElement(2, "span");
            builder.AddAttribute(3, "style", Styles?.Line);
            builder.AddAttribute(4, "class", lineClass);
            builder.OpenRegion(5);
            BuildRange(builder, code, start, end, ref tokenIndex);
            builder.CloseRegion();
            builder.CloseElement();

            start = end;
        }
        while (start < code.Length);
    }

    // While the block streams, its code grows at its end on every frame, and drawn as one text node it would be sent
    // whole each time (to the browser, under Server: what a long block costs grew with its length on every frame). So
    // it is drawn a line at a time, and the diff finds every line before the last as it was and sends only the line
    // being written and the new ones. The lines are kept from one render to the next, so a render splits only the code
    // that arrived since.
    private void BuildStreamedLines(RenderTreeBuilder builder, string code)
    {
        if (_streamedFrom is null || code.Length < _streamedLength || string.CompareOrdinal(code, 0, _streamedFrom, 0, _streamedLength) != 0)
        {
            ForgetStreamedLines();
        }

        while (code.IndexOf('\n', _streamedLength) is var newline and >= 0)
        {
            _streamedLines.Add(code[_streamedLength..(newline + 1)]);
            _streamedLength = newline + 1;
        }

        _streamedFrom = code;

        builder.OpenRegion(6);
        foreach (var line in _streamedLines)
        {
            builder.AddContent(7, line);
        }
        if (_streamedLength < code.Length)
        {
            builder.AddContent(7, code[_streamedLength..]);
        }
        builder.CloseRegion();
    }

    // A line of a block highlighted a slice at a time, drawn by its host as BuildCode draws it: in a span of its own with
    // the line numbers on, its text alone or its tokens.
    private void BuildLine(RenderTreeBuilder builder, object block, object? owner, BitAiMarkdownNode? caret, int tasksBefore)
    {
        var line = (CodeLine)block;
        var numbered = Options.ShowLineNumbers;
        if (numbered)
        {
            var customLineClass = Classes?.Line;
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "style", Styles?.Line);
            builder.AddAttribute(2, "class", customLineClass.HasValue() ? $"bit-aicbv-lin {customLineClass}" : "bit-aicbv-lin");
        }

        if (line.FirstToken < 0)
        {
            builder.AddContent(3, line.Text);
        }
        else
        {
            var tokenIndex = line.FirstToken;
            builder.OpenRegion(4);
            BuildRange(builder, _code, line.Start, line.End, ref tokenIndex);
            builder.CloseRegion();
        }

        if (numbered)
        {
            builder.CloseElement();
        }
    }

    private void ForgetStreamedLines()
    {
        _streamedLines.Clear();
        _streamedFrom = null;
        _streamedLength = 0;
    }

    // Writes code[start..end) as plain text and token spans, moving tokenIndex past the tokens that end inside it. A
    // token running on past the end of the range (a comment or a string over several lines) is split there, and the
    // next range carries it on.
    private void BuildRange(RenderTreeBuilder builder, string code, int start, int end, ref int tokenIndex)
    {
        var position = start;

        while (tokenIndex < _tokens.Count)
        {
            var token = _tokens[tokenIndex];
            var tokenEnd = token.Start + token.Length;

            if (tokenEnd <= position)
            {
                tokenIndex++;
                continue;
            }

            if (token.Start >= end) break;

            var from = Math.Max(token.Start, position);
            var to = Math.Min(tokenEnd, end);

            if (from > position)
            {
                builder.AddContent(0, code[position..from]);
            }

            if (ClassFor(token.Kind) is { } tokenClass)
            {
                builder.OpenElement(1, "span");
                builder.AddAttribute(2, "class", tokenClass);
                builder.AddContent(3, code[from..to]);
                builder.CloseElement();
            }
            else
            {
                builder.AddContent(4, code[from..to]);
            }

            position = to;

            if (tokenEnd > end) break;

            tokenIndex++;
        }

        if (position < end)
        {
            builder.AddContent(5, code[position..end]);
        }
    }

    private static string? ClassFor(BitAiTokenKind kind) => kind switch
    {
        BitAiTokenKind.Keyword => "bit-aicbv-kwd",
        BitAiTokenKind.Type => "bit-aicbv-typ",
        BitAiTokenKind.String => "bit-aicbv-str",
        BitAiTokenKind.Number => "bit-aicbv-num",
        BitAiTokenKind.Comment => "bit-aicbv-cmt",
        BitAiTokenKind.Function => "bit-aicbv-fnc",
        BitAiTokenKind.Operator => "bit-aicbv-opr",
        BitAiTokenKind.Punctuation => "bit-aicbv-pnc",
        BitAiTokenKind.Property => "bit-aicbv-prp",
        BitAiTokenKind.Tag => "bit-aicbv-tag",
        BitAiTokenKind.Attribute => "bit-aicbv-atr",
        BitAiTokenKind.Constant => "bit-aicbv-cst",
        BitAiTokenKind.Inserted => "bit-aicbv-ins",
        BitAiTokenKind.Deleted => "bit-aicbv-del",
        BitAiTokenKind.Meta => "bit-aicbv-met",
        BitAiTokenKind.Label => "bit-aicbv-lab",
        BitAiTokenKind.Variable => "bit-aicbv-vrb",
        // Plain text needs no span of its own.
        _ => null,
    };
}
