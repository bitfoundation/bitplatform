
namespace Bit.Bsync;

/// <summary>
/// Authorized direct reads from an authority, for server-connected hosts (Interactive Server, prerendering,
/// static SSR) that show current server state without a local replica. Applies the same read authorization
/// as the change feed.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public interface IBsyncDocumentReader<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Returns the document if it exists and the caller may read it.</summary>
    Task<BsyncStoredDocument<TDocument>?> GetAsync(BsyncCallContext context, string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns up to <paramref name="limit"/> readable, non-deleted documents in id order, starting after
    /// <paramref name="afterId"/> (keyset pagination). A page filtered by read authorization may be short, but it is
    /// empty only when no readable document follows <paramref name="afterId"/>, so a caller pages until an empty page.
    /// </summary>
    Task<IReadOnlyList<BsyncStoredDocument<TDocument>>> ListAsync(BsyncCallContext context, int limit, string? afterId = null, CancellationToken cancellationToken = default);
}
