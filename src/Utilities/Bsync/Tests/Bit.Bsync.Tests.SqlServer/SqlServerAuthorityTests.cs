using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>SQL Server-specific behaviour: concurrency across instances, delayed commits, durability, restore, hints, schema.</summary>
[TestClass]
public sealed class SqlServerAuthorityTests
{
    private SqlServerDatabase _database = null!;

    [TestInitialize]

    public async Task InitializeAsync() => _database = await SqlServerDatabase.CreateAsync();

    [TestCleanup]

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static Note Stamped(string id, string title = "") =>
        new() { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };

    private static TestReplica Replica(IBsyncAuthority<Note> authority, string node, IBsyncConflictHandler<Note>? handler = null, BsyncCallContext? context = null, BsyncOptions<Note>? options = null) =>
        new(InMemorySyncServerRef.Create(), node, handler, options, BsyncSystemPhysicalClock.Instance, transport: _ => new BsyncInProcessTransport<Note>(authority, context));

    [TestMethod(DisplayName = "D3: UseSqlServer gives the authority the container's logger; configure changes single options with a with expression, and printing the options shows no connection string")]
    public async Task UseSqlServerPassesTheLogger()
    {
        BsyncSqlServerSyncAuthorityOptions<Note>? configured = null;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServerServices(bsync => bsync
            .UseSqlServer(_database.ConnectionString, configure: options => configured = (BsyncSqlServerSyncAuthorityOptions<Note>)options with { CommitPollInterval = TimeSpan.Zero })
            .AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var provider = services.BuildServiceProvider();

        await ((IBsyncPublisher<Note>)provider.GetRequiredService<IBsyncAuthority<Note>>()).UpsertAsync("tenant", Stamped("n1"));

        Assert.IsNotNull(configured?.Logger);
        Assert.AreEqual(("notes", TimeSpan.Zero), (configured.Collection, configured.CommitPollInterval));
        Assert.AreEqual("BsyncSqlServerSyncAuthorityOptions { Collection = notes, Schema = bsync }", configured.ToString());
    }

    [TestMethod(DisplayName = "H: replica acknowledgements are stored per replica in order; a repeated checkpoint is stored once")]
    public async Task ReplicaAudit()
    {
        var audit = new BsyncSqlServerReplicaAudit(_database.ConnectionString);
        var at = new DateTimeOffset(2026, 10, 6, 9, 0, 0, TimeSpan.FromHours(2));
        await audit.RecordAsync(new BsyncReplicaAcknowledgement("tablet-7", "alice", "notes", "tenant-a", "cp:1", at));
        await audit.RecordAsync(new BsyncReplicaAcknowledgement("tablet-7", "alice", "notes", "tenant-a", "cp:1", at.AddMinutes(1)));
        await audit.RecordAsync(new BsyncReplicaAcknowledgement("tablet-7", null, "tasks", "tenant-a", "cp:1", at.AddMinutes(2)));
        await audit.RecordAsync(new BsyncReplicaAcknowledgement("tablet-7", "alice", "notes", "tenant-a", "cp:9", at.AddMinutes(3)));
        await audit.RecordAsync(new BsyncReplicaAcknowledgement("phone-2", "bob", "notes", "tenant-a", "cp:9", at.AddMinutes(4)));

        var tablet = await new BsyncSqlServerReplicaAudit(_database.ConnectionString).GetAsync("tablet-7");

        Assert.AreSequenceEqual(
            [("notes", "cp:1", (string?)"alice", at), ("tasks", "cp:1", null, at.AddMinutes(2)), ("notes", "cp:9", "alice", at.AddMinutes(3))],
            tablet.Select(a => (a.Collection, a.Checkpoint, a.Account, a.At)));
        Assert.ContainsSingle(await audit.GetAsync("phone-2"));

        // Replica ids come from clients: acknowledgements older than a horizon are purged.
        Assert.AreEqual(2, await audit.PurgeAsync(at.AddMinutes(3)));
        Assert.AreSequenceEqual(["cp:9"], (await audit.GetAsync("tablet-7")).Select(a => a.Checkpoint));
        Assert.ContainsSingle(await audit.GetAsync("phone-2"));
    }

    [TestMethod(DisplayName = "H: the replica audit purges by an age index in statements of at most 1,000 rows, one purge at a time; a table created without the index gets it")]
    public async Task ReplicaAuditPurgesInBatches()
    {
        // The table as an earlier version created it: no index on acknowledged_at.
        await _database.ExecuteAsync(
            """
            CREATE SCHEMA audit;
            """);
        await _database.ExecuteAsync(
            """
            CREATE TABLE audit.replica_acknowledgements (
                id bigint IDENTITY(1, 1) NOT NULL CONSTRAINT [PK_replica_acknowledgements] PRIMARY KEY,
                replica nvarchar(256) NOT NULL, account nvarchar(256) NULL, collection nvarchar(256) NOT NULL, scope nvarchar(256) NOT NULL,
                [checkpoint] nvarchar(1024) NOT NULL, acknowledged_at datetimeoffset NOT NULL);
            CREATE INDEX [IX_replica_acknowledgements_replica] ON audit.replica_acknowledgements (replica, collection, scope, id);
            INSERT INTO audit.replica_acknowledgements (replica, collection, scope, [checkpoint], acknowledged_at)
            SELECT TOP (2600) CONCAT('r', ROW_NUMBER() OVER (ORDER BY (SELECT NULL))), 'notes', 'default', 'cp',
                CASE WHEN ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) <= 2500 THEN '2026-01-01T00:00:00+00:00' ELSE '2026-06-01T00:00:00+00:00' END
            FROM sys.all_columns a CROSS JOIN sys.all_columns b;
            CREATE TABLE dbo.audit_delete_log ([rows] int NOT NULL);
            """);
        await _database.ExecuteAsync("CREATE TRIGGER audit.log_purge ON audit.replica_acknowledgements AFTER DELETE AS SET NOCOUNT ON; INSERT INTO dbo.audit_delete_log SELECT count(*) FROM deleted");
        var audit = new BsyncSqlServerReplicaAudit(_database.ConnectionString, "audit");
        var cutoff = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

        // Another instance's purge holds the lock: this one leaves the rows to it.
        await using (var other = await _database.OpenAsync())
        {
            await using var hold = new Microsoft.Data.SqlClient.SqlCommand("EXEC sp_getapplock @Resource = N'bsync-replica-audit-purge-audit', @LockMode = 'Exclusive', @LockOwner = 'Session'", other);
            await hold.ExecuteNonQueryAsync();
            Assert.AreEqual(0, await audit.PurgeAsync(cutoff));
        }

        Assert.AreEqual(2500, await audit.PurgeAsync(cutoff));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM sys.indexes WHERE object_id = OBJECT_ID('audit.replica_acknowledgements') AND name = 'IX_replica_acknowledgements_acknowledged_at'"));
        Assert.AreEqual(2500, await _database.ScalarAsync("SELECT ISNULL(SUM([rows]), 0) FROM dbo.audit_delete_log"));
        Assert.IsLessThanOrEqualTo(1000L, await _database.ScalarAsync("SELECT MAX([rows]) FROM dbo.audit_delete_log"));
        Assert.AreEqual(100, await _database.ScalarAsync("SELECT COUNT(*) FROM audit.replica_acknowledgements"));
    }

    [TestMethod(DisplayName = "D5 F18: the retention service reads every feed's head and purges each scope by age")]
    public async Task RetentionPurgesEachScope()
    {
        await using var authority = await _database.AuthorityAsync();
        var tenant = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "u")], "test")), "tenant-a");
        // Receipts are aged by the database's clock (P5), so the test's time starts at the real time.
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow);
        var retention = new BsyncRetention(new BsyncRetentionOptions { MaxOfflineHorizon = TimeSpan.FromDays(45), TimeProvider = time }, [authority]);
        foreach (var context in new[] { BsyncCallContext.Anonymous, tenant })
        {
            var writer = Replica(authority, $"w-{context.Scope}", context: context);
            await writer.Engine.WriteAsync(Stamped("gone"));
            await writer.Engine.SyncAsync();
            await writer.Engine.DeleteAsync("gone");
            await writer.Engine.SyncAsync();
        }

        var heads = await authority.GetFeedHeadsAsync();
        var first = await retention.RunOnceAsync();
        time.Advance(TimeSpan.FromDays(44));
        var early = await retention.RunOnceAsync();
        time.Advance(TimeSpan.FromDays(2));
        var late = await retention.RunOnceAsync();

        Assert.AreSequenceEqual(["default", "tenant-a"], heads.Keys.Order());
        AssertEx.All(heads.Values, head => Assert.AreEqual(2, head));
        Assert.AreEqual((0, 0), first);
        Assert.AreEqual((0, 0), early);
        Assert.AreEqual((2, 4), late); // one tombstone and two receipts per scope
        var pull = await authority.PullAsync(tenant, new BsyncPullRequest(BsyncCheckpoint.Start, 10));
        Assert.IsEmpty(pull.Changes);
        Assert.AreEqual(2, pull.RetentionHorizon);
    }

    [TestMethod(DisplayName = "T24 T30 I05 I06: concurrent writers on two instances never lose updates, and a concurrent reader never skips a version")]
    public async Task ConcurrentInstancesKeepCommittedPrefix()
    {
        await using var one = await _database.AuthorityAsync();
        await using var two = await _database.AuthorityAsync(connectionString: _database.SecondProcessConnectionString);
        var ids = Enumerable.Range(0, 5).Select(i => $"doc{i}").ToArray();
        var writers = Enumerable.Range(0, 12)
            .Select(i => Replica(i % 2 == 0 ? one : two, $"w{i}", new BsyncLastWriteWinsConflictHandler<Note>(), options: new BsyncOptions<Note> { PushBatchSize = 3 }))
            .ToList();

        // A reader pulls continuously while the writers commit; it must see versions in increasing order, never skipping one.
        var seen = new List<long>();
        using var stop = new CancellationTokenSource();
        var reader = Task.Run(async () =>
        {
            var checkpoint = BsyncCheckpoint.Start;
            while (true)
            {
                // Read the flag before pulling: the last drain must start after every write committed.
                var stopping = stop.IsCancellationRequested;
                var page = await two.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(checkpoint, 7));
                seen.AddRange(page.Changes.Select(c => c.Version));
                checkpoint = page.Checkpoint;
                if (!page.HasMore)
                {
                    if (stopping)
                    {
                        return;
                    }

                    await Task.Delay(5);
                }
            }
        });

        await Task.WhenAll(writers.Select((writer, w) => Task.Run(async () =>
        {
            var random = new Random(w);
            for (var step = 0; step < 25; step++)
            {
                await writer.Engine.WriteAsync(new Note { Id = ids[random.Next(ids.Length)], Title = $"w{w}-s{step}" });
                if (random.Next(3) == 0)
                {
                    await writer.Engine.SyncAsync();
                }
            }
        })));

        for (var round = 0; round < 10 && (await Task.WhenAll(writers.Select(w => w.Engine.SyncAsync()))).Any(r => !r.IsComplete || r.Pushed > 0 || r.Conflicts > 0); round++)
        {
        }

        await Task.WhenAll(writers.Select(w => w.Engine.SyncAsync()));
        stop.Cancel();
        await reader;

        var highest = await one.GetHighestVersionAsync("default");
        Assert.IsTrue(seen.SequenceEqual(seen.Order()), "versions arrived out of order");
        var documents = await one.ListAsync(BsyncCallContext.Anonymous, 100);
        Assert.AreEqual(5, documents.Count);
        Assert.ContainsAll(documents.Select(d => d.Version).ToHashSet(), seen.ToHashSet());
        Assert.AreEqual(highest, seen.Max());

        var expected = documents.ToDictionary(d => d.Document.Id, d => $"{d.Document.Title}|{d.Document.UpdatedAt}");
        foreach (var writer in writers)
        {
            Assert.AreEqual(0, await writer.Engine.CountDirtyAsync());
            AssertEx.DictionaryEqual(expected, (await writer.Engine.QueryAsync()).ToDictionary(n => n.Id, n => $"{n.Title}|{n.UpdatedAt}"));
        }

        var sent = writers.SelectMany(w => w.Transport.PushLog).SelectMany(p => p.Operations).Select(o => o.OperationId).Distinct().Count();
        Assert.AreEqual(sent, await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts")); // every operation decided exactly once
    }

    [TestMethod(DisplayName = "T27 T28 I06: a slower transaction holding a lower version is never skipped by a reader, whether it commits or rolls back")]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [DataRow(true, true)]
    [DataRow(false, true)]
    public async Task DelayedCommitIsNeverSkipped(bool commit, bool readCommittedSnapshot)
    {
        await using var database = await SqlServerDatabase.CreateAsync(readCommittedSnapshot);
        await using var authority = await database.AuthorityAsync();
        await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("seed", "seed", null, Stamped("seed"))]));
        var afterSeed = (await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Checkpoint;

        // A slow writer (another process, say) has taken version 2 in its own transaction and not committed yet.
        await using var slow = await database.OpenAsync();
        await using var transaction = slow.BeginTransaction();
        var taken = await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("slow", "slow", null, Stamped("slow"))]), transaction);
        Assert.AreEqual(2, taken.Outcomes.Single().Version);

        var fast = authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("fast", "fast", null, Stamped("fast"))]));
        var during = authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(afterSeed, 10));
        await Task.Delay(500);
        Assert.IsFalse(fast.IsCompleted); // the faster writer waits for the feed instead of committing version 3 first
        if (readCommittedSnapshot)
        {
            Assert.IsEmpty((await during).Changes); // the reader sees the committed prefix without waiting
        }
        else
        {
            Assert.IsFalse(during.IsCompleted); // locking READ COMMITTED: the reader waits for the undecided version
        }

        if (commit)
        {
            transaction.Commit();
        }
        else
        {
            transaction.Rollback();
        }

        var accepted = (await fast).Outcomes.Single();
        Assert.AreEqual(commit ? 3 : 2, accepted.Version);
        var first = await during;
        var after = await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(first.Checkpoint, 10));
        var delivered = first.Changes.Concat(after.Changes).Select(c => c.Document.Id).ToList();
        Assert.AreSequenceEqual(commit ? ["slow", "fast"] : ["fast"], delivered);
    }

    [TestMethod(DisplayName = "D3: the authority and the replica audit open every connection through CreateConnection (Entra ID tokens, SqlCredential)")]
    public async Task ConnectionsComeFromTheFactory()
    {
        var created = 0;
        Microsoft.Data.SqlClient.SqlConnection Connect()
        {
            Interlocked.Increment(ref created);
            return new Microsoft.Data.SqlClient.SqlConnection(_database.ConnectionString);
        }

        await using var authority = await BsyncSqlServerSyncAuthority<Note>.CreateAsync(new BsyncSqlServerSyncAuthorityOptions<Note>
        {
            CreateConnection = Connect,
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            PhysicalClock = BsyncSystemPhysicalClock.Instance,
        });
        var schemaConnections = created;
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "through the factory" });
        var result = await client.Engine.SyncAsync();
        var audit = new BsyncSqlServerReplicaAudit(Connect);
        await audit.RecordAsync(new BsyncReplicaAcknowledgement("tablet-7", "alice", "notes", "tenant-a", "cp:1", DateTimeOffset.UtcNow));
        var beforeAudit = created;
        var acknowledgements = await audit.GetAsync("tablet-7");

        Assert.IsTrue(result.IsComplete);
        Assert.IsGreaterThan(0, schemaConnections, "The schema is created through the factory too.");
        Assert.IsGreaterThan(schemaConnections, beforeAudit);
        Assert.IsGreaterThan(beforeAudit, created);
        Assert.ContainsSingle(acknowledgements);
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM bsync.documents"));
    }

    [TestMethod(DisplayName = "D3: an authority needs exactly one of ConnectionString and CreateConnection")]
    public async Task ExactlyOneConnectionSource()
    {
        Task Create(string? connectionString, Func<Microsoft.Data.SqlClient.SqlConnection>? factory) =>
            BsyncSqlServerSyncAuthority<Note>.CreateAsync(new BsyncSqlServerSyncAuthorityOptions<Note>
            {
                ConnectionString = connectionString,
                CreateConnection = factory,
                DocumentType = NoteJsonContext.Default.Note,
                Collection = "notes",
            });

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Create(null, null));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Create(_database.ConnectionString, () => new Microsoft.Data.SqlClient.SqlConnection(_database.ConnectionString)));
    }

    [TestMethod(DisplayName = "T17 I01 I04: data, receipts and checkpoints survive a restart of the authority")]
    public async Task SurvivesRestart()
    {
        var first = await _database.AuthorityAsync();
        var client = Replica(first, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "durable" });
        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());
        await first.DisposeAsync();

        await using var restarted = await _database.AuthorityAsync(connectionString: _database.SecondProcessConnectionString);
        var afterRestart = new TestReplica(InMemorySyncServerRef.Create(), "c", physicalClock: BsyncSystemPhysicalClock.Instance, store: client.Store.Inner, transport: _ => new BsyncInProcessTransport<Note>(restarted));
        var result = await afterRestart.Engine.SyncAsync();
        var again = Replica(restarted, "c2");
        await again.Engine.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        Assert.IsFalse(result.ResetPerformed);
        Assert.ContainsSingle(afterRestart.Transport.PushLog.Single().Operations); // the lost response is replayed from the receipt
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts"));
        Assert.AreEqual("durable", (await again.RecordAsync("n1")).Current.Title);
    }

    [TestMethod(DisplayName = "T35 I14: after a restore, a new epoch with a version floor resets replicas and keeps their pending edits")]
    public async Task RestoreDrill()
    {
        await using var authority = await _database.AuthorityAsync();
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "before", Title = "in the backup" });
        await client.Engine.SyncAsync();
        await _database.ExecuteAsync("""
            CREATE SCHEMA restored;
            """);
        await _database.ExecuteAsync("""
            SELECT * INTO restored.feeds FROM bsync.feeds;
            SELECT * INTO restored.documents FROM bsync.documents;
            SELECT * INTO restored.receipts FROM bsync.receipts;
            """);
        await client.Engine.WriteAsync(new Note { Id = "after", Title = "lost by the restore" });
        await client.Engine.SyncAsync();
        var floor = await authority.GetHighestVersionAsync("default");
        await client.Engine.WriteAsync(new Note { Id = "pending", Title = "offline during the restore" });

        // The tables are restored from the backup; the operator starts a new epoch above everything issued.
        await _database.ExecuteAsync("""
            DELETE FROM bsync.receipts; DELETE FROM bsync.documents; DELETE FROM bsync.feeds;
            SET IDENTITY_INSERT bsync.feeds ON;
            INSERT INTO bsync.feeds (feed_id, collection_key, scope_key, collection, scope, sequence, purged_through) SELECT feed_id, collection_key, scope_key, collection, scope, sequence, purged_through FROM restored.feeds;
            SET IDENTITY_INSERT bsync.feeds OFF;
            INSERT INTO bsync.documents SELECT * FROM restored.documents;
            INSERT INTO bsync.receipts SELECT * FROM restored.receipts;
            """);
        await authority.BeginNewEpochAsync(floor);
        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreEqual(1, result.MissingAfterReset);
        Assert.IsTrue((await client.RecordAsync("after")).MissingAfterReset);
        var server = await authority.ListAsync(BsyncCallContext.Anonymous, 10);
        Assert.AreSequenceEqual(["before", "pending"], server.Select(d => d.Document.Id).Order());
        Assert.IsTrue(server.Single(d => d.Document.Id == "pending").Version > floor); // no version reused
    }

    [TestMethod(DisplayName = "T35 I14: a feed first written after a restore starts above the version floor")]
    public async Task NewFeedStartsAboveFloor()
    {
        await using var authority = await _database.AuthorityAsync();
        await authority.BeginNewEpochAsync(500);
        var tenant = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "u")], "test")), "tenant-new");

        var outcome = (await authority.PushAsync(tenant, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o1", "a", null, Stamped("a"))]))).Outcomes.Single();

        Assert.AreEqual(501, outcome.Version);
    }

    [TestMethod(DisplayName = "I13: a commit on one instance is announced to subscribers of another instance by polling")]
    public async Task HintsAcrossInstances()
    {
        await using var listening = await _database.AuthorityAsync(
            connectionString: _database.SecondProcessConnectionString,
            configure: o => new() { ConnectionString = o.ConnectionString, DocumentType = o.DocumentType, Collection = o.Collection, CommitPollInterval = TimeSpan.FromMilliseconds(100) });
        var heard = new TaskCompletionSource<BsyncAuthorityCommit>(TaskCreationOptions.RunContinuationsAsynchronously);
        listening.Committed += commit => heard.TrySetResult(commit);
        await Task.Delay(300); // let the poller read the initial heads
        await using var writing = await _database.AuthorityAsync();

        var writer = Replica(writing, "w");
        await writer.Engine.WriteAsync(new Note { Id = "n1" });
        await writer.Engine.SyncAsync();

        var commit = await heard.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.AreEqual("default", commit.Scope);
    }

    [TestMethod(DisplayName = "P3: polling reports only the feeds that changed, and a throwing subscriber starves no other")]
    public async Task PollingReportsChangedFeedsOnly()
    {
        await using var writing = await _database.AuthorityAsync();
        foreach (var scope in new[] { "quiet-1", "quiet-2", "busy" })
        {
            await writing.UpsertAsync(scope, Stamped($"seed-{scope}"));
        }

        await using var listening = await _database.AuthorityAsync(
            connectionString: _database.SecondProcessConnectionString,
            configure: o => new() { ConnectionString = o.ConnectionString, DocumentType = o.DocumentType, Collection = o.Collection, CommitPollInterval = TimeSpan.FromMilliseconds(100) });
        var heard = new System.Collections.Concurrent.ConcurrentQueue<string>();
        listening.Committed += _ => throw new InvalidOperationException("a broken subscriber");
        listening.Committed += commit => heard.Enqueue(commit.Scope);
        await Task.Delay(400); // let the poller take its first reading

        await writing.UpsertAsync("busy", Stamped("n1"));
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!heard.Contains("busy"))
        {
            Assert.IsTrue(DateTime.UtcNow < deadline, "No hint for the changed feed.");
            await Task.Delay(50);
        }

        await Task.Delay(300);
        Assert.DoesNotContain("quiet-1", heard); // unchanged feeds are not announced
        Assert.DoesNotContain("quiet-2", heard);
    }

    [TestMethod(DisplayName = "P2: a document above MaxDocumentBytes is rejected with payload-too-large; a pull page ends at MaxPageBytes with hasMore")]
    public async Task SizeLimits()
    {
        await using var authority = await _database.AuthorityAsync(configure: o => new()
        {
            ConnectionString = o.ConnectionString,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            MaxDocumentBytes = 4_000,
            MaxPageBytes = 5_000,
        });

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("o1", "big", null, Stamped("big", new string('x', 5_000))),
            new BsyncPushOperation<Note>("o2", "a", null, Stamped("a", new string('x', 3_000))),
            new BsyncPushOperation<Note>("o3", "b", null, Stamped("b", new string('x', 3_000))),
        ]))).Outcomes;
        var first = await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 100));
        var second = await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(first.Checkpoint, 100));

        Assert.AreEqual((BsyncPushOutcomeKind.Rejected, BsyncPushErrorCodes.PayloadTooLarge), (outcomes[0].Kind, outcomes[0].ErrorCode));
        Assert.AreSequenceEqual([BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Accepted], outcomes.Skip(1).Select(o => o.Kind));
        Assert.AreSequenceEqual(["a"], first.Changes.Select(c => c.Document.Id));
        Assert.IsTrue(first.HasMore);
        Assert.AreSequenceEqual(["b"], second.Changes.Select(c => c.Document.Id));
        Assert.IsFalse(second.HasMore);
    }

    [TestMethod(DisplayName = "P4 C10: retention samples live in the database, so a restarted service purges on schedule; only one instance purges at a time")]
    public async Task DurableRetention()
    {
        await using var authority = await _database.AuthorityAsync();
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow);
        BsyncRetention Service() => new(new BsyncRetentionOptions { MaxOfflineHorizon = TimeSpan.FromDays(45), TimeProvider = time }, [authority]);
        var writer = Replica(authority, "w");
        await writer.Engine.WriteAsync(Stamped("gone"));
        await writer.Engine.SyncAsync();
        await writer.Engine.DeleteAsync("gone");
        await writer.Engine.SyncAsync();

        Assert.AreEqual((0, 0), await Service().RunOnceAsync()); // records the head
        time.Advance(TimeSpan.FromDays(46));

        await using (var lease = await authority.TryAcquireRetentionLeaseAsync())
        {
            Assert.IsNotNull(lease);
            Assert.AreEqual((0, 0), await Service().RunOnceAsync()); // another instance holds the lease: nothing happens
        }

        Assert.AreEqual((1, 2), await Service().RunOnceAsync()); // a new service (a restart) still knows the old head
        Assert.AreEqual(2, (await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10))).RetentionHorizon);
    }

    [TestMethod(DisplayName = "P4 P5: retention deletes in statements of at most 1,000 rows, so a large purge never escalates to a table lock, and still removes everything")]
    public async Task RetentionDeletesInBatches()
    {
        await using var authority = await _database.AuthorityAsync(configure: o => new()
        {
            ConnectionString = o.ConnectionString,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            Readers = note => note.Body.Split(',', StringSplitOptions.RemoveEmptyEntries),
            PrincipalKey = caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value,
        });
        var alice = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test")), BsyncCallContext.Anonymous.Scope);
        const int count = 2_500;
        foreach (var deleted in new[] { false, true })
        {
            for (var start = 0; start < count; start += 1000)
            {
                var operations = Enumerable.Range(start, Math.Min(1000, count - start))
                    .Select(i => new BsyncPushOperation<Note>($"{(deleted ? "d" : "c")}{i}", $"n{i}", deleted ? i + 1 : null, new Note { Id = $"n{i}", Body = "alice,bob", Deleted = deleted, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") }))
                    .ToList();
                AssertEx.All((await authority.PushAsync(alice, new BsyncPushRequest<Note>(operations))).Outcomes, o => Assert.AreEqual(BsyncPushOutcomeKind.Accepted, o.Kind));
            }
        }

        // Each delete statement on a Bsync table logs how many rows it removed.
        await _database.ExecuteAsync("CREATE TABLE dbo.delete_log ([id] int IDENTITY, [table] sysname NOT NULL, [rows] int NOT NULL)");
        foreach (var table in new[] { "documents", "document_access", "receipts", "head_samples" })
        {
            await _database.ExecuteAsync($"CREATE TRIGGER bsync.log_{table} ON bsync.{table} AFTER DELETE AS SET NOCOUNT ON; INSERT INTO dbo.delete_log ([table], [rows]) SELECT '{table}', count(*) FROM deleted");
        }

        await _database.ExecuteAsync(
            """
            INSERT INTO bsync.head_samples (feed_id, recorded_at, version)
            SELECT f.feed_id, DATEADD(second, n.n, '2026-01-01'), n.n FROM bsync.feeds f
            CROSS JOIN (SELECT TOP (2500) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n FROM sys.all_columns a CROSS JOIN sys.all_columns b) n
            """);

        Assert.AreEqual(count, await authority.PurgeTombstonesAsync(alice.Scope, 2 * count));
        Assert.AreEqual(count, await authority.PurgeReceiptsAsync(alice.Scope, count));
        Assert.AreEqual(count, await authority.PurgeReceiptsOlderThanAsync(DateTimeOffset.UtcNow.AddMinutes(5)));
        await authority.PruneHeadSamplesAsync(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));

        foreach (var (table, removed) in new[] { ("documents", count), ("document_access", 2 * count), ("receipts", 2 * count), ("head_samples", count - 1) })
        {
            Assert.AreEqual(removed, await _database.ScalarAsync($"SELECT ISNULL(SUM([rows]), 0) FROM dbo.delete_log WHERE [table] = '{table}'"), table);
            Assert.IsLessThanOrEqualTo(1000L, await _database.ScalarAsync($"SELECT ISNULL(MAX([rows]), 0) FROM dbo.delete_log WHERE [table] = '{table}'"), table);
        }

        // The access rows are compacted once, after every tombstone batch, not again with each of them.
        Assert.IsLessThan(
            await _database.ScalarAsync("SELECT MIN([id]) FROM dbo.delete_log WHERE [table] = 'document_access'"),
            await _database.ScalarAsync("SELECT MAX([id]) FROM dbo.delete_log WHERE [table] = 'documents'"));
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT count(*) FROM bsync.documents") + await _database.ScalarAsync("SELECT count(*) FROM bsync.document_access") + await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts"));
        Assert.AreEqual(2 * count, (await authority.PullAsync(alice, new BsyncPullRequest(BsyncCheckpoint.Start, 10))).RetentionHorizon);
    }

    [TestMethod(DisplayName = "P5: an accepted receipt keeps no copy of a document stored as submitted; the replay still returns it")]
    public async Task AcceptedReceiptKeepsNoDocumentCopy()
    {
        await using var authority = await _database.AuthorityAsync();
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, Stamped("n1", "plain"));

        await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
        var replay = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();

        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts WHERE document IS NULL"));
        Assert.IsTrue(replay.IsDuplicate);
        Assert.AreEqual("plain", replay.Document!.Title);
    }

    [TestMethod(DisplayName = "O1: a push records its lock wait, and a pull how far it left the caller behind the feed head")]
    public async Task AuthorityMetricsAreRecorded()
    {
        var waits = new System.Collections.Concurrent.ConcurrentQueue<double>();
        var behind = new System.Collections.Concurrent.ConcurrentQueue<long>();
        using var listener = new System.Diagnostics.Metrics.MeterListener();
        listener.InstrumentPublished = (instrument, meters) =>
        {
            if (instrument.Meter.Name == "Bsync" && instrument.Name is "bsync.authority.push.lock_wait" or "bsync.authority.pull.versions_behind")
            {
                meters.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((_, value, _, _) => waits.Enqueue(value));
        listener.SetMeasurementEventCallback<long>((_, value, _, _) => behind.Enqueue(value));
        listener.Start();
        await using var authority = await _database.AuthorityAsync();
        var stamp = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n");

        await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
            [.. Enumerable.Range(0, 3).Select(i => new BsyncPushOperation<Note>($"o{i}", $"n{i}", null, new Note { Id = $"n{i}", UpdatedAt = stamp }))]));
        await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 1));

        Assert.IsNotEmpty(waits);
        Assert.Contains(2L, behind); // one of three versions pulled
    }

    [TestMethod(DisplayName = "O2: feed states report the head, horizon and kept receipts of every scope")]
    public async Task FeedStates()
    {
        await using var authority = await _database.AuthorityAsync();
        var stamp = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n");
        var operations = 0;
        Task Push(string scope, string id, long? baseVersion) => authority.PushAsync(
            new BsyncCallContext(new System.Security.Claims.ClaimsPrincipal(), scope),
            new BsyncPushRequest<Note>([new BsyncPushOperation<Note>($"op-{++operations}", id, baseVersion, new Note { Id = id, UpdatedAt = stamp })]));
        await Push("team-1", "a", null);
        await Push("team-1", "a", null); // a second create of the same id (another operation) conflicts
        await Push("team-2", "b", null);

        var states = (await ((IBsyncAdministration)authority).GetFeedStatesAsync()).ToDictionary(s => s.Scope);

        Assert.AreEqual((1L, 1L, 1L, 0L), (states["team-1"].Head, states["team-1"].Accepted, states["team-1"].Conflicts, states["team-1"].Rejections));
        Assert.AreEqual((1L, 0L), (states["team-2"].Head, states["team-2"].PurgedThrough));
    }

    [TestMethod(DisplayName = "I17: a database with a newer schema is refused and left untouched")]
    public async Task NewerSchemaRefused()
    {
        await using (await _database.AuthorityAsync())
        {
        }

        await _database.ExecuteAsync("UPDATE bsync.meta SET value = '99' WHERE [key] = 'schema_version'");

        var error = await Assert.ThrowsExactlyAsync<BsyncSqlServerSchemaException>(() => _database.AuthorityAsync());
        Assert.Contains("99", error.Message);
        Assert.AreEqual(99, await _database.ScalarAsync("SELECT CAST(value AS int) FROM bsync.meta WHERE [key] = 'schema_version'"));
    }

    [TestMethod(DisplayName = "I17: several processes creating the schema at once create it once")]
    public async Task ConcurrentSchemaCreation()
    {
        var authorities = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => _database.AuthorityAsync(collection: $"c{i}")));

        Assert.ContainsSingle(authorities.Select(a => a.Epoch).Distinct());
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM sys.tables WHERE name = 'documents' AND SCHEMA_NAME(schema_id) = 'bsync'"));
    }

    [TestMethod(DisplayName = "I08: a database outage is reported as an error and nothing is half-committed")]
    public async Task OutageCommitsNothing()
    {
        await using var authority = await _database.AuthorityAsync();
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1" });
        await _database.ExecuteAsync("EXEC sp_rename 'bsync.receipts', 'receipts_away'");

        var failure = await Assert.ThrowsAsync<Exception>(() => client.Engine.SyncAsync());
        await _database.ExecuteAsync("EXEC sp_rename 'bsync.receipts_away', 'receipts'");
        var result = await client.Engine.SyncAsync();

        Assert.IsNotNull(failure);
        Assert.IsTrue(result.IsComplete);
        Assert.ContainsSingle(await authority.ListAsync(BsyncCallContext.Anonymous, 10));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts"));
    }

    [TestMethod(DisplayName = "I05 I19: a dependency group is applied all-or-nothing and its rolled-back version is not skipped")]
    public async Task GroupsAreAtomic()
    {
        await using var authority = await _database.AuthorityAsync();
        await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("seed", "taken", null, Stamped("taken", "exists"))]));

        var aborted = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("g1", "fresh", null, Stamped("fresh", "x")) { Group = "grp", GroupSize = 2 },
            new BsyncPushOperation<Note>("g2", "taken", null, Stamped("taken", "y")) { Group = "grp", GroupSize = 2 },
        ]))).Outcomes;

        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, BsyncPushErrorCodes.GroupAborted), (aborted[0].Kind, aborted[0].ErrorCode));
        Assert.AreEqual(BsyncPushOutcomeKind.Conflict, aborted[1].Kind);
        Assert.IsNull(await authority.GetAsync(BsyncCallContext.Anonymous, "fresh"));
        Assert.AreEqual(2, await _database.ScalarAsync("SELECT count(*) FROM bsync.receipts"));
        Assert.AreEqual(1, await authority.GetHighestVersionAsync("default"));
    }

    [TestMethod(DisplayName = "I07: ids that differ only by trailing spaces or case are different documents")]
    public async Task IdsCompareExactly()
    {
        await using var authority = await _database.AuthorityAsync();

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("o1", "a", null, Stamped("a", "1")),
            new BsyncPushOperation<Note>("o2", "a ", null, Stamped("a ", "2")),
            new BsyncPushOperation<Note>("o3", "A", null, Stamped("A", "3")),
        ]))).Outcomes;

        AssertEx.All(outcomes, o => Assert.AreEqual(BsyncPushOutcomeKind.Accepted, o.Kind));
        Assert.AreSequenceEqual(["A", "a", "a "], (await authority.ListAsync(BsyncCallContext.Anonymous, 10)).Select(d => d.Document.Id));
        Assert.AreEqual("2", (await authority.GetAsync(BsyncCallContext.Anonymous, "a "))!.Document.Title);
    }
}
