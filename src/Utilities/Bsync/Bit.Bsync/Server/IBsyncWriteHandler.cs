namespace Bit.Bsync;

/// <summary>
/// Application logic that runs inside an authority's transaction when a replicated write is about to be accepted
/// (ADR-014): recompute fields, enforce rules that need other rows, and write the application's own tables so they
/// commit atomically with the feed.
/// </summary>
/// <remarks>
/// <para>
/// Called once per operation that passed the protocol checks (clock skew, retention, <c>CanWrite</c>, <c>Validator</c>,
/// base version). Never called for a replayed operation: the stored outcome is returned instead (I04, I11).
/// </para>
/// <para>
/// Do not commit, roll back or close <see cref="BsyncWriteContext{TDocument}.Transaction"/>, and do not hold it across
/// network calls: the feed is locked for the whole request. Return <see cref="BsyncWriteDecision{TDocument}.RetryLater"/>
/// instead. A database, I/O or timeout exception fails the whole request, which the client retries with the same
/// operation ids; any other exception rejects only this operation with <c>server-error</c> and undoes the handler's
/// writes (A3).
/// </para>
/// <para>
/// The SQL Server and PostgreSQL authorities (D8) run every handler of a request first and write their own feed rows
/// afterwards in one statement batch, so a handler does not see the feed rows of earlier operations of the same request.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public interface IBsyncWriteHandler<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Decides one write.</summary>
    ValueTask<BsyncWriteDecision<TDocument>> HandleAsync(BsyncWriteContext<TDocument> write, CancellationToken cancellationToken);
}
