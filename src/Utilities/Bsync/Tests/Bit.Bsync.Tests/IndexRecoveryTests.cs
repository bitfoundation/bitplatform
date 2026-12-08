using Bit.Bsync.Tests.Sqlite;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Plan item P11: without usable stored index keys a walk evaluates the collection once, not once per page, and a store
/// that declares the index rebuilds keys another writer left unusable, at most once a minute.
/// </summary>
[TestClass]
public sealed class IndexRecoveryTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [TestMethod(DisplayName = "P11: an index walk without stored keys evaluates the collection once, not once per page")]
    public async Task FallbackWalkMaterializesOnce()
    {
        var store = new InterceptingStore<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone)); // declares no index
        await store.UpdateAsync(Enumerable.Range(0, 1000)
            .Select(i => new BsyncRecordUpdate<Note>($"n{i:D4}", _ => new BsyncRecord<Note>(new Note { Id = $"n{i:D4}", Title = $"t{999 - i:D4}" }, null, false)))
            .ToList());
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, "node")),
            CreateTransport = _ => new ServerRefTransport(InMemorySyncServerRef.Create()),
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromHours(1),
        });
        var collection = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("a"));
        var byTitle = BsyncIndex<Note>.Create("title", n => n.Title);

        var page = await collection.QueryAsync(new BsyncQuery<Note> { Index = byTitle.All(), Where = n => n.Id.EndsWith('7'), Limit = 50 });

        Assert.AreEqual(50, page.Count);
        Assert.AreEqual("n0997", page[0].Id); // smallest title first
        Assert.AreEqual(1, store.IndexQueries);
    }

    private static BsyncRecordUpdate<BsyncConformanceDocument> Put(string id, string title) =>
        new(id, _ => new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(1, 0, "n") }, null, false));

    [TestMethod(DisplayName = "P11: a store declaring the index rebuilds keys another writer made unusable, at most once a minute")]
    public async Task UnusableKeysAreRebuiltOnDemand()
    {
        var indexed = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
        var plain = await _database.OpenConformanceAsync();
        var title = BsyncLocalStoreIndexConformance.Title;
        await indexed.UpdateAsync([Put("a", "x")]);
        Assert.IsTrue(await indexed.PrepareIndexAsync(title));

        await plain.UpdateAsync([Put("b", "y")]); // cannot keep keys of indexes it does not know: marks them unusable
        var rebuilt = await indexed.PrepareIndexAsync(title);
        var found = await indexed.QueryIndexAsync(title.All(), null, 10);
        await plain.UpdateAsync([Put("c", "z")]);
        var again = await indexed.PrepareIndexAsync(title);

        Assert.IsTrue(rebuilt);
        Assert.AreSequenceEqual(["a", "b"], found.Select(d => d.Id).Order(StringComparer.Ordinal));
        Assert.IsFalse(again); // rebuilt less than a minute ago: queries fall back instead of rebuilding in turn
        Assert.IsFalse(await plain.PrepareIndexAsync(title));
    }
}
