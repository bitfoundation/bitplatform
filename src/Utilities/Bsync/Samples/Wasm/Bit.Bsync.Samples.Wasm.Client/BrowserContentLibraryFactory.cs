using Bit.Bsync.Samples.Core;
using Microsoft.JSInterop;

namespace Bit.Bsync.Samples.Wasm.Client;

public sealed class BrowserContentLibraryFactory(IJSRuntime js) : IContentLibraryFactory
{
    public async Task<ContentLibrarySession> OpenAsync(CancellationToken cancellationToken = default)
    {
        var account = new BsyncAccountScope("notes-library", "sample", "default");
        var metadata = await BsyncIndexedDbOrchestrationStore.OpenAsync(js, account, cancellationToken);
        var locks = await BsyncBrowserBlobCacheLock.OpenAsync(js, account, cancellationToken);
        var bytes = await BsyncBrowserBlobStore.OpenAsync(js, account.StorageKey, cancellationToken);
        var cache = new BsyncManagedBlobCache(bytes, metadata, locks, 1024 * 1024, 2 * 1024 * 1024);
        await cache.ReconcileAsync(cancellationToken);
        return new(metadata, cache, locks, async () => { await metadata.DisposeAsync(); await locks.DisposeAsync(); });
    }
}
