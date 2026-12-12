
namespace Bit.Bsync;

/// <summary>
/// Where a client keeps its replicas (D2): the low-level contract. <c>UseIndexedDb</c> (Bit.Bsync.Blazor), <c>UseSqlite</c>
/// (Bit.Bsync.Storage.Sqlite), <c>UseBsqlite</c> (Bit.Bsync.Storage.Bsqlite) and <c>UseBlazeDb</c> (Bit.Bsync.Storage.BlazeDb)
/// provide one. To keep replicas in another local database, derive from <see cref="BsyncReplicaStorage"/>, which implements
/// this interface from a store and its replica identity; implement this interface directly only to shape the session
/// options in a way that base class does not cover.
/// </summary>
public interface IBsyncClientStorage
{
    /// <summary>
    /// Completes a collection's session options with how its replica is opened (and, where it applies, deleted, leased
    /// between tabs and woken by the platform). Return a copy (<c>options with { … }</c>).
    /// </summary>
    BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity;
}
