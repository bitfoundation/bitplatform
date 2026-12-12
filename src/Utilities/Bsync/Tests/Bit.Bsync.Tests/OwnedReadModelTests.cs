using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class OwnedReadModelTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "bsync-owned-model-" + Guid.NewGuid().ToString("N"));
    private readonly BsyncAccountScope _account = new("tests", "local", "alice");
    private BsyncLocalReadModel Model(IBsyncOrchestrationStore store) => new(store, "tasks", _account, new BsyncFileAccountResourceLock(_directory));
    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
    private static async IAsyncEnumerable<BsyncReadModelRow> Rows(int count, bool fail = false)
    {
        for (var i = 0; i < count; i++) yield return new(i.ToString(System.Globalization.CultureInfo.InvariantCulture), "payload");
        await Task.CompletedTask;
        if (fail) throw new IOException("Interrupted source snapshot.");
    }

    [TestMethod]
    public async Task LiveReadersProtectRetiredGenerationAndDisposalPermitsBoundedCollection()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var model = Model(store);
        Assert.IsTrue(await model.RebuildAsync("1", "one", Rows(20), TimeSpan.FromSeconds(10)));
        var old = (await model.OpenActiveAsync())!;
        Assert.IsTrue(await Model(store).RebuildAsync("1", "two", Rows(1), TimeSpan.FromSeconds(10)));
        var held = await Model(store).CollectRetiredAsync(rowLimit: 7);
        Assert.AreEqual(1, held.ProtectedGenerations);
        Assert.AreEqual(0, held.RemovedRows);
        Assert.AreEqual(20, (await old.ReadPageAsync(100)).Rows.Count);
        await old.DisposeAsync();
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => old.ReadPageAsync(1));
        var removed = 0;
        for (var i = 0; i < 10; i++)
        {
            var result = await Model(store).CollectRetiredAsync(rowLimit: 7);
            Assert.IsInRange(0, 7, result.RemovedRows);
            removed += result.RemovedRows;
        }
        Assert.AreEqual(20, removed);
        await using var active = (await model.OpenActiveAsync())!;
        Assert.ContainsSingle((await active.ReadPageAsync(10)).Rows);
    }

    [TestMethod]
    public async Task RetentionBudgetRefusesStagingUntilProtectedOldGenerationCanBeCollected()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var model = new BsyncLocalReadModel(store, "limited", _account, new BsyncFileAccountResourceLock(_directory), retention: new() { MaximumRows = 3 });
        await model.RebuildAsync("1", "first", Rows(2), TimeSpan.FromSeconds(10));
        var old = (await model.OpenActiveAsync())!;
        await model.RebuildAsync("1", "second", Rows(1), TimeSpan.FromSeconds(10));
        await Assert.ThrowsExactlyAsync<BsyncReadModelCapacityException>(() => model.RebuildAsync("1", "third", Rows(1), TimeSpan.FromSeconds(10)));
        Assert.AreEqual("second", (await model.GetStatusAsync()).Active!.SourceVersion);
        Assert.AreEqual(3, (await model.GetStorageStatusAsync(TimeSpan.FromSeconds(5))).Rows);
        await old.DisposeAsync(); await model.CollectRetiredAsync();
        Assert.IsTrue(await model.RebuildAsync("1", "third", Rows(1), TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public async Task AbortedLatestBuildCanBeCollectedAtGenerationCeilingWithoutStartingAnotherBuild()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var model = new BsyncLocalReadModel(store, "limited-abort", _account, new BsyncFileAccountResourceLock(_directory),
            retention: new() { MaximumGenerations = 1, MaximumRows = 128 });
        await Assert.ThrowsExactlyAsync<IOException>(() => model.RebuildAsync("1", "broken", Rows(128, true), TimeSpan.FromSeconds(5)));
        await Assert.ThrowsExactlyAsync<BsyncReadModelCapacityException>(() => model.RebuildAsync("1", "retry", Rows(1), TimeSpan.FromSeconds(5)));
        Assert.AreEqual(128, (await model.CollectRetiredAsync(rowLimit: 200)).RemovedRows);
        Assert.IsNull((await model.GetStatusAsync()).BuildingGeneration);
        Assert.IsTrue(await model.RebuildAsync("1", "retry", Rows(1), TimeSpan.FromSeconds(5)));
    }

    [TestMethod]
    public async Task AbortedBuildsAreIndexedAndLegacySnapshotsRemainUntouched()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var legacy = new BsyncLocalReadModel(store, "tasks");
        await legacy.RebuildAsync("1", "legacy", Rows(3), TimeSpan.FromSeconds(10));
        await using var legacyReader = (await legacy.OpenActiveAsync())!;
        var model = Model(store);
        for (var i = 0; i < 3; i++)
            await Assert.ThrowsExactlyAsync<IOException>(() => model.RebuildAsync("1", "broken", Rows(130, true), TimeSpan.FromSeconds(10)));
        await model.RebuildAsync("1", "done", Rows(2), TimeSpan.FromSeconds(10));
        var removed = 0;
        for (var i = 0; i < 20; i++) removed += (await model.CollectRetiredAsync(rowLimit: 64)).RemovedRows;
        Assert.AreEqual(384, removed);
        Assert.AreEqual(3, (await legacyReader.ReadPageAsync(10)).Rows.Count);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => legacy.CollectRetiredAsync());
    }
}
