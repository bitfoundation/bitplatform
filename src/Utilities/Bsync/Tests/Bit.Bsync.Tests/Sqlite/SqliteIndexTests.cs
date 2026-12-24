using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>ADR-018 in SQLite: index rows are maintained and used, rebuilt when the declared set changes, and never trusted when stale.</summary>
[TestClass]
public sealed class SqliteIndexTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static BsyncRecordUpdate<BsyncConformanceDocument> Put(string id, string title, bool dirty = false) =>
        new(id, _ => new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = id, Title = title }, dirty ? null : new BsyncConformanceDocument { Id = id, Title = title }, dirty) { BaseVersion = dirty ? null : 1, LocalRevision = dirty ? 1 : 0 });

    private static async Task<string[]> Ids(IBsyncLocalStore<BsyncConformanceDocument> store, BsyncIndexQuery<BsyncConformanceDocument> query) =>
        [.. (await store.QueryIndexAsync(query, null, 100)).Select(d => d.Id)];

    private async Task<long> ScalarAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={_database.Path}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    [TestMethod(DisplayName = "ADR-018: queries read the index rows (one per declared index and live record) instead of the collection")]
    public async Task RowsAreMaintainedAndUsed()
    {
        var store = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
        await store.UpdateAsync([Put("a", "x"), Put("b", "y"), Put("c", "z")]);
        await store.UpdateAsync([new("c", r => r! with { Current = new BsyncConformanceDocument { Id = "c", Title = "z", Deleted = true } })]);

        Assert.AreEqual(6, await ScalarAsync("SELECT COUNT(*) FROM bs_index")); // 2 live records × 3 indexes; the tombstone has none
        await ScalarAsync("DELETE FROM bs_index WHERE name = 'title' AND id_key = CAST(X'0062' AS BLOB)");

        Assert.AreSequenceEqual(["a"], await Ids(store, BsyncLocalStoreIndexConformance.Title.All())); // "b" lost its row, so the index is what was read
        Assert.AreEqual(1, await store.CountIndexAsync(BsyncLocalStoreIndexConformance.Title.All()));
    }

    [TestMethod(DisplayName = "ADR-018 I17: a schema 4 database upgrades in place; keys are built on open and pending work is kept")]
    public async Task Schema4Upgrades()
    {
        var plain = await _database.OpenConformanceAsync();
        await plain.UpdateAsync([Put("a", "b"), Put("b", "a", dirty: true)]);
        BsyncSqliteStorePool.Release(_database.Path);
        await ScalarAsync("DROP TABLE bs_index; ALTER TABLE bs_records DROP COLUMN rejection_arguments; ALTER TABLE bs_records DROP COLUMN conflict_earlier; ALTER TABLE bs_records DROP COLUMN sent_generation; ALTER TABLE bs_records DROP COLUMN confirmed_revision; DELETE FROM bs_meta WHERE key = 'indexes'; DELETE FROM bs_meta WHERE collection = '' AND key = 'schema_version'; PRAGMA user_version = 4; SELECT 0");

        var indexed = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);

        Assert.AreEqual(BsyncSqliteLocalStore<BsyncConformanceDocument>.SchemaVersion, (int)await ScalarAsync("PRAGMA user_version"));
        Assert.AreSequenceEqual(["b", "a"], await Ids(indexed, BsyncLocalStoreIndexConformance.Title.All()));
        Assert.AreEqual(6, await ScalarAsync("SELECT COUNT(*) FROM bs_index"));
        Assert.IsTrue((await indexed.GetAsync("b"))!.IsDirty);
        Assert.AreEqual(1, await indexed.CountDirtyAsync());
    }

    [TestMethod(DisplayName = "ADR-018: a new index version rebuilds the keys on open")]
    public async Task VersionChangeRebuilds()
    {
        var v1 = BsyncIndex<BsyncConformanceDocument>.Create("rank", d => d.Title, version: 1);
        var store = await _database.OpenConformanceAsync([v1]);
        await store.UpdateAsync([Put("a", "1"), Put("b", "2"), Put("c", "3")]);
        Assert.AreSequenceEqual(["a", "b", "c"], await Ids(store, v1.All()));

        var v2 = BsyncIndex<BsyncConformanceDocument>.Create("rank", d => -int.Parse(d.Title, System.Globalization.CultureInfo.InvariantCulture), version: 2);
        var reopened = await _database.OpenConformanceAsync([v2]);

        Assert.AreSequenceEqual(["c", "b", "a"], await Ids(reopened, v2.All()));
        Assert.AreEqual(3, await ScalarAsync("SELECT COUNT(*) FROM bs_index"));
    }

    [TestMethod(DisplayName = "ADR-018 I02: a writer that does not maintain the indexes makes them unusable; queries stay correct, and the next indexed open rebuilds")]
    public async Task ForeignWriterInvalidates()
    {
        var indexed = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
        await indexed.UpdateAsync([Put("a", "b")]);
        var plain = await _database.OpenConformanceAsync();
        await plain.UpdateAsync([Put("b", "a")]);

        Assert.AreSequenceEqual(["b", "a"], await Ids(indexed, BsyncLocalStoreIndexConformance.Title.All())); // evaluated in memory, still complete
        await ScalarAsync("DELETE FROM bs_index");
        Assert.AreSequenceEqual(["b", "a"], await Ids(indexed, BsyncLocalStoreIndexConformance.Title.All())); // the rows are not used any more

        var rebuilt = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
        Assert.AreEqual(6, await ScalarAsync("SELECT COUNT(*) FROM bs_index"));
        Assert.AreSequenceEqual(["b", "a"], await Ids(rebuilt, BsyncLocalStoreIndexConformance.Title.All()));
    }
}
