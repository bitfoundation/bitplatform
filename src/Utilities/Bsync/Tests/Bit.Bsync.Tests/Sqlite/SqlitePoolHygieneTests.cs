using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>
/// A pooled SQLite handle can come back to the pool with a transaction still open, for example when the application ran
/// raw <c>BEGIN</c> on a connection to the same file and closed it. The transaction is orphaned; the store must roll it
/// back instead of failing its own <c>BEGIN IMMEDIATE</c> with "cannot start a transaction within a transaction".
/// </summary>
[TestClass]
public sealed class SqlitePoolHygieneTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [TestMethod(DisplayName = "I01: a pooled handle returned inside a transaction never breaks the store's next write")]
    public async Task OrphanedTransactionOnAPooledHandleIsRolledBack()
    {
        var store = await _database.OpenAsync();
        await store.UpdateAsync([new("n1", _ => new BsyncRecord<Note>(new Note { Id = "n1", Title = "first" }, null, true))]);

        // The same pooled connection string the store uses: a raw transaction, then back to the pool without ending it.
        await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _database.Path, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = true }.ToString()))
        {
            await connection.OpenAsync();
            await using var begin = connection.CreateCommand();
            begin.CommandText = "BEGIN IMMEDIATE";
            await begin.ExecuteNonQueryAsync();
            Assert.AreEqual(0, SQLitePCL.raw.sqlite3_get_autocommit(connection.Handle));
        }

        var results = await store.UpdateAsync([new("n2", _ => new BsyncRecord<Note>(new Note { Id = "n2", Title = "second" }, null, true))]);

        Assert.HasCount(1, results);
        Assert.AreEqual("first", (await store.GetAsync("n1"))!.Current.Title);
        Assert.AreEqual("second", (await store.GetAsync("n2"))!.Current.Title);
    }
}
