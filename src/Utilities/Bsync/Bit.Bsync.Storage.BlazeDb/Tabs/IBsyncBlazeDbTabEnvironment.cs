using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// Where the tabs of multi-tab mode get an account's storage and channel: BlazeDb's OPFS or IndexedDB storage and a
/// BroadcastChannel in the browser (<see cref="BsyncBlazeDbBrowserTabEnvironment"/>), shared in-memory storage in tests.
/// </summary>
internal interface IBsyncBlazeDbTabEnvironment
{
    /// <summary>The account's storage with its writer lock, or <see cref="BlazeDbDatabaseLockedException"/> when another tab holds it.</summary>
    Task<IBlazeDbStorage> CreateWriterStorageAsync(string account, CancellationToken cancellationToken);

    /// <summary>The account's storage for reading only, without the writer lock, or null when the database does not exist yet.</summary>
    Task<IBlazeDbStorage?> CreateReadOnlyStorageAsync(string account, CancellationToken cancellationToken);

    /// <summary>The channel between the tabs sharing the account's database.</summary>
    Task<IBsyncBlazeDbTabChannel> OpenChannelAsync(string account, CancellationToken cancellationToken);
}
