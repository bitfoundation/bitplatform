using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// The session feature of <see cref="BitBsyncBlazor.UseBrowserTabCoordination"/>, for a replica every tab of a browser
/// profile opens at once (IndexedDB, Bit.Bsqlite): one tab replicates, holding a Web Locks lease per account and collection
/// (<see cref="BsyncBrowserReplicaLease"/>, named <c>bsync-{account}-{collection}</c>, or a length-prefixed
/// <c>bsync~</c> name for a collection whose name holds a <c>-</c>), and the tabs tell each other about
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

    // A storage that coordinates its own tabs (BlazeDb's multi-tab mode) keeps its lease and channel.
    private static BsyncSessionOptions<TDocument> Coordinate<TDocument>(IJSRuntime js, string collection, BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity =>
        options with
        {
            AcquireLease = options.AcquireLease ?? (async (account, cancellationToken) =>
                await BsyncBrowserReplicaLease.TryAcquireAsync(js, Name(account, collection), cancellationToken).ConfigureAwait(false)),

            // Tabs sharing the replica announce their changes and ask the lease holder to push (E1).
            OpenPeerChannel = options.OpenPeerChannel ?? (async (account, cancellationToken) =>
                await BsyncBrowserPeerChannel.OpenAsync(js, Name(account, collection), cancellationToken).ConfigureAwait(false)),
        };

    /// <summary>
    /// The lease and channel name of an account's replica of a collection. Tabs of two releases of an app share them while
    /// a deployment rolls out (frozen identifiers): keep their spelling. Read up to its last <c>-</c>,
    /// <c>bsync-{account}-{collection}</c> names one pair only while the collection has no <c>-</c>, so a collection with
    /// one gets a length-prefixed name instead, which no <c>bsync-</c> name equals: account <c>a-b</c> with collection
    /// <c>c</c> and account <c>a</c> with collection <c>b-c</c> never share a lease.
    /// </summary>
    internal static string Name(string account, string collection) =>
        collection.Contains('-', StringComparison.Ordinal)
            ? $"bsync~{account.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)}~{account}~{collection}"
            : $"bsync-{account}-{collection}";
}
