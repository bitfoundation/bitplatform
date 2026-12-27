using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>A3: PostgreSQL errors in a write handler whose meaning Npgsql's <see cref="DbException.IsTransient"/> does not give. Shared by both authorities.</summary>
internal static class PostgreSqlHandlerErrors
{
    /// <summary>Runs a statement for the document titled "bad"; its error arrives as it is, or wrapped as EF Core wraps it.</summary>
    private sealed class Handler(string sql, bool wrapped) : IBsyncWriteHandler<Note>
    {
        public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            if (write.Submitted.Title == "bad")
            {
                await using var command = write.Connection!.CreateCommand();
                command.Transaction = write.Transaction;
                command.CommandText = sql;
                try
                {
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }
                catch (DbException error) when (wrapped)
                {
                    throw new InvalidOperationException("The save failed.", error);
                }
            }

            return BsyncWriteDecision<Note>.Accept(write.Submitted);
        }
    }

    private static BsyncPushRequest<Note> Push() => new([.. new[] { ("n1", "bad"), ("n2", "good") }.Select(n =>
        new BsyncPushOperation<Note>("op-" + n.Item1, n.Item1, null, new Note { Id = n.Item1, Title = n.Item2, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") }))]);

    /// <summary>A trigger or function that raises object_not_in_prerequisite_state (55000) refuses the row every time.</summary>
    public static async Task VerifyPrerequisiteStateAsync(bool wrapped, Func<IBsyncWriteHandler<Note>, Task<IBsyncAuthority<Note>>> createAuthority)
    {
        var authority = await createAuthority(new Handler("DO $$ BEGIN RAISE EXCEPTION 'closed period' USING ERRCODE = '55000'; END $$", wrapped));
        await using var _ = (IAsyncDisposable)authority;

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, Push())).Outcomes;

        Assert.AreSequenceEqual([BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.Accepted], outcomes.Select(o => o.Kind).ToList());
    }

    /// <summary>A statement the server cut off (57014) may well finish the next time.</summary>
    public static async Task VerifyStatementTimeoutAsync(bool wrapped, Func<IBsyncWriteHandler<Note>, Task<IBsyncAuthority<Note>>> createAuthority)
    {
        var authority = await createAuthority(new Handler("SET LOCAL statement_timeout = 50; SELECT pg_sleep(5)", wrapped));
        await using var _ = (IAsyncDisposable)authority;

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(BsyncCallContext.Anonymous, Push()));

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
        Assert.AreEqual("57014", (error.InnerException!.GetBaseException() as DbException)?.SqlState);
    }

    /// <summary>Loses the connection of the push's transaction, then fails as if the application had a bug.</summary>
    private sealed class ConnectionLosingHandler(Action lost) : IBsyncWriteHandler<Note>
    {
        public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            await using var command = write.Connection!.CreateCommand();
            command.Transaction = write.Transaction;
            command.CommandText = "SELECT pg_terminate_backend(pg_backend_pid())";
            await Assert.ThrowsAsync<DbException>(() => command.ExecuteNonQueryAsync(CancellationToken.None));
            lost();
            throw new InvalidOperationException("The handler's query failed.");
        }
    }

    /// <summary>The push is retryable, unless the caller cancelled it meanwhile (<paramref name="cancelled"/>): then it is cancelled.</summary>
    public static async Task VerifyLostConnectionAsync(bool cancelled, Func<IBsyncWriteHandler<Note>, Task<IBsyncAuthority<Note>>> createAuthority)
    {
        using var caller = new CancellationTokenSource();
        var authority = await createAuthority(new ConnectionLosingHandler(() => { if (cancelled) caller.Cancel(); }));
        await using var _ = (IAsyncDisposable)authority;

        if (cancelled)
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() => authority.PushAsync(BsyncCallContext.Anonymous, Push(), caller.Token));
        }
        else
        {
            var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(BsyncCallContext.Anonymous, Push(), caller.Token));
            Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
        }
    }
}
