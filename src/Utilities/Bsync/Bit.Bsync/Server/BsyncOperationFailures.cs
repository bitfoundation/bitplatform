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
    public static bool IsDeterministic(Exception error) => error is not (OperationCanceledException or System.Data.Common.DbException
        or TimeoutException or IOException or OutOfMemoryException or BsyncTransportException);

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
