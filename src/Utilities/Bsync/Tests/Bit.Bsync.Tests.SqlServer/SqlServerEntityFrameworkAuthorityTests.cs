using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>D9 and O3 on the EF Core authority (O1) on SQL Server: its tables in one context's model, the notes in another.</summary>
[TestClass]
public sealed class SqlServerEntityFrameworkAuthorityTests : EntityFrameworkConformance
{
    private SqlServerDatabase _database = null!;

    protected override async Task CreateDatabaseAsync()
    {
        _database = await SqlServerDatabase.CreateAsync();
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
            ? new DbContextOptionsBuilder<NoteDb>().UseSqlServer(_database.ConnectionString).Options
            : new DbContextOptionsBuilder<NoteDb>().UseSqlServer(connection).Options;

    [TestMethod(DisplayName = "P4 P5: retention deletes in statements of at most 1,000 rows, so a large purge never escalates to a table lock, and still removes everything")]
    public Task RetentionDeletesInBatches() =>
        EntityFrameworkRetentionBatches.VerifyAsync(interceptors => new BsyncTablesDb(new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlServer(_database.ConnectionString).AddInterceptors(interceptors).Options));

    [TestMethod(DisplayName = "O1: a caller's SNAPSHOT transaction reads a snapshot, so it is refused before anything is written")]
    public async Task SnapshotTransactionsAreRefused()
    {
        await _database.ExecuteAsync($"ALTER DATABASE [{_database.Name}] SET ALLOW_SNAPSHOT_ISOLATION ON");
        await using var authority = (BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>)await AuthorityAsync(null);
        await using var connection = await _database.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot);
        var push = new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => authority.PushAsync(BsyncCallContext.Anonymous, push, transaction));
        await transaction.CommitAsync();

        Assert.IsNull(await authority.GetAsync(BsyncCallContext.Anonymous, "n1"));
    }

    private BsyncTablesDb CreateTables() => new(new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlServer(_database.ConnectionString).Options);
}
