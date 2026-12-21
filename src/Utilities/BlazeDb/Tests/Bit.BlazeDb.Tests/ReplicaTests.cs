using System.Globalization;

namespace Bit.BlazeDb.Tests;

/// <summary>
/// Read-replica semantics. In the browser these instances live in different tabs and share the
/// origin's storage; here two BlazeDbDatabase instances share one IBlazeDbStorage, which exercises the same
/// paths - the tabs only ever communicate through storage anyway.
/// </summary>
[TestClass]
public class ReplicaTests
{
    private static Task<BlazeDbDatabase> OpenWriterAsync(IBlazeDbStorage storage, Action<BlazeDbDatabaseOptions>? configure = null)
    {
        var options = new BlazeDbDatabaseOptions
        {
            Storage = storage,
            FlushInterval = TimeSpan.FromHours(1),
        }.AddTable(TodoItem.Table);
        configure?.Invoke(options);
        return BlazeDbDatabase.OpenAsync(options).AsTask();
    }

    private static Task<BlazeDbDatabase> OpenReplicaAsync(IBlazeDbStorage storage) =>
        BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions
        {
            Storage = storage,
            ReadOnly = true,
            FlushInterval = TimeSpan.FromHours(1),
        }.AddTable(TodoItem.Table)).AsTask();

    private static TodoItem Make(string title) => new() { Id = Guid.NewGuid(), Title = title };

    [TestMethod]
    public async Task A_Replica_Refuses_Writes()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        await using var replica = await OpenReplicaAsync(storage);

        var todos = replica.GetTable(TodoItem.Table);

        Assert.IsTrue(replica.IsReadOnly);
        Assert.ThrowsExactly<InvalidOperationException>(() => todos.Insert(Make("nope")));
        Assert.ThrowsExactly<InvalidOperationException>(() => replica.BeginTransaction());
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await replica.CheckpointAsync());
    }

    [TestMethod]
    public async Task A_Replica_Sees_Flushed_Writes_After_Reloading()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        await using var replica = await OpenReplicaAsync(storage);

        writer.GetTable(TodoItem.Table).Insert(Make("from the writer"));
        await writer.FlushAsync();

        // Nothing arrives until the replica goes back to storage.
        Assert.AreEqual(0, replica.GetTable(TodoItem.Table).Count);

        await replica.ReloadAsync();

        Assert.AreEqual("from the writer", replica.GetTable(TodoItem.Table).Scan().Single().Title);
    }

    [TestMethod]
    public async Task A_Replica_Never_Sees_Unflushed_Writes()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        await using var replica = await OpenReplicaAsync(storage);

        writer.GetTable(TodoItem.Table).Insert(Make("committed but not yet durable"));
        await replica.ReloadAsync();

        Assert.AreEqual(0, replica.GetTable(TodoItem.Table).Count);
    }

    [TestMethod]
    public async Task Reloading_Picks_Up_Deletes_And_Updates()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        var writerTodos = writer.GetTable(TodoItem.Table);
        var keep = Make("keep");
        var drop = Make("drop");
        writerTodos.Insert(keep);
        writerTodos.Insert(drop);
        await writer.FlushAsync();

        await using var replica = await OpenReplicaAsync(storage);
        Assert.AreEqual(2, replica.GetTable(TodoItem.Table).Count);

        writerTodos.Delete(drop.Id);
        writerTodos.Upsert(new TodoItem { Id = keep.Id, Title = "renamed", Done = true });
        await writer.FlushAsync();
        await replica.ReloadAsync();

        var rows = replica.GetTable(TodoItem.Table);
        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual("renamed", rows.Get(keep.Id)!.Title);
        Assert.IsFalse(rows.TryGet(drop.Id, out _));
    }

    [TestMethod]
    public async Task Reloading_Rebuilds_Secondary_Indexes()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        var writerTodos = writer.GetTable(TodoItem.Table);
        writerTodos.Insert(new TodoItem { Id = Guid.NewGuid(), Title = "a", Done = true, Category = "work" });
        await writer.FlushAsync();

        await using var replica = await OpenReplicaAsync(storage);
        Assert.AreEqual(1, replica.GetTable(TodoItem.Table).CountBy(TodoItem.Indexes.Done, true));

        writerTodos.Insert(new TodoItem { Id = Guid.NewGuid(), Title = "b", Done = true, Category = "work" });
        await writer.FlushAsync();
        await replica.ReloadAsync();

        var rows = replica.GetTable(TodoItem.Table);
        Assert.AreEqual(2, rows.CountBy(TodoItem.Indexes.Done, true));
        Assert.AreEqual(2, rows.Lookup(TodoItem.Indexes.Category, "work").Count());
    }

    [TestMethod]
    public async Task Reloading_Twice_Does_Not_Duplicate_Rows()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        writer.GetTable(TodoItem.Table).Insert(Make("only once"));
        await writer.FlushAsync();

        await using var replica = await OpenReplicaAsync(storage);
        await replica.ReloadAsync();
        await replica.ReloadAsync();

        Assert.AreEqual(1, replica.GetTable(TodoItem.Table).Count);
        Assert.AreEqual(1, replica.GetTable(TodoItem.Table).CountBy(TodoItem.Indexes.Done, false));
    }

    [TestMethod]
    public async Task A_Replica_Follows_The_Writer_Across_A_Checkpoint()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        var writerTodos = writer.GetTable(TodoItem.Table);
        for (var i = 0; i < 20; i++)
        {
            writerTodos.Insert(Make("row " + i));
        }
        await writer.FlushAsync();

        await using var replica = await OpenReplicaAsync(storage);
        await writer.CheckpointAsync();
        writerTodos.Insert(Make("after the checkpoint"));
        await writer.FlushAsync();

        await replica.ReloadAsync();

        // The replica now reads a different snapshot and WAL generation than it opened with.
        Assert.AreEqual(21, replica.GetTable(TodoItem.Table).Count);
    }

    [TestMethod]
    public async Task Checkpoints_Are_Announced_Once_They_Are_Durable()
    {
        var storage = new BlazeDbInMemoryStorage();
        var announced = new List<ulong>();
        await using var writer = await OpenWriterAsync(storage, o => o.OnCheckpoint = g => announced.Add(g));

        writer.GetTable(TodoItem.Table).Insert(Make("row"));
        await writer.FlushAsync();
        await writer.CheckpointAsync();
        await writer.CheckpointAsync();

        // Generations increase, which is what a replica uses to tell announcements apart.
        Assert.AreEqual(2, announced.Count);
        Assert.IsTrue(announced[1] > announced[0]);
    }

    [TestMethod]
    public async Task A_Replica_Leaves_Storage_Untouched()
    {
        var storage = new RecordingStorage();
        await using var writer = await OpenWriterAsync(storage);
        writer.GetTable(TodoItem.Table).Insert(Make("row"));
        await writer.FlushAsync();

        storage.Writes.Clear();
        await using (var replica = await OpenReplicaAsync(storage))
        {
            await replica.ReloadAsync();
        }

        Assert.IsEmpty(storage.Writes);
    }

    [TestMethod]
    public async Task A_Replica_Opens_On_An_Empty_Database_Without_Creating_One()
    {
        var storage = new RecordingStorage();
        await using var replica = await OpenReplicaAsync(storage);

        Assert.AreEqual(0, replica.GetTable(TodoItem.Table).Count);
        Assert.IsEmpty(storage.Writes);
    }

    [TestMethod]
    public async Task A_Reload_That_Fails_Keeps_The_Rows_The_Replica_Had()
    {
        // Nothing is cleared until the newer generation has been read and checksummed, so a replica
        // that cannot get at it goes on serving what it has instead of emptying itself.
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        writer.GetTable(TodoItem.Table).Insert(Make("kept"));
        await writer.FlushAsync();
        await using var replica = await OpenReplicaAsync(storage);
        Assert.AreEqual(1, replica.GetTable(TodoItem.Table).Count);

        await writer.CheckpointAsync();
        var snapshot = storage.GetFile(storage.Snapshot(2))!;
        snapshot[^1] ^= 0xFF;
        storage.SetFile(storage.Snapshot(2), snapshot);

        await Assert.ThrowsExactlyAsync<BlazeDbCorruptDatabaseException>(async () => await replica.ReloadAsync());

        Assert.AreEqual("kept", replica.GetTable(TodoItem.Table).Scan().Single().Title);
    }

    [TestMethod]
    public async Task A_Reload_Overlapping_A_Checkpoint_Reads_One_Whole_Generation()
    {
        // A checkpoint deletes the log the replica's manifest named while the replica is still
        // reading. Finding it gone must not be mistaken for a log with nothing in it, which would
        // silently drop every commit the older snapshot does not cover.
        var gate = new TaskCompletionSource();
        var storage = new GatedStorage();
        await using var writer = await OpenWriterAsync(storage);
        var todos = writer.GetTable(TodoItem.Table);

        todos.Insert(Make("in the snapshot"));
        await writer.FlushAsync();
        await writer.CheckpointAsync();
        todos.Insert(Make("only in the log"));
        await writer.FlushAsync();

        await using var replica = await OpenReplicaAsync(storage);
        // Only the first read of a log stalls - the replica's. The writer's checkpoint reads the log too, to roll
        // the committed rows forward, and has to get past.
        var gated = 0;
        storage.BeforeRead = name => name.StartsWith("wal-") && Interlocked.Exchange(ref gated, 1) == 0 ? gate.Task : Task.CompletedTask;

        // The replica reads the generation-2 manifest and snapshot, then stalls on wal-2 ...
        var reload = replica.ReloadAsync().AsTask();
        await Task.Delay(50);
        Assert.IsFalse(reload.IsCompleted);

        // ... while the writer moves everything into generation 3 and deletes wal-2.
        todos.Insert(Make("after the checkpoint"));
        await writer.FlushAsync();
        await writer.CheckpointAsync();
        gate.SetResult();
        await reload;

        Assert.AreEqual(3, replica.GetTable(TodoItem.Table).Count);
    }

    [TestMethod]
    public async Task A_Reload_Replays_Only_What_The_Writer_Appended()
    {
        // Without a checkpoint in between, a reload applies the new log records to the rows the replica holds instead
        // of rebuilding every table: a row no record touched is still the object the replica handed out before.
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        var writerTodos = writer.GetTable(TodoItem.Table);
        var untouched = Make("untouched");
        var edited = Make("edited");
        var dropped = Make("dropped");
        writerTodos.Insert(untouched);
        writerTodos.Insert(edited);
        writerTodos.Insert(dropped);
        await writer.FlushAsync();

        await using var replica = await OpenReplicaAsync(storage);
        var rows = replica.GetTable(TodoItem.Table);
        var before = rows.Get(untouched.Id)!;

        writerTodos.Upsert(new TodoItem { Id = edited.Id, Title = "renamed", Done = true });
        writerTodos.Delete(dropped.Id);
        var added = Make("added");
        writerTodos.Insert(added);
        await writer.FlushAsync();
        await replica.ReloadAsync();

        Assert.AreSame(before, rows.Get(untouched.Id), "A row no new record touched is kept, not decoded again.");
        Assert.AreEqual("renamed", rows.Get(edited.Id)!.Title);
        Assert.IsFalse(rows.TryGet(dropped.Id, out _));
        Assert.AreEqual("added", rows.Get(added.Id)!.Title);
        Assert.AreEqual(3, rows.Count);
        Assert.AreEqual(1, rows.CountBy(TodoItem.Indexes.Done, true));
        Assert.AreEqual(2, rows.CountBy(TodoItem.Indexes.Done, false));
        Assert.IsEmpty(replica.VerifyIntegrity());

        // A reload with nothing new changes nothing.
        await replica.ReloadAsync();
        Assert.AreSame(before, rows.Get(untouched.Id));
        Assert.AreEqual(3, rows.Count);
    }

    [TestMethod]
    public async Task A_Reload_After_A_Checkpoint_Rebuilds_And_The_Next_One_Replays_Again()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        var writerTodos = writer.GetTable(TodoItem.Table);
        var first = Make("first");
        writerTodos.Insert(first);
        await writer.FlushAsync();

        await using var replica = await OpenReplicaAsync(storage);
        var rows = replica.GetTable(TodoItem.Table);
        var loaded = rows.Get(first.Id)!;

        writerTodos.Insert(Make("in the snapshot"));
        await writer.FlushAsync();
        await writer.CheckpointAsync();
        writerTodos.Insert(Make("in the new log"));
        await writer.FlushAsync();
        await replica.ReloadAsync();

        // A new generation cannot be diffed against the old one: the replica is rebuilt from it.
        Assert.AreNotSame(loaded, rows.Get(first.Id));
        Assert.AreEqual(3, rows.Count);
        Assert.IsFalse(await replica.HasNewerGenerationAsync());

        // From the new generation on, reloads replay its log again.
        var rebuilt = rows.Get(first.Id)!;
        writerTodos.Insert(Make("later"));
        await writer.FlushAsync();
        await replica.ReloadAsync();
        Assert.AreSame(rebuilt, rows.Get(first.Id));
        Assert.AreEqual(4, rows.Count);
    }

    [TestMethod]
    public async Task Reloads_Only_Move_Forward_Across_A_Torn_Tail_And_A_Repeated_Record()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        var writerTodos = writer.GetTable(TodoItem.Table);
        var counter = new TodoItem { Id = Guid.NewGuid(), Title = "0" };
        writerTodos.Insert(counter);
        await writer.FlushAsync();
        await using var replica = await OpenReplicaAsync(storage);
        var rows = replica.GetTable(TodoItem.Table);
        var wal = storage.Wal();

        for (var i = 1; i <= 3; i++)
        {
            writerTodos.Upsert(new TodoItem { Id = counter.Id, Title = i.ToString(CultureInfo.InvariantCulture) });
            await writer.FlushAsync();
            await replica.ReloadAsync();
            Assert.AreEqual(i.ToString(CultureInfo.InvariantCulture), rows.Get(counter.Id)!.Title);
        }

        // The writer is part-way through appending the next record: the replica reads up to the last whole one ...
        writerTodos.Upsert(new TodoItem { Id = counter.Id, Title = "4" });
        await writer.FlushAsync();
        var whole = storage.GetFile(wal)!;
        storage.SetFile(wal, whole[..^5]);
        await replica.ReloadAsync();
        Assert.AreEqual("3", rows.Get(counter.Id)!.Title);

        // ... and picks the record up once it is whole.
        storage.SetFile(wal, whole);
        await replica.ReloadAsync();
        Assert.AreEqual("4", rows.Get(counter.Id)!.Title);

        // A record a retried append wrote twice is applied once: the copy is skipped, and what follows it applies.
        storage.SetFile(wal, [.. whole, .. LastRecordOf(whole)]);
        writerTodos.Upsert(new TodoItem { Id = counter.Id, Title = "5" });
        await writer.FlushAsync();
        await replica.ReloadAsync();
        Assert.AreEqual("5", rows.Get(counter.Id)!.Title);
        Assert.AreEqual(1, rows.Count);
        Assert.IsEmpty(replica.VerifyIntegrity());
    }

    [TestMethod]
    public async Task A_Reload_Follows_A_Database_Deleted_And_Created_Again()
    {
        var storage = new BlazeDbInMemoryStorage();
        var writer = await OpenWriterAsync(storage);
        writer.GetTable(TodoItem.Table).Insert(Make("old"));
        await writer.FlushAsync();
        await using var replica = await OpenReplicaAsync(storage);
        await writer.DisposeAsync();

        await BlazeDbDatabase.DeleteAsync(storage);
        await using var recreated = await OpenWriterAsync(storage);
        recreated.GetTable(TodoItem.Table).Insert(Make("new"));
        await recreated.FlushAsync();
        await replica.ReloadAsync();

        // The new database's log starts over at commit 1: it is loaded whole, never replayed onto the old rows.
        Assert.AreEqual("new", replica.GetTable(TodoItem.Table).Scan().Single().Title);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(7)]
    [DataRow(42)]
    public async Task A_Replica_Reloading_As_It_Goes_Matches_One_Opened_Afresh(int seed)
    {
        // Random writes, flushes and checkpoints: after every reload the replica - replaying tails, or rebuilding after a
        // checkpoint - holds exactly what a replica opened from storage at that moment holds, indexes included.
        var random = new Random(seed);
        var storage = new BlazeDbInMemoryStorage();
        await using var writer = await OpenWriterAsync(storage);
        var todos = writer.GetTable(TodoItem.Table);
        await using var replica = await OpenReplicaAsync(storage);
        var ids = Enumerable.Range(0, 12).Select(_ => Guid.NewGuid()).ToArray();
        string[] categories = ["home", "work", "errands"];

        for (var step = 0; step < 150; step++)
        {
            var id = ids[random.Next(ids.Length)];
            if (random.Next(4) == 0)
            {
                todos.Delete(id);
            }
            else
            {
                todos.Upsert(new TodoItem { Id = id, Title = "t" + step, Done = random.Next(2) == 0, Category = categories[random.Next(categories.Length)] });
            }

            if (random.Next(3) == 0)
            {
                await writer.FlushAsync();
                if (random.Next(8) == 0)
                {
                    await writer.CheckpointAsync();
                }
                await replica.ReloadAsync();
                await using var fresh = await OpenReplicaAsync(storage);
                AssertSameRows(fresh.GetTable(TodoItem.Table), replica.GetTable(TodoItem.Table), categories);
                Assert.IsEmpty(replica.VerifyIntegrity());
            }
        }

        static void AssertSameRows(BlazeDbTable<Guid, TodoItem> expected, BlazeDbTable<Guid, TodoItem> actual, string[] categories)
        {
            Assert.AreEqual(expected.Count, actual.Count);
            foreach (var row in expected.Scan())
            {
                var other = actual.Get(row.Id);
                Assert.IsNotNull(other);
                Assert.AreEqual((row.Title, row.Done, row.Category), (other.Title, other.Done, other.Category));
            }
            Assert.AreEqual(expected.CountBy(TodoItem.Indexes.Done, true), actual.CountBy(TodoItem.Indexes.Done, true));
            foreach (var category in categories)
            {
                Assert.AreEqual(expected.Lookup(TodoItem.Indexes.Category, category).Count(), actual.Lookup(TodoItem.Indexes.Category, category).Count());
            }
        }
    }

    /// <summary>The bytes of the last record in a log: magic, length, LSN, checksum and payload.</summary>
    private static byte[] LastRecordOf(byte[] wal)
    {
        var start = wal.AsSpan().LastIndexOf("BLZR"u8);
        return wal[start..];
    }

    /// <summary>Lets a test hold a read open while the writer changes the files underneath it.</summary>
    private sealed class GatedStorage : IBlazeDbStorage
    {
        private readonly BlazeDbInMemoryStorage _inner = new();

        public Func<string, Task>? BeforeRead { get; set; }

        public async ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default)
        {
            if (BeforeRead is { } wait)
            {
                await wait(name);
            }
            return await _inner.ReadAsync(name, cancellationToken);
        }

        public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) =>
            _inner.WriteAtomicAsync(name, data, cancellationToken);

        public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default) =>
            _inner.AppendAsync(name, data, cancellationToken);

        public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default) =>
            _inner.DeleteAsync(name, cancellationToken);
    }

    /// <summary>Records every mutating call so a test can assert a replica stays passive.</summary>
    private sealed class RecordingStorage : IBlazeDbStorage
    {
        private readonly BlazeDbInMemoryStorage _inner = new();

        public List<string> Writes { get; } = [];

        public ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) =>
            _inner.ReadAsync(name, cancellationToken);

        public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Writes.Add("write:" + name);
            return _inner.WriteAtomicAsync(name, data, cancellationToken);
        }

        public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Writes.Add("append:" + name);
            return _inner.AppendAsync(name, data, cancellationToken);
        }

        public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default)
        {
            Writes.Add("delete:" + name);
            return _inner.DeleteAsync(name, cancellationToken);
        }
    }
}
