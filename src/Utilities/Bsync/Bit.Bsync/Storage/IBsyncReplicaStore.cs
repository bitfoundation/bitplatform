namespace Bit.Bsync;

/// <summary>
/// A durable <see cref="IBsyncLocalStore{TDocument}"/> that knows the identity of the replica it holds: what a
/// <see cref="BsyncReplicaStorage"/> opens for an account's collection. The built-in stores (IndexedDB, SQLite, Bsqlite,
/// BlazeDb) implement it.
/// </summary>
/// <remarks>
/// <para>
/// The identity is created with the replica's storage and removed with it. Its <see cref="BsyncReplicaIdentity.Incarnation"/>
/// becomes the HLC node id of every write on the replica, so it must change whenever the storage may be a copy (a
/// restored backup) and must not survive the replica's deletion: a replica created again must not reuse a node id whose
/// timestamps its predecessor already issued.
/// </para>
/// <para>
/// When the store also implements <see cref="IAsyncDisposable"/>, the session disposes it when the replica closes.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public interface IBsyncReplicaStore<TDocument> : IBsyncLocalStore<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Returns the replica id and its current incarnation, creating them with the replica if needed.</summary>
    Task<BsyncReplicaIdentity> GetReplicaIdentityAsync(CancellationToken cancellationToken = default);
}
