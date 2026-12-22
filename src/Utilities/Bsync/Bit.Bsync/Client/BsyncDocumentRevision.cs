namespace Bit.Bsync;

/// <summary>A document's local revision, as returned in <see cref="BsyncLocalWriteReceipt.LocalRevision"/>.</summary>
/// <param name="Id">The document id.</param>
/// <param name="Revision">The local revision.</param>
public sealed record BsyncDocumentRevision(string Id, long Revision)
{
    /// <summary>
    /// The name of the coordinated collection the document belongs to (<see cref="BsyncCoordination.Name"/>), or
    /// <see langword="null"/>. <see cref="BsyncCoordinator.SyncAsync"/> sends each collection only the revisions that name it,
    /// so the same id in two collections never counts the other's acceptance; it needs the name whenever the wait covers more
    /// than one collection. A collection's or session's own wait accepts no name but its own: its coordinated name, or else the
    /// name it was registered with (<c>AddCollection</c>).
    /// </summary>
    public string? Collection { get; init; }
}
