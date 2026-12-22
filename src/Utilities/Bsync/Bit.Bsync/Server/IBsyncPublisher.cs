using System.Data.Common;

namespace Bit.Bsync;

/// <summary>
/// Puts server-originated changes into the feed (ADR-014): API endpoints, background jobs, imports and projection
/// rebuilds. Writes are versioned under the same feed lock as replicated writes, with no operation ids or base versions,
/// so a replica's concurrent edit of the same document gets a real conflict.
/// </summary>
/// <remarks>
/// <para>
/// <b>Unchanged content is not republished.</b> A document whose JSON equals the stored one (ignoring
/// <see cref="IBsyncEntity.UpdatedAt"/>) keeps its version, so rebuilding a whole projection adds no feed entries for
/// documents that did not change. Serialization must be deterministic: members of dictionaries and extension data are
/// compared in insertion order.
/// </para>
/// <para>
/// <b>Timestamps.</b> A new document with a default <see cref="IBsyncEntity.UpdatedAt"/> is stamped with the authority's
/// clock; otherwise its timestamp is kept. A changed document keeps its timestamp only when it is later than the stored
/// one; otherwise (a default one, or one read from the stored revision and written back after an edit) it is stamped
/// with a timestamp after the stored one, so every new version has a newer timestamp than the one it replaces, and an
/// editor holding the older revision's timestamp cannot mistake the new version for it (conditional saves compare
/// timestamps). A tombstone is stamped the same way. A given timestamp further ahead of the authority's clock than its
/// <c>MaxClockSkew</c> counts as none: a replica's write that far ahead is refused with <c>clock-skew</c>, and keeping it
/// would move the authority's clock, and with it every later publisher timestamp, as far ahead.
/// </para>
/// <para>
/// <b>From a write handler.</b> An <see cref="IBsyncWriteHandler{TDocument}"/> may publish other documents of the scope it
/// handles, with <see cref="BsyncWriteContext{TDocument}.Transaction"/>: they are versioned in the push's feed and commit
/// with it. A document that the same push writes cannot be published that way (<see cref="InvalidOperationException"/>,
/// which rejects the handled operation with <c>server-error</c>): the handler returns it instead.
/// </para>
/// <para>
/// <b>Transactions.</b> With a <see cref="DbTransaction"/>, the write enlists in the caller's transaction (for example the
/// one EF Core uses for <c>SaveChanges</c>) and the caller commits or rolls back both. Authorities without a database
/// accept only <see langword="null"/>.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public interface IBsyncPublisher<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Creates or replaces <paramref name="document"/> in <paramref name="scope"/>, unless its content is unchanged.</summary>
    Task<BsyncPublishResult> UpsertAsync(string scope, TDocument document, DbTransaction? transaction = null, CancellationToken cancellationToken = default);

    /// <summary>Replaces <paramref name="id"/> in <paramref name="scope"/> with a tombstone, unless it is absent or already deleted.</summary>
    Task<BsyncPublishResult> DeleteAsync(string scope, string id, DbTransaction? transaction = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes <paramref name="scope"/> contain exactly <paramref name="documents"/>: changed and new ones are written,
    /// unchanged ones are left alone, and documents that are no longer listed become tombstones (replicas remove them
    /// through the feed, without a reset).
    /// </summary>
    /// <exception cref="ArgumentException">A document is listed twice; nothing is written.</exception>
    Task<BsyncPublishResult> ReplaceScopeAsync(string scope, IEnumerable<TDocument> documents, DbTransaction? transaction = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes copies of a read-only projection to several scopes (fan-out) in one batch. Use it only for documents that
    /// replicas never write: writable documents shared by several principals belong in one shared scope (ADR-014).
    /// </summary>
    Task<BsyncPublishResult> PublishAsync(TDocument document, IEnumerable<string> scopes, DbTransaction? transaction = null, CancellationToken cancellationToken = default);
}
