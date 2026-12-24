namespace Bit.Bsync;

/// <summary>
/// A document together with the replication metadata the engine needs to track divergence between
/// the local state and the last confirmed server state.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Current">The app-visible state. What queries return and the user edits.</param>
/// <param name="Base">
/// The last server state this record was reconciled with (the "assumed master", used as the common
/// ancestor for three-way merges). <see langword="null"/> for a record created locally that the server
/// has never acknowledged, and for a record hidden because no server state of it is visible any more
/// (<see cref="MissingAfterReset"/>: a resnapshot did not bring it, or a removal or the caller's own write took away read access);
/// <see cref="BaseVersion"/> is kept, so a later edit is still sent on it.
/// </param>
/// <param name="IsDirty">
/// <see langword="true"/> when <paramref name="Current"/> contains local changes not yet confirmed by
/// the server. Dirty records are protected from being overwritten by pulls.
/// </param>
public sealed record BsyncRecord<TDocument>(TDocument Current, TDocument? Base, bool IsDirty)
    where TDocument : class, IBsyncEntity
{
    /// <summary>The server version of <see cref="Base"/>, or <see langword="null"/> if never confirmed.</summary>
    public long? BaseVersion { get; init; }

    /// <summary>
    /// Local revision of <see cref="Current"/>. Incremented by every local write; used to decide whether
    /// an acknowledgement still describes the latest local edit. Never sent to the server.
    /// </summary>
    public long LocalRevision { get; init; }

    /// <summary>
    /// The operation prepared from this record and possibly already sent. It is immutable once created
    /// and is resent unchanged until the server reports a final outcome, even if <see cref="Current"/>
    /// has since changed.
    /// </summary>
    public BsyncPendingOperation<TDocument>? Pending { get; init; }

    /// <summary>
    /// Set when the server permanently rejected the write of <see cref="BsyncRejection.Revision"/>.
    /// A rejected record is not pushed again until a new local write replaces it.
    /// </summary>
    public BsyncRejection? Rejection { get; init; }

    /// <summary>
    /// The newest server state a pull delivered while the record had unconfirmed local changes, when it
    /// is newer than <see cref="Base"/>. The pull checkpoint moves past it, so it is kept here and adopted
    /// if the local change later settles on an older version (for example when a retried push receives a
    /// replayed acknowledgement).
    /// </summary>
    public TDocument? Observed { get; init; }

    /// <summary>The server version of <see cref="Observed"/>.</summary>
    public long? ObservedVersion { get; init; }

    /// <summary>
    /// The replica generation (<see cref="BsyncReplicaCursor.Generation"/>) in which the server state of this
    /// record was last confirmed. Versions are only comparable within one generation.
    /// </summary>
    public long Generation { get; init; }

    /// <summary>
    /// Set when a resnapshot after a reset completed without the server returning this record. The record
    /// is kept for inspection but hidden from queries; it is not a deletion and is not propagated. A later
    /// pull or local write of the same id clears it.
    /// </summary>
    public bool MissingAfterReset { get; init; }

    /// <summary>
    /// An unresolved conflict kept for the application or user (see <see cref="Bit.Bsync.BsyncConflictOutcome.Defer"/>):
    /// the record shows the server's state while the local change waits here. Cleared by resolving or discarding.
    /// </summary>
    public BsyncConflict<TDocument>? Conflict { get; init; }

    /// <summary>
    /// The dependency group this record's unsynchronized change belongs to (<c>BsyncEngine.WriteGroupAsync</c>): the
    /// group's changes are applied by the server all together or not at all. Cleared when the group is accepted.
    /// </summary>
    public BsyncGroup? Group { get; init; }

    /// <summary>
    /// The replica generation (<see cref="BsyncReplicaCursor.Generation"/>) in which an operation of the record's unconfirmed
    /// change was first sent, or <see langword="null"/> if none was. Set when the engine persists an operation for sending,
    /// before the request leaves: from then on the server may have applied the change even when no answer came. Kept while
    /// the change waits, also when its operation is replaced by a new one (a dependency group changed or was released) and
    /// across later local edits, and cleared when the change settles (accepted, reverted, decided after a conflict, answered
    /// <see cref="BsyncPushErrorCodes.BaseExpired"/>, or retried after <see cref="BsyncPushErrorCodes.OutcomeUnknown"/>) or when
    /// its first attempt is rejected (also locally, <see cref="BsyncPushErrorCodes.PayloadTooLarge"/>). An operation persisted
    /// for a request it then does not join (its dependency group was not sent complete) is taken back with its mark. The
    /// engine tells a conflict handler from it whether the change may already be applied
    /// (<see cref="BsyncConflictContext{TDocument}.MayAlreadyBeApplied"/>), and does not resend a create sent before the
    /// server's history moved on (<see cref="BsyncPushErrorCodes.OutcomeUnknown"/>). A store persists it as it is; records
    /// stored without it read it as <see langword="null"/>, and their pending operation then counts as sent.
    /// </summary>
    public long? SentGeneration { get; init; }

    /// <summary>
    /// The newest <see cref="LocalRevision"/> the server accepted (an upload of it settled as accepted), or
    /// <see langword="null"/> if none was accepted since the record was stored. A revert or a conflict settled with the
    /// server's state leaves it unchanged: a revision reached that way was never accepted.
    /// </summary>
    public long? ConfirmedRevision { get; init; }

    /// <summary>Whether the record is waiting to be pushed (dirty and not rejected).</summary>
    public bool IsPushable => IsDirty && Rejection is null;

    /// <summary>The greatest server version known for this record.</summary>
    public long? KnownVersion => (BaseVersion, ObservedVersion) switch
    {
        ({ } b, { } o) => Math.Max(b, o),
        (var b, var o) => b ?? o,
    };
}
