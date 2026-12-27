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

    [TestMethod(DisplayName = "D9: a row the application changed or deleted while a write was applied makes that write retry later, not a rejection")]
    [DataRow(true)]
    [DataRow(false)]
    public Task RowChangedMeanwhileIsRetried(bool deleted) => VerifyRowChangedMeanwhileAsync(deleted);

    [TestMethod(DisplayName = "A3: a handler's statement that PostgreSQL refuses with 55000 rejects only that operation")]
    [DataRow(true)]
    [DataRow(false)]
    public Task PrerequisiteStateRejectsTheOperation(bool wrapped) => PostgreSqlHandlerErrors.VerifyPrerequisiteStateAsync(wrapped, AuthorityAsync);

    [TestMethod(DisplayName = "A3: a handler's statement cut off by statement_timeout fails the push as retryable")]
    [DataRow(true)]
    [DataRow(false)]
    public Task StatementTimeoutIsRetryable(bool wrapped) => PostgreSqlHandlerErrors.VerifyStatementTimeoutAsync(wrapped, AuthorityAsync);

    [TestMethod(DisplayName = "A3: when the handler's connection was lost, the push is retryable, or cancelled if the caller cancelled, whatever the handler threw")]
    [DataRow(false)]
    [DataRow(true)]
    public Task LostConnectionIsRetryable(bool cancelled) => PostgreSqlHandlerErrors.VerifyLostConnectionAsync(cancelled, AuthorityAsync);

    [TestMethod(DisplayName = "A3: a transient database error in any application hook fails the push as retryable, a lasting one rejects the operation")]
    [DynamicData(nameof(FailingHooks.All), typeof(FailingHooks))]
    public async Task FailingHook(string hook)
    {
        var hooks = new FailingHooks(hook);
        await using var authority = await HookedAsync(hooks);
        await hooks.VerifyAsync(authority, () => new Npgsql.PostgresException("canceling statement due to statement timeout", "ERROR", "ERROR", "57014"));
    }

    private Task<BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>> HookedAsync(FailingHooks hooks) =>
        BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = CreateTables,
            DocumentType = NoteJsonContext.Default.Note,
            CanWrite = hooks.CanWrite,
            Validator = hooks.Validate,
            Readers = hooks.Readers,
            PrincipalKey = hooks.PrincipalKey,
            CanChangeReaders = hooks.CanChangeReaders,
            Rules = hooks.Rules,
        });

    [TestMethod(DisplayName = "O1: concurrent writes need one connection each, also when the factory opens it, so a small pool serves them all")]
    public async Task OpenedContextsShareASmallPool()
    {
        var pool = new Npgsql.NpgsqlConnectionStringBuilder(_database.ConnectionString) { MaxPoolSize = 4, Timeout = 5, ApplicationName = "small" }.ConnectionString;
        var options = new DbContextOptionsBuilder<BsyncTablesDb>().UseNpgsql(pool).Options;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () =>
            {
                var db = new BsyncTablesDb(options);
                db.Database.OpenConnection(); // as one that sets a tenant for row-level security does
                return db;
            },
            DocumentType = NoteJsonContext.Default.Note,
        });

        var results = await Task.WhenAll(Enumerable.Range(0, 24).Select(i => Task.Run(() => authority.PushAsync(
            new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), "scope-" + i),
            new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o" + i, "n1", null, new Note { Id = "n1", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })])))));

        Assert.IsTrue(results.All(r => r.Outcomes.Single().Kind == BsyncPushOutcomeKind.Accepted));
    }

    [TestMethod(DisplayName = "O2: a server that cannot be reached fails the authority's start as itself, not as a database without the Bsync tables")]
    public async Task UnreachableServerAtStart()
    {
        var options = new DbContextOptionsBuilder<BsyncTablesDb>().UseNpgsql("Host=127.0.0.1;Port=1;Username=none;Timeout=2").Options;

        var error = await Assert.ThrowsAsync<Exception>(() => BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
        }));

        Assert.IsNotInstanceOfType<BsyncEntityFrameworkSchemaException>(error);
    }

    [TestMethod(DisplayName = "O1: a deadlock while a scope's feed is created is a retryable outage, not a feed that could not be created")]
    public async Task DeadlockWhileCreatingAFeed()
    {
        var fault = new FailingInsert(new Npgsql.PostgresException("deadlock detected", "ERROR", "ERROR", "40P01"));
        var options = new DbContextOptionsBuilder<BsyncTablesDb>().UseNpgsql(_database.ConnectionString).AddInterceptors(fault).Options;
        await using (await AuthorityAsync(null) as IAsyncDisposable)
        {
            // Starts once without the fault, so the epoch exists.
        }

        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
        });

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.UpsertAsync("team", new Note { Id = "n1" }));

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
    }

    private BsyncTablesDb CreateTables() => new(new DbContextOptionsBuilder<BsyncTablesDb>().UseNpgsql(_database.ConnectionString).Options);
}
