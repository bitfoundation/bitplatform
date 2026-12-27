using System.Data;
using System.Data.Common;
using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>O1 and O2: the EF Core authority on SQLite, beyond the conformance suite.</summary>
[TestClass]
public sealed class EntityFrameworkAuthorityTests
{
    private static readonly BsyncCallContext Team = new(new ClaimsPrincipal(), "team");

    private static Task<BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>> CreateAsync(EntityFrameworkSqliteFile file) =>
        BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
        });

    private static Note NoteOf(string id, string title = "") =>
        new() { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };

    private static BsyncPushRequest<Note> Write(string operation, string id, long? baseVersion = null) =>
        new([new BsyncPushOperation<Note>(operation, id, baseVersion, NoteOf(id, operation))]);

    [TestMethod(DisplayName = "O2: the model adds the bs_* tables, and the authority starts on tables created from it without creating anything")]
    public async Task StartsOnTablesCreatedFromTheModel()
    {
        using var file = new EntityFrameworkSqliteFile();
        await using (var db = file.Create())
        {
            Assert.AreSequenceEqual(
                ["bs_document_access", "bs_documents", "bs_feeds", "bs_head_samples", "bs_meta", "bs_receipts"],
                db.Model.GetEntityTypes().Select(t => t.GetTableName()!).Order(StringComparer.Ordinal).ToList());

            // What a migration of the model would run.
            await db.Database.ExecuteSqlRawAsync(db.Database.GenerateCreateScript());
        }

        var before = await file.SchemaAsync();
        await using (var authority = await CreateAsync(file))
        {
            var pushed = (await authority.PushAsync(Team, Write("o1", "n1"))).Outcomes.Single();
            var pulled = await authority.PullAsync(Team, new BsyncPullRequest(BsyncCheckpoint.Start, 10));

            Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Kind);
            Assert.AreEqual("n1", pulled.Changes.Single().Document.Id);
        }

        Assert.AreSequenceEqual(before, await file.SchemaAsync());
    }

    [TestMethod(DisplayName = "O2: without the Bsync tables in the database the authority fails clearly and creates nothing")]
    public async Task MissingTablesFailClearly()
    {
        using var file = new EntityFrameworkSqliteFile();

        var error = await Assert.ThrowsExactlyAsync<BsyncEntityFrameworkSchemaException>(() => CreateAsync(file));

        Assert.Contains("migration", error.Message);
        Assert.IsInstanceOfType<DbException>(error.InnerException);
        Assert.IsEmpty(await file.SchemaAsync());
    }

    [TestMethod(DisplayName = "O2: a context whose model lacks the Bsync tables is refused before any query")]
    public async Task MissingModelFailsClearly()
    {
        using var file = new EntityFrameworkSqliteFile();
        var options = new DbContextOptionsBuilder<NoBsyncDb>().UseSqlite(file.ConnectionString).Options;

        var error = await Assert.ThrowsExactlyAsync<BsyncEntityFrameworkSchemaException>(() =>
            BsyncEntityFrameworkSyncAuthority<Note, NoBsyncDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, NoBsyncDb>
            {
                CreateContext = () => new NoBsyncDb(options),
                DocumentType = NoteJsonContext.Default.Note,
            }));

        Assert.Contains("AddBitBsync", error.Message);
        Assert.IsEmpty(await file.SchemaAsync());
    }

    [TestMethod(DisplayName = "O1: concurrent pushes to one feed get distinct, gap-free versions")]
    public async Task ConcurrentPushesSerializeOnTheFeed()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync(wal: true);
        await using var authority = await CreateAsync(file);

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 8).Select(writer => Task.Run(async () =>
        {
            var accepted = new List<BsyncPushOutcome<Note>>();
            for (var i = 0; i < 5; i++)
            {
                accepted.AddRange((await authority.PushAsync(Team, Write($"o{writer}-{i}", $"n{writer}-{i}"))).Outcomes);
            }

            return accepted;
        })));

        var versions = outcomes.SelectMany(o => o).Select(o => (o.Kind, o.Version)).ToList();
        Assert.IsTrue(versions.All(v => v.Kind == BsyncPushOutcomeKind.Accepted));
        Assert.AreSequenceEqual(Enumerable.Range(1, 40).Select(v => (long?)v).ToList(), versions.Select(v => v.Version).Order().ToList());
        Assert.AreEqual(40L, await authority.GetHighestVersionAsync("team"));
    }

    /// <summary>A retrying strategy as <c>EnableRetryOnFailure</c> sets on other providers; SQLite has none of its own.</summary>
    private sealed class RetryingStrategy(ExecutionStrategyDependencies dependencies) : ExecutionStrategy(dependencies, maxRetryCount: 2, maxRetryDelay: TimeSpan.FromMilliseconds(1))
    {
        protected override bool ShouldRetryOn(Exception exception) => exception is SqliteException { SqliteErrorCode: 5 };
    }

    [TestMethod(DisplayName = "O1: with a retrying execution strategy pushes and publishes commit, and a transient error is retried in the authority until the retries run out")]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(3)]
    public async Task RetryingExecutionStrategy(int failures)
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var fault = new FailingInsert(null);
        var options = new DbContextOptionsBuilder<BsyncTablesDb>()
            .UseSqlite(file.ConnectionString, sqlite => sqlite.ExecutionStrategy(dependencies => new RetryingStrategy(dependencies)))
            .AddInterceptors(fault).Options;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
        });
        await authority.UpsertAsync("team", NoteOf("p1"));
        fault.Error = new SqliteException("database is locked", 5);
        fault.Remaining = failures;

        if (failures > 2)
        {
            var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(Team, Write("o1", "n1")));
            Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
            Assert.IsInstanceOfType<RetryLimitExceededException>(error.InnerException);
        }

        var pushed = (await authority.PushAsync(Team, Write("o1", "n1"))).Outcomes.Single();
        var pulled = await authority.PullAsync(Team, new BsyncPullRequest(BsyncCheckpoint.Start, 10));

        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, 2L, false), (pushed.Kind, pushed.Version, pushed.IsDuplicate));
        Assert.AreSequenceEqual(["p1", "n1"], pulled.Changes.Select(c => c.Document.Id).ToList());
    }

    [TestMethod(DisplayName = "A3: a transient database error in any application hook fails the push as retryable, a lasting one rejects the operation")]
    [DynamicData(nameof(FailingHooks.All), typeof(FailingHooks))]
    public async Task FailingHook(string hook)
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var hooks = new FailingHooks(hook);
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            CanWrite = hooks.CanWrite,
            Validator = hooks.Validate,
            Readers = hooks.Readers,
            PrincipalKey = hooks.PrincipalKey,
            CanChangeReaders = hooks.CanChangeReaders,
            Rules = hooks.Rules,
        });

        await hooks.VerifyAsync(authority, () => new SqliteException("database is locked", 5));
    }

    /// <summary>Loses the answer to a commit: the transaction committed, and the caller sees a transient error.</summary>
    private sealed class LostCommit : DbTransactionInterceptor
    {
        public int Remaining { get; set; }

        public override Task TransactionCommittedAsync(System.Data.Common.DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
            Remaining-- > 0 ? throw new SqliteException("the connection was lost", 5) : Task.CompletedTask;
    }

    [TestMethod(DisplayName = "O1: when the answer to a commit is lost and the strategy runs the write again, the caller and the hints still learn what was written")]
    public async Task LostCommitAnswerIsSettled()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var lost = new LostCommit();
        var options = new DbContextOptionsBuilder<BsyncTablesDb>()
            .UseSqlite(file.ConnectionString, sqlite => sqlite.ExecutionStrategy(dependencies => new RetryingStrategy(dependencies)))
            .AddInterceptors(lost).Options;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
            Readers = _ => ["alice"],
            PrincipalKey = _ => "alice",
        });
        var commits = new List<BsyncAuthorityCommit>();
        authority.Committed += commits.Add;

        lost.Remaining = 1;
        var pushed = (await authority.PushAsync(Team, Write("o1", "n1"))).Outcomes.Single();
        lost.Remaining = 1;
        var published = await authority.UpsertAsync("team", NoteOf("n2"));
        var resent = (await authority.PushAsync(Team, Write("o1", "n1"))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, 1L, false), (pushed.Kind, pushed.Version, pushed.IsDuplicate));
        Assert.AreEqual(1, published.Written);
        Assert.AreEqual(2L, await authority.GetHighestVersionAsync("team"));
        Assert.HasCount(2, commits);
        Assert.AreSequenceEqual(["n1"], commits[0].Ids.ToList());
        Assert.AreSequenceEqual(["alice"], commits[0].Principals!.ToList());
    }

    [TestMethod(DisplayName = "O1: a write uses one context, and a retried one a new context for each retry")]
    [DataRow(0, 1)]
    [DataRow(2, 3)]
    public async Task ContextsOfAWrite(int failures, int expected)
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var fault = new FailingInsert(null);
        var options = new DbContextOptionsBuilder<BsyncTablesDb>()
            .UseSqlite(file.ConnectionString, sqlite => sqlite.ExecutionStrategy(dependencies => new RetryingStrategy(dependencies)))
            .AddInterceptors(fault).Options;
        var created = 0;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () =>
            {
                created++;
                return new BsyncTablesDb(options);
            },
            DocumentType = NoteJsonContext.Default.Note,
        });
        await authority.UpsertAsync("team", NoteOf("p1"));
        (fault.Error, fault.Remaining) = (new SqliteException("database is locked", 5), failures);

        created = 0;
        await authority.PushAsync(Team, Write("o1", "n1"));

        Assert.AreEqual(expected, created);
    }

    [TestMethod(DisplayName = "O1: a context with a retrying strategy writes in a caller's transaction")]
    public async Task RetryingStrategyInACallersTransaction()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var options = new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlite(file.ConnectionString, sqlite => sqlite.ExecutionStrategy(dependencies => new RetryingStrategy(dependencies))).Options;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
        });
        await using var connection = new SqliteConnection(file.ConnectionString);
        await connection.OpenAsync();
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await authority.PushAsync(Team, Write("o1", "n1"), transaction);
            await transaction.CommitAsync();
        }

        Assert.IsNotNull(await authority.GetAsync(Team, "n1"));
    }

    [TestMethod(DisplayName = "O1: an operation rejected in a write that is retried counts as one failure")]
    public async Task RetriedRejectionIsCountedOnce()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var fault = new FailingInsert(null);
        var options = new DbContextOptionsBuilder<BsyncTablesDb>()
            .UseSqlite(file.ConnectionString, sqlite => sqlite.ExecutionStrategy(dependencies => new RetryingStrategy(dependencies)))
            .AddInterceptors(fault).Options;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
            Validator = (_, _, _) => throw new InvalidOperationException("a bug"),
        });
        await authority.UpsertAsync("team", NoteOf("p1"));

        // The counter has no tag of its own to tell concurrent tests apart; its measurements arrive in this async flow.
        var here = new AsyncLocal<bool>();
        var counted = 0;
        using var listener = new System.Diagnostics.Metrics.MeterListener
        {
            InstrumentPublished = static (instrument, l) =>
            {
                if (instrument.Name == "bsync.authority.operation_failures")
                {
                    l.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, value, _, _) => counted += here.Value ? (int)value : 0);
        listener.Start();
        here.Value = true;
        (fault.Error, fault.Remaining) = (new SqliteException("database is locked", 5), 2);

        var outcome = (await authority.PushAsync(Team, Write("o1", "n1"))).Outcomes.Single();
        await authority.PushAsync(Team, Write("o1", "n1"));

        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, 0), (outcome.Kind, fault.Remaining));
        Assert.AreEqual(1, counted);
    }

    [TestMethod(DisplayName = "O2: a database that cannot be opened when the authority starts fails as itself, not as one without the Bsync tables")]
    public async Task UnreachableDatabaseAtStart()
    {
        using var file = new EntityFrameworkSqliteFile();
        var options = new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlite($"{file.ConnectionString};Mode=ReadWrite").Options;

        var error = await Assert.ThrowsExactlyAsync<SqliteException>(() => BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
        }));

        Assert.AreEqual(14, error.SqliteErrorCode); // SQLITE_CANTOPEN
    }

    [TestMethod(DisplayName = "O1: a push that finds the SQLite database locked for longer than its timeout is answered unavailable, and works once it is free")]
    public async Task LockedDatabaseIsUnavailable()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var options = new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlite($"{file.ConnectionString};Default Timeout=1;Pooling=False").Options;
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => new BsyncTablesDb(options),
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
        });
        await using var connection = new SqliteConnection(file.ConnectionString);
        await connection.OpenAsync();
        BsyncTransportException error;
        await using (await connection.BeginTransactionAsync())
        {
            error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => authority.PushAsync(Team, Write("o1", "n1")));
        }

        var pushed = (await authority.PushAsync(Team, Write("o1", "n1"))).Outcomes.Single();

        Assert.AreEqual((BsyncErrorCodes.Unavailable, true), (error.ErrorCode, error.IsTransient));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Kind);
    }

    [TestMethod(DisplayName = "Feed ids are 64-bit: a feed whose id is above 2^31 is created, written, read and listed")]
    public async Task FeedIdsAboveIntRange()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        await using (var db = file.Create())
        {
            // SQLite gives the next feed the highest id plus one.
            await db.Database.ExecuteSqlRawAsync("INSERT INTO bs_feeds (feed_id, collection, collection_key, scope, scope_key, sequence, purged_through) VALUES (3000000000, 'other', X'006F0074006800650072', 'x', X'0078', 0, 0)");
        }

        await using var authority = await CreateAsync(file);
        var write = Write("o1", "n1");
        var pushed = (await authority.PushAsync(Team, write)).Outcomes.Single();
        var replay = (await authority.PushAsync(Team, write)).Outcomes.Single();
        await authority.UpsertAsync("team", NoteOf("p1"));
        var pulled = await authority.PullAsync(Team, new BsyncPullRequest(BsyncCheckpoint.Start, 10));
        await using var check = file.Create();

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Kind);
        Assert.IsTrue(replay.IsDuplicate);
        Assert.AreSequenceEqual(["n1", "p1"], pulled.Changes.Select(c => c.Document.Id));
        Assert.AreEqual(3_000_000_001L, (await check.Set<BsyncFeedRow>().SingleAsync(f => f.Collection == "notes")).FeedId);
        Assert.AreEqual(3_000_000_001L, (await check.Set<BsyncDocumentRow>().FirstAsync()).FeedId);
    }

    [TestMethod(DisplayName = "O1: direct reads page in ordinal id order whatever the collation")]
    public async Task ListPagesInOrdinalOrder()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        await using var authority = await CreateAsync(file);
        string[] ids = ["b", "B", "a", "Z", "é", "Ａ", "\U0001F600", "a-1", "A"];
        await authority.ReplaceScopeAsync("team", ids.Select(id => NoteOf(id)));

        var listed = new List<string>();
        string? after = null;
        while (await authority.ListAsync(Team, 2, after) is [_, ..] page)
        {
            listed.AddRange(page.Select(d => d.Document.Id));
            after = page[^1].Document.Id;
        }

        Assert.AreSequenceEqual(ids.Order(StringComparer.Ordinal).ToList(), listed);
        Assert.AreEqual("Z", (await authority.GetAsync(Team, "Z"))?.Document.Id);
    }

    [TestMethod(DisplayName = "O1: a direct read whose rows are all filtered out reads on, so an empty page means the end")]
    public async Task ListReadsPastFilteredRows()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = file.Create,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            CanRead = static (_, note) => note.Title != "hidden",
        });
        await authority.ReplaceScopeAsync("team", [.. Enumerable.Range(0, 5).Select(i => NoteOf($"a{i}", "hidden")), NoteOf("b0"), NoteOf("b1"), NoteOf("b2")]);

        var listed = new List<string>();
        string? after = null;
        while (await authority.ListAsync(Team, 2, after) is [_, ..] page)
        {
            listed.AddRange(page.Select(d => d.Document.Id));
            after = page[^1].Document.Id;
        }

        Assert.AreSequenceEqual(new[] { "b0", "b1", "b2" }, listed);
    }

    [TestMethod(DisplayName = "ADR-015: a document written between a membership page's two reads makes the page read again, never answer more without advancing")]
    public async Task MembershipPageRereadsAfterAConcurrentWrite()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync(wal: true); // the concurrent write commits while the access rows are still being read
        BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb> Options(Func<BsyncTablesDb> create) => new()
        {
            CreateContext = create,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            Readers = static note => note.Body.Split(',', StringSplitOptions.RemoveEmptyEntries),
            PrincipalKey = static _ => "alice",
        };
        await using var writer = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(Options(file.Create));
        var interceptor = new ConcurrentWrite();
        await using var reader = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(Options(
            () => new BsyncTablesDb(new DbContextOptionsBuilder<BsyncTablesDb>(file.Options).AddInterceptors(interceptor).Options)));
        Note Shared(string id, string title) { var note = NoteOf(id, title); note.Body = "alice"; return note; }
        var first = (await writer.PushAsync(Team, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "a", null, Shared("a", "one"))]))).Outcomes[0].Version;
        var since = (await reader.PullAsync(Team, new BsyncPullRequest(BsyncCheckpoint.Start, 10) { Features = [BsyncFeatures.Removals] })).Checkpoint;
        var second = (await writer.PushAsync(Team, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o2", "a", first, Shared("a", "two"))]))).Outcomes[0].Version;

        interceptor.Arm(() => writer.PushAsync(Team, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o3", "a", second, Shared("a", "three"))])).GetAwaiter().GetResult());
        var page = await reader.PullAsync(Team, new BsyncPullRequest(since, 10) { Features = [BsyncFeatures.Removals] });

        Assert.IsTrue(interceptor.Fired);
        Assert.IsFalse(page.HasMore && page.Checkpoint == since, "The page reported more without advancing.");
        Assert.AreEqual("three", Assert.ContainsSingle(page.Changes).Document.Title);
    }

    // Runs one write right after the first read of the access rows, before the documents are read.
    private sealed class ConcurrentWrite : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
    {
        private Action? _write;

        public bool Fired { get; private set; }

        public void Arm(Action write) => _write = write;

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("\"bs_document_access\"", StringComparison.Ordinal) && Interlocked.Exchange(ref _write, null) is { } write)
            {
                // The reader already holds its snapshot (WAL), so the rows it returns predate the write.
                write();
                Fired = true;
            }

            return ValueTask.FromResult(result);
        }
    }

    [TestMethod(DisplayName = "P4 P5: retention deletes in statements of at most 1,000 rows and still removes everything")]
    public async Task RetentionDeletesInBatches()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        await EntityFrameworkRetentionBatches.VerifyAsync(interceptors => new BsyncTablesDb(new DbContextOptionsBuilder<BsyncTablesDb>(file.Options).AddInterceptors(interceptors).Options));
    }

    [TestMethod(DisplayName = "O1: head samples, age-based receipt purging, feed states and the retention lease work on the EF tables")]
    public async Task DurableRetentionState()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        await using var authority = await CreateAsync(file);
        var t0 = DateTimeOffset.UtcNow.AddHours(-2);
        var t1 = t0.AddHours(1);
        await authority.PushAsync(Team, new BsyncPushRequest<Note>([new("o1", "n1", null, NoteOf("n1")), new("o2", "n2", null, NoteOf("n2"))]));
        await authority.RecordHeadsAsync(t0);
        await authority.PushAsync(Team, Write("o3", "n3"));
        await authority.RecordHeadsAsync(t1);
        await authority.RecordHeadsAsync(t1);

        var atT0 = await authority.GetHeadsAtAsync(t0);
        var atT1 = await authority.GetHeadsAtAsync(t1.AddMinutes(1));
        var states = await authority.GetFeedStatesAsync();
        await authority.PruneHeadSamplesAsync(t1);
        var prunedT0 = await authority.GetHeadsAtAsync(t0);
        var prunedT1 = await authority.GetHeadsAtAsync(t1);

        var lease = await authority.TryAcquireRetentionLeaseAsync();
        var second = await authority.TryAcquireRetentionLeaseAsync();
        await lease!.DisposeAsync();
        var third = await authority.TryAcquireRetentionLeaseAsync();
        await third!.DisposeAsync();
        var purged = await authority.PurgeReceiptsOlderThanAsync(DateTimeOffset.UtcNow.AddMinutes(1));

        Assert.AreEqual(2L, atT0["team"]);
        Assert.AreEqual(3L, atT1["team"]);
        Assert.AreEqual(new BsyncFeedState("team", 3, 0, 3, 0, 0), states.Single());
        Assert.IsEmpty(prunedT0);
        Assert.AreEqual(3L, prunedT1["team"]);
        Assert.IsNull(second);
        Assert.AreEqual(3, purged);
    }

    [TestMethod(DisplayName = "O1: UseEntityFrameworkCore serves collections from a pooled context factory, and a caller's transaction leaves pooled contexts on their own connection")]
    public async Task RegistersOnThePooledFactory()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPooledDbContextFactory<BsyncTablesDb>(options => options.UseSqlite(file.ConnectionString), poolSize: 1);
        BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>? configured = null;
        services.AddBitBsyncServerServices(bsync => bsync
            .UseEntityFrameworkCore<BsyncTablesDb>(configure: options =>
                configured = (BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>)options with { CommitPollInterval = TimeSpan.FromSeconds(1) })
            .AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var provider = services.BuildServiceProvider();
        var authority = provider.GetRequiredService<IBsyncAuthority<Note>>();
        var publisher = (IBsyncPublisher<Note>)authority;
        Assert.IsNotNull(configured?.Logger, "The authority logs to the container's logger.");
        Assert.AreEqual(("notes", TimeSpan.FromSeconds(1)), (configured.Collection, configured.CommitPollInterval));

        await using (var connection = new SqliteConnection(file.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await publisher.UpsertAsync("team", NoteOf("in-transaction"), transaction);
            await transaction.CommitAsync();
        }

        // The pool holds one context: every call below reuses the one that was moved to the closed connection above.
        for (var i = 0; i < 3; i++)
        {
            await publisher.UpsertAsync("team", NoteOf($"own-{i}"));
        }

        var pulled = await authority.PullAsync(Team, new BsyncPullRequest(BsyncCheckpoint.Start, 10));

        Assert.IsInstanceOfType<BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>>(authority);
        Assert.AreSequenceEqual(["in-transaction", "own-0", "own-1", "own-2"], pulled.Changes.Select(c => c.Document.Id).ToList());

        // Moved back, the context owns its connection again, so returning it to the pool closed that connection.
        await using var pooled = await provider.GetRequiredService<IDbContextFactory<BsyncTablesDb>>().CreateDbContextAsync();
        Assert.AreEqual(ConnectionState.Closed, pooled.Database.GetDbConnection().State);
    }
}
