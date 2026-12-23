using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>A temporary SQLite database file, deleted on dispose.</summary>
public sealed class SqliteTestDatabase : IDisposable
{
    public SqliteTestDatabase()
    {
        Directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bsync-tests", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
        Path = System.IO.Path.Combine(Directory, "replica.db");
    }

    public string Directory { get; }

    public string Path { get; }

    public Task<BsyncSqliteLocalStore<Note>> OpenAsync(string collection = "notes", BsyncSqliteDurability durability = BsyncSqliteDurability.Full) =>
        BsyncSqliteLocalStore<Note>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = Path, Collection = collection, Durability = durability },
            NoteJsonContext.Default.Note);

    public BsyncSqliteLocalStore<Note> Open(string collection = "notes") => OpenAsync(collection).GetAwaiter().GetResult();

    public Task<BsyncSqliteLocalStore<BsyncConformanceDocument>> OpenConformanceAsync(IEnumerable<BsyncIndex<BsyncConformanceDocument>>? indexes = null) =>
        BsyncSqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = Path, Collection = "conformance" },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
            indexes ?? []);

    public void Dispose()
    {
        BsyncSqliteStorePool.Release(Path);

        // Tests that open the file themselves ($"Data Source={Path}") use a pool of their own, which Release leaves alone:
        // its idle connection keeps the file open.
        using (var connection = new SqliteConnection($"Data Source={Path}"))
        {
            SqliteConnection.ClearPool(connection);
        }

        TestDirectory.Delete(Directory);
    }
}
