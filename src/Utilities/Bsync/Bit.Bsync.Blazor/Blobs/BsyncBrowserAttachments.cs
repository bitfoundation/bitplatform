using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>Opens <see cref="BsyncAttachments"/> in the browser (D7): bytes, metadata and locks in the account's IndexedDB.</summary>
public static class BsyncBrowserAttachments
{
    /// <summary>
    /// Opens the attachments of <paramref name="account"/>: verified bytes in <c>bsync-blobs-{account}</c>, cache entries and
    /// transfer jobs in the account's orchestration store, coordinated across tabs. <paramref name="http"/> calls the
    /// server's blob routes with the user's credentials. Dispose it when the user signs out.
    /// </summary>
    public static async Task<BsyncAttachments> OpenAsync(IJSRuntime js, BsyncAccountScope account, HttpClient http, BsyncAttachmentOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(http);
        var bytes = await BsyncBrowserBlobStore.OpenAsync(js, $"bsync-blobs-{account.StorageKey}", cancellationToken).ConfigureAwait(false);
        var metadata = await BsyncIndexedDbOrchestrationStore.OpenAsync(js, account, cancellationToken).ConfigureAwait(false);
        var locks = await BsyncBrowserBlobCacheLock.OpenAsync(js, account, cancellationToken).ConfigureAwait(false);
        return await BsyncAttachments.CreateAsync(bytes, metadata, locks, http, options, new Owned(metadata, locks), cancellationToken).ConfigureAwait(false);
    }

    private sealed class Owned(BsyncIndexedDbOrchestrationStore metadata, BsyncBrowserBlobCacheLock locks) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await metadata.DisposeAsync().ConfigureAwait(false);
            await locks.DisposeAsync().ConfigureAwait(false);
        }
    }
}
