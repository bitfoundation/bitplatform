using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class LocalReadModelTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(10);
    private static async IAsyncEnumerable<BsyncReadModelRow> Rows(int count, string payload = "v1", [EnumeratorCancellation] CancellationToken token = default)
    {
        for (var i = 0; i < count; i++)
        { token.ThrowIfCancellationRequested(); yield return new(i.ToString(System.Globalization.CultureInfo.InvariantCulture), payload); }
        await Task.CompletedTask;
    }

    [TestMethod]
    public async Task FailedBuildRetainsActiveAndRestartReconcilesRemovalsAndSchema()
    {
        var path = Path.Combine(Path.GetTempPath(), "bsync-read-model-" + Guid.NewGuid().ToString("N") + ".db");
        var account = new BsyncAccountScope("test", "local", "alice");
        try
        {
            await using (var store = await BsyncSqliteOrchestrationStore.OpenAsync(path, account))
            {
                var model = new BsyncLocalReadModel(store, "tasks");
                Assert.IsTrue(await model.RebuildAsync("1", "epoch1/snapshot1", Rows(3), Budget));
                var original = (await model.OpenActiveAsync())!;
                async IAsyncEnumerable<BsyncReadModelRow> Interrupted()
                {
                    await foreach (var row in Rows(130, "v2")) yield return row;
                    throw new IOException("Process stopped before snapshot completion.");
                }
                await Assert.ThrowsExactlyAsync<IOException>(() => model.RebuildAsync("2", "epoch1/snapshot2", Interrupted(), Budget));
                var status = await model.GetStatusAsync();
                Assert.IsNotNull(status.BuildingGeneration);
                Assert.AreEqual(128, status.AppliedRows);
                Assert.AreEqual(original.Generation, status.Active);
                Assert.AreEqual(3, (await original.ReadPageAsync(10)).Rows.Count);
            }
            await using (var store = await BsyncSqliteOrchestrationStore.OpenAsync(path, account))
            {
                var model = new BsyncLocalReadModel(store, "tasks");
                var old = (await model.OpenActiveAsync())!;
                Assert.AreEqual(128, (await model.GetStatusAsync()).AppliedRows);
                // A source reset and schema migration are full reconciliations; missing IDs do not linger.
                Assert.IsTrue(await model.RebuildAsync("2", "epoch2/snapshot1", Rows(1, "reset"), Budget));
                var current = (await model.OpenActiveAsync())!;
                Assert.AreEqual("2", current.Generation.SchemaVersion);
                Assert.AreEqual("epoch2/snapshot1", current.Generation.SourceVersion);
                Assert.AreEqual("reset", Assert.ContainsSingle((await current.ReadPageAsync(10)).Rows).Payload);
                Assert.AreEqual(3, (await old.ReadPageAsync(10)).Rows.Count);
                Assert.IsNull((await model.GetStatusAsync()).BuildingGeneration);
                // A complete empty snapshot reconciles every deletion.
                Assert.IsTrue(await model.RebuildAsync("2", "epoch2/snapshot2", Rows(0), Budget));
                Assert.IsEmpty((await (await model.OpenActiveAsync())!.ReadPageAsync(10)).Rows);
            }
        }
        finally { BsyncSqliteStorePool.Release(path); File.Delete(path); File.Delete(path + "-wal"); File.Delete(path + "-shm"); }
    }

    [TestMethod]
    public async Task CompetingBuildIsExcludedAndCanceledBuildDoesNotActivate()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var model = new BsyncLocalReadModel(store, "tasks");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async IAsyncEnumerable<BsyncReadModelRow> Blocked([EnumeratorCancellation] CancellationToken token = default)
        {
            entered.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            yield return new("never", "visible");
        }
        using var stop = new CancellationTokenSource();
        var building = model.RebuildAsync("1", "captured", Blocked(), Budget, stop.Token);
        await entered.Task;
        Assert.IsFalse(await new BsyncLocalReadModel(store, "tasks").RebuildAsync("1", "other", Rows(1), Budget));
        Assert.IsNull(await model.OpenActiveAsync());
        stop.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => building);
        Assert.IsNull(await model.OpenActiveAsync());
        Assert.IsTrue(await model.RebuildAsync("1", "next", Rows(1), Budget));
    }

    [TestMethod]
    public async Task SnapshotPagesRemainStableAcrossActivationAndRejectForeignContinuation()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var model = new BsyncLocalReadModel(store, "tasks");
        Assert.IsTrue(await model.RebuildAsync("1", "snapshot1", Rows(257), Budget));
        var old = (await model.OpenActiveAsync())!;
        var first = await old.ReadPageAsync(100);
        Assert.IsTrue(await model.RebuildAsync("1", "snapshot2", Rows(1, "new"), Budget));
        var current = (await model.OpenActiveAsync())!;
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => current.ReadPageAsync(100, first.Continuation));
        var second = await old.ReadPageAsync(100, first.Continuation);
        var third = await old.ReadPageAsync(100, second.Continuation);
        var all = first.Rows.Concat(second.Rows).Concat(third.Rows).ToArray();
        Assert.AreEqual(257, all.Select(r => r.Id).Distinct().Count());
        AssertEx.All(all, r => Assert.AreEqual("v1", r.Payload));
        Assert.IsNull(third.Continuation);
    }

    /// <summary>Counts single-record reads.</summary>
    private sealed class CountingStore(IBsyncOrchestrationStore inner) : IBsyncOrchestrationStore
    {
        public int Reads;

        public Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Reads);
            return inner.ReadAsync(key, cancellationToken);
        }

        public Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default) =>
            inner.ReadPageAsync(prefix, afterKey, limit, cancellationToken);

        public Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default) =>
            inner.TryWriteAsync(mutations, fence, cancellationToken);

        public Task DeleteAllAsync(CancellationToken cancellationToken = default) => inner.DeleteAllAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    [TestMethod(DisplayName = "P14: staging a generation does not read every row back before writing it")]
    public async Task StagingDoesNotReadEachRow()
    {
        var store = new CountingStore(new BsyncInMemoryOrchestrationStore());
        var model = new BsyncLocalReadModel(store, "tasks");

        Assert.IsTrue(await model.RebuildAsync("1", "snapshot", Rows(1000), Budget));

        Assert.IsInRange(1, 40, store.Reads); // a few per 128-row batch for the state record, never one per row
        Assert.AreEqual(1000, (await (await model.OpenActiveAsync())!.ReadPageAsync(1000)).Rows.Count);
    }

    [TestMethod]
    public async Task DuplicateSourceIdentityAcrossBatchesCannotActivate()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var model = new BsyncLocalReadModel(store, "tasks");
        async IAsyncEnumerable<BsyncReadModelRow> Duplicates()
        {
            await foreach (var row in Rows(128)) yield return row;
            yield return new("0", "changed");
        }
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => model.RebuildAsync("1", "invalid", Duplicates(), Budget));
        Assert.IsNull(await model.OpenActiveAsync());
        Assert.AreEqual(128, (await model.GetStatusAsync()).AppliedRows);
    }

    [TestMethod]
    public async Task NewerMetadataRefusedWithoutMutationAndModelsAreIsolated()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var model = new BsyncLocalReadModel(store, "tasks");
        Assert.IsTrue(await model.RebuildAsync("1", "snapshot", Rows(1), Budget));
        Assert.IsNull(await new BsyncLocalReadModel(store, "other").OpenActiveAsync());
        var state = Assert.ContainsSingle(r => r.Key.EndsWith("/state", StringComparison.Ordinal), await store.ReadPageAsync("read-model/", null, 10));
        Assert.IsTrue(await store.TryWriteAsync([new(state.Key, state.Revision, "{\"FormatVersion\":99}")]));
        var unsupported = await store.ReadAsync(state.Key);
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => model.RebuildAsync("1", "new", Rows(1), Budget));
        Assert.AreEqual(unsupported, await store.ReadAsync(state.Key));
    }
}
