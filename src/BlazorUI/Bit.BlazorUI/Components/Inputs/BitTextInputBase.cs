namespace Bit.BlazorUI;

/// <summary>
/// A base class for the text-based input components of bit BlazorUI.
/// </summary>
/// <typeparam name="TValue"></typeparam>
public abstract class BitTextInputBase<TValue> : BitInputBase<TValue>
{
    // Made with the first input event a debounce or a throttle holds back: most inputs have neither.
    private BitInputRateLimiter<ChangeEventArgs>? _rateLimiter;

    // How many input events are being committed through HandleOnStringValueChangeAsync right now, which is what tells
    // them apart from the change event of the input element on the way through it (see PrepareStringValueCommit).
    private int _committingInputEvents;

    // The parameters of this class are taken out of the ParameterView here, before it reaches the classes below,
    // so their sets never see them: IsSetByMarkup adds this one to theirs, which is what HasNotBeenSet reads.
    private BitTextInputBaseParameter _assignedTextInputParameters;

    private static BitTextInputBaseParameter AssignedTextInputParameterOf(string name) => name switch
    {
        nameof(AutoComplete) => BitTextInputBaseParameter.AutoComplete,
        nameof(AutoFocus) => BitTextInputBaseParameter.AutoFocus,
        nameof(DebounceTime) => BitTextInputBaseParameter.DebounceTime,
        nameof(Immediate) => BitTextInputBaseParameter.Immediate,
        nameof(ThrottleTime) => BitTextInputBaseParameter.ThrottleTime,
        _ => BitTextInputBaseParameter.None
    };

    // The text the input element reported with its last input event, and the value (or the part of it the element
    // edits) that text was typed over (see TypedText).
    private string? _typedText;
    private string? _typedTextBase;
    // The input events are counted, and the newest of them a commit has been made of is kept: an event waiting for
    // something (a script laying its text out, an OnInput of the app) is overtaken by newer ones meanwhile, and the
    // commit of its text is not one of theirs.
    private int _typedEdit;
    private int _committedEdit;

    // The typed text Enter committed ahead of the change event of the same edit, as the element reported it and as the
    // component lays it out, either of which that event may carry (see TakeEnterCommit).
    private string? _enterCommittedText;
    private string? _enterCommittedLayout;

    // How many commits of the element's text are running, and the value the latest of them wrote into the Value - what
    // the binding hands back while they run (see IsOwnCommitEcho). _catchOwnWrite is up only while a commit starts, which
    // is when it writes the Value (see TrackOwnWrite).
    private int _ownCommitsRunning;
    private TValue? _lastOwnWrite;
    private bool _catchOwnWrite;



    protected BitTextInputBase()
    {
        OnValueChanged += TrackOwnWrite;
    }



    [Inject] private IJSRuntime _textInputBaseJs { get; set; } = default!;



    /// <summary>
    /// Specifies the value of the autocomplete attribute of the input component.
    /// </summary>
    [Parameter] public string? AutoComplete { get; set; }

    /// <summary>
    /// Determines if the text input is auto focused on first render.
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// The debounce time in milliseconds.
    /// </summary>
    [Parameter] public int DebounceTime { get; set; }

    /// <summary>
    /// Change the content of the input field when the user write text (based on 'oninput' HTML event).
    /// </summary>
    [Parameter] public bool Immediate { get; set; }

    /// <summary>
    /// The throttle time in milliseconds.
    /// </summary>
    [Parameter] public int ThrottleTime { get; set; }



    public override Task SetParametersAsync(ParameterView parameters)
    {
        _assignedTextInputParameters = BitTextInputBaseParameter.None;

        var parametersDictionary = TakeParametersDictionary(parameters);

        try
        {
            foreach (var parameter in parametersDictionary)
            {
                switch (parameter.Key)
                {
                    case nameof(AutoComplete):
                        _assignedTextInputParameters |= BitTextInputBaseParameter.AutoComplete;
                        AutoComplete = (string?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(AutoFocus):
                        _assignedTextInputParameters |= BitTextInputBaseParameter.AutoFocus;
                        AutoFocus = parameter.Value is true;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(DebounceTime):
                        _assignedTextInputParameters |= BitTextInputBaseParameter.DebounceTime;
                        DebounceTime = parameter.Value is int debounceTime ? debounceTime : default;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Immediate):
                        _assignedTextInputParameters |= BitTextInputBaseParameter.Immediate;
                        Immediate = parameter.Value is true;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(ThrottleTime):
                        _assignedTextInputParameters |= BitTextInputBaseParameter.ThrottleTime;
                        ThrottleTime = parameter.Value is int throttleTime ? throttleTime : default;
                        parametersDictionary.Remove(parameter.Key);
                        break;
                }
            }
        }
        catch
        {
            // A pass that throws before handing the dictionary on gives it back, emptied, rather than keep its values
            // for the rest of the component's life.
            ReleaseParametersDictionary(parametersDictionary);
            throw;
        }

        // What is left reaches the base through ParametersCache, handed over right before the call and taken by the base
        // as it starts, so a pass that throws on the way leaves none behind; a view built from it would only be an
        // allocation nobody reads.
        ParametersCache = parametersDictionary;
        return base.SetParametersAsync(ParameterView.Empty);
    }

    private protected override bool IsSetByMarkup(string name)
        => (_assignedTextInputParameters & AssignedTextInputParameterOf(name)) != BitTextInputBaseParameter.None || base.IsSetByMarkup(name);

    protected override void OnInitialized()
    {
        InitializePrerenderedText(_textInputBaseJs);

        base.OnInitialized();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender is false) return;

        var isFocusElsewhere = await TakeOverPrerenderedText(_textInputBaseJs);

        if (Disabled) return;

        if (AutoFocus && isFocusElsewhere is false)
        {
            await InputElement.FocusSafelyAsync();
        }
    }



    /// <summary>
    /// Handler for the OnChange event, which is also what commits the input events of an <see cref="Immediate"/> input.
    /// </summary>
    /// <remarks>
    /// Called with anything but an input event - the change event, or a commit a derived component makes - it drops the
    /// input events still waiting out their <see cref="DebounceTime"/> or <see cref="ThrottleTime"/>, whose text is older
    /// than what it commits, and under <see cref="Immediate"/> it leaves a value every commit has already settled on
    /// unreported, as the input events reported it while it was typed.
    /// </remarks>
    /// <param name="e"></param>
    protected virtual async Task HandleOnStringValueChangeAsync(ChangeEventArgs e)
    {
        if (Disabled || ReadOnly) return;

        var reportSettledValue = PrepareStringValueCommit();

        // The value this commit writes is handed straight back by the binding, through OnParametersSet, while the commit
        // is still running (see IsOwnCommitEcho). The commit writes the Value as it starts, before it first awaits,
        // which is all the catch is up for: the value is the one the commit itself parsed, read off the Value rather
        // than parsed a second time here. A commit that writes nothing new leaves the Value it found as its own.
        _ownCommitsRunning++;
        _lastOwnWrite = Value;
        _catchOwnWrite = true;
        Task commit;
        try
        {
            commit = SetCurrentValueAsStringAsync(e.Value?.ToString(), bypass: false, reportSettledValue);
        }
        finally
        {
            _catchOwnWrite = false;
        }

        try
        {
            await commit;
        }
        finally
        {
            _ownCommitsRunning--;
        }
    }

    // The first write of the Value while a commit starts is that commit's own; anything after it - the page answering
    // the commit's ValueChanged with another value in the same pass - is not.
    private void TrackOwnWrite(object? sender, EventArgs e)
    {
        if (_catchOwnWrite is false) return;

        _catchOwnWrite = false;
        _lastOwnWrite = Value;
    }

    /// <summary>
    /// Whether the Value is the one the latest commit of the element's text wrote, handed back by the binding while the
    /// commits run. A component holding the typed text leaves that value to the commit to settle
    /// (<see cref="SettleTypedText"/>) rather than taking it for the page moving the value: letting go of the typed text
    /// there would render the committed value into the input, a round trip behind the typing on a server circuit, over
    /// the keys typed since. Any other value is the page's, even one an earlier commit wrote (a binding refusing the
    /// latest one and putting the earlier one back).
    /// </summary>
    private protected bool IsOwnCommitEcho => _ownCommitsRunning > 0 && EqualityComparer<TValue?>.Default.Equals(Value, _lastOwnWrite);

    /// <summary>
    /// Handler for the OnInput event, with an optional delay to avoid to raise the <see cref="BitInputBase{TValue}.ValueChanged"/> event too often.
    /// </summary>
    /// <param name="e"></param>
    protected virtual async Task HandleOnStringValueInputAsync(ChangeEventArgs e)
    {
        if (Disabled || ReadOnly) return;

        if (Immediate is false) return;

        await (_rateLimiter ??= new()).Run(e, DebounceTime, ThrottleTime, async args => await InvokeAsync(async () =>
        {
            // Only what the event carries is committed: a newer text typed while it was waiting has a commit of its own.
            if (args is BitTypedEventArgs { Edit: var edit } && edit > _committedEdit) _committedEdit = edit;

            _committingInputEvents++;
            try
            {
                await (LatestCommit = HandleOnStringValueChangeAsync(args));
            }
            finally
            {
                _committingInputEvents--;
            }
        }));
    }



    /// <summary>
    /// Drops any input event still waiting out its <see cref="DebounceTime"/> or <see cref="ThrottleTime"/>,
    /// for a derived component that has just committed that text by other means.
    /// </summary>
    protected void ResetInputRateLimiter() => _rateLimiter?.Reset();

    /// <summary>
    /// The text the input element reported with its last input event (<see cref="RecordTypedText"/>), while it is held;
    /// null once it has been let go of.
    /// </summary>
    /// <remarks>
    /// A text input binds the input event of its element rather than only handling it, and renders the element with
    /// this text for as long as what the text was typed over has not moved - Immediate off, a debounce or a throttle
    /// still waiting, a value bound one way. Rendering the value in between would write it back over what is being
    /// typed: the render of an older keystroke, a round trip behind the typing on a server circuit, would put back the
    /// shorter text, and the next key would go onto it.
    /// </remarks>
    private protected string? TypedText => _typedText;

    /// <summary>
    /// Holds the text an input event carried, typed over <paramref name="source"/>: the value, or the part of it the
    /// element edits. Recorded before anything is awaited, since a render that runs meanwhile is drawn from it.
    /// </summary>
    /// <returns>The number of the edit, for the <see cref="BitTypedEventArgs"/> its commit is made with.</returns>
    private protected int RecordTypedText(string? text, string? source)
    {
        _typedText = text;
        _typedTextBase = source;
        _typedEdit++;

        // A newer edit, whose own change event is one to commit.
        _enterCommittedText = null;

        return _typedEdit;
    }

    /// <summary>
    /// Whether the typed text is held and <paramref name="source"/> is still what it was typed over.
    /// </summary>
    private protected bool HoldsTypedTextFor(string? source)
    {
        return _typedText is not null && string.Equals(source, _typedTextBase, StringComparison.Ordinal);
    }

    /// <summary>
    /// Lets go of the typed text for good once <paramref name="source"/> has moved from what it was typed over - the
    /// page, a commit or another part of the component moving it: a source coming back to that one later (a value
    /// committed and then cleared) would otherwise bring back a text typed long before.
    /// </summary>
    private protected void ReleaseTypedTextIfMoved(string? source)
    {
        if (_typedText is not null && HoldsTypedTextFor(source) is false)
        {
            _typedText = null;
        }
    }

    /// <summary>
    /// Settles the typed text after the element's text has been committed: it is let go of once
    /// <paramref name="sourceText"/> shows it, and otherwise <paramref name="source"/> is what it is typed over from
    /// now on - what the commit made of the text (trimmed, refused, laid out) is the component's own doing, not a
    /// change from the page.
    /// </summary>
    private protected void SettleTypedText(string? source, string? sourceText)
    {
        if (_typedText is null) return;

        if (_typedText.Length > 0 && string.Equals(_typedText, sourceText ?? string.Empty, StringComparison.Ordinal))
        {
            _typedText = null;
        }
        else
        {
            _typedTextBase = source;
        }
    }

    /// <summary>
    /// Lets go of the typed text, for a component that has just put a text of its own into the element.
    /// </summary>
    private protected void ReleaseTypedText() => _typedText = null;

    /// <summary>
    /// Records that Enter is committing the typed text, which it does ahead of the change event the browser raises for
    /// the same edit once the key has been handled.
    /// </summary>
    /// <param name="typed">The text the element reported.</param>
    /// <param name="layout">That text as the component lays it out in the element.</param>
    private protected void RecordEnterCommit(string typed, string? layout)
    {
        _enterCommittedText = typed;
        _enterCommittedLayout = layout;
    }

    /// <summary>
    /// Whether the typed text still held has been committed already, with nothing typed since.
    /// </summary>
    private protected bool IsTypedTextCommitted => _typedText is not null && _committedEdit == _typedEdit;

    /// <summary>
    /// Whether the input event of <paramref name="edit"/>, whose handling was waited for (a script laying the text out, an
    /// OnInput of the app), still has something to commit: not once a commit was made of its text or of a newer one, or
    /// the source moved away from it, meanwhile.
    /// </summary>
    private protected bool IsEditToCommit(int edit) => _typedText is not null && _committedEdit < edit;

    /// <summary>
    /// The latest commit of the element's text - by an input event, a change event or an Enter - which may still be waiting
    /// for a handler of the app: the Value it wrote, or is about to, is not one the page has settled on until it completes.
    /// </summary>
    private protected Task LatestCommit { get; set; } = Task.CompletedTask;

    /// <summary>
    /// Waits for the <see cref="LatestCommit"/>, for an Enter with nothing of its own to commit, and tells whether it was
    /// still running.
    /// </summary>
    private protected async Task<bool> WaitForLatestCommit()
    {
        if (LatestCommit.IsCompleted) return false;

        await LatestCommit;

        return true;
    }

    // What an Enter left the source at, for the next input event to tell whether OnEnter has moved it since.
    private bool _isEnterLatest;
    private string? _enterSource;
    private Task<string?> _liveTextRead = Task.FromResult<string?>(null);

    /// <summary>
    /// Records what an Enter left <paramref name="source"/> at, whether or not it had anything to commit.
    /// </summary>
    private protected void RecordEnter(string? source)
    {
        _isEnterLatest = true;
        _enterSource = source;
    }

    /// <summary>
    /// The read of the element's live text that is still on its way (see <see cref="IsTypedTextStale"/>).
    /// </summary>
    private protected Task LiveTextRead => _liveTextRead;

    /// <summary>
    /// Whether the text just recorded is one the element does not hold any longer. What is typed after an Enter whose
    /// OnEnter moved the source goes, on a server circuit, onto the old text until the render of the move arrives, and is
    /// replaced along with it by then: no event tells, so the element is asked once, for all that is typed until it answers.
    /// </summary>
    private protected async Task<bool> IsTypedTextStale(string? source, Func<ValueTask<string>> readElement)
    {
        var text = _typedText;

        var isMoved = _isEnterLatest && string.Equals(source, _enterSource, StringComparison.Ordinal) is false;

        _isEnterLatest = false;

        if (isMoved)
        {
            _liveTextRead = ReadLiveText(readElement);
        }
        else if (_liveTextRead.IsCompleted)
        {
            return false;
        }

        var live = await _liveTextRead;

        // Typed into since: the newer event goes on from here.
        if (ReferenceEquals(_typedText, text) is false) return true;

        if (live is null || string.Equals(live, text ?? string.Empty, StringComparison.Ordinal)) return false;

        // Still held, as what the input was last rendered with, but with nothing in it to commit.
        _committedEdit = _typedEdit;

        return true;
    }

    private static async Task<string?> ReadLiveText(Func<ValueTask<string>> readElement)
    {
        try
        {
            return await readElement();
        }
        catch (JSDisconnectedException) { } // the circuit is gone
        catch (JSException) { } // the element might not be ready yet

        return null;
    }

    /// <summary>
    /// Whether a change event carrying <paramref name="text"/> only repeats the edit Enter has committed, with nothing
    /// typed since. Committed again it would report that edit twice, and on a server circuit, where it is raised before
    /// what OnEnter did reaches the browser, it would put back a text the app has just cleared.
    /// </summary>
    /// <param name="text">The text the change event carries.</param>
    /// <param name="shown">The text the value is shown as, which a render may have put into the element meanwhile.</param>
    private protected bool TakeEnterCommit(string? text, string? shown)
    {
        if (_enterCommittedText is not { } typed) return false;

        _enterCommittedText = null;

        return IsSameText(text, typed) || IsSameText(text, _enterCommittedLayout) || IsSameText(text, shown);

        static bool IsSameText(string? x, string? y) => string.Equals(x ?? string.Empty, y ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// Readies the commit of the text that reached <see cref="HandleOnStringValueChangeAsync"/> - the one of the base
    /// class, or that of a derived component committing it by other means - and tells whether a value every commit has
    /// already settled on is reported again (see <see cref="BitInputBase{TValue}.SetCurrentValueAsStringAsync(string?, bool, bool)"/>).
    /// </summary>
    /// <remarks>
    /// An input event is reported whatever it carries, every keystroke of it. Anything else is taken for the change
    /// event, which carries the latest text the input holds: an input event still waiting out its debounce or throttle
    /// is older than that and is dropped, as landing after it - or after a value set since, a clearing say - it would put
    /// back the text it was raised for. Under <see cref="Immediate"/> the input events reported the edit as it was typed,
    /// so the change event raised on blur does not report it once more: a re-render the app runs again on the way out
    /// can swallow the press that took the focus away.
    /// </remarks>
    private protected bool PrepareStringValueCommit()
    {
        if (_committingInputEvents > 0) return true;

        // The latest text the input holds, whatever is still waited for.
        _committedEdit = _typedEdit;

        _rateLimiter?.Reset();

        return Immediate is false;
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _rateLimiter?.Reset();

        await base.DisposeAsync(disposing);
    }
}
