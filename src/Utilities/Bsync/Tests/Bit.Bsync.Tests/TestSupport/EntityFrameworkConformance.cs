using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>The application's own table of notes, with a tenant column (D9).</summary>
public sealed class NoteRow
{
    public string Id { get; set; } = string.Empty;

    public string Tenant { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;
}

/// <summary>The application's DbContext (D9).</summary>
public class NoteDb(DbContextOptions<NoteDb> options) : DbContext(options)
{
    public DbSet<NoteRow> Notes => Set<NoteRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<NoteRow>(row =>
        {
            row.ToTable("note_rows");
            row.HasKey(r => r.Id);
            row.Property(r => r.Id).HasMaxLength(64);
            row.Property(r => r.Tenant).HasMaxLength(64);
        });
}

/// <summary><see cref="NoteDb"/> with the body as a concurrency token.</summary>
public sealed class TokenNoteDb(DbContextOptions<NoteDb> options) : NoteDb(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<NoteRow>().Property(r => r.Body).IsConcurrencyToken();
    }
}

/// <summary>Gives a context of any provider a retrying strategy, as <c>EnableRetryOnFailure</c> does.</summary>
public sealed class RetryingStrategyFactory(ExecutionStrategyDependencies dependencies) : IExecutionStrategyFactory
{
    public IExecutionStrategy Create() => new Strategy(dependencies);

    private sealed class Strategy(ExecutionStrategyDependencies dependencies) : ExecutionStrategy(dependencies, maxRetryCount: 2, maxRetryDelay: TimeSpan.FromMilliseconds(1))
    {
        protected override bool ShouldRetryOn(Exception exception) => exception is DbException { IsTransient: true };
    }
}

/// <summary>
/// D9 on a database authority: replicated writes reach the application's EF entity set in the sync transaction, and the
/// application's own EF changes reach the feed in theirs. Each provider supplies its authority and EF provider.
/// </summary>
public abstract class EntityFrameworkConformance
{
    protected static readonly BsyncEntitySet<Note, NoteRow> Rows = new()
    {
        ScopeOf = row => row.Tenant,
        AssignScope = (row, scope) => row.Tenant = scope,
    };

    private static readonly BsyncCallContext Team = new(new System.Security.Claims.ClaimsPrincipal(), "team");

    /// <summary>Creates the provider's database.</summary>
    protected abstract Task CreateDatabaseAsync();

    /// <summary>Drops it.</summary>
    protected abstract Task DropDatabaseAsync();

    /// <summary>An authority on the database with <paramref name="handler"/>.</summary>
    protected abstract Task<IBsyncAuthority<Note>> AuthorityAsync(IBsyncWriteHandler<Note>? handler);

    /// <summary>EF options on <paramref name="connection"/>, or on a new connection of the database.</summary>
    protected abstract DbContextOptions<NoteDb> Options(DbConnection? connection = null);

    [TestInitialize]

    public async Task InitializeAsync()
    {
        await CreateDatabaseAsync();
        await using var db = new NoteDb(Options());
        var script = string.Join('\n', db.Database.GenerateCreateScript().Split('\n').Where(line => line.Trim() != "GO"));
        await db.Database.ExecuteSqlRawAsync(script);
    }

    [TestCleanup]

    public Task DisposeAsync() => DropDatabaseAsync();

    private Task<IBsyncAuthority<Note>> WithHandlerAsync() =>
        AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(Options(connection)), Rows));

    private static BsyncPushRequest<Note> Write(string operation, string id, long? baseVersion, string title, bool deleted = false) =>
        new([new BsyncPushOperation<Note>(operation, id, baseVersion, new Note { Id = id, Title = title, Deleted = deleted, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]);

    private async Task<NoteRow?> RowAsync(string id)
    {
        await using var db = new NoteDb(Options());
        return await db.Notes.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id);
    }

    private static async Task<Dictionary<string, Note>> FeedAsync(IBsyncAuthority<Note> authority, string scope = "team")
    {
        var result = await authority.PullAsync(new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), scope), new BsyncPullRequest(BsyncCheckpoint.Start, 100));
        return result.Changes.ToDictionary(c => c.Document.Id, c => c.Document);
    }

    [TestMethod(DisplayName = "D9: replicated writes add, change and remove the application's EF rows in the caller's scope")]
    public async Task ReplicatedWritesReachTheEntitySet()
    {
        var authority = await WithHandlerAsync();
        await using var _ = (IAsyncDisposable)authority;

        var created = (await authority.PushAsync(Team, Write("o1", "n1", null, "first"))).Outcomes.Single();
        var row = await RowAsync("n1");
        var changed = (await authority.PushAsync(Team, Write("o2", "n1", created.Version, "second"))).Outcomes.Single();
        var title = (await RowAsync("n1"))?.Title;
        var removed = (await authority.PushAsync(Team, Write("o3", "n1", changed.Version, "second", deleted: true))).Outcomes.Single();

        Assert.AreSequenceEqual([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Accepted], [created.Kind, changed.Kind, removed.Kind]);
        Assert.AreEqual(("team", "first"), (row!.Tenant, row.Title));
        Assert.AreEqual("second", title);
        Assert.IsNull(await RowAsync("n1"));
    }

    [TestMethod(DisplayName = "D9: a replica cannot write a row that belongs to another scope")]
    public async Task OtherScopesRowsAreRefused()
    {
        var authority = await WithHandlerAsync();
        await using var _ = (IAsyncDisposable)authority;
        await using (var db = new NoteDb(Options()))
        {
            db.Notes.Add(new NoteRow { Id = "x", Tenant = "other", Title = "theirs" });
            await db.SaveChangesAndPublishAsync(BsyncProjection.For(Rows, (IBsyncPublisher<Note>)authority));
        }

        var outcome = (await authority.PushAsync(Team, Write("o1", "x", null, "mine"))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (outcome.Kind, outcome.ErrorCode));
        Assert.AreEqual("theirs", (await RowAsync("x"))!.Title);
    }

    /// <summary>Rows whose scope column (the body) is also a member of the document, so the default copy writes it.</summary>
    private static BsyncEntitySet<Note, NoteRow> ScopeInDocument(bool assign) => new()
    {
        ScopeOf = row => row.Body,
        AssignScope = assign ? (row, scope) => row.Body = scope : null,
    };

    /// <summary><see cref="NoteDb"/> that stamps the scope column of new and changed rows itself, as a multi-tenant application's context does.</summary>
    private sealed class StampingNoteDb(DbContextOptions<NoteDb> options) : NoteDb(options)
    {
        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            foreach (var entry in ChangeTracker.Entries<NoteRow>().Where(e => e.State is EntityState.Added or EntityState.Modified))
            {
                entry.Entity.Body = "team";
            }

            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
    }

    private static BsyncPushRequest<Note> WriteScope(string operation, string id, long? baseVersion, string title, string scope) =>
        new([new BsyncPushOperation<Note>(operation, id, baseVersion, new Note { Id = id, Title = title, Body = scope, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]);

    [TestMethod(DisplayName = "D9: a document that names another scope in the scope column leaves the row in the caller's scope")]
    [DataRow("other")]
    [DataRow("")]
    public async Task DocumentCannotChooseTheScope(string named)
    {
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(Options(connection)), ScopeInDocument(assign: true)));
        await using var _ = (IAsyncDisposable)authority;

        var created = (await authority.PushAsync(Team, WriteScope("o1", "n1", null, "first", named))).Outcomes.Single();
        var added = await RowAsync("n1");
        var changed = (await authority.PushAsync(Team, WriteScope("o2", "n1", created.Version, "second", named))).Outcomes.Single();
        var updated = await RowAsync("n1");

        Assert.AreSequenceEqual([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Accepted], [created.Kind, changed.Kind]);
        Assert.AreEqual(("team", "first"), (added!.Body, added.Title));
        Assert.AreEqual(("team", "second"), (updated!.Body, updated.Title));
        Assert.AreSequenceEqual(["team", "team"], [created.Document!.Body, changed.Document!.Body]);
        Assert.AreEqual(("team", "second"), ((await FeedAsync(authority))["n1"].Body, (await FeedAsync(authority))["n1"].Title));
    }

    [TestMethod(DisplayName = "D9: without AssignScope, a write that would leave the row in another scope is refused and undone")]
    public async Task WriteIntoAnotherScopeIsRefusedWithoutAssignScope()
    {
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(Options(connection)), ScopeInDocument(assign: false)));
        await using var _ = (IAsyncDisposable)authority;

        var planted = (await authority.PushAsync(Team, WriteScope("o1", "n1", null, "planted", "other"))).Outcomes.Single();
        var own = (await authority.PushAsync(Team, WriteScope("o2", "n2", null, "own", "team"))).Outcomes.Single();
        var moved = (await authority.PushAsync(Team, WriteScope("o3", "n2", own.Version, "moved", "other"))).Outcomes.Single();
        var row = await RowAsync("n2");

        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (planted.Kind, planted.ErrorCode));
        Assert.IsNull(await RowAsync("n1"));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, own.Kind);
        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.Forbidden), (moved.Kind, moved.ErrorCode));
        Assert.AreEqual(("team", "own"), (row!.Body, row.Title));
        Assert.AreSequenceEqual(["n2"], (await FeedAsync(authority)).Keys);
    }

    [TestMethod(DisplayName = "D9: without AssignScope, the application's context may set the scope while saving")]
    public async Task ContextMayStampTheScope()
    {
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, StampingNoteDb>(connection => new StampingNoteDb(Options(connection)), ScopeInDocument(assign: false)));
        await using var _ = (IAsyncDisposable)authority;

        var created = (await authority.PushAsync(Team, WriteScope("o1", "n1", null, "first", ""))).Outcomes.Single();
        var changed = (await authority.PushAsync(Team, WriteScope("o2", "n1", created.Version, "second", "other"))).Outcomes.Single();
        var row = await RowAsync("n1");

        Assert.AreSequenceEqual([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Accepted], [created.Kind, changed.Kind]);
        Assert.AreEqual(("team", "second"), (row!.Body, row.Title));
    }

    /// <summary>A database error of no particular provider.</summary>
    private sealed class DatabaseFault(bool transient) : DbException("The insert failed.")
    {
        public override bool IsTransient => transient;
    }

    [TestMethod(DisplayName = "D9 A3: a transient database error while the write handler saves fails the push as retryable, and the resend is applied")]
    public async Task TransientSaveErrorIsRetryable()
    {
        var fault = new FailingInsert(new DatabaseFault(transient: true));
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>(Options(connection)).AddInterceptors(fault).Options), Rows));
        await using var _ = (IAsyncDisposable)authority;
        var push = Write("o1", "n1", null, "first");

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(Team, push));
        var before = await RowAsync("n1");
        fault.Error = null;
        var resent = (await authority.PushAsync(Team, push)).Outcomes.Single();

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
        Assert.IsNull(before);
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, false), (resent.Kind, resent.IsDuplicate));
        Assert.AreEqual("first", (await RowAsync("n1"))?.Title);
    }

    [TestMethod(DisplayName = "D9 A3: a database error that is not transient (a constraint) while the write handler saves rejects only that operation")]
    public async Task LastingSaveErrorRejectsTheOperation()
    {
        var fault = new FailingInsert(new DatabaseFault(transient: false));
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>(Options(connection)).AddInterceptors(fault).Options), Rows));
        await using var _ = (IAsyncDisposable)authority;

        var outcome = (await authority.PushAsync(Team, Write("o1", "n1", null, "first"))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.ServerError), (outcome.Kind, outcome.ErrorCode));
        Assert.IsNull(await RowAsync("n1"));
    }

    [TestMethod(DisplayName = "D9: a write handler's context may have a retrying execution strategy, though the authority owns the transaction")]
    public async Task HandlerContextWithARetryingStrategy()
    {
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(
            connection => new NoteDb(new DbContextOptionsBuilder<NoteDb>(Options(connection)).ReplaceService<IExecutionStrategyFactory, RetryingStrategyFactory>().Options), Rows));
        await using var _ = (IAsyncDisposable)authority;

        var outcome = (await authority.PushAsync(Team, Write("o1", "n1", null, "first"))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, null), (outcome.Kind, outcome.ErrorCode));
        Assert.AreEqual("first", (await RowAsync("n1"))?.Title);
    }

    /// <summary>Runs another transaction of the application between the handler's read and its save.</summary>
    private sealed class ChangedMeanwhile(Func<Task> change) : DbCommandInterceptor
    {
        public bool Armed { get; set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            await ChangeAsync(command);
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await ChangeAsync(command);
            return result;
        }

        private async Task ChangeAsync(DbCommand command)
        {
            if (Armed && command.CommandText.Contains("UPDATE ", StringComparison.Ordinal))
            {
                Armed = false;
                await change();
            }
        }
    }

    /// <summary>
    /// D9: the application changes or deletes a row while a replicated write to it is applied. For the providers whose
    /// database lets another transaction write meanwhile, which SQLite does not.
    /// </summary>
    protected async Task VerifyRowChangedMeanwhileAsync(bool deleted)
    {
        var meanwhile = new ChangedMeanwhile(async () =>
        {
            await using var db = new NoteDb(Options());
            var changed = deleted ? await db.Notes.ExecuteDeleteAsync() : await db.Notes.ExecuteUpdateAsync(s => s.SetProperty(r => r.Body, "by the application"));
            Assert.AreEqual(1, changed);
        });
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, TokenNoteDb>(
            connection => new TokenNoteDb(new DbContextOptionsBuilder<NoteDb>(Options(connection)).AddInterceptors(meanwhile).Options), Rows));
        await using var _ = (IAsyncDisposable)authority;
        var created = (await authority.PushAsync(Team, Write("o1", "n1", null, "first"))).Outcomes.Single();
        var change = Write("o2", "n1", created.Version, "second");

        meanwhile.Armed = true;
        var raced = (await authority.PushAsync(Team, change)).Outcomes.Single();
        var resent = (await authority.PushAsync(Team, change)).Outcomes.Single();

        Assert.IsFalse(meanwhile.Armed);
        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, BsyncPushErrorCodes.Unavailable), (raced.Kind, raced.ErrorCode));
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, false), (resent.Kind, resent.IsDuplicate));
        Assert.AreEqual("second", (await RowAsync("n1"))?.Title);
    }

    /// <summary>Writes with a plain command, as a handler on ADO.NET or Dapper does: errors arrive unwrapped.</summary>
    private sealed class PlainSqlHandler(string sql) : IBsyncWriteHandler<Note>
    {
        public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            if (write.Submitted.Title == "bad")
            {
                await using var command = write.Connection!.CreateCommand();
                command.Transaction = write.Transaction;
                command.CommandText = sql;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            return BsyncWriteDecision<Note>.Accept(write.Submitted);
        }
    }

    [TestMethod(DisplayName = "A3: a constraint that a handler's plain command violates rejects only that operation, as one violated in SaveChanges does")]
    [DataRow("INSERT INTO note_rows (\"Id\", \"Tenant\", \"Title\", \"Body\") VALUES ('held', 'team', '', '')")]
    [DataRow("INSERT INTO note_rows (\"Id\", \"Tenant\", \"Title\", \"Body\") VALUES ('null', 'team', NULL, '')")]
    public async Task ConstraintViolatedByAPlainCommandRejectsTheOperation(string sql)
    {
        await using (var db = new NoteDb(Options()))
        {
            db.Notes.Add(new NoteRow { Id = "held", Tenant = "team" });
            await db.SaveChangesAsync();
        }

        var authority = await AuthorityAsync(new PlainSqlHandler(sql));
        await using var _ = (IAsyncDisposable)authority;

        var outcomes = (await authority.PushAsync(Team, new([.. Write("o1", "n1", null, "bad").Operations, .. Write("o2", "n2", null, "good").Operations]))).Outcomes;

        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.ServerError), (outcomes[0].Kind, outcomes[0].ErrorCode));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, outcomes[1].Kind);
        Assert.AreSequenceEqual(["n2"], (await FeedAsync(authority)).Keys.ToList());
    }

    /// <summary>A handler that gives up on its own time limit.</summary>
    private sealed class SlowHandler(Func<Exception> error) : IBsyncWriteHandler<Note>
    {
        public bool Slow { get; set; } = true;

        public ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken) =>
            Slow ? throw error() : new(BsyncWriteDecision<Note>.Accept(write.Submitted));
    }

    [TestMethod(DisplayName = "A3: a write handler's own time limit fails the push as retryable and keeps the cause, whether the cancellation arrives wrapped or not")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task HandlersOwnTimeLimitIsRetryable(bool wrapped)
    {
        var handler = new SlowHandler(() => wrapped ? new InvalidOperationException("The price service failed.", new TaskCanceledException()) : new TaskCanceledException());
        var authority = await AuthorityAsync(handler);
        await using var _ = (IAsyncDisposable)authority;
        var push = Write("o1", "n1", null, "first");

        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(Team, push));
        handler.Slow = false;
        var resent = (await authority.PushAsync(Team, push)).Outcomes.Single();

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
        Assert.IsNotNull(error.InnerException);
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, false), (resent.Kind, resent.IsDuplicate));
    }

    [TestMethod(DisplayName = "D9: the application's EF changes reach the feed in their transaction, and a rollback publishes nothing")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ApplicationChangesArePublished(bool commit)
    {
        var authority = await AuthorityAsync(handler: null);
        await using var _ = (IAsyncDisposable)authority;
        var projection = BsyncProjection.For(Rows, (IBsyncPublisher<Note>)authority);
        await using (var db = new NoteDb(Options()))
        {
            db.Notes.Add(new NoteRow { Id = "a", Tenant = "team", Title = "kept" });
            db.Notes.Add(new NoteRow { Id = "b", Tenant = "team", Title = "removed later" });
            await db.SaveChangesAndPublishAsync(projection);
            (await db.Notes.SingleAsync(r => r.Id == "a")).Title = "changed";
            db.Notes.Remove(await db.Notes.SingleAsync(r => r.Id == "b"));
            await db.SaveChangesAndPublishAsync(projection);

            await using var transaction = await db.Database.BeginTransactionAsync();
            db.Notes.Add(new NoteRow { Id = "c", Tenant = "team", Title = "in a transaction" });
            await db.SaveChangesAndPublishAsync(projection);
            if (commit)
            {
                await transaction.CommitAsync();
            }
            else
            {
                await transaction.RollbackAsync();
            }
        }

        var feed = await FeedAsync(authority);

        Assert.AreEqual("changed", feed["a"].Title);
        Assert.IsTrue(feed["b"].Deleted);
        Assert.AreEqual(commit, feed.ContainsKey("c"));
        Assert.IsEmpty(await FeedAsync(authority, "other"));
    }

    protected DbContextOptions<NoteDb> Intercepted(BsyncPublishingInterceptor interceptor, DbConnection? connection = null) =>
        new DbContextOptionsBuilder<NoteDb>(Options(connection)).AddInterceptors(interceptor).Options;

    [TestMethod(DisplayName = "O3: a plain SaveChangesAsync publishes the application's EF changes, and a rollback publishes nothing")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PlainSaveChangesIsPublished(bool commit)
    {
        var authority = await AuthorityAsync(handler: null);
        await using var _ = (IAsyncDisposable)authority;
        var options = Intercepted(new BsyncPublishingInterceptor(BsyncProjection.For(Rows, (IBsyncPublisher<Note>)authority)));
        await using (var db = new NoteDb(options))
        {
            db.Notes.Add(new NoteRow { Id = "a", Tenant = "team", Title = "kept" });
            db.Notes.Add(new NoteRow { Id = "b", Tenant = "team", Title = "removed later" });
            await db.SaveChangesAsync();
            (await db.Notes.SingleAsync(r => r.Id == "a")).Title = "changed";
            db.Notes.Remove(await db.Notes.SingleAsync(r => r.Id == "b"));
            await db.SaveChangesAsync();

            await using var transaction = await db.Database.BeginTransactionAsync();
            db.Notes.Add(new NoteRow { Id = "c", Tenant = "team", Title = "in a transaction" });
            await db.SaveChangesAsync();
            if (commit)
            {
                await transaction.CommitAsync();
            }
            else
            {
                await transaction.RollbackAsync();
            }
        }

        var feed = await FeedAsync(authority);

        Assert.AreEqual("changed", feed["a"].Title);
        Assert.IsTrue(feed["b"].Deleted);
        Assert.AreEqual(commit, feed.ContainsKey("c"));
        Assert.AreEqual(commit, await RowAsync("c") is not null);
    }

    [TestMethod(DisplayName = "O3: with the interceptor on every context, replicated and explicitly published writes reach the feed once")]
    public async Task InterceptorDoesNotPublishTwice()
    {
        BsyncPublishingInterceptor? interceptor = null;
        var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<Note, NoteRow, NoteDb>(connection => new NoteDb(Intercepted(interceptor!, connection)), Rows));
        await using var _ = (IAsyncDisposable)authority;
        interceptor = new BsyncPublishingInterceptor(BsyncProjection.For(Rows, (IBsyncPublisher<Note>)authority));

        var created = (await authority.PushAsync(Team, Write("o1", "n1", null, "from a replica"))).Outcomes.Single();
        await using (var db = new NoteDb(Intercepted(interceptor)))
        {
            db.Notes.Add(new NoteRow { Id = "n2", Tenant = "team", Title = "explicit" });
            await db.SaveChangesAndPublishAsync(BsyncProjection.For(Rows, (IBsyncPublisher<Note>)authority));
        }

        var pulled = await authority.PullAsync(Team, new BsyncPullRequest(BsyncCheckpoint.Start, 100));

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, created.Kind);
        Assert.AreSequenceEqual(["n1", "n2"], pulled.Changes.Select(c => c.Document.Id).Order().ToList());
        Assert.AreEqual(created.Version, pulled.Changes.Single(c => c.Document.Id == "n1").Version);
    }

    /// <summary>A publisher whose next upsert fails, as a transient database fault would.</summary>
    private sealed class FailingPublisher(IBsyncPublisher<Note> inner) : IBsyncPublisher<Note>
    {
        public bool FailNext { get; set; } = true;

        public Task<BsyncPublishResult> UpsertAsync(string scope, Note document, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
        {
            if (FailNext)
            {
                FailNext = false;
                throw new TimeoutException("The feed is unavailable.");
            }

            return inner.UpsertAsync(scope, document, transaction, cancellationToken);
        }

        public Task<BsyncPublishResult> DeleteAsync(string scope, string id, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
            inner.DeleteAsync(scope, id, transaction, cancellationToken);

        public Task<BsyncPublishResult> ReplaceScopeAsync(string scope, IEnumerable<Note> documents, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
            inner.ReplaceScopeAsync(scope, documents, transaction, cancellationToken);

        public Task<BsyncPublishResult> PublishAsync(Note document, IEnumerable<string> scopes, DbTransaction? transaction = null, CancellationToken cancellationToken = default) =>
            inner.PublishAsync(document, scopes, transaction, cancellationToken);
    }

    [TestMethod(DisplayName = "O3 D9: when publishing fails nothing is saved and the context keeps the changes, so saving again saves and publishes them")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task FailedPublishCanBeRetried(bool intercepted)
    {
        var authority = await AuthorityAsync(handler: null);
        await using var _ = (IAsyncDisposable)authority;
        var publisher = new FailingPublisher((IBsyncPublisher<Note>)authority);
        var projection = BsyncProjection.For(Rows, publisher);
        await using (var db = new NoteDb(intercepted ? Intercepted(new BsyncPublishingInterceptor(projection)) : Options()))
        {
            db.Notes.Add(new NoteRow { Id = "r", Tenant = "team", Title = "retried" });
            Task<int> Save() => intercepted ? db.SaveChangesAsync() : db.SaveChangesAndPublishAsync(projection);

            await Assert.ThrowsExactlyAsync<TimeoutException>(Save);
            Assert.IsNull(await RowAsync("r"));
            Assert.AreEqual(EntityState.Added, db.Entry(db.Notes.Local.Single(r => r.Id == "r")).State);

            Assert.AreEqual(1, await Save());
            Assert.AreEqual(EntityState.Unchanged, db.Entry(db.Notes.Local.Single(r => r.Id == "r")).State);
        }

        Assert.AreEqual("retried", (await RowAsync("r"))!.Title);
        Assert.AreEqual("retried", (await FeedAsync(authority))["r"].Title);
    }

    [TestMethod(DisplayName = "O3 D9: a row moved to another scope is deleted from the old scope's feed and published in the new one")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task MovedRowLeavesItsOldScope(bool intercepted)
    {
        var authority = await AuthorityAsync(handler: null);
        await using var _ = (IAsyncDisposable)authority;
        var projection = BsyncProjection.For(Rows, (IBsyncPublisher<Note>)authority);
        await using (var db = new NoteDb(intercepted ? Intercepted(new BsyncPublishingInterceptor(projection)) : Options()))
        {
            Task<int> Save() => intercepted ? db.SaveChangesAsync() : db.SaveChangesAndPublishAsync(projection);
            db.Notes.Add(new NoteRow { Id = "m", Tenant = "team", Title = "moving" });
            db.Notes.Add(new NoteRow { Id = "d", Tenant = "team", Title = "moved and deleted" });
            await Save();
            (await db.Notes.SingleAsync(r => r.Id == "m")).Tenant = "other";
            await Save();
            var deleted = await db.Notes.SingleAsync(r => r.Id == "d");
            deleted.Tenant = "other"; // changed and deleted in one save: it leaves the scope it was stored in
            db.Notes.Remove(deleted);
            await Save();
        }

        var team = await FeedAsync(authority);
        var other = await FeedAsync(authority, "other");

        Assert.IsTrue(team["m"].Deleted);
        Assert.AreEqual(("moving", false), (other["m"].Title, other["m"].Deleted));
        Assert.IsTrue(team["d"].Deleted);
        Assert.IsFalse(other.ContainsKey("d"));
    }

    [TestMethod(DisplayName = "O3: a synchronous SaveChanges of a published row is refused before anything is written")]
    public async Task SynchronousSaveOfPublishedRowsThrows()
    {
        var authority = await AuthorityAsync(handler: null);
        await using var _ = (IAsyncDisposable)authority;
        await using (var db = new NoteDb(Intercepted(new BsyncPublishingInterceptor(BsyncProjection.For(Rows, (IBsyncPublisher<Note>)authority)))))
        {
            db.Notes.Add(new NoteRow { Id = "s", Tenant = "team", Title = "sync" });
            Assert.ThrowsExactly<InvalidOperationException>(() => db.SaveChanges());
        }

        Assert.IsNull(await RowAsync("s"));
        Assert.IsEmpty(await FeedAsync(authority));
    }
}
