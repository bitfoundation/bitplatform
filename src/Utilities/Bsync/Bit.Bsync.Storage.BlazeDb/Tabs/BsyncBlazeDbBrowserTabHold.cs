using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Bit.Bsync;

/// <summary>
/// The Web Lock with which a browser tab says that it has an account's BlazeDb database open in multi-tab mode, or that no
/// tab may (<see cref="IBsyncBlazeDbTabEnvironment.TryHoldAsync"/>). The browser releases it when the page is gone.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed partial class BsyncBlazeDbBrowserTabHold : IAsyncDisposable
{
    private readonly string _handle = Guid.NewGuid().ToString("N");
    private bool _disposed;

    private BsyncBlazeDbBrowserTabHold()
    {
    }

    /// <summary>Takes the lock <paramref name="name"/> if it is free for this mode, otherwise returns null.</summary>
    public static async Task<BsyncBlazeDbBrowserTabHold?> TryAcquireAsync(string name, bool exclusive)
    {
        await BsyncBlazeDbBrowserTabChannel.EnsureModuleAsync().ConfigureAwait(false);
        var held = new BsyncBlazeDbBrowserTabHold();
        return await HoldLock(held._handle, name, exclusive).ConfigureAwait(false) ? held : null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            await ReleaseLock(_handle).ConfigureAwait(false);
        }
    }

    [JSImport("hold", BsyncBlazeDbBrowserTabChannel.ModuleName)]
    private static partial Task<bool> HoldLock(string handle, string name, bool exclusive);

    [JSImport("release", BsyncBlazeDbBrowserTabChannel.ModuleName)]
    private static partial Task ReleaseLock(string handle);
}
