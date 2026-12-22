using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>SQLite-specific behaviour: reopen, multiple instances and collections, schema and identity.</summary>
[TestClass]
public sealed class SqliteStoreTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [TestMethod(DisplayName = "T17 T23 I01 I12: an engine restarted on a reopened file keeps pending work, cursor and clock high-water")]
    public async Task RestartKeepsState()
    {
        var server = InMemorySyncServerRef.Create();
        var frozen = new ManualClock(1_000);
        var first = new TestReplica(server, "a", physicalClock: frozen, store: await _database.OpenAsync());
        await first.Engine.WriteAsync(new Note { Id = "synced" });
        await first.Engine.SyncAsync();
        var t1 = (await first.Engine.WriteAsync(new Note { Id = "pending", Title = "offline" })).UpdatedAt;
        first.Transport.FailBeforeSend = true;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => first.Engine.PushAsync());
        var operationId = (await first.RecordAsync("pending")).Pending!.OperationId;
        var cursor = await first.Store.GetCursorAsync();

        BsyncSqliteStorePool.Release(_database.Path);
        var restarted = new TestReplica(server, "a", physicalClock: frozen, store: await _database.OpenAsync());
        Assert.AreEqual(cursor, await restarted.Store.GetCursorAsync());
        var t2 = (await restarted.Engine.WriteAsync(new Note { Id = "later" })).UpdatedAt;
        var result = await restarted.Engine.SyncAsync();

        Assert.IsTrue(t2 > t1);
        Assert.AreEqual(operationId, restarted.Transport.PushLog[0].Operations.Single(o => o.DocumentId == "pending").OperationId);
        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual("offline", server.Get("pending").Title);
    }

    [TestMethod(DisplayName = "I02: two store instances on one file serialize concurrent read-modify-write transforms")]
    public async Task ConcurrentInstances()
    {
        var one = await _database.OpenAsync();
        var two = await _database.OpenAsync();
        await one.UpdateAsync([new("counter", _ => new BsyncRecord<Note>(new Note { Id = "counter" }, null, false))]);

        await Task.WhenAll(Enumerable.Range(0, 40).Select(i => Task.Run(() =>
            (i % 2 == 0 ? one : two).UpdateAsync([new("counter", r => r! with { LocalRevision = r.LocalRevision + 1 })]))));

        Assert.AreEqual(40, (await one.GetAsync("counter"))!.LocalRevision);
    }

    [TestMethod(DisplayName = "I01: the cursor is read in one snapshot, never torn by a concurrent cursor write of another instance")]
    public async Task CursorReadIsNotTorn()
    {
        var writer = await _database.OpenAsync();
        var reader = await _database.OpenAsync();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var writes = Task.Run(async () =>
        {
            for (var generation = 1L; !stop.IsCancellationRequested; generation++)
            {
                await writer.UpdateAsync([], new BsyncReplicaCursor(new BsyncCheckpoint($"cp{generation}"), generation, generation % 2 == 0, generation % 3 == 0));
            }
        });

        var reads = 0;
        while (!stop.IsCancellationRequested)
        {
            var cursor = await reader.GetCursorAsync();
            reads++;
            if (cursor.Generation == 0)
            {
                continue;
            }

            Assert.AreEqual($"cp{cursor.Generation}", cursor.Checkpoint.Value, "A checkpoint read with another write's generation.");
            Assert.AreEqual(cursor.Generation % 2 == 0, cursor.Resnapshot);
            Assert.AreEqual(cursor.Generation % 3 == 0, cursor.PurgeMissing);
        }

        await writes;
        Assert.IsGreaterThan(0, reads);
    }

    [TestMethod(DisplayName = "I07: collections sharing a file are isolated")]
    public async Task CollectionsIsolated()
    {
        var notes = await _database.OpenAsync("notes");
        var tasks = await _database.OpenAsync("tasks");
        await notes.UpdateAsync([new("x", _ => new BsyncRecord<Note>(new Note { Id = "x", UpdatedAt = new BsyncHlcTimestamp(5, 0, "n") }, null, true))], new BsyncReplicaCursor(new BsyncCheckpoint("cp"), 2, false));

        Assert.IsNull(await tasks.GetAsync("x"));
        Assert.IsEmpty(await tasks.GetPendingAsync(10));
        Assert.AreEqual(BsyncReplicaCursor.Initial, await tasks.GetCursorAsync());
        Assert.AreEqual(BsyncHlcTimestamp.MinValue, await tasks.GetClockHighWaterAsync());
        Assert.AreEqual(1, await notes.CountDirtyAsync());
    }

    [TestMethod(DisplayName = "I17: a database from a newer schema is refused and left untouched")]
    public async Task NewerSchemaRefused()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync([new("x", _ => new BsyncRecord<Note>(new Note { Id = "x" }, null, true))]);
        await using (var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            // What a newer Bsync writes: its version row, mirrored in the store's own user_version.
            command.CommandText = "UPDATE bs_meta SET value = '99' WHERE collection = '' AND key = 'schema_version'; PRAGMA user_version = 99";
            await command.ExecuteNonQueryAsync();
        }

        var error = await Assert.ThrowsExactlyAsync<BsyncSqliteStoreSchemaException>(() => _database.OpenAsync());
        Assert.Contains("99", error.Message);
        await using var check = new SqliteConnection($"Data Source={_database.Path}");
        await check.OpenAsync();
        await using var count = check.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM bs_records";
        Assert.AreEqual(1L, await count.ExecuteScalarAsync());
    }

    [TestMethod(DisplayName = "I17: a store opened before another process upgraded the database to a newer schema writes nothing more")]
    public async Task NoWritesAfterANewerSchemaUpgrade()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync([new("x", _ => new BsyncRecord<Note>(new Note { Id = "x", Title = "before" }, null, true))]);
        await using (var connection = new SqliteConnection($"Data Source={_database.Path};Pooling=False"))
        {
            // A newer version of the app opens the file and upgrades it while this store still has it open.
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE bs_meta SET value = '99' WHERE collection = '' AND key = 'schema_version'; PRAGMA user_version = 99";
            await command.ExecuteNonQueryAsync();
        }

        var error = await Assert.ThrowsExactlyAsync<BsyncSqliteStoreSchemaException>(() => store.UpdateAsync(
            [new("x", _ => new BsyncRecord<Note>(new Note { Id = "x", Title = "after" }, null, true)), new("y", _ => new BsyncRecord<Note>(new Note { Id = "y" }, null, true))]));
        Assert.Contains("99", error.Message);
        await Assert.ThrowsExactlyAsync<BsyncSqliteStoreSchemaException>(() => store.PurgeTombstonesAsync(long.MaxValue, 0));
        await Assert.ThrowsExactlyAsync<BsyncSqliteStoreSchemaException>(() => store.ResetClockHighWaterAsync(BsyncHlcTimestamp.MinValue));
        Assert.AreEqual("before", (await store.GetAsync("x"))!.Current.Title);
        Assert.IsNull(await store.GetAsync("y"));
    }

    [TestMethod(DisplayName = "D8 I17: a schema 3 database upgrades in place; records keep their base, and new clean writes store none")]
    public async Task Schema3Upgrades()
    {
        var server = InMemorySyncServerRef.Create();
        var replica = new TestReplica(server, "a", store: await _database.OpenAsync());
        await replica.Engine.WriteAsync(new Note { Id = "clean", Title = "synced" });
        await replica.Engine.SyncAsync();
        await replica.Engine.WriteAsync(new Note { Id = "clean", Title = "edited" }); // pending, base differs from current
        BsyncSqliteStorePool.Release(_database.Path);

        // Turn the file into what a 0.1.0 store wrote: base stored in full, no base_same column, schema 3.
        await using (var connection = new SqliteConnection($"Data Source={_database.Path}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE bs_records SET base = current WHERE base_same = 1;
                ALTER TABLE bs_records DROP COLUMN base_same;
                DROP TABLE bs_index;
                ALTER TABLE bs_records DROP COLUMN rejection_arguments;
                ALTER TABLE bs_records DROP COLUMN conflict_earlier;
                ALTER TABLE bs_records DROP COLUMN sent_generation;
                ALTER TABLE bs_records DROP COLUMN confirmed_revision;
                DELETE FROM bs_meta WHERE collection = '' AND key = 'schema_version';
                PRAGMA user_version = 3;
                """;
            await command.ExecuteNonQueryAsync();
        }

        BsyncSqliteStorePool.Release(_database.Path);
        var reopened = new TestReplica(server, "a", store: await _database.OpenAsync());
        var record = await reopened.RecordAsync("clean");
        await reopened.Engine.SyncAsync();
        await reopened.Engine.WriteAsync(new Note { Id = "fresh" });
        await reopened.Engine.SyncAsync();

        Assert.AreEqual("synced", record.Base!.Title);
        Assert.AreEqual("edited", record.Current.Title);
        Assert.AreEqual("edited", server.Get("clean").Title);
        Assert.AreEqual("fresh", (await reopened.RecordAsync("fresh")).Base!.Id); // base read back from base_same
        await using var check = new SqliteConnection($"Data Source={_database.Path}");
        await check.OpenAsync();
        await using var query = check.CreateCommand();
        query.CommandText = "SELECT (SELECT user_version FROM pragma_user_version), (SELECT COUNT(*) FROM bs_records WHERE base IS NULL AND base_same = 1), (SELECT value FROM bs_meta WHERE collection = '' AND key = 'schema_version')";
        await using var reader = await query.ExecuteReaderAsync();
        Assert.IsTrue(await reader.ReadAsync());
        Assert.AreEqual(BsyncSqliteLocalStore<Note>.SchemaVersion, reader.GetInt32(0));
        Assert.AreEqual(2, reader.GetInt64(1)); // both clean records, after their pushes were accepted
        Assert.AreEqual(BsyncSqliteLocalStore<Note>.SchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture), reader.GetString(2)); // the version row, mirrored in user_version
    }

    [TestMethod(DisplayName = "I04 I17: a schema 6 database upgrades in place; an operation stored before counts as sent and is replayed")]
    public async Task Schema6Upgrades()
    {
        var server = InMemorySyncServerRef.Create();
        var replica = new TestReplica(server, "a", store: await _database.OpenAsync());
        await replica.Engine.WriteAsync(new Note { Id = "confirmed" });
        await replica.Engine.SyncAsync();
        await replica.Engine.WriteAsync(new Note { Id = "in-flight", Title = "once" });
        replica.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => replica.Engine.PushAsync());
        BsyncSqliteStorePool.Release(_database.Path);

        // What an earlier 0.6.0 pre-release wrote: no sent mark and no confirmed revision, schema 6.
        await using (var connection = new SqliteConnection($"Data Source={_database.Path}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                ALTER TABLE bs_records DROP COLUMN sent_generation;
                ALTER TABLE bs_records DROP COLUMN confirmed_revision;
                UPDATE bs_meta SET value = '6' WHERE collection = '' AND key = 'schema_version';
                PRAGMA user_version = 6;
                """;
            await command.ExecuteNonQueryAsync();
        }

        BsyncSqliteStorePool.Release(_database.Path);
        var reopened = new TestReplica(server, "a", store: await _database.OpenAsync());
        var record = await reopened.RecordAsync("in-flight");
        Assert.IsNull(record.SentGeneration);
        Assert.IsNotNull(record.Pending);
        Assert.IsNull((await reopened.RecordAsync("confirmed")).ConfirmedRevision);

        Assert.IsTrue((await reopened.Engine.SyncAsync()).IsComplete);

        Assert.AreEqual(1, server.Server.Snapshot().Count(n => n.Id == "in-flight"));
        Assert.AreEqual(1, (await reopened.RecordAsync("in-flight")).ConfirmedRevision);
        await using var check = new SqliteConnection($"Data Source={_database.Path}");
        await check.OpenAsync();
        await using var query = check.CreateCommand();
        query.CommandText = "PRAGMA user_version";
        Assert.AreEqual((long)BsyncSqliteLocalStore<Note>.SchemaVersion, await query.ExecuteScalarAsync());
    }

    [TestMethod(DisplayName = "I12: the replica id is stable across reopen; a new incarnation changes only the incarnation")]
    public async Task ReplicaIdentity()
    {
        var first = await (await _database.OpenAsync()).GetReplicaIdentityAsync();
        var reopened = await (await _database.OpenAsync("other")).GetReplicaIdentityAsync();
        var next = await (await _database.OpenAsync()).BeginNewIncarnationAsync();

        Assert.AreEqual(first, reopened);
        Assert.AreEqual(first.ReplicaId, next.ReplicaId);
        Assert.AreNotEqual(first.Incarnation, next.Incarnation);
        Assert.IsTrue(BsyncHlcTimestamp.IsValidNode(next.Incarnation));
    }

    [TestMethod(DisplayName = "I08: pending enumeration with many exclusions still returns the next records")]
    public async Task PendingWithManyExclusions()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync(Enumerable.Range(0, 300)
            .Select(i => new BsyncRecordUpdate<Note>($"n{i:D3}", _ => new BsyncRecord<Note>(new Note { Id = $"n{i:D3}", UpdatedAt = new BsyncHlcTimestamp(i, 0, "n") }, null, true)))
            .ToList());
        var exclude = Enumerable.Range(0, 250).Select(i => $"n{i:D3}").ToHashSet(StringComparer.Ordinal);

        var pending = await store.GetPendingAsync(5, exclude);

        Assert.AreSequenceEqual(["n250", "n251", "n252", "n253", "n254"], pending.Select(r => r.Current.Id));
    }

    [TestMethod(DisplayName = "T60 I20: engines on SQLite stores converge through restores, lost responses and crashes")]
    public async Task EnginesOnSqliteConverge()
    {
        var world = new ManualClock(1_000_000);
        var server = InMemorySyncServerRef.Create(world);
        var replicas = new List<TestReplica>();
        for (var i = 0; i < 3; i++)
        {
            replicas.Add(new TestReplica(server, $"r{i}", options: new BsyncOptions<Note> { PushBatchSize = 2, PullBatchSize = 2 }, physicalClock: world, store: await _database.OpenAsync($"replica{i}")));
        }

        var random = new Random(7);
        var backup = server.Server.CreateBackup();
        for (var step = 0; step < 150; step++)
        {
            world.Advance(1);
            var replica = replicas[random.Next(replicas.Count)];
            try
            {
                switch (random.Next(8))
                {
                    case 0 or 1:
                        await replica.Engine.WriteAsync(new Note { Id = $"d{random.Next(5)}", Title = $"s{step}" });
                        break;
                    case 2:
                        await replica.Engine.DeleteAsync($"d{random.Next(5)}");
                        break;
                    case 3:
                        replica.Transport.LoseResponses = 1;
                        await replica.Engine.PushAsync();
                        break;
                    case 4:
                        backup = server.Server.CreateBackup();
                        break;
                    case 5 when step % 3 == 0:
                        server.Restore(backup, world);
                        break;
                    default:
                        await replica.Engine.SyncAsync();
                        break;
                }
            }
            catch (InjectedFaultException)
            {
            }
            finally
            {
                replica.Transport.LoseResponses = 0;
            }
        }

        for (var round = 0; round < 10; round++)
        {
            foreach (var replica in replicas)
            {
                await replica.Engine.SyncAsync();
            }
        }

        var expected = server.Server.Snapshot().ToDictionary(n => n.Id, n => $"{n.Title}|{n.Deleted}|{n.UpdatedAt}");
        foreach (var replica in replicas)
        {
            Assert.AreEqual(0, await replica.Engine.CountDirtyAsync());
            AssertEx.DictionaryEqual(expected, (await replica.Engine.QueryAsync(includeDeleted: true)).ToDictionary(n => n.Id, n => $"{n.Title}|{n.Deleted}|{n.UpdatedAt}"));
        }
    }
}
