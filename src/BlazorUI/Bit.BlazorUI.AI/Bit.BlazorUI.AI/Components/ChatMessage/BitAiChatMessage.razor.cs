namespace Bit.BlazorUI;

/// <summary>
/// BitAiChatMessage is one message of a conversation, laid out by role: a user turn as a bubble at the end of the line,
/// an assistant turn as full-width prose with its parts, sources and actions, and a system note as a centered pill.
/// </summary>
/// <remarks>
/// The message is subscribed to for structural changes only. Content changes inside a part are handled by that part's
/// own component, so a streaming token does not re-render this subtree.
/// </remarks>
public partial class BitAiChatMessage : BitAiComponentBase
{
    private bool _editing;
    private bool _generating;
    private bool _focusEditButton;
    private bool _awaitingContent;
    private bool _awaitingDecision;
    private string? _draft = string.Empty;
    private BitButton? _editButton;
    private BitAiMessage? _subscribed;
    private BitAiChatSession? _subscribedSession;
    private BitAiIconClassesCache<BitButtonClassStyles> _editButtonClasses;
    private static readonly Dictionary<string, object> AutoDirAttributes = new() { ["dir"] = "auto" };
    // The status each tool call of the message was last seen in (OnPartChanged). Concurrent, since the calls the session
    // runs at once change on threads of their own.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<BitAiToolCallPart, BitAiToolCallStatus> _toolCallStatuses = new(ReferenceEqualityComparer.Instance);
    // What the message was last drawn from (see ShouldRender), noted as each render starts, and whether a parameter pass
    // has asked for a render since.
    private RenderInputs _renderedFrom;
    private bool _parametersPassed;
    // The message's StructureVersion when its last change was heard (OnMessageChanged).
    private int _heardStructure;
    // The parts last looked through for a sources part (HasSourcesPart), and whether one was there.
    private IReadOnlyList<BitAiMessagePart>? _partsLookedAt;
    private bool _hasSourcesPart;



    /// <summary>
    /// Gets or sets the cascading parameters for the chat message component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple chat message components
    /// through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiChatMessageParams.ParamName)]
    public BitAiChatMessageParams? CascadingParameters { get; set; }



    /// <summary>
    /// Plays the entrance animation of the message. Off for the messages restored from history.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool Animate { get; set; }

    /// <summary>
    /// The extra content rendered at the end of an assistant message.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the chat message.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiChatMessageClassStyles? Classes { get; set; }

    /// <summary>
    /// The conversation the message belongs to, used to resolve artifacts.
    /// </summary>
    [Parameter] public BitAiConversation? Conversation { get; set; }

    /// <summary>
    /// Whether this is the newest message in the transcript. Regeneration is offered only for the newest reply, because
    /// regenerating an older one discards everything after it.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool Latest { get; set; } = true;

    /// <summary>
    /// The message to render.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiMessage? Message { get; set; }

    /// <summary>
    /// The buttons of the app appended to the actions of the message, given the message: after copy, regenerate and
    /// feedback under a reply, after copy and edit beside a user message.
    /// </summary>
    [Parameter] public RenderFragment<BitAiMessage>? MessageActionsTemplate { get; set; }

    /// <summary>
    /// The callback for when the user activates a citation.
    /// </summary>
    [Parameter] public EventCallback<BitAiCitation> OnCitationClick { get; set; }

    /// <summary>
    /// The callback for when the user records feedback on this message, so a host can persist it.
    /// </summary>
    [Parameter] public EventCallback<BitAiMessageFeedback> OnFeedback { get; set; }

    /// <summary>
    /// The callback for when the user picks one of the follow-up prompts the reply offers
    /// (<see cref="BitAiMessage.FollowUps"/>). Handle it to send the prompt yourself; leave it unset and the prompt is
    /// submitted to the <see cref="Session"/>.
    /// </summary>
    [Parameter] public EventCallback<string> OnFollowUp { get; set; }

    /// <summary>
    /// The callback for when the user activates a source card.
    /// </summary>
    [Parameter] public EventCallback<BitAiCitationSource> OnSourceClick { get; set; }

    /// <summary>
    /// The session driving the conversation, which enables edit, retry, regenerate, tool approval, and answering the
    /// questions of an agent run.
    /// </summary>
    [Parameter] public BitAiChatSession? Session { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the chat message.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiChatMessageClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aicms";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        if (Message is not null)
        {
            parts.Add(Message.Role.IsUser ? "bit-aicms-usr"
                    : Message.Role.IsSystem ? "bit-aicms-sys"
                    : "bit-aicms-ast");
        }

        parts.Add(Animate, "bit-aicms-ent");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    // Every render of the list or the chat hands each message a parameter pass - the message, the session and the class
    // parts are references - which redrew every finished message of the transcript several times a turn (A1 of
    // docs/plans/Performance). A pass renders the message only when something it draws from changed: the message itself
    // (another one, or its Version - a part added, its status, its error), whether it is the latest, whether the session
    // is generating, the options, the conversation, which callbacks are bound, the class and style parts, a params cascade
    // or a parameter of the base. A pass while a template is set always renders: a template written on a page is a
    // delegate equal to the one before whatever it reads. Every other render - the message's own changes it hears of, an
    // event of its controls - goes ahead as before.
    protected override bool ShouldRender()
    {
        if (base.ShouldRender() is false) return false;
        if (_parametersPassed is false) return true;

        // Asked as the pass requests its render (StateHasChanged), not as the render runs, so it is cleared here whatever
        // the answer: a skipped render must not leave a later event's render taken for a pass.
        _parametersPassed = false;

        if (ChildContent is not null || MessageActionsTemplate is not null) return true;

        return CurrentInputs() != _renderedFrom || DrawnBaseChanged();
    }

    private RenderInputs CurrentInputs() => new(Message, Message?.Version ?? -1, Latest, Animate, Session, Session is { IsGenerating: true } && DrawsGenerating(), Conversation,
                                                OnCitationClick.HasDelegate, OnFeedback.HasDelegate, OnFollowUp.HasDelegate, OnSourceClick.HasDelegate,
                                                CascadedServices, Classes, Styles, CascadingParameters);

    // Called as each render starts, the first included, which ShouldRender is not asked about - so the pass that asked for
    // it is done with here too, or the first event after it would be taken for a pass.
    private void NoteRenderInputs()
    {
        _renderedFrom = CurrentInputs();
        NoteDrawnBase();
        _parametersPassed = false;
    }

    // The references are compared as references; the parameters of the base and the options are BitAiComponentBase's
    // (DrawnBaseChanged).
    private readonly record struct RenderInputs(object? Message, int MessageVersion, bool Latest, bool Animate, object? Session, bool Generating,
                                                object? Conversation, bool OnCitationClick, bool OnFeedback, bool OnFollowUp, bool OnSourceClick,
                                                object? Services, object? Classes, object? Styles, object? CascadingParameters);

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        _parametersPassed = true;

        base.OnParametersSet();

        // A user message offers its edit, and the newest reply its follow-ups, only while the session is free, so they hear
        // the session start and end its turns.
        var session = Message is not null && (Message.Role.IsUser || (Message.Role.IsAssistant && Latest)) ? Session : null;

        if (ReferenceEquals(_subscribedSession, session) is false)
        {
            UnsubscribeSession();

            _subscribedSession = session;

            if (_subscribedSession is not null) _subscribedSession.StateChanged += OnSessionStateChanged;
        }

        if (ReferenceEquals(_subscribed, Message)) return;

        Unsubscribe();

        _toolCallStatuses.Clear();
        _subscribed = Message;

        if (_subscribed is null) return;

        _heardStructure = _subscribed.StructureVersion;
        _subscribed.Changed += OnMessageChanged;
        _subscribed.PartChanged += OnPartChanged;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (_focusEditButton)
        {
            _focusEditButton = false;

            await FocusEditButtonAsync();
        }
    }



    // The follow-ups of the newest reply, once it has finished and while no turn is in flight - a transport may keep the
    // stream open after the reply - and only where picking one goes somewhere; null when there are none to show. Read
    // once per render, since the transport's thread may take them away in the meantime.
    private IReadOnlyList<string>? _FollowUps => Latest
                                                 && Message is { IsBusy: false } message
                                                 && message.Role.IsAssistant
                                                 && Session is not { IsGenerating: true }
                                                 && (OnFollowUp.HasDelegate || Session is not null)
                                                 && message.FollowUps is { Count: > 0 } followUps
                                                 ? followUps
                                                 : null;

    // The sources a reply cites are listed under it, unless one of its parts lists them already.
    private bool _ShowSourceList => Options.ShowSourceList
                                    && Message is { Citations.Count: > 0 } message
                                    && HasSourcesPart(message) is false;

    // Looked for once per list of parts: a message's parts are a new list each time one is added or removed.
    private bool HasSourcesPart(BitAiMessage message)
    {
        var parts = message.Parts;
        if (ReferenceEquals(parts, _partsLookedAt)) return _hasSourcesPart;

        _partsLookedAt = parts;
        _hasSourcesPart = false;
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i] is BitAiSourcesPart)
            {
                _hasSourcesPart = true;
                break;
            }
        }

        return _hasSourcesPart;
    }

    // The glyph is not one of the core font's, so it is drawn from this package's own subset (see BitAiIconClasses),
    // and the button is handed the same classes while the app's own stay the same.
    private BitButtonClassStyles _EditButtonClasses =>
        _editButtonClasses.Get("bit-icon-ai bit-icon-ai--Edit", Classes?.EditButton, BitAiIconClasses.With);

    // The editor acts on a plain Escape - it cancels the edit - unless the message is disabled; written onto the editor for
    // Utils.claimEscape, so the key is claimed exactly when the press cancels (see HandleOnEditorKeyDown).
    private string? _EditorEscapeClaim => Disabled ? null : "claim";

    // The text being edited reads in the direction it is typed in (TextDir), as it does in the bubble - but for an empty
    // field, which has no text to read one from and would be taken for left to right by an engine before the fallback of
    // dir="auto" to the parent's direction, so its caret follows the chat's direction in every engine.
    private Dictionary<string, object>? _EditorInputAttributes =>
        TextDir is null || string.IsNullOrWhiteSpace(_draft) ? null : AutoDirAttributes;

    // Raised on the transport's thread. A merge of the generation metadata alone changes nothing a busy message draws: the
    // usage and the model name are drawn by its actions, which it has none of until it is done - and a provider may report
    // its usage with every chunk, which re-rendered the message with every part of it (A8 of docs/plans/Performance). The
    // render the message's end asks for draws the metadata merged until then.
    private void OnMessageChanged(BitAiMessage message)
    {
        var structure = message.StructureVersion;

        if (structure == _heardStructure && message.IsBusy) return;

        _heardStructure = structure;
        RequestRender();
    }

    // The parts render their own growth, so the only changes of one that matter here are the first text reaching a reply
    // drawn as thinking - a part a transport opens before its first delta is added empty, and filling it in changes no
    // structure of the message - and a tool call moving to another status. Every other delta costs a field read, or a
    // lookup for a call streaming its arguments.
    private void OnPartChanged(BitAiMessage message, BitAiMessagePart part)
    {
        if (part is BitAiToolCallPart call)
        {
            // A call coming to wait for the user's decision or leaving it, and one the options (ToolCallDisplay) come to show
            // or to hide - which may leave the reply with nothing to show again - change the reply around it, and both
            // follow the call's status. The render works out the rest on the renderer's thread, where the app's
            // ToolCallDisplay is asked, rather than here on the transport's on every delta.
            var status = call.Status;
            if (_toolCallStatuses.TryGetValue(call, out var seen) && seen == status) return;

            _toolCallStatuses[call] = status;

            // Read off the message the change came from rather than the Message parameter, which the renderer's thread
            // may set to another message, or to none, while the transport's runs this.
            if (Options.ToolCallDisplay is not null || IsAwaitingDecision(message) != _awaitingDecision)
            {
                RequestRender();
            }
        }
        else if (_awaitingContent && DrawsContent(part))
        {
            RequestRender();
        }
    }

    // The session reports every change of a turn; the one that matters to a user message is a turn starting or ending,
    // which takes its edit away or gives it back. Every other report costs a field read.
    private void OnSessionStateChanged()
    {
        if (_subscribedSession is { } session && session.IsGenerating != _generating && DrawsGenerating()) RequestRender();
    }

    // Whether the message draws anything from the session's generating state: a user message its edit (the button, or the
    // save of its editor), the newest message its follow-ups, and an app's actions template or content whatever they read.
    // A reply the conversation has moved on from draws nothing of it, so a turn starting or ending - which every message
    // hears - draws none of them again (docs/plans/Performance/PROGRESS.md, "A turn's start and end").
    private bool DrawsGenerating() =>
        Session is not null
        && (Latest
            || MessageActionsTemplate is not null
            || ChildContent is not null
            || (Message is { Role.IsUser: true } && (Options.ShowMessageActions || _editing)));

    // Whether the reply is being generated and has nothing to show yet: no part, or only prose no text has reached, or
    // tool calls the options hide (BitAiUiOptions.ToolCallDisplay). A reasoning part, a code block, a tool call shown, an
    // image and the rest draw something of their own from the start, and so does an agent run, which shows its own
    // progress.
    private bool IsAwaitingContent(BitAiMessage message)
    {
        if (message.IsBusy is false || message.Run is not null) return false;

        foreach (var part in message.Parts)
        {
            if (part is BitAiToolCallPart call)
            {
                if (BitAiToolCallDisplays.Resolve(Options, call) is BitAiToolCallDisplay.Hidden) continue;

                return false;
            }

            if (DrawsContent(part)) return false;
        }

        return true;
    }

    // Whether a part other than a tool call draws something of its own: anything but prose no text has reached.
    private static bool DrawsContent(BitAiMessagePart part) =>
        part is not BitAiTextPart { IsEmpty: true } || part is BitAiReasoningPart or BitAiCodePart;

    // Whether a tool call of the reply waits for the user's decision. The reply is still being generated then, but it
    // waits on its reader rather than on the model, so it is not drawn busy: a screen reader holding back the content of
    // a busy message would never announce the question it asks.
    private static bool IsAwaitingDecision(BitAiMessage message)
    {
        if (message.IsBusy is false) return false;

        foreach (var part in message.Parts)
        {
            if (part is BitAiToolCallPart { Status: BitAiToolCallStatus.AwaitingApproval }) return true;
        }

        return false;
    }

    private void Unsubscribe()
    {
        if (_subscribed is null) return;

        _subscribed.Changed -= OnMessageChanged;
        _subscribed.PartChanged -= OnPartChanged;
    }

    private void UnsubscribeSession()
    {
        if (_subscribedSession is null) return;

        _subscribedSession.StateChanged -= OnSessionStateChanged;
    }

    private Task OnFeedbackRecorded(BitAiFeedbackKind feedback) =>
        OnFeedback.HasDelegate && Message is not null ? OnFeedback.InvokeAsync(new BitAiMessageFeedback(Message, feedback)) : Task.CompletedTask;

    private void StartEdit()
    {
        if (Disabled || Message is null || Session is { IsGenerating: true }) return;

        _draft = Message.GetText();
        _editing = true;
    }

    private void CancelEdit()
    {
        _editing = false;
        _focusEditButton = true;
    }

    private void HandleOnEditorKeyDown(KeyboardEventArgs e)
    {
        if (e.Key is not "Escape" || e.AltKey || e.CtrlKey || e.MetaKey || e.ShiftKey || Disabled) return;

        CancelEdit();
    }

    // An edit starts a turn of its own, which the session takes only while it is free: the editor stays open, with its
    // draft, until it is. A draft of nothing but spaces sends nothing either, unless the attachments go on alone. The
    // text goes as the composer sends it, trimmed.
    private async Task SaveEditAsync()
    {
        var text = _draft?.Trim() ?? string.Empty;

        if (Disabled || Message is null || Session is not { IsGenerating: false } session) return;
        if (text.Length == 0 && Message.Attachments.Count == 0) return;

        _editing = false;
        _focusEditButton = true;

        await session.EditAsync(Message.MessageId, text);
    }

    // The editor goes as the edit is saved or cancelled, and the focus would go with it to the page: it is handed back to
    // the Edit button the edit was started from, which is still there - unavailable while the turn a save started runs,
    // but focusable.
    private async Task FocusEditButtonAsync()
    {
        if (_editButton is null || IsDisposing) return;

        try
        {
            await _editButton.FocusAsync();
        }
        catch (JSDisconnectedException) { } // the circuit is gone, and the page with it
        catch (OperationCanceledException) { }
        catch (JSException) { } // a message taken off the page in the meantime has nothing to focus
    }

    // A follow-up is a prompt like any other: the host's to send when it listens, else the session's. It goes only while
    // no turn is in flight, whatever the session's InterruptOnSubmit says: a second click before the render takes the
    // buttons away would stop the turn the first click started and send the same prompt again.
    private async Task SendFollowUpAsync(string followUp)
    {
        if (Disabled || Session is { IsGenerating: true }) return;

        if (OnFollowUp.HasDelegate)
        {
            await OnFollowUp.InvokeAsync(followUp);
        }
        else if (Session is not null)
        {
            await Session.SubmitIfIdleAsync(followUp);
        }
    }

    private async Task RetryAsync()
    {
        if (Disabled) return;

        if (Session is not null) await Session.RetryAsync();
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        Unsubscribe();
        UnsubscribeSession();

        _subscribed = null;
        _subscribedSession = null;

        await base.DisposeAsync(disposing);
    }
}
