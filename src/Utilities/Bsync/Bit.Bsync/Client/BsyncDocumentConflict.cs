namespace Bit.Bsync;

/// <summary>A local change kept after it conflicted with a newer server change.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Id">The document id.</param>
/// <param name="Local">The local change that was not applied (a tombstone if it was a delete).</param>
/// <param name="Server">The server state the change conflicted with (a tombstone if the server deleted it). The server may have moved on since; <see cref="IBsyncCollection{TDocument}.GetAsync"/> returns the newest known state.</param>
/// <param name="Base">The server state the local change was based on, if known; useful for three-way merges.</param>
public sealed record BsyncDocumentConflict<TDocument>(string Id, TDocument Local, TDocument Server, TDocument? Base)
    where TDocument : class, IBsyncEntity
{
    /// <summary>
    /// Undecided local changes of earlier conflicts of the document, oldest first (<see cref="BsyncConflict{TDocument}.Earlier"/>):
    /// with the server view, an edit of a document that keeps a conflict that conflicts again keeps both. Resolving the
    /// conflict decides them all, so offer them in the decision.
    /// </summary>
    public IReadOnlyList<TDocument> Earlier { get; init; } = [];
}
