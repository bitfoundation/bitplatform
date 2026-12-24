namespace Bit.Bsync;

/// <summary>
/// What a caller waits for with <see cref="IBsyncCollection{TDocument}.SyncAsync"/> (task C4). Parts combine: every part set
/// must be reached.
/// </summary>
/// <param name="CaughtUp">A pull that started after the wait began has read everything the server had.</param>
/// <param name="AllPendingAccepted">No local change is waiting to be uploaded (parked rejections and kept conflicts do not count; see the result).</param>
/// <param name="Documents">
/// Local revisions that must be accepted by the server: a revision counts as accepted once the server accepted an upload of
/// it or of a later revision (<see cref="BsyncRecord{TDocument}.ConfirmedRevision"/>). A revert, or a conflict settled with the
/// server's state, does not count. A <see cref="BsyncCoordinator.SyncAsync"/> wait over several collections needs each
/// revision to name its collection (<see cref="BsyncDocumentRevision.Collection"/>).
/// </param>
public sealed record BsyncGoal(bool CaughtUp = false, bool AllPendingAccepted = false, IReadOnlyList<BsyncDocumentRevision>? Documents = null)
{
    /// <summary>Profile: the replica has the server's latest state (a refresh before showing data).</summary>
    public static BsyncGoal Background { get; } = new(CaughtUp: true);

    /// <summary>Profile: caught up, and everything written locally is uploaded (before going offline or signing out).</summary>
    public static BsyncGoal Complete { get; } = new(CaughtUp: true, AllPendingAccepted: true);

    /// <summary>The server accepted local revision <paramref name="revision"/> (from <see cref="BsyncLocalWriteReceipt"/>) of <paramref name="id"/>, or a later one.</summary>
    public static BsyncGoal Accepted(string id, long revision) => new(Documents: [new BsyncDocumentRevision(id, revision)]);

    /// <summary>
    /// The server accepted local revision <paramref name="revision"/> of <paramref name="id"/> in the coordinated collection
    /// <paramref name="collection"/>, or a later one: the form a <see cref="BsyncCoordinator.SyncAsync"/> wait over several
    /// collections needs (<see cref="BsyncDocumentRevision.Collection"/>).
    /// </summary>
    public static BsyncGoal Accepted(string collection, string id, long revision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(collection);
        return new(Documents: [new BsyncDocumentRevision(id, revision) { Collection = collection }]);
    }

    /// <summary>Both goals.</summary>
    public BsyncGoal And(BsyncGoal other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new BsyncGoal(
            CaughtUp || other.CaughtUp,
            AllPendingAccepted || other.AllPendingAccepted,
            (Documents, other.Documents) switch
            {
                (null, var documents) => documents,
                (var documents, null) => documents,
                var (a, b) => [.. a, .. b],
            });
    }
}
