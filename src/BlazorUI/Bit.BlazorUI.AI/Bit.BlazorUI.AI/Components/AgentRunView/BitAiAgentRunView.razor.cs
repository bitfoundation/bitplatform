namespace Bit.BlazorUI;

/// <summary>
/// BitAiAgentRunView makes a multi-step agent run legible: what it is trying to do, which step it is on, what each step
/// produced, and what it needs from the user.
/// </summary>
/// <remarks>
/// The whole point of this component is that a spinner is not an acceptable answer to "what is it doing". Every step
/// is visible (a <see cref="BitAiAgentStepView"/> each), with its own state and timing, and the clock keeps moving while
/// the run does, so a stalled run looks stalled. When the run asks the user something it shows the question with the
/// suggested answers and a field for an answer of the user's own, and hands the answer to <see cref="OnRespond"/> - or,
/// without one, to the <see cref="Session"/>. Once the run takes the answer the question goes, and the list of the steps
/// takes the focus the question had.
/// </remarks>
public partial class BitAiAgentRunView : BitAiComponentBase
{
    // The paces a timer keeps: it counts whole milliseconds, and waits no longer than this.
    private static readonly TimeSpan _MinClockPace = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan _MaxClockPace = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    private readonly object _gate = new();
    private readonly Dictionary<string, object> _answerInputAttributes;
    private BitAiAgentRun? _subscribed;
    private System.Threading.Timer? _clock;
    private TimeSpan _clockInterval;
    private bool _answering;
    private string? _draft;
    private string _PromptId => field ??= $"{UniqueId}-prm";

    // The answer takes the question away with the control the focus was on, so the steps take the focus once the render
    // that drops the question is on the page (see RespondAsync and OnAfterRenderAsync).
    private bool _focusSteps;
    private bool _promptRendered;
    private ElementReference _steps;



    public BitAiAgentRunView()
    {
        // The field answering the question is named by the question itself, whose id is the component's own.
        _answerInputAttributes = new() { ["aria-labelledby"] = string.Empty };
    }



    /// <summary>
    /// Gets or sets the cascading parameters for the agent run view component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings (the pace of the clock, and the look) to be applied
    /// to multiple agent run view components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiAgentRunViewParams.ParamName)]
    public BitAiAgentRunViewParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the agent run view.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitAiAgentRunViewClassStyles? Classes { get; set; }

    /// <summary>
    /// How often the elapsed time is refreshed while the run is active. A new interval takes effect at once. Zero, a
    /// negative interval or <see cref="Timeout.InfiniteTimeSpan"/> turns the clock off - the elapsed time then moves only
    /// as the run changes - and an interval shorter than a millisecond is kept as one.
    /// <br />
    /// The default value is <strong>one second</strong>.
    /// </summary>
    [Parameter] public TimeSpan ClockInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The callback for when the user answers a pending question. When set, the answer is handed to the callback alone
    /// and the <see cref="Session"/> is not called, so one answer is never delivered twice.
    /// </summary>
    [Parameter] public EventCallback<string> OnRespond { get; set; }

    /// <summary>
    /// The run to render.
    /// </summary>
    [Parameter]
    public BitAiAgentRun? Run { get; set; }

    /// <summary>
    /// The session, used to answer a blocked run when <see cref="OnRespond"/> is not set, and to show the tool calls of
    /// the steps by name.
    /// </summary>
    [Parameter] public BitAiChatSession? Session { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the agent run view.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitAiAgentRunViewClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aiarv";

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

    protected override void OnInitialized()
    {
        _answerInputAttributes["aria-labelledby"] = _PromptId;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        if (ReferenceEquals(_subscribed, Run) is false)
        {
            if (_subscribed is not null) _subscribed.Changed -= OnRunChanged;
            _subscribed = Run;
            if (_subscribed is not null) _subscribed.Changed += OnRunChanged;
            _draft = string.Empty;

            // The focus an answer meant to hand to the steps belongs to the run it answered: another run - or none, whose
            // render returns before it says whether a question is on the page - never takes it.
            _focusSteps = false;
            _promptRendered = false;
        }

        SyncClock();

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The question an answer was given to is off the page now, and the button or the field that had the focus with
        // it, which would leave the focus to the page: the steps, where the run goes on, take it instead.
        if (_focusSteps && _promptRendered is false)
        {
            _focusSteps = false;

            await FocusStepsAsync();
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        lock (_gate)
        {
            _clock?.Dispose();
            _clock = null;
        }

        if (_subscribed is not null) _subscribed.Changed -= OnRunChanged;
        _subscribed = null;

        await base.DisposeAsync(disposing);
    }



    private void OnRunChanged(BitAiAgentRun run)
    {
        SyncClock();
        RequestRender();
    }

    /// <summary>
    /// Runs a clock while the run is in progress so the elapsed time moves, and stops it the moment the run ends so a
    /// finished run costs nothing to keep on screen.
    /// </summary>
    private void SyncClock()
    {
        var run = _subscribed;
        var active = IsDisposing is false && run is not null && run.CompletedAt is null && run.Status is not BitAiAgentRunStatus.Idle;
        var pace = active ? _ClockPace : null;

        lock (_gate)
        {
            if (pace is { } interval && _clock is null && IsDisposing is false)
            {
                _clockInterval = interval;
                _clock = new System.Threading.Timer(_ => RequestRender(), null, _clockInterval, _clockInterval);
            }
            else if (pace is { } changed && _clock is not null && _clockInterval != changed)
            {
                // A pace changed while the run is under way takes effect at once, not with the next run.
                _clockInterval = changed;
                _clock.Change(_clockInterval, _clockInterval);
            }
            else if (pace is null && _clock is not null)
            {
                _clock.Dispose();
                _clock = null;
            }
        }
    }

    // The pace the clock keeps, or none while the ClockInterval turns it off (zero, negative, or Timeout.InfiniteTimeSpan).
    // A timer counts whole milliseconds, and takes a period of none for a single tick, so a shorter interval is kept as one
    // millisecond; one longer than a timer waits is kept as the longest it does.
    private TimeSpan? _ClockPace
    {
        get
        {
            if (ClockInterval <= TimeSpan.Zero) return null;

            if (ClockInterval < _MinClockPace) return _MinClockPace;

            return ClockInterval > _MaxClockPace ? _MaxClockPace : ClockInterval;
        }
    }

    private async Task FocusStepsAsync()
    {
        if (IsDisposing) return;

        try
        {
            // The list stays where it is on the page, right above where the question was, so focusing it scrolls nothing.
            await _steps.FocusAsync(preventScroll: true);
        }
        catch (JSDisconnectedException) { } // the circuit is gone, and the page with it
        catch (OperationCanceledException) { }
        catch (JSException) { } // a list taken off the page in the meantime has nothing to focus
    }

    private Task HandleOnAnswerEnter(KeyboardEventArgs e) =>
        string.IsNullOrWhiteSpace(_draft) ? Task.CompletedTask : RespondAsync(_draft);

    private async Task RespondAsync(string? answer)
    {
        if (Disabled || _answering || Run is null || string.IsNullOrWhiteSpace(answer)) return;

        _answering = true;

        // Set before the answer is handed on: the run may take it, and drop the question, in a render while the session
        // is still streaming the turn it continues (see OnAfterRenderAsync).
        _focusSteps = true;

        try
        {
            // Either the application's callback or the session, never both: with both wired a single tap would resolve
            // the run twice and append the answer twice.
            if (OnRespond.HasDelegate)
            {
                await OnRespond.InvokeAsync(answer);
            }
            else if (Session is not null)
            {
                // A session still streaming the turn that asked refuses the answer (null): the draft is kept, so the
                // answer is not lost and can be sent again once the turn has ended.
                if (await Session.RespondToAgentAsync(Run.RunId, answer) is null) return;
            }

            _draft = string.Empty;
        }
        finally
        {
            _answering = false;

            // An answer the run did not take leaves the question - and the focus - where they were.
            if (_subscribed?.Status is BitAiAgentRunStatus.WaitingForInput) _focusSteps = false;
        }
    }
}
