using Microsoft.AspNetCore.Components.Routing;

namespace Bit.BlazorUI;

/// <summary>
/// The .NET side of a surface that closes when the user goes back (the CloseOnBack of <see cref="BitModal"/>,
/// <see cref="BitDialog"/>, <see cref="BitPanel"/> and the BitNavPanel of the Extras): asks the browser for a history entry
/// while the surface is open (Utils.watchBackButton), gives it up once it is not, and hands the surface the press that goes
/// back over it.
/// </summary>
/// <remarks>
/// <paramref name="onBack"/> dismisses the surface the way its other gestures do, and answers whether it closed, or null when it
/// was closed already: one that stayed open keeps its entry, and the user the page. An exception out of it - a guard of the
/// app that threw - is handed to <paramref name="onError"/>, and the surface stays as it was: nothing let it close.
/// <paramref name="surfaceId"/> is the id of an element inside the surface, by which the script tells what covers it. The
/// surface has to be one the script knows (Utils.SURFACES), or the press goes on as if it were not on the screen.
/// </remarks>
internal sealed class BitBackButtonWatch(IJSRuntime js, IServiceProvider services, string surfaceId, Func<Task<bool?>> onBack, Func<Exception, Task> onError) : IAsyncDisposable
{
    // The answers of OnBack, a number since the script has three of them to tell apart (Utils.BACK_*).
    internal const int Stayed = 0;
    internal const int Closed = 1;
    internal const int WasClosed = 2;

    private readonly string _id = $"bit-back-{BitShortId.NewId()}";

    private DotNetObjectReference<BitBackButtonWatch>? _dotnetObj;
    private NavigationManager? _navigationManager;
    private bool _asked;
    private bool _disposed;
    private bool _failed;
    private bool _running;
    private bool _watched;
    private bool _wanted;

    /// <summary>
    /// Watches the Back button or stops watching it. Never faults, so a caller with something more urgent to send need not
    /// wait for it. A surface says so with every render, and one whose watch did not reach the script is watched again with
    /// the next.
    /// </summary>
    public async Task SetAsync(bool wanted)
    {
        if (_disposed) return;

        _wanted = wanted;
        _asked = true;

        await ApplyAsync();
    }

    [JSInvokable("OnBack")]
    public async Task<int> _OnBack()
    {
        if (_disposed || _watched is false) return WasClosed;

        // Given up on while the call that watches it was still on its way: the press is no longer the surface's to take. The
        // script lets go of it with this answer, so there is nothing left to give up.
        if (_wanted is false)
        {
            Forget();
            return WasClosed;
        }

        // Said before the surface is asked, which can take as long as the user does: a press the script hears nothing about is
        // one that was lost with the connection of the circuit, and it asks again. Not waited for.
        _ = InvokeAsync(js.BitUtilsAcknowledgeBackPress(_id));

        bool? closed;

        try
        {
            closed = await onBack();
        }
        catch (JSDisconnectedException)
        {
            return Closed; // the circuit is gone, and the surface with it
        }
        catch (Exception ex)
        {
            // The press arrives from the browser rather than through an event handler of the renderer, where the exception
            // would only reject the call of the script, which takes that for an app that is gone and lets go of the surface.
            // It goes where one out of a click on the close button does - unless the surface is gone already, along with the
            // boundary to hand it to.
            if (_disposed) return Closed;

            try
            {
                await onError(ex);
            }
            catch { } // the app is still there all the same, and so is the surface: a call that fails says it is not

            return Stayed;
        }

        if (closed is false) return Stayed;

        // The script lets go of a surface that says it closed, so one opened again is watched anew.
        Forget();

        return closed is null ? WasClosed : Closed;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;

        _disposed = true;
        _wanted = false;

        await ApplyAsync();

        _dotnetObj?.Dispose();
    }

    // One call at a time: a surface closed while the script that watches it is still being loaded is given up after it has
    // been watched, never before.
    private async Task ApplyAsync()
    {
        if (_running) return;

        _running = true;

        try
        {
            // One that failed is only tried again where it was asked for since it was sent, never on its own: a script that is
            // not there would fail over and over.
            while (_watched != _wanted || (_wanted && _failed && _asked))
            {
                _asked = false;

                if (_wanted)
                {
                    Remember();
                    _dotnetObj ??= DotNetObjectReference.Create(this);
                    // Watched all the same where it fails: a call that timed out can still arrive, and the press with it.
                    // Watching the same id twice is one watch to the script.
                    _failed = await InvokeAsync(js.BitUtilsWatchBackButton(_id, _dotnetObj, surfaceId)) is false;
                }
                else
                {
                    Forget();
                    await InvokeAsync(js.BitUtilsUnwatchBackButton(_id));
                }
            }
        }
        finally
        {
            _running = false;
        }
    }

    private void Remember()
    {
        if (_watched) return;

        _watched = true;

        // Optional, as it is for the container of the modal service: a host without navigation has no page to leave.
        _navigationManager ??= services.GetService(typeof(NavigationManager)) as NavigationManager;
        if (_navigationManager is not null) _navigationManager.LocationChanged += OnLocationChanged;
    }

    private void Forget()
    {
        if (_watched is false) return;

        _watched = false;
        _failed = false;

        if (_navigationManager is not null) _navigationManager.LocationChanged -= OnLocationChanged;
    }

    // A surface that outlives a navigation - a persistent modal, a panel of the layout - is given an entry on top of the new
    // page. The ones that go away with the page they were on do so while the navigation is being rendered, so it is waited for.
    private async void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        await Task.Yield();

        if (_watched is false || _wanted is false) return;

        await InvokeAsync(js.BitUtilsSyncBackButton());
    }

    // Answers whether the call went through. Whatever keeps it from that - a circuit that is gone, a call that timed out, a
    // script that is not there - going back leaves the page as it always did, and nobody waits for the call to hear of it.
    private static async Task<bool> InvokeAsync(ValueTask call)
    {
        try
        {
            await call;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
