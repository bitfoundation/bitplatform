using Bit.Bsqlite;
using Bit.Bsync;

/// <summary>Opens the Bsqlite store the way a Blazor Hybrid app does: Bsqlite's file-system backend and its native transport.</summary>
internal static class BsqliteCrashHost
{
    public static async Task<IBsyncLocalStore<CrashNote>> OpenAsync(string path)
    {
        var files = new BsqliteFileSystemStorageProvider(new BsqliteFileSystemStorageOptions { RootDirectory = Path.GetDirectoryName(Path.GetFullPath(path)) });
        var name = Path.GetFileName(path);

        // Kept open until the process is killed.
        var connection = new BsqliteConnection(new BsqliteNativeTransport(files), name);
        await connection.OpenAsync();
        return await BsyncBsqliteLocalStore<CrashNote>.OpenAsync(
            new BsyncBsqliteLocalStoreOptions { Connection = _ => ValueTask.FromResult(connection), Collection = "notes" },
            CrashJson.Default.CrashNote);
    }
}
