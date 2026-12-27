using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>D9 on PostgreSQL: EF Core entity sets as sync collections.</summary>
[TestClass]
public sealed class PostgreSqlEntityFrameworkTests : EntityFrameworkConformance
{
    private PostgresDatabase _database = null!;

    protected override async Task CreateDatabaseAsync() => _database = await PostgresDatabase.CreateAsync();

    protected override async Task DropDatabaseAsync() => await _database.DisposeAsync();

    protected override async Task<IBsyncAuthority<Note>> AuthorityAsync(IBsyncWriteHandler<Note>? handler) =>
        await _database.AuthorityAsync(configure: o => new()
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            WriteHandler = handler,
        });

    protected override DbContextOptions<NoteDb> Options(DbConnection? connection = null) =>
        connection is null
            ? new DbContextOptionsBuilder<NoteDb>().UseNpgsql(_database.ConnectionString).Options
            : new DbContextOptionsBuilder<NoteDb>().UseNpgsql(connection).Options;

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

    private Task<BsyncPostgreSqlSyncAuthority<Note>> HookedAsync(FailingHooks hooks) =>
        _database.AuthorityAsync(configure: o => new()
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            CanWrite = hooks.CanWrite,
            Validator = hooks.Validate,
            Readers = hooks.Readers,
            PrincipalKey = hooks.PrincipalKey,
            CanChangeReaders = hooks.CanChangeReaders,
            Rules = hooks.Rules,
        });

    [TestMethod(DisplayName = "I08: a pull whose connection the server closed is answered unavailable, as a push is, and the next one works")]
    public async Task PullOnAClosedConnectionIsUnavailable()
    {
        var authority = await AuthorityAsync(handler: null);
        await using var _ = (IAsyncDisposable)authority;
        await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10));
        await using (var admin = new Npgsql.NpgsqlConnection(PostgresDatabase.AdminConnectionString))
        {
            await admin.OpenAsync();
            await using var terminate = new Npgsql.NpgsqlCommand($"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{_database.Name}' AND pid <> pg_backend_pid()", admin);
            await terminate.ExecuteNonQueryAsync();
        }

        // Every pooled connection was closed; each failed pull drops one from the pool.
        BsyncTransportException? unavailable = null;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10));
                break;
            }
            catch (BsyncTransportException error)
            {
                unavailable = error;
            }
        }

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (unavailable?.ErrorCode, unavailable?.IsTransient));
        Assert.IsNotNull(unavailable!.InnerException);
        await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10));
    }
}
