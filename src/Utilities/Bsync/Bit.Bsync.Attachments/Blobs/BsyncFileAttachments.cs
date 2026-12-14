namespace Bit.Bsync;

/// <summary>
/// Opens <see cref="BsyncAttachments"/> on a host with a file system (D7): verified bytes in files, locks in a directory
/// shared by the account's processes, and the cache entries and transfer jobs in the <see cref="IBsyncOrchestrationStore"/>
/// the application chooses (for example <c>BsyncSqliteOrchestrationStore</c> of Bit.Bsync.Storage.Sqlite,
/// <c>BsyncBsqliteOrchestrationStore</c> of Bit.Bsync.Storage.Bsqlite, or a store of its own).
/// </summary>
public static class BsyncFileAttachments
{
    /// <summary>
    /// Opens the attachments of one account under <paramref name="directory"/>: bytes in <c>{directory}/blobs</c>, locks in
    /// <c>{directory}/locks</c>, metadata in <paramref name="metadata"/>. <paramref name="http"/> calls the server's blob
    /// routes with the user's credentials. Use one directory and one metadata store per account. With
    /// <paramref name="ownsMetadata"/> (the default) disposing the attachments disposes <paramref name="metadata"/> too, and
    /// so does a failure to open.
    /// </summary>
    /// <example>
    /// <code>
    /// var files = await BsyncFileAttachments.OpenAsync(folder,
    ///     await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(folder, "attachments.db"), account), authenticatedHttpClient);
    /// </code>
    /// </example>
    public static async Task<BsyncAttachments> OpenAsync(
        string directory,
        IBsyncOrchestrationStore metadata,
        HttpClient http,
        BsyncAttachmentOptions? options = null,
        bool ownsMetadata = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(http);
        return await OpenCoreAsync(directory, metadata, ownsMetadata,
            (bytes, locks, owned) => BsyncAttachments.CreateAsync(bytes, metadata, locks, http, options, owned, cancellationToken)).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens the attachments of one account under <paramref name="directory"/> like
    /// <see cref="OpenAsync(string, IBsyncOrchestrationStore, HttpClient, BsyncAttachmentOptions?, bool, CancellationToken)"/>,
    /// moving bytes with <paramref name="transport"/> (a transport of your own, with the user's credentials) instead of the
    /// HTTP blob routes.
    /// </summary>
    public static async Task<BsyncAttachments> OpenAsync(
        string directory,
        IBsyncOrchestrationStore metadata,
        IBsyncBlobTransport transport,
        BsyncAttachmentOptions? options = null,
        bool ownsMetadata = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(transport);
        return await OpenCoreAsync(directory, metadata, ownsMetadata,
            (bytes, locks, owned) => BsyncAttachments.CreateAsync(bytes, metadata, locks, transport, options, owned, cancellationToken)).ConfigureAwait(false);
    }

    private static async Task<BsyncAttachments> OpenCoreAsync(string directory, IBsyncOrchestrationStore metadata, bool ownsMetadata,
        Func<IBsyncBlobCache, IBsyncBlobCacheLock, IAsyncDisposable?, Task<BsyncAttachments>> create)
    {
        var owned = ownsMetadata ? metadata as IAsyncDisposable : null;
        try
        {
            Directory.CreateDirectory(directory);
            return await create(
                new BsyncFileBlobCache(Path.Combine(directory, "blobs")),
                new BsyncFileBlobCacheLock(Path.Combine(directory, "locks")),
                owned).ConfigureAwait(false);
        }
        catch
        {
            if (owned is not null)
            {
                await owned.DisposeAsync().ConfigureAwait(false);
            }

            throw;
        }
    }
}
