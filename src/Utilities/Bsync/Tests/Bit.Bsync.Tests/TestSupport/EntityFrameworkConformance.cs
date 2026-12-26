using System.Data.Common;
using Microsoft.EntityFrameworkCore;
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
public sealed class NoteDb(DbContextOptions<NoteDb> options) : DbContext(options)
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

    private DbContextOptions<NoteDb> Intercepted(BsyncPublishingInterceptor interceptor, DbConnection? connection = null) =>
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
