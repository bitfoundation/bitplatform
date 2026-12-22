using Bit.Bsqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BsqliteStore;

/// <summary>O8: what the Bsqlite store adds to the store contract: one database with the application, accounts, the SQLite store's format.</summary>
[TestClass]
public sealed class BsqliteStoreTests : IDisposable
{
    private readonly BsqliteTestDatabase _database = new();

    /// <summary>Bsync's schema version: a row of its own metadata, not the database's user_version.</summary>
    private const string SchemaVersionRow = "SELECT value FROM bs_meta WHERE collection = '' AND key = 'schema_version'";

    private static readonly string SchemaVersionText = BsyncBsqliteLocalStore<BsyncConformanceDocument>.SchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public void Dispose() => _database.Dispose();

    private static BsyncRecordUpdate<BsyncConformanceDocument> Put(string id, string title) =>
        new(id, _ => new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = id, Title = title }, null, IsDirty: true) { LocalRevision = 1 });

    [TestMethod(DisplayName = "O8: Bsync's tables live next to the application's in one database, and its schema version in Bsync's metadata")]
    public async Task SharesTheApplicationsDatabase()
    {
        var connection = await _database.SharedAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE products (id INTEGER PRIMARY KEY, name TEXT NOT NULL); INSERT INTO products (name) VALUES ('widget');";
            await command.ExecuteNonQueryAsync();
        }

        var store = await _database.OpenConformanceAsync(account: "alice");
        await store.UpdateAsync([Put("n1", "first")]);

        Assert.AreEqual(SchemaVersionText, await BsqliteTestDatabase.ScalarAsync(connection, SchemaVersionRow));
        Assert.AreEqual(0L, await BsqliteTestDatabase.ScalarAsync(connection, "PRAGMA user_version"), "Bsync leaves user_version to the application.");
        Assert.AreEqual("widget", await BsqliteTestDatabase.ScalarAsync(connection, "SELECT name FROM products"));
        Assert.AreEqual(3L, await BsqliteTestDatabase.ScalarAsync(connection, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('bs_meta', 'bs_records', 'bs_index')"));
        Assert.AreEqual("first", (await store.GetAsync("n1"))!.Current.Title);
    }

    [TestMethod(DisplayName = "O8: the application's PRAGMA user_version is its own: Bsync neither refuses nor changes it")]
    public async Task LeavesTheApplicationsUserVersionAlone()
    {
        var connection = await _database.SharedAsync();
        await BsqliteTestDatabase.ScalarAsync(connection, "PRAGMA user_version = 3");

        var store = await _database.OpenConformanceAsync();
        await store.UpdateAsync([Put("n1", "first")]);
        await BsqliteTestDatabase.ScalarAsync(connection, "PRAGMA user_version = 4");
        await store.DisposeAsync();
        var reopened = await _database.OpenConformanceAsync(connection: await _database.ConnectAsync());

        Assert.AreEqual("first", (await reopened.GetAsync("n1"))!.Current.Title);
        Assert.AreEqual(4L, await BsqliteTestDatabase.ScalarAsync(connection, "PRAGMA user_version"));
        Assert.AreEqual(SchemaVersionText, await BsqliteTestDatabase.ScalarAsync(connection, SchemaVersionRow));
    }

    [TestMethod(DisplayName = "O8: a database an earlier Bsync wrote, with its version only in user_version, moves it into Bsync's metadata and hands user_version back")]
    [DataRow(BsyncBsqliteLocalStore<BsyncConformanceDocument>.SchemaVersion, DisplayName = "current schema")]
    [DataRow(4, DisplayName = "schema 4")]
    public async Task MovesAnEarlierUserVersionIntoItsMetadata(int earlier)
    {
        var store = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
        await store.UpdateAsync([Put("a", "kept")], new BsyncReplicaCursor(new BsyncCheckpoint("cp-1"), 2, false));
        var identity = await store.GetReplicaIdentityAsync();
        await store.DisposeAsync();
        var connection = await _database.SharedAsync();
        // What an earlier Bsync left: no version row, the version in user_version (and, below schema 5, no index table).
        var downgrade = earlier < 5
            ? "DROP TABLE bs_index; ALTER TABLE bs_records DROP COLUMN rejection_arguments; ALTER TABLE bs_records DROP COLUMN conflict_earlier; ALTER TABLE bs_records DROP COLUMN sent_generation; ALTER TABLE bs_records DROP COLUMN confirmed_revision; DELETE FROM bs_meta WHERE key = 'indexes'; "
            : string.Empty;
        await BsqliteTestDatabase.ScalarAsync(connection, downgrade + $"DELETE FROM bs_meta WHERE collection = '' AND key = 'schema_version'; PRAGMA user_version = {earlier}; SELECT 0");

        var reopened = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, connection: await _database.ConnectAsync());

        Assert.AreEqual("kept", (await reopened.GetAsync("a"))!.Current.Title);
        Assert.AreEqual("cp-1", (await reopened.GetCursorAsync()).Checkpoint.Value);
        Assert.AreEqual(identity, await reopened.GetReplicaIdentityAsync());
        Assert.AreEqual(SchemaVersionText, await BsqliteTestDatabase.ScalarAsync(connection, SchemaVersionRow));
        Assert.AreEqual(0L, await BsqliteTestDatabase.ScalarAsync(connection, "PRAGMA user_version"), "user_version is handed back to the application.");

        // From now on the application may use user_version: Bsync reads its own row.
        await BsqliteTestDatabase.ScalarAsync(connection, "PRAGMA user_version = 1");
        var again = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, connection: await _database.ConnectAsync());
        Assert.AreEqual("kept", (await again.GetAsync("a"))!.Current.Title);
        Assert.AreEqual(1L, await BsqliteTestDatabase.ScalarAsync(connection, "PRAGMA user_version"));
    }

    [TestMethod(DisplayName = "O8: Bsync's tables without any schema version are refused unchanged")]
    public async Task RefusesTablesWithoutAVersion()
    {
        await _database.OpenConformanceAsync();
        var connection = await _database.SharedAsync();
        await BsqliteTestDatabase.ScalarAsync(connection, "DELETE FROM bs_meta WHERE collection = '' AND key = 'schema_version'; SELECT 0");

        var another = await _database.ConnectAsync();
        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => _database.OpenConformanceAsync(connection: another));

        Assert.AreEqual("outdated", error.Reason);
        Assert.IsNull(await BsqliteTestDatabase.ScalarAsync(connection, SchemaVersionRow));
    }

    [TestMethod(DisplayName = "O8: a newer Bsync schema is refused unchanged")]
    public async Task RefusesANewerSchema()
    {
        await _database.OpenConformanceAsync();
        var connection = await _database.SharedAsync();
        await BsqliteTestDatabase.ScalarAsync(connection, "UPDATE bs_meta SET value = '99' WHERE collection = '' AND key = 'schema_version'");

        var another = await _database.ConnectAsync();
        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => _database.OpenConformanceAsync(connection: another));

        Assert.AreEqual("outdated", error.Reason);
        Assert.AreEqual("99", await BsqliteTestDatabase.ScalarAsync(connection, SchemaVersionRow));
        Assert.AreEqual(0L, await BsqliteTestDatabase.ScalarAsync(connection, "PRAGMA user_version"));
    }

    [TestMethod(DisplayName = "O8 I17: a store opened before another session upgraded the database to a newer schema writes nothing more and fails as outdated")]
    public async Task RefusesToWriteAfterANewerSchemaUpgrade()
    {
        var store = await _database.OpenConformanceAsync();
        await store.UpdateAsync([Put("a", "before")]);

        // Another session (a newer version of the app) upgrades the database while this store has it open.
        var another = await _database.ConnectAsync();
        await BsqliteTestDatabase.ScalarAsync(another, "UPDATE bs_meta SET value = '99' WHERE collection = '' AND key = 'schema_version'; SELECT 0");

        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.UpdateAsync([Put("a", "after"), Put("b", "new")]));
        Assert.AreEqual("outdated", error.Reason);
        Assert.Contains("99", error.Message);
        Assert.AreEqual("outdated", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.PurgeAsync(["a"], 1))).Reason);
        Assert.AreEqual("before", (await store.GetAsync("a"))!.Current.Title);
        Assert.IsNull(await store.GetAsync("b"));
    }

    [TestMethod(DisplayName = "O8 G3: each account has its own replica and identity; deleting one leaves the others and the database")]
    public async Task AccountsAreKeptAndDeletedApart()
    {
        var connection = await _database.SharedAsync();
        var alice = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, account: "alice");
        var bob = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, account: "bob");
        await alice.UpdateAsync([Put("a", "alice's")], new BsyncReplicaCursor(new BsyncCheckpoint("alice-cp"), 3, false));
        await bob.UpdateAsync([Put("a", "bob's"), Put("b", "bob's too")]);
        var aliceIdentity = await alice.GetReplicaIdentityAsync();
        var bobIdentity = await bob.GetReplicaIdentityAsync();
        Assert.AreNotEqual(aliceIdentity.ReplicaId, bobIdentity.ReplicaId);
        Assert.AreEqual("alice's", (await alice.GetAsync("a"))!.Current.Title);
        Assert.AreEqual(1, await alice.CountLiveAsync());

        await alice.DisposeAsync();
        await BitBsyncStorageBsqlite.DeleteReplicaAsync(connection, "conformance", "alice");

        var reopened = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes, account: "alice");
        Assert.IsEmpty(await reopened.QueryAsync(includeDeleted: true));
        Assert.IsTrue((await reopened.GetCursorAsync()).Checkpoint.IsStart);
        Assert.AreNotEqual(aliceIdentity.ReplicaId, (await reopened.GetReplicaIdentityAsync()).ReplicaId);
        Assert.AreEqual(2, await bob.CountLiveAsync());
        Assert.AreEqual(bobIdentity, await bob.GetReplicaIdentityAsync());

        // Deleting what is not there, or from a database without Bsync's tables, is not an error.
        await BitBsyncStorageBsqlite.DeleteReplicaAsync(connection, "conformance", "carol");
        using var empty = new BsqliteTestDatabase();
        await BitBsyncStorageBsqlite.DeleteReplicaAsync(await empty.SharedAsync(), "conformance", "alice");
    }

    [TestMethod(DisplayName = "O8: a replica written by the Bsqlite store opens in the SQLite store, and the other way round")]
    public async Task KeepsTheSqliteStoresFormat()
    {
        var bsqlite = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
        await bsqlite.UpdateAsync([Put("a", "from bsqlite"), Put("b", "second")], new BsyncReplicaCursor(new BsyncCheckpoint("cp-1"), 4, false));
        var identity = await bsqlite.GetReplicaIdentityAsync();
        _database.Close();

        var sqlite = await BsyncSqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = _database.FilePath, Collection = "conformance" },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
            BsyncLocalStoreIndexConformance.Indexes);
        Assert.AreEqual("from bsqlite", (await sqlite.GetAsync("a"))!.Current.Title);
        Assert.AreEqual("cp-1", (await sqlite.GetCursorAsync()).Checkpoint.Value);
        Assert.AreEqual(identity, await sqlite.GetReplicaIdentityAsync());
        Assert.IsTrue(await sqlite.PrepareIndexAsync(BsyncLocalStoreIndexConformance.Title), "The index rows the Bsqlite store kept are the SQLite store's.");
        await sqlite.UpdateAsync([Put("c", "from sqlite")]);
        BsyncSqliteStorePool.Release(_database.FilePath);

        // The SQLite store left the file in WAL mode; Bsqlite takes it back to a rollback journal as it opens.
        var reopened = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
        Assert.AreSequenceEqual(new[] { "a", "b", "c" }, (await reopened.QueryAsync()).Select(d => d.Id).ToArray());
        Assert.AreEqual(identity, await reopened.GetReplicaIdentityAsync());
    }

    [TestMethod(DisplayName = "O8: a database opened again (restored, deleted, migrated) gets its tables checked again")]
    public async Task ChecksADatabaseOpenedAgain()
    {
        BsqliteConnection current = await _database.ConnectAsync();
        var store = await BsyncBsqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncBsqliteLocalStoreOptions { Connection = _ => ValueTask.FromResult(current), Collection = "conformance", Account = "alice" },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
            BsyncLocalStoreIndexConformance.Indexes);
        await store.UpdateAsync([Put("a", "before")]);

        // Another database file entirely, as after BsqliteDatabase.DeleteAsync: no tables until the store checks again.
        using var other = new BsqliteTestDatabase();
        current = await other.ConnectAsync();
        Assert.IsNull(await store.GetAsync("a"));
        await store.UpdateAsync([Put("b", "after")]);
        Assert.AreEqual("after", (await store.GetAsync("b"))!.Current.Title);
        Assert.AreEqual(1, await store.CountIndexAsync(BsyncLocalStoreIndexConformance.Title.All()));
        Assert.IsNotNull(await store.GetReplicaIdentityAsync());
    }

    [TestMethod(DisplayName = "O8: one update of many records reads and writes them in batches, atomically")]
    public async Task UpdatesManyRecordsInBatches()
    {
        var store = await _database.OpenConformanceAsync(BsyncLocalStoreIndexConformance.Indexes);
        var ids = Enumerable.Range(0, 1_050).Select(i => $"d{i:D5}").ToList();
        var results = await store.UpdateAsync([.. ids.Select(id => Put(id, "t" + id))], new BsyncReplicaCursor(new BsyncCheckpoint("many"), 1, false));
        Assert.HasCount(ids.Count, results);
        AssertEx.All(results, r => Assert.IsTrue(r.Changed));

        var again = await store.UpdateAsync([.. ids.Select(id => new BsyncRecordUpdate<BsyncConformanceDocument>(id, existing => existing! with { LocalRevision = existing.LocalRevision + 1 }))]);
        AssertEx.All(again, r => Assert.AreEqual(2, r.Record!.LocalRevision));
        Assert.AreEqual(ids.Count, await store.CountLiveAsync());
        Assert.AreEqual(ids.Count, await store.CountIndexAsync(BsyncLocalStoreIndexConformance.Title.All()));

        // A failing transform rolls back every record of the update, also those already queued to the engine.
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => store.UpdateAsync(
            [.. ids.Select((id, i) => new BsyncRecordUpdate<BsyncConformanceDocument>(id, existing => i == ids.Count - 1
                ? throw new InvalidOperationException("late")
                : existing! with { LocalRevision = 99 }))]));
        Assert.AreEqual(2, (await store.GetAsync(ids[0]))!.LocalRevision);
        Assert.AreEqual(0, await store.PurgeAsync([.. ids], generation: 0));
    }
}
