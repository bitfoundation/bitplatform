using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// BitAiMessageActions is the row under a finished assistant message: copy, regenerate and feedback, plus whatever
/// metadata the options in force choose to show (the model, the token usage, the time).
/// </summary>
/// <remarks>
/// The actions are revealed when the message they belong to is hovered or holds the focus, on a device that can hover;
/// on a touch screen, at phone width, under a preference for more contrast, and when <see cref="Pinned"/> is set, they
/// are always shown.
/// The metadata is always shown: the model by the name the registered <see cref="IBitAiModelCatalog"/> gives it, and
/// the time in the <see cref="BitAiUiOptions.TimeZone"/> in force, else in the browser's.
/// </remarks>
public partial class BitAiMessageActions : BitAiComponentBase
{
    private BitAiIconClassesCache<BitButtonClassStyles> _readAloudButtonClasses;
    private BitAiIconClassesCache<BitButtonClassStyles> _regenerateButtonClasses;
    private BitAiReadAloud? _subscribedReadAloud;
    private bool _renderedReading;
    private bool _renderedFailed;
    private BitAiIconClassesCache<BitButtonClassStyles> _positiveButtonClasses;
    private BitAiIconClassesCache<BitButtonClassStyles> _negativeButtonClasses;
    private TimeZoneInfo? _browserTimeZone;
    private bool _browserTimeZoneAsked;
    // The text of the message, and the message and version it was read at (see _Text).
    private string _text = string.Empty;
    private BitAiMessage? _textOf;
    private int _textVersion;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the message actions component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple message actions
    /// components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiMessageActionsParams.ParamName)]
    public BitAiMessageActionsParams? CascadingParameters { get; set; }

    // The reader a chat cascades to everything inside it (BitAiChat.AllowReadAloud), unless one is handed over directly.
    [CascadingParameter] private BitAiReadAloud? CascadedReadAloud { get; set; }



    /// <summary>
    /// Offers regeneration of the message. Only the newest assistant message should offer it, since regenerating an older
    /// one discards everything after it.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool CanRegenerate { get; set; } = true;

    /// <summary>
    /// Custom CSS classes for different parts of the message actions.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiMessageActionsClassStyles? Classes { get; set; }

    /// <summary>
    /// The extra buttons appended to the row of actions.
    /// </summary>
    [Parameter] public RenderFragment? ExtraActionsTemplate { get; set; }

    /// <summary>
    /// The message these actions belong to.
    /// </summary>
    [Parameter] public BitAiMessage? Message { get; set; }

    /// <summary>
    /// The callback for when the user records feedback, so a host can persist it.
    /// </summary>
    [Parameter] public EventCallback<BitAiFeedbackKind> OnFeedback { get; set; }

    /// <summary>
    /// Keeps the actions visible rather than revealing them on hover.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool Pinned { get; set; }

    /// <summary>
    /// What reads the message aloud, which offers the "Read aloud" action. When null, the one cascaded by an ancestor -
    /// a <see cref="BitAiChat"/> with <see cref="BitAiChat.AllowReadAloud"/> on - is used, and with none the action is not
    /// offered.
    /// </summary>
    [Parameter] public BitAiReadAloud? ReadAloud { get; set; }

    /// <summary>
    /// The session, which enables regeneration.
    /// </summary>
    [Parameter] public BitAiChatSession? Session { get; set; }

    /// <summary>
    /// Shows the thumbs up and down buttons.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ShowFeedback { get; set; } = true;

    /// <summary>
    /// Custom CSS styles for different parts of the message actions.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiMessageActionsClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aimac";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Pinned, "bit-aimac-pin");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();

        // The button follows the reader - a reading of this message starting, ending or being stopped from elsewhere -
        // so it listens to the one in force, and only to that one.
        var readAloud = _ReadAloud;
        _renderedReading = readAloud?.IsReading(Message) is true;
        _renderedFailed = readAloud?.HasFailed(Message) is true;

        if (ReferenceEquals(readAloud, _subscribedReadAloud)) return;

        if (_subscribedReadAloud is not null) _subscribedReadAloud.Changed -= OnReadAloudChanged;

        _subscribedReadAloud = readAloud;

        if (readAloud is not null) readAloud.Changed += OnReadAloudChanged;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The browser wakes the player inside the press of the button (data-bit-ai-read-aloud) once the reader has asked
        // it to listen for them, which only the first actions of a reader to render with the button ask.
        if (_subscribedReadAloud is { } readAloud && Options.ShowMessageActions && IsDisposed is false)
        {
            await readAloud.PrepareAsync();
        }

        // The time is first drawn in the zone of the process, and in the browser's once it has answered - which only a
        // rendered component can ask, and only one that shows the time with no zone of the options to show it in needs to.
        if (_browserTimeZoneAsked || Options.ShowTimestamps is false || Options.TimeZone is not null) return;

        _browserTimeZoneAsked = true;

        _browserTimeZone = await BitAiBrowserTimeZone.GetAsync(_js);

        if (_browserTimeZone is not null && IsDisposed is false)
        {
            StateHasChanged();
        }
    }



    private BitAiReadAloud? _ReadAloud => ReadAloud ?? CascadedReadAloud;

    // The text the copy button copies. A message of more than one part puts it together anew on each read, and the row
    // renders with every render of the message that holds it, so it is read again only once the message has changed -
    // every change of a part or of the parts moves its Version (A11.1 of docs/plans/Performance/06-ai.md). The same
    // string handed to the copy button again is also found unchanged at once, where a new one was compared with the old
    // character by character. The version is read first, so a change made while the text is being put together is read
    // on the next render.
    private string _Text
    {
        get
        {
            if (Message is not { } message) return string.Empty;

            var version = message.Version;

            if (ReferenceEquals(message, _textOf) is false || version != _textVersion)
            {
                _textOf = message;
                _textVersion = version;
                _text = message.GetText();
            }

            return _text;
        }
    }

    // None of the glyphs is one of the core font's, so they are drawn from this package's own subset (see
    // BitAiIconClasses), and each button is handed the same classes while the app's own and its glyph stay the same.
    private BitButtonClassStyles _ReadAloudButtonClasses =>
        _readAloudButtonClasses.Get(_ReadAloud?.IsReading(Message) is true ? "bit-icon-ai bit-icon-ai--StopSolid" : "bit-icon-ai bit-icon-ai--ReadOutLoud",
                                    Classes?.ReadAloudButton,
                                    BitAiIconClasses.With);

    private BitButtonClassStyles _RegenerateButtonClasses =>
        _regenerateButtonClasses.Get("bit-icon-ai bit-icon-ai--Refresh", Classes?.RegenerateButton, BitAiIconClasses.With);

    private BitButtonClassStyles _PositiveButtonClasses =>
        _positiveButtonClasses.Get(Message?.Feedback is BitAiFeedbackKind.Positive ? "bit-icon-ai bit-icon-ai--LikeSolid" : "bit-icon-ai bit-icon-ai--Like",
                                   Classes?.FeedbackButton,
                                   BitAiIconClasses.With);

    private BitButtonClassStyles _NegativeButtonClasses =>
        _negativeButtonClasses.Get(Message?.Feedback is BitAiFeedbackKind.Negative ? "bit-icon-ai bit-icon-ai--DislikeSolid" : "bit-icon-ai bit-icon-ai--Dislike",
                                   Classes?.FeedbackButton,
                                   BitAiIconClasses.With);

    // A reply names its model by the id the provider knows it by; a reader knows it by the name the model picker shows,
    // the one the catalog gives it - the cascaded one (BitAiServices.ModelCatalog), else the registered one. A model the
    // catalog does not list, or an app with none, shows its id.
    private string? _ModelName
    {
        get
        {
            if (Message?.Metadata?.ModelId is not { Length: > 0 } id) return null;

            var catalog = GetAiService<IBitAiModelCatalog>();

            return catalog?.FindModel(id)?.Name is { Length: > 0 } name ? name : id;
        }
    }

    // The time the message was written, in the zone of the options in force - else the browser's (BitAiBrowserTimeZone),
    // and the local zone of the process until the browser has said which that is.
    private string _Time => Message is null ? string.Empty : ((Options.TimeZone ?? _browserTimeZone) is { } zone ? TimeZoneInfo.ConvertTime(Message.CreatedAt, zone) : Message.CreatedAt.ToLocalTime()).ToString("t");

    // The same moment for machines: a valid global date and time, in UTC, whatever zone it is shown in.
    private string _Instant => Message is null ? string.Empty : Message.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private async Task ToggleReadAloudAsync()
    {
        if (Disabled || Message is null || _ReadAloud is not { } readAloud) return;

        await readAloud.ToggleAsync(Message);
    }

    // Raised for every change of the reader, which drives the buttons of every reply: only the actions whose button it
    // changes render again, so a reading starting does not re-render every reply of a long transcript.
    private void OnReadAloudChanged()
    {
        var reading = _ReadAloud?.IsReading(Message) is true;
        var failed = _ReadAloud?.HasFailed(Message) is true;
        if (reading == _renderedReading && failed == _renderedFailed) return;

        _renderedReading = reading;
        _renderedFailed = failed;
        RequestRender();
    }

    private async Task RegenerateAsync()
    {
        if (Disabled || Session is null || Message is null) return;

        await Session.RegenerateAsync(Message.MessageId);
    }

    // Pressing the button of the feedback already recorded withdraws it.
    private async Task SetFeedbackAsync(BitAiFeedbackKind feedback)
    {
        if (Disabled || Message is null) return;

        var next = Message.Feedback == feedback ? BitAiFeedbackKind.None : feedback;

        Message.SetFeedback(next);

        await OnFeedback.InvokeAsync(next);
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        if (_subscribedReadAloud is not null)
        {
            _subscribedReadAloud.Changed -= OnReadAloudChanged;
            _subscribedReadAloud = null;
        }

        await base.DisposeAsync(disposing);
    }
}
