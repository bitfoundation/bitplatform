
namespace Bit.Bsync;

/// <summary>Configuration for <see cref="BsyncInMemorySyncServer{TDocument}"/>.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncInMemorySyncServerOptions<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Deep-clone function (for example <c>BsyncDocumentCloner.Json(context.MyDocument)</c>).</summary>
    public required Func<TDocument, TDocument> Cloner { get; init; }

    /// <summary>
    /// Produces a canonical string for a document (for example <c>BsyncDocumentCloner.JsonFingerprint(context.MyDocument)</c>),
    /// used to measure <see cref="MaxDocumentBytes"/> and to tell an unchanged republished document from a changed one.
    /// </summary>
    /// <remarks>
    /// Operation receipts (protocol §4) fingerprint the canonical JSON of the document as received: the JSON the replica sent
    /// when the server is reached over HTTP, otherwise the document serialized with the JSON metadata of
    /// <c>BsyncDocumentCloner.JsonFingerprint</c> or <c>BsyncDocumentCloner.Json</c>, whichever of this option and
    /// <see cref="Cloner"/> comes from them. So a change of this function's output does not make the resend of an earlier
    /// operation look like another request. Only when neither carries JSON metadata does an in-process receipt hash this
    /// function's text instead.
    /// </remarks>
    public required Func<TDocument, string> Fingerprint { get; init; }

    /// <summary>The physical clock used to validate origin timestamps. Defaults to the system clock.</summary>
    public IBsyncPhysicalClock? PhysicalClock { get; init; }

    /// <summary>
    /// How far a document's origin <see cref="IBsyncEntity.UpdatedAt"/> may be ahead of server time before
    /// the write is rejected with <see cref="BsyncPushErrorCodes.ClockSkew"/>. Default five minutes.
    /// </summary>
    public TimeSpan MaxClockSkew { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Maximum operations accepted in one push request. Default 1000.</summary>
    public int MaxOperationsPerPush { get; init; } = 1000;

    /// <summary>Maximum changes returned by one pull, regardless of the requested batch size. Default 1000.</summary>
    public int MaxPageSize { get; init; } = 1000;

    /// <summary>
    /// A backup to start from (see <see cref="BsyncInMemorySyncServer{TDocument}.CreateBackup"/>). The restored
    /// server gets a new epoch, so replicas holding checkpoints from the original must reset. A restore needs an explicit
    /// <see cref="VersionFloor"/>.
    /// </summary>
    public BsyncInMemorySyncServerBackup<TDocument>? RestoreFrom { get; init; }

    /// <summary>
    /// The lowest version the server may issue next is <c>VersionFloor + 1</c> (and above the backup's sequence). After a
    /// restore, set it at or above every version the lost history may have issued, so no version is ever reused for a
    /// different state (docs/protocol.md, section 6.1): a new epoch alone does not protect a replica whose pending change
    /// is based on a lost version that the restored server issues again for another state. Required with
    /// <see cref="RestoreFrom"/> (the constructor throws without it); pass the backup's sequence only when nothing was
    /// committed after the backup. Default <see langword="null"/>: versions start at 1.
    /// </summary>
    public long? VersionFloor { get; init; }

    /// <summary>
    /// Optional fingerprint of what the caller may see (for example a hash of roles, grants or a filter). It is
    /// bound into every checkpoint; when it changes, the caller's old checkpoint yields
    /// <see cref="BsyncResetReasons.ScopeChanged"/> and the replica resnapshots, which removes documents it may no longer
    /// read and brings back regranted ones even if they did not change.
    /// </summary>
    public Func<BsyncCallContext, string>? ScopeFingerprint { get; init; }

    /// <summary>
    /// Optional read authorization. Documents the caller may not read are left out of its pull pages, and
    /// conflict or replayed outcomes that would reveal such a document are returned as
    /// <see cref="BsyncPushErrorCodes.Forbidden"/> rejections without the document.
    /// </summary>
    /// <remarks>
    /// This rule only filters, with or without read membership (<see cref="Readers"/> or <see cref="Rules"/>): the authority
    /// cannot tell whether a caller it refuses ever held a document, so a document a write makes unreadable is never
    /// removed from the replicas that pulled it before (a removal could name a document the caller never saw). Keep the
    /// rule independent of content that can change; express readability that follows the content as <see cref="Readers"/>
    /// or <see cref="Rules"/>, whose revocations are removals, and readability that follows the caller with
    /// <see cref="ScopeFingerprint"/>.
    /// </remarks>
    public Func<BsyncCallContext, TDocument, bool>? CanRead { get; init; }

    /// <summary>
    /// Optional write authorization, checked before validation. Receives the operation and the current
    /// state (if any). A refused write is rejected with <see cref="BsyncPushErrorCodes.Forbidden"/>.
    /// </summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, bool>? CanWrite { get; init; }

    /// <summary>
    /// Optional application validation. Return <see langword="null"/> to allow the operation, or an error
    /// code to reject it permanently. Receives the caller, the operation and the current server state, if any.
    /// </summary>
    public Func<BsyncCallContext, BsyncPushOperation<TDocument>, TDocument?, string?>? Validator { get; init; }

    /// <summary>
    /// Optional read membership (ADR-015): the principal keys that may read a document, computed at every write. With it,
    /// each caller's pull returns only documents it may read, in full pages, and documents that leave its view are listed
    /// as removals (or, for replicas without that feature, answered with <c>scope-changed</c>). Set together with
    /// <see cref="PrincipalKey"/>.
    /// </summary>
    public Func<TDocument, IEnumerable<string>>? Readers { get; init; }

    /// <summary>The caller's principal key for <see cref="Readers"/> (for example a user id claim); <see langword="null"/> reads nothing.</summary>
    public Func<BsyncCallContext, string?>? PrincipalKey { get; init; }

    /// <summary>
    /// Declarative sync rules (C1) instead of <see cref="Readers"/> and <see cref="PrincipalKey"/>: documents join the
    /// buckets of their rule values, and replicas pull per subscription.
    /// </summary>
    public BsyncRules<TDocument>? Rules { get; init; }

    /// <summary>
    /// Optional authorization for writes that change a document's readers (A5), checked after <see cref="CanWrite"/> when
    /// <see cref="Readers"/> is set. It receives the readers before the write (empty for a new document) and the readers
    /// the submitted document would grant; it is not called for deletes or when the readers stay the same. A refused write
    /// is rejected with <see cref="BsyncPushErrorCodes.Forbidden"/>. Without it, every current reader may change the readers,
    /// including removing other readers.
    /// </summary>
    public Func<BsyncCallContext, BsyncReaderChange<TDocument>, bool>? CanChangeReaders { get; init; }

    /// <summary>
    /// Largest document accepted on push (P2), measured as the UTF-8 length of <see cref="Fingerprint"/> (the document's
    /// JSON with <c>BsyncDocumentCloner.JsonFingerprint</c>). A larger one is rejected with <c>payload-too-large</c>.
    /// <see langword="null"/> (the default) means no limit.
    /// </summary>
    public int? MaxDocumentBytes { get; init; }

    /// <summary>
    /// Most document bytes (measured as for <see cref="MaxDocumentBytes"/>) in one pull page (P2); a page ends early, with
    /// <c>hasMore</c>, once it is reached, and always holds at least one change. <see langword="null"/> means no limit.
    /// </summary>
    public int? MaxPageBytes { get; init; }

    /// <summary>
    /// Optional application logic for every write about to be accepted (ADR-014): return a canonical document, a conflict,
    /// a permanent rejection, or <see cref="BsyncWriteDecision{TDocument}.RetryLater"/> (no receipt is stored, so the replica
    /// resends the same operation later). This server has no database: the handler gets no connection or transaction,
    /// must not have side effects, and runs under the server's lock, so it must complete synchronously.
    /// </summary>
    public IBsyncWriteHandler<TDocument>? WriteHandler { get; init; }
}
