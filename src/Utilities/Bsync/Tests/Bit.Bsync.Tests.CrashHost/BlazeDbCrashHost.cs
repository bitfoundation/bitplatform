using Bit.BlazeDb;
using Bit.Bsync;

/// <summary>
/// Opens the BlazeDb store the way a desktop or Blazor Hybrid app does with <c>UseBlazeDb</c>: BlazeDb's file backend in a
/// folder, every write flushed before it is acknowledged (port plan O19).
/// </summary>
internal static class BlazeDbCrashHost
{
    public static async Task<IBsyncLocalStore<CrashNote>> OpenAsync(string folder)
    {
        // Kept open until the process is killed.
        var storage = new BlazeDbFileStorage(folder);
        var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }.AddBsyncReplicaTables());
        return await BsyncBlazeDbLocalStore<CrashNote>.OpenAsync(
            new BsyncBlazeDbLocalStoreOptions { Database = database, Collection = "notes" },
            CrashJson.Default.CrashNote);
    }
}
