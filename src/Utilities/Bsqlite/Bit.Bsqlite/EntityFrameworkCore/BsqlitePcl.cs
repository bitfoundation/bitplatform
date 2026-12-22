using SQLitePCL;

namespace Bit.Bsqlite;

/// <summary>
/// Satisfies <c>SQLitePCL.raw</c> on WASM so EF Core can read
/// <c>new SqliteConnection().ServerVersion</c> without a native e_sqlite3.
/// </summary>
/// <remarks>
/// EF Core 10's query translator does
/// <c>new Version(new SqliteConnection().ServerVersion) >= 3.38</c> before
/// compiling any query. <c>ServerVersion</c> calls <c>sqlite3_libversion()</c>,
/// which throws if no provider is set. Desktop tests already have the bundle;
/// the browser does not, and must not grow one. This stub answers version
/// probes and no-ops everything else.
/// </remarks>
internal static class BsqlitePcl
{
    private static int _initialized;

    internal static void EnsureInitialized()
    {
        if (!OperatingSystem.IsBrowser())
        {
            return;
        }

        if (Interlocked.Exchange(ref _initialized, 1) != 0)
        {
            return;
        }

        SetProviderUnlessSet();
    }

    /// <summary>
    /// Installs the stub only where no provider is set yet, and returns whether it did.
    /// </summary>
    /// <remarks>
    /// The provider is one for the whole process. A browser app that keeps SQLitePCLRaw's native SQLite to run
    /// Microsoft.Data.Sqlite on it, and opens a <c>SqliteConnection</c> of its own before it configures a
    /// Bsqlite context already has the bundle's provider in place: replacing it with a stub whose every call but
    /// the version probes is a no-op would leave that app's own connections open on nothing. The other order needs
    /// nothing from here: Microsoft.Data.Sqlite installs the bundle's provider over whatever is set the first time
    /// it initializes. Either way EF Core then reads the version of that native engine.
    /// </remarks>
    internal static bool SetProviderUnlessSet()
    {
        if (IsProviderSet())
        {
            return false;
        }

        raw.SetProvider(new BsqlitePclProvider());
        return true;
    }

    // SQLitePCLRaw (2.x and 3.x) says whether a provider is set only by throwing a plain Exception from any call
    // made without one.
    private static bool IsProviderSet()
    {
        try
        {
            _ = raw.GetNativeLibraryName();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
