namespace Bit.BlazeDb.Tests;

/// <summary>
/// Speculative transactions on a read-only replica (<see cref="BlazeDbDatabase.BeginSpeculativeTransaction"/>): writes
/// apply to memory, are read back like any transaction's, and are always rolled back - never journaled, never on storage,
/// never announced.
/// </summary>
[TestClass]
public class SpeculativeTransactionTests
{
    private static async Task<(BlazeDbDatabase Writer, BlazeDbDatabase Replica, TodoItem Kept, TodoItem Edited, TodoItem Dropped)> OpenAsync(IBlazeDbStorage storage)
    {
        var writer = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, FlushInterval = TimeSpan.FromHours(1) }.AddTable(TodoItem.Table));
        var todos = writer.GetTable(TodoItem.Table);
        var kept = new TodoItem { Id = Guid.NewGuid(), Title = "kept", Category = "home" };
        var edited = new TodoItem { Id = Guid.NewGuid(), Title = "edited", Category = "home" };
        var dropped = new TodoItem { Id = Guid.NewGuid(), Title = "dropped", Category = "work", Done = true };
        todos.Insert(kept);
        todos.Insert(edited);
        todos.Insert(dropped);
        await writer.FlushAsync();
        var replica = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, ReadOnly = true }.AddTable(TodoItem.Table));
        return (writer, replica, kept, edited, dropped);
    }

    [TestMethod]
    public async Task Writes_Are_Read_Back_Inside_And_Leave_No_Trace_After()
    {
        var storage = new BlazeDbInMemoryStorage();
        var (writer, replica, kept, edited, dropped) = await OpenAsync(storage);
        await using var _w = writer;
        await using var _r = replica;
        var rows = replica.GetTable(TodoItem.Table);
        var objects = rows.Scan().ToDictionary(row => row.Id);
        var added = new TodoItem { Id = Guid.NewGuid(), Title = "added", Category = "work" };

        using (var speculative = replica.BeginSpeculativeTransaction())
        {
            Assert.IsTrue(speculative.IsSpeculative);
            rows.Insert(added);
            rows.Upsert(new TodoItem { Id = edited.Id, Title = "renamed", Category = "work", Done = true });
            rows.Delete(dropped.Id);

            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual("renamed", rows.Get(edited.Id)!.Title);
            Assert.IsFalse(rows.TryGet(dropped.Id, out _));
            Assert.AreEqual(2, rows.Lookup(TodoItem.Indexes.Category, "work").Count());
            Assert.AreEqual(1, rows.CountBy(TodoItem.Indexes.Done, true));
        }

        Assert.AreEqual(3, rows.Count);
        foreach (var row in rows.Scan())
        {
            Assert.AreSame(objects[row.Id], row, "Every row is the object it was before.");
        }
        Assert.IsFalse(rows.TryGet(added.Id, out _));
        Assert.AreEqual(2, rows.Lookup(TodoItem.Indexes.Category, "home").Count());
        Assert.AreEqual(1, rows.Lookup(TodoItem.Indexes.Category, "work").Count());
        Assert.AreEqual(1, rows.CountBy(TodoItem.Indexes.Done, true));
        Assert.IsEmpty(replica.VerifyIntegrity());
        Assert.AreEqual("kept", rows.Get(kept.Id)!.Title);
    }

    [TestMethod]
    public async Task Nothing_Reaches_Storage_Or_Another_Reader()
    {
        var storage = new CountingStorage();
        var (writer, replica, _, edited, _) = await OpenAsync(storage);
        await using var w = writer;
        await using var r = replica;
        await using var other = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, ReadOnly = true }.AddTable(TodoItem.Table));
        storage.Writes = 0;

        using (replica.BeginSpeculativeTransaction())
        {
            replica.GetTable(TodoItem.Table).Upsert(new TodoItem { Id = edited.Id, Title = "speculative" });
            replica.GetTable(TodoItem.Table).Insert(new TodoItem { Id = Guid.NewGuid(), Title = "speculative" });
            await replica.FlushAsync();
        }
        await replica.FlushAsync();
        await other.ReloadAsync();
        await replica.ReloadAsync();

        Assert.AreEqual(0, storage.Writes, "A speculative transaction writes nothing.");
        Assert.AreEqual("edited", other.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
        Assert.AreEqual("edited", replica.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
        Assert.AreEqual(3, replica.GetTable(TodoItem.Table).Count);

        // The writer goes on from where it was: the replica's speculative writes took no log sequence number.
        writer.GetTable(TodoItem.Table).Upsert(new TodoItem { Id = edited.Id, Title = "from the writer" });
        await writer.FlushAsync();
        await replica.ReloadAsync();
        Assert.AreEqual("from the writer", replica.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
    }

    [TestMethod]
    public async Task Commit_Rolls_Back_And_Throws()
    {
        var storage = new BlazeDbInMemoryStorage();
        var (writer, replica, _, edited, _) = await OpenAsync(storage);
        await using var _w = writer;
        await using var _r = replica;
        var rows = replica.GetTable(TodoItem.Table);

        var speculative = replica.BeginSpeculativeTransaction();
        rows.Upsert(new TodoItem { Id = edited.Id, Title = "never" });
        Assert.ThrowsExactly<InvalidOperationException>(speculative.Commit);
        speculative.Dispose();

        Assert.AreEqual("edited", rows.Get(edited.Id)!.Title);
        Assert.IsFalse(replica.HasActiveTransaction);
        Assert.ThrowsExactly<InvalidOperationException>(() => rows.Upsert(new TodoItem { Id = edited.Id, Title = "after" }), "Outside one, the replica refuses writes again.");
    }

    [TestMethod]
    public async Task Only_A_Replica_Begins_One_And_Only_One_At_A_Time()
    {
        var storage = new BlazeDbInMemoryStorage();
        var (writer, replica, _, _, _) = await OpenAsync(storage);
        await using var _w = writer;
        await using var _r = replica;

        Assert.ThrowsExactly<InvalidOperationException>(() => writer.BeginSpeculativeTransaction());
        await using (var memory = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions().AddTable(TodoItem.Table)))
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => memory.BeginSpeculativeTransaction());
        }

        using (replica.BeginSpeculativeTransaction())
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => replica.BeginSpeculativeTransaction());
            Assert.ThrowsExactly<InvalidOperationException>(() => replica.BeginTransaction());
        }
        Assert.ThrowsExactly<InvalidOperationException>(() => replica.BeginTransaction());
        Assert.ThrowsExactly<InvalidOperationException>(() => replica.RunInTransaction(() => { }));
    }

    [TestMethod]
    public async Task Units_And_Savepoints_Work_Inside()
    {
        var storage = new BlazeDbInMemoryStorage();
        var (writer, replica, kept, edited, dropped) = await OpenAsync(storage);
        await using var _w = writer;
        await using var _r = replica;
        var rows = replica.GetTable(TodoItem.Table);

        using var speculative = replica.BeginSpeculativeTransaction();
        replica.RunInTransaction(() => rows.Upsert(new TodoItem { Id = edited.Id, Title = "unit" }));
        Assert.ThrowsExactly<InvalidOperationException>(() => replica.RunInTransaction(() =>
        {
            rows.Delete(kept.Id);
            throw new InvalidOperationException("the unit fails");
        }));
        var savepoint = speculative.CreateSavepoint();
        rows.Delete(dropped.Id);
        speculative.RollbackTo(savepoint);

        Assert.AreEqual("unit", rows.Get(edited.Id)!.Title, "A unit that completed stays in the transaction.");
        Assert.IsTrue(rows.TryGet(kept.Id, out _), "A failed unit took back its own writes.");
        Assert.IsTrue(rows.TryGet(dropped.Id, out _), "Rolling back to a savepoint took back what followed it.");

        speculative.Rollback();
        Assert.AreEqual("edited", rows.Get(edited.Id)!.Title);
    }

    [TestMethod]
    public async Task No_Change_Is_Announced()
    {
        var storage = new BlazeDbInMemoryStorage();
        var (writer, replica, _, edited, _) = await OpenAsync(storage);
        await using var _w = writer;
        await using var _r = replica;
        var rows = replica.GetTable(TodoItem.Table);
        var heard = 0;
        replica.Changed += (_, _) => heard++;
        rows.Changed += (_, _) => heard++;

        using (replica.BeginSpeculativeTransaction())
        {
            rows.Upsert(new TodoItem { Id = edited.Id, Title = "quiet" });
            replica.RunInTransaction(() => rows.Insert(new TodoItem { Id = Guid.NewGuid(), Title = "quiet" }));
        }

        Assert.AreEqual(0, heard);
    }

    [TestMethod]
    public async Task Reloading_And_Exporting_Wait_For_It_To_End()
    {
        var storage = new BlazeDbInMemoryStorage();
        var (writer, replica, _, edited, _) = await OpenAsync(storage);
        await using var _w = writer;
        await using var _r = replica;
        writer.GetTable(TodoItem.Table).Upsert(new TodoItem { Id = edited.Id, Title = "from the writer" });
        await writer.FlushAsync();

        using (replica.BeginSpeculativeTransaction())
        {
            replica.GetTable(TodoItem.Table).Upsert(new TodoItem { Id = edited.Id, Title = "speculative" });
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await replica.ReloadAsync());
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await replica.ExportAsync(new MemoryStream()));
            Assert.AreEqual("speculative", replica.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
        }

        Assert.AreEqual("edited", replica.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
        await replica.ReloadAsync();
        Assert.AreEqual("from the writer", replica.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
    }

    [TestMethod]
    public async Task A_Reload_Already_Reading_Does_Not_Land_Under_One()
    {
        // The reload checked for a transaction before it went to storage; one that opened meanwhile must not have its
        // rows replaced underneath it, or rolling it back would bring back rows that are no longer there.
        var gate = new TaskCompletionSource();
        var storage = new CountingStorage();
        var (writer, replica, _, edited, _) = await OpenAsync(storage);
        await using var _w = writer;
        await using var _r = replica;
        writer.GetTable(TodoItem.Table).Upsert(new TodoItem { Id = edited.Id, Title = "from the writer" });
        await writer.FlushAsync();

        storage.BeforeRead = _ => gate.Task;
        var reload = replica.ReloadAsync().AsTask();
        using (replica.BeginSpeculativeTransaction())
        {
            replica.GetTable(TodoItem.Table).Upsert(new TodoItem { Id = edited.Id, Title = "speculative" });
            storage.BeforeRead = null;
            gate.SetResult();
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => reload);
            Assert.AreEqual("speculative", replica.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
        }

        Assert.AreEqual("edited", replica.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
        await replica.ReloadAsync();
        Assert.AreEqual("from the writer", replica.GetTable(TodoItem.Table).Get(edited.Id)!.Title);
        Assert.IsEmpty(replica.VerifyIntegrity());
    }

    [TestMethod]
    public async Task Disposing_The_Replica_Rolls_It_Back()
    {
        var storage = new CountingStorage();
        var (writer, replica, _, _, _) = await OpenAsync(storage);
        await using var _w = writer;
        storage.Writes = 0;

        var speculative = replica.BeginSpeculativeTransaction();
        replica.GetTable(TodoItem.Table).Insert(new TodoItem { Id = Guid.NewGuid(), Title = "gone" });
        await replica.DisposeAsync();

        Assert.ThrowsExactly<ObjectDisposedException>(speculative.Commit);
        Assert.AreEqual(0, storage.Writes);
    }

    /// <summary>Counts mutating calls, and lets a test hold reads.</summary>
    private sealed class CountingStorage : IBlazeDbStorage
    {
        private readonly BlazeDbInMemoryStorage _inner = new();

        public int Writes;

        public Func<string, Task>? BeforeRead { get; set; }

        public async ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default)
        {
            if (BeforeRead is { } wait)
            {
                await wait(name);
            }
            return await _inner.ReadAsync(name, cancellationToken);
        }

        public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Writes);
            return _inner.WriteAtomicAsync(name, data, cancellationToken);
        }

        public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Writes);
            return _inner.AppendAsync(name, data, cancellationToken);
        }

        public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Writes);
            return _inner.DeleteAsync(name, cancellationToken);
        }
    }
}
