
namespace Bit.Bsync;

/// <summary>
/// Where a client keeps its replicas (D2). <c>UseIndexedDb</c> (Bit.Bsync.Blazor) and <c>UseSqlite</c> (Bit.Bsync.Storage.Sqlite)
/// provide one; implement it for another store.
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
