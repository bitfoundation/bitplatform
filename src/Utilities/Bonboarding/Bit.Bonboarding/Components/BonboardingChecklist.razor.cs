using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Bit.Bonboarding;

/// <summary>
/// Renders a <see cref="BonboardingChecklistDefinition"/>: its tasks, which are done, and a progress bar. Pressing a
/// task starts its tour, follows its route or runs its handler; tasks tick themselves off as their tours are
/// completed, their conditions become true, or the application says so.
/// </summary>
/// <remarks>
/// Place it where it belongs in your layout - a dashboard card, a drawer, a help panel. It renders nothing until
/// its progress has been read, which never happens while prerendering.
/// </remarks>
public sealed partial class BonboardingChecklist : ComponentBase, IAsyncDisposable
{
    private readonly string _headingId = $"bit-bonboarding-checklist-{Guid.NewGuid():N}";

    private List<BonboardingChecklistItemState>? _items;
    private BonboardingChecklistDefinition? _registered;
    private string? _title;
    private string? _description;
    private bool _dismissed;
    private bool _wasComplete;
    private bool _refreshPending;
    private bool _disposed;
    private int _refreshVersion;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    [Inject] private ILogger<BonboardingChecklist> Logger { get; set; } = default!;

    // Resolved rather than injected, so the checklist also works in an app that lazy loads Bit.Bonboarding.
    private readonly BonboardingRuntime.Handle _runtime = new(typeof(BonboardingChecklist),
        BonboardingRuntime.Needs.Service | BonboardingRuntime.Needs.Guidance | BonboardingRuntime.Needs.Localizer);
    private BonboardingRuntime Runtime => _runtime.Get(Services);
    private IBonboardingService BonboardingService => Runtime.Service;
    private BonboardingGuidanceRegistry Guidance => Runtime.Guidance;
    private IBonboardingLocalizer Localizer => Runtime.Localizer;

    /// <summary>The checklist to render. Without one the component renders nothing.</summary>
    [Parameter] public BonboardingChecklistDefinition? Checklist { get; set; }

    /// <summary>Shows a button that hides the checklist for good. Default <see langword="false"/>.</summary>
    [Parameter] public bool Dismissible { get; set; }

    /// <summary>Renders nothing once every task is done. Default <see langword="false"/>.</summary>
    [Parameter] public bool HideWhenComplete { get; set; }

    /// <summary>The heading level of the title, 1-6, to fit the page's outline. Default <c>2</c>.</summary>
    [Parameter] public int HeadingLevel { get; set; } = 2;

    /// <summary>Colour scheme. Default <see cref="BonboardingTheme.System"/>.</summary>
    [Parameter] public BonboardingTheme? Theme { get; set; }

    /// <summary>Extra classes on the checklist.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Replaces the markup of each task; the checklist still provides the list and its semantics.</summary>
    [Parameter] public RenderFragment<BonboardingChecklistItemState>? ItemTemplate { get; set; }

    /// <summary>Raised when the last task gets done while the checklist is on screen.</summary>
    [Parameter] public EventCallback OnCompleted { get; set; }

    /// <summary>
    /// Raised after the user dismissed the checklist with its button. The checklist, and the button that had focus, are
    /// gone by then: move focus somewhere that makes sense in your layout (the button that reopens it, the heading of
    /// the section), or a keyboard user is left on the page body.
    /// </summary>
    [Parameter] public EventCallback OnDismissed { get; set; }

    /// <summary>The tasks as they stand, or <see langword="null"/> before progress has been read.</summary>
    public IReadOnlyList<BonboardingChecklistItemState>? Items => _items;

    /// <summary>True once every listed task is done.</summary>
    public bool IsComplete => AllDone;

    private BonboardingLabels Labels => Localizer.GetLabels(null);

    // The items the progress counts and how many of them are done, worked out once per refresh rather than per render.
    private int _countedTotal;
    private int _doneCount;

    private int CountedTotal => _countedTotal;

    private int DoneCount => _doneCount;

    private bool AllDone => _countedTotal > 0 && _doneCount == _countedTotal;

    private string ProgressText => BonboardingLabels.Format(
        Labels.ChecklistProgressFormat, BonboardingLabels.DefaultChecklistProgressFormat, DoneCount, CountedTotal);

    private string FillStyle
        => "width:" + BonboardingCss.Number(CountedTotal > 0 ? DoneCount * 100d / CountedTotal : 0) + "%";

    private string StateName(BonboardingChecklistItemState state)
        => state.IsDone ? "done" : state.IsLocked ? "locked" : "todo";

    private string LockedText(BonboardingChecklistItemState state) => BonboardingLabels.Format(
        Labels.ChecklistItemLockedFormat, BonboardingLabels.DefaultChecklistItemLockedFormat,
        string.Join(Labels.ChecklistListSeparator, state.BlockedBy.Select(item => Localizer.Localize(item.Title))));

    private string ThemeAttribute => BonboardingCss.Theme(Theme);

    protected override void OnInitialized()
    {
        BonboardingService.EventRaised += OnTourEvent;
        Guidance.ChecklistChanged += OnChecklistChanged;
    }

    protected override void OnParametersSet()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(HeadingLevel, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(HeadingLevel, 6);

        // No checklist, nothing to show: let go of the one shown before, if any, and render nothing until one arrives.
        if (Checklist is null)
        {
            if (_registered is not null)
            {
                Guidance.UnregisterChecklist(_registered);
                _registered = null;
            }

            _items = null;
            (_countedTotal, _doneCount) = (0, 0);
            _dismissed = false;
            _wasComplete = false;
            _title = null;
            _description = null;

            // A refresh still working from the previous definition must not land.
            _refreshVersion++;
            _refreshPending = false;
            return;
        }

        // A checklist given after none was: its progress is read once rendered, as on the first render.
        if (_registered is null && _items is null) _refreshPending = true;

        _title = Localizer.Localize(Checklist.Title);
        _description = Localizer.Localize(Checklist.Description);

        if (ReferenceEquals(_registered, Checklist)) return;

        if (_registered is not null)
        {
            Guidance.UnregisterChecklist(_registered);

            // Another checklist altogether: what is on screen is its progress, not this one's, so nothing is shown
            // until this one's has been read.
            if (_registered.Id != Checklist.Id)
            {
                _items = null;
                (_countedTotal, _doneCount) = (0, 0);
                _dismissed = false;
                _wasComplete = false;
            }

            // A refresh still working from the previous definition must not land; this one's is read once rendered.
            _refreshVersion++;
            _refreshPending = true;
        }

        // Signals tick items off only for checklists on screen, so this one tells the service it is.
        Guidance.RegisterChecklist(Checklist);
        _registered = Checklist;

        // Once per definition: a checklist re-renders often, and its definition is the application's to fix.
        foreach (var issue in Checklist.Validate())
        {
            Logger.Log(issue.Severity == BonboardingValidationSeverity.Error ? LogLevel.Error : LogLevel.Warning,
                "BonboardingChecklist {ChecklistId}: {Problem} ({Code})", Checklist.Id, issue.Message, issue.Code);
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Never runs while prerendering, where the store cannot be read.
        if (!firstRender && !_refreshPending) return;

        _refreshPending = false;
        await RefreshAsync();
    }

    /// <summary>
    /// Reads the progress again and re-renders. The checklist does this itself when a tour ends and when its stored
    /// progress changes; call it after your own state changed something an <see cref="BonboardingChecklistItem.IsComplete"/>
    /// or <see cref="BonboardingChecklistItem.When"/> condition reads.
    /// </summary>
    public async Task RefreshAsync()
    {
        if (_disposed || Checklist is not { } checklist) return;

        // Refreshes can overlap (two tours ending, a signal); only the latest one's answer is shown.
        var version = ++_refreshVersion;

        try
        {
            var dismissed = await BonboardingService.IsChecklistDismissedAsync(checklist.Id);
            var ticked = new HashSet<string>(await BonboardingService.GetCompletedChecklistItemsAsync(checklist.Id), StringComparer.Ordinal);

            var listed = new List<(BonboardingChecklistItem Item, bool Done)>(checklist.Items.Count);
            foreach (var item in checklist.Items)
            {
                var context = new BonboardingChecklistItemContext(checklist, item, Services);

                if (item.When is { } when && !await when(context)) continue;

                var done = ticked.Contains(item.Id)
                    || await IsTourCompletedAsync(item)
                    || (item.IsComplete is { } isComplete && await isComplete(context));

                listed.Add((item, done));
            }

            // An item waits for the listed items it depends on that are not done yet. One that is not listed (its When
            // said no) holds nothing up, and neither does an id that names no item, which Validate reports.
            var todo = listed.Where(entry => !entry.Done).Select(entry => entry.Item).ToArray();

            var states = new List<BonboardingChecklistItemState>(listed.Count);
            foreach (var (item, done) in listed)
            {
                var blockedBy = item.DependsOn is { Count: > 0 } dependsOn
                    ? todo.Where(other => other != item && dependsOn.Contains(other.Id, StringComparer.Ordinal)).ToArray()
                    : null;

                states.Add(new BonboardingChecklistItemState(item, done, IsActionable(item), blockedBy)
                {
                    ActivateAsync = () => ActivateAsync(item),
                });
            }

            if (version != _refreshVersion || _disposed) return;

            var hadState = _items is not null;
            _items = states;
            (_countedTotal, _doneCount) = Count(states);
            _dismissed = dismissed;

            var complete = AllDone;
            var justCompleted = hadState && complete && !_wasComplete;
            _wasComplete = complete;

            StateHasChanged();

            if (justCompleted && OnCompleted.HasDelegate) await OnCompleted.InvokeAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // An item's condition is application code; one that throws must not take the page down with it.
            Logger.LogWarning(ex, "BonboardingChecklist could not work out the progress of checklist {ChecklistId}.", checklist.Id);
        }
    }

    /// <summary>
    /// True when the item's tour was completed, in the version of the tour the item names: a definition in hand decides
    /// which of its records count, registered or not (a bumped version without a migration is a tour not yet taken).
    /// </summary>
    private async Task<bool> IsTourCompletedAsync(BonboardingChecklistItem item)
    {
        if (item.Tour is { } tour)
        {
            return BonboardingRecordMigration.Apply(tour, await BonboardingService.GetRecordAsync(tour.Id), Logger)?.Completed == true;
        }

        return item.TourId is { } tourId && await BonboardingService.IsCompletedAsync(tourId);
    }

    /// <summary>The items the progress counts - the required ones, or every one when all of them are optional - and how many are done.</summary>
    private static (int Total, int Done) Count(List<BonboardingChecklistItemState> states)
    {
        int required = 0, requiredDone = 0, done = 0;
        foreach (var state in states)
        {
            if (state.IsDone) done++;
            if (state.IsOptional) continue;
            required++;
            if (state.IsDone) requiredDone++;
        }

        return required > 0 ? (required, requiredDone) : (states.Count, done);
    }

    private static bool IsActionable(BonboardingChecklistItem item)
        => item.OnClick is not null || item.Tour is not null || item.TourId is not null || item.Route is not null;

    private async Task ActivateAsync(BonboardingChecklistItem item)
    {
        // A custom item template may still call it for an item that waits for others.
        if (_items?.Find(state => state.Item == item) is { IsLocked: true }) return;

        // The checklist the item came from is gone (the parameter was cleared since): nothing to act for.
        if (Checklist is not { } checklist) return;

        try
        {
            if (item.OnClick is { } onClick)
            {
                await onClick(new BonboardingChecklistItemContext(checklist, item, Services));
            }
            else if (item.Tour is { } tour)
            {
                // The user asked for it, so it takes over from anything running, like any start they ask for.
                await BonboardingService.StartAsync(tour);
            }
            else if (item.TourId is { } tourId)
            {
                await BonboardingService.StartAsync(tourId);
            }
            else if (item.Route is { } route)
            {
                Navigation.NavigateTo(route);
            }
        }
        catch (BonboardingException ex)
        {
            Logger.LogWarning(ex, "BonboardingChecklist could not start the tour of item {ItemId}.", item.Id);
        }

        await RefreshAsync();
    }

    private async Task DismissAsync()
    {
        if (Checklist is not { } checklist) return;

        await BonboardingService.DismissChecklistAsync(checklist.Id);
        _dismissed = true;

        if (OnDismissed.HasDelegate)
        {
            // Rendered away first, so the callback can move focus to an element that is there to stay: yielding hands the
            // renderer the turn to apply the render queued here.
            StateHasChanged();
            await Task.Yield();
            await OnDismissed.InvokeAsync();
        }
    }

    private void OnTourEvent(object? sender, BonboardingEvent e)
    {
        // A tour that ends may complete an item, and one that is replayed may not.
        if (_disposed || e.Kind is not (BonboardingEventKind.TourCompleted or BonboardingEventKind.TourSkipped
            or BonboardingEventKind.TourDismissed or BonboardingEventKind.TourCancelled)) return;

        _ = InvokeAsync(RefreshAsync);
    }

    private void OnChecklistChanged(object? sender, string checklistId)
    {
        if (_disposed || Checklist is null || checklistId != Checklist.Id) return;

        _ = InvokeAsync(RefreshAsync);
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed) return ValueTask.CompletedTask;
        _disposed = true;

        // Nothing was subscribed to or registered when the services were never reached - resolving them failed, say.
        // Closed from here on: nothing is resolved for a component that is gone.
        if (_runtime.Close() is null) return ValueTask.CompletedTask;

        BonboardingService.EventRaised -= OnTourEvent;
        Guidance.ChecklistChanged -= OnChecklistChanged;

        if (_registered is not null) Guidance.UnregisterChecklist(_registered);

        return ValueTask.CompletedTask;
    }
}
