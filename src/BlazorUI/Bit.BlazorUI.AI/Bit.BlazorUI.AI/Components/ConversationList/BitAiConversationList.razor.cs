namespace Bit.BlazorUI;

/// <summary>
/// BitAiConversationList is the sidebar list of conversations, grouped by recency the way people actually think about
/// them: today, yesterday, the previous seven days, the previous thirty days, then by month.
/// </summary>
/// <remarks>
/// The conversation that is open is marked with <c>aria-current</c>, each group is a list named by its heading, and the
/// delete button of a conversation is named after it, so a row of them names the conversation each one removes. The
/// words come from the string table of the options in force (<see cref="BitAiStrings"/>).
/// </remarks>
public partial class BitAiConversationList : BitAiComponentBase
{
    // Where the focus goes once the last conversation was deleted (see FocusAfterDeleteAsync).
    private BitActionButton? _newButton;
    private (string Id, int Position)? _focusAfterDelete;
    private TimeZoneInfo? _browserTimeZone;
    private bool _browserTimeZoneAsked;
    // The groups as drawn, each conversation a row with its own handlers, and what they were built from (see Groups):
    // built again only for another list (or the same one with another count, or refreshed), zone, day, string table or id.
    private Group[] _groups = [];
    private GroupsKey? _groupsFrom;
    private int _rowCount;
    // What the references to the elements of this list work through, the same for each of its buttons (see Row).
    private ElementReferenceContext? _elements;
    // Moved by RefreshAsync, which is what tells of a conversation replaced in a list that kept its count.
    private int _conversationsVersion;
    // How many pages of PageSize conversations the user has asked to see, and the conversation the focus goes to once the
    // last page asked for is drawn: the first one of it, since the button pressed for it may go away.
    private int _pages = 1;
    private string? _focusAfterShowMore;
    // What the list was last drawn from (see ShouldRender), noted as each render starts, and whether a parameter pass
    // has asked for a render since.
    private RenderInputs _renderedFrom;
    private bool _parametersPassed;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the conversation list component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple conversation list
    /// components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiConversationListParams.ParamName)]
    public BitAiConversationListParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the conversation list.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiConversationListClassStyles? Classes { get; set; }

    /// <summary>
    /// The conversations to list. The list notices another collection, or another number of conversations in the same one,
    /// on its own; a conversation replaced in place (a title or a time updated) shows after <see cref="RefreshAsync"/>.
    /// </summary>
    [Parameter] public IReadOnlyList<BitAiConversationSummary>? Conversations { get; set; }

    /// <summary>
    /// The callback for when a conversation is deleted. The delete buttons are shown only while it is set.
    /// </summary>
    [Parameter] public EventCallback<BitAiConversationSummary> OnDelete { get; set; }

    /// <summary>
    /// The callback for when the new-conversation button is pressed.
    /// </summary>
    [Parameter] public EventCallback OnNew { get; set; }

    /// <summary>
    /// The callback for when a conversation is chosen.
    /// </summary>
    [Parameter] public EventCallback<BitAiConversationSummary> OnSelect { get; set; }

    /// <summary>
    /// How many conversations the list draws at first, newest first, and how many more each press of the button under
    /// them draws. The open conversation (<see cref="SelectedId"/>) is always drawn, with the pages up to it. Null (the
    /// default), or a value below 1, draws every conversation.
    /// </summary>
    [Parameter] public int? PageSize { get; set; }

    /// <summary>
    /// The identifier of the conversation currently open.
    /// </summary>
    [Parameter] public string? SelectedId { get; set; }

    /// <summary>
    /// Shows the new-conversation button at the top of the list.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ShowNewButton { get; set; } = true;

    /// <summary>
    /// Custom CSS styles for different parts of the conversation list.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiConversationListClassStyles? Styles { get; set; }

    /// <summary>
    /// The time zone the conversations are grouped by day in: what counts as today, yesterday, the previous seven and
    /// thirty days, and the month of an older one. While it is null, the <see cref="BitAiUiOptions.TimeZone"/> in force,
    /// else the browser's: under Blazor Server the list is drawn in the zone of the server until the browser has said
    /// which zone it runs in.
    /// </summary>
    [Parameter] public TimeZoneInfo? TimeZone { get; set; }



    /// <summary>
    /// Re-reads the <see cref="Conversations"/>, sorts and groups them again, and draws the list. The list notices on its
    /// own another collection, or a different number of conversations in the same one, but not a conversation replaced in a
    /// collection that kept its count (its title or its time updated), which this makes it pick up.
    /// </summary>
    public Task RefreshAsync() => InvokeAsync(() =>
    {
        _conversationsVersion++;

        StateHasChanged();
    });



    protected override string RootElementClass => "bit-aicvl";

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

        base.OnParametersSet();
    }

    // A pass of the parent hands the list the same conversations whenever the page around it renders - a chat page on
    // every frame a reply streams in - and every row and delete button of a long list would be drawn again for it. Such a
    // pass is drawn only when something the list draws from moved. A render the list asked for itself (the browser's
    // zone arriving, an event - a delete's among them, which moves the focus in OnAfterRenderAsync) always goes ahead.
    protected override bool ShouldRender()
    {
        if (base.ShouldRender() is false) return false;
        if (_parametersPassed is false) return true;

        // Asked as the pass requests its render, not as the render runs, so it is cleared here whatever the answer: a
        // skipped render must not leave a later event's render taken for a pass.
        _parametersPassed = false;

        return CurrentInputs() != _renderedFrom || DrawnBaseChanged();
    }

    private RenderInputs CurrentInputs()
    {
        var zone = Zone();

        return new(Conversations, Conversations?.Count ?? 0, _conversationsVersion, SelectedId, ShowNewButton, OnDelete.HasDelegate, PageSize,
                   zone, Local(DateTimeOffset.UtcNow, zone).Date, Classes, Styles, CascadingParameters);
    }

    // Called as each render starts, the first included, which ShouldRender is not asked about - so the pass that asked for
    // it is done with here too, or the first event after it would be taken for a pass.
    private void NoteRenderInputs()
    {
        _renderedFrom = CurrentInputs();
        NoteDrawnBase();
        _parametersPassed = false;
    }

    // The references are compared as references, the zone too; the parameters of the base and the
    // options, the string table with them, are BitAiComponentBase's (DrawnBaseChanged).
    private readonly record struct RenderInputs(object? Conversations, int Count, int Version, string? SelectedId, bool ShowNewButton,
                                                bool OnDelete, int? PageSize, object? Zone, DateTime Today, object? Classes, object? Styles, object? CascadingParameters);



    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // Read in the first render after the delete was handed to the app, by which time the app has drawn the list again
        // with what it did about it (see HandleOnDelete): without the conversation, the focus moves to the one in its place;
        // with it still there - the app asks first, or the delete failed - it stays on the delete button, and a list that
        // drops the conversation much later does not take the focus then.
        if (_focusAfterDelete is { } deleted)
        {
            _focusAfterDelete = null;

            if (Contains(deleted.Id) is false)
            {
                await FocusAfterDeleteAsync(deleted.Position);
            }
        }

        // The button that drew the next page may have gone with it (the last page), and the reader wants to go on from
        // where the page starts anyway.
        if (_focusAfterShowMore is { } next)
        {
            _focusAfterShowMore = null;

            if (RowOf(next)?.Button is { Id: not null } button)
            {
                try
                {
                    await button.FocusAsync();
                }
                catch (JSDisconnectedException) { } // the circuit is gone, and the page with it
                catch (OperationCanceledException) { }
                catch (JSException) { } // a button taken off the page in the meantime has nothing to focus
                catch (InvalidOperationException) { } // a button not rendered yet has no element to focus
            }
        }

        // Only a rendered list can ask the browser, and only one with no zone of its own or of the options needs to.
        if (_browserTimeZoneAsked is false && (TimeZone ?? Options.TimeZone) is null)
        {
            _browserTimeZoneAsked = true;

            _browserTimeZone = await BitAiBrowserTimeZone.GetAsync(_js);

            if (_browserTimeZone is not null && IsDisposed is false)
            {
                StateHasChanged();
            }
        }
    }



    // The order the conversations are drawn in, newest first; the groups follow it, so it is the order of the page too.
    private IOrderedEnumerable<BitAiConversationSummary> Ordered() => (Conversations ?? []).OrderByDescending(c => c.UpdatedAt);

    // The conversations newest first, grouped by recency, each a row drawn in that order. Built once per list, zone, day,
    // string table and id rather than on every render: a render of a long list sorted it, grouped it, converted every
    // conversation's time and gave every row new handlers, which the diff then took for changed.
    private Group[] Groups()
    {
        var zone = Zone();
        var today = Local(DateTimeOffset.UtcNow, zone).Date;
        var key = new GroupsKey(Conversations, Conversations?.Count ?? 0, _conversationsVersion, zone, today, Strings, _Id);

        if (key == _groupsFrom) return _groups;

        // An element says which one it is only as it is made, and the ones of the conversations that stay in their group are
        // kept, so the new rows take over the buttons of the rows before them.
        var buttons = _groups.Length > 0 ? DrawnButtons() : null;
        var groups = new List<Group>();
        var position = 0;

        foreach (var grouping in Ordered().GroupBy(c => Bucket(today, c.UpdatedAt, zone)))
        {
            var rows = new Row[grouping.Count()];
            var i = 0;
            foreach (var summary in grouping)
            {
                rows[i++] = new Row(this, summary, buttons?.GetValueOrDefault(summary.ConversationId));
            }

            groups.Add(new Group($"{_Id}-grp{groups.Count}", grouping.Key, position, rows));
            position += rows.Length;
        }

        _groups = [.. groups];
        _rowCount = position;
        _groupsFrom = key;

        return _groups;
    }

    private Dictionary<string, string> DrawnButtons()
    {
        var buttons = new Dictionary<string, string>(_rowCount, StringComparer.Ordinal);

        foreach (var group in _groups)
        {
            foreach (var row in group.Rows)
            {
                if (row.Button.Id is { } button) buttons[row.Summary.ConversationId] = button;
            }
        }

        return buttons;
    }

    private string Bucket(DateTime today, DateTimeOffset updated, TimeZoneInfo? zone)
    {
        var local = Local(updated, zone);
        var age = today - local.Date;

        return age.TotalDays switch
        {
            < 1 => Strings.Today,
            < 2 => Strings.Yesterday,
            < 7 => Strings.PreviousSevenDays,
            < 30 => Strings.PreviousThirtyDays,
            _ => Strings.MonthGroup(local),
        };
    }

    // The wall clock of a moment in the zone the days are counted in (see TimeZone): the list's own, else the one of the
    // options in force, which the times under the messages are shown in, else the browser's.
    private TimeZoneInfo? Zone() => TimeZone ?? Options.TimeZone ?? _browserTimeZone;

    private static DateTime Local(DateTimeOffset moment, TimeZoneInfo? zone) => zone is not null ? TimeZoneInfo.ConvertTime(moment, zone).DateTime : moment.LocalDateTime;

    // One group of the list: the id of its heading, which names the list under it, its label, how many conversations are in
    // the groups before it, and its rows.
    private sealed record Group(string HeaderId, string Label, int Start, Row[] Rows);

    // One conversation as drawn: its title, the button that opens it (which the focus may go to), and its handlers. Each
    // handler is made once, so the diff finds it unchanged from one render to the next, and only as it is first drawn.
    // A long list keeps one of these per conversation, so a row holds no more than it has to: its place in the list is
    // found when it is asked for (PositionOf), of the reference to its button it keeps the id alone, and what only a list
    // with an OnDelete draws is an object of its own.
    private sealed class Row(BitAiConversationList list, BitAiConversationSummary summary, string? button)
    {
        private string? _button = button;

        public BitAiConversationSummary Summary { get; } = summary;

        // Its Id is null until the button is drawn.
        public ElementReference Button => _button is null ? default : new(_button, list._elements);

        public string Title => Summary.Title ?? list.Strings.Untitled;

        public Func<Task> Select => field ??= () => list.HandleOnSelect(Summary);

        public void TakeButton(ElementReference button) => (_button, list._elements) = (button.Id, button.Context);

        public DeleteButton Delete => field ??= new($"{list.Strings.Delete} {Title}", () => list.HandleOnDelete(this));
    }

    // The button that deletes a conversation: its name and its handler.
    private sealed record DeleteButton(string Label, Func<Task> Press);

    private readonly record struct GroupsKey(object? Conversations, int Count, int Version, object? Zone, DateTime Today, object Strings, string Id);

    // How many of the conversations are drawn (Groups first): every one, unless PageSize pages the list; then the pages
    // the user asked for, and as many as it takes to draw the open conversation.
    private int DrawnCount()
    {
        if (PageSize is not { } size || size < 1 || _rowCount <= size) return _rowCount;

        var pages = _pages;
        if (SelectedId is { } selected && RowOf(selected) is { } row) pages = Math.Max(pages, PositionOf(row) / size + 1);

        return (int)Math.Min(_rowCount, (long)size * pages);
    }

    private Row? RowOf(string id)
    {
        foreach (var group in _groups)
        {
            foreach (var row in group.Rows)
            {
                if (row.Summary.ConversationId == id) return row;
            }
        }

        return null;
    }

    // The place of a row in the order of the list.
    private int PositionOf(Row row)
    {
        foreach (var group in _groups)
        {
            var at = Array.IndexOf(group.Rows, row);
            if (at >= 0) return group.Start + at;
        }

        return 0;
    }

    // Draws the next page, and hands the focus to its first conversation once it is drawn (OnAfterRenderAsync).
    private void HandleOnShowMore()
    {
        if (Disabled || PageSize is not { } size || size < 1) return;

        var drawn = DrawnCount();
        if (drawn >= _rowCount) return;

        _pages = drawn / size + 1;
        _focusAfterShowMore = RowAt(drawn)?.Summary.ConversationId;
    }

    private Row? RowAt(int position)
    {
        foreach (var group in _groups)
        {
            if (position < group.Start + group.Rows.Length) return group.Rows[position - group.Start];
        }

        return null;
    }

    private bool Contains(string id) => (Conversations ?? []).Any(c => c.ConversationId == id);

    private async Task HandleOnNew()
    {
        if (Disabled) return;

        await OnNew.InvokeAsync();
    }

    private async Task HandleOnSelect(BitAiConversationSummary summary)
    {
        if (Disabled) return;

        await OnSelect.InvokeAsync(summary);
    }

    private async Task HandleOnDelete(Row row)
    {
        if (Disabled) return;

        var summary = row.Summary;

        // What the app did is known only once it has drawn the list again, which happens after this handler returns:
        // the render that follows reads it (OnAfterRenderAsync).
        _focusAfterDelete = (summary.ConversationId, PositionOf(row));

        await OnDelete.InvokeAsync(summary);
    }

    // The delete button that was pressed went away with its conversation, which would drop the focus to the page; it is
    // put on the conversation that took its place in the list (or the one that is now last), or on the new-conversation
    // button once there is none left.
    private async Task FocusAfterDeleteAsync(int position)
    {
        if (IsDisposing) return;

        try
        {
            var next = Ordered().Skip(Math.Max(0, position)).FirstOrDefault() ?? Ordered().LastOrDefault();

            if (next is not null && RowOf(next.ConversationId)?.Button is { Id: not null } button)
            {
                await button.FocusAsync();
            }
            else if (next is null && ShowNewButton && _newButton is not null)
            {
                await _newButton.FocusAsync();
            }
        }
        catch (JSDisconnectedException) { } // the circuit is gone, and the page with it
        catch (OperationCanceledException) { }
        catch (JSException) { } // a button taken off the page in the meantime has nothing to focus
        catch (InvalidOperationException) { } // a button not rendered yet has no element to focus
    }
}
