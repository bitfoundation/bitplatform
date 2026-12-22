using System.Net;
using System.Text;
using Microsoft.AspNetCore.Components.RenderTree;

namespace Bit.BlazorUI;

/// <summary>
/// BitCodeBlock shows a block of code - a command to run, a snippet to paste - in the theme's monospaced family, with
/// syntax highlighting, a button that puts it on the clipboard, an optional header naming it, and a terminal look for the
/// commands of a shell.
/// </summary>
/// <remarks>
/// The <see cref="Code"/> - or code written right inside the tag - is highlighted in the <see cref="Language"/> it is
/// written in, when that is one the component knows (C#, JavaScript and TypeScript, JSON, HTML, XML and Razor, CSS and
/// SCSS, SQL, Bash, PowerShell, Python, Go, Rust, Java, YAML, TOML and diff, by name or alias). The highlighting is done in
/// .NET as the block renders, so a prerendered or statically rendered block is drawn highlighted. The highlighter and its
/// languages are the ones BitCodeEditor and the AI package's code block read too, so a snippet colors alike in all three. An
/// app that highlights its code with a library of its own hands the highlighted markup in through
/// <see cref="ChildContent"/> and the plain source through <see cref="Code"/>, which is then what the copy puts on the
/// clipboard.
/// <br />
/// A copy confirms itself: the glyph of the button turns into a check mark, its name says so, and the confirmation is
/// announced to screen readers through a polite live region, since a copy that gives no feedback leaves the user guessing
/// whether it worked. Its words are the Copy and Copied of <see cref="BitStrings.Current"/> unless
/// <see cref="CopyText"/> and <see cref="CopiedText"/> say otherwise.
/// </remarks>
public partial class BitCodeBlock : BitComponentBase
{
    // How long the confirmation stays on the button after a copy.
    private static readonly TimeSpan _confirmationDuration = TimeSpan.FromSeconds(2);

    // The class each kind of token is drawn with, indexed by its kind (BitCodeHighlighter): the three letters BitCodeEditor
    // and the AI code block use too, under the prefix of the code block.
    private static readonly string?[] _tokenClasses =
    [
        null, "bit-cdb-kwd", "bit-cdb-typ", "bit-cdb-str", "bit-cdb-num", "bit-cdb-cmt", "bit-cdb-fnc", "bit-cdb-opr",
        "bit-cdb-pnc", "bit-cdb-prp", "bit-cdb-tag", "bit-cdb-atr", "bit-cdb-cst", "bit-cdb-ins", "bit-cdb-del",
        "bit-cdb-met", "bit-cdb-lab", "bit-cdb-vrb",
    ];

    private bool _copied;
    // The Code the confirmation showing is about, so a block handed another one takes it off.
    private string? _copiedCode;
    // Bumped by every confirmation put up or taken off, so a timer left running by an earlier copy stands down.
    private int _copyToken;
    // Bumped by every copy confirmed, which keys the text of the live region (see the markup).
    private int _copyCount;
    private ElementReference _codeElement;
    private readonly RenderFragment _renderCode;
    // Made once, so the diff keeps being handed the same callback. Left out of the markup (a default callback renders no
    // handler) unless CopyOnClick asks for it.
    private readonly EventCallback<MouseEventArgs> _handleBodyClick;

    // The code drawn, with every line ending a "\n" (see NormalizeLineEndings), and the text it was made from: the Code, or
    // the text of a content that is text alone.
    private string _code = string.Empty;
    private string? _codeFor;
    // The text of a ChildContent that renders text alone (code written inside the tag), or null for one holding markup of
    // its own, which is rendered as it is.
    private string? _contentText;
    // The highlighted spans of the code, and the normalized code (null for a content) and the Language they were made of.
    private List<BitCodeToken> _tokens = [];
    // The pieces the code is drawn in, in the order they are drawn, cut once per code: a render of the block for anything
    // else (a copy confirmed, the page around it) hands the same strings again.
    private readonly List<string> _pieces = [];
    private int _nextPiece;
    private bool _piecesOfTerminal;
    private string? _tokensCode;
    private string? _tokensLanguage;



    public BitCodeBlock()
    {
        // Held in a field rather than created per render, so the diff keeps being handed the same delegate.
        _renderCode = BuildCode;
        _handleBodyClick = EventCallback.Factory.Create<MouseEventArgs>(this, HandleBodyClick);
    }



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the code block component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple code block components
    /// through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitCodeBlockParams.ParamName)]
    public BitCodeBlockParams? CascadingParameters { get; set; }



    /// <summary>
    /// The code as markup, rendered in place of <see cref="Code"/>: code written right inside the tag, or code an app
    /// highlighted itself.
    /// </summary>
    /// <remarks>
    /// A content that is text alone - code written inside the tag, its angle brackets escaped (&amp;lt;) and its at signs
    /// doubled - is drawn as a <see cref="Code"/> is: highlighted in the <see cref="Language"/>, and with a prompt before each
    /// line of a <see cref="Terminal"/>. Its leading line breaks and its trailing white space are left out. A content
    /// holding elements or components of its own (code an app highlighted itself) is rendered as it is.
    /// <br />
    /// The copy puts <see cref="Code"/> on the clipboard where it is set, and otherwise the text of this content.
    /// </remarks>
    [Parameter, ResetClassBuilder] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the code block.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitCodeBlockClassStyles? Classes { get; set; }

    /// <summary>
    /// The code to show, which is also exactly what the copy puts on the clipboard.
    /// </summary>
    [Parameter, ResetClassBuilder] public string? Code { get; set; }

    /// <summary>
    /// The name of the copy button while what it copied is on the clipboard, which is also what screen readers are told
    /// after a copy.
    /// <br />
    /// The default value is <strong>null</strong>, which uses <see cref="BitStrings.Copied"/> of
    /// <see cref="BitStrings.Current"/> ("Copied").
    /// </summary>
    [Parameter] public string? CopiedText { get; set; }

    /// <summary>
    /// Copies the code when the code itself is clicked, as well as through the copy button.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// A click that ends a selection of a part of the code copies nothing, and neither does a double or a triple click
    /// selecting a word or a line, so the reader can still pick out a part of it. This is a shortcut for the pointer only: the copy button is what a keyboard and a screen reader reach, so it
    /// is best kept shown beside it.
    /// </remarks>
    [Parameter, ResetClassBuilder] public bool CopyOnClick { get; set; }

    /// <summary>
    /// The name of the copy button, which is what a screen reader reads out for it and what the pointer shows as its
    /// tooltip.
    /// <br />
    /// The default value is <strong>null</strong>, which uses <see cref="BitStrings.Copy"/> of
    /// <see cref="BitStrings.Current"/> ("Copy").
    /// </summary>
    [Parameter] public string? CopyText { get; set; }

    /// <summary>
    /// The language of the code, which the <see cref="Code"/> is highlighted in and which is shown as a label in the header
    /// (unless <see cref="ShowLanguage"/> is false).
    /// </summary>
    /// <remarks>
    /// The languages highlighted are C# (csharp, cs, c#), JavaScript and TypeScript (javascript, js, typescript, ts, jsx,
    /// tsx), JSON, HTML and the markup languages (html, xml, svg, razor, cshtml, xaml), CSS (css, scss, sass, less), SQL,
    /// Bash (bash, sh, shell, zsh, console), PowerShell (powershell, ps1, pwsh), Python, Go, Rust, Java and Kotlin, YAML,
    /// TOML and INI, and diff, by any of these names with case ignored. A language not among them is a label only, and
    /// the code is drawn as it is written. A <see cref="ChildContent"/> holding elements of its own is never highlighted.
    /// </remarks>
    [Parameter] public string? Language { get; set; }

    /// <summary>
    /// The height (any CSS length) past which the code scrolls.
    /// </summary>
    [Parameter, ResetStyleBuilder] public string? MaxHeight { get; set; }

    /// <summary>
    /// The callback raised after the code has been put on the clipboard.
    /// </summary>
    [Parameter] public EventCallback OnCopy { get; set; }

    /// <summary>
    /// The callback raised when the browser refuses to put the code on the clipboard.
    /// </summary>
    /// <remarks>
    /// A browser writes to the clipboard only shortly after a press of the user, and some (Safari) only while the press
    /// is still being handled - which a copy made after a round trip to the server (Blazor Server) may come too late for.
    /// The button then keeps saying what it offers to do; this callback lets the page say more than that.
    /// </remarks>
    [Parameter] public EventCallback OnCopyFailed { get; set; }

    /// <summary>
    /// Shows the button that copies the code.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ShowCopyButton { get; set; } = true;

    /// <summary>
    /// Shows the <see cref="Language"/> as a label in the header. Turned off, the code is still highlighted in it, and a
    /// block with no <see cref="Title"/> that is not a <see cref="Terminal"/> is drawn with no header at all.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ShowLanguage { get; set; } = true;

    /// <summary>
    /// Custom CSS styles for different parts of the code block.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitCodeBlockClassStyles? Styles { get; set; }

    /// <summary>
    /// Draws the code block as a terminal window: a dark surface in both color schemes, the three dots of a title bar,
    /// and a prompt before every line of <see cref="Code"/>.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// The prompt is drawn by the stylesheet (the --bit-CodeBlock-prompt variable), so it is neither selected nor copied
    /// with the commands. A <see cref="ChildContent"/> holding elements of its own is drawn as it is written, with no
    /// prompt.
    /// </remarks>
    [Parameter, ResetClassBuilder] public bool Terminal { get; set; }

    /// <summary>
    /// The title shown in the header of the code block - a file name, most of the time - which also names the code to a
    /// screen reader.
    /// </summary>
    [Parameter] public string? Title { get; set; }



    // The confirmation in the words in force.
    private string CopiedLabel => CopiedText ?? BitStrings.Current.Copied;

    // A code block given neither code nor content has nothing to put on the clipboard, and an empty Code is no code: a
    // copy of it would only empty the clipboard of the user.
    private bool HasNothingToCopy => string.IsNullOrEmpty(Code) && ChildContent is null;

    // A Code of one line (a command to run), whose floating copy button is centered in the block whatever its padding
    // and its type: the lines of a content are not known to the component.
    private bool IsSingleLine => DrawsCode && _code.Length > 0 && _code.AsSpan().TrimEnd('\n').IndexOf('\n') < 0;

    // Whether the block draws the code itself - a Code, or a content that is text alone - rather than a content of markup.
    private bool DrawsCode => ChildContent is null || _contentText is not null;



    protected override string RootElementClass => "bit-cdb";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Terminal, "bit-cdb-trm");

        parts.Add(CopyOnClick, "bit-cdb-coc");

        parts.Add(IsSingleLine, "bit-cdb-sln");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (MaxHeight.HasValue())
        {
            parts.Add($"--bit-cdb-mxh:{MaxHeight}");
        }
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        var singleLine = IsSingleLine;

        _contentText = ChildContent is null ? null : ReadText(ChildContent);

        NormalizeLineEndings(ChildContent is null ? Code : _contentText);

        // A content handed in as the same fragment may render other text than it did, with no parameter changed to
        // reset the classes: the one-line class follows the code drawn.
        if (IsSingleLine != singleLine)
        {
            ClassBuilder.Reset();
        }

        HighlightCode();

        // The confirmation is about the code that was copied: a block handed another code (a reused block of a list of
        // snippets), or made unavailable, no longer has a copy to show for itself.
        if (_copied && (Disabled || HasNothingToCopy || string.Equals(Code, _copiedCode, StringComparison.Ordinal) is false))
        {
            ClearCopied();
        }

        base.OnParametersSet();
    }



    // A line ending of "\r\n" written into the block keeps its "\r" as a character of the text, and an engine that copies
    // a selection of it turns that and the "\n" into a break each (Firefox), doubling every line. So the code is drawn
    // with "\n" alone - once per code, not per render. The copy button copies the Code as it was given.
    private void NormalizeLineEndings(string? text)
    {
        if (ReferenceEquals(_codeFor, text) || (text is not null && string.Equals(_codeFor, text, StringComparison.Ordinal))) return;

        _codeFor = text;
        _code = (text ?? string.Empty).ReplaceLineEndings("\n");
    }

    // The text a content renders when it renders text alone, read by running the fragment into a builder of its own: the
    // text of code written inside the tag (a markup frame of escaped text, a text frame for each expression in it), or
    // null as soon as an element, a component or a tag of markup shows it holds markup of its own.
    // The frames are read, never written or kept: the shape of a text frame and a markup frame is all this relies on
    // (BL0006 warns of the render tree types being internal to the framework's renderers).
#pragma warning disable BL0006
    private static string? ReadText(RenderFragment content)
    {
        using var builder = new RenderTreeBuilder();

        content(builder);

        var frames = builder.GetFrames();
        var text = new StringBuilder();

        for (var i = 0; i < frames.Count; i++)
        {
            var frame = frames.Array[i];

            switch (frame.FrameType)
            {
                case RenderTreeFrameType.Text:
                    text.Append(frame.TextContent);
                    break;

                case RenderTreeFrameType.Markup:
                    if (frame.MarkupContent.Contains('<')) return null;
                    text.Append(WebUtility.HtmlDecode(frame.MarkupContent));
                    break;

                // An @if or a @foreach of the content is a region, whose frames follow it.
                case RenderTreeFrameType.Region:
                    break;

                default:
                    return null;
            }
        }

        // The line break after the opening tag and the indentation before the closing one belong to the markup around the
        // code, not to the code.
        return text.ToString().TrimStart('\r', '\n').TrimEnd();
    }
#pragma warning restore BL0006

    // The code is highlighted once per Code and Language, not per render: a block re-rendered by its parent (a copy
    // confirmed, a page's state changed) keeps the spans it has. Content handed in as markup is the app's own.
    private void HighlightCode()
    {
        var code = DrawsCode ? _code : null;

        if (ReferenceEquals(_tokensCode, code) && string.Equals(_tokensLanguage, Language, StringComparison.Ordinal)) return;

        _pieces.Clear();
        _tokensCode = code;
        _tokensLanguage = Language;
        _tokens = BitCodeHighlighter.Highlight(code, Language);
    }

    private void BuildCode(RenderTreeBuilder builder)
    {
        var code = _code;
        var next = 0;

        // A terminal cuts the code at its lines as well.
        if (_piecesOfTerminal != Terminal)
        {
            _piecesOfTerminal = Terminal;
            _pieces.Clear();
        }

        _nextPiece = 0;

        if (Terminal is false)
        {
            BuildRange(builder, code, 0, code.Length, ref next);
            return;
        }

        // In a terminal each command line is a span of its own, whose prompt the stylesheet draws before it. The line
        // break stays inside the span it ends, so the text copied out of the block is exactly the code, and the prompt -
        // generated content - is never part of it. A blank line is a gap between the commands, with no prompt.
        var start = 0;

        while (start < code.Length)
        {
            var newline = code.IndexOf('\n', start);
            var end = newline < 0 ? code.Length : newline + 1;

            if (code.AsSpan(start, end - start).IsWhiteSpace())
            {
                builder.AddContent(0, GetPiece(code, start, end));
            }
            else
            {
                builder.OpenElement(1, "span");
                builder.AddAttribute(2, "class", "bit-cdb-lin");
                BuildRange(builder, code, start, end, ref next);
                builder.CloseElement();
            }

            start = end;
        }
    }

    private string GetPiece(string code, int start, int end)
    {
        if (_nextPiece == _pieces.Count) _pieces.Add(code[start..end]);

        return _pieces[_nextPiece++];
    }

    // Draws the code from start to end: the highlighted spans that fall in it, cut at its edges (a comment of several
    // lines in a terminal), and the plain text between them. next is the first span not yet drawn in full.
    private void BuildRange(RenderTreeBuilder builder, string code, int start, int end, ref int next)
    {
        var tokens = _tokens;
        var position = start;

        while (next < tokens.Count && tokens[next].Start < end)
        {
            var token = tokens[next];
            var from = Math.Max(token.Start, position);
            var to = Math.Min(token.End, end);

            if (from > position)
            {
                builder.AddContent(10, GetPiece(code, position, from));
            }

            if (to > from)
            {
                builder.OpenElement(11, "span");
                builder.AddAttribute(12, "class", _tokenClasses[token.Kind]);
                builder.AddContent(13, GetPiece(code, from, to));
                builder.CloseElement();

                position = to;
            }

            // A span running past the end of the range goes on in the next one.
            if (token.End > end) break;

            next++;
        }

        if (position < end)
        {
            builder.AddContent(14, GetPiece(code, position, end));
        }
    }

    private async Task HandleCopyButtonClick()
    {
        await Copy(fromClick: false);
    }

    private async Task HandleBodyClick(MouseEventArgs e)
    {
        if (CopyOnClick is false) return;

        // The second and third click of a double or a triple click are the reader selecting a word or a line. The first
        // one is told apart by the script, which waits out a double click before it copies.
        if (e.Detail > 1) return;

        await Copy(fromClick: true);
    }

    private async Task Copy(bool fromClick)
    {
        // A press that reaches the button while it is unavailable - a screen reader's click, a script - copies nothing.
        if (Disabled || HasNothingToCopy || IsDisposed) return;

        var code = Code;

        bool? copied;

        try
        {
            // An empty Code beside a content is no code, so the copy takes the text of the content: the text it is made of
            // when it is text alone, and otherwise the text the browser renders of it.
            copied = await _js.BitCodeBlockCopy(_codeElement, string.IsNullOrEmpty(code) ? _contentText : code, fromClick);
        }
        catch (JSDisconnectedException)
        {
            return; // the circuit is gone, and nobody is left to tell
        }
        catch (Exception)
        {
            copied = false;
        }

        // A click on the code that made a selection asked for no copy, so whatever shows stays as it is.
        if (IsDisposed || copied is null) return;

        if (copied is false)
        {
            // A clipboard that is not there to be written to leaves the button saying what it still offers to do, which
            // is the truth - a confirmation of an earlier copy still showing would claim this one worked, so it goes.
            if (_copied)
            {
                ClearCopied();

                StateHasChanged();
            }

            await OnCopyFailed.InvokeAsync();

            return;
        }

        // The parameters may have moved on while the browser was writing: a block handed another code, made
        // unavailable, or left with nothing to copy in the meantime has no copy of its current code to confirm - the
        // copy made is still reported.
        if (Disabled || HasNothingToCopy || string.Equals(Code, code, StringComparison.Ordinal) is false)
        {
            if (_copied)
            {
                ClearCopied();

                StateHasChanged();
            }

            await OnCopy.InvokeAsync();

            return;
        }

        // Each copy owns the confirmation it puts up, so the one before it running out does not take down the one that
        // has only just gone up.
        var token = ++_copyToken;

        _copied = true;
        _copiedCode = code;
        _copyCount++;

        StateHasChanged();

        await OnCopy.InvokeAsync();

        await Task.Delay(_confirmationDuration);

        if (IsDisposed || _copyToken != token) return;

        _copied = false;
        _copiedCode = null;

        StateHasChanged();
    }

    private void ClearCopied()
    {
        _copied = false;
        _copiedCode = null;
        _copyToken++;
    }
}
