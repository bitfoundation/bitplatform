using System.ComponentModel;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Bit.BlazorUI;

/// <summary>The action waiting for the user to say whether it means one occurrence or the series.</summary>
internal enum BitFullCalendarScopeAction { None, Edit, Delete }

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcEventDetailsDialog : IAsyncDisposable
{
    [Inject] private IJSRuntime JS { get; set; } = default!;

    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] internal BitFcParts? Parts { get; set; }
    [CascadingParameter] public BitFullCalendarStrings? Strings { get; set; }
    [CascadingParameter] internal BitFullCalendarColorScheme? ColorScheme { get; set; }
    [CascadingParameter] internal BitFullCalendarChangeNotifier? Notifier { get; set; }
    [Parameter] public BitFullCalendarEvent? Event { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }

    private bool _showEdit;
    private BitFullCalendarEvent? _editTarget;
    // Whether the edit of an occurrence means it and every later one (see _BitFcAddEditEventDialog.EditFollowing).
    private bool _editFollowing;
    private BitFullCalendarScopeAction _pendingScopeAction;
    private bool _isDeleting;
    private bool _deleteCommitted;
    private bool _setUp;
    private ElementReference _dialogRef;
    // The id of the dialog element: the focus trap and the focus it hands back as it closes are kept by it.
    private readonly string _dialogId = $"bfc-dlg-{BitShortId.NewId()}";
    private readonly string _dialogTitleId = $"bfc-details-title-{BitShortId.NewId()}";
    // Which Escapes something inside the dialog claimed first (see _OnEscapeVerdict), for OnDialogKeyDown. Made on
    // first use, so a dialog disposed before it rendered never starts watching.
    private BitEscapeClaimWatch<_BitFcEventDetailsDialog>? _escapeWatch;
    private BitEscapeClaimWatch<_BitFcEventDetailsDialog> EscapeWatch => _escapeWatch ??= new(JS, this);

    /// <summary>
    /// The master a generated occurrence was expanded from, or <c>null</c> when the event is not an
    /// occurrence (or its series has since been removed).
    /// </summary>
    private BitFullCalendarEvent? SeriesMaster => Event?.SeriesId is { Length: > 0 } seriesId && State is not null
        ? State.AllEvents.FirstOrDefault(e => string.Equals(e.Id, seriesId, StringComparison.Ordinal))
        : null;

    /// <summary>
    /// The event whose lock decides the actions: for an occurrence, its series master - the record the lock lives on,
    /// and the one an edit or a delete of the whole series changes.
    /// </summary>
    private BitFullCalendarEvent? LockHolder => Event is null ? null : Event.IsOccurrence ? SeriesMaster : Event;

    /// <summary>
    /// True while the Edit action is offered: the calendar is editable, editing is allowed, and the event is not
    /// locked with <see cref="BitFullCalendarEvent.IsReadOnly"/>.
    /// </summary>
    private bool CanEdit => LockHolder is { } holder && State is not null && State.CanEdit(holder);

    /// <summary>True while the Delete action is offered - the same rule with deleting allowed instead.</summary>
    private bool CanDelete => LockHolder is { } holder && State is not null && State.CanDelete(holder);

    /// <summary>
    /// One-line description of the repeat rule behind this event, or <c>null</c> for a one-off.
    /// <para>
    /// A generated occurrence carries no rule of its own - it is a projection of its master - so the
    /// rule is looked up through <see cref="BitFullCalendarEvent.SeriesId"/> when the clicked event
    /// is one. Without it an occurrence would give no sign that it belongs to a series.
    /// </para>
    /// </summary>
    private string? RecurrenceSummary
    {
        get
        {
            if (State is null || Strings is null)
                return null;

            var master = Event?.Recurrence is null ? SeriesMaster : Event;
            return master?.Recurrence is { } rule ? Strings.GetRecurrenceSummary(rule, State.Culture, master.StartDate) : null;
        }
    }

    /// <summary>Display name of the assigned resource, or the "unassigned" label when there is none.</summary>
    private string ResourceTitle
    {
        get
        {
            if (State is null || Strings is null)
                return string.Empty;

            if (Event is null || string.IsNullOrEmpty(Event.Resource))
                return Strings.NoResourceLabel;

            var match = State.Resources.FirstOrDefault(r => string.Equals(r.Id, Event.Resource, StringComparison.Ordinal));
            // An id with no matching resource is still worth showing verbatim - it is what the event
            // actually carries, and hiding it would make a stale assignment invisible.
            return match is null || string.IsNullOrWhiteSpace(match.Title) ? Event.Resource! : match.Title;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Move focus into the dialog and trap Tab navigation once it has rendered; teardown in
        // DisposeAsync restores focus to the element that was focused before it opened.
        // Without an event, or the calendar's cascades, the dialog is not drawn, so it is set up once the first render
        // that draws it is done.
        if (_setUp is false && Event is not null && State is not null && Parts is not null && Strings is not null && ColorScheme is not null && Notifier is not null)
        {
            _setUp = true;
            await BitFcDialogInterop.SetupAsync(JS, _dialogId);
            await EscapeWatch.WatchAsync(_dialogRef);
        }
    }

    // Whether Escape closes the dialog, the one rule OnDialogKeyDown and _EscapeClaim both go by. While the edit
    // overlay or the scope prompt is open it owns the key (and claims it on its own dialog), and a delete in flight
    // is left alone so the dialog can't close mid-commit.
    private bool _ClosesOnEscape => _showEdit is false && _pendingScopeAction is BitFullCalendarScopeAction.None && _isDeleting is false;

    // The Escape that closes the dialog, claimed on the dialog (see Utils.claimEscape) so a surface the calendar sits
    // in does not close on the same press. It stays claimed while a delete is in flight too, when the press does
    // nothing: a surface closing on it would take the dialog away mid-commit all the same.
    private string? _EscapeClaim => _ClosesOnEscape || _isDeleting ? "claim" : null;

    private async Task OnDialogKeyDown(KeyboardEventArgs e)
    {
        if (e.Key is not "Escape") return;

        // One Escape does one thing: a press something inside the dialog claimed first (a field of an
        // EventDetailsTemplate clearing itself) is that field's, which Blazor still bubbles up to here. The verdict
        // is read once, so it never outlives the press it was given for.
        if (EscapeWatch.TakeForeign()) return;

        // Only the plain key, the one the dialog claims: an Escape with a modifier is left to the surface the
        // calendar sits in.
        if (e.IsPlainEscape() is false) return;

        // Escape is the standard way out of a modal.
        if (_ClosesOnEscape)
            await OnClose.InvokeAsync();
    }

    private void Edit()
    {
        if (CanEdit is false || Event is null)
            return;

        // An occurrence first asks whether the edit means it alone or the whole series.
        if (Event.IsOccurrence)
        {
            _pendingScopeAction = BitFullCalendarScopeAction.Edit;
            return;
        }

        _editTarget = Event;
        _editFollowing = false;
        _showEdit = true;
    }

    private void OnEditClose()
    {
        // Cancelling the edit overlay must only dismiss the edit dialog, not the parent
        // details dialog. The details dialog is closed via OnEditSaved on a real save.
        _showEdit = false;
    }

    private async Task OnEditSaved()
    {
        _showEdit = false;
        await OnClose.InvokeAsync();
    }

    private Task Delete()
    {
        if (CanDelete is false || Event is null)
            return Task.CompletedTask;

        if (Event.IsOccurrence)
        {
            _pendingScopeAction = BitFullCalendarScopeAction.Delete;
            return Task.CompletedTask;
        }

        return DeleteEventAsync(Event);
    }

    private void OnScopeCancelled() => _pendingScopeAction = BitFullCalendarScopeAction.None;

    /// <summary>
    /// Carries out the action the scope prompt was opened for. "This event" edits the occurrence
    /// itself (the add/edit dialog detaches it from the series) or skips its date; "all events" edits
    /// or removes the series master.
    /// </summary>
    private async Task OnScopeConfirmed(bool allOccurrences)
    {
        var action = _pendingScopeAction;
        _pendingScopeAction = BitFullCalendarScopeAction.None;

        // Read-only may have been switched on, or the series removed, while the prompt was open.
        if ((action is BitFullCalendarScopeAction.Edit ? CanEdit : CanDelete) is false || SeriesMaster is not { } master)
            return;

        if (action is BitFullCalendarScopeAction.Edit)
        {
            _editTarget = allOccurrences ? master : Event;
            _editFollowing = false;
            _showEdit = true;
        }
        else if (action is BitFullCalendarScopeAction.Delete)
        {
            if (allOccurrences)
                await DeleteEventAsync(master);
            else if (Event?.OccurrenceDate is { } occurrenceDate)
                await ReplaceSeriesAsync(master, BitFullCalendarHelpers.SkipOccurrence(master, occurrenceDate));
        }
    }

    /// <summary>
    /// Carries out the action the scope prompt was opened for on this occurrence and every later one. An edit opens
    /// the add/edit dialog on the occurrence, whose save ends the series before it and starts a new series from it;
    /// a delete ends the series before it. With nothing of the series before this occurrence, both are the whole
    /// series.
    /// </summary>
    private async Task OnScopeFollowingConfirmed()
    {
        var action = _pendingScopeAction;
        _pendingScopeAction = BitFullCalendarScopeAction.None;

        if ((action is BitFullCalendarScopeAction.Edit ? CanEdit : CanDelete) is false || SeriesMaster is not { } master
            || Event?.OccurrenceDate is not { } occurrenceDate)
            return;

        var ended = BitFullCalendarHelpers.EndSeriesBefore(master, occurrenceDate);
        if (action is BitFullCalendarScopeAction.Edit)
        {
            _editTarget = ended is null ? master : Event;
            _editFollowing = ended is not null;
            _showEdit = true;
        }
        else if (action is BitFullCalendarScopeAction.Delete)
        {
            if (ended is null)
                await DeleteEventAsync(master);
            else
                await ReplaceSeriesAsync(master, ended);
        }
    }

    private async Task DeleteEventAsync(BitFullCalendarEvent target)
    {
        // Guard against double invocation (rapid clicks / Enter while the async work is in flight):
        // keep the flag set through the notifier and OnClose so the delete only runs once.
        if (_isDeleting || State is null || Notifier is null)
            return;
        _isDeleting = true;

        try
        {
            // Once the local removal AND the Delete notification have both succeeded, never send it
            // again: _deleteCommitted is set only after NotifyAsync returns. If NotifyAsync throws,
            // the local removal is rolled back so State stays in sync with consumers (mirroring the
            // add/edit save compensation), and the flag stays unset so a retry re-runs both steps.
            if (!_deleteCommitted)
            {
                var snapshot = BitFullCalendarChangeNotifier.CloneEvent(target);
                State.RemoveEvent(target.Id);
                try
                {
                    // Refused by OnChanging: the event is already back, and the dialog stays open on it.
                    if (await Notifier.TryNotifyAsync(new BitFullCalendarChangeEventArgs
                    {
                        Event = snapshot,
                        OldEvent = snapshot,
                        Kind = BitFullCalendarChangeKind.Delete,
                        Source = BitFullCalendarChangeSource.Dialog
                    }) is false)
                        return;
                }
                catch
                {
                    // Restore the removed event so the calendar doesn't show it gone while consumers
                    // were never notified; the next attempt will remove and notify again.
                    State.RestoreEvent(snapshot);
                    throw;
                }
                // Mark committed only after the notification has succeeded.
                _deleteCommitted = true;
            }

            await OnClose.InvokeAsync();
        }
        finally
        {
            // The event has already been removed from state, so a throwing notifier/close must not
            // leave the dialog wedged with _isDeleting stuck true - reset it so the user can retry
            // (e.g. close) instead of the delete button staying permanently inert.
            _isDeleting = false;
        }
    }

    /// <summary>
    /// Deletes part of the series - this occurrence alone (the series skips its date), or it and every later one (the
    /// series ends before it) - by putting <paramref name="updated"/> in the master's place, reported as an Edit of the
    /// master. Every other occurrence stays where it was.
    /// </summary>
    private async Task ReplaceSeriesAsync(BitFullCalendarEvent master, BitFullCalendarEvent updated)
    {
        if (_isDeleting || State is null || Notifier is null)
            return;
        _isDeleting = true;

        try
        {
            if (!_deleteCommitted)
            {
                var snapshot = BitFullCalendarChangeNotifier.CloneEvent(master);
                State.UpdateEvent(updated);
                try
                {
                    if (await Notifier.TryNotifyAsync(new BitFullCalendarChangeEventArgs
                    {
                        Event = BitFullCalendarChangeNotifier.CloneEvent(updated),
                        OldEvent = snapshot,
                        Kind = BitFullCalendarChangeKind.Edit,
                        Source = BitFullCalendarChangeSource.Dialog
                    }) is false)
                        return;
                }
                catch
                {
                    State.UpdateEvent(master);
                    throw;
                }
                _deleteCommitted = true;
            }

            await OnClose.InvokeAsync();
        }
        finally
        {
            _isDeleting = false;
        }
    }

    /// <summary>
    /// Sent by the browser as each Escape goes down inside the dialog while it claims the key, ahead of the keydown
    /// Blazor then dispatches, with whether something inside the dialog claimed it first - a field of an EventDetailsTemplate
    /// clearing itself - so the key handler that runs next leaves that press alone.
    /// <br />
    /// <strong>This method is intended for internal use and should not be called directly.</strong>
    /// </summary>
    [JSInvokable("OnEscapeVerdict")]
    public void _OnEscapeVerdict(bool foreign)
    {
        EscapeWatch.SetVerdict(foreign);
    }

    public async ValueTask DisposeAsync()
    {
        await EscapeWatch.DisposeAsync();
        await BitFcDialogInterop.TeardownAsync(JS, _dialogId);
    }
}
