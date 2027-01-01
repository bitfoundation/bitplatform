using System.ComponentModel;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Bit.BlazorUI;

internal enum BitFullCalendarRecurrenceScope { This, Following, All }

/// <summary>
/// Asks whether an edit or a delete opened on a recurring occurrence applies to that occurrence alone, to it and every
/// later one (offered when <see cref="OnConfirmFollowing"/> is set), or to the whole series. "This event" is
/// preselected: it is the change that cannot reach further than the one date the user opened.
/// </summary>
/// <remarks>
/// Rendered by <see cref="BitFullCalendar"/> alone: it is not meant to be used on its own.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitFcRecurrenceScopeDialog : IAsyncDisposable
{
    [Inject] private IJSRuntime JS { get; set; } = default!;

    // Read for its notification alone: of what the calendar cascades, only the state renders a part again.
    [CascadingParameter] public BitFullCalendarState? State { get; set; }
    [CascadingParameter] public BitFullCalendarStrings? Strings { get; set; }
    [CascadingParameter] internal BitFcParts? Parts { get; set; }

    [Parameter] public EventCallback OnCancel { get; set; }

    /// <summary>Raised with <c>true</c> when the whole series was chosen, <c>false</c> for this occurrence only.</summary>
    [Parameter] public EventCallback<bool> OnConfirm { get; set; }

    /// <summary>
    /// Raised, in place of <see cref="OnConfirm"/>, when this occurrence and every later one was chosen. The choice is
    /// offered only while this is set.
    /// </summary>
    [Parameter] public EventCallback OnConfirmFollowing { get; set; }

    /// <summary>The question being asked, such as "Delete recurring event".</summary>
    [Parameter] public string Title { get; set; } = string.Empty;

    private readonly string _titleId = $"bfc-scope-title-{BitShortId.NewId()}";
    private readonly string _groupName = $"bfc-scope-{BitShortId.NewId()}";

    private ElementReference _dialogRef;
    // The id of the dialog element: the focus trap and the focus it hands back as it closes are kept by it.
    private readonly string _dialogId = $"bfc-dlg-{BitShortId.NewId()}";
    private BitFullCalendarRecurrenceScope _scope;
    private bool _setUp;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // A modal of its own on top of the details dialog, so it takes focus and traps Tab the same way. Without the
        // calendar's cascades it is not drawn, so it is set up once the first render that draws it is done.
        if (_setUp is false && Strings is not null && Parts is not null)
        {
            _setUp = true;
            await BitFcDialogInterop.SetupAsync(JS, _dialogId);
        }
    }

    private async Task OnDialogKeyDown(KeyboardEventArgs e)
    {
        // Only the plain key, the one the dialog claims: an Escape with a modifier is left to the surface the
        // calendar sits in.
        if (e.IsPlainEscape())
            await OnCancel.InvokeAsync();
    }

    private Task Confirm() => _scope is BitFullCalendarRecurrenceScope.Following && OnConfirmFollowing.HasDelegate
        ? OnConfirmFollowing.InvokeAsync()
        : OnConfirm.InvokeAsync(_scope is BitFullCalendarRecurrenceScope.All);

    public async ValueTask DisposeAsync()
    {
        await BitFcDialogInterop.TeardownAsync(JS, _dialogId);
    }
}
