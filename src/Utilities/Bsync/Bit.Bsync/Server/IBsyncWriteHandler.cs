namespace Bit.Bsync;

/// <summary>
/// Application logic that runs inside an authority's transaction when a replicated write is about to be accepted
/// (ADR-014): recompute fields, enforce rules that need other rows, and write the application's own tables so they
/// commit atomically with the feed.
/// </summary>
/// <remarks>
/// <para>
/// Called for each operation that passed the protocol checks (clock skew, retention, <c>CanWrite</c>, <c>Validator</c>,
/// base version), and again when the push's transaction is retried or resent: everything it writes through
/// <see cref="BsyncWriteContext{TDocument}.Transaction"/> was undone then, anything else it did was not. Never called for a
/// replayed operation: the stored outcome is returned instead (I04, I11).
/// </para>
/// <para>
/// Do not commit, roll back or close <see cref="BsyncWriteContext{TDocument}.Transaction"/>, and do not hold it across
/// network calls: the feed is locked for the whole request. Return <see cref="BsyncWriteDecision{TDocument}.RetryLater"/>
/// instead. A database, I/O, timeout or cancellation exception fails the whole request, which the client retries with the
/// same operation ids. So does a transient one wrapped in another exception, as EF Core throws it. Any other exception
/// rejects only this operation with <c>server-error</c> and undoes the handler's writes (A3), and so does a database error
/// that is the same on every retry: a violated constraint, or a wrapped error that is not transient.
/// </para>
/// <para>
/// The SQL Server, PostgreSQL and EF Core authorities (D8) run every handler of a request first and write their own feed
/// rows afterwards in one statement batch, so a handler does not see the feed rows of earlier operations of the same request.
/// </para>
/// <para>
/// A canonical document (<see cref="BsyncWriteDecision{TDocument}.Accept"/>) is stored as returned, its
/// <see cref="IBsyncEntity.UpdatedAt"/> included: no authority restamps or checks it. Keep the submitted one
/// (<see cref="BsyncWriteContext{TDocument}.Submitted"/> carries it). It is the write's origin timestamp: the replica
/// recognizes its own write by it when a resend meets a conflict (protocol §5), and code that identifies the revision it
/// saved by its timestamp (conditional saves) learns the stored one from the accepted outcome. A handler that changes it
/// makes the write look like another writer's to that recognition.
/// </para>
/// <para>
/// The handler may publish other documents of the scope it handles through the authority's
/// <see cref="IBsyncPublisher{TDocument}"/>, with <see cref="BsyncWriteContext{TDocument}.Transaction"/>: they are
/// versioned in the push's feed (the database authorities issue their versions from the push's own, so they never collide)
/// and commit or roll back with the operation. Publishing a document that the same push writes throws
/// <see cref="InvalidOperationException"/>, which rejects the operation with <c>server-error</c>: return that document
/// instead.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public interface IBsyncWriteHandler<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Decides one write.</summary>
    ValueTask<BsyncWriteDecision<TDocument>> HandleAsync(BsyncWriteContext<TDocument> write, CancellationToken cancellationToken);
}
