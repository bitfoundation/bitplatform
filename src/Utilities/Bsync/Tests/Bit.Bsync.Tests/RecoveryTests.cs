using Bit.Bsync.Tests.Sqlite;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Phase 9: stuck-queue tooling (rejections, revert), moving local work between stores, and rebuilding a damaged
/// SQLite replica (docs/guide.md#disaster-recovery-and-stuck-replicas).
/// </summary>
[TestClass]
public sealed class RecoveryTests(TestContext output) : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static InMemorySyncServerRef Rejecting(Func<bool> reject) =>
        new(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(validator: (_, op, _) => reject() && op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null)));

    [TestMethod(DisplayName = "I19: rejected changes are listed and can be retried as a new operation once the cause is fixed")]
    public async Task RetryRejected()
    {
        var strict = true;
        var server = Rejecting(() => strict);
        var client = new TestReplica(server, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "bad" });
        await client.Engine.WriteAsync(new Note { Id = "n2", Title = "fine" });
        Assert.AreEqual(1, (await client.Engine.SyncAsync()).Rejected);
        var rejected = Assert.ContainsSingle(await client.Engine.GetRejectedAsync());
        Assert.AreEqual(("n1", BsyncPushErrorCodes.Forbidden), (rejected.Current.Id, rejected.Rejection!.ErrorCode));
        var firstOperation = client.Transport.PushLog.SelectMany(p => p.Operations).Single(o => o.DocumentId == "n1").OperationId;

        Assert.AreEqual(0, (await client.Engine.SyncAsync()).Pushed); // parked: never resent on its own
        strict = false;
        Assert.IsNotNull(await client.Engine.RetryRejectedAsync("n1"));
        Assert.IsNull(await client.Engine.RetryRejectedAsync("n2")); // not rejected
        var result = await client.Engine.SyncAsync();

        Assert.AreEqual(1, result.Pushed);
        Assert.AreEqual("bad", server.Get("n1").Title);
        Assert.IsEmpty(await client.Engine.GetRejectedAsync());
        Assert.AreNotEqual(firstOperation, client.Transport.PushLog[^1].Operations.Single().OperationId); // a new operation, not a replay
    }

    [TestMethod(DisplayName = "I02 I10: reverting returns a document to the newest known server state; never-confirmed documents are hidden")]
    public async Task Revert()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "c");
        var other = new TestReplica(server, "o");
        await client.Engine.WriteAsync(new Note { Id = "synced", Title = "v1" });
        await client.Engine.SyncAsync();

        await client.Engine.WriteAsync(new Note { Id = "synced", Title = "local edit" });
        await client.Engine.WriteAsync(new Note { Id = "created", Title = "never sent" });
        Assert.IsTrue(await client.Engine.RevertAsync("synced"));
        Assert.IsTrue(await client.Engine.RevertAsync("created"));
        Assert.IsFalse(await client.Engine.RevertAsync("created"));
        Assert.IsFalse(await client.Engine.RevertAsync("unknown"));

        Assert.AreEqual("v1", (await client.RecordAsync("synced")).Current.Title);
        Assert.IsTrue((await client.RecordAsync("created")).MissingAfterReset);
        Assert.AreSequenceEqual(["synced"], (await client.Engine.QueryAsync()).Select(n => n.Id));
        Assert.AreEqual(0, await client.Engine.CountDirtyAsync());
        Assert.AreEqual(0, (await client.Engine.SyncAsync()).Pushed);
        Assert.ContainsSingle(server.Server.Snapshot());

        // A newer server state seen while dirty is the one reverted to.
        await other.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "synced", Title = "v2 from other" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "synced", Title = "edit over v1" });
        await client.Engine.PullAsync();
        Assert.IsTrue(await client.Engine.RevertAsync("synced"));
        Assert.AreEqual("v2 from other", (await client.RecordAsync("synced")).Current.Title);
        Assert.AreEqual(0, (await client.Engine.SyncAsync()).Conflicts);
    }

    [TestMethod(DisplayName = "I04 I09: reverting a change whose upload outcome is unknown shows the server's decision after the next pull")]
    public async Task RevertAfterLostResponse()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "c");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "sent" });
        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());

        Assert.IsTrue(await client.Engine.RevertAsync("n1"));
        Assert.IsNull(await client.Engine.GetAsync("n1") is { MissingAfterReset: false } ? "visible" : null);
        await client.Engine.SyncAsync();

        Assert.AreEqual("sent", (await client.RecordAsync("n1")).Current.Title);
        Assert.IsFalse((await client.RecordAsync("n1")).MissingAfterReset);
        Assert.AreEqual(1, server.Server.ReceiptCount);
    }

    [TestMethod(DisplayName = "I01 I04 I11: exported local work imports into a new store and is uploaded exactly once")]
    public async Task ExportImport()
    {
        var strict = true;
        var server = Rejecting(() => strict);
        var other = new TestReplica(server, "o");
        await other.Engine.WriteAsync(new Note { Id = "contested", Title = "base" });
        await other.Engine.SyncAsync();
        var old = new TestReplica(server, "old");
        await old.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "contested", Title = "theirs" });
        await other.Engine.SyncAsync();

        await old.Engine.WriteAsync(new Note { Id = "contested", Title = "mine" });
        await old.Engine.WriteAsync(new Note { Id = "rejected", Title = "bad" });
        await old.Engine.SyncAsync(); // conflict kept, rejection parked
        await old.Engine.WriteAsync(new Note { Id = "in-flight", Title = "sent, response lost" });
        old.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => old.Engine.PushAsync());
        await old.Engine.WriteAsync(new Note { Id = "queued", Title = "never sent" });

        var export = await old.Engine.ExportLocalChangesAsync();
        Assert.AreSequenceEqual(["contested", "in-flight", "queued", "rejected"], export.Select(r => r.Current.Id));

        var fresh = new TestReplica(server, "new");
        await fresh.Engine.WriteAsync(new Note { Id = "queued", Title = "the new store's own edit" });
        var skipped = await fresh.Engine.ImportLocalChangesAsync(export);
        Assert.AreSequenceEqual(["queued"], skipped);
        Assert.AreEqual(export.Single(r => r.Current.Id == "in-flight").Pending!.OperationId, (await fresh.RecordAsync("in-flight")).Pending!.OperationId);

        strict = false;
        await fresh.Engine.SyncAsync();
        Assert.AreEqual("sent, response lost", server.Get("in-flight").Title);
        Assert.AreEqual("the new store's own edit", server.Get("queued").Title);
        Assert.AreEqual(BsyncPushErrorCodes.Forbidden, (await fresh.RecordAsync("rejected")).Rejection!.ErrorCode); // still parked
        Assert.AreEqual("mine", Assert.ContainsSingle(await fresh.Engine.GetConflictsAsync()).Conflict!.Local.Title);
        Assert.Contains(o => o.DocumentId == "in-flight", fresh.Transport.PushLog.SelectMany(p => p.Operations));
        Assert.AreEqual(1, server.Server.Snapshot().Count(n => n.Id == "in-flight"));
        Assert.AreEqual("theirs", server.Get("contested").Title);
        Assert.IsTrue(await fresh.Store.GetClockHighWaterAsync() >= export.Where(r => !skipped.Contains(r.Current.Id)).Max(r => r.Current.UpdatedAt));
        Assert.IsTrue(fresh.Clock.Now() > export.Max(r => r.Current.UpdatedAt));
    }

    [TestMethod(DisplayName = "I02 I10: reverting imported work returns to the newer server state the destination already held, not the older imported base")]
    public async Task RevertingImportedWorkKeepsTheNewerDestinationState()
    {
        var server = InMemorySyncServerRef.Create();
        var source = new TestReplica(server, "source");
        var target = new TestReplica(server, "target");
        await source.Engine.WriteAsync(new Note { Id = "d", Title = "v1" });
        await source.Engine.SyncAsync();
        await source.Engine.WriteAsync(new Note { Id = "d", Title = "local draft" });
        var exported = await source.Engine.ExportLocalChangesAsync();
        await target.Engine.SyncAsync();
        await target.Engine.WriteAsync(new Note { Id = "d", Title = "v2" });
        await target.Engine.SyncAsync();
        await target.Engine.PullAsync(); // the destination's checkpoint already covers v2: no pull brings it again

        Assert.IsEmpty(await target.Engine.ImportLocalChangesAsync(exported));
        Assert.AreEqual(("local draft", 1L), ((await target.RecordAsync("d")).Current.Title, (await target.RecordAsync("d")).BaseVersion)); // sent on its own base
        Assert.IsTrue(await target.Engine.RevertAsync("d"));

        Assert.IsTrue((await target.Engine.SyncAsync()).IsComplete);
        Assert.AreEqual(("v2", "v2"), (server.Get("d").Title, (await target.RecordAsync("d")).Current.Title));
    }

    [TestMethod(DisplayName = "I11: imported work made on an older base than the destination holds is uploaded on its own base and conflicts")]
    public async Task ImportedWorkOnAnOlderBaseConflicts()
    {
        var server = InMemorySyncServerRef.Create();
        var source = new TestReplica(server, "source");
        var target = new TestReplica(server, "target");
        await source.Engine.WriteAsync(new Note { Id = "d", Title = "v1" });
        await source.Engine.SyncAsync();
        await source.Engine.WriteAsync(new Note { Id = "d", Title = "local draft" });
        await target.Engine.SyncAsync();
        await target.Engine.WriteAsync(new Note { Id = "d", Title = "v2" });
        await target.Engine.SyncAsync();

        Assert.IsEmpty(await target.Engine.ImportLocalChangesAsync(await source.Engine.ExportLocalChangesAsync()));
        await target.Engine.SyncAsync();

        Assert.AreEqual("v2", server.Get("d").Title);
        var conflict = Assert.ContainsSingle(await target.Engine.GetConflictsAsync()).Conflict!;
        Assert.AreEqual(("v2", "local draft", "v1"), (conflict.Server.Title, conflict.Local.Title, conflict.Base!.Title));
    }

    [TestMethod(DisplayName = "I17: a healthy SQLite replica passes the check")]
    public async Task CheckHealthy()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync([new("n1", _ => new BsyncRecord<Note>(new Note { Id = "n1" }, null, true))]);
        Assert.IsEmpty(await BsyncSqliteStoreRecovery.CheckAsync(_database.Path));
        Assert.IsNotEmpty(await BsyncSqliteStoreRecovery.CheckAsync(_database.Path + ".absent"));
    }

    [TestMethod(DisplayName = "I01 I04: rebuilding a SQLite replica keeps local work with its operation ids and moves the old file aside")]
    public async Task RebuildKeepsLocalWork()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "o");
        await other.Engine.WriteAsync(new Note { Id = "contested", Title = "base" });
        await other.Engine.WriteAsync(new Note { Id = "clean", Title = "on the server" });
        await other.Engine.SyncAsync();
        var client = new TestReplica(server, "c", store: await _database.OpenAsync());
        await client.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "contested", Title = "theirs" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "contested", Title = "mine" });
        await client.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "in-flight", Title = "sent" });
        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());
        await client.Engine.WriteAsync(new Note { Id = "queued", Title = "not sent" });
        var operation = (await client.RecordAsync("in-flight")).Pending!.OperationId;
        var highWater = await client.Store.GetClockHighWaterAsync();
        var identity = await (await _database.OpenAsync()).GetReplicaIdentityAsync();

        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);

        Assert.IsTrue(report.Complete);
        Assert.AreEqual(3, report.SalvagedRecords); // in-flight, queued, and the kept conflict; "clean" comes from the server
        Assert.IsTrue(File.Exists(report.DamagedCopy));
        Assert.IsEmpty(await BsyncSqliteStoreRecovery.CheckAsync(_database.Path));
        var rebuilt = await _database.OpenAsync();
        Assert.AreNotEqual(identity.ReplicaId, (await rebuilt.GetReplicaIdentityAsync()).ReplicaId);
        Assert.IsTrue(await rebuilt.GetClockHighWaterAsync() >= highWater);
        Assert.AreEqual(operation, (await rebuilt.GetAsync("in-flight"))!.Pending!.OperationId);
        Assert.IsNull(await rebuilt.GetAsync("clean"));

        var restarted = new TestReplica(server, "c2", store: rebuilt);
        await restarted.Engine.SyncAsync();
        Assert.AreEqual(("sent", "not sent"), (server.Get("in-flight").Title, server.Get("queued").Title));
        Assert.AreEqual("on the server", (await restarted.RecordAsync("clean")).Current.Title);
        Assert.AreEqual("mine", Assert.ContainsSingle(await restarted.Engine.GetConflictsAsync()).Conflict!.Local.Title);
        Assert.AreEqual(0, await restarted.Engine.CountDirtyAsync());
        Assert.AreEqual(1, server.Server.Snapshot().Count(n => n.Id == "in-flight"));
    }

    [TestMethod(DisplayName = "I04: a rebuild keeps a change sent before an earlier reset marked as sent before the history moved on; only changes sent in the damaged file's own generation count as sent in the new one")]
    public async Task RebuildKeepsSendsBeforeAnEarlierReset()
    {
        var store = await _database.OpenAsync();
        BsyncRecord<Note> Sent(string id, long? sent) =>
            new(new Note { Id = id, Title = id }, null, true) { LocalRevision = 1, Generation = 1, Pending = new($"op-{id}", 1, null, new Note { Id = id, Title = id }), SentGeneration = sent };
        await store.UpdateAsync([new("before-reset", _ => Sent("before-reset", 1)), new("current", _ => Sent("current", 3)), new("unsent", _ => Sent("unsent", null))]);
        await using (var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False"))
        {
            // The replica went through two resets since the rows were written (generation 1 -> 3).
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "INSERT OR REPLACE INTO bs_meta (collection, key, value) VALUES ('notes', 'generation', '3')";
            await command.ExecuteNonQueryAsync();
        }

        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);

        Assert.IsTrue(report.Complete);
        var rebuilt = await _database.OpenAsync();
        var generation = (await rebuilt.GetCursorAsync()).Generation;
        Assert.AreEqual(4, generation);
        Assert.AreEqual(1, (await rebuilt.GetAsync("before-reset"))!.SentGeneration);
        Assert.AreEqual(generation, (await rebuilt.GetAsync("current"))!.SentGeneration);
        Assert.IsNull((await rebuilt.GetAsync("unsent"))!.SentGeneration);
    }

    [TestMethod(DisplayName = "I01 I17: a rebuild reads the schema version from the metadata, not from a user_version the Bsqlite store left to the application")]
    [DataRow(3)]
    [DataRow(42)]
    public async Task RebuildReadsTheRecordedSchemaVersion(int userVersion)
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync([new("n1", _ => new BsyncRecord<Note>(new Note { Id = "n1", Title = "kept" }, null, true)
        {
            LocalRevision = 2, ConfirmedRevision = 1, Pending = new("op-1", 2, null, new Note { Id = "n1", Title = "kept" }), SentGeneration = 0,
        })]);
        await SetUserVersionAsync(userVersion);

        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);

        Assert.IsTrue(report.Complete, report.ReadError);
        var record = (await (await _database.OpenAsync()).GetAsync("n1"))!;
        Assert.AreEqual(("kept", 1L, 1L), (record.Current.Title, record.ConfirmedRevision, record.SentGeneration)); // schema 7 columns
    }

    [TestMethod(DisplayName = "I17: the SQLite store mirrors its recorded schema version in user_version again when a file comes back with another value")]
    public async Task OpeningMirrorsTheSchemaVersionAgain()
    {
        await _database.OpenAsync();
        BsyncSqliteStorePool.Release(_database.Path);
        await SetUserVersionAsync(3);

        await _database.OpenAsync();

        await using var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        Assert.AreEqual(7L, (long)(await command.ExecuteScalarAsync())!);
    }

    private async Task SetUserVersionAsync(int version)
    {
        await using var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA user_version = {version}";
        await command.ExecuteNonQueryAsync();
    }

    [TestMethod(DisplayName = "I01: a file that is no longer a database is reported, moved aside and replaced; nothing is invented")]
    public async Task RebuildUnreadableFile()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync([new("n1", _ => new BsyncRecord<Note>(new Note { Id = "n1" }, null, true))]);
        await CheckpointAsync();
        BsyncSqliteStorePool.Release(_database.Path);
        await using (var file = File.OpenWrite(_database.Path))
        {
            file.Write(Enumerable.Repeat((byte)0x5A, 100).ToArray());
        }

        Assert.IsNotEmpty(await BsyncSqliteStoreRecovery.CheckAsync(_database.Path));
        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);

        Assert.IsFalse(report.Complete);
        Assert.AreEqual(0, report.SalvagedRecords);
        Assert.IsTrue(File.Exists(report.DamagedCopy));
        var rebuilt = await _database.OpenAsync();
        Assert.AreEqual(0, await rebuilt.CountDirtyAsync());
        Assert.IsEmpty(await BsyncSqliteStoreRecovery.CheckAsync(_database.Path));
    }

    [TestMethod(DisplayName = "I01: rebuilding a file with damaged pages salvages what it can read and yields a sound database")]
    public async Task RebuildDamagedPages()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync(Enumerable.Range(0, 400)
            .Select(i => new BsyncRecordUpdate<Note>($"n{i:D3}", _ => new BsyncRecord<Note>(new Note { Id = $"n{i:D3}", Title = new string('x', 300) }, null, true) { LocalRevision = 1 }))
            .ToList());
        await CheckpointAsync();
        BsyncSqliteStorePool.Release(_database.Path);
        var length = new FileInfo(_database.Path).Length;
        await using (var file = File.OpenWrite(_database.Path))
        {
            // Damage a stretch of pages in the second half of the file (records and index pages), not the header.
            file.Position = length / 2;
            file.Write(Enumerable.Repeat((byte)0xA5, 16 * 1024).ToArray());
        }

        Assert.IsNotEmpty(await BsyncSqliteStoreRecovery.CheckAsync(_database.Path));
        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);

        output.WriteLine($"salvaged {report.SalvagedRecords} of 400; read error: {report.ReadError}");
        Assert.IsInRange(0, 399, report.SalvagedRecords);
        Assert.IsEmpty(await BsyncSqliteStoreRecovery.CheckAsync(_database.Path));
        var rebuilt = await _database.OpenAsync();
        Assert.AreEqual(report.SalvagedRecords, await rebuilt.CountDirtyAsync());
        AssertEx.All(await rebuilt.QueryAsync(), n => Assert.AreEqual(300, n.Title.Length));
    }

    [TestMethod(DisplayName = "I01: damaged metadata pages do not stop the record scan; pending edits are still salvaged, sent ones as sent in the new generation")]
    public async Task RebuildDamagedMetadata()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync(Enumerable.Range(0, 5)
            .Select(i => new BsyncRecordUpdate<Note>($"n{i}", _ => new BsyncRecord<Note>(new Note { Id = $"n{i}", Title = $"t{i}" }, null, true)
            {
                LocalRevision = 1,
                Pending = i == 0 ? new($"op-{i}", 1, null, new Note { Id = $"n{i}", Title = $"t{i}" }) : null,
                SentGeneration = i == 0 ? 7 : null,
            }))
            .ToList());
        await CheckpointAsync();
        long pageSize;
        var metaPages = new List<long>();
        await using (var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var size = connection.CreateCommand();
            size.CommandText = "PRAGMA page_size";
            pageSize = (long)(await size.ExecuteScalarAsync())!;
            await using var roots = connection.CreateCommand();
            roots.CommandText = "SELECT rootpage FROM sqlite_master WHERE tbl_name = 'bs_meta' AND rootpage > 0";
            await using var reader = await roots.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                metaPages.Add(reader.GetInt64(0));
            }
        }

        BsyncSqliteStorePool.Release(_database.Path);
        Assert.IsNotEmpty(metaPages);
        await using (var file = File.OpenWrite(_database.Path))
        {
            foreach (var page in metaPages)
            {
                file.Position = (page - 1) * pageSize;
                file.Write(Enumerable.Repeat((byte)0xA5, (int)pageSize).ToArray());
            }
        }

        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);

        output.WriteLine($"read error: {report.ReadError}");
        Assert.AreEqual(5, report.SalvagedRecords);
        Assert.IsFalse(report.Complete);
        var rebuilt = await _database.OpenAsync();
        Assert.AreEqual(5, await rebuilt.CountDirtyAsync());
        Assert.AreSequenceEqual(["t0", "t1", "t2", "t3", "t4"], (await rebuilt.QueryAsync()).OrderBy(n => n.Id, StringComparer.Ordinal).Select(n => n.Title));

        // The old generation is unreadable: the sent change counts as sent in the new generation.
        Assert.AreEqual((await rebuilt.GetCursorAsync()).Generation, (await rebuilt.GetAsync("n0"))!.SentGeneration);
    }

    [TestMethod(DisplayName = "I01: a readable but damaged row is skipped and reported; the rebuilt store reads every record it has")]
    public async Task RebuildSkipsDamagedRows()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync(new[] { "a", "b", "c" }.Select(id => new BsyncRecordUpdate<Note>(id, _ => new BsyncRecord<Note>(new Note { Id = id, Title = id }, null, true) { LocalRevision = 1 })).ToList());
        await using (var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE bs_records SET current = '{\"Id\":\"b\",\"Tit' WHERE id = 'b'";
            await command.ExecuteNonQueryAsync();
        }

        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);

        Assert.AreEqual((2, 1), (report.SalvagedRecords, report.DiscardedRecords));
        Assert.IsFalse(report.Complete);
        var rebuilt = await _database.OpenAsync();
        Assert.AreSequenceEqual(["a", "c"], (await rebuilt.QueryAsync()).Select(n => n.Id));
    }

    [TestMethod(DisplayName = "I01: a cancelled rebuild leaves the file where it was, so the next rebuild keeps the local work")]
    public async Task CancelledRebuildCanRunAgain()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync([new("n1", _ => new BsyncRecord<Note>(new Note { Id = "n1", Title = "mine" }, null, true) { LocalRevision = 1 })]);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => BsyncSqliteStoreRecovery.RebuildAsync(_database.Path, cancelled.Token));

        Assert.IsTrue(File.Exists(_database.Path));
        Assert.IsEmpty(Directory.GetFiles(_database.Directory).Where(file => file.Contains(".damaged-", StringComparison.Ordinal) || file.Contains(".rebuild-", StringComparison.Ordinal)), "Nothing was moved aside or left behind.");
        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);
        Assert.AreEqual(1, report.SalvagedRecords);
        Assert.AreEqual("mine", (await (await _database.OpenAsync()).GetAsync("n1"))!.Current.Title);
    }

    [TestMethod(DisplayName = "I01: a rebuild skips rows whose columns hold the wrong type, unreadable metadata or incomplete parts, so every read of the new database succeeds")]
    public async Task RebuildSkipsRowsTheStoreCannotRead()
    {
        var store = await _database.OpenAsync();
        string[] ids = ["a", "b", "c", "d", "e", "f", "g"];
        await store.UpdateAsync(ids.Select(id => new BsyncRecordUpdate<Note>(id, _ => new BsyncRecord<Note>(new Note { Id = id, Title = id }, null, true) { LocalRevision = 1 })).ToList());
        await using (var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE bs_records SET collection = X'6E6F746573' WHERE id = 'b';
                UPDATE bs_records SET local_revision = 'abc' WHERE id = 'c';
                UPDATE bs_records SET group_id = 'g', group_members = '[1' WHERE id = 'd';
                UPDATE bs_records SET rejection_code = 'invalid', rejection_revision = 1, rejection_arguments = '{' WHERE id = 'e';
                UPDATE bs_records SET pending_id = 'op', pending_revision = NULL, pending_payload = current WHERE id = 'f';
                UPDATE bs_records SET current = '42' WHERE id = 'g';
                """;
            await command.ExecuteNonQueryAsync();
        }

        var report = await BsyncSqliteStoreRecovery.RebuildAsync(_database.Path);

        Assert.AreEqual((1, 6), (report.SalvagedRecords, report.DiscardedRecords));
        var rebuilt = await _database.OpenAsync();
        Assert.AreSequenceEqual(["a"], (await rebuilt.GetPendingAsync(100)).Select(r => r.Current.Id));
        Assert.IsEmpty(await rebuilt.GetRejectedAsync(100));
        Assert.AreSequenceEqual(["a"], (await rebuilt.QueryAsync()).Select(n => n.Id));
    }

    private async Task CheckpointAsync()
    {
        await using var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        await command.ExecuteNonQueryAsync();
    }
}
