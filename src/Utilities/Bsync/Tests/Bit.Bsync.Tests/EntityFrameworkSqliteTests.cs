using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// D9 and O3 on the EF Core authority (O1) on SQLite: the authority's tables are in one context's model and the
/// application's notes in another, on the same database file.
/// </summary>
[TestClass]
public sealed class EntityFrameworkSqliteTests : EntityFrameworkConformance
{
    private EntityFrameworkSqliteFile _file = null!;

    protected override async Task CreateDatabaseAsync()
    {
        _file = new EntityFrameworkSqliteFile();
        await _file.CreateTablesAsync();
    }

    protected override Task DropDatabaseAsync()
    {
        _file.Dispose();
        return Task.CompletedTask;
    }

    protected override async Task<IBsyncAuthority<Note>> AuthorityAsync(IBsyncWriteHandler<Note>? handler) =>
        await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = _file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            WriteHandler = handler,
        });

    protected override DbContextOptions<NoteDb> Options(DbConnection? connection = null) =>
        connection is null
            ? new DbContextOptionsBuilder<NoteDb>().UseSqlite(_file.ConnectionString).Options
            : new DbContextOptionsBuilder<NoteDb>().UseSqlite(connection).Options;

    [TestMethod(DisplayName = "D8 A3: when computing the readers of a handler's canonical document fails, the handler's own writes roll back with the rejected operation")]
    public async Task RejectedCanonicalDocumentRollsBackHandlerWrites()
    {
        await using var connection = new SqliteConnection(_file.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE marker (id TEXT)";
        await command.ExecuteNonQueryAsync();
        var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = _file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            WriteHandler = new MarkerHandler(),
            PrincipalKey = _ => "alice",
            Readers = n => n.Title == "canonical" ? throw new InvalidOperationException("Bad canonical projection") : ["alice"],
        });
        var document = new Note { Id = "d", Title = "input", UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") };

        var outcome = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op", "d", null, document)]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushOutcomeKind.Rejected, outcome.Kind);
        Assert.AreEqual(BsyncPushErrorCodes.ServerError, outcome.ErrorCode);
        Assert.IsEmpty(await authority.ListAsync(BsyncCallContext.Anonymous, 10));
        command.CommandText = "SELECT COUNT(*) FROM marker";
        Assert.AreEqual(0L, (long)(await command.ExecuteScalarAsync())!, "The handler's insert committed although the operation was rejected.");
    }

    [TestMethod(DisplayName = "D9 A3: SQLITE_BUSY and SQLITE_LOCKED while the write handler saves are transient, though the provider does not say so")]
    [DataRow(5)]
    [DataRow(6)]
    public async Task BusyDatabaseWhileTheHandlerSavesIsRetryable(int code)
    {
        var fault = new FailingInsert(new SqliteException("database is locked", code));
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>(Options(connection)).AddInterceptors(fault).Options), Rows));
        await using var _ = (IAsyncDisposable)authority;
        var document = new Note { Id = "d", UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") };

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op", "d", null, document)])));

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
    }

    /// <summary>Writes a marker row in the authority's transaction and accepts a canonical document with another title.</summary>
    private sealed class MarkerHandler : IBsyncWriteHandler<Note>
    {
        public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            await using var command = write.Connection!.CreateCommand();
            command.Transaction = write.Transaction;
            command.CommandText = "INSERT INTO marker VALUES ('d')";
            await command.ExecuteNonQueryAsync(cancellationToken);
            write.Submitted.Title = "canonical";
            return BsyncWriteDecision<Note>.Accept(write.Submitted);
        }
    }
}
