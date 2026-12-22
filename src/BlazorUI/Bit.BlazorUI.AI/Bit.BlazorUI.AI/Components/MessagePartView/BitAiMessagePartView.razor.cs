namespace Bit.BlazorUI;

/// <summary>
/// BitAiMessagePartView renders one part of a message with the view of its kind, and re-renders only when that part
/// changes.
/// </summary>
/// <remarks>
/// This component is where the streaming performance of a conversation comes from. It subscribes to the part rather
/// than to the message, so a token arriving in the last paragraph of a long answer re-renders that part alone, not the
/// tool cards, code blocks and citations above it - and at most once per <see cref="BitAiUiOptions.RenderInterval"/>.
/// Inside the part, the <see cref="BitAiMarkdownView"/> draws each block of its text apart, so only the block still
/// being written is drawn again. The built-in views of a reasoning part and of a tool call follow their part themselves,
/// so this view leaves their changes to them - a tool call's only until the options hide the call or show it again - and
/// each change is drawn once.
/// <br />
/// A renderer registered for the kind of the part with
/// <see cref="BitAiRendererRegistry.RegisterPart(string, BitAiMessagePartRenderer)"/> replaces the built-in view,
/// inside a <see cref="BitAiRendererBoundary"/>. A part of a kind this view does not know is shown as its text when it
/// carries one.
/// <br />
/// A <see cref="BitAiCitationPart"/> is drawn as the <see cref="BitAiSourceCard"/> of its source, with the quote and
/// the locator of the citation under it. A part there is nothing to draw for - a part of an unknown kind that carries
/// no text, or a tool call the options hide (<see cref="BitAiUiOptions.ToolCallDisplay"/>) - renders nothing at all, not
/// even the root element, so it leaves no empty box among the parts of the message.
/// </remarks>
public partial class BitAiMessagePartView : BitAiComponentBase
{
    private RenderFragment? _custom;
    private BitAiMessagePart? _subscribed;
    // Whether a parameter pass asked for the render about to be decided on (see ShouldRender).
    private bool _parametersPassed;
    // Whether the tool call drawn last was hidden by the options, null for any other part.
    private bool? _drawnHidden;
    // The citations a sources part lists (GetCitations), and the citations and the list of ids they were picked from.
    private IReadOnlyList<BitAiCitation> _picked = [];
    private IReadOnlyList<BitAiCitation>? _pickedFrom;
    private IReadOnlyList<string>? _pickedBy;
    private int _pickedByCount;





    /// <summary>
    /// Gets or sets the cascading parameters for the message part view component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple message part view
    /// components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiMessagePartViewParams.ParamName)]
    public BitAiMessagePartViewParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the message part view.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitAiMessagePartViewClassStyles? Classes { get; set; }

    /// <summary>
    /// The conversation, when rendering inside one. An artifact part is resolved against it.
    /// </summary>
    [Parameter] public BitAiConversation? Conversation { get; set; }

    /// <summary>
    /// The message the part belongs to.
    /// </summary>
    [Parameter]
    public BitAiMessage? Message { get; set; }

    /// <summary>
    /// Raised when the user activates a citation inside this part: a citation chip of a text part, or the card of a
    /// citation part.
    /// </summary>
    /// <remarks>
    /// While it is not set, the card of a citation part is a link to its source instead.
    /// </remarks>
    [Parameter] public EventCallback<BitAiCitation> OnCitationClick { get; set; }

    /// <summary>
    /// The part to render.
    /// </summary>
    [Parameter]
    public BitAiMessagePart? Part { get; set; }

    /// <summary>
    /// The session driving the conversation, when there is one. A tool call hands its approval decisions to it.
    /// </summary>
    [Parameter] public BitAiChatSession? Session { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the message part view.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitAiMessagePartViewClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aimpv";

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

        _parametersPassed = true;

        // A part is drawn as a part of its message, so without either there is nothing to draw (see the razor file).
        _custom = Part is null || Message is null
            ? null
            : Renderers.FindPart(Part.Kind)?.Invoke(new BitAiMessagePartContext(Part, Message, Conversation, Session));

        // The built-in view of a reasoning part follows the part itself, and this view draws nothing of it beyond hosting
        // it: listening too would draw the part twice per change, once through this view and once through its own render
        // (A6 of docs/plans/Performance). Every other part is listened to - a renderer of the app's, and a view that is
        // handed the part again by this one.
        var follow = _custom is null && Part is BitAiReasoningPart ? null : Part;

        if (ReferenceEquals(_subscribed, follow) is false)
        {
            if (_subscribed is not null)
            {
                _subscribed.Changed -= OnPartChanged;
            }

            _subscribed = follow;

            if (_subscribed is not null)
            {
                _subscribed.Changed += OnPartChanged;
            }
        }

        base.OnParametersSet();
    }

    // A render the part asked for, of a tool call drawn by its built-in view, goes ahead only when the change hides the
    // call or shows it again: the card follows the call itself, so drawing it through this view as well would draw every
    // change twice (A6). Every other render goes ahead as before.
    protected override bool ShouldRender()
    {
        if (base.ShouldRender() is false) return false;

        // Asked as the pass requests its render, so it is cleared here whatever the answer: a skipped render must not
        // leave a later change's render taken for a pass.
        if (_parametersPassed)
        {
            _parametersPassed = false;
            return true;
        }

        return _custom is not null || Part is not BitAiToolCallPart call || IsHidden(call) != _drawnHidden;
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        if (_subscribed is not null)
        {
            _subscribed.Changed -= OnPartChanged;
            _subscribed = null;
        }

        await base.DisposeAsync(disposing);
    }



    // Raised on whatever thread the transport streams on, so it only asks for a render, which is coalesced with every
    // other change of the same frame interval.
    private void OnPartChanged(BitAiMessagePart part) => RequestRender();

    // Called as each render starts, the first included, which ShouldRender is not asked about - so the pass that asked for
    // it is done with here too.
    private void NoteDrawn()
    {
        _parametersPassed = false;
        _drawnHidden = _custom is null && Part is BitAiToolCallPart call ? IsHidden(call) : null;
    }

    private bool IsHidden(BitAiToolCallPart call) => BitAiToolCallDisplays.Resolve(Options, call) is BitAiToolCallDisplay.Hidden;

    // The citations a sources part lists, picked again only for other citations of the message (a new list each time one
    // is added) or another list of ids (or the same one grown): handed the same list, the source list lists nothing again.
    private IReadOnlyList<BitAiCitation> GetCitations(BitAiSourcesPart part)
    {
        if (Message is null) return [];

        var all = Message.Citations;
        if (part.CitationIds is not { Count: > 0 } ids) return all;

        if (ReferenceEquals(all, _pickedFrom) && ReferenceEquals(ids, _pickedBy) && ids.Count == _pickedByCount) return _picked;

        _picked = all.Where(c => ids.Contains(c.CitationId)).ToArray();
        _pickedFrom = all;
        _pickedBy = ids;
        _pickedByCount = ids.Count;

        return _picked;
    }

    // The number the message gave the citation when it was added to it (BitAiMessage.AddCitation), which the chips of its
    // text and its source list show too; the citation's own, if any, when the message does not hold it.
    private int? NumberOf(BitAiCitation citation)
    {
        if (Message is null) return citation.Number;

        var all = Message.Citations;
        for (var i = 0; i < all.Count; i++)
        {
            if (all[i].CitationId == citation.CitationId) return all[i].Number ?? citation.Number;
        }

        return citation.Number;
    }
}
