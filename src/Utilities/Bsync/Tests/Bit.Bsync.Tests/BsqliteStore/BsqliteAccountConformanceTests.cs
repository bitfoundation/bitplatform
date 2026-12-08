using Bit.Bsync.Tests.Conformance;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BsqliteStore;

/// <summary>
/// O8: the shared store contract on an account's replica in a database that also holds an application table and another
/// account's replica of the same collection, with its indexes: neither may show through, nor be touched.
/// </summary>
[TestClass]
public sealed class BsqliteAccountConformanceTests : LocalStoreConformanceTests, IDisposable
{
    private readonly BsqliteTestDatabase _database = new();
    private Task? _seeded;

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync()
    {
        await (_seeded ??= SeedAsync());
        return await _database.OpenConformanceAsync(account: "alice");
    }

    protected override async Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync()
    {
        await (_seeded ??= SeedAsync());
        return await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, account: "alice");
    }

    [TestCleanup]
    public async Task NeighboursAreUntouchedAsync()
    {
        if (_seeded is null)
        {
            return;
        }

        var connection = await _database.SharedAsync();
        Assert.AreEqual(1L, await BsqliteTestDatabase.ScalarAsync(connection, "SELECT COUNT(*) FROM app_items"));
        var bob = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, account: "bob");
        Assert.AreEqual("bob's", (await bob.GetAsync("a"))!.Current.Title);
        Assert.AreEqual(1, await bob.CountLiveAsync());
    }

    private async Task SeedAsync()
    {
        var connection = await _database.SharedAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE app_items (id INTEGER PRIMARY KEY, name TEXT NOT NULL); INSERT INTO app_items (name) VALUES ('app');";
            await command.ExecuteNonQueryAsync();
        }

        var bob = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, account: "bob");
        await bob.UpdateAsync(
            [new("a", _ => new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = "a", Title = "bob's" }, null, IsDirty: true) { LocalRevision = 1 })],
            new BsyncReplicaCursor(new BsyncCheckpoint("bob-checkpoint"), 7, false));
    }

    public void Dispose() => _database.Dispose();
}
