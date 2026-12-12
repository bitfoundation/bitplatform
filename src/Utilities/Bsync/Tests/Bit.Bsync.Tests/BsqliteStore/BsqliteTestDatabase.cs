using Bit.Bsqlite;

namespace Bit.Bsync.Tests.BsqliteStore;

/// <summary>
/// A temporary Bsqlite database on Bsqlite's file-system backend, opened through its native transport as a Blazor Hybrid
/// app opens it. Each connection is a session of its own (a window); disposing closes them and deletes the folder.
/// </summary>
public sealed class BsqliteTestDatabase : IDisposable
{
    private readonly List<(BsqliteConnection Connection, BsqliteNativeTransport Transport)> _opened = [];
    private BsqliteConnection? _shared;

    public BsqliteTestDatabase(string name = "app.db")
    {
        Directory = Path.Combine(Path.GetTempPath(), "bsync-bsqlite-tests", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
        Files = new BsqliteFileSystemStorageProvider(new BsqliteFileSystemStorageOptions { RootDirectory = Directory });
        Name = name;
    }

    public string Directory { get; }

    public BsqliteFileSystemStorageProvider Files { get; }

    public string Name { get; }

    /// <summary>The database file.</summary>
    public string FilePath => Files.GetDatabasePath(Name);

    /// <summary>A new session on the database (another window's).</summary>
    public async Task<BsqliteConnection> ConnectAsync()
    {
        var transport = new BsqliteNativeTransport(Files);
        var connection = new BsqliteConnection(transport, Name);
        _opened.Add((connection, transport));
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>The one session every store of a test shares, as the stores of one app share its database.</summary>
    public async Task<BsqliteConnection> SharedAsync() => _shared ??= await ConnectAsync();

    public async Task<BsyncBsqliteLocalStore<BsyncConformanceDocument>> OpenConformanceAsync(
        IEnumerable<BsyncIndex<BsyncConformanceDocument>>? indexes = null,
        string? account = null,
        BsqliteConnection? connection = null)
    {
        connection ??= await SharedAsync();
        return await BsyncBsqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncBsqliteLocalStoreOptions { Connection = _ => ValueTask.FromResult(connection), Collection = "conformance", Account = account },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
            indexes ?? []);
    }

    /// <summary>Runs one statement on <paramref name="connection"/> and returns its scalar.</summary>
    public static async Task<object?> ScalarAsync(BsqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }

    /// <summary>Closes every session; the file stays.</summary>
    public void Close()
    {
        foreach (var (connection, transport) in _opened)
        {
            connection.Dispose();
            transport.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        _opened.Clear();
        _shared = null;
    }

    public void Dispose()
    {
        Close();
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // A handle may still be closing; the OS temp folder is cleaned eventually.
        }
    }
}
