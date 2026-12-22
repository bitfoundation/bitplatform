using System.ComponentModel;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Bit.BlazorUI;

internal enum BitFullCalendarRepeatEnd { Never, OnDate, AfterCount }

/// <summary>
/// A part of <see cref="BitFullCalendar"/>, rendered by the calendar alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcAddEditEventDialog : IAsyncDisposable
{
    [Inject] private IJSRuntime JS { get; set; } = default!;

    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] internal BitFcParts? Parts { get; set; }
    [CascadingParameter] public BitFullCalendarStrings? Strings { get; set; }
    [CascadingParameter] internal BitFullCalendarColorScheme? ColorScheme { get; set; }
    [CascadingParameter] internal BitFullCalendarChangeNotifier? Notifier { get; set; }

    private bool _pressStartedOnOverlay;

    /// <summary>
    /// Length of the draft event in minutes. Supplied when the user selected a range on the time
    /// grid; without it a new event lasts one slot.
    /// </summary>
    [Parameter] public int? DurationMinutes { get; set; }

    /// <summary>
    /// With an occurrence in <see cref="ExistingEvent"/>, edits it and every later occurrence of its series: the form
    /// opens on the occurrence with the series' rule, and saving ends the series before the occurrence (an Edit of the
    /// master) and starts a new series from it with the edited fields (an Add). Ignored for any other event.
    /// </summary>
    [Parameter] public bool EditFollowing { get; set; }

    /// <summary>
    /// The event being edited, or <c>null</c> to add one. A recurring occurrence
    /// (<see cref="BitFullCalendarEvent.IsOccurrence"/>) is edited on its own: saving skips its date in
    /// the series and adds a one-off event with the edited fields in its place. To edit the whole
    /// series, pass the series master instead.
    /// </summary>
    [Parameter] public BitFullCalendarEvent? ExistingEvent { get; set; }

    [Parameter] public EventCallback OnClose { get; set; }

    [Parameter] public EventCallback OnSaved { get; set; }

    [Parameter] public string? Resource { get; set; }

    [Parameter] public DateTime? StartDate { get; set; }

    [Parameter] public int? StartHour { get; set; }

    [Parameter] public int? StartMinute { get; set; }
    private async Task OnOverlayClick()
    {
        var close = _pressStartedOnOverlay;
        _pressStartedOnOverlay = false;
        if (close)
            await OnClose.InvokeAsync();
    }

    // Per-instance unique ids so multiple open dialogs don't collide on element ids, which would
    // break label-to-control association and the dialog's aria-labelledby reference.
    private readonly string _dialogTitleId = $"bfc-dlg-title-{BitShortId.NewId()}";
    // Which Escapes something inside the dialog claimed first (see _OnEscapeVerdict), for OnDialogKeyDown. Made on
    // first use, so a dialog disposed before it rendered never starts watching.
    private BitEscapeClaimWatch<_BitFcAddEditEventDialog>? _escapeWatch;
    private BitEscapeClaimWatch<_BitFcAddEditEventDialog> EscapeWatch => _escapeWatch ??= new(JS, this);
    private readonly string _titleInputId = $"bfc-title-{BitShortId.NewId()}";
    private readonly string _colorSelectId = $"bfc-color-{BitShortId.NewId()}";
    private readonly string _resourceSelectId = $"bfc-resource-{BitShortId.NewId()}";
    private readonly string _descriptionInputId = $"bfc-desc-{BitShortId.NewId()}";
    private readonly string _repeatSelectId = $"bfc-repeat-{BitShortId.NewId()}";
    private readonly string _intervalInputId = $"bfc-interval-{BitShortId.NewId()}";
    private readonly string _positionSelectId = $"bfc-position-{BitShortId.NewId()}";
    private readonly string _daysLabelId = $"bfc-days-{BitShortId.NewId()}";
    private readonly string _endsSelectId = $"bfc-ends-{BitShortId.NewId()}";
    private readonly string _endTriggerId = $"bfc-end-{BitShortId.NewId()}";
    private readonly string _untilTriggerId = $"bfc-until-{BitShortId.NewId()}";
    private readonly string _countInputId = $"bfc-count-{BitShortId.NewId()}";
    private readonly string _attendeesLabelId = $"bfc-attendees-{BitShortId.NewId()}";
    private readonly string _firstNameInputId = $"bfc-first-name-{BitShortId.NewId()}";

    // A field's validation message is tied to it (aria-describedby) and the field is marked invalid, so
    // the message is read with the field rather than only shown below it.
    private string ErrorId(string key) => $"{_dialogTitleId}-error-{key}";
    private string? Invalid(string key) => _errors.ContainsKey(key) ? "true" : null;
    private string? DescribedBy(string key) => _errors.ContainsKey(key) ? ErrorId(key) : null;

    // Where the focus goes when a save is refused: the first field, in reading order, whose value is wrong.
    private string? _pendingFocusId;

    private string? FirstInvalidFieldId()
    {
        foreach (var (key, id) in new (string, string)[]
        {
            ("title", _titleInputId),
            ("endDate", _endTriggerId),
            ("interval", _intervalInputId),
            ("until", _untilTriggerId),
            ("count", _countInputId),
            ("description", _descriptionInputId),
        })
        {
            if (_errors.ContainsKey(key))
                return id;
        }

        return null;
    }

    private bool _setUp;
    private ElementReference _dialogRef;
    // The id of the dialog element: the focus trap and the focus it hands back as it closes are kept by it.
    private readonly string _dialogId = $"bfc-dlg-{BitShortId.NewId()}";

    private bool _isEditing;
    private bool _isOccurrenceEdit;
    // An occurrence edited with every later one, as a new series (see EditFollowing).
    private bool _isFollowingEdit;
    private bool _isSubmitting;
    private string _title = "";
    private string _description = "";
    private DateTime _startDate;
    private DateTime _endDate;
    private string _color = BitFullCalendarColorScheme.FallbackColorId;
    private string _resource = string.Empty;
    private bool _isAllDay;

    // The timed range the form held before "all day" snapped it onto whole-day boundaries, so
    // clearing the checkbox puts the hours back instead of leaving a midnight-to-midnight range.
    private (DateTime Start, DateTime End)? _timedRangeBeforeAllDay;
    private List<BitFullCalendarAttendee> _attendees = [];
    private string _newFirstName = "";
    private string _newLastName = "";
    private string _newId = "";
    private Dictionary<string, string> _errors = new();

    // The repeat rule as the form holds it; BuildRecurrence turns it back into a rule on save.
    private BitFullCalendarRecurrence? _originalRule;
    private BitFullCalendarRecurrenceFrequency? _frequency;
    private int _interval = 1;
    private HashSet<DayOfWeek> _repeatDays = [];
    private BitFullCalendarWeekOfMonth? _weekOfMonth;
    private BitFullCalendarRepeatEnd _repeatEnd;
    private bool _repeatEndTouched;
    private DateTime _until;
    private int _count = 10;
    private List<DateTime> _exceptionDates = [];
    private List<DateTime> _additionalDates = [];
    private DateTime _exceptionDraft;

    private bool _initialized;
    private BitFullCalendarEvent? _lastExistingEvent;
    private bool _lastEditFollowing;
    private DateTime? _lastStartDate;
    private DateTime _lastSelectedDate;
    private int? _lastStartHour;
    private int? _lastStartMinute;
    private int? _lastDurationMinutes;
    private string? _lastResource;

    protected override void OnInitialized()
    {
        if (State is not null)
            State.OnStateChanged += HandleStateChanged;
    }

    // What the form may still save: an edit needs editing allowed, a new event adding allowed - either can be taken
    // away (read-only, a permission turned off) while the form is open.
    private BitFullCalendarEvent _draft = new();

    private bool CanSubmit => State is not null && (_isEditing ? State.ReadOnly is false && State.AllowEdit : State.CanAdd);

    /// <summary>
    /// The calendar can be switched to read-only while this dialog is open - every entry point only
    /// checks read-only when it opens the dialog, so an already-open form would otherwise stay live.
    /// Close it instead of leaving a Save button that <see cref="Submit"/> refuses.
    /// </summary>
    private void HandleStateChanged()
    {
        if (CanSubmit)
            return;

        _ = InvokeAsync(OnClose.InvokeAsync);
    }

    protected override void OnParametersSet()
    {
        // Without the calendar's state and colors there is no form to fill (nothing is drawn either).
        if (State is null || ColorScheme is null)
            return;

        // Re-run initialization whenever the parameters that drive the form change, so a reused
        // dialog instance reflects the new ExistingEvent / start parameters instead of stale values.
        // State.SelectedDate is only the fallback base date for a NEW event when no explicit
        // StartDate is supplied (see the non-editing branch below). A selected-date change must
        // therefore only force a reset while the dialog is actually using that fallback source -
        // never while editing an ExistingEvent or when an explicit StartDate was provided, otherwise
        // an unrelated calendar navigation would clobber the in-progress form.
        var usesFallbackDate = ExistingEvent is null && StartDate is null;
        var selectedDateChanged = usesFallbackDate && _lastSelectedDate != State.SelectedDate;
        var parametersChanged = !_initialized
            || !ReferenceEquals(_lastExistingEvent, ExistingEvent)
            || _lastEditFollowing != EditFollowing
            || _lastStartDate != StartDate
            || selectedDateChanged
            || _lastStartHour != StartHour
            || _lastStartMinute != StartMinute
            || _lastDurationMinutes != DurationMinutes
            || _lastResource != Resource;

        if (!parametersChanged)
            return;

        _initialized = true;
        _lastExistingEvent = ExistingEvent;
        _lastEditFollowing = EditFollowing;
        _lastStartDate = StartDate;
        _lastSelectedDate = State.SelectedDate;
        _lastStartHour = StartHour;
        _lastStartMinute = StartMinute;
        _lastDurationMinutes = DurationMinutes;
        _lastResource = Resource;

        // Clear transient editing state so a reused dialog instance doesn't carry over stale
        // validation errors or half-typed attendee draft inputs from a previous open.
        _errors = new();
        _newFirstName = "";
        _newLastName = "";
        _newId = "";
        _timedRangeBeforeAllDay = null;

        _isEditing = ExistingEvent != null;
        _isFollowingEdit = ExistingEvent?.IsOccurrence is true && EditFollowing;
        _isOccurrenceEdit = ExistingEvent?.IsOccurrence is true && _isFollowingEdit is false;
        // What an EventEditorTemplate edits: a copy, so only a save carries its Data into the calendar.
        _draft = _isEditing ? BitFullCalendarChangeNotifier.CloneEvent(ExistingEvent!) : new BitFullCalendarEvent();
        var defaultColor = ColorScheme.Options.Count > 0
            ? ColorScheme.Options[0].Id
            : BitFullCalendarColorScheme.FallbackColorId;

        if (_isEditing)
        {
            _title = ExistingEvent!.Title;
            _description = ExistingEvent.Description;
            _startDate = ExistingEvent.StartDate;
            _endDate = ExistingEvent.EndDate;
            _color = string.IsNullOrWhiteSpace(ExistingEvent.Color) ? defaultColor : ColorScheme.GetCanonicalId(ExistingEvent.Color);
            _resource = ExistingEvent.Resource ?? string.Empty;
            _isAllDay = ExistingEvent.IsAllDay;
            _attendees = [.. ExistingEvent.Attendees];
        }
        else
        {
            _title = "";
            _description = "";
            _color = defaultColor;
            _resource = Resource ?? string.Empty;
            _isAllDay = false;
            _attendees = [];
            var baseDate = StartDate ?? State.SelectedDate;
            // With no slot to seed from, the draft opens at the calendar's start-of-day hour - the
            // same hour the external OnAddClick draft carries - rather than at the wall-clock hour,
            // which has nothing to do with the day being scheduled.
            _startDate = baseDate.Date.AddHours(StartHour ?? State.StartOfDayHour).AddMinutes(StartMinute ?? 0);
            // A range the user selected on the grid decides the length; without one a new event
            // lasts a single slot, so a 15-minute grid creates 15-minute events.
            _endDate = _startDate.AddMinutes(Math.Max(1, DurationMinutes ?? State.SlotDurationMinutes));
        }

        // An occurrence carries no rule of its own: the one the new series of an occurrence and every later one starts
        // with is its series' from that date on.
        InitializeRepeat(_isFollowingEdit
            ? (FollowingSeries() is { } series ? BitFullCalendarHelpers.FollowingRule(series.Master, series.Date) : null)
            : (_isEditing && _isOccurrenceEdit is false ? ExistingEvent!.Recurrence : null));
    }

    // The series master and the date of the occurrence an EditFollowing edit splits it at, or null when the series
    // was removed.
    private (BitFullCalendarEvent Master, DateTime Date)? FollowingSeries()
    {
        if (State is null || ExistingEvent is not { } occurrence)
            return null;

        var master = State.AllEvents.FirstOrDefault(e => string.Equals(e.Id, occurrence.SeriesId, StringComparison.Ordinal));
        return master is null || occurrence.OccurrenceDate is not { } date ? null : (master, date);
    }

    /// <summary>Loads the repeat fields from the rule being edited, or resets them for a one-off.</summary>
    private void InitializeRepeat(BitFullCalendarRecurrence? rule)
    {
        _originalRule = rule;
        _frequency = rule is not null && Enum.IsDefined(rule.Frequency) ? rule.Frequency : null;
        _interval = rule?.Interval ?? 1;
        _weekOfMonth = rule?.ResolveWeekOfMonth();
        _repeatDays = rule?.DaysOfWeek is { Count: > 0 } days ? days.Where(Enum.IsDefined).ToHashSet() : [];
        if (_repeatDays.Count == 0)
            _repeatDays.Add(_startDate.DayOfWeek);

        // A rule carrying both an end date and a count shows its count; the end date is kept on save
        // unless the user changes how the series ends (see BuildRecurrence).
        _repeatEnd = rule?.Count is not null ? BitFullCalendarRepeatEnd.AfterCount
                   : rule?.Until is not null ? BitFullCalendarRepeatEnd.OnDate
                   : BitFullCalendarRepeatEnd.Never;
        _repeatEndTouched = false;
        _count = rule?.Count is { } count && count > 0 ? count : 10;
        _until = rule?.Until?.Date ?? _startDate.Date.AddMonths(3);

        _exceptionDates = rule?.ExceptionDates?.Select(d => d.Date).Distinct().Order().ToList() ?? [];
        _additionalDates = rule?.AdditionalDates?.Select(d => d.Date).Distinct().Order().ToList() ?? [];
        _exceptionDraft = _startDate.Date;
    }

    private void OnFrequencyChanged(ChangeEventArgs e)
    {
        _frequency = Enum.TryParse<BitFullCalendarRecurrenceFrequency>(e.Value?.ToString(), out var frequency) && Enum.IsDefined(frequency)
            ? frequency
            : null;

        // Only a monthly or yearly series can sit on a weekday of the month.
        if (_frequency is not (BitFullCalendarRecurrenceFrequency.Monthly or BitFullCalendarRecurrenceFrequency.Yearly))
            _weekOfMonth = null;
    }

    private void OnWeekOfMonthChanged(ChangeEventArgs e)
    {
        var previous = _weekOfMonth;
        _weekOfMonth = Enum.TryParse<BitFullCalendarWeekOfMonth>(e.Value?.ToString(), out var week) && Enum.IsDefined(week)
            ? week
            : null;

        // Moving off the day number starts from the start date's own weekday, the one a "third
        // Tuesday" series opened on a Tuesday means, rather than whatever a weekly rule had selected.
        if (previous is null && _weekOfMonth is not null)
            _repeatDays = [_startDate.DayOfWeek];
    }

    private void ToggleRepeatDay(DayOfWeek day)
    {
        // A series needs at least one weekday, so the last one selected stays selected.
        if (_repeatDays.Contains(day))
        {
            if (_repeatDays.Count > 1)
                _repeatDays.Remove(day);
        }
        else
        {
            _repeatDays.Add(day);
        }
    }

    private void OnRepeatEndChanged(ChangeEventArgs e)
    {
        if (Enum.TryParse<BitFullCalendarRepeatEnd>(e.Value?.ToString(), out var end) && Enum.IsDefined(end))
        {
            _repeatEnd = end;
            _repeatEndTouched = true;
        }
    }

    private void OnUntilChanged(DateTime value) => _until = value.Date;

    private void OnExceptionDraftChanged(DateTime value) => _exceptionDraft = value.Date;

    private void SkipDraftDate()
    {
        // A date is either skipped or added, never both.
        _additionalDates.Remove(_exceptionDraft);
        if (_exceptionDates.Contains(_exceptionDraft) is false)
        {
            _exceptionDates.Add(_exceptionDraft);
            _exceptionDates.Sort();
        }
    }

    private void AddDraftDate()
    {
        _exceptionDates.Remove(_exceptionDraft);
        if (_additionalDates.Contains(_exceptionDraft) is false)
        {
            _additionalDates.Add(_exceptionDraft);
            _additionalDates.Sort();
        }
    }

    /// <summary>The seven weekdays in the order the calendar's own week runs.</summary>
    private IEnumerable<DayOfWeek> GetOrderedWeekDays()
    {
        if (State is null)
            return [];

        var first = (int)State.FirstDayOfWeek;
        return Enumerable.Range(0, 7).Select(i => (DayOfWeek)((first + i) % 7));
    }

    private string GetIntervalUnit(BitFullCalendarRecurrenceFrequency frequency) => Strings is null ? string.Empty : frequency switch
    {
        BitFullCalendarRecurrenceFrequency.Weekly => Strings.RepeatWeeksUnit,
        BitFullCalendarRecurrenceFrequency.Monthly => Strings.RepeatMonthsUnit,
        BitFullCalendarRecurrenceFrequency.Yearly => Strings.RepeatYearsUnit,
        _ => Strings.RepeatDaysUnit
    };

    /// <summary>The option that keeps a monthly or yearly series on the start date's own day.</summary>
    private string GetDayOfPeriodLabel(BitFullCalendarRecurrenceFrequency frequency)
        => State is null || Strings is null ? string.Empty
        : frequency is BitFullCalendarRecurrenceFrequency.Yearly
            ? _startDate.ToString("M", State.Culture)
            : string.Format(State.Culture, Strings.RepeatOnDayOfMonthFormat, _startDate.Day);

    /// <summary>The rule the form describes, or <c>null</c> when the event does not repeat.</summary>
    private BitFullCalendarRecurrence? BuildRecurrence()
    {
        if (_isOccurrenceEdit || _frequency is not { } frequency)
            return null;

        var weekOfMonth = frequency is BitFullCalendarRecurrenceFrequency.Monthly or BitFullCalendarRecurrenceFrequency.Yearly
            ? _weekOfMonth
            : null;
        var usesDays = frequency is BitFullCalendarRecurrenceFrequency.Weekly || weekOfMonth is not null;

        return new BitFullCalendarRecurrence
        {
            Frequency = frequency,
            Interval = _interval,
            DaysOfWeek = usesDays ? [.. _repeatDays.OrderBy(d => (int)d)] : null,
            WeekOfMonth = weekOfMonth,
            Count = _repeatEnd is BitFullCalendarRepeatEnd.AfterCount ? _count : null,
            // The form shows one way of ending a series; a rule that had both keeps its end date
            // until the user picks how the series ends.
            Until = _repeatEnd is BitFullCalendarRepeatEnd.OnDate ? _until.Date
                  : _repeatEnd is BitFullCalendarRepeatEnd.AfterCount && _repeatEndTouched is false ? _originalRule?.Until
                  : null,
            ExceptionDates = _exceptionDates.Count > 0 ? [.. _exceptionDates] : null,
            AdditionalDates = _additionalDates.Count > 0 ? [.. _additionalDates] : null
        };
    }

    /// <summary>
    /// Turning "all day" on snaps the range onto whole-day boundaries so the saved event covers the
    /// dates it says it does; turning it off puts the times it replaced back, or falls back to a
    /// working time range when the dialog opened on an all-day event and there are none to put back.
    /// </summary>
    private void OnAllDayChanged(ChangeEventArgs e)
    {
        if (State is null)
            return;

        _isAllDay = e.Value is bool value && value;

        if (_isAllDay)
        {
            // Remembered so turning the checkbox back off restores the times it is about to discard.
            _timedRangeBeforeAllDay = (_startDate, _endDate);

            var start = _startDate.Date;
            // The last covered day is read the way the rest of the calendar reads it
            // (GetInclusiveEndDate): a range ending at 00:00 ends the previous day, so a 22:00-00:00
            // event becomes one all-day day rather than two. The end is then exclusive midnight of
            // the day after it.
            var lastDay = BitFullCalendarHelpers.GetInclusiveEndDate(_startDate, _endDate);
            if (lastDay < start)
                lastDay = start;
            var end = lastDay.AddDays(1);
            _startDate = start;
            _endDate = end;
        }
        else if (_timedRangeBeforeAllDay is { } timed)
        {
            _startDate = timed.Start;
            _endDate = timed.End;
            _timedRangeBeforeAllDay = null;
        }
        // An all-day range with no remembered times - one the dialog opened on - carries no hours to
        // restore. A single covered day becomes the shortest timed event the grid holds, starting at
        // the calendar's start-of-day hour; a longer range keeps the days it already spans.
        else if (_endDate <= _startDate.Date.AddDays(1))
        {
            _startDate = _startDate.Date.AddHours(State.StartOfDayHour);
            _endDate = _startDate.AddMinutes(Math.Max(1, State.SlotDurationMinutes));
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Move focus into the dialog and trap Tab navigation once it has rendered; teardown in
        // DisposeAsync restores focus to the element that was focused before it opened. Mirrors
        // _BitFcEventDetailsDialog so the add/edit dialog behaves like a true modal. Without the calendar's cascades
        // the dialog is not drawn, so it is set up once the first render that draws it is done.
        if (_setUp is false && State is not null && Parts is not null && Strings is not null && ColorScheme is not null && Notifier is not null)
        {
            _setUp = true;
            await BitFcDialogInterop.SetupAsync(JS, _dialogId);
            await EscapeWatch.WatchAsync(_dialogRef);
        }

        // A refused save sends the focus to the field it has to be fixed in, once the message is rendered.
        if (_pendingFocusId is { } id)
        {
            _pendingFocusId = null;
            await BitFcFocusInterop.TryFocusAsync(JS, id);
        }
    }

    private void AddAttendee()
    {
        if (Strings is null)
            return;

        _errors.Remove("attendee");

        if (string.IsNullOrWhiteSpace(_newFirstName) && string.IsNullOrWhiteSpace(_newLastName))
        {
            _errors["attendee"] = Strings.ValidationAttendeeNameRequired;
            _pendingFocusId = _firstNameInputId;
            return;
        }

        _attendees.Add(new BitFullCalendarAttendee
        {
            FirstName = _newFirstName.Trim(),
            LastName = _newLastName.Trim(),
            Id = string.IsNullOrWhiteSpace(_newId) ? null : _newId.Trim()
        });

        _newFirstName = "";
        _newLastName = "";
        _newId = "";
    }

    private void RemoveAttendee(BitFullCalendarAttendee attendee) => _attendees.Remove(attendee);

    // Whether Escape closes the dialog: a save in flight is left alone so the dialog can't be dismissed out from
    // under the change it is committing.
    private bool _ClosesOnEscape => _isSubmitting is false;

    private async Task OnDialogKeyDown(KeyboardEventArgs e)
    {
        if (e.Key is not "Escape") return;

        // One Escape does one thing: a press something inside the dialog claimed first (a field of an
        // EventEditorTemplate clearing itself) is that field's, which Blazor still bubbles up to here. The verdict is
        // read once, so it never outlives the press it was given for.
        if (EscapeWatch.TakeForeign()) return;

        // Only the plain key, the one the dialog claims: an Escape with a modifier is left to the surface the
        // calendar sits in.
        if (e.IsPlainEscape() is false) return;

        // Escape is the standard way out of a modal.
        if (_ClosesOnEscape)
            await OnClose.InvokeAsync();
    }

    private Task OnStartDateChanged(DateTime value)
    {
        if (State is null)
            return Task.CompletedTask;

        // Moving the start carries the end with it, the way every calendar editor behaves: the user
        // is rescheduling the event, not silently shortening it (or inverting the range and being
        // told so only on save). The end picker still sets the length independently.
        var duration = _endDate > _startDate
            ? _endDate - _startDate
            : TimeSpan.FromMinutes(Math.Max(1, State.SlotDurationMinutes));

        _startDate = value;
        _endDate = value + duration;
        return Task.CompletedTask;
    }

    private Task OnEndDateChanged(DateTime value)
    {
        _endDate = value;
        return Task.CompletedTask;
    }

    private async Task Submit()
    {
        // Without the calendar's cascades there is nothing to save into, nor a form it came from.
        if (State is null || Strings is null || Notifier is null)
            return;

        // Last line of defense for every host of this dialog (add entry points and the details
        // dialog's edit overlay): read-only may have been switched on after the dialog opened, so
        // refuse the save rather than mutating state the calendar no longer allows to change - and say so, the way
        // a drop the read-only switch landed in is reported.
        if (CanSubmit is false)
        {
            Notifier.ReportRefusal(BitFullCalendarChangeRefusal.ReadOnly);
            return;
        }

        // Guard against re-entrancy: a second click or Enter press while the first save is still
        // in flight would otherwise add/update the event twice before the dialog closes.
        if (_isSubmitting) return;

        _errors.Clear();
        if (string.IsNullOrWhiteSpace(_title))
            _errors["title"] = Strings.ValidationTitleRequired;
        // A description is optional unless the consumer asked for it (Settings.RequireEventDescription).
        if (State.RequireEventDescription && string.IsNullOrWhiteSpace(_description))
            _errors["description"] = Strings.ValidationDescriptionRequired;
        if (_endDate <= _startDate)
            _errors["endDate"] = Strings.ValidationEndAfterStart;

        if (_isOccurrenceEdit is false && _frequency is not null)
        {
            if (_interval < 1)
                _errors["interval"] = Strings.ValidationRepeatAtLeastOne;
            if (_repeatEnd is BitFullCalendarRepeatEnd.AfterCount && _count < 1)
                _errors["count"] = Strings.ValidationRepeatAtLeastOne;
            if (_repeatEnd is BitFullCalendarRepeatEnd.OnDate && _until.Date < _startDate.Date)
                _errors["until"] = Strings.ValidationUntilBeforeStart;
        }

        var resourceId = string.IsNullOrWhiteSpace(_resource) ? null : _resource;
        // An occurrence edited on its own is measured as part of its series, so the slot it is
        // leaving (still occupied by the series until the save commits) never counts as taken.
        var editingId = _isOccurrenceEdit || _isFollowingEdit ? ExistingEvent!.SeriesId ?? string.Empty
                      : _isEditing ? ExistingEvent!.Id
                      : string.Empty;
        // The save passes through the same gate a drop and a resize do, and says why next to the
        // action instead of silently creating what the calendar would refuse from a drag: an event
        // outside the navigable window could never be reached again, one outside the business hours
        // breaks the constraint the consumer asked for, and one on a taken slot is a double booking.
        // The refusal is reported like every other one (OnRefused), but the reason is shown here, next to the
        // action, rather than as the calendar's notice behind the dialog.
        if (_errors.Count == 0)
        {
            var refusal = State.ValidateRange(editingId, _startDate, _endDate, resourceId);
            Notifier.ReportRefusal(refusal, showNotice: false);
            switch (refusal)
            {
                case BitFullCalendarChangeRefusal.OutOfRange:
                    _errors["endDate"] = Strings.OutOfRangeMessage;
                    break;
                case BitFullCalendarChangeRefusal.OutsideBusinessHours:
                    _errors["overlap"] = Strings.OutsideBusinessHoursMessage;
                    break;
                case BitFullCalendarChangeRefusal.Overlap:
                    _errors["overlap"] = Strings.EventOverlapMessage;
                    break;
                case BitFullCalendarChangeRefusal.Blocked:
                    _errors["overlap"] = Strings.BlockedMessage;
                    break;
            }
        }

        if (_errors.Count > 0)
        {
            _pendingFocusId = FirstInvalidFieldId();
            return;
        }

        _isSubmitting = true;
        try
        {
            var committed = _isOccurrenceEdit ? await SaveOccurrenceAsync(resourceId)
                          : _isFollowingEdit ? await SaveFollowingAsync(resourceId)
                          : await SaveEventAsync(resourceId);

            // Refused by OnChanging: the state is already back where it was, and the dialog stays open with what
            // the user typed so it can be corrected rather than retyped.
            if (committed is false)
                return;

            // Notification succeeded and the change is committed; post-notify callbacks run outside
            // the compensation scope so an OnSaved/OnClose exception does not roll back the change.
            // Prefer the dedicated success path when provided (e.g. the details dialog closes itself
            // only on a real save), otherwise fall back to OnClose for standalone add/edit usages.
            if (OnSaved.HasDelegate)
                await OnSaved.InvokeAsync();
            else
                await OnClose.InvokeAsync();
        }
        finally
        {
            _isSubmitting = false;
        }
    }

    private BitFullCalendarEvent BuildEvent(string id, string? resourceId) => new()
    {
        Id = id,
        Title = _title,
        Description = _description,
        StartDate = _startDate,
        EndDate = _endDate,
        Color = _color,
        Resource = resourceId,
        // The draft starts with the event's own Data, so without an editor template this is exactly what it was.
        Data = _draft.Data,
        Attendees = [.. _attendees],
        IsAllDay = _isAllDay,
        // An occurrence carries its series' lock, which the one-off it becomes does not inherit.
        IsReadOnly = _isEditing && _isOccurrenceEdit is false && ExistingEvent!.IsReadOnly,
        CssClass = _isEditing ? ExistingEvent!.CssClass : null,
        IsBackground = _isEditing && ExistingEvent!.IsBackground,
        IsBlocking = _isEditing && ExistingEvent!.IsBlocking,
        Recurrence = BuildRecurrence()
    };

    private async Task<bool> SaveEventAsync(string? resourceId)
    {
        if (State is null || Notifier is null)
            return false;

        var oldSnapshot = _isEditing && ExistingEvent is not null
            ? BitFullCalendarChangeNotifier.CloneEvent(ExistingEvent)
            : null;

        var ev = BuildEvent(_isEditing ? ExistingEvent!.Id : Guid.NewGuid().ToString("N"), resourceId);

        if (_isEditing)
            State.UpdateEvent(ev);
        else
            State.AddEvent(ev);

        try
        {
            return await Notifier.TryNotifyAsync(new BitFullCalendarChangeEventArgs
            {
                Event = BitFullCalendarChangeNotifier.CloneEvent(ev),
                OldEvent = oldSnapshot,
                Kind = _isEditing ? BitFullCalendarChangeKind.Edit : BitFullCalendarChangeKind.Add,
                Source = BitFullCalendarChangeSource.Dialog
            });
        }
        catch
        {
            // Compensate so the dialog is safe to retry: a throwing notifier must not leave the
            // event committed to State, otherwise a second submit would add a duplicate (Add) or
            // the edit would be applied without its consumers ever being notified. Restore the
            // pre-submit snapshot on edit, or remove the just-added event on add. Only notifier
            // failures roll back - the event is committed once notification succeeds.
            if (_isEditing)
            {
                if (oldSnapshot is not null)
                    State.UpdateEvent(oldSnapshot);
            }
            else
            {
                State.RemoveEvent(ev.Id);
            }
            throw;
        }
    }

    /// <summary>
    /// Saves an occurrence edited on its own, leaving the rest of its series as it was: the series
    /// skips the occurrence's date (an Edit of the master) and a one-off event carrying the edited
    /// fields takes its place (an Add). The two are approved together and reported the way a drag reports a
    /// detached occurrence (<see cref="BitFullCalendarChangeNotifier.CommitDetachAsync"/>).
    /// </summary>
    private async Task<bool> SaveOccurrenceAsync(string? resourceId)
    {
        if (State is null || Notifier is null)
            return false;

        var occurrence = ExistingEvent!;
        var master = State.AllEvents.FirstOrDefault(e => string.Equals(e.Id, occurrence.SeriesId, StringComparison.Ordinal));
        // The series was removed while the dialog was open, so there is no occurrence left to change.
        if (master is null || occurrence.OccurrenceDate is not { } occurrenceDate)
            return true;

        var updatedMaster = BitFullCalendarHelpers.SkipOccurrence(master, occurrenceDate);
        var detached = BuildEvent(Guid.NewGuid().ToString("N"), resourceId);

        State.UpdateEvent(updatedMaster);
        State.AddEvent(detached);

        return await Notifier.CommitDetachAsync(master, updatedMaster, detached, BitFullCalendarChangeSource.Dialog);
    }

    /// <summary>
    /// Saves an occurrence edited with every later one (<see cref="EditFollowing"/>): the series ends before the
    /// occurrence (an Edit of the master) and a new series carrying the edited fields and rule starts from it (an
    /// Add), approved together the way a detached occurrence is. With nothing of the series before the occurrence,
    /// the master itself is edited instead.
    /// </summary>
    private async Task<bool> SaveFollowingAsync(string? resourceId)
    {
        if (State is null || Notifier is null)
            return false;

        // The series was removed while the dialog was open, so there is nothing left to change.
        if (FollowingSeries() is not { } series)
            return true;

        var (master, date) = series;
        if (BitFullCalendarHelpers.EndSeriesBefore(master, date) is not { } ended)
        {
            var oldSnapshot = BitFullCalendarChangeNotifier.CloneEvent(master);
            var whole = BuildEvent(master.Id, resourceId);
            State.UpdateEvent(whole);
            try
            {
                return await Notifier.TryNotifyAsync(new BitFullCalendarChangeEventArgs
                {
                    Event = BitFullCalendarChangeNotifier.CloneEvent(whole),
                    OldEvent = oldSnapshot,
                    Kind = BitFullCalendarChangeKind.Edit,
                    Source = BitFullCalendarChangeSource.Dialog
                });
            }
            catch
            {
                State.UpdateEvent(oldSnapshot);
                throw;
            }
        }

        var following = BuildEvent(Guid.NewGuid().ToString("N"), resourceId);

        State.UpdateEvent(ended);
        State.AddEvent(following);

        return await Notifier.CommitDetachAsync(master, ended, following, BitFullCalendarChangeSource.Dialog);
    }

    /// <summary>
    /// Sent by the browser as each Escape goes down inside the dialog while it claims the key, ahead of the keydown
    /// Blazor then dispatches, with whether something inside the dialog claimed it first - a field of an EventEditorTemplate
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
        if (State is not null)
            State.OnStateChanged -= HandleStateChanged;
        await EscapeWatch.DisposeAsync();
        await BitFcDialogInterop.TeardownAsync(JS, _dialogId);
    }
}
