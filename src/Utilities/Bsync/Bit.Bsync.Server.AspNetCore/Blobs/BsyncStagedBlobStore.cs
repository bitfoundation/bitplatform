namespace Bit.Bsync;

/// <summary>
/// The base of an <see cref="IBsyncBlobStore"/> over an object store that cannot append to an object, such as S3, Azure
/// Blob Storage, a FluentStorage <c>IStore</c> or a database (O15). Uploads in progress are staged on the server's disk in a
/// <see cref="BsyncFileSystemBlobStore"/>, which brings its per-upload lock, size limit and completion record (A13). A
/// finished upload is verified and written to the object store once, under the upload's lock, from a read that no other
/// request can change; then its staged bytes are removed. A derived store implements only what the object store does:
/// <see cref="WriteAsync"/>, <see cref="ExistsAsync"/>, <see cref="OpenReadAsync"/>, <see cref="ListAsync"/> and
/// <see cref="DeleteAsync"/>, naming objects with <see cref="ObjectKey"/>.
/// </summary>
public abstract class BsyncStagedBlobStore : IBsyncBlobStore
{
    /// <summary>Creates the store, staging partial uploads in <paramref name="staging"/>.</summary>
    /// <param name="staging">
    /// Where partial uploads are kept: a directory on the server's disk, shared by every process of one server (its
    /// <c>objects</c> folder stays empty).
    /// </param>
    protected BsyncStagedBlobStore(BsyncFileSystemBlobStore staging)
    {
        ArgumentNullException.ThrowIfNull(staging);
        Staging = staging;
    }

    /// <summary>Where partial uploads are kept.</summary>
    protected BsyncFileSystemBlobStore Staging { get; }

    /// <summary>
    /// <c>ab/&lt;sha256&gt;</c>: the name of an object, below any prefix of the derived store. Only a lowercase hexadecimal
    /// SHA-256 is accepted, so no separator or dot from a request reaches the object store's key or path.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="sha256"/> is not a lowercase hexadecimal SHA-256.</exception>
    protected static string ObjectKey(string sha256)
    {
        var hash = BsyncFileSystemBlobStore.Hash(sha256);
        return $"{hash[..2]}/{hash}";
    }

    /// <summary>Whether <paramref name="name"/> is a lowercase hexadecimal SHA-256 (for <see cref="ListAsync"/> to skip other objects).</summary>
    protected static bool IsSha256(string? name) => name is { Length: 64 } && name.All(char.IsAsciiHexDigitLower);

    /// <summary>
    /// Writes verified content as the object <paramref name="sha256"/>. Called once per finished upload whose object does
    /// not exist yet, with a seekable read of the verified bytes (its <see cref="Stream.Length"/> is the size). Two servers
    /// may write the same object at once with the same bytes, so overwriting must be harmless. When it throws, the upload
    /// stays staged and a repeated finish writes again.
    /// </summary>
    protected abstract Task WriteAsync(string sha256, Stream content, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the existing object <paramref name="sha256"/> as stored now, so <see cref="ListAsync"/> reports the time:
    /// called instead of <see cref="WriteAsync"/> when a finished upload's object already exists (deduplication), so
    /// <see cref="BsyncBlobCollector"/>'s grace period protects the new upload until its document is written. The default
    /// writes the verified bytes again; override it with a cheaper refresh when the object store has one (an S3 copy of
    /// the object onto itself). When it throws, the upload stays staged and a repeated finish refreshes again.
    /// </summary>
    protected virtual Task RefreshAsync(string sha256, Stream content, CancellationToken cancellationToken) =>
        WriteAsync(sha256, content, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// The default copies the object to a temporary file and hands that to <see cref="RefreshAsync"/> (the object itself
    /// is closed first, so a store that rewrites it in place can). Override it when the object store can refresh an object
    /// without reading it. The blob routes call it at most once per <see cref="BsyncBlobEndpointOptions.TouchInterval"/> for
    /// one object, so a caller cannot make the server copy an object over and over.
    /// </remarks>
    public virtual async Task<bool> TouchAsync(string sha256, CancellationToken cancellationToken = default)
    {
        await using var copy = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await using (var content = await OpenReadAsync(sha256, cancellationToken).ConfigureAwait(false))
        {
            if (content is null)
            {
                return false;
            }

            await content.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
        }

        copy.Position = 0;
        await RefreshAsync(sha256, copy, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public abstract Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default);

    /// <inheritdoc />
    public abstract Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default);

    /// <inheritdoc />
    public abstract IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync(CancellationToken cancellationToken = default);

    /// <inheritdoc />
    public abstract Task DeleteAsync(string sha256, CancellationToken cancellationToken = default);

    /// <inheritdoc />
    public virtual Task<long> GetReceivedAsync(string upload, CancellationToken cancellationToken = default) =>
        Staging.GetReceivedAsync(upload, cancellationToken);

    /// <inheritdoc />
    public virtual Task<long?> AppendAsync(string upload, long offset, Stream content, long limit, CancellationToken cancellationToken = default) =>
        Staging.AppendAsync(upload, offset, content, limit, cancellationToken);

    /// <inheritdoc />
    public virtual Task<bool> CompleteAsync(string upload, string sha256, CancellationToken cancellationToken = default) =>
        Staging.CompleteAsync(upload, sha256, async (hash, content, token) =>
        {
            if (await ExistsAsync(hash, token).ConfigureAwait(false))
            {
                await RefreshAsync(hash, content, token).ConfigureAwait(false);
            }
            else
            {
                await WriteAsync(hash, content, token).ConfigureAwait(false);
            }
        }, cancellationToken);

    /// <inheritdoc />
    public virtual async Task<long?> GetCompletedSizeAsync(string upload, string sha256, CancellationToken cancellationToken = default) =>
        await Staging.ReadCompletionAsync(upload, sha256, cancellationToken).ConfigureAwait(false) is { } size
        && await ExistsAsync(sha256, cancellationToken).ConfigureAwait(false)
            ? size
            : null;

    /// <inheritdoc />
    public virtual Task ForgetCompletedAsync(string upload, CancellationToken cancellationToken = default) =>
        Staging.ForgetCompletedAsync(upload, cancellationToken);

    /// <inheritdoc />
    public virtual Task<Uri?> PresignWriteAsync(string upload, long size, TimeSpan validity, CancellationToken cancellationToken = default) =>
        Task.FromResult<Uri?>(null);

    /// <inheritdoc />
    public virtual Task<Uri?> PresignReadAsync(string sha256, TimeSpan validity, CancellationToken cancellationToken = default) =>
        Task.FromResult<Uri?>(null);

    /// <inheritdoc />
    public virtual Task<int> PurgePartialsAsync(DateTimeOffset before, CancellationToken cancellationToken = default) =>
        Staging.PurgePartialsAsync(before, cancellationToken);

    /// <inheritdoc />
    public virtual Task DiscardPartialAsync(string upload, CancellationToken cancellationToken = default) =>
        Staging.DiscardPartialAsync(upload, cancellationToken);

    /// <inheritdoc />
    public virtual Task<(int Count, long Bytes)?> GetPartialUsageAsync(string scope, CancellationToken cancellationToken = default) =>
        Staging.GetPartialUsageAsync(scope, cancellationToken);
}
