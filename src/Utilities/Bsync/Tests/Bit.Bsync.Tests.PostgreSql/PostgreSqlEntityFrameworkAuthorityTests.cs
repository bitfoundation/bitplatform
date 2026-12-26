using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>D9 and O3 on the EF Core authority (O1) on PostgreSQL: its tables in one context's model, the notes in another.</summary>
[TestClass]
public sealed class PostgreSqlEntityFrameworkAuthorityTests : EntityFrameworkConformance
{
    private PostgresDatabase _database = null!;

    protected override async Task CreateDatabaseAsync()
    {
        _database = await PostgresDatabase.CreateAsync();
        await using var db = CreateTables();
        await db.Database.EnsureCreatedAsync();
    }

    protected override async Task DropDatabaseAsync() => await _database.DisposeAsync();

    protected override async Task<IBsyncAuthority<Note>> AuthorityAsync(IBsyncWriteHandler<Note>? handler) =>
        await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = CreateTables,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            WriteHandler = handler,
        });

    protected override DbContextOptions<NoteDb> Options(DbConnection? connection = null) =>
        connection is null
            ? new DbContextOptionsBuilder<NoteDb>().UseNpgsql(_database.ConnectionString).Options
            : new DbContextOptionsBuilder<NoteDb>().UseNpgsql(connection).Options;

    [TestMethod(DisplayName = "P4 P5: retention deletes in statements of at most 1,000 rows and still removes everything")]
    public Task RetentionDeletesInBatches() =>
        EntityFrameworkRetentionBatches.VerifyAsync(interceptors => new BsyncTablesDb(new DbContextOptionsBuilder<BsyncTablesDb>().UseNpgsql(_database.ConnectionString).AddInterceptors(interceptors).Options));

    [TestMethod(DisplayName = "O1: a caller's REPEATABLE READ or SERIALIZABLE transaction reads a snapshot, so it is refused before anything is written")]
    [DataRow(System.Data.IsolationLevel.RepeatableRead)]
    [DataRow(System.Data.IsolationLevel.Serializable)]
    public async Task SnapshotTransactionsAreRefused(System.Data.IsolationLevel level)
    {
        await using var authority = (BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>)await AuthorityAsync(null);
        await using var connection = new Npgsql.NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync(level);
        var push = new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => authority.PushAsync(BsyncCallContext.Anonymous, push, transaction));
        await transaction.CommitAsync();

        Assert.IsNull(await authority.GetAsync(BsyncCallContext.Anonymous, "n1"));
    }

    [TestMethod(DisplayName = "O1: with EnableRetryOnFailure on the authority's and the write handler's contexts pushes and publishes commit")]
    public async Task RetryingExecutionStrategy()
    {
        var tables = new DbContextOptionsBuilder<BsyncTablesDb>().UseNpgsql(_database.ConnectionString, o => o.EnableRetryOnFailure()).Options;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(tables),
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            WriteHandler = new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>().UseNpgsql(connection, o => o.EnableRetryOnFailure()).Options), Rows),
        });
        var push = new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]);

        var pushed = (await authority.PushAsync(BsyncCallContext.Anonymous, push)).Outcomes.Single();
        var published = await authority.UpsertAsync(BsyncCallContext.Anonymous.Scope, new Note { Id = "n2" });

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Kind);
        Assert.AreEqual(1, published.Written);
        Assert.IsNotNull(await authority.GetAsync(BsyncCallContext.Anonymous, "n1"));
        Assert.IsNotNull(await authority.GetAsync(BsyncCallContext.Anonymous, "n2"));
    }

    private BsyncTablesDb CreateTables() => new(new DbContextOptionsBuilder<BsyncTablesDb>().UseNpgsql(_database.ConnectionString).Options);
}
