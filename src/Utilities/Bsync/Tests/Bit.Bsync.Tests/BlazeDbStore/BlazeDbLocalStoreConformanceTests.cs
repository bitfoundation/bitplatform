using Bit.Bsync.Tests.Conformance;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>O19: the shared store contract on the BlazeDb store, on BlazeDb's in-memory backend.</summary>
[TestClass]
public sealed class BlazeDbMemoryConformanceTests : LocalStoreConformanceTests, IAsyncDisposable
{
    private readonly BlazeDbTestDatabase _database = new(files: false);

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync() =>
        await _database.OpenConformanceAsync();

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync() =>
        await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);

    public ValueTask DisposeAsync() => _database.DisposeAsync();
}

/// <summary>O19: the shared store contract on the BlazeDb store, on BlazeDb's file backend (desktop and Blazor Hybrid).</summary>
[TestClass]
public sealed class BlazeDbFileConformanceTests : LocalStoreConformanceTests, IAsyncDisposable
{
    private readonly BlazeDbTestDatabase _database = new(files: true);

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync() =>
        await _database.OpenConformanceAsync();

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync() =>
        await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);

    public ValueTask DisposeAsync() => _database.DisposeAsync();
}

/// <summary>
/// O19: the shared store contract on a collection of a database that also holds another collection's replica, with its
/// indexes: neither may show through, nor be touched.
/// </summary>
[TestClass]
public sealed class BlazeDbNeighbourConformanceTests : LocalStoreConformanceTests, IAsyncDisposable
{
    private readonly BlazeDbTestDatabase _database = new(files: false);
    private Task? _seeded;

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync()
    {
        await (_seeded ??= SeedAsync());
        return await _database.OpenConformanceAsync();
    }

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync()
    {
        await (_seeded ??= SeedAsync());
        return await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
    }

    [TestCleanup]
    public async Task NeighbourIsUntouchedAsync()
    {
        if (_seeded is null)
        {
            return;
        }

        var other = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, collection: "other");
        Assert.AreEqual("other's", (await other.GetAsync("a"))!.Current.Title);
        Assert.AreEqual(1, await other.CountLiveAsync());
        Assert.AreEqual(1, await other.CountDirtyAsync());
        Assert.AreEqual(new BsyncCheckpoint("other-checkpoint"), (await other.GetCursorAsync()).Checkpoint);
        Assert.AreEqual(1, await other.CountIndexAsync(BsyncLocalStoreIndexConformance.Title.Equal("other's")));
    }

    private async Task SeedAsync()
    {
        var other = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, collection: "other");
        await other.UpdateAsync(
            [new("a", _ => new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = "a", Title = "other's" }, null, IsDirty: true) { LocalRevision = 1 })],
            new BsyncReplicaCursor(new BsyncCheckpoint("other-checkpoint"), 7, false));
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();
}
