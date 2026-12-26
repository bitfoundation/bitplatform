using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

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

    // PostgreSQL's object_not_in_prerequisite_state. Npgsql calls it transient, but inside an operation it is an answer of
    // the application's database code (a trigger that raises it), which is the same on every retry.
    private const string ObjectNotInPrerequisiteState = "55000";

    /// <summary>
    /// Whether <paramref name="error"/>, thrown while one operation was decided, would fail again on every retry (so it
    /// rejects the operation). <paramref name="isTransient"/> is the authority's own check. A wrapped cancellation is a
    /// time limit of the application's code, so it is retried like any other timeout; a regular expression that takes too
    /// long takes too long again.
    /// </summary>
    public static bool IsDeterministic(Exception error, Func<Exception, bool> isTransient)
    {
        if (error is BsyncTransportException)
        {
            return false;
        }

        for (var current = error; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case OperationCanceledException:
                    return false;
                case RegexMatchTimeoutException or DbException { SqlState: ObjectNotInPrerequisiteState }:
                    return true;
            }
        }

        return error is not (DbException or TimeoutException or IOException or OutOfMemoryException) && !isTransient(error);
    }

    /// <summary>
    /// <see cref="IsDeterministic(Exception, Func{Exception, bool})"/> for an authority without a database: only an error
    /// whose provider calls it transient is.
    /// </summary>
    public static bool IsDeterministic(Exception error) => IsDeterministic(error, static failure => IsTransient(failure, static database => database.IsTransient));

    /// <summary>
    /// Whether <paramref name="error"/> is, or wraps, a timeout, a cancellation or a database error that
    /// <paramref name="isTransient"/> accepts. EF Core wraps the database's error in a <c>DbUpdateException</c>, and its SQL
    /// Server provider that one again in an <see cref="InvalidOperationException"/>. A wrapped error that is not transient (a
    /// constraint violation) fails again on every retry. An answer that is already a protocol error stays what it is,
    /// whatever it wraps. A caller whose own token is cancelled must not ask: its cancellation is no outage.
    /// </summary>
    public static bool IsTransient(Exception error, Func<DbException, bool> isTransient)
    {
        for (var current = error; current is not (null or RegexMatchTimeoutException or BsyncTransportException); current = current.InnerException)
        {
            if (current is TimeoutException or OperationCanceledException || (current is DbException database && isTransient(database)) || IsSqlClientPoolTimeout(current))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the database refused what a write handler wrote because of the data: an integrity constraint (SQLSTATE class
    /// 23). It is refused again on every retry, so it rejects the operation although it is a database error. Providers that
    /// give no SQLSTATE have their own codes (<see cref="IsSqlServerConstraintError"/>).
    /// </summary>
    public static bool IsConstraintViolation(Exception error) => error is DbException { SqlState: { } state } && state.StartsWith("23", StringComparison.Ordinal);

    /// <summary>Whether a SQL Server error is a violated constraint: a missing value, a CHECK or foreign key, or a duplicate key.</summary>
    public static bool IsSqlServerConstraintError(int number) => number is 515 or 547 or 2601 or 2627;

    /// <summary>
    /// The least severity (<c>SqlError.Class</c>) of an error. An exception also lists the messages of its batch below it,
    /// such as the output of <c>PRINT</c>, whose number is 0.
    /// </summary>
    public const int MinSqlServerErrorClass = 11;

    /// <summary>
    /// Whether a SQL Server error is transient: a deadlock victim, a lock or command timeout, a command cancelled or cut off
    /// (0), a lost connection, a database changing state, a snapshot or memory-optimized conflict, a server short of locks,
    /// memory or threads, and Azure SQL throttling or failover. SqlClient never sets <see cref="DbException.IsTransient"/>.
    /// </summary>
    public static bool IsTransientSqlServerError(int number) => number is 1205 or 1222 or -2 or 0 or 53 or 64 or 233 or 10053 or 10054 or 10060
        or 952 or 1204 or 3960 or 8645 or 8651 or 41301 or 41302 or 41305 or 41325 or 41839
        or 4060 or 40143 or 40197 or 40501 or 40613 or 49918 or 49919 or 49920 or 10928 or 10929 or 10936;

    // SqlClient reports a connection pool that ran out as a plain InvalidOperationException, as it does misuse of a
    // connection. Only the message tells them apart, and it is localized: it is compared with SqlClient's own resource, in
    // the cultures the message may have been written in (a pool's background thread has the process's).
    private static bool IsSqlClientPoolTimeout(Exception error)
    {
        if (error is not InvalidOperationException { InnerException: null }
            || AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(static a => a.GetName().Name == "Microsoft.Data.SqlClient") is not { } client)
        {
            return false;
        }

        try
        {
            var messages = new ResourceManager("Microsoft.Data.SqlClient.Resources.Strings", client);
            return new[] { CultureInfo.CurrentUICulture, CultureInfo.DefaultThreadCurrentUICulture, CultureInfo.InstalledUICulture, CultureInfo.InvariantCulture }
                .Any(culture => culture is not null && messages.GetString("ADP_PooledOpenTimeout", culture) == error.Message);
        }
        catch (MissingManifestResourceException)
        {
            return false;
        }
    }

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
    /// <see cref="BsyncPushErrorCodes.InvalidDocument"/>). The message never carries the exception's text, which may describe
    /// server internals. <see cref="Report"/> counts it, once the push is decided for good.
    /// </summary>
    public static BsyncPushOutcome<TDocument> Reject<TDocument>(string operationId, string code, Exception error)
        where TDocument : class, IBsyncEntity =>
        BsyncPushOutcome<TDocument>.Rejected(
            operationId,
            code,
            code == BsyncPushErrorCodes.InvalidDocument ? "The server cannot read the stored document." : "The server could not apply this change.") with
        {
            Failure = error,
        };

    /// <summary>
    /// Counts the operations of a decided push that <see cref="Reject"/> rejected, and records their exceptions on the
    /// current activity. Not done by <see cref="Reject"/> itself: an authority may decide a push several times (a retried
    /// transaction) before it answers.
    /// </summary>
    public static void Report<TDocument>(IEnumerable<BsyncPushOutcome<TDocument>?> outcomes)
        where TDocument : class, IBsyncEntity
    {
        foreach (var outcome in outcomes)
        {
            if (outcome is { Failure: { } failure, IsDuplicate: false })
            {
                Failures.Add(1, new KeyValuePair<string, object?>("error.type", outcome.ErrorCode));
                Activity.Current?.AddException(failure);
            }
        }
    }

    /// <summary>
    /// Runs <paramref name="push"/>, and runs it again when a write handler's failure ended the transaction, now with that
    /// operation decided (SQL Server ends the whole transaction when a trigger fails, so nothing is left to roll back to). In
    /// a caller's own transaction (<paramref name="callerOwned"/>) nothing can run again: the handler's failure is thrown.
    /// </summary>
    public static async Task<T> PushAsync<TDocument, T>(bool callerOwned, Func<IReadOnlyDictionary<string, BsyncTransactionEndedException<TDocument>>, Task<T>> push)
        where TDocument : class, IBsyncEntity
    {
        var ended = new Dictionary<string, BsyncTransactionEndedException<TDocument>>(StringComparer.Ordinal);
        while (true)
        {
            try
            {
                return await push(ended).ConfigureAwait(false);
            }
            catch (BsyncTransactionEndedException<TDocument> error)
            {
                // A handler is not called again for an operation it ended a transaction for, so this ends.
                if (callerOwned || !ended.TryAdd(error.OperationId, error))
                {
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error.Failure);
                }
            }
        }
    }
}
