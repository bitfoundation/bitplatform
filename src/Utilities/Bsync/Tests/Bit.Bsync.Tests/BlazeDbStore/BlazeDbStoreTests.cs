using System.Text;
using Bit.BlazeDb;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>O19: what the BlazeDb store guarantees beyond the shared contract: persistence, durability, layout and keys.</summary>
[TestClass]
public sealed class BlazeDbStoreTests
{
    private static BsyncRecordUpdate<Note> Write(string id, string title, long wall = 5) =>
        new(id, _ => new BsyncRecord<Note>(new Note { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(wall, 0, "n") }, null, IsDirty: true) { LocalRevision = 1 });

    private static Task<BsyncBlazeDbLocalStore<Note>> OpenAsync(BlazeDbDatabase database, BsyncBlazeDbDurability durability = BsyncBlazeDbDurability.Flushed, IEnumerable<BsyncIndex<Note>>? indexes = null) =>
        BsyncBlazeDbLocalStore<Note>.OpenAsync(new BsyncBlazeDbLocalStoreOptions { Database = database, Collection = "notes", Durability = durability }, NoteJsonContext.Default.Note, indexes ?? []);

    private static string NewFolder() => Path.Combine(Path.GetTempPath(), "bsync-blazedb-tests", Guid.NewGuid().ToString("N"));

    private static void DeleteFolder(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Opens the database in <paramref name="folder"/> with Bsync's tables; dispose the database, then the storage.</summary>
    private static async Task<(BlazeDbDatabase Database, BlazeDbFileStorage Storage)> OpenFilesAsync(string folder, TimeSpan? flushInterval = null)
    {
        var storage = new BlazeDbFileStorage(folder);
        var options = new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncReplicaTables();
        if (flushInterval is { } interval)
        {
            options.FlushInterval = interval;
        }

        return (await BlazeDbDatabase.OpenAsync(options), storage);
    }

    [TestMethod(DisplayName = "O19: records, cursor, clock high-water mark and identity survive closing and reopening the files")]
    public async Task ReplicaSurvivesReopen()
    {
        var folder = NewFolder();
        try
        {
            BsyncReplicaIdentity identity;
            var (database, storage) = await OpenFilesAsync(folder);
            using (storage)
            await using (database)
            {
                var store = await OpenAsync(database);
                identity = await store.GetReplicaIdentityAsync();
                await store.UpdateAsync([Write("a", "first", wall: 9), Write("b", "second")], new BsyncReplicaCursor(new BsyncCheckpoint("cp-7"), 3, Resnapshot: true));
            }

            (database, storage) = await OpenFilesAsync(folder);
            using (storage)
            await using (database)
            {
                var store = await OpenAsync(database);
                Assert.AreEqual(identity, await store.GetReplicaIdentityAsync());
                Assert.AreEqual("first", (await store.GetAsync("a"))!.Current.Title);
                Assert.AreEqual(2, await store.CountDirtyAsync());
                Assert.AreEqual(new BsyncReplicaCursor(new BsyncCheckpoint("cp-7"), 3, Resnapshot: true), await store.GetCursorAsync());
                Assert.AreEqual(new BsyncHlcTimestamp(9, 0, "n"), await store.GetClockHighWaterAsync());
            }
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    [TestMethod(DisplayName = "O19 I01: a Flushed write is on storage when it returns; a Background one only after BlazeDb's flush interval")]
    [DataRow(BsyncBlazeDbDurability.Flushed, true)]
    [DataRow(BsyncBlazeDbDurability.Background, false)]
    public async Task FlushedWritesAreOnStorageWhenAcknowledged(BsyncBlazeDbDurability durability, bool expectedOnStorage)
    {
        var folder = NewFolder();
        var copy = NewFolder();
        try
        {
            // A flush interval no test outlives: only the store's own flush can put the write on storage.
            var (database, storage) = await OpenFilesAsync(folder, TimeSpan.FromHours(1));
            using (storage)
            await using (database)
            {
                var store = await OpenAsync(database, durability);
                await database.FlushAsync(); // the open (schema, identity) itself
                await store.UpdateAsync([Write("a", "acknowledged")]);

                // What a crash right now would leave: the files as they are, while the writer still runs.
                Directory.CreateDirectory(copy);
                foreach (var file in Directory.GetFiles(folder).Where(f => Path.GetFileName(f) != "writer.lock"))
                {
                    await using var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    await using var target = File.Create(Path.Combine(copy, Path.GetFileName(file)));
                    await source.CopyToAsync(target);
                }
            }

            var (crashed, crashedStorage) = await OpenFilesAsync(copy);
            using (crashedStorage)
            await using (crashed)
            {
                var store = await OpenAsync(crashed);
                Assert.AreEqual(expectedOnStorage, await store.GetAsync("a") is not null);
            }
        }
        finally
        {
            DeleteFolder(folder);
            DeleteFolder(copy);
        }
    }

    [TestMethod(DisplayName = "O19 I03: a write whose flush fails is taken back and throws; nothing of it reaches storage")]
    public async Task FailedFlushTakesTheWriteBack()
    {
        var storage = new FailingStorage();
        await using var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, FlushInterval = TimeSpan.FromHours(1) }.AddBsyncReplicaTables());
        var store = await OpenAsync(database, indexes: [BsyncIndex<Note>.Create("title", n => n.Title)]);
        await store.UpdateAsync([Write("a", "kept")], new BsyncReplicaCursor(new BsyncCheckpoint("cp-1"), 0, false));

        storage.Failing = true;
        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.UpdateAsync(
            [new("a", r => r! with { Current = new Note { Id = "a", Title = "lost", UpdatedAt = new BsyncHlcTimestamp(99, 0, "n") } }), Write("b", "lost")],
            new BsyncReplicaCursor(new BsyncCheckpoint("cp-2"), 0, false)));
        Assert.AreEqual("error", error.Reason);

        // Memory is as before the write: record, index entries, cursor and clock.
        Assert.AreEqual("kept", (await store.GetAsync("a"))!.Current.Title);
        Assert.IsNull(await store.GetAsync("b"));
        Assert.AreEqual(new BsyncCheckpoint("cp-1"), (await store.GetCursorAsync()).Checkpoint);
        Assert.AreEqual(new BsyncHlcTimestamp(5, 0, "n"), await store.GetClockHighWaterAsync());
        Assert.AreEqual(1, await store.CountIndexAsync(BsyncIndex<Note>.Create("title", n => n.Title).Equal("kept")));

        // Once storage works again both transactions reach it together: storage holds the state before the write too.
        storage.Failing = false;
        await database.FlushAsync();
        await using var reopened = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage.Copy() }.AddBsyncReplicaTables());
        var again = await OpenAsync(reopened);
        Assert.AreEqual("kept", (await again.GetAsync("a"))!.Current.Title);
        Assert.IsNull(await again.GetAsync("b"));
        Assert.AreEqual(new BsyncCheckpoint("cp-1"), (await again.GetCursorAsync()).Checkpoint);
    }

    [TestMethod(DisplayName = "O19: a quota refusal on flush is reported as quota, and the write is taken back")]
    public async Task QuotaRefusalIsReported()
    {
        var storage = new FailingStorage { Quota = true };
        await using var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, FlushInterval = TimeSpan.FromHours(1) }.AddBsyncReplicaTables());
        var store = await OpenAsync(database);

        storage.Failing = true;
        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.UpdateAsync([Write("a", "too much")]));

        Assert.AreEqual("quota", error.Reason);
        Assert.IsNull(await store.GetAsync("a"));
        storage.Failing = false;
    }

    [TestMethod(DisplayName = "O19: a database a newer Bsync wrote is refused as outdated and left unchanged")]
    public async Task NewerLayoutIsRefused()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using (var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncReplicaTables()))
        {
            await OpenAsync(database);
            database.GetTable(BsyncBlazeDbMetaRow.Table).Upsert(new BsyncBlazeDbMetaRow { Key = "\u001fschema", Collection = "", Name = "schema", Value = "2" });
        }

        await using var newer = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncReplicaTables());
        var before = newer.GetTable(BsyncBlazeDbMetaRow.Table).Scan().Select(r => r.Key + "=" + r.Value).Order().ToList();
        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => BsyncBlazeDbLocalStore<Note>.OpenAsync(
            new BsyncBlazeDbLocalStoreOptions { Database = newer, Collection = "other" }, NoteJsonContext.Default.Note));

        Assert.AreEqual("outdated", error.Reason);
        CollectionAssert.AreEqual(before, newer.GetTable(BsyncBlazeDbMetaRow.Table).Scan().Select(r => r.Key + "=" + r.Value).Order().ToList());
    }

    [TestMethod(DisplayName = "O19: a read-only replica database and a database without Bsync's tables are refused with the fix named")]
    public async Task UnusableDatabasesAreRefused()
    {
        var folder = NewFolder();
        try
        {
            var (database, storage) = await OpenFilesAsync(folder);
            using (storage)
            await using (database)
            {
                await OpenAsync(database);
            }

            using var readOnlyStorage = BlazeDbFileStorage.OpenReadOnly(folder)!;
            await using var replica = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = readOnlyStorage, ReadOnly = true }.AddBsyncReplicaTables());
            Assert.AreEqual("blocked", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => OpenAsync(replica))).Reason);

            await using var bare = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions());
            var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => OpenAsync(bare));
            Assert.Contains("AddBsyncReplicaTables", error.Message);
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    [TestMethod(DisplayName = "O19 ADR-018: index entries are rebuilt once for a new index set and kept for the same one")]
    public async Task IndexEntriesFollowTheDeclaredSet()
    {
        var title = BsyncIndex<Note>.Create("title", n => n.Title);
        var body = BsyncIndex<Note>.Create("body", n => n.Body);
        await using var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions().AddBsyncReplicaTables());

        var first = await OpenAsync(database, indexes: [title]);
        await first.UpdateAsync([Write("a", "x"), Write("b", "y")]);
        Assert.IsTrue(await first.PrepareIndexAsync(title));

        // Another set is rebuilt from the records at open, and serves both indexes from stored entries.
        var second = await OpenAsync(database, indexes: [title, body]);
        Assert.IsTrue(await second.PrepareIndexAsync(body));
        Assert.AreEqual(2, await second.CountIndexAsync(body.Equal("")));

        // A writer with the first set marks them unusable; queries still answer, in memory, until a rebuild.
        await first.UpdateAsync([Write("c", "z")]);
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, (await second.QueryIndexAsync(title.All(), null, 10)).Select(n => n.Id).ToArray());
        Assert.IsTrue(await second.PrepareIndexAsync(body));
        Assert.AreEqual(3, await second.CountIndexAsync(body.Equal("")));
    }

    [TestMethod(DisplayName = "O19: with BlazeDb's encrypted storage nothing of a document is in the files, and a wrong key cannot open them")]
    public async Task EncryptedAtRest()
    {
        var folder = NewFolder();
        var key = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
        try
        {
            async Task<(BlazeDbDatabase, BlazeDbEncryptedStorage)> OpenEncryptedAsync(byte[] withKey)
            {
                var storage = new BlazeDbEncryptedStorage(new BlazeDbFileStorage(folder), new BlazeDbAesGcmCipher(withKey), ownsCipher: true, ownsInner: true);
                try
                {
                    return (await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncReplicaTables()), storage);
                }
                catch
                {
                    storage.Dispose();
                    throw;
                }
            }

            var (database, storage) = await OpenEncryptedAsync(key);
            using (storage)
            await using (database)
            {
                var store = await OpenAsync(database);
                await store.UpdateAsync([Write("a", "very secret title")]);
            }

            foreach (var file in Directory.GetFiles(folder))
            {
                Assert.DoesNotContain("very secret", Encoding.UTF8.GetString(await File.ReadAllBytesAsync(file)));
            }

            (database, storage) = await OpenEncryptedAsync(key);
            using (storage)
            await using (database)
            {
                Assert.AreEqual("very secret title", (await (await OpenAsync(database)).GetAsync("a"))!.Current.Title);
            }

            var wrong = key.Select(b => (byte)(b ^ 0xFF)).ToArray();
            await Assert.ThrowsAsync<Exception>(() => OpenEncryptedAsync(wrong));
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    /// <summary>In-memory storage that can be made to fail every write, as a full or broken disk does.</summary>
    private sealed class FailingStorage : IBlazeDbEnumerableStorage
    {
        private readonly BlazeDbInMemoryStorage _inner = new();

        public bool Failing { get; set; }

        public bool Quota { get; init; }

        public BlazeDbInMemoryStorage Copy() => _inner.Clone();

        public ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) => _inner.ReadAsync(name, cancellationToken);

        public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Fail();
            return _inner.WriteAtomicAsync(name, data, cancellationToken);
        }

        public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
        {
            Fail();
            return _inner.AppendAsync(name, data, cancellationToken);
        }

        public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default) => _inner.DeleteAsync(name, cancellationToken);

        public ValueTask<IReadOnlyCollection<string>> ListAsync(CancellationToken cancellationToken = default) => _inner.ListAsync(cancellationToken);

        private void Fail()
        {
            if (Failing)
            {
                throw Quota ? new BlazeDbStorageQuotaExceededException(new BlazeDbStorageQuota(100, 100), 1) : new IOException("The disk is broken.");
            }
        }
    }
}
