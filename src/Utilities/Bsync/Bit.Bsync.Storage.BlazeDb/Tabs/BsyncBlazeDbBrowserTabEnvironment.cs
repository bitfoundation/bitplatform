using System.Runtime.Versioning;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// Multi-tab mode in the browser: BlazeDb's OPFS or IndexedDB storage of the account's database (with the writer lock, or
/// read-only without it), and a BroadcastChannel and a Web Lock named after the database.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class BsyncBlazeDbBrowserTabEnvironment(BsyncBlazeDbOptions options) : IBsyncBlazeDbTabEnvironment
{
    /// <inheritdoc />
    public async Task<IBlazeDbStorage> CreateWriterStorageAsync(string account, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = BitBsyncStorageBlazeDb.DatabaseName(account);
        return await UsesOpfsAsync().ConfigureAwait(false)
            ? await BlazeDbOpfsStorage.CreateAsync(name).ConfigureAwait(false)
            : await BlazeDbIndexedDbStorage.CreateAsync(name).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IBlazeDbStorage?> CreateReadOnlyStorageAsync(string account, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = BitBsyncStorageBlazeDb.DatabaseName(account);
        return await UsesOpfsAsync().ConfigureAwait(false)
            ? await BlazeDbOpfsStorage.CreateReadOnlyAsync(name).ConfigureAwait(false)
            : await BlazeDbIndexedDbStorage.CreateReadOnlyAsync(name).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IAsyncDisposable?> TryHoldAsync(string account, bool exclusive, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await BsyncBlazeDbBrowserTabHold.TryAcquireAsync("bsync-tabs-" + BitBsyncStorageBlazeDb.DatabaseName(account), exclusive).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IBsyncBlazeDbTabChannel> OpenChannelAsync(string account, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await BsyncBlazeDbBrowserTabChannel.OpenAsync("bsync-tabs-" + BitBsyncStorageBlazeDb.DatabaseName(account)).ConfigureAwait(false);
    }

    // Every tab of the browser decides the same way, so they all open the same database.
    private async Task<bool> UsesOpfsAsync() => options.Backend switch
    {
        BsyncBlazeDbBackend.Opfs => true,
        BsyncBlazeDbBackend.IndexedDb => false,
        BsyncBlazeDbBackend.Default => await BlazeDbIndexedDbStorage.IsOpfsAvailableAsync().ConfigureAwait(false),
        _ => throw new PlatformNotSupportedException("Multi-tab mode keeps the databases in OPFS or IndexedDB."),
    };
}
