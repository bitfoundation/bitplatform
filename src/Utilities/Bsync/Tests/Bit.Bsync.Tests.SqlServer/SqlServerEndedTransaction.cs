using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>
/// A3: SQL Server ends the whole transaction when a trigger fails, savepoints included, so the operation whose handler ran
/// into it cannot be undone alone. Shared by the SQL Server and the EF Core authority.
/// </summary>
internal static class SqlServerEndedTransaction
{
    /// <summary>What the handler does about a document titled "bad"; every other one it inserts.</summary>
    public enum Failure
    {
        /// <summary>A trigger refuses the row, and the error reaches the authority.</summary>
        Throws,

        /// <summary>The same, wrapped as EF Core wraps it.</summary>
        ThrowsWrapped,

        /// <summary>The handler catches the error and rejects the operation with a code of its own.</summary>
        Rejects,

        /// <summary>The handler catches the error and accepts the operation, whose transaction is gone.</summary>
        Accepts,
    }

    private sealed class Handler(Failure failure) : IBsyncWriteHandler<Note>
    {
        public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            try
            {
                await using var command = write.Connection!.CreateCommand();
                command.Transaction = write.Transaction;
                command.CommandText = $"INSERT INTO guarded (id, amount) VALUES ('{write.Submitted.Id}', {(write.Submitted.Title == "bad" ? -1 : 1)})";
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            catch (DbException error) when (failure != Failure.Throws)
            {
                return failure switch
                {
                    Failure.Rejects => BsyncWriteDecision<Note>.Reject("amount-negative", "The amount is negative."),
                    Failure.Accepts => BsyncWriteDecision<Note>.Accept(write.Submitted),
                    _ => throw new InvalidOperationException("The save failed.", error),
                };
            }

            return BsyncWriteDecision<Note>.Accept(write.Submitted);
        }
    }

    // PRINT adds a message numbered 0 to the exception, which must not make it look like a cancelled command.
    private static async Task CreateGuardedTableAsync(SqlServerDatabase database)
    {
        await database.ExecuteAsync("CREATE TABLE guarded (id nvarchar(64) PRIMARY KEY, amount int NOT NULL); CREATE TABLE guarded_audit (amount int CHECK (amount >= 0));");
        await database.ExecuteAsync("CREATE TRIGGER guarded_insert ON guarded AFTER INSERT AS BEGIN PRINT 'checking'; INSERT INTO guarded_audit SELECT amount FROM inserted; END");
    }

    private static BsyncPushOperation<Note> Operation(string id, string title, string? group = null) =>
        new("op-" + id, id, null, new Note { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") }) { Group = group, GroupSize = group is null ? 0 : 2 };

    public static async Task VerifyAsync(SqlServerDatabase database, Failure failure, bool grouped, Func<IBsyncWriteHandler<Note>, Task<IBsyncAuthority<Note>>> createAuthority)
    {
        await CreateGuardedTableAsync(database);
        var authority = await createAuthority(new Handler(failure));
        await using var _ = (IAsyncDisposable)authority;
        var push = new BsyncPushRequest<Note>([Operation("n1", "good"), Operation("n2", "bad", grouped ? "g" : null), Operation("n3", "good", grouped ? "g" : null), Operation("n4", "bad"), Operation("n5", "good")]);

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, push)).Outcomes;
        var resent = (await authority.PushAsync(BsyncCallContext.Anonymous, push)).Outcomes;

        var code = failure == Failure.Rejects ? "amount-negative" : BsyncPushErrorCodes.ServerError;
        Assert.AreSequenceEqual(
            [(BsyncPushOutcomeKind.Accepted, null), (BsyncPushOutcomeKind.Rejected, code), grouped ? (BsyncPushOutcomeKind.RetryLater, BsyncPushErrorCodes.GroupAborted) : (BsyncPushOutcomeKind.Accepted, null), (BsyncPushOutcomeKind.Rejected, code), (BsyncPushOutcomeKind.Accepted, (string?)null)],
            outcomes.Select(o => (o.Kind, o.ErrorCode)).ToList());
        Assert.AreSequenceEqual([true, true, !grouped, true, true], resent.Select(o => o.IsDuplicate).ToList());
        Assert.AreEqual(grouped ? 2 : 3, await database.ScalarAsync("SELECT count(*) FROM guarded"));
        Assert.AreEqual(0, await database.ScalarAsync("SELECT count(*) FROM guarded WHERE amount < 0"));
    }

    /// <summary>In a caller's transaction nothing can run again: the caller learns what ended it.</summary>
    public static async Task VerifyCallerOwnedAsync(SqlServerDatabase database, Func<IBsyncWriteHandler<Note>, Task<IBsyncAuthority<Note>>> createAuthority, Func<IBsyncAuthority<Note>, BsyncPushRequest<Note>, DbTransaction, Task> push)
    {
        await CreateGuardedTableAsync(database);
        var authority = await createAuthority(new Handler(Failure.Throws));
        await using var _ = (IAsyncDisposable)authority;
        await using var connection = await database.OpenAsync();
        await using var transaction = connection.BeginTransaction();

        var error = await Assert.ThrowsExactlyAsync<SqlException>(() => push(authority, new BsyncPushRequest<Note>([Operation("n1", "bad")]), transaction));

        Assert.AreEqual(547, error.Number);
    }

    /// <summary>Kills its own session from another connection, then fails as if the application had a bug.</summary>
    private sealed class KilledHandler(SqlServerDatabase database, Action killed) : IBsyncWriteHandler<Note>
    {
        public bool Kill { get; set; } = true;

        public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            if (Kill)
            {
                await using var command = write.Connection!.CreateCommand();
                command.Transaction = write.Transaction;
                command.CommandText = "SELECT @@SPID";
                await database.ExecuteAsync($"KILL {await command.ExecuteScalarAsync(cancellationToken)}");
                killed();
                throw new InvalidOperationException("The handler's query failed.");
            }

            return BsyncWriteDecision<Note>.Accept(write.Submitted);
        }
    }

    /// <summary>The push is retryable, unless the caller cancelled it meanwhile (<paramref name="cancelled"/>): then it is cancelled.</summary>
    public static async Task VerifyKilledSessionAsync(SqlServerDatabase database, bool cancelled, Func<IBsyncWriteHandler<Note>, Task<IBsyncAuthority<Note>>> createAuthority)
    {
        using var caller = new CancellationTokenSource();
        var handler = new KilledHandler(database, () => { if (cancelled) caller.Cancel(); });
        var authority = await createAuthority(handler);
        await using var _ = (IAsyncDisposable)authority;
        var push = new BsyncPushRequest<Note>([Operation("n1", "good")]);

        if (cancelled)
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() => authority.PushAsync(BsyncCallContext.Anonymous, push, caller.Token));
        }
        else
        {
            var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(BsyncCallContext.Anonymous, push, caller.Token));
            Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
        }

        handler.Kill = false;
        var resent = (await authority.PushAsync(BsyncCallContext.Anonymous, push)).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, false), (resent.Kind, resent.IsDuplicate));
    }

    /// <summary>The error SqlClient throws when a pool has no connection to give, which only its text identifies.</summary>
    public static Exception PoolTimeout(SqlServerDatabase database)
    {
        var pool = new SqlConnectionStringBuilder(database.ConnectionString) { ApplicationName = "bsync-small-pool", MaxPoolSize = 1, ConnectTimeout = 1 }.ConnectionString;
        using var first = new SqlConnection(pool);
        first.Open();
        using var second = new SqlConnection(pool);
        return Assert.ThrowsExactly<InvalidOperationException>(second.Open);
    }

    /// <summary>The error of a database that is not there (4060), wrapped as EF Core wraps it.</summary>
    public static Exception MissingDatabase(SqlServerDatabase database)
    {
        using var connection = new SqlConnection(new SqlConnectionStringBuilder(database.ConnectionString) { InitialCatalog = "bs_missing", Pooling = false }.ConnectionString);
        var error = Assert.ThrowsExactly<SqlException>(connection.Open);
        Assert.AreEqual(4060, error.Number);
        return new InvalidOperationException("likely due to a transient failure", error);
    }
}
