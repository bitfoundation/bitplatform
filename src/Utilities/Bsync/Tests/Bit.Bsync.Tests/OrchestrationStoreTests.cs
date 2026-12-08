using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class OrchestrationStoreTests
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"bsync-orchestration-{Guid.NewGuid():N}.db");
    private readonly BsyncAccountScope _account = new("app", "test", "alice");
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 10, 16, 0, 0, 0, TimeSpan.Zero));
    [TestInitialize]
    public Task InitializeAsync() => Task.CompletedTask;
    [TestCleanup]
    public async Task DisposeAsync() => await BsyncSqliteStorePool.DeleteDatabaseAsync(_path);
    private async Task<IBsyncOrchestrationStore> Open(bool sqlite) => sqlite
        ? await BsyncSqliteOrchestrationStore.OpenAsync(_path, _account, timeProvider: _time)
        : new BsyncInMemoryOrchestrationStore(_time);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task FailedBatchChangesNothing(bool sqlite)
    {
        await using var store = await Open(sqlite);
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
    [DataRow(false)]
    [DataRow(true)]
    public async Task FencesRejectExpiredAndSupersededOwners(bool sqlite)
    {
        await using var store = await Open(sqlite);
        var now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        Assert.IsTrue(await store.TryWriteAsync([new("lease", null, "first", now + 1000)]));
        var fence = new BsyncOrchestrationFence("lease", "first");
        Assert.IsTrue(await store.TryWriteAsync([new("progress", null, "step1")], fence));
        var progress = (await store.ReadAsync("progress"))!;
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.IsFalse(await store.TryWriteAsync([new("progress", progress.Revision, "stale")], fence));
        var old = (await store.ReadAsync("lease"))!;
        Assert.IsTrue(await store.TryWriteAsync([new("lease", old.Revision, "second", now + 3000)]));
        Assert.IsFalse(await store.TryWriteAsync([new("progress", progress.Revision, null)], fence));
        Assert.IsTrue(await store.TryWriteAsync([new("progress", progress.Revision, "step2")], new("lease", "second")));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task PagesAreBoundedOrdinalAndCancelBeforeWriting(bool sqlite)
    {
        await using var store = await Open(sqlite);
        Assert.IsTrue(await store.TryWriteAsync([new("jobs/a", null, "a"), new("jobs/A", null, "A"), new("jobs/z", null, "z"), new("other/a", null, "other")]));
        var first = await store.ReadPageAsync("jobs/", null, 2);
        Assert.AreSequenceEqual(new[] { "jobs/A", "jobs/a" }, first.Select(r => r.Key));
        Assert.AreEqual("jobs/z", Assert.ContainsSingle(await store.ReadPageAsync("jobs/", first[^1].Key, 2)).Key);
        Assert.IsEmpty(await store.ReadPageAsync("jobs/", "zzz", 2));
        using var stopped = new CancellationTokenSource();
        stopped.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => store.TryWriteAsync([new("never", null, "value")], cancellationToken: stopped.Token));
        Assert.IsNull(await store.ReadAsync("never"));
    }

    [TestMethod]
    public async Task SQLitePersistsAndIsolatesAccountsAcrossInstances()
    {
        await using (var initial = await Open(true)) Assert.IsTrue(await initial.TryWriteAsync([new("work", null, "durable")]));
        await using var reopened = await Open(true);
        await using var competing = await Open(true);
        var current = (await reopened.ReadAsync("work"))!;
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => Task.Run(() =>
            (i % 2 == 0 ? reopened : competing).TryWriteAsync([new("work", current.Revision, i.ToString())]))));
        Assert.AreEqual(1, outcomes.Count(x => x));
        await using var other = await BsyncSqliteOrchestrationStore.OpenAsync(_path, new("app", "test", "bob"));
        Assert.IsNull(await other.ReadAsync("work"));
        Assert.IsTrue(await other.TryWriteAsync([new("work", null, "bob")]));
        await reopened.DeleteAllAsync();
        Assert.AreEqual("bob", (await other.ReadAsync("work"))!.Payload);
    }

    [TestMethod]
    public async Task NewerSchemaIsRefusedWithoutChangingIt()
    {
        await using (var original = await Open(true)) Assert.IsTrue(await original.TryWriteAsync([new("work", null, "keep")]));
        await using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE bs_orchestration_schema SET version=4";
        await command.ExecuteNonQueryAsync();
        Assert.AreEqual("outdated", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => Open(true))).Reason);
        command.CommandText = "SELECT payload FROM bs_orchestration_records";
        Assert.AreEqual("keep", await command.ExecuteScalarAsync());
        command.CommandText = "SELECT version FROM bs_orchestration_schema";
        Assert.AreEqual(4L, await command.ExecuteScalarAsync());
    }

    [TestMethod]
    public async Task LeaseExpiresAndOldDisposalPreservesSuccessor()
    {
        await using var store = await Open(true);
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

    [TestMethod]
    public void IdentityIncludesEveryBoundaryWithoutDelimiterCollisions()
    {
        Assert.AreEqual(new BsyncAccountScope("a", "bc", "d").StorageKey, new BsyncAccountScope("a", "bc", "d").StorageKey);
        Assert.AreNotEqual(new BsyncAccountScope("a", "bc", "d").StorageKey, new BsyncAccountScope("ab", "c", "d").StorageKey);
        Assert.AreNotEqual(_account.StorageKey, new BsyncAccountScope("app", "prod", "alice").StorageKey);
        Assert.AreNotEqual(_account.StorageKey, new BsyncAccountScope("app", "test", "alice", "org").StorageKey);
        Assert.ThrowsExactly<System.Text.EncoderFallbackException>(() => new BsyncAccountScope("app", "test", "\ud800"));
    }

    [TestMethod]
    public async Task SlowAcquisitionCannotReturnAnAlreadyExpiredLease()
    {
        await using var underlying = new BsyncInMemoryOrchestrationStore(_time);
        var slow = new DelayedWriteStore(underlying, () => _time.Advance(TimeSpan.FromSeconds(4)));
        Assert.IsNull(await BsyncExecutionLease.TryAcquireAsync(slow, "lease", TimeSpan.FromSeconds(3), _time));
        await using var successor = await BsyncExecutionLease.TryAcquireAsync(underlying, "lease", TimeSpan.FromSeconds(3), _time);
        Assert.IsNotNull(successor);
        Assert.IsFalse(successor.Lost.IsCancellationRequested);
    }
    private sealed class DelayedWriteStore(IBsyncOrchestrationStore inner, Action delay) : IBsyncOrchestrationStore
    {
        public Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default) => inner.ReadAsync(key, cancellationToken);
        public Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default) => inner.ReadPageAsync(prefix, afterKey, limit, cancellationToken);
        public async Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default)
        { var result = await inner.TryWriteAsync(mutations, fence, cancellationToken); delay(); return result; }
        public Task DeleteAllAsync(CancellationToken cancellationToken = default) => inner.DeleteAllAsync(cancellationToken);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
