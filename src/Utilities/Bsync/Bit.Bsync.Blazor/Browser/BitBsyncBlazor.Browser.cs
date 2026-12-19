namespace Bit.Bsync;

/// <summary>The browser features of <see cref="BitBsync.AddBitBsyncServices"/>, for every replica storage.</summary>
public static partial class BitBsyncBlazor
{
    /// <summary>
    /// Syncs as soon as the browser reports that the network is back or the tab is shown again, whatever the replica storage
    /// (<see cref="BsyncBrowserLifecycleFeature"/>). <c>UseIndexedDb</c> adds it unless told not to; add it yourself with
    /// <c>UseBlazeDb</c>, <c>UseBsqlite</c> or a storage of your own. Blazor WebAssembly only.
    /// </summary>
    public static BsyncClientBuilder UseBrowserLifecycle(this BsyncClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddSessionFeature(BsyncBrowserLifecycleFeature.Instance);
    }

    /// <summary>
    /// Lets one tab replicate a replica every tab opens (a Web Locks lease per account and collection) and connects the tabs
    /// with a BroadcastChannel (<see cref="BsyncBrowserTabCoordinationFeature"/>). <c>UseIndexedDb</c> adds it unless told
    /// not to; add it yourself with <c>UseBsqlite</c> or a storage of your own that tabs share. Not needed with
    /// <c>UseBlazeDb</c>, where one tab holds a replica at a time. Blazor WebAssembly only.
    /// </summary>
    public static BsyncClientBuilder UseBrowserTabCoordination(this BsyncClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddSessionFeature(BsyncBrowserTabCoordinationFeature.Instance);
    }

    /// <summary>
    /// Reports the browser origin's storage estimate and eviction protection in <see cref="BsyncStatus"/>, whatever the
    /// replica storage (<see cref="BsyncBrowserPersistenceFeature"/>). With <paramref name="requestOnOpen"/> it also asks the
    /// browser for persistent storage when a replica opens, and again later after a refusal; Firefox may show the user a
    /// prompt for it, so pass <see langword="false"/> to ask at a moment of the application's choosing with
    /// <see cref="BsyncBrowserStorage.RequestPersistenceAsync"/>. <c>UseIndexedDb</c> adds it unless told not to; add it
    /// yourself with <c>UseBsqlite</c> or a storage of your own (<c>UseBlazeDb</c> reports both itself). The last call
    /// wins. Blazor WebAssembly only.
    /// </summary>
    public static BsyncClientBuilder UseBrowserPersistence(this BsyncClientBuilder builder, bool requestOnOpen = true)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return requestOnOpen
            ? builder.RemoveSessionFeature(BsyncBrowserPersistenceFeature.ReportOnly).AddSessionFeature(BsyncBrowserPersistenceFeature.Instance)
            : builder.RemoveSessionFeature(BsyncBrowserPersistenceFeature.Instance).AddSessionFeature(BsyncBrowserPersistenceFeature.ReportOnly);
    }
}
