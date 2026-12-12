
namespace Bit.Bsync;

/// <summary>Opens <see cref="BsyncAttachments"/> on a native host (D7): files on disk, metadata in SQLite.</summary>
public static class BsyncSqliteAttachments
{
    /// <summary>
    /// Opens the attachments of <paramref name="account"/> under <paramref name="directory"/>: verified bytes in
    /// <c>{directory}/blobs</c>, cache entries and transfer jobs in <c>{directory}/attachments.db</c>, a lock directory
    /// shared by the processes of the account. <paramref name="http"/> calls the server's blob routes with the user's
    /// credentials. Use one directory per account.
    /// </summary>
    public static async Task<BsyncAttachments> OpenAsync(string directory, BsyncAccountScope account, HttpClient http, BsyncAttachmentOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(http);
        Directory.CreateDirectory(directory);
        var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(directory, "attachments.db"), account, cancellationToken: cancellationToken).ConfigureAwait(false);
        return await BsyncAttachments.CreateAsync(
            new BsyncFileBlobCache(Path.Combine(directory, "blobs")),
            metadata,
            new BsyncFileBlobCacheLock(Path.Combine(directory, "locks")),
            http,
            options,
            metadata as IAsyncDisposable,
            cancellationToken).ConfigureAwait(false);
    }
}
