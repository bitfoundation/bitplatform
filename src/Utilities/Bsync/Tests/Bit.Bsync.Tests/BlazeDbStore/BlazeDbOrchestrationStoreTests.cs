using Bit.BlazeDb;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>O19: the orchestration store on BlazeDb, as <see cref="OrchestrationStoreTests"/> runs it on SQLite.</summary>
[TestClass]
public sealed class BlazeDbOrchestrationStoreTests
{
    private readonly BsyncAccountScope _account = new("app", "test", "alice");
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 10, 16, 0, 0, 0, TimeSpan.Zero));

    private static Task<BlazeDbDatabase> OpenDatabaseAsync(IBlazeDbStorage storage) =>
        BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, FlushInterval = TimeSpan.FromHours(1) }.AddBsyncReplicaTables().AddBsyncOrchestrationTables()).AsTask();

    private Task<BsyncBlazeDbOrchestrationStore> OpenAsync(BlazeDbDatabase database, BsyncAccountScope? account = null) =>
        BsyncBlazeDbOrchestrationStore.OpenAsync(database, account ?? _account, _time);

    [TestMethod]
    public async Task FailedBatchChangesNothing()
    {
        await using var database = await OpenDatabaseAsync(new BlazeDbInMemoryStorage());
        await using var store = await OpenAsync(database);
        Assert.IsTrue(await store.TryWriteAsync([new("a", null, "original")]));
        Assert.IsFalse(await store.TryWriteAsync([new("b", null, "new"), new("a", null, "overwrite")]));
        Assert.IsNull(await store.ReadAsync("b"));
        Assert.AreEqual("original", (await store.ReadAsync("a"))!.Payload);
        var original = (await store.ReadAsync("a"))!;
        Assert.IsTrue(await store.TryWriteAsync([new("a", original.Revision, null), new("b", null, "new")]));
        Assert.IsNull(await store.ReadAsync("a"));
        Assert.IsTrue(await store.TryWriteAsync([new("a", null, "recreated")]));
        Assert.IsFalse(await store.TryWriteAsync([new("a", original.Revision, "stale")]));
    }

    [TestMethod]
    public async Task FencesRejectExpiredAndSupersededOwners()
    {
        await using var database = await OpenDatabaseAsync(new BlazeDbInMemoryStorage());
        await using var store = await OpenAsync(database);
        var now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        Assert.IsTrue(await store.TryWriteAsync([new("lease", null, "first", now + 1000)]));
        var fence = new BsyncOrchestrationFence("lease", "first");
        Assert.IsTrue(await store.TryWriteAsync([new("progress", null, "step1")], fence));
        var progress = (await store.ReadAsync("progress"))!;
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.IsFalse(await store.TryWriteAsync([new("progress", progress.Revision, "stale")], fence));
        var old = (await store.ReadAsync("lease"))!;
        Assert.AreEqual(now + 1000, old.ExpiresAtUnixMilliseconds);
        Assert.IsTrue(await store.TryWriteAsync([new("lease", old.Revision, "second", now + 3000)]));
        Assert.IsFalse(await store.TryWriteAsync([new("progress", progress.Revision, null)], fence));
        Assert.IsTrue(await store.TryWriteAsync([new("progress", progress.Revision, "step2")], new("lease", "second")));
    }

    [TestMethod]
    public async Task PagesAreBoundedOrdinalAndCancelBeforeWriting()
    {
        await using var database = await OpenDatabaseAsync(new BlazeDbInMemoryStorage());
        await using var store = await OpenAsync(database);
        Assert.IsTrue(await store.TryWriteAsync([new("jobs/a", null, "a"), new("jobs/A", null, "A"), new("jobs/z", null, "z"), new("other/a", null, "other"), new("jobs", null, "bare")]));
        var first = await store.ReadPageAsync("jobs/", null, 2);
        Assert.AreSequenceEqual(new[] { "jobs/A", "jobs/a" }, first.Select(r => r.Key));
        Assert.AreEqual("jobs/z", Assert.ContainsSingle(await store.ReadPageAsync("jobs/", first[^1].Key, 2)).Key);
        Assert.IsEmpty(await store.ReadPageAsync("jobs/", "zzz", 2));
        Assert.AreSequenceEqual(new[] { "jobs/A", "jobs/a" }, (await store.ReadPageAsync("jobs/", "aaa", 2)).Select(r => r.Key)); // afterKey before the prefix
        Assert.AreSequenceEqual(new[] { "jobs", "jobs/A", "jobs/a", "jobs/z", "other/a" }, (await store.ReadPageAsync("", null, 1000)).Select(r => r.Key));
        using var stopped = new CancellationTokenSource();
        stopped.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => store.TryWriteAsync([new("never", null, "value")], cancellationToken: stopped.Token));
        Assert.IsNull(await store.ReadAsync("never"));
    }

    [TestMethod(DisplayName = "O19: orchestration metadata persists across sessions, isolates accounts and lives next to the replicas")]
    public async Task PersistsAndIsolatesAccountsAcrossSessions()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using (var database = await OpenDatabaseAsync(storage))
        {
            await using var replica = await BsyncBlazeDbLocalStore<BsyncConformanceDocument>.OpenAsync(
                new BsyncBlazeDbLocalStoreOptions { Database = database, Collection = "notes" },
                BsyncConformanceJsonContext.Default.BsyncConformanceDocument);
            await using var initial = await OpenAsync(database);
            Assert.IsTrue(await initial.TryWriteAsync([new("work", null, "durable")]));
        }

        // Every acknowledged write was flushed: a database opened again from storage holds it.
        await using var reopened = await OpenDatabaseAsync(storage);
        await using var store = await OpenAsync(reopened);
        var current = (await store.ReadAsync("work"))!;
        Assert.AreEqual("durable", current.Payload);
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => Task.Run(() => store.TryWriteAsync([new("work", current.Revision, i.ToString())]))));
        Assert.AreEqual(1, outcomes.Count(x => x));
        await using var other = await OpenAsync(reopened, new("app", "test", "bob"));
        Assert.IsNull(await other.ReadAsync("work"));
        Assert.IsTrue(await other.TryWriteAsync([new("work", null, "bob")]));
        await store.DeleteAllAsync();
        Assert.IsNull(await store.ReadAsync("work"));
        Assert.AreEqual("bob", (await other.ReadAsync("work"))!.Payload);
        Assert.IsEmpty(await store.ReadPageAsync("", null, 1000), "The table's own version row is never an account's record.");
    }

    [TestMethod(DisplayName = "O19: a write whose flush fails is taken back and throws; nothing of it reaches storage")]
    public async Task FailedFlushTakesTheWriteBack()
    {
        var storage = new FailingStorage();
        await using var database = await OpenDatabaseAsync(storage);
        await using var store = await OpenAsync(database);
        Assert.IsTrue(await store.TryWriteAsync([new("kept", null, "before")]));
        var kept = (await store.ReadAsync("kept"))!;

        storage.Failing = true;
        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.TryWriteAsync([new("kept", kept.Revision, "lost"), new("added", null, "lost")]));
        Assert.AreEqual("error", error.Reason);
        Assert.AreEqual(kept, await store.ReadAsync("kept"));
        Assert.IsNull(await store.ReadAsync("added"));

        storage.Quota = true;
        Assert.AreEqual("quota", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.TryWriteAsync([new("added", null, "lost")]))).Reason);

        storage.Failing = false;
        await database.FlushAsync();
        await using var reopened = await OpenDatabaseAsync(storage.Copy());
        await using var again = await OpenAsync(reopened);
        Assert.AreEqual("before", (await again.ReadAsync("kept"))!.Payload);
        Assert.IsNull(await again.ReadAsync("added"));
    }

    [TestMethod]
    public async Task NewerSchemaIsRefusedWithoutChangingIt()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using (var database = await OpenDatabaseAsync(storage))
        {
            await using var original = await OpenAsync(database);
            Assert.IsTrue(await original.TryWriteAsync([new("work", null, "keep")]));
            await original.RequireFeatureVersionAsync(3);
            database.GetTable(BsyncBlazeDbOrchestrationRow.Table).Upsert(new BsyncBlazeDbOrchestrationRow { Key = "\u001fversion", Account = "", Name = "version", Revision = "r", Payload = "4" });
            Assert.AreEqual("outdated", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => original.ReadAsync("work"))).Reason);
            Assert.AreEqual("outdated", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => original.TryWriteAsync([new("work", null, "x")]))).Reason);
        }

        await using var reopened = await OpenDatabaseAsync(storage);
        Assert.AreEqual("outdated", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => OpenAsync(reopened))).Reason);
        var rows = reopened.GetTable(BsyncBlazeDbOrchestrationRow.Table);
        Assert.AreEqual("4", rows.Get("\u001fversion")!.Payload);
        Assert.AreEqual(2, rows.Count);
    }

    [TestMethod]
    public async Task FeatureVersionIsAPermanentBarrier()
    {
        await using var database = await OpenDatabaseAsync(new BlazeDbInMemoryStorage());
        await using var store = await OpenAsync(database);
        var rows = database.GetTable(BsyncBlazeDbOrchestrationRow.Table);
        Assert.AreEqual("1", rows.Get("\u001fversion")!.Payload);
        await store.RequireFeatureVersionAsync(2);
        await store.RequireFeatureVersionAsync(1);
        Assert.AreEqual("2", rows.Get("\u001fversion")!.Payload);
        await store.RequireFeatureVersionAsync(3);
        Assert.AreEqual("outdated", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.RequireFeatureVersionAsync(4))).Reason);
        Assert.AreEqual("3", rows.Get("\u001fversion")!.Payload);
    }

    [TestMethod]
    public async Task LeaseExpiresAndOldDisposalPreservesSuccessor()
    {
        await using var database = await OpenDatabaseAsync(new BlazeDbInMemoryStorage());
        await using var store = await OpenAsync(database);
        var first = await BsyncExecutionLease.TryAcquireAsync(store, "lease", TimeSpan.FromSeconds(3), _time);
        Assert.IsNotNull(first);
        Assert.IsNull(await BsyncExecutionLease.TryAcquireAsync(store, "lease", TimeSpan.FromSeconds(3), _time));
        _time.Advance(TimeSpan.FromSeconds(4));
        Assert.IsTrue(first.Lost.IsCancellationRequested);
        await using var second = await BsyncExecutionLease.TryAcquireAsync(store, "lease", TimeSpan.FromSeconds(3), _time);
        Assert.IsNotNull(second);
        await first.DisposeAsync();
        Assert.IsTrue(await store.TryWriteAsync([new("progress", null, "successor")], second.Fence));
        Assert.IsFalse(await store.TryWriteAsync([new("stale", null, "no")], first.Fence));
    }

    [TestMethod(DisplayName = "O19: a database without the table, or a read-only replica, is refused with what to do")]
    public async Task MissingTableAndReadOnlyReplicaAreRefused()
    {
        var storage = new BlazeDbInMemoryStorage();
        await using (var plain = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = new BlazeDbInMemoryStorage() }.AddBsyncReplicaTables()))
        {
            var missing = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => OpenAsync(plain));
            Assert.Contains("AddBsyncOrchestrationTables", missing.Message);
        }

        await using (var writer = await OpenDatabaseAsync(storage))
        {
            await using var store = await OpenAsync(writer);
        }

        await using var replica = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, ReadOnly = true }.AddBsyncOrchestrationTables());
        Assert.AreEqual("blocked", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => OpenAsync(replica))).Reason);
    }

    [TestMethod(DisplayName = "O19: the orchestration store works on BlazeDb's file backend (desktop, Blazor Hybrid)")]
    public async Task WorksOnFiles()
    {
        await using var files = new BlazeDbTestDatabase(files: true);
        var folder = Path.Combine(files.Directory, "orchestration");
        using (var storage = new BlazeDbFileStorage(folder))
        {
            await using var database = await OpenDatabaseAsync(storage);
            await using var store = await OpenAsync(database);
            Assert.IsTrue(await store.TryWriteAsync([new("work", null, "on disk")]));
        }

        using var again = new BlazeDbFileStorage(folder);
        await using var reopened = await OpenDatabaseAsync(again);
        await using var reread = await OpenAsync(reopened);
        Assert.AreEqual("on disk", (await reread.ReadAsync("work"))!.Payload);
    }

    /// <summary>In-memory storage that can be made to fail every write, as a full or broken disk does.</summary>
    private sealed class FailingStorage : IBlazeDbEnumerableStorage
    {
        private readonly BlazeDbInMemoryStorage _inner = new();

        public bool Failing { get; set; }

        public bool Quota { get; set; }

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
