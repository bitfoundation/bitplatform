using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// BitAiTextPartView renders a text part of a message as Markdown, with its anchored citations woven into the text.
/// </summary>
/// <remarks>
/// Anchored citations carry character offsets rather than markers. Inserting a marker at each offset before parsing is
/// what lets a superscript land mid-sentence where the claim actually sits, instead of being appended as a footnote
/// nobody connects to anything. A citation whose span ends inside code is left to the source list, since a marker
/// dropped there would be rendered literally and could break the code.
/// </remarks>
public partial class BitAiTextPartView : BitAiComponentBase
{
    private string? _source;
    private BitAiTextPart? _sourcePart;
    private BitAiMessage? _sourceMessage;
    private int _sourceVersion = -1;
    private int _citationCount = -1;
    private bool _sourceWoven;



    /// <summary>
    /// Gets or sets the cascading parameters for the text part view component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings (the classes and styles of its parts) to be
    /// applied to multiple text part view components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiTextPartViewParams.ParamName)]
    public BitAiTextPartViewParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the text part view.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiTextPartViewClassStyles? Classes { get; set; }

    /// <summary>
    /// The message the part belongs to, whose citations the markers of the text resolve against. Without one the text
    /// is shown with no citation markers.
    /// </summary>
    [Parameter] public BitAiMessage? Message { get; set; }

    /// <summary>
    /// The callback for when the user activates an inline citation marker.
    /// </summary>
    [Parameter] public EventCallback<BitAiCitation> OnCitationClick { get; set; }

    /// <summary>
    /// The part to render.
    /// </summary>
    [Parameter] public BitAiTextPart? Part { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the text part view.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiTextPartViewClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aitpv";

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

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The text is woven again only when the part or the citations of its message changed: comparing two versions is
        // what keeps a re-render of the message from rebuilding every text part in it. A part or a message of its own
        // (the view reused for another one, whose version may well be the same number) and the inline citations turned on
        // or off change it too.
        var weave = Options.InlineCitations;
        var citationCount = Message?.Citations.Count ?? 0;
        if (Part is not null
            && (ReferenceEquals(_sourcePart, Part) is false
                || ReferenceEquals(_sourceMessage, Message) is false
                || _sourceVersion != Part.Version
                || _citationCount != citationCount
                || _sourceWoven != weave))
        {
            _sourcePart = Part;
            _sourceMessage = Message;
            _sourceVersion = Part.Version;
            _citationCount = citationCount;
            _sourceWoven = weave;
            _source = weave && Message is not null ? WithCitationMarkers(Part, Message) : Part.Text;
        }

        base.OnParametersSet();
    }



    /// <summary>
    /// Inserts numbered markers at the end of every citation span that falls inside this part.
    /// </summary>
    /// <remarks>
    /// Spans that reach past the text received so far are skipped: during streaming they will be
    /// valid a moment later, and inserting them early would place a marker in the wrong sentence. A span ending
    /// before the text starts (a negative offset, from a transport or a saved conversation) is never valid, and is
    /// left to the source list.
    /// <br />
    /// A streamed part is woven again for every frame its text grows in, so this is one pass (A11.2 of
    /// docs/plans/Performance/06-ai.md): a part that none of the citations anchor in is handed back as it is, with
    /// nothing allocated; else the citations it anchors are put in the order of their offsets, the text is read for code
    /// once, up to the last of them, and the woven text is written straight into a string of its final length.
    /// </remarks>
    private static string WithCitationMarkers(BitAiTextPart part, BitAiMessage message)
    {
        var text = part.Text;
        var citations = message.Citations;
        var partId = part.PartId;

        var count = 0;
        for (var i = 0; i < citations.Count; i++)
        {
            if (Anchors(citations[i], partId, text.Length)) count++;
        }

        if (count == 0) return text;

        var anchored = new BitAiCitation[count];
        count = 0;
        for (var i = 0; i < citations.Count; i++)
        {
            if (Anchors(citations[i], partId, text.Length)) anchored[count++] = citations[i];
        }

        // From the start of the text on, and the markers of one offset from the lowest number up, which leaves them
        // reading "[1][2]".
        if (count > 1) Array.Sort(anchored, ByOffsetThenNumber);

        // The citations whose span ends inside code are dropped, and the rest kept in front, in their order.
        var scanner = new CodeScanner(text);
        var kept = 0;
        var length = text.Length;
        for (var i = 0; i < count; i++)
        {
            var citation = anchored[i];
            if (scanner.IsInsideCodeAt(citation.EndIndex!.Value)) continue;

            anchored[kept++] = citation;
            length += MarkerLength(citation.Number);
        }

        if (kept == 0) return text;

        return string.Create(length, (text, anchored, kept), static (destination, state) =>
        {
            var (text, anchored, kept) = state;
            var copied = 0;
            var written = 0;
            for (var i = 0; i < kept; i++)
            {
                var citation = anchored[i];
                var end = citation.EndIndex!.Value;

                text.AsSpan(copied, end - copied).CopyTo(destination[written..]);
                written += end - copied;
                copied = end;

                destination[written++] = '[';
                if (citation.Number is { } number)
                {
                    number.TryFormat(destination[written..], out var digits, default, CultureInfo.InvariantCulture);
                    written += digits;
                }
                destination[written++] = ']';
            }

            text.AsSpan(copied).CopyTo(destination[written..]);
        });
    }

    // A citation anchored in the part (or in every part, naming none) whose span ends within the text received so far.
    private static bool Anchors(BitAiCitation citation, string partId, int length) =>
        citation.IsAnchored
        && (citation.PartId is null || citation.PartId == partId)
        && citation.EndIndex is { } end && end >= 0 && end <= length;

    private static readonly Comparison<BitAiCitation> ByOffsetThenNumber = static (x, y) =>
    {
        var byOffset = x.EndIndex!.Value.CompareTo(y.EndIndex!.Value);

        return byOffset != 0 ? byOffset : Nullable.Compare(x.Number, y.Number);
    };

    // "[n]": the brackets, and the digits of the number (none for a citation that has none yet).
    private static int MarkerLength(int? number)
    {
        if (number is not { } value) return 2;

        Span<char> digits = stackalloc char[11];
        value.TryFormat(digits, out var written, default, CultureInfo.InvariantCulture);

        return 2 + written;
    }

    /// <summary>
    /// A marker dropped inside a code span or fenced block would be rendered literally and could
    /// break the code, so citations whose span ends inside code are shown in the source list only.
    /// </summary>
    internal static bool IsInsideCode(string text, int index) => new CodeScanner(text).IsInsideCodeAt(index);



    // Reads a text for code from its start on, and answers for offsets asked in ascending order: each question goes on
    // from where the one before it stopped, so the offsets of all the citations of a part cost one read of the text up to
    // the last of them. The steps it takes are the same whichever offset it stops at, so going on from an earlier one
    // ends exactly where reading from the start would.
    private struct CodeScanner(string text)
    {
        private int _at;
        private bool _fenceOpen;
        private bool _inlineOpen;

        public bool IsInsideCodeAt(int index)
        {
            var limit = Math.Min(index, text.Length);
            var i = _at;
            while (i < limit)
            {
                // Only a backtick changes anything, and a line break only while a code span is open, so the text between
                // them is skipped in one search.
                var rest = text.AsSpan(i, limit - i);
                var next = _inlineOpen ? rest.IndexOfAny('`', '\n') : rest.IndexOf('`');
                if (next < 0)
                {
                    i = limit;
                    break;
                }

                i += next;

                if (text[i] == '`')
                {
                    var run = 0;
                    while (i + run < text.Length && text[i + run] == '`') run++;
                    var atLineStart = i == 0 || text[i - 1] == '\n';
                    if (run >= 3 && atLineStart) _fenceOpen = _fenceOpen is false;
                    else if (_fenceOpen is false) _inlineOpen = _inlineOpen is false;
                    i += run;
                    continue;
                }

                // A code span cannot cross a blank line; an unmatched backtick closes at the paragraph end.
                if (i + 1 < text.Length && text[i + 1] == '\n') _inlineOpen = false;
                i++;
            }

            _at = i;

            return _fenceOpen || _inlineOpen;
        }
    }
}
