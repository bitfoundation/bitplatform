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
        return await OpenCoreAsync(js, account, null, (bytes, metadata, locks, owned, token) => BsyncAttachments.CreateAsync(bytes, metadata, locks, http, options, owned, token), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens the attachments of <paramref name="account"/> like <see cref="OpenAsync(IJSRuntime, BsyncAccountScope, HttpClient, BsyncAttachmentOptions?, CancellationToken)"/>,
    /// moving bytes with <paramref name="transport"/> (a transport of your own, with the user's credentials) instead of the HTTP blob routes.
    /// </summary>
    public static async Task<BsyncAttachments> OpenAsync(IJSRuntime js, BsyncAccountScope account, IBsyncBlobTransport transport, BsyncAttachmentOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(transport);
        return await OpenCoreAsync(js, account, null, (bytes, metadata, locks, owned, token) => BsyncAttachments.CreateAsync(bytes, metadata, locks, transport, options, owned, token), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The largest file encrypted attachments keep: each is encrypted, and read back, as a whole in memory.</summary>
    public const int MaximumEncryptedFileBytes = 16 * 1024 * 1024;

    /// <summary>
    /// Opens the attachments of <paramref name="account"/> like <see cref="OpenAsync(IJSRuntime, BsyncAccountScope, HttpClient, BsyncAttachmentOptions?, CancellationToken)"/>,
    /// with every file, finished or not, encrypted on this device (AES-256-GCM). <paramref name="encryptionKey"/> is 32 bytes and may be the
    /// key of the account's replica: the files get a key of their own, derived from it. The server still receives the
    /// content as it is.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The first call encrypts files an earlier <c>OpenAsync</c> stored, in place; close the account's attachments in every
    /// tab for that. From then on only this method opens them, and a version of your application from before it used this
    /// method, in a tab that was not reloaded or after a rollback, fails to open the files instead of storing plain ones.
    /// File names, types and sizes are in your documents, and the hashes and sizes of the files stay readable in the
    /// browser's storage.
    /// </para>
    /// <para>
    /// A file is limited to <see cref="MaximumEncryptedFileBytes"/>: a larger one is refused with
    /// <see cref="BsyncBlobCapacityException"/>, whether it is imported or downloaded. So is the first call while a larger file,
    /// stored before, still waits for its upload: open the plain attachments until it is uploaded and released. Larger
    /// files the server has leave this device with the first call, and are not available on it from then on.
    /// </para>
    /// <para>
    /// The first call needs room for one file more, and can be repeated: it goes on where it stopped. A file that is damaged,
    /// or that there is no room for, is dropped and downloaded again when needed; without room for one that waits for its
    /// upload the call fails (<c>quota</c>).
    /// </para>
    /// </remarks>
    /// <exception cref="BsyncLocalStoreUnavailableException">
    /// <c>key</c>: the files are encrypted with another key, or a key change was interrupted. <c>blocked</c>: another tab has
    /// the account's plain attachments open. <c>quota</c>: there is no room to encrypt a file that waits for its upload.
    /// </exception>
    public static Task<BsyncAttachments> OpenEncryptedAsync(IJSRuntime js, BsyncAccountScope account, HttpClient http, byte[] encryptionKey, BsyncAttachmentOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(http);
        RequireKey(encryptionKey, nameof(encryptionKey));
        return OpenCoreAsync(js, account, encryptionKey, (bytes, metadata, locks, owned, token) => BsyncAttachments.CreateAsync(bytes, metadata, locks, http, options, owned, token), cancellationToken);
    }

    /// <summary>
    /// As <see cref="OpenEncryptedAsync(IJSRuntime, BsyncAccountScope, HttpClient, byte[], BsyncAttachmentOptions?, CancellationToken)"/>,
    /// moving bytes with <paramref name="transport"/> (a transport of your own, with the user's credentials) instead of the HTTP blob routes.
    /// </summary>
    public static Task<BsyncAttachments> OpenEncryptedAsync(IJSRuntime js, BsyncAccountScope account, IBsyncBlobTransport transport, byte[] encryptionKey, BsyncAttachmentOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(transport);
        RequireKey(encryptionKey, nameof(encryptionKey));
        return OpenCoreAsync(js, account, encryptionKey, (bytes, metadata, locks, owned, token) => BsyncAttachments.CreateAsync(bytes, metadata, locks, transport, options, owned, token), cancellationToken);
    }

    /// <summary>
    /// Encrypts the attachments of <paramref name="account"/> with <paramref name="newKey"/> instead of
    /// <paramref name="currentKey"/>, for example together with the account's replica. Dispose the account's attachments in
    /// every tab first. Files waiting for their upload stay; damaged ones, and others there is no room to write again, are
    /// dropped and downloaded again when needed. Interrupted (a closed tab, a crash), the attachments open only
    /// after another call with the same two keys has finished the change, so keep both until this returned. Does nothing
    /// when the account has no encrypted attachments or they have the new key already.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException"><c>key</c>: the files are encrypted with a third key. <c>blocked</c>: the account's attachments are open here or in another tab.</exception>
    public static async Task RotateKeyAsync(IJSRuntime js, BsyncAccountScope account, byte[] currentKey, byte[] newKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(account);
        RequireKey(currentKey, nameof(currentKey));
        RequireKey(newKey, nameof(newKey));
        await using var files = await BsyncBrowserAttachmentFiles.OpenAsync(js, account, cancellationToken).ConfigureAwait(false);
        await files.RotateAsync(currentKey, newKey, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the attachments of <paramref name="account"/> from this device, plain or encrypted, with their transfer jobs;
    /// it needs no key. Files that were not uploaded yet are lost. Dispose the account's attachments in every tab first. Pass
    /// it to <see cref="BsyncAccountResource"/> to delete them with the account.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException"><c>blocked</c>: the account's attachments are open here or in another tab.</exception>
    public static async Task DeleteAsync(IJSRuntime js, BsyncAccountScope account, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentNullException.ThrowIfNull(account);
        await using var files = await BsyncBrowserAttachmentFiles.OpenAsync(js, account, cancellationToken).ConfigureAwait(false);
        await files.DeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void RequireKey(byte[] key, string parameter)
    {
        ArgumentNullException.ThrowIfNull(key, parameter);
        if (key.Length != 32)
        {
            throw new ArgumentException("An encryption key is 32 bytes (256 bits).", parameter);
        }
    }

    private static async Task<BsyncAttachments> OpenCoreAsync(IJSRuntime js, BsyncAccountScope account, byte[]? encryptionKey,
        Func<IBsyncBlobCache, IBsyncOrchestrationStore, IBsyncBlobCacheLock, IAsyncDisposable, CancellationToken, Task<BsyncAttachments>> create, CancellationToken cancellationToken)
    {
        var files = await BsyncBrowserAttachmentFiles.OpenAsync(js, account, cancellationToken).ConfigureAwait(false);
        try
        {
            var bytes = encryptionKey is null
                ? await files.OpenPlainAsync(cancellationToken).ConfigureAwait(false)
                : await files.OpenEncryptedAsync(encryptionKey, cancellationToken).ConfigureAwait(false);
            return await create(bytes, files.Metadata, files.Locks, files, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await files.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
