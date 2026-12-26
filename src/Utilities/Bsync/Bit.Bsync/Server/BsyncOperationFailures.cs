using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Bit.Bsync;

/// <summary>
/// A3: an operation that fails deterministically (application code throws, or the stored document cannot be read) is
/// rejected on its own with a stable code, instead of failing the whole push with a retryable 503 that the replica would
/// resend forever. Infrastructure faults (database, I/O, timeouts, cancellation) still propagate and stay retryable.
/// </summary>
internal static class BsyncOperationFailures
{
    private static readonly Counter<long> Failures = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.authority.operation_failures", "{operation}",
        "Operations rejected because application code or a stored document failed deterministically (A3), by error code.");

    /// <summary>Whether <paramref name="error"/> would fail again on every retry (so it rejects the operation).</summary>
    public static bool IsDeterministic(Exception error) => error is not (OperationCanceledException or DbException
        or TimeoutException or IOException or OutOfMemoryException or BsyncTransportException)
        && !IsTransient(error, static database => database.IsTransient);

    /// <summary>
    /// Whether <paramref name="error"/> is, or wraps, a timeout or a database error that <paramref name="isTransient"/>
    /// accepts. EF Core wraps the database's error in a <c>DbUpdateException</c>, and its SQL Server provider that one again
    /// in an <see cref="InvalidOperationException"/>. A wrapped error that is not transient (a constraint violation) fails
    /// again on every retry. A cancellation, or an answer that is already a protocol error, stays what it is, whatever it wraps.
    /// </summary>
    public static bool IsTransient(Exception error, Func<DbException, bool> isTransient)
    {
        for (var current = error; current is not (null or OperationCanceledException or BsyncTransportException); current = current.InnerException)
        {
            if (current is TimeoutException || (current is DbException database && isTransient(database)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a SQL Server error is transient: a deadlock victim, a lock or command timeout, a lost connection, and Azure
    /// SQL throttling or failover. SqlClient never sets <see cref="DbException.IsTransient"/>.
    /// </summary>
    public static bool IsTransientSqlServerError(int number) => number is 1205 or 1222 or -2 or 53 or 64 or 233 or 10053 or 10054 or 10060
        or 4060 or 40143 or 40197 or 40501 or 40613 or 49918 or 49919 or 49920 or 10928 or 10929;

    /// <summary>
    /// The longest error code application code may answer, in UTF-16 code units (protocol section 7). The database
    /// authorities store a rejection's code in a column of this length.
    /// </summary>
    public const int MaxErrorCodeLength = 256;

    /// <summary>
    /// Returns <paramref name="outcome"/>, the answer of application code (a validator's code, a write handler's rejection
    /// or retry), unless its code is longer than <see cref="MaxErrorCodeLength"/>. Such a code is a deterministic failure of
    /// that code (A3): the operation is rejected with <see cref="BsyncPushErrorCodes.ServerError"/>, instead of a receipt
    /// no database authority can store failing the whole push on every retry.
    /// </summary>
    public static BsyncPushOutcome<TDocument> Checked<TDocument>(BsyncPushOutcome<TDocument> outcome)
        where TDocument : class, IBsyncEntity =>
        outcome.ErrorCode is { Length: > MaxErrorCodeLength }
            ? Reject<TDocument>(outcome.OperationId, BsyncPushErrorCodes.ServerError, new InvalidOperationException($"The application answered an error code longer than {MaxErrorCodeLength} characters."))
            : outcome;

    /// <summary>
    /// Rejects one operation with <paramref name="code"/> (<see cref="BsyncPushErrorCodes.ServerError"/> or
    /// <see cref="BsyncPushErrorCodes.InvalidDocument"/>), counting it and recording the exception on the current activity. The
    /// message never carries the exception's text, which may describe server internals.
    /// </summary>
    public static BsyncPushOutcome<TDocument> Reject<TDocument>(string operationId, string code, Exception error)
        where TDocument : class, IBsyncEntity
    {
        Failures.Add(1, new KeyValuePair<string, object?>("error.type", code));
        Activity.Current?.AddException(error);
        return BsyncPushOutcome<TDocument>.Rejected(
            operationId,
            code,
            code == BsyncPushErrorCodes.InvalidDocument ? "The server cannot read the stored document." : "The server could not apply this change.");
    }
}
