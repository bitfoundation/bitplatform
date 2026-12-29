using System.Security.Claims;
using System.Text.Json.Serialization;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// #16181: which row a replicated write may touch, in which scope it leaves it and what replicas get back, for scopes that
/// come from another row, and how the application's own saves publish such rows. On the EF Core authority on SQLite.
/// </summary>
[TestClass]
public sealed class EntityFrameworkScopeTests
{
    private static readonly BsyncEntitySet<FiledDocument, FiledRow> ByFolder = new() { ScopeOf = row => row.Folder!.Tenant };

    /// <summary>A scope that is wrong, not missing, while the folder is not loaded.</summary>
    private static readonly BsyncEntitySet<FiledDocument, FiledRow> ByFolderOrTenant = new()
    {
        ScopeOf = row => row.Folder?.Tenant ?? row.Tenant,
        AssignScope = (row, scope) => row.Tenant = scope,
    };

    private EntityFrameworkSqliteFile _file = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _file = new EntityFrameworkSqliteFile();
        await _file.CreateTablesAsync();
        await using var db = Db();

        // By hand: there is no foreign key constraint, and ids are compared as SQL Server's default collation does.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE folders (Id TEXT NOT NULL PRIMARY KEY, Tenant TEXT NOT NULL);
            CREATE TABLE filed (Id TEXT NOT NULL COLLATE NOCASE PRIMARY KEY, Title TEXT NOT NULL, Tenant TEXT NOT NULL, FolderId TEXT NULL,
                Archived INTEGER NOT NULL, Number INTEGER NOT NULL DEFAULT 1640);
            CREATE UNIQUE INDEX filed_title ON filed (Tenant, Title);
            CREATE TRIGGER filed_trap AFTER INSERT ON filed WHEN NEW.Title = 'trap' BEGIN UPDATE filed SET Tenant = 'other' WHERE Id = NEW.Id; END;
            CREATE TABLE numbered (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Title TEXT NOT NULL);
            """);
        db.AddRange(new Folder { Id = "a", Tenant = "team" }, new Folder { Id = "b", Tenant = "team" }, new Folder { Id = "x", Tenant = "other" });
        await db.SaveChangesAsync();
    }

    [TestCleanup]
    public void Cleanup() => _file.Dispose();

    [TestMethod(DisplayName = "D9: a scope that falls back to a column while its navigation is not loaded cannot be used to reach another scope")]
    public async Task FallbackScopeIsCheckedOnTheStoredRow()
    {
        await using var authority = await AuthorityAsync(ByFolderOrTenant);

        var planted = await PushAsync(authority, new() { Id = "n1", FolderId = "x" });
        var created = await PushAsync(authority, new() { Id = "n2", FolderId = "a" });
        var outside = await PushAsync(authority, new() { Id = "n2", FolderId = "x" }, created.Version);
        var within = await PushAsync(authority, new() { Id = "n2", FolderId = "b" }, created.Version);

        AssertRejected(BsyncPushErrorCodes.Forbidden, planted);
        AssertAccepted(created);
        AssertRejected(BsyncPushErrorCodes.Forbidden, outside);
        AssertAccepted(within);
        Assert.AreEqual("b", (await RowsAsync()).Single().FolderId);
    }

    [TestMethod(DisplayName = "D9: a scope column that a database trigger changes is checked as the database stored it")]
    public async Task ScopeSetByATriggerIsChecked()
    {
        await using var authority = await AuthorityAsync(new() { ScopeOf = row => row.Tenant, AssignScope = (row, scope) => row.Tenant = scope });

        AssertRejected(BsyncPushErrorCodes.Forbidden, await PushAsync(authority, new() { Id = "n1", Title = "trap" }));
        Assert.IsEmpty(await RowsAsync());
    }

    [TestMethod(DisplayName = "D9: a navigation whose getter throws until it is loaded can give the scope")]
    public async Task StrictNavigationGivesTheScope()
    {
        await using var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<FiledDocument, StrictRow, StrictDb>(
            connection => new StrictDb(new DbContextOptionsBuilder<StrictDb>().UseSqlite(connection).Options), new() { ScopeOf = row => row.Folder.Tenant }));

        var created = await PushAsync(authority, new() { Id = "n1", FolderId = "a" });
        var moved = await PushAsync(authority, new() { Id = "n1", FolderId = "b" }, created.Version);
        var outside = await PushAsync(authority, new() { Id = "n1", FolderId = "x" }, moved.Version);
        var early = await PushAsync(authority, new() { Id = "n2", Title = "early", FolderId = "later" });

        AssertAccepted(created);
        AssertAccepted(moved);
        AssertRejected(BsyncPushErrorCodes.Forbidden, outside);
        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, BsyncPushErrorCodes.DependencyMissing), (early.Kind, early.ErrorCode));
    }

    [TestMethod(DisplayName = "D9: a query filter that hides the row just saved does not make the write look like one of another scope")]
    public async Task RowHiddenByAFilterIsAccepted()
    {
        await using var authority = await AuthorityAsync(ByFolder);

        var archived = await PushAsync(authority, new() { Id = "n1", FolderId = "a", Archived = true });
        var created = await PushAsync(authority, new() { Id = "n2", Title = "2", FolderId = "a" });
        var movedAndArchived = await PushAsync(authority, new() { Id = "n2", Title = "2", FolderId = "b", Archived = true }, created.Version);

        AssertAccepted(archived);
        AssertAccepted(movedAndArchived);
        Assert.HasCount(2, await RowsAsync());
    }

    [TestMethod(DisplayName = "D9: a parent that a query filter hides still gives the scope: its rows are refused or accepted by it, not a server error")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task HiddenParentGivesTheScope(bool tolerant)
    {
        await using (var db = Db())
        {
            db.Add(new FiledRow { Id = "theirs", Title = "theirs", FolderId = "x" });
            await db.SaveChangesAsync();
        }

        await using var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<FiledDocument, FiledRow, HidingDb>(
            connection => new HidingDb(new DbContextOptionsBuilder<HidingDb>().UseSqlite(connection).Options),
            tolerant ? new() { ScopeOf = row => row.Folder?.Tenant ?? "" } : ByFolder));

        var planted = await PushAsync(authority, new() { Id = "n1", FolderId = "x" });
        var created = await PushAsync(authority, new() { Id = "n2", FolderId = "a" });
        var outside = await PushAsync(authority, new() { Id = "n2", FolderId = "x" }, created.Version);
        var taken = await PushAsync(authority, new() { Id = "theirs", FolderId = "a" });
        var removed = await PushAsync(authority, new() { Id = "theirs", Deleted = true });

        AssertRejected(BsyncPushErrorCodes.Forbidden, planted);
        AssertAccepted(created);
        AssertRejected(BsyncPushErrorCodes.Forbidden, outside);
        AssertRejected(BsyncPushErrorCodes.Forbidden, taken);
        AssertRejected(BsyncPushErrorCodes.Forbidden, removed);

        // Hidden, but the caller's own.
        var hidden = await PushAsync(authority, new() { Id = "n2", FolderId = "b" }, created.Version);
        var changed = await PushAsync(authority, new() { Id = "n2", Title = "2", FolderId = "b" }, hidden.Version);
        var deleted = await PushAsync(authority, new() { Id = "n2", Deleted = true }, changed.Version);
        AssertAccepted(hidden);
        AssertAccepted(changed);
        AssertAccepted(deleted);
        CollectionAssert.AreEquivalent(new[] { "theirs:x" }, (await RowsAsync()).Select(r => $"{r.Id}:{r.FolderId}").ToArray());
    }

    [TestMethod(DisplayName = "D9: a document that arrives before the row its scope comes from is retried, not rejected; one that names none is refused")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task MissingParentIsRetried(bool tolerant)
    {
        await using var authority = await AuthorityAsync(tolerant ? new() { ScopeOf = row => row.Folder?.Tenant ?? "" } : ByFolder);
        var document = new FiledDocument { Id = "n1", FolderId = "later" };

        var early = await PushAsync(authority, document, operation: "o1");
        var none = await PushAsync(authority, new() { Id = "n2" });
        await using (var db = Db())
        {
            db.Add(new Folder { Id = "later", Tenant = "team" });
            await db.SaveChangesAsync();
        }

        var resent = await PushAsync(authority, document, operation: "o1");

        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, BsyncPushErrorCodes.DependencyMissing), (early.Kind, early.ErrorCode));
        AssertRejected(BsyncPushErrorCodes.Forbidden, none);
        AssertAccepted(resent);
        Assert.AreEqual("n1", (await RowsAsync()).Single().Id);
    }

    [TestMethod(DisplayName = "D9: AssignScope does not run for a change that leaves the scope alone, so it does not undo what the application set")]
    public async Task AssignScopeLeavesUntouchedScopesAlone()
    {
        var assigned = 0;
        await using var authority = await AuthorityAsync(new()
        {
            ScopeOf = row => row.Folder!.Tenant,
            AssignScope = (row, _) => (row.FolderId, assigned) = ("a", assigned + 1),
            IgnoredMembers = new HashSet<string> { nameof(FiledRow.FolderId) },
        });
        var created = await PushAsync(authority, new() { Id = "n1", Title = "first" });
        await using (var db = Db())
        {
            await db.Set<FiledRow>().ExecuteUpdateAsync(s => s.SetProperty(r => r.FolderId, "b"));
        }

        var changed = await PushAsync(authority, new() { Id = "n1", Title = "second" }, created.Version);

        AssertAccepted(created);
        AssertAccepted(changed);
        Assert.AreEqual(1, assigned);
        Assert.AreEqual(("second", "b"), ((await RowsAsync()).Single().Title, (await RowsAsync()).Single().FolderId));
    }

    [TestMethod(DisplayName = "D9: an id that only the database's collation takes for a row's key neither changes nor removes that row")]
    public async Task IdInAnotherLetterCaseIsNotTheRow()
    {
        await using var authority = await AuthorityAsync(ByFolderOrTenant);
        AssertAccepted(await PushAsync(authority, new() { Id = "plan", Title = "alice's" }));

        AssertRejected(BsyncPushErrorCodes.InvalidDocument, await PushAsync(authority, new() { Id = "PLAN", Title = "mallory's" }));
        AssertRejected(BsyncPushErrorCodes.InvalidDocument, await PushAsync(authority, new() { Id = "Plan", Deleted = true }));
        Assert.AreEqual(("plan", "alice's"), ((await RowsAsync()).Single().Id, (await RowsAsync()).Single().Title));
    }

    [TestMethod(DisplayName = "D9: an id that is the key's default, for which the database generates another key, is refused")]
    public async Task DefaultKeyIsRefused()
    {
        await using var authority = await AuthorityAsync(new BsyncEntityFrameworkWriteHandler<FiledDocument, NumberedRow, FiledDb>(Db, new() { ScopeOf = _ => "team" }));

        AssertRejected(BsyncPushErrorCodes.InvalidDocument, await PushAsync(authority, new() { Id = "0" }));
        AssertAccepted(await PushAsync(authority, new() { Id = "7" }));
        await using var db = Db();
        Assert.AreEqual(7, (await db.Set<NumberedRow>().SingleAsync()).Id);
    }

    [TestMethod(DisplayName = "D9: replicas get the values the row was saved with: its scope and what the database generated, which the next change keeps")]
    public async Task ReplicasGetTheSavedValues()
    {
        await using var authority = await AuthorityAsync(ByFolderOrTenant);

        var created = await PushAsync(authority, new() { Id = "n1", Title = "first", Tenant = "other" });
        var pulled = (await FeedAsync(authority))["n1"];
        pulled.Title = "second";
        var changed = await PushAsync(authority, pulled, created.Version);

        Assert.AreEqual(("team", 1640), (created.Document!.Tenant, created.Document.Number));
        Assert.AreEqual(("team", 1640), (pulled.Tenant, pulled.Number));
        AssertAccepted(changed);
        Assert.AreEqual(("second", 1640), ((await RowsAsync()).Single().Title, (await RowsAsync()).Single().Number));
    }

    [TestMethod(DisplayName = "D9: a constraint does not tell a caller whether another scope has a value")]
    public async Task ConstraintsDoNotRevealOtherScopes()
    {
        await using (var db = Db())
        {
            db.AddRange(new FiledRow { Id = "theirs", Tenant = "other", Title = "Acme" }, new FiledRow { Id = "own", Tenant = "team", Title = "Own" });
            await db.SaveChangesAsync();
        }

        await using var authority = await AuthorityAsync(new() { ScopeOf = row => row.Tenant });

        AssertRejected(BsyncPushErrorCodes.Forbidden, await PushAsync(authority, new() { Id = "n1", Tenant = "other", Title = "Acme" }));
        AssertRejected(BsyncPushErrorCodes.Forbidden, await PushAsync(authority, new() { Id = "n2", Tenant = "other", Title = "Zeta" }));
        AssertRejected(BsyncPushErrorCodes.ServerError, await PushAsync(authority, new() { Id = "n3", Tenant = "team", Title = "Own" }));
    }

    [TestMethod(DisplayName = "D9: contexts that do not track by default still store changes, in the application's table and in the authority's")]
    public async Task NoTrackingContextsStoreChanges()
    {
        await using var authority = await AuthorityAsync(
            new BsyncEntityFrameworkWriteHandler<FiledDocument, FiledRow, FiledDb>(connection => Untracked(Db(connection)), ByFolderOrTenant), () => Untracked(_file.Create()));

        var created = await PushAsync(authority, new() { Id = "n1", Title = "first" });
        var changed = await PushAsync(authority, new() { Id = "n1", Title = "second" }, created.Version);

        AssertAccepted(changed);
        Assert.AreEqual("second", (await RowsAsync()).Single().Title);
        Assert.AreEqual("second", (await FeedAsync(authority))["n1"].Title);

        static TContext Untracked<TContext>(TContext context)
            where TContext : DbContext
        {
            context.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
            context.ChangeTracker.AutoDetectChangesEnabled = false;
            return context;
        }
    }

    [TestMethod(DisplayName = "D9: a row the application moves to another scope through its parent leaves the old scope's feed")]
    [DataRow(false, false, false)]
    [DataRow(false, true, false)]
    [DataRow(true, false, false)]
    [DataRow(true, true, false)]
    [DataRow(false, true, true)]
    [DataRow(true, true, true)]
    public async Task MovingThroughTheParentLeavesTheOldScope(bool fallback, bool byKey, bool intercepted)
    {
        await using var authority = await AuthorityAsync(handler: null);
        var projection = BsyncProjection.For(fallback ? ByFolderOrTenant : ByFolder, authority);
        var options = new DbContextOptionsBuilder<FiledDb>().UseSqlite(_file.ConnectionString);
        await using var db = new FiledDb(intercepted ? options.AddInterceptors(new BsyncPublishingInterceptor(projection)).Options : options.Options);
        Task Save() => intercepted ? db.SaveChangesAsync() : db.SaveChangesAndPublishAsync(projection);

        // Added by the foreign key alone: the folder is not loaded.
        db.Add(new FiledRow { Id = "n1", Title = "1", Tenant = "team", FolderId = "x" });
        await Save();
        Assert.IsFalse((await FeedAsync(authority, "other"))["n1"].Deleted);
        Assert.IsEmpty(await FeedAsync(authority));

        async Task MoveAsync(string folder)
        {
            db.ChangeTracker.Clear();
            var row = await db.Set<FiledRow>().SingleAsync();
            if (byKey)
            {
                row.FolderId = folder;
            }
            else
            {
                row.Folder = await db.Set<Folder>().SingleAsync(f => f.Id == folder);
            }

            await Save();
        }

        await MoveAsync("a");
        Assert.IsTrue((await FeedAsync(authority, "other"))["n1"].Deleted);
        Assert.IsFalse((await FeedAsync(authority))["n1"].Deleted);

        await MoveAsync("b");
        Assert.IsFalse((await FeedAsync(authority))["n1"].Deleted);

        await MoveAsync("x");
        Assert.IsTrue((await FeedAsync(authority))["n1"].Deleted);
        Assert.IsFalse((await FeedAsync(authority, "other"))["n1"].Deleted);

        db.Remove(await db.Set<FiledRow>().SingleAsync());
        await Save();
        Assert.IsTrue((await FeedAsync(authority, "other"))["n1"].Deleted);
    }

    [TestMethod(DisplayName = "D9: the application can give a row without a parent one, and publishes it")]
    public async Task OrphanedRowCanBeRepaired()
    {
        await using var authority = await AuthorityAsync(handler: null);
        await using var db = Db();
        db.Add(new FiledRow { Id = "n1", FolderId = "gone" });
        await db.SaveChangesAsync();

        (await db.Set<FiledRow>().SingleAsync()).Folder = await db.Set<Folder>().SingleAsync(f => f.Id == "a");
        await db.SaveChangesAndPublishAsync(BsyncProjection.For(ByFolder, authority));

        Assert.IsFalse((await FeedAsync(authority))["n1"].Deleted);
    }

    [TestMethod(DisplayName = "D9: rows are read back by a parameterized query, so EF Core compiles it once")]
    public void KeyIsAParameter()
    {
        using var db = Db();

        var sql = ByFolder.Stored(db, "some-id").ToQueryString();

        Assert.DoesNotContain("= 'some-id'", sql);
        Assert.DoesNotContain("Archived\" = 0", sql);
    }

    private static void AssertAccepted(BsyncPushOutcome<FiledDocument> outcome) =>
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, null), (outcome.Kind, outcome.ErrorCode));

    private static void AssertRejected(string code, BsyncPushOutcome<FiledDocument> outcome) =>
        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, code), (outcome.Kind, outcome.ErrorCode));

    private FiledDb Db() => new(new DbContextOptionsBuilder<FiledDb>().UseSqlite(_file.ConnectionString).Options);

    private static FiledDb Db(System.Data.Common.DbConnection connection) => new(new DbContextOptionsBuilder<FiledDb>().UseSqlite(connection).Options);

    private async Task<List<FiledRow>> RowsAsync()
    {
        await using var db = Db();
        return await db.Set<FiledRow>().IgnoreQueryFilters().AsNoTracking().ToListAsync();
    }

    private Task<BsyncEntityFrameworkSyncAuthority<FiledDocument, BsyncTablesDb>> AuthorityAsync(BsyncEntitySet<FiledDocument, FiledRow> set) =>
        AuthorityAsync(new BsyncEntityFrameworkWriteHandler<FiledDocument, FiledRow, FiledDb>(Db, set));

    private Task<BsyncEntityFrameworkSyncAuthority<FiledDocument, BsyncTablesDb>> AuthorityAsync(IBsyncWriteHandler<FiledDocument>? handler, Func<BsyncTablesDb>? create = null) =>
        BsyncEntityFrameworkSyncAuthority<FiledDocument, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<FiledDocument, BsyncTablesDb>
        {
            CreateContext = create ?? _file.Create,
            DocumentType = FiledJsonContext.Default.FiledDocument,
            Collection = "filed",
            WriteHandler = handler,
        });

    private static BsyncCallContext Caller(string scope) => new(new ClaimsPrincipal(), scope);

    private static async Task<BsyncPushOutcome<FiledDocument>> PushAsync(IBsyncAuthority<FiledDocument> authority, FiledDocument document, long? version = null, string? operation = null)
    {
        document.UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n");
        return (await authority.PushAsync(Caller("team"), new([new(operation ?? Guid.NewGuid().ToString("N"), document.Id, version, document)]))).Outcomes.Single();
    }

    private static async Task<Dictionary<string, FiledDocument>> FeedAsync(IBsyncAuthority<FiledDocument> authority, string scope = "team") =>
        (await authority.PullAsync(Caller(scope), new BsyncPullRequest(BsyncCheckpoint.Start, 100))).Changes.ToDictionary(c => c.Document.Id, c => c.Document);

    public sealed class FiledDocument : IBsyncEntity
    {
        public string Id { get; set; } = string.Empty;

        public BsyncHlcTimestamp UpdatedAt { get; set; }

        public bool Deleted { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Tenant { get; set; } = string.Empty;

        public string? FolderId { get; set; }

        public bool Archived { get; set; }

        public int Number { get; set; }
    }

    private sealed class Folder
    {
        public string Id { get; set; } = string.Empty;

        public string Tenant { get; set; } = string.Empty;
    }

    private sealed class FiledRow
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Tenant { get; set; } = string.Empty;

        public string? FolderId { get; set; }

        public Folder? Folder { get; set; }

        public bool Archived { get; set; }

        public int Number { get; set; }
    }

    /// <summary>A row whose navigation follows EF Core's documented pattern for required navigations.</summary>
    private sealed class StrictRow
    {
        private Folder? _folder;

        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Tenant { get; set; } = string.Empty;

        public string? FolderId { get; set; }

        public bool Archived { get; set; }

        public Folder Folder
        {
            get => _folder ?? throw new InvalidOperationException("Uninitialized property: " + nameof(Folder));
            set => _folder = value;
        }
    }

    private sealed class NumberedRow
    {
        public int Id { get; set; }

        public string Title { get; set; } = string.Empty;
    }

    private sealed class FiledDb(DbContextOptions<FiledDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Folder>().ToTable("folders");
            modelBuilder.Entity<NumberedRow>().ToTable("numbered");
            modelBuilder.Entity<FiledRow>(row =>
            {
                row.ToTable("filed");
                row.Navigation(r => r.Folder).AutoInclude();
                row.HasQueryFilter(r => !r.Archived);
                row.Property(r => r.Number).HasDefaultValueSql("1640");
            });
        }
    }

    /// <summary>Hides the folders of other tenants, and one of the caller's own; rows are not filtered.</summary>
    private sealed class HidingDb(DbContextOptions<HidingDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Folder>().ToTable("folders").HasQueryFilter(f => f.Tenant == "team" && f.Id != "b");
            modelBuilder.Entity<FiledRow>(row =>
            {
                row.ToTable("filed");
                row.Navigation(r => r.Folder).AutoInclude();
            });
        }
    }

    private sealed class StrictDb(DbContextOptions<StrictDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Folder>().ToTable("folders");
            modelBuilder.Entity<StrictRow>(row =>
            {
                row.ToTable("filed");
                row.HasOne(r => r.Folder).WithMany().HasForeignKey(r => r.FolderId).IsRequired(false);
                row.Navigation(r => r.Folder).AutoInclude();
            });
        }
    }
}

[JsonSerializable(typeof(EntityFrameworkScopeTests.FiledDocument))]
public sealed partial class FiledJsonContext : JsonSerializerContext;
