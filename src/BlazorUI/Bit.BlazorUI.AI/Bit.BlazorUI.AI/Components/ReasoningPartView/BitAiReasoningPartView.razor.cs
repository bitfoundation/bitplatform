namespace Bit.BlazorUI;

/// <summary>
/// BitAiReasoningPartView is the collapsible panel that holds the reasoning of a model, rendered as Markdown.
/// </summary>
/// <remarks>
/// The panel is open while the model is still thinking, so the user sees progress rather than a spinner, and collapses
/// once the reasoning is complete (when <see cref="BitAiUiOptions.CollapseReasoning"/> is on), so it does not compete
/// with the answer. A user who opened or closed the panel by hand wins over both.
/// <br />
/// The panel follows the part itself, re-rendering at most once per <see cref="BitAiUiOptions.RenderInterval"/> while
/// the reasoning streams in, without waiting for the message around it to render again.
/// </remarks>
public partial class BitAiReasoningPartView : BitAiComponentBase
{
    private bool _open;
    private bool _userDecided;
    private bool _wasStreaming;
    private BitAiReasoningPart? _subscribed;



    // Whether the scrolling box this view draws has been reported to the page's watch (BitAiScrollStops).
    private BitAiScrollBoxReport _scrollBox;

    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the reasoning panel component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings (the classes and styles of its parts) to be
    /// applied to multiple reasoning panel components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiReasoningPartViewParams.ParamName)]
    public BitAiReasoningPartViewParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the reasoning panel.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiReasoningPartViewClassStyles? Classes { get; set; }

    /// <summary>
    /// The reasoning to render.
    /// </summary>
    [Parameter] public BitAiReasoningPart? Part { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the reasoning panel.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiReasoningPartViewClassStyles? Styles { get; set; }



    // "Reasoning" while the model thinks, "Thought for 12s" once it is done.
    private string Title(BitAiReasoningPart part) => part.Duration is { } duration && part.IsStreaming is false
        ? Strings.ReasonedFor(duration)
        : Strings.Reasoning;



    protected override string RootElementClass => "bit-airpv";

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

        // The body, drawn while the panel is open, is a box the reasoning scrolls in (data-bit-ai-scroll), which takes a tab stop while it has something to scroll.
        if (_open) await _scrollBox.ReportAsync(_js);
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        if (ReferenceEquals(_subscribed, Part) is false)
        {
            if (_subscribed is not null)
            {
                _subscribed.Changed -= OnPartChanged;
            }

            _subscribed = Part;
            _userDecided = false;

            if (_subscribed is { } part)
            {
                part.Changed += OnPartChanged;
                _wasStreaming = part.IsStreaming;
                _open = part.IsStreaming || Options.CollapseReasoning is false;
            }
        }

        ApplyAutoState(Part);

        base.OnParametersSet();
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



    // Raised on the transport's thread, while the renderer's may set Part to another part or to none: the part the change
    // came from is the one read, and only while it is still the one shown.
    private void OnPartChanged(BitAiMessagePart part)
    {
        if (part is BitAiReasoningPart reasoning && ReferenceEquals(reasoning, _subscribed)) ApplyAutoState(reasoning);

        RequestRender();
    }

    private void ApplyAutoState(BitAiReasoningPart? part)
    {
        if (part is null || _wasStreaming == part.IsStreaming) return;

        _wasStreaming = part.IsStreaming;

        // Streaming just finished: collapse unless the host wants reasoning visible or the user already made a choice.
        if (part.IsStreaming is false && _userDecided is false && Options.CollapseReasoning)
        {
            _open = false;
        }
    }

    private void OnUserToggled(bool open)
    {
        _open = open;
        _userDecided = true;
    }
}
