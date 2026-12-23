using Bit.Bsqlite;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BsqliteStore;

/// <summary>O8: the orchestration store on Bsqlite, as <see cref="OrchestrationStoreTests"/> runs it on SQLite.</summary>
[TestClass]
public sealed class BsqliteOrchestrationStoreTests : IDisposable
{
    private readonly BsqliteTestDatabase _database = new();
    private readonly BsyncAccountScope _account = new("app", "test", "alice");
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 10, 16, 0, 0, 0, TimeSpan.Zero));

    public void Dispose() => _database.Dispose();

    private async Task<BsyncBsqliteOrchestrationStore> OpenAsync(BsyncAccountScope? account = null, BsqliteConnection? connection = null)
    {
        connection ??= await _database.SharedAsync();
        return await BsyncBsqliteOrchestrationStore.OpenAsync(_ => ValueTask.FromResult(connection), account ?? _account, _time);
    }

    [TestMethod]
    public async Task FailedBatchChangesNothing()
    {
        await using var store = await OpenAsync();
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
        await using var store = await OpenAsync();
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
    public async Task PagesAreBoundedOrdinalAndCancelBeforeWriting()
    {
        await using var store = await OpenAsync();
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

    [TestMethod(DisplayName = "O8: orchestration metadata persists across sessions, isolates accounts and lives next to the replicas")]
    public async Task PersistsAndIsolatesAccountsAcrossSessions()
    {
        var replica = await _database.OpenConformanceAsync(account: "alice");
        await using (var initial = await OpenAsync()) Assert.IsTrue(await initial.TryWriteAsync([new("work", null, "durable")]));
        await using var reopened = await OpenAsync(connection: await _database.ConnectAsync());
        await using var competing = await OpenAsync(connection: await _database.ConnectAsync());
        var current = (await reopened.ReadAsync("work"))!;
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => Task.Run(() =>
            (i % 2 == 0 ? reopened : competing).TryWriteAsync([new("work", current.Revision, i.ToString())]))));
        Assert.AreEqual(1, outcomes.Count(x => x));
        await using var other = await OpenAsync(new("app", "test", "bob"));
        Assert.IsNull(await other.ReadAsync("work"));
        Assert.IsTrue(await other.TryWriteAsync([new("work", null, "bob")]));
        await reopened.DeleteAllAsync();
        Assert.AreEqual("bob", (await other.ReadAsync("work"))!.Payload);
        Assert.AreEqual(BsyncBsqliteLocalStore<BsyncConformanceDocument>.SchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture), await BsqliteTestDatabase.ScalarAsync(await _database.SharedAsync(), "SELECT value FROM bs_meta WHERE collection = '' AND key = 'schema_version'"), "The orchestration tables leave the replicas' schema version alone.");
        Assert.AreEqual(0L, await BsqliteTestDatabase.ScalarAsync(await _database.SharedAsync(), "PRAGMA user_version"), "Neither store sets the application's user_version.");
        Assert.AreEqual(0, await replica.CountLiveAsync());
    }

    [TestMethod]
    public async Task NewerSchemaIsRefusedWithoutChangingIt()
    {
        await using (var original = await OpenAsync()) Assert.IsTrue(await original.TryWriteAsync([new("work", null, "keep")]));
        var connection = await _database.ConnectAsync();
        await BsqliteTestDatabase.ScalarAsync(connection, "UPDATE bs_orchestration_schema SET version=4");
        Assert.AreEqual("outdated", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => OpenAsync(connection: connection))).Reason);
        Assert.AreEqual("keep", await BsqliteTestDatabase.ScalarAsync(connection, "SELECT payload FROM bs_orchestration_records"));
        Assert.AreEqual(4L, await BsqliteTestDatabase.ScalarAsync(connection, "SELECT version FROM bs_orchestration_schema"));
    }

    [TestMethod]
    public async Task FeatureVersionIsAPermanentBarrier()
    {
        await using var store = await OpenAsync();
        await store.RequireFeatureVersionAsync(2);
        await store.RequireFeatureVersionAsync(1);
        Assert.AreEqual(2L, await BsqliteTestDatabase.ScalarAsync(await _database.SharedAsync(), "SELECT version FROM bs_orchestration_schema"));
        await store.RequireFeatureVersionAsync(3);
        Assert.AreEqual("outdated", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.RequireFeatureVersionAsync(4))).Reason);
        Assert.AreEqual(3L, await BsqliteTestDatabase.ScalarAsync(await _database.SharedAsync(), "SELECT version FROM bs_orchestration_schema"));
    }

    [TestMethod]
    public async Task LeaseExpiresAndOldDisposalPreservesSuccessor()
    {
        await using var store = await OpenAsync();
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
}
