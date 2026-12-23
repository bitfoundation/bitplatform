using Bit.BlazeDb;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>
/// A temporary BlazeDb database with Bsync's tables, in memory (<see cref="BlazeDbInMemoryStorage"/>) or in files under a
/// folder of its own (<see cref="BlazeDbFileStorage"/>, the desktop and Blazor Hybrid backend). Disposing closes it and
/// deletes the folder.
/// </summary>
public sealed class BlazeDbTestDatabase : IAsyncDisposable
{
    private readonly bool _files;
    private readonly BlazeDbInMemoryStorage _memory = new();
    private BlazeDbDatabase? _database;
    private IBlazeDbStorage? _storage;

    public BlazeDbTestDatabase(bool files)
    {
        _files = files;
        Directory = Path.Combine(Path.GetTempPath(), "bsync-blazedb-tests", Guid.NewGuid().ToString("N"));
    }

    public string Directory { get; }

    /// <summary>The database, opened on first use.</summary>
    public async Task<BlazeDbDatabase> DatabaseAsync()
    {
        if (_database is { } open)
        {
            return open;
        }

        _storage = _files ? new BlazeDbFileStorage(Directory) : _memory;
        return _database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = _storage }.AddBsyncReplicaTables());
    }

    public async Task<BsyncBlazeDbLocalStore<BsyncConformanceDocument>> OpenConformanceAsync(
        IEnumerable<BsyncIndex<BsyncConformanceDocument>>? indexes = null,
        string collection = "conformance") =>
        await BsyncBlazeDbLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncBlazeDbLocalStoreOptions { Database = await DatabaseAsync(), Collection = collection },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
            indexes ?? []);

    /// <summary>Closes the database (flushing it) and its storage; the next use opens it again from storage.</summary>
    public async Task CloseAsync()
    {
        if (_database is { } database)
        {
            _database = null;
            await database.DisposeAsync();
        }

        (_storage as IDisposable)?.Dispose();
        _storage = null;
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        try
        {
            if (System.IO.Directory.Exists(Directory))
            {
                System.IO.Directory.Delete(Directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // A handle may still be closing; the OS temp folder is cleaned eventually.
        }
    }
}
