using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// Calls a callback when the browser reports that the network is back (<c>online</c>) or the tab became visible
/// again. Browsers throttle or freeze timers in hidden tabs, so these events are when a sync is most useful. Optionally
/// reports every visibility change (and the visibility at start), for handing the replication lease to a shown tab (E1).
/// </summary>
public sealed class BsyncBrowserLifecycleWatcher : IAsyncDisposable
{
    private readonly Action _wake;
    private readonly Action<bool>? _visibility;
    private IJSObjectReference? _module;
    private DotNetObjectReference<BsyncBrowserLifecycleWatcher>? _self;
    private int _id;

    private BsyncBrowserLifecycleWatcher(Action wake, Action<bool>? visibility)
    {
        _wake = wake;
        _visibility = visibility;
    }

    /// <summary>Starts watching; dispose to stop.</summary>
    public static Task<BsyncBrowserLifecycleWatcher> StartAsync(IJSRuntime js, Action wake, CancellationToken cancellationToken = default) =>
        StartAsync(js, wake, null, cancellationToken);

    /// <summary>Starts watching, also reporting every visibility change to <paramref name="visibility"/> (E1); dispose to stop.</summary>
    public static async Task<BsyncBrowserLifecycleWatcher> StartAsync(IJSRuntime js, Action wake, Action<bool>? visibility, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(wake);
        var watcher = new BsyncBrowserLifecycleWatcher(wake, visibility);
        watcher._module = await BsyncIndexedDbLocalStore<Placeholder>.ImportAsync(js, cancellationToken).ConfigureAwait(false);
        watcher._self = DotNetObjectReference.Create(watcher);
        watcher._id = await watcher._module.InvokeAsync<int>("watchLifecycle", cancellationToken, watcher._self).ConfigureAwait(false);
        return watcher;
    }

    /// <summary>Called from JavaScript.</summary>
    [JSInvokable]
    public void Wake() => _wake();

    /// <summary>Called from JavaScript when the page is shown or hidden.</summary>
    [JSInvokable]
    public void Visibility(bool visible) => _visibility?.Invoke(visible);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_module is { } module)
        {
            _module = null;
            try
            {
                await module.InvokeVoidAsync("unwatchLifecycle", _id).ConfigureAwait(false);
            }
            catch (JSDisconnectedException)
            {
            }
        }

        _self?.Dispose();
    }

    private sealed class Placeholder : IBsyncEntity
    {
        public string Id { get; set; } = string.Empty;

        public BsyncHlcTimestamp UpdatedAt { get; set; }

        public bool Deleted { get; set; }
    }
}
