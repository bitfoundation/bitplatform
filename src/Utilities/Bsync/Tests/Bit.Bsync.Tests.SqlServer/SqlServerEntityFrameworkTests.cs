using System.Data.Common;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>D9 on SQL Server: EF Core entity sets as sync collections.</summary>
[TestClass]
public sealed class SqlServerEntityFrameworkTests : EntityFrameworkConformance
{
    private SqlServerDatabase _database = null!;

    protected override async Task CreateDatabaseAsync() => _database = await SqlServerDatabase.CreateAsync();

    protected override async Task DropDatabaseAsync() => await _database.DisposeAsync();

    protected override async Task<IBsyncAuthority<Note>> AuthorityAsync(IBsyncWriteHandler<Note>? handler) =>
        await _database.AuthorityAsync(configure: o => new()
        {
            ConnectionString = o.ConnectionString,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            WriteHandler = handler,
        });

    protected override DbContextOptions<NoteDb> Options(DbConnection? connection = null) =>
        connection is null
            ? new DbContextOptionsBuilder<NoteDb>().UseSqlServer(_database.ConnectionString).Options
            : new DbContextOptionsBuilder<NoteDb>().UseSqlServer(connection).Options;

    [TestMethod(DisplayName = "D9: on the default collation, an id in another letter case neither changes nor removes the row of the document it resembles")]
    public async Task IdInAnotherLetterCaseIsNotTheRow()
    {
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(Options(connection)), Rows));
        await using var _ = (IAsyncDisposable)authority;
        async Task<BsyncPushOutcome<Note>> Push(string id, string title, bool deleted = false) =>
            (await authority.PushAsync(new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), "team"), new([new(Guid.NewGuid().ToString("N"), id, null,
                new Note { Id = id, Title = title, Deleted = deleted, UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") })]))).Outcomes.Single();

        var created = await Push("plan", "alice's");
        var overwritten = await Push("PLAN", "mallory's");
        var removed = await Push("Plan", "mallory's", deleted: true);

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, created.Kind);
        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.InvalidDocument), (overwritten.Kind, overwritten.ErrorCode));
        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.InvalidDocument), (removed.Kind, removed.ErrorCode));
        await using var db = new NoteDb(Options());
        Assert.AreEqual(("plan", "alice's"), ((await db.Notes.SingleAsync()).Id, (await db.Notes.SingleAsync()).Title));
    }

    [TestMethod(DisplayName = "D9 A3: a lock timeout while the write handler saves is transient")]
    public Task LockTimeoutWhileTheHandlerSavesIsRetryable() =>
        SqlServerLockTimeout.VerifyAsync(_database, Rows, connection => Options(connection), AuthorityAsync);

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
            ((BsyncSqlServerSyncAuthority<Note>)authority).PushAsync(BsyncCallContext.Anonymous, push, transaction));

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

    private Task<BsyncSqlServerSyncAuthority<Note>> HookedAsync(FailingHooks hooks, string collection) =>
        _database.AuthorityAsync(collection, configure: o => new()
        {
            ConnectionString = o.ConnectionString,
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
}
