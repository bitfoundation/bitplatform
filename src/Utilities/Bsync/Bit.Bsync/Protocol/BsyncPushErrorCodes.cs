namespace Bit.Bsync;

/// <summary>Well-known <see cref="BsyncPushOutcome{TDocument}.ErrorCode"/> values.</summary>
public static class BsyncPushErrorCodes
{
    /// <summary>The operation or document was malformed.</summary>
    public const string Invalid = "invalid";

    /// <summary>The operation id was already used for a different request.</summary>
    public const string OperationIdReused = "operation-id-reused";

    /// <summary>The document's origin timestamp is further in the future than the server allows.</summary>
    public const string ClockSkew = "clock-skew";

    /// <summary>The caller may not perform this write.</summary>
    public const string Forbidden = "forbidden";

    /// <summary>The server is temporarily unable to decide.</summary>
    public const string Unavailable = "unavailable";

    /// <summary>
    /// The operation is based on a version older than the server's retention horizon and the document no longer
    /// exists (it may have been deleted and purged). Writing it again as a new document is an explicit choice.
    /// </summary>
    public const string BaseExpired = "base-expired";

    /// <summary>
    /// With <see cref="BsyncPushOutcomeKind.RetryLater"/>: nothing was applied because another operation of the same
    /// dependency group was not accepted. Resend the group once that operation is settled.
    /// </summary>
    public const string GroupAborted = "group-aborted";

    /// <summary>
    /// Replica-side rejection: another change of the dependency group was rejected or kept as a conflict, so this change
    /// is parked until that one is resolved or retried.
    /// </summary>
    public const string GroupFailed = "group-failed";

    /// <summary>
    /// Replica-side rejection: a create (an operation without a base version) was sent, its answer was lost, and before the
    /// replica learned the outcome the server's history moved past the point where it was sent (a reset, such as
    /// <c>expired</c> after the server purged tombstones and receipts, or the retention horizon passed the server state the
    /// replica saw of it). The server may have applied it and another device may have deleted the document since, with
    /// nothing left on the server to say so: resending it could bring back a deleted document. Nothing is sent until a
    /// decision: <c>BsyncEngine.RetryRejectedAsync</c> sends it again as a deliberate re-create, <c>BsyncEngine.RevertAsync</c>
    /// discards it. A later local edit or deletion of the document is no such decision: it is stored and the document stays
    /// parked (listed as rejected) until retried or reverted.
    /// </summary>
    public const string OutcomeUnknown = "outcome-unknown";

    /// <summary>Replica-side rejection: the server does not support dependency groups, so the group cannot be sent atomically.</summary>
    public const string GroupsUnsupported = "groups-unsupported";

    /// <summary>
    /// The write refers to something the server does not have yet (for example a parent document another replica has not
    /// uploaded). Sent with <see cref="BsyncPushOutcomeKind.RetryLater"/>: the replica resends the same operation with backoff.
    /// </summary>
    public const string DependencyMissing = "dependency-missing";

    /// <summary>
    /// Replica-only: the operation was too large for the server even on its own (HTTP 413), so it was parked locally and
    /// never applied. Make the document smaller, then retry it.
    /// </summary>
    public const string PayloadTooLarge = "payload-too-large";

    /// <summary>
    /// The server's application code failed on this operation (a validator, an authorization hook or a write handler
    /// threw), A3. Retrying the same operation fails the same way: the replica parks it; fix the server, then retry.
    /// </summary>
    public const string ServerError = "server-error";

    /// <summary>The stored version of the document cannot be read by the server (A3). The replica parks the operation.</summary>
    public const string InvalidDocument = "invalid-document";
}
