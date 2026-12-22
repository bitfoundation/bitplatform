namespace Bit.Bsync;

/// <summary>
/// A collection that can read a document for a check without treating the read as one the user saw: a live query judges
/// whether a change affects it this way, so a server-connected collection does not move the write base of an open editor's
/// copy (<see cref="BsyncLiveQuery{TDocument}"/>).
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
internal interface IBsyncProbeReader<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Returns the live document, or <see langword="null"/> if it does not exist or is deleted, changing no write base.</summary>
    Task<TDocument?> ProbeAsync(string id, CancellationToken cancellationToken);
}
