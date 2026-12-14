using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// The session feature of <see cref="BitBsyncBlazor.UseBrowserTabCoordination"/>, for a replica every tab of a browser
/// profile opens at once (IndexedDB, Bit.Bsqlite): one tab replicates, holding a Web Locks lease per account and collection
/// (<see cref="BsyncBrowserReplicaLease"/>, named <c>bsync-{account}-{collection}</c>), and the tabs tell each other about
/// committed changes and ask the holder to push over a BroadcastChannel (<see cref="BsyncBrowserPeerChannel"/>). Without it
/// every tab replicates. A storage that coordinates its own tabs (BlazeDb's multi-tab mode) keeps its own lease
/// and channel; one that lets one tab hold a replica at a time (BlazeDb otherwise) does not need it.
/// </summary>
public sealed class BsyncBrowserTabCoordinationFeature : IBsyncSessionFeature
{
    private BsyncBrowserTabCoordinationFeature()
    {
    }

    /// <summary>The one instance, which <see cref="BsyncClientBuilder.AddSessionFeature"/> adds once however often it is given.</summary>
    public static BsyncBrowserTabCoordinationFeature Instance { get; } = new();

    /// <inheritdoc />
    public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(options);
        return Coordinate(services.GetRequiredService<IJSRuntime>(), collection.Name, options);
    }

    // The lease and channel names are stored by the browser across releases (frozen identifiers): keep their spelling.
    // A storage that coordinates its own tabs (BlazeDb's multi-tab mode) keeps its lease and channel.
    private static BsyncSessionOptions<TDocument> Coordinate<TDocument>(IJSRuntime js, string collection, BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity =>
        options with
        {
            AcquireLease = options.AcquireLease ?? (async (account, cancellationToken) =>
                await BsyncBrowserReplicaLease.TryAcquireAsync(js, $"bsync-{account}-{collection}", cancellationToken).ConfigureAwait(false)),

            // Tabs sharing the replica announce their changes and ask the lease holder to push (E1).
            OpenPeerChannel = options.OpenPeerChannel ?? (async (account, cancellationToken) =>
                await BsyncBrowserPeerChannel.OpenAsync(js, $"bsync-{account}-{collection}", cancellationToken).ConfigureAwait(false)),
        };
}
