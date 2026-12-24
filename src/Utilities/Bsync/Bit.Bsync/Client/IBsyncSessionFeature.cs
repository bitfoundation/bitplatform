namespace Bit.Bsync;

/// <summary>
/// Something a client adds to every collection's session independently of where its replicas live: platform wake-ups, a
/// replication lease and a channel between the instances (tabs, processes) that share a replica, what the platform
/// reports about the replica's storage (by wrapping <see cref="BsyncSessionOptions{TDocument}.OpenReplica"/>), logging, a
/// conflict policy, and so on. Register it with <see cref="BsyncClientBuilder.AddSessionFeature"/>;
/// <c>UseBrowserLifecycle</c>, <c>UseBrowserTabCoordination</c> and <c>UseBrowserPersistence</c> (Bit.Bsync.Blazor) are
/// features, so they work with every replica storage.
/// </summary>
/// <remarks>
/// Features run after the storage (<see cref="IBsyncClientStorage.Configure"/>) and before a collection's own
/// <c>configure</c>, in the order they were added. A feature that sets a callback another one may have set already
/// (<see cref="BsyncSessionOptions{TDocument}.AttachLifecycle"/>, for example) should combine with it rather than replace it.
/// </remarks>
public interface IBsyncSessionFeature
{
    /// <summary>Returns <paramref name="options"/> with this feature added: a copy (<c>options with { … }</c>).</summary>
    BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity;
}
