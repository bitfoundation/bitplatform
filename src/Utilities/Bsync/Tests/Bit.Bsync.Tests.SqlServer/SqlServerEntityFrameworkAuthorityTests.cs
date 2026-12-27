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

    [TestMethod(DisplayName = "O1: with EnableRetryOnFailure on the authority's and the write handler's contexts pushes and publishes commit")]
    public async Task RetryingExecutionStrategy()
    {
        var tables = new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlServer(_database.ConnectionString, o => o.EnableRetryOnFailure()).Options;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(tables),
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            WriteHandler = new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>().UseSqlServer(connection, o => o.EnableRetryOnFailure()).Options), Rows),
        });
        var push = new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]);

        var pushed = (await authority.PushAsync(BsyncCallContext.Anonymous, push)).Outcomes.Single();
        var published = await authority.UpsertAsync(BsyncCallContext.Anonymous.Scope, new Note { Id = "n2" });

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Kind);
        Assert.AreEqual(1, published.Written);
        Assert.IsNotNull(await authority.GetAsync(BsyncCallContext.Anonymous, "n1"));
        Assert.IsNotNull(await authority.GetAsync(BsyncCallContext.Anonymous, "n2"));
    }

    [TestMethod(DisplayName = "D9 A3: a lock timeout while the write handler saves is transient, whether or not the contexts have a retrying strategy")]
    [DataRow(false)]
    [DataRow(true)]
    public Task LockTimeoutWhileTheHandlerSavesIsRetryable(bool retrying) =>
        SqlServerLockTimeout.VerifyAsync(
            _database,
            Rows,
            connection => retrying ? new DbContextOptionsBuilder<NoteDb>().UseSqlServer(connection, o => o.EnableRetryOnFailure(1)).Options : Options(connection),
            async handler => await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
            {
                CreateContext = () => new BsyncTablesDb(new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlServer(_database.ConnectionString, o =>
                {
                    if (retrying)
                    {
                        o.EnableRetryOnFailure(1);
                    }
                }).Options),
                DocumentType = NoteJsonContext.Default.Note,
                Collection = "notes",
                WriteHandler = handler,
            }));

    [TestMethod(DisplayName = "D9: a row the application changed or deleted while a write was applied makes that write retry later, not a rejection")]
    [DataRow(true)]
    [DataRow(false)]
    public Task RowChangedMeanwhileIsRetried(bool deleted) => VerifyRowChangedMeanwhileAsync(deleted);

    [TestMethod(DisplayName = "A3: a handler that ends the transaction (a failing trigger) rejects only its operation; the rest of the push commits")]
    [DataRow(SqlServerEndedTransaction.Failure.Throws, false)]
    [DataRow(SqlServerEndedTransaction.Failure.Throws, true)]
    [DataRow(SqlServerEndedTransaction.Failure.ThrowsWrapped, false)]
    [DataRow(SqlServerEndedTransaction.Failure.Rejects, false)]
    [DataRow(SqlServerEndedTransaction.Failure.Rejects, true)]
    [DataRow(SqlServerEndedTransaction.Failure.Accepts, false)]
    public Task HandlerThatEndsTheTransaction(object failure, bool grouped) =>
        SqlServerEndedTransaction.VerifyAsync(_database, (SqlServerEndedTransaction.Failure)failure, grouped, AuthorityAsync);

    [TestMethod(DisplayName = "A3: in a caller's transaction, a handler that ends it fails the push with the handler's own error")]
    public Task HandlerThatEndsTheCallersTransaction() =>
        SqlServerEndedTransaction.VerifyCallerOwnedAsync(_database, AuthorityAsync, (authority, push, transaction) =>
            ((BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>)authority).PushAsync(BsyncCallContext.Anonymous, push, transaction));

    [TestMethod(DisplayName = "A3: when the handler's session was killed, the push is retryable, or cancelled if the caller cancelled, whatever the handler threw")]
    [DataRow(false)]
    [DataRow(true)]
    public Task KilledSessionIsRetryable(bool cancelled) => SqlServerEndedTransaction.VerifyKilledSessionAsync(_database, cancelled, AuthorityAsync);

    [TestMethod(DisplayName = "A3: a missing database or an exhausted pool in any application hook fails the push as retryable, a lasting error rejects the operation")]
    [DynamicData(nameof(FailingHooks.All), typeof(FailingHooks))]
    public async Task FailingHook(string hook)
    {
        var (missing, pool) = (SqlServerEndedTransaction.MissingDatabase(_database), SqlServerEndedTransaction.PoolTimeout(_database));
        var first = true;
        foreach (var transient in new[] { missing, pool })
        {
            var hooks = new FailingHooks(hook);
            await using var authority = await HookedAsync(hooks, first ? "first" : "second");
            await hooks.VerifyAsync(authority, () => transient);
            first = false;
        }
    }

    private Task<BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>> HookedAsync(FailingHooks hooks, string collection) =>
        BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = CreateTables,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = collection,
            CanWrite = hooks.CanWrite,
            Validator = hooks.Validate,
            Readers = hooks.Readers,
            PrincipalKey = hooks.PrincipalKey,
            CanChangeReaders = hooks.CanChangeReaders,
            Rules = hooks.Rules,
        });

    [TestMethod(DisplayName = "O2: a missing database fails the authority's start as itself, not as one without the Bsync tables")]
    public async Task MissingDatabaseAtStart()
    {
        var elsewhere = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_database.ConnectionString) { InitialCatalog = "bs_missing" }.ConnectionString;
        var options = new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlServer(elsewhere).Options;

        var error = await Assert.ThrowsAsync<Exception>(() => BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
        }));

        Assert.IsNotInstanceOfType<BsyncEntityFrameworkSchemaException>(error);
        Assert.IsInstanceOfType<Microsoft.Data.SqlClient.SqlException>(error.GetBaseException());
    }

    [TestMethod(DisplayName = "O1: with a retrying strategy on the authority's contexts only, a transient error of the handler's own context is retried in the authority")]
    public async Task HandlerWithoutRetriesIsRetriedByTheAuthority()
    {
        var tables = new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlServer(_database.ConnectionString, o => o.EnableRetryOnFailure(2, TimeSpan.FromMilliseconds(10), null)).Options;
        var fault = new FailingInsert(SqlServerEndedTransaction.MissingDatabase(_database).InnerException) { Remaining = 1 };
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(tables),
            DocumentType = NoteJsonContext.Default.Note,
            WriteHandler = new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(
                connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>(Options(connection)).AddInterceptors(fault).Options), Rows),
        });

        var outcome = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
            [new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, 0), (outcome.Kind, fault.Remaining));
    }

    private BsyncTablesDb CreateTables() => new(new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlServer(_database.ConnectionString).Options);
}
