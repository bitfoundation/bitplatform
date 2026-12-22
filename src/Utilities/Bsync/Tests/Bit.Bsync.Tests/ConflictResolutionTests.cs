using Bit.Bsync.Tests.Sqlite;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>ADR-006, I11: conflicts are kept durably by default and resolved or discarded explicitly.</summary>
[TestClass]
public sealed class ConflictResolutionTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [TestMethod(DisplayName = "I04 I11: a conflict with the replica's own write is its acknowledgement; a counter is not incremented twice")]
    public async Task ConflictWithOwnWriteIsAcknowledgement()
    {
        // The receipt of an applied write expired before its lost answer was retried: the resend conflicts with the very
        // state it wrote. A three-way merge of that "conflict" would add the write's increment to itself.
        var clone = BsyncDocumentCloner.Json(CardJsonContext.Default.Card);
        var server = new BsyncInMemorySyncServer<Card>(new BsyncInMemorySyncServerOptions<Card>
        {
            Cloner = clone,
            Fingerprint = BsyncDocumentCloner.JsonFingerprint(CardJsonContext.Default.Card),
            PhysicalClock = new ManualClock(1_000),
        });
        var transport = new FaultyTransport<Card>(new BsyncInProcessTransport<Card>(server));
        var counters = new BsyncThreeWayMergeOptions { Counters = new HashSet<string>(StringComparer.Ordinal) { "/Views" } };
        var engine = new BsyncEngine<Card>(new BsyncInMemoryLocalStore<Card>(clone), transport, new BsyncHybridLogicalClock("client", new ManualClock(1_000)), clone,
            new BsyncThreeWayMergeConflictHandler<Card>(CardJsonContext.Default.Card, options: counters));
        await engine.WriteAsync(new Card { Id = "c1", Views = 10 });
        await engine.SyncAsync();

        await engine.WriteAsync(new Card { Id = "c1", Views = 11 });
        transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => engine.PushAsync());
        var applied = server.GetVersion("c1");
        Assert.AreEqual(2, server.PurgeReceipts(server.HighestVersion));

        var retry = await engine.SyncAsync();

        Assert.AreEqual((1, 0), (retry.Pushed, retry.Conflicts));
        Assert.AreEqual(applied, server.GetVersion("c1")); // nothing written again
        Assert.AreEqual(11, server.Snapshot().Single().Views);
        var record = (await engine.GetAsync("c1"))!;
        Assert.AreEqual((false, 11, applied), (record.IsDirty, record.Current.Views, record.BaseVersion));
        Assert.IsNull(record.Conflict);
    }

    [TestMethod(DisplayName = "I11: by default a conflict is kept: the replica shows the server state and keeps the local change")]
    public async Task DefaultKeepsConflict()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "other");
        var client = new TestReplica(server, "client"); // default policy
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();

        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine" });
        var result = await client.Engine.SyncAsync();

        Assert.AreEqual(1, result.Conflicts);
        Assert.IsTrue(result.IsComplete); // nothing left to push: the local change waits for a decision
        var record = await client.RecordAsync("n1");
        Assert.AreEqual("theirs", record.Current.Title);
        Assert.IsFalse(record.IsDirty);
        Assert.AreEqual("mine", record.Conflict!.Local.Title);
        Assert.AreEqual("theirs", record.Conflict.Server.Title);
        Assert.AreEqual("base", record.Conflict.Base!.Title);
        Assert.AreEqual("theirs", server.Get("n1").Title);
        Assert.ContainsSingle(await client.Engine.GetConflictsAsync());
    }

    [TestMethod(DisplayName = "I11: an edit of the server view that conflicts again while a conflict is kept keeps both local changes until a decision")]
    public async Task RepeatedConflictKeepsEarlierLocalChange()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "other");
        var client = new TestReplica(server, "client"); // default policy and view: keep, show the server state
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine" });
        await client.Engine.SyncAsync();
        Assert.AreEqual("mine", (await client.RecordAsync("n1")).Conflict!.Local.Title);

        // The user edits what the server view shows; someone else wins the race again.
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine again" });
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs again" });
        await other.Engine.SyncAsync();
        Assert.AreEqual(1, (await client.Engine.PushAsync()).Conflicts);

        var conflict = (await client.RecordAsync("n1")).Conflict!;
        Assert.AreEqual("mine again", conflict.Local.Title);
        Assert.AreEqual("theirs again", conflict.Server.Title);
        Assert.AreEqual("mine", conflict.Earlier.Single().Title, "the undecided first change is not lost");
        Assert.AreEqual("theirs again", server.Get("n1").Title);

        Assert.IsTrue(await client.Engine.DiscardConflictAsync("n1"));
        Assert.IsNull((await client.RecordAsync("n1")).Conflict);
    }

    [TestMethod(DisplayName = "I11 I19: resolving a kept conflict pushes the resolution against the latest server version; unrelated work never waits")]
    public async Task ResolveAndUnrelatedProgress()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "other");
        var client = new TestReplica(server, "client");
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine" });
        await client.Engine.WriteAsync(new Note { Id = "unrelated", Title = "independent" });
        await client.Engine.SyncAsync();
        Assert.AreEqual("independent", server.Get("unrelated").Title);

        // The server moves on before the user decides; the resolution is based on the newest state.
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs again" });
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();
        Assert.AreEqual("theirs again", (await client.RecordAsync("n1")).Current.Title);
        Assert.IsNotNull((await client.RecordAsync("n1")).Conflict);

        Assert.IsNotNull(await client.Engine.ResolveConflictAsync("n1", new Note { Id = "n1", Title = "merged by user" }));
        var result = await client.Engine.SyncAsync();

        Assert.AreEqual(0, result.Conflicts);
        Assert.AreEqual("merged by user", server.Get("n1").Title);
        Assert.IsEmpty(await client.Engine.GetConflictsAsync());
        Assert.IsNull(await client.Engine.ResolveConflictAsync("n1", new Note { Id = "n1" }));
    }

    [TestMethod(DisplayName = "I11: discarding a kept conflict keeps the server state")]
    public async Task Discard()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "other");
        var client = new TestReplica(server, "client");
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "same id, created offline" });
        await client.Engine.SyncAsync();

        Assert.IsTrue(await client.Engine.DiscardConflictAsync("n1"));
        Assert.IsFalse(await client.Engine.DiscardConflictAsync("n1"));
        Assert.IsEmpty(await client.Engine.GetConflictsAsync());
        Assert.AreEqual("theirs", (await client.RecordAsync("n1")).Current.Title);
        Assert.AreEqual(0, (await client.Engine.SyncAsync()).Pushed);
    }

    [TestMethod(DisplayName = "I01 I11: a kept conflict survives a restart (SQLite) and can be resolved afterwards")]
    public async Task ConflictSurvivesRestart()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "other");
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await other.Engine.SyncAsync();
        var first = new TestReplica(server, "client", store: await _database.OpenAsync());
        await first.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();
        await first.Engine.WriteAsync(new Note { Id = "n1", Title = "mine" });
        await first.Engine.SyncAsync();

        BsyncSqliteStorePool.Release(_database.Path);
        var restarted = new TestReplica(server, "client", store: await _database.OpenAsync());
        var conflict = (await restarted.Engine.GetConflictsAsync()).Single().Conflict!;
        Assert.AreEqual(("mine", "theirs", "base"), (conflict.Local.Title, conflict.Server.Title, conflict.Base!.Title));

        await restarted.Engine.ResolveConflictAsync("n1", new Note { Id = "n1", Title = $"{conflict.Server.Title}+{conflict.Local.Title}" });
        await restarted.Engine.SyncAsync();
        Assert.AreEqual("theirs+mine", server.Get("n1").Title);
    }

    [TestMethod(DisplayName = "I17: a SQLite schema 1 database with a pending write upgrades to the current schema without losing it")]
    public async Task SqliteMigrationKeepsPendingWork()
    {
        await using (var connection = new SqliteConnection($"Data Source={_database.Path}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE bs_meta (collection TEXT NOT NULL, key TEXT NOT NULL, value TEXT NOT NULL, PRIMARY KEY (collection, key)) WITHOUT ROWID;
                CREATE TABLE bs_records (
                    collection TEXT NOT NULL, id TEXT NOT NULL, id_key BLOB NOT NULL, current TEXT NOT NULL, updated_at TEXT NOT NULL,
                    deleted INTEGER NOT NULL, base TEXT, base_version INTEGER, is_dirty INTEGER NOT NULL, local_revision INTEGER NOT NULL,
                    pending_id TEXT, pending_revision INTEGER, pending_base_version INTEGER, pending_payload TEXT,
                    rejection_revision INTEGER, rejection_code TEXT, rejection_message TEXT, observed TEXT, observed_version INTEGER,
                    generation INTEGER NOT NULL, missing INTEGER NOT NULL, PRIMARY KEY (collection, id));
                CREATE INDEX bs_records_pending ON bs_records (collection, updated_at, id_key) WHERE is_dirty = 1 AND rejection_code IS NULL;
                CREATE INDEX bs_records_dirty ON bs_records (collection) WHERE is_dirty = 1;
                CREATE INDEX bs_records_stale ON bs_records (collection, id_key) WHERE is_dirty = 0 AND missing = 0;
                CREATE INDEX bs_records_visible ON bs_records (collection, id_key) WHERE missing = 0;
                INSERT INTO bs_meta VALUES ('', 'replica_id', 'r1'), ('', 'incarnation', 'i1');
                INSERT INTO bs_records VALUES ('notes', 'n1', X'006E0031',
                    '{"Id":"n1","UpdatedAt":"000000000001000:000000:client","Deleted":false,"Title":"written by version 1","Body":""}',
                    '000000000001000:000000:client', 0, NULL, NULL, 1, 1,
                    'op-from-v1', 1, NULL, '{"Id":"n1","UpdatedAt":"000000000001000:000000:client","Deleted":false,"Title":"written by version 1","Body":""}',
                    NULL, NULL, NULL, NULL, NULL, 0, 0);
                PRAGMA user_version = 1;
                """;
            await command.ExecuteNonQueryAsync();
        }

        BsyncSqliteStorePool.Release(_database.Path);
        var store = await _database.OpenAsync();
        var record = (await store.GetAsync("n1"))!;
        Assert.IsTrue(record.IsDirty);
        Assert.AreEqual("op-from-v1", record.Pending!.OperationId);
        Assert.IsNull(record.Conflict);

        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "client", store: store);
        await client.Engine.SyncAsync();
        Assert.AreEqual("written by version 1", server.Get("n1").Title);
        Assert.AreEqual("op-from-v1", client.Transport.PushLog.Single().Operations.Single().OperationId); // same identity after migration
        await using var check = new SqliteConnection($"Data Source={_database.Path}");
        await check.OpenAsync();
        await using var version = check.CreateCommand();
        version.CommandText = "PRAGMA user_version";
        Assert.AreEqual((long)BsyncSqliteLocalStore<Note>.SchemaVersion, await version.ExecuteScalarAsync());
    }

    [TestMethod(DisplayName = "I04 I11: two engines sharing a replica issue the same timestamp; a conflict with the other's content is no acknowledgement")]
    public async Task SharedReplicaSameStampDifferentContentIsNoAcknowledgement()
    {
        var server = InMemorySyncServerRef.Create();
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        var a = new TestReplica(server, "shared", store: store);
        var b = new TestReplica(server, "shared", store: store);
        await a.Engine.PullAsync();
        await b.Engine.PullAsync();
        await a.Engine.WriteAsync(new Note { Id = "d", Title = "first" });
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.PushAsync());
        await a.Engine.RevertAsync("d");
        await b.Engine.WriteAsync(new Note { Id = "d", Title = "second" });
        Assert.AreEqual(server.Get("d").UpdatedAt, (await b.RecordAsync("d")).Current.UpdatedAt); // independently seeded clocks

        var result = await b.Engine.SyncAsync();

        var record = await b.RecordAsync("d");
        Assert.AreEqual((0, 1), (result.Pushed, result.Conflicts));
        Assert.AreEqual("second", record.Conflict!.Local.Title, "the second edit was acknowledged as the first one and lost");
        Assert.AreEqual("first", server.Get("d").Title);
    }

    [TestMethod(DisplayName = "I04 I11: without JSON metadata to compare contents, a conflict with the same timestamp goes to the handler, told the change may be applied")]
    public async Task NoContentEvidenceGoesToHandler()
    {
        var server = InMemorySyncServerRef.Create();
        BsyncConflictContext<Note>? seen = null;
        var handler = new BsyncDelegateConflictHandler<Note>(context =>
        {
            seen = context;
            return BsyncConflictResolution<Note>.AcceptMaster();
        });
        static Note HandWritten(Note n) => new() { Id = n.Id, UpdatedAt = n.UpdatedAt, Deleted = n.Deleted, Title = n.Title, Body = n.Body };
        var transport = new FaultyTransport<Note>(new ServerRefTransport(server));
        var engine = new BsyncEngine<Note>(new BsyncInMemoryLocalStore<Note>(HandWritten), transport, new BsyncHybridLogicalClock("c", new ManualClock(1_000)), HandWritten, handler);
        await engine.WriteAsync(new Note { Id = "d", Title = "mine" });
        transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => engine.PushAsync());
        server.Server.PurgeReceipts(server.Server.HighestVersion);

        var result = await engine.SyncAsync();

        Assert.AreEqual(1, result.Conflicts);
        Assert.IsTrue(seen!.MayAlreadyBeApplied);
        Assert.IsFalse((await engine.GetAsync("d"))!.IsDirty);
        Assert.AreEqual("mine", server.Get("d").Title);
    }

    [TestMethod(DisplayName = "I04 I11: a lost counter answer, then another device's write: the resend never adds the increment again")]
    [DataRow("expired")]
    [DataRow("changed")]
    [DataRow("intact")]
    public async Task LostCounterAnswerThenAnotherWriteDoesNotDoubleCount(string receipt)
    {
        var clone = BsyncDocumentCloner.Json(CardJsonContext.Default.Card);
        var format = "v1";
        var fingerprint = BsyncDocumentCloner.JsonFingerprint(CardJsonContext.Default.Card);
        var server = new BsyncInMemorySyncServer<Card>(new BsyncInMemorySyncServerOptions<Card>
        {
            Cloner = clone,
            Fingerprint = doc => format + fingerprint(doc),
            PhysicalClock = new ManualClock(1_000),
        });
        var wire = new FaultyTransport<Card>(new BsyncInProcessTransport<Card>(server));
        var merge = new BsyncThreeWayMergeConflictHandler<Card>(CardJsonContext.Default.Card,
            options: new BsyncThreeWayMergeOptions { Counters = new HashSet<string>(StringComparer.Ordinal) { "/Views" } });
        BsyncEngine<Card> Device(string name) => new(new BsyncInMemoryLocalStore<Card>(clone), wire, new BsyncHybridLogicalClock(name, new ManualClock(1_000)), clone, merge);
        var a = Device("a");
        var b = Device("b");
        await b.WriteAsync(new Card { Views = 0 });
        await b.SyncAsync();
        await a.SyncAsync();
        await a.WriteAsync(new Card { Views = 1 });
        wire.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.SyncAsync());
        await b.SyncAsync();
        Assert.AreEqual(1, (await b.GetAsync("c1"))!.Current.Views);
        await b.WriteAsync(new Card { Views = 2 });
        await b.SyncAsync();
        Assert.AreEqual(2, server.Snapshot().Single().Views);
        if (receipt == "expired")
        {
            Assert.IsGreaterThan(0, server.PurgeReceipts(server.HighestVersion));
        }
        else if (receipt == "changed")
        {
            format = "v2"; // the server serializes differently while it keeps every receipt
        }

        await a.SyncAsync();

        Assert.AreEqual(2, server.Snapshot().Single().Views);
        var record = (await a.GetAsync("c1"))!;
        if (receipt is "intact" or "changed")
        {
            // The receipt replays the acceptance: fingerprints cover the canonical JSON as received (protocol §4.2),
            // so a server that serializes differently still recognizes the resend.
            Assert.IsNull(record.Conflict);
        }
        else
        {
            // Whether the server already counted the increment is unknown: the conflict is kept for a decision.
            Assert.AreEqual((2, 1), (record.Conflict!.Server.Views, record.Conflict.Local.Views));
        }
    }

    [TestMethod(DisplayName = "I11: the three-way merge leaves a counter changed on both sides to its fallback when the change may already be applied")]
    public void MergeOfMaybeAppliedCounterGoesToFallback()
    {
        var merge = new BsyncThreeWayMergeConflictHandler<Card>(CardJsonContext.Default.Card,
            options: new BsyncThreeWayMergeOptions { Counters = new HashSet<string>(StringComparer.Ordinal) { "/Views" } });
        var context = new BsyncConflictContext<Card>(
            RealMaster: new Card { Views = 2, Title = "server" },
            AssumedMaster: new Card { Views = 0, Title = "base" },
            Fork: new Card { Views = 1, Title = "base" });

        Assert.AreEqual(3, merge.Resolve(context).Resolved?.Views ?? -1); // a fresh operation: both increments count
        Assert.AreEqual(BsyncConflictOutcome.Defer, merge.Resolve(context with { MayAlreadyBeApplied = true }).Outcome);

        // Replacing a field is idempotent: such a change is still merged.
        var fields = new BsyncConflictContext<Card>(
            RealMaster: new Card { Views = 2, Title = "base" },
            AssumedMaster: new Card { Views = 0, Title = "base" },
            Fork: new Card { Views = 0, Title = "mine" }) { MayAlreadyBeApplied = true };
        Assert.AreEqual(("mine", 2), (merge.Resolve(fields).Resolved!.Title, merge.Resolve(fields).Resolved!.Views));
    }

    [TestMethod(DisplayName = "I04 I11: a per-instance clock's own write is recognized after its receipt expired, even when the server's write handler adjusted it")]
    public async Task OwnInstanceStampIsAnAcknowledgementWhenTheServerAdjustedTheContent()
    {
        var options = NoteJson.ServerOptions();
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            WriteHandler = new UpperCaseTitles(),
        }));
        BsyncConflictContext<Note>? seen = null;
        var handler = new BsyncDelegateConflictHandler<Note>(context =>
        {
            seen = context;
            return BsyncConflictResolution<Note>.Defer();
        });
        var transport = new FaultyTransport<Note>(new ServerRefTransport(server));
        var clock = BsyncHybridLogicalClock.ForInstance("replica", new ManualClock(1_000));
        var engine = new BsyncEngine<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), transport, clock, NoteJson.Clone, handler);
        await engine.WriteAsync(new Note { Id = "d", Title = "mine" });
        transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => engine.PushAsync());
        server.Server.PurgeReceipts(server.Server.HighestVersion);

        var result = await engine.SyncAsync();

        Assert.IsNull(seen, "The replica's own write, adjusted by the server, went to the conflict policy as someone else's.");
        Assert.AreEqual((1, 0), (result.Pushed, result.Conflicts));
        var record = (await engine.GetAsync("d"))!;
        Assert.IsFalse(record.IsDirty);
        Assert.IsNull(record.Conflict);
        Assert.AreEqual("MINE", record.Current.Title);
        Assert.AreEqual(1, record.ConfirmedRevision);
    }

    [TestMethod(DisplayName = "I04 I11: a bare node's write with the same timestamp but other content is still no acknowledgement")]
    public void OnlyPerInstanceNodesProveAWriteByTheirTimestamp()
    {
        var instance = BsyncHybridLogicalClock.ForInstance("replica", new ManualClock(1_000));
        var other = BsyncHybridLogicalClock.ForInstance("replica", new ManualClock(1_000));
        var bare = new BsyncHybridLogicalClock("replica", new ManualClock(1_000));
        Assert.IsTrue(instance.IssuedByAnInstance(other.Now()), "another instance of the replica (an earlier process)");
        Assert.IsTrue(instance.IssuedByAnInstance(instance.Now()));
        Assert.IsFalse(instance.IssuedByAnInstance(bare.Now()));
        Assert.IsFalse(instance.IssuedByAnInstance(new BsyncHybridLogicalClock("replica.custom1", new ManualClock(1_000)).Now()));
        Assert.IsFalse(bare.IssuedByAnInstance(instance.Now()), "a clock without a suffix proves nothing by timestamps");
        var tooLong = new string('n', BsyncHlcTimestamp.MaxNodeLength - 8);
        var unsuffixed = BsyncHybridLogicalClock.ForInstance(tooLong, new ManualClock(1_000));
        Assert.IsFalse(unsuffixed.IssuedByAnInstance(unsuffixed.Now()), "no room for a suffix: two instances share the node");
    }

    private sealed class UpperCaseTitles : IBsyncWriteHandler<Note>
    {
        public ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken) =>
            ValueTask.FromResult(BsyncWriteDecision<Note>.Accept(new Note
            {
                Id = write.Submitted.Id,
                UpdatedAt = write.Submitted.UpdatedAt,
                Deleted = write.Submitted.Deleted,
                Title = write.Submitted.Title.ToUpperInvariant(),
                Body = write.Submitted.Body,
            }));
    }
}
