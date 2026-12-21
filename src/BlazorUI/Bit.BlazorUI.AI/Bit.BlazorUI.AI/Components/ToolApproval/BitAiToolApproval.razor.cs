namespace Bit.BlazorUI;

/// <summary>
/// BitAiToolApproval is the prompt shown when a tool call needs a human decision: allow once, allow always, or decline.
/// </summary>
/// <remarks>
/// Three choices rather than two: allowing once and allowing always are meaningfully different, and collapsing them
/// into one button forces users to either re-approve constantly or grant more than they meant to. A call that must be
/// confirmed every time is offered the two others only (<see cref="ShowApproveAlways"/>, or the call's own
/// <see cref="BitAiToolCallPart.AllowApproveAlways"/>), and a <see cref="DetailTemplate"/> shows what the call will do.
/// <br />
/// The prompt follows the risk the tool declares (<see cref="BitAiToolDefinition.Risk"/>): the allow button of a
/// <see cref="BitAiToolRisk.Destructive"/> tool is drawn in the error role and the prompt is washed with it, so the
/// answer that runs it never looks like the safe one. The decision goes to the <see cref="Session"/> when there is
/// one, and onto the <see cref="Call"/> itself otherwise.
/// <br />
/// A call is decided once: as a session refuses a decision on a call that is no longer waiting for one, so does the
/// prompt without a session, rather than moving a call that was declined back to pending.
/// </remarks>
public partial class BitAiToolApproval : BitAiComponentBase
{
    private bool _isDestructive;



    /// <summary>
    /// Gets or sets the cascading parameters for the tool approval component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple tool approval components
    /// through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiToolApprovalParams.ParamName)]
    public BitAiToolApprovalParams? CascadingParameters { get; set; }



    /// <summary>
    /// The text of the button that allows every later call of the tool as well. When null, the ApproveAlways of the
    /// strings is used.
    /// </summary>
    [Parameter] public string? ApproveAlwaysText { get; set; }

    /// <summary>
    /// The text of the button that allows the call once. When null, the Approve of the strings is used.
    /// </summary>
    [Parameter] public string? ApproveText { get; set; }

    /// <summary>
    /// The call awaiting a decision.
    /// </summary>
    [Parameter]
    public BitAiToolCallPart? Call { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the tool approval.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitAiToolApprovalClassStyles? Classes { get; set; }

    /// <summary>
    /// What is shown under the question and above the buttons, given the call: what the call will do, read from its
    /// arguments, so the reader decides on more than the name of the tool.
    /// </summary>
    [Parameter] public RenderFragment<BitAiToolCallPart>? DetailTemplate { get; set; }

    /// <summary>
    /// Raised after a decision, whether or not a session was supplied. A decision on a call that is no longer awaiting
    /// one - which the session refuses, and the prompt without a session ignores - raises nothing.
    /// </summary>
    [Parameter] public EventCallback<BitAiApprovalDecision> OnDecision { get; set; }

    /// <summary>
    /// The text of the button that declines the call. When null, the Reject of the strings is used.
    /// </summary>
    [Parameter] public string? RejectText { get; set; }

    /// <summary>
    /// The session that is waiting. Required for the decision to take effect.
    /// </summary>
    /// <remarks>
    /// Without one, the decision is recorded on the <see cref="Call"/> itself, which is what a custom layout that
    /// drives its own tool loop reads it from.
    /// </remarks>
    [Parameter] public BitAiChatSession? Session { get; set; }

    /// <summary>
    /// Offers to allow every later call of the tool as well. A call that does not allow it
    /// (<see cref="BitAiToolCallPart.AllowApproveAlways"/>) is never offered it, whatever this says.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ShowApproveAlways { get; set; } = true;

    /// <summary>
    /// Custom CSS styles for different parts of the tool approval.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitAiToolApprovalClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aitap";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(_isDestructive, "bit-aitap-dst");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The definition is resolved onto the call as it starts, which may be after the call was first handed here,
        // so the risk is read again on every render the parent asks for rather than only when the call changes.
        var isDestructive = Call?.Definition?.Risk is BitAiToolRisk.Destructive;
        if (_isDestructive != isDestructive)
        {
            _isDestructive = isDestructive;

            ClassBuilder.Reset();
        }

        base.OnParametersSet();
    }



    private string _DisplayName => Call?.Definition?.DisplayName ?? Call?.ToolName ?? string.Empty;

    private bool _ShowApproveAlways => ShowApproveAlways && Call is { AllowApproveAlways: true };

    private Task HandleOnReject() => DecideAsync(BitAiApprovalDecision.Rejected);

    private Task HandleOnApproveAlways() => DecideAsync(BitAiApprovalDecision.ApprovedAlways);

    private Task HandleOnApprove() => DecideAsync(BitAiApprovalDecision.Approved);

    private async Task DecideAsync(BitAiApprovalDecision decision)
    {
        if (Disabled || Call is null) return;

        if (Session is null)
        {
            // A call that has been decided (or has run, or was cancelled) is not decided again - the session refuses
            // the same (BitAiChatSession.Approve) - so a second answer never moves a declined call back to pending.
            if (Call.Status is not BitAiToolCallStatus.AwaitingApproval) return;

            Call.SetApproval(decision);
        }
        else if (Session.Approve(Call.ToolCallId, decision) is false)
        {
            // The session refused it: the call is no longer waiting for a decision, so there is none to report.
            return;
        }

        // Reported as the call recorded it, which allows a call that must be confirmed every time only once
        // (BitAiToolCallPart.SetApproval).
        await OnDecision.InvokeAsync(Call.Approval is BitAiApprovalDecision.Undecided ? decision : Call.Approval);
    }
}
