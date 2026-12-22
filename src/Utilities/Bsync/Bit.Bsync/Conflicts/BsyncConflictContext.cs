namespace Bit.Bsync;

/// <summary>
/// The three document states involved in a conflict, surfaced to an <see cref="IBsyncConflictHandler{TDocument}"/>
/// so it has everything needed to merge. All three are independent copies the handler may mutate.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="RealMaster">The server's current authoritative state.</param>
/// <param name="AssumedMaster">
/// The server state the local edit was based on (the common ancestor), or <see langword="null"/> if
/// the client thought the document was new. The difference between <paramref name="AssumedMaster"/>
/// and <paramref name="RealMaster"/> is precisely the concurrent change made elsewhere.
/// </param>
/// <param name="Fork">The latest local state, including edits made after the conflicting push was sent.</param>
public sealed record BsyncConflictContext<TDocument>(
    TDocument RealMaster,
    TDocument? AssumedMaster,
    TDocument Fork)
    where TDocument : class, IBsyncEntity
{
    /// <summary>
    /// Whether the server may already have applied the local change: the operation was sent before and that answer was
    /// lost (a transport failure, a missing outcome, an answer the server could no longer recognize after its receipt
    /// expired or the operation was reissued), and <see cref="RealMaster"/> does not show whether it was applied (it is not
    /// the operation's own write; later writes may have followed it). A handler whose change is not idempotent, such as one
    /// that adds the local increment of a counter to the server's value, must not apply it again: keep the conflict
    /// (<see cref="BsyncConflictResolution{TDocument}.Defer"/>) or decide without it. Replacing a field with the local value
    /// is idempotent. <see cref="BsyncThreeWayMergeConflictHandler{TDocument}"/> leaves such a conflict on a counter to its
    /// fallback.
    /// </summary>
    public bool MayAlreadyBeApplied { get; init; }
}
