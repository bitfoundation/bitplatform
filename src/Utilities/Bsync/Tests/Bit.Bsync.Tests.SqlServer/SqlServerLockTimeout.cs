using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>
/// D9 A3: a real SQL Server error that is transient (1222, a lock timeout) while an EF Core write handler saves. SqlClient
/// never sets <see cref="DbException.IsTransient"/>, and EF Core wraps the error once or twice.
/// </summary>
internal static class SqlServerLockTimeout
{
    /// <summary>Pushes while another transaction holds a row the handler's save needs, and again once it is released.</summary>
    public static async Task VerifyAsync(
        SqlServerDatabase database,
        BsyncEntitySet<Note, NoteRow> rows,
        Func<DbConnection, DbContextOptions<NoteDb>> options,
        Func<IBsyncWriteHandler<Note>, Task<IBsyncAuthority<Note>>> createAuthority)
    {
        await database.ExecuteAsync("INSERT INTO note_rows (Id, Tenant, Title, Body) VALUES ('held', 'other', '', '')");
        var authority = await createAuthority(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(
            connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>(options(connection)).AddInterceptors(new HeldRowInsert()).Options), rows));
        await using var _ = (IAsyncDisposable)authority;
        var push = new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]);

        BsyncTransportException error;
        await using (var connection = await database.OpenAsync())
        await using (var transaction = connection.BeginTransaction())
        {
            await using (var hold = new Microsoft.Data.SqlClient.SqlCommand("UPDATE note_rows SET Title = 'held' WHERE Id = 'held'", connection, transaction))
            {
                await hold.ExecuteNonQueryAsync();
            }

            error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(BsyncCallContext.Anonymous, push));
        }

        var resent = (await authority.PushAsync(BsyncCallContext.Anonymous, push)).Outcomes.Single();

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, false), (resent.Kind, resent.IsDuplicate));
    }

    /// <summary>Makes the handler's insert also update the held row, without waiting for its lock.</summary>
    private sealed class HeldRowInsert : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Touch(command);
            return new(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Touch(command);
            return new(result);
        }

        private static void Touch(DbCommand command)
        {
            if (command.CommandText.Contains("INSERT INTO", StringComparison.Ordinal))
            {
                command.CommandText = "SET LOCK_TIMEOUT 0; UPDATE note_rows SET Title = 'touched' WHERE Id = 'held'; SET LOCK_TIMEOUT -1;\n" + command.CommandText;
            }
        }
    }
}
