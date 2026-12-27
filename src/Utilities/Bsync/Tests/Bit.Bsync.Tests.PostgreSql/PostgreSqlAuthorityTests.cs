using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>PostgreSQL-specific behaviour: concurrency across instances, durability, restore, retention, scopes, hints, schema.</summary>
[TestClass]
public sealed class PostgreSqlAuthorityTests
{
    private PostgresDatabase _database = null!;

    [TestInitialize]

    public async Task InitializeAsync() => _database = await PostgresDatabase.CreateAsync();

    [TestCleanup]

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static BsyncCallContext As(string scope, string user = "u") =>
        new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "test")), scope);

    private static TestReplica Replica(IBsyncAuthority<Note> authority, string node, IBsyncConflictHandler<Note>? handler = null, BsyncCallContext? context = null, BsyncOptions<Note>? options = null) =>
        new(InMemorySyncServerRef.Create(), node, handler, options, BsyncSystemPhysicalClock.Instance, transport: _ => new BsyncInProcessTransport<Note>(authority, context));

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
            await writer.Engine.WriteAsync(new Note { Id = "gone", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") });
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
        Assert.AreEqual(2, (await authority.PullAsync(tenant, new BsyncPullRequest(BsyncCheckpoint.Start, 10))).RetentionHorizon);
    }

    [TestMethod(DisplayName = "T24 I05 I06: concurrent writers on two instances never lose updates, and a concurrent reader never skips a version")]
    public async Task ConcurrentInstancesKeepCommittedPrefix()
    {
        await using var second = _database.NewDataSource();
        var one = await _database.AuthorityAsync();
        var two = await _database.AuthorityAsync(source: second);
        var ids = Enumerable.Range(0, 5).Select(i => $"doc{i}").ToArray();
        var writers = Enumerable.Range(0, 12)
            .Select(i => Replica(i % 2 == 0 ? one : two, $"w{i}", new BsyncLastWriteWinsConflictHandler<Note>(), options: new BsyncOptions<Note> { PushBatchSize = 3 }))
            .ToList();

        // A reader pulls continuously while the writers commit; it must see every version exactly once, in order.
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

        // Every version of the feed was delivered, in increasing order; the latest versions are the documents' versions.
        var highest = await one.GetHighestVersionAsync("default");
        Assert.IsTrue(seen.SequenceEqual(seen.Order()), "versions arrived out of order");
        var documents = await one.ListAsync(BsyncCallContext.Anonymous, 100);
        Assert.AreEqual(5, documents.Count);
        Assert.ContainsAll(documents.Select(d => d.Version).ToHashSet(), seen.ToHashSet());
        Assert.AreEqual(highest, seen.Max());

        // Last-writer-wins over authoring time, whichever instance each writer used, and every replica converged.
        var expected = documents.ToDictionary(d => d.Document.Id, d => $"{d.Document.Title}|{d.Document.UpdatedAt}");
        foreach (var writer in writers)
        {
            Assert.AreEqual(0, await writer.Engine.CountDirtyAsync());
            AssertEx.DictionaryEqual(expected, (await writer.Engine.QueryAsync()).ToDictionary(n => n.Id, n => $"{n.Title}|{n.UpdatedAt}"));
        }

        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var receipts = new NpgsqlCommand("SELECT count(*) FROM bs_receipts", connection);
        var sent = writers.SelectMany(w => w.Transport.PushLog).SelectMany(p => p.Operations).Select(o => o.OperationId).Distinct().Count();
        Assert.AreEqual((long)sent, (long)(await receipts.ExecuteScalarAsync())!); // every operation decided exactly once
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

        await using var fresh = _database.NewDataSource();
        var restarted = await _database.AuthorityAsync(source: fresh);
        var again = Replica(restarted, "c2");
        var afterRestart = new TestReplica(InMemorySyncServerRef.Create(), "c", physicalClock: BsyncSystemPhysicalClock.Instance, store: client.Store.Inner, transport: _ => new BsyncInProcessTransport<Note>(restarted));
        var result = await afterRestart.Engine.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        Assert.IsFalse(result.ResetPerformed);
        Assert.ContainsSingle(afterRestart.Transport.PushLog.Single().Operations); // the lost response is replayed from the receipt
        await again.Engine.SyncAsync();
        Assert.AreEqual("durable", (await again.RecordAsync("n1")).Current.Title);
    }

    [TestMethod(DisplayName = "T35 I14: after a restore, a new epoch with a version floor resets replicas and keeps their pending edits")]
    public async Task RestoreDrill()
    {
        var authority = await _database.AuthorityAsync();
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "before", Title = "in the backup" });
        await client.Engine.SyncAsync();
        await ExecuteAsync("CREATE SCHEMA backup; CREATE TABLE backup.feeds AS TABLE bs_feeds; CREATE TABLE backup.documents AS TABLE bs_documents; CREATE TABLE backup.receipts AS TABLE bs_receipts;");
        await client.Engine.WriteAsync(new Note { Id = "after", Title = "lost by the restore" });
        await client.Engine.SyncAsync();
        var floor = await authority.GetHighestVersionAsync("default");
        await client.Engine.WriteAsync(new Note { Id = "pending", Title = "offline during the restore" });

        // The database is restored from the backup; the operator starts a new epoch above everything issued.
        await ExecuteAsync("TRUNCATE bs_feeds, bs_documents, bs_receipts; INSERT INTO bs_feeds SELECT * FROM backup.feeds; INSERT INTO bs_documents SELECT * FROM backup.documents; INSERT INTO bs_receipts SELECT * FROM backup.receipts;");
        await authority.BeginNewEpochAsync(floor);
        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreEqual(1, result.MissingAfterReset);
        Assert.IsTrue((await client.RecordAsync("after")).MissingAfterReset);
        var server = await authority.ListAsync(BsyncCallContext.Anonymous, 10);
        Assert.AreSequenceEqual(["before", "pending"], server.Select(d => d.Document.Id).Order());
        Assert.IsTrue(server.Single(d => d.Document.Id == "pending").Version > floor); // no version reused
    }

    [TestMethod(DisplayName = "T32 T33 I10: purged tombstones expire old checkpoints and refuse resurrection; purged receipts never double-apply")]
    public async Task Retention()
    {
        var authority = await _database.AuthorityAsync();
        var writer = Replica(authority, "w");
        var offline = Replica(authority, "o");
        await writer.Engine.WriteAsync(new Note { Id = "gone", Title = "x" });
        await writer.Engine.WriteAsync(new Note { Id = "kept", Title = "x" });
        await writer.Engine.SyncAsync();
        await offline.Engine.SyncAsync();
        await writer.Engine.DeleteAsync("gone");
        await writer.Engine.SyncAsync();
        await offline.Engine.WriteAsync(new Note { Id = "gone", Title = "edited offline" });

        Assert.AreEqual(1, await authority.PurgeTombstonesAsync("default", await authority.GetHighestVersionAsync("default")));
        var result = await offline.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreEqual(BsyncPushErrorCodes.BaseExpired, (await offline.RecordAsync("gone")).Rejection!.ErrorCode);
        Assert.IsNull(await authority.GetAsync(BsyncCallContext.Anonymous, "gone"));
        await offline.Engine.RetryRejectedAsync("gone");
        await offline.Engine.SyncAsync();
        Assert.AreEqual("edited offline", (await authority.GetAsync(BsyncCallContext.Anonymous, "gone"))!.Document.Title); // recreated explicitly

        var accepted = await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-r", "kept", 2, new Note { Id = "kept", Title = "y", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") })]));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, accepted.Outcomes[0].Kind);
        Assert.IsTrue(await authority.PurgeReceiptsAsync("default", long.MaxValue) > 0);
        var replay = await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-r", "kept", 2, new Note { Id = "kept", Title = "y", UpdatedAt = new BsyncHlcTimestamp(1, 0, "n") })]));
        Assert.AreEqual(BsyncPushOutcomeKind.Conflict, replay.Outcomes[0].Kind);
    }

    [TestMethod(DisplayName = "I07: scopes are isolated feeds in one database; a changed scope fingerprint resets; unreadable documents are withheld")]
    public async Task Scopes()
    {
        var grants = new HashSet<string> { "open" };
        var authority = await _database.AuthorityAsync(configure: o => new BsyncPostgreSqlSyncAuthorityOptions<Note>
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            CanRead = (context, note) => context.Scope != "tenant-b" || grants.Contains(note.Id),
            ScopeFingerprint = context => string.Join(",", grants.Order()),
        });
        var a = Replica(authority, "a", context: As("tenant-a"));
        var b = Replica(authority, "b", context: As("tenant-b"));
        await a.Engine.WriteAsync(new Note { Id = "open", Title = "tenant a's" });
        await a.Engine.SyncAsync();
        await b.Engine.WriteAsync(new Note { Id = "open", Title = "tenant b's" });
        await b.Engine.WriteAsync(new Note { Id = "secret", Title = "b" });
        await b.Engine.SyncAsync();

        Assert.AreEqual("tenant a's", (await authority.GetAsync(As("tenant-a"), "open"))!.Document.Title);
        Assert.AreEqual("tenant b's", (await authority.GetAsync(As("tenant-b"), "open"))!.Document.Title);
        Assert.IsNull(await authority.GetAsync(As("tenant-b"), "secret"));
        var checkpointOfA = (await authority.PullAsync(As("tenant-a"), new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Checkpoint;
        await Assert.ThrowsExactlyAsync<BsyncResetRequiredException>(() => authority.PullAsync(As("tenant-b"), new BsyncPullRequest(checkpointOfA, 10)));

        grants.Add("secret");
        var reset = await b.Engine.SyncAsync();
        Assert.IsTrue(reset.ResetPerformed);
        Assert.IsNotNull(await authority.GetAsync(As("tenant-b"), "secret"));
    }

    [TestMethod(DisplayName = "I13: a commit on one instance is announced to subscribers of another instance")]
    public async Task HintsAcrossInstances()
    {
        await using var second = _database.NewDataSource();
        await using var listening = await _database.AuthorityAsync(source: second);
        var heard = new TaskCompletionSource<BsyncAuthorityCommit>(TaskCreationOptions.RunContinuationsAsynchronously);
        listening.Committed += commit => heard.TrySetResult(commit);
        await Task.Delay(500); // let the listener connect
        var writing = await _database.AuthorityAsync();

        await Replica(writing, "w").Engine.WriteAsync(new Note { Id = "n1" });
        await Replica(writing, "w").Engine.SyncAsync();
        var writer = Replica(writing, "w2");
        await writer.Engine.WriteAsync(new Note { Id = "n2" });
        await writer.Engine.SyncAsync();

        var commit = await heard.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.AreEqual("default", commit.Scope);
    }

    [TestMethod(DisplayName = "P7: instances on another NotifyChannel do not hear each other; CrossInstanceHints off announces only the instance's own commits")]
    public async Task NotifyChannelAndCrossInstanceHints()
    {
        BsyncPostgreSqlSyncAuthorityOptions<Note> With(BsyncPostgreSqlSyncAuthorityOptions<Note> o, string channel, bool hints) => new()
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            NotifyChannel = channel,
            CrossInstanceHints = hints,
        };

        await using var second = _database.NewDataSource();
        await using var other = await _database.AuthorityAsync(source: second, configure: o => With(o, "bsync_other", true));
        await using var silent = await _database.AuthorityAsync(source: second, configure: o => With(o, BsyncPostgreSqlSyncAuthority<Note>.Channel, false));
        var otherHeard = new TaskCompletionSource<BsyncAuthorityCommit>(TaskCreationOptions.RunContinuationsAsynchronously);
        var silentHeard = new TaskCompletionSource<BsyncAuthorityCommit>(TaskCreationOptions.RunContinuationsAsynchronously);
        other.Committed += commit => otherHeard.TrySetResult(commit);
        silent.Committed += commit => silentHeard.TrySetResult(commit);
        await Task.Delay(500); // let the listeners connect

        await using var writing = await _database.AuthorityAsync();
        var writer = Replica(writing, "w");
        await writer.Engine.WriteAsync(new Note { Id = "n1" });
        await writer.Engine.SyncAsync();
        await Task.Delay(1000);

        Assert.IsFalse(otherHeard.Task.IsCompleted, "Another channel does not hear bsync_commits.");
        Assert.IsFalse(silentHeard.Task.IsCompleted, "With CrossInstanceHints off nothing listens.");

        // The silent instance still announces its own commits to its own subscribers.
        var own = Replica(silent, "s");
        await own.Engine.WriteAsync(new Note { Id = "n2" });
        await own.Engine.SyncAsync();
        Assert.AreEqual("default", (await silentHeard.Task.WaitAsync(TimeSpan.FromSeconds(10))).Scope);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _database.AuthorityAsync(configure: o => With(o, "Bad-Channel", true)));
    }

    [TestMethod(DisplayName = "P7: disposing sends every announcement, also while an earlier batch is still being sent")]
    public async Task DisposingFinishesEveryAnnouncement()
    {
        // The authority's connections find this pg_notify before PostgreSQL's own: it holds the first scope's back until the test lets go.
        await using var holder = await _database.DataSource.OpenConnectionAsync();
        await RunAsync("""
            CREATE FUNCTION public.pg_notify(channel text, payload text) RETURNS void LANGUAGE plpgsql AS $$
            BEGIN
                IF payload LIKE '%first%' THEN PERFORM pg_advisory_xact_lock(16054); END IF;
                PERFORM pg_catalog.pg_notify(channel, payload);
            END $$
            """);
        await RunAsync("SELECT pg_advisory_lock(16054)");
        await using var listener = await _database.DataSource.OpenConnectionAsync();
        var heard = new System.Collections.Concurrent.ConcurrentQueue<string>();
        listener.Notification += (_, e) => heard.Enqueue(e.Payload);
        await using (var listen = new NpgsqlCommand("LISTEN bsync_commits", listener))
        {
            await listen.ExecuteNonQueryAsync();
        }

        await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(_database.ConnectionString) { SearchPath = "public,pg_catalog" }.ToString());
        var authority = await _database.AuthorityAsync(source: source);
        await authority.UpsertAsync("first", new Note { Id = "n1" });
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (await RunAsync("SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted") is not 1L)
        {
            Assert.IsTrue(DateTime.UtcNow < deadline, "The first batch was not sent.");
            await Task.Delay(20);
        }

        await authority.UpsertAsync("second", new Note { Id = "n2" });
        var disposing = authority.DisposeAsync().AsTask();
        await Task.Delay(1000);
        Assert.IsFalse(disposing.IsCompleted, "The first batch is still being sent.");
        await RunAsync("SELECT pg_advisory_unlock(16054)");
        await disposing.WaitAsync(TimeSpan.FromSeconds(10));
        while (heard.Count < 2)
        {
            Assert.IsTrue(await listener.WaitAsync(TimeSpan.FromSeconds(10)), "A commit was not announced.");
        }

        Assert.IsTrue(heard.Any(payload => payload.Contains("first", StringComparison.Ordinal)) && heard.Any(payload => payload.Contains("second", StringComparison.Ordinal)));

        async Task<object?> RunAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, holder);
            return await command.ExecuteScalarAsync();
        }
    }

    [TestMethod(DisplayName = "P7: a publication in a caller's transaction is announced on the same instance once it commits; a throwing subscriber stops nothing")]
    public async Task CallerTransactionPublicationHintsSameInstance()
    {
        await using var authority = await _database.AuthorityAsync();
        var heard = new System.Collections.Concurrent.ConcurrentQueue<BsyncAuthorityCommit>();
        authority.Committed += _ => throw new InvalidOperationException("a broken subscriber");
        authority.Committed += heard.Enqueue;
        await Task.Delay(500); // let the listener connect

        await using (var connection = await _database.DataSource.OpenConnectionAsync())
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await authority.UpsertAsync("tenant", new Note { Id = "p1", Title = "x" }, transaction);
            await Task.Delay(300);
            Assert.IsEmpty(heard); // not before the caller commits
            await transaction.CommitAsync();
        }

        await WaitUntilAsync(() => heard.Any(c => c.Scope == "tenant"));
        await authority.UpsertAsync("tenant", new Note { Id = "p2", Title = "y" }); // the listener survived the broken subscriber
        authority.NotifyCommitted(new BsyncAuthorityCommit("bridged", []));
        await WaitUntilAsync(() => heard.Count(c => c.Scope == "tenant") >= 2 && heard.Any(c => c.Scope == "bridged"));
    }

    [TestMethod(DisplayName = "P2: a document above MaxDocumentBytes is rejected with payload-too-large; a pull page ends at MaxPageBytes with hasMore")]
    public async Task SizeLimits()
    {
        await using var authority = await _database.AuthorityAsync(configure: o => new()
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            MaxDocumentBytes = 4_000,
            MaxPageBytes = 5_000,
        });
        Note Sized(string id, int length) => new() { Id = id, Title = new string('x', length), UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };

        var outcomes = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("o1", "big", null, Sized("big", 5_000)),
            new BsyncPushOperation<Note>("o2", "a", null, Sized("a", 3_000)),
            new BsyncPushOperation<Note>("o3", "b", null, Sized("b", 3_000)),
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
        await writer.Engine.WriteAsync(new Note { Id = "gone", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") });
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

    [TestMethod(DisplayName = "P6: a new epoch is swapped in one step and every pull reads it with its page")]
    public async Task EpochSwapsAtomically()
    {
        await using var authority = await _database.AuthorityAsync();
        await using var other = await _database.AuthorityAsync();
        var before = authority.Epoch;

        await other.BeginNewEpochAsync(10);
        Assert.AreNotEqual(before, other.Epoch);
        Assert.IsFalse(string.IsNullOrEmpty(other.Epoch));
        var page = await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10));

        Assert.AreEqual(other.Epoch, authority.Epoch); // read in the pull's own snapshot
        Assert.StartsWith(other.Epoch, page.Checkpoint.Value!);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.IsTrue(DateTime.UtcNow < deadline, "Timed out waiting for the condition.");
            await Task.Delay(50);
        }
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

    [TestMethod(DisplayName = "P4 P5: retention deletes in statements of at most 1,000 rows, each committed on its own, and still removes everything")]
    public async Task RetentionDeletesInBatches()
    {
        await using var authority = await _database.AuthorityAsync(configure: o => new()
        {
            DataSource = o.DataSource,
            DocumentType = o.DocumentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
            Readers = note => note.Body.Split(',', StringSplitOptions.RemoveEmptyEntries),
            PrincipalKey = caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value,
        });
        var alice = As(BsyncCallContext.Anonymous.Scope, "alice");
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
        await ExecuteAsync(
            """
            CREATE TABLE delete_log (id serial, tbl text NOT NULL, n int NOT NULL);
            CREATE FUNCTION log_delete() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN INSERT INTO delete_log (tbl, n) SELECT TG_TABLE_NAME, count(*) FROM old_rows; RETURN NULL; END $$;
            CREATE TRIGGER log_documents AFTER DELETE ON bs_documents REFERENCING OLD TABLE AS old_rows FOR EACH STATEMENT EXECUTE FUNCTION log_delete();
            CREATE TRIGGER log_access AFTER DELETE ON bs_document_access REFERENCING OLD TABLE AS old_rows FOR EACH STATEMENT EXECUTE FUNCTION log_delete();
            CREATE TRIGGER log_receipts AFTER DELETE ON bs_receipts REFERENCING OLD TABLE AS old_rows FOR EACH STATEMENT EXECUTE FUNCTION log_delete();
            CREATE TRIGGER log_samples AFTER DELETE ON bs_head_samples REFERENCING OLD TABLE AS old_rows FOR EACH STATEMENT EXECUTE FUNCTION log_delete();
            INSERT INTO bs_head_samples (feed_id, recorded_at, version)
            SELECT f.feed_id, timestamptz '2026-01-01 00:00:00+00' + n * interval '1 second', n FROM bs_feeds f CROSS JOIN generate_series(1, 2500) n;
            """);

        Assert.AreEqual(count, await authority.PurgeTombstonesAsync(alice.Scope, 2 * count));
        Assert.AreEqual(count, await authority.PurgeReceiptsAsync(alice.Scope, count));
        Assert.AreEqual(count, await authority.PurgeReceiptsOlderThanAsync(DateTimeOffset.UtcNow.AddMinutes(5)));
        await authority.PruneHeadSamplesAsync(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));

        foreach (var (table, removed) in new[] { ("bs_documents", count), ("bs_document_access", 2 * count), ("bs_receipts", 2 * count), ("bs_head_samples", count - 1) })
        {
            Assert.AreEqual(removed, await ScalarAsync($"SELECT coalesce(sum(n), 0) FROM delete_log WHERE tbl = '{table}'"), table);
            Assert.IsLessThanOrEqualTo(1000L, await ScalarAsync($"SELECT coalesce(max(n), 0)::bigint FROM delete_log WHERE tbl = '{table}'"), table);
        }

        // The access rows are compacted once, after every tombstone batch, not again with each of them.
        Assert.IsLessThan(
            await ScalarAsync("SELECT min(id)::bigint FROM delete_log WHERE tbl = 'bs_document_access'"),
            await ScalarAsync("SELECT max(id)::bigint FROM delete_log WHERE tbl = 'bs_documents'"));
        Assert.AreEqual(0L, await ScalarAsync("SELECT (SELECT count(*) FROM bs_documents) + (SELECT count(*) FROM bs_document_access) + (SELECT count(*) FROM bs_receipts)"));
        Assert.AreEqual(2 * count, (await authority.PullAsync(alice, new BsyncPullRequest(BsyncCheckpoint.Start, 10))).RetentionHorizon);
    }

    [TestMethod(DisplayName = "P4: writes to an existing feed take no feed_id identity value, so the int4 sequence is never used up")]
    public async Task WritesToAnExistingFeedKeepTheFeedIdentity()
    {
        await using var authority = await _database.AuthorityAsync();
        var stamp = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n");
        const string FeedIdentity = "SELECT pg_sequence_last_value(pg_get_serial_sequence('bs_feeds', 'feed_id'))";
        await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-0", "n0", null, new Note { Id = "n0", UpdatedAt = stamp })]));
        var created = await ScalarAsync(FeedIdentity);

        for (var i = 1; i <= 5; i++)
        {
            await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>($"op-{i}", $"n{i}", null, new Note { Id = $"n{i}", UpdatedAt = stamp })]));
            await authority.UpsertAsync("default", new Note { Id = $"p{i}", Title = "published" });
        }

        var afterWrites = await ScalarAsync(FeedIdentity);
        await authority.UpsertAsync("other", new Note { Id = "p", Title = "published" });

        Assert.AreEqual(created, afterWrites);
        Assert.AreEqual(created + 1, await ScalarAsync(FeedIdentity)); // a new scope still takes the next value
        Assert.AreEqual(2L, await ScalarAsync("SELECT count(*) FROM bs_feeds"));
    }

    [TestMethod(DisplayName = "Feed ids are bigint: a new database serves a feed whose id is above 2^31")]
    public async Task FeedIdsAboveIntRange()
    {
        await using var authority = await _database.AuthorityAsync();
        var stamp = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n");
        await ExecuteAsync("ALTER TABLE bs_feeds ALTER COLUMN feed_id RESTART WITH 3000000000");

        var pushed = await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-1", "n1", null, new Note { Id = "n1", Title = "big", UpdatedAt = stamp })]));
        var replay = await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("op-1", "n1", null, new Note { Id = "n1", Title = "big", UpdatedAt = stamp })]));
        await authority.UpsertAsync("default", new Note { Id = "p1", Title = "published" });
        var pulled = await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10));

        Assert.AreEqual(3_000_000_000L, await ScalarAsync("SELECT feed_id FROM bs_feeds"));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, pushed.Outcomes.Single().Kind);
        Assert.IsTrue(replay.Outcomes.Single().IsDuplicate);
        Assert.AreSequenceEqual(["n1", "p1"], pulled.Changes.Select(c => c.Document.Id));
        Assert.AreEqual(2L, await authority.GetHighestVersionAsync("default"));
    }

    [TestMethod(DisplayName = "Feed ids are bigint: a schema 3 database (integer feed ids) upgrades in place and keeps its rows")]
    public async Task SchemaThreeUpgradesFeedIds()
    {
        var stamp = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n");
        var operation = new BsyncPushOperation<Note>("op-1", "n1", null, new Note { Id = "n1", Title = "kept", UpdatedAt = stamp });
        await using (var first = await _database.AuthorityAsync())
        {
            await first.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));
            await first.RecordHeadsAsync(DateTimeOffset.UtcNow);
        }

        // Turn the tables back into schema 3, as 0.6.0 previews created them.
        await ExecuteAsync(
            """
            ALTER TABLE bs_feeds ALTER COLUMN feed_id TYPE integer;
            ALTER TABLE bs_documents ALTER COLUMN feed_id TYPE integer;
            ALTER TABLE bs_receipts ALTER COLUMN feed_id TYPE integer;
            ALTER TABLE bs_document_access ALTER COLUMN feed_id TYPE integer;
            ALTER TABLE bs_head_samples ALTER COLUMN feed_id TYPE integer;
            UPDATE bs_meta SET value = '3' WHERE key = 'schema_version';
            """);
        Assert.AreEqual(0L, await ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE column_name = 'feed_id' AND data_type = 'bigint'"));

        await using var upgraded = await _database.AuthorityAsync();
        var replay = await upgraded.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]));

        Assert.AreEqual(4L, await ScalarAsync("SELECT CAST(value AS bigint) FROM bs_meta WHERE key = 'schema_version'"));
        Assert.AreEqual(5L, await ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE column_name = 'feed_id' AND data_type = 'bigint'"));
        Assert.AreEqual(1L, await ScalarAsync("SELECT count(*) FROM pg_sequence WHERE seqrelid = pg_get_serial_sequence('bs_feeds', 'feed_id')::regclass AND seqtypid = 'bigint'::regtype"));
        Assert.AreEqual(1L, await ScalarAsync("SELECT count(*) FROM bs_head_samples"));
        Assert.IsTrue(replay.Outcomes.Single().IsDuplicate); // the receipt survived the upgrade
        Assert.AreEqual("kept", (await upgraded.GetAsync(BsyncCallContext.Anonymous, "n1"))!.Document.Title);
    }

    [TestMethod(DisplayName = "Feed ids are bigint: a schema upgrade waits as long as it must instead of timing out with the connection's command timeout")]
    public async Task SchemaUpgradeHasNoCommandTimeout()
    {
        await using (await _database.AuthorityAsync())
        {
        }

        await ExecuteAsync(
            """
            ALTER TABLE bs_feeds ALTER COLUMN feed_id TYPE integer;
            ALTER TABLE bs_documents ALTER COLUMN feed_id TYPE integer;
            ALTER TABLE bs_receipts ALTER COLUMN feed_id TYPE integer;
            ALTER TABLE bs_document_access ALTER COLUMN feed_id TYPE integer;
            ALTER TABLE bs_head_samples ALTER COLUMN feed_id TYPE integer;
            UPDATE bs_meta SET value = '3' WHERE key = 'schema_version';
            """);

        // Commands of this pool time out after one second; a reader keeps the last table busy for three, as a large
        // rewrite would take longer than any timeout.
        await using var impatient = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(_database.ConnectionString) { CommandTimeout = 1 }.ToString());
        await using var blocker = await _database.DataSource.OpenConnectionAsync();
        await using (var hold = new NpgsqlCommand("BEGIN; LOCK TABLE bs_head_samples IN ACCESS SHARE MODE", blocker))
        {
            await hold.ExecuteNonQueryAsync();
        }

        var starting = _database.AuthorityAsync(source: impatient);
        await Task.Delay(TimeSpan.FromSeconds(3));
        Assert.IsFalse(starting.IsCompleted, starting.Exception?.ToString());
        await using (var release = new NpgsqlCommand("ROLLBACK", blocker))
        {
            await release.ExecuteNonQueryAsync();
        }

        await using var upgraded = await starting;
        Assert.AreEqual(4L, await ScalarAsync("SELECT CAST(value AS bigint) FROM bs_meta WHERE key = 'schema_version'"));
        Assert.AreEqual(5L, await ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE column_name = 'feed_id' AND data_type = 'bigint'"));
    }

    [TestMethod(DisplayName = "I17: a database with a newer schema is refused and left untouched")]
    public async Task NewerSchemaRefused()
    {
        await _database.AuthorityAsync();
        await ExecuteAsync("UPDATE bs_meta SET value = '99' WHERE key = 'schema_version'");

        var error = await Assert.ThrowsExactlyAsync<BsyncPostgreSqlSchemaException>(() => _database.AuthorityAsync());
        Assert.Contains("99", error.Message);
    }

    [TestMethod(DisplayName = "I08: a database outage is reported as a retryable error and nothing is half-committed")]
    public async Task OutageIsRetryable()
    {
        var authority = await _database.AuthorityAsync();
        var client = Replica(authority, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1" });
        await ExecuteAsync("ALTER TABLE bs_receipts RENAME TO bs_receipts_away");

        var failure = await Assert.ThrowsAsync<Exception>(() => client.Engine.SyncAsync());
        await ExecuteAsync("ALTER TABLE bs_receipts_away RENAME TO bs_receipts");
        var result = await client.Engine.SyncAsync();

        Assert.IsNotNull(failure);
        Assert.IsTrue(result.IsComplete);
        Assert.ContainsSingle(await authority.ListAsync(BsyncCallContext.Anonymous, 10));
        Assert.AreEqual(1L, await ScalarAsync("SELECT count(*) FROM bs_receipts"));
    }

    [TestMethod(DisplayName = "I05 I19: PostgreSQL applies a dependency group all-or-nothing and rolls back the members' writes and receipts")]
    public async Task GroupsAreAtomic()
    {
        var authority = await _database.AuthorityAsync();
        Note Stamped(string id, string title) => new() { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };
        await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("seed", "taken", null, Stamped("taken", "exists"))]));

        var aborted = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>(
        [
            new BsyncPushOperation<Note>("g1", "fresh", null, Stamped("fresh", "x")) { Group = "grp", GroupSize = 2 },
            new BsyncPushOperation<Note>("g2", "taken", null, Stamped("taken", "y")) { Group = "grp", GroupSize = 2 },
        ]))).Outcomes;

        Assert.AreEqual((BsyncPushOutcomeKind.RetryLater, BsyncPushErrorCodes.GroupAborted), (aborted[0].Kind, aborted[0].ErrorCode));
        Assert.AreEqual(BsyncPushOutcomeKind.Conflict, aborted[1].Kind);
        Assert.IsNull(await authority.GetAsync(BsyncCallContext.Anonymous, "fresh"));
        Assert.AreEqual(2L, await ScalarAsync("SELECT count(*) FROM bs_receipts"));
        Assert.AreEqual(1L, await authority.GetHighestVersionAsync("default")); // the rolled-back version is not skipped

        var client = Replica(authority, "client", new BsyncClientWinsConflictHandler<Note>());
        await client.Engine.SyncAsync();
        await client.Engine.WriteGroupAsync([new Note { Id = "order", Title = "o" }, new Note { Id = "line", Title = "l" }]);
        Assert.IsTrue((await client.Engine.SyncAsync()).IsComplete);
        var versions = (await authority.ListAsync(BsyncCallContext.Anonymous, 10)).Where(d => d.Document.Id is "order" or "line").Select(d => d.Version).Order().ToList();
        Assert.AreEqual(versions[0] + 1, versions[1]);
    }

    [TestMethod(DisplayName = "T27 T28 I06: a slower transaction holding a lower version is never skipped by a reader, whether it commits or rolls back")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task DelayedCommitIsNeverSkipped(bool commit)
    {
        var authority = await _database.AuthorityAsync();
        Note Stamped(string id) => new() { Id = id, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };
        await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("seed", "seed", null, Stamped("seed"))]));
        var afterSeed = (await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(BsyncCheckpoint.Start, 10))).Checkpoint;

        // A slow writer (another process, say) has taken version 2 and not committed yet.
        await using var slow = await _database.DataSource.OpenConnectionAsync();
        await using var transaction = await slow.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand(
            "SELECT sequence FROM bs_feeds WHERE collection = 'notes' AND scope = 'default' FOR UPDATE; " +
            "INSERT INTO bs_documents (feed_id, id, id_key, version, deleted, document) SELECT feed_id, 'slow', '\x0073006c006f0077'::bytea, 2, false,'{\"Id\":\"slow\",\"UpdatedAt\":\"000000000001000:000000:n\",\"Deleted\":false,\"Title\":\"\",\"Body\":\"\"}' FROM bs_feeds WHERE collection = 'notes' AND scope = 'default'; " +
            "UPDATE bs_feeds SET sequence = 2 WHERE collection = 'notes' AND scope = 'default';", slow, transaction))
        {
            await take.ExecuteNonQueryAsync();
        }

        var fast = authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("fast", "fast", null, Stamped("fast"))]));
        await Task.Delay(500);
        Assert.IsFalse(fast.IsCompleted); // the faster writer waits for the feed instead of committing version 3 first
        var during = await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(afterSeed, 10));
        Assert.IsEmpty(during.Changes);

        if (commit)
        {
            await transaction.CommitAsync();
        }
        else
        {
            await transaction.RollbackAsync();
        }

        var accepted = (await fast).Outcomes.Single();
        Assert.AreEqual(commit ? 3 : 2, accepted.Version);
        var after = await authority.PullAsync(BsyncCallContext.Anonymous, new BsyncPullRequest(during.Checkpoint, 10));
        Assert.AreSequenceEqual(commit ? ["slow", "fast"] : ["fast"], after.Changes.Select(c => c.Document.Id));
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<long> ScalarAsync(string sql)
    {
        await using var connection = await _database.DataSource.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
