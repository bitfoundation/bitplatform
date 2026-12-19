using System.Runtime.CompilerServices;
using FluentStorage.Storage;

namespace Bit.Bsync.Samples.Attachments;

/// <summary>
/// Attachments on a FluentStorage <see cref="IStore"/> (O15): a local folder (<c>StorageFactory.Disk</c>), S3
/// (<c>FluentStorage.AWS</c>), Azure Blob Storage (<c>FluentStorage.Azure.Blobs</c>) or any other provider, with the same
/// code. A recipe: copy it into the application, which then owns the FluentStorage dependency. Uploads in progress stay on
/// the server's disk (<see cref="BsyncStagedBlobStore"/>); a verified upload becomes the object
/// <c>{prefix}objects/ab/&lt;sha256&gt;</c>.
/// </summary>
/// <param name="store">The application's FluentStorage store, as it is configured for its other files.</param>
/// <param name="staging">Where partial uploads are kept, on the server's disk.</param>
/// <param name="prefix">A path prefix, for sharing the store with other files (for example <c>"bsync/"</c>). Default none.</param>
public sealed class FluentStorageBlobStore(IStore store, BsyncFileSystemBlobStore staging, string prefix = "") : BsyncStagedBlobStore(staging)
{
    private string PathOf(string sha256) => $"{prefix}objects/{ObjectKey(sha256)}";

    /// <inheritdoc />
    protected override Task WriteAsync(string sha256, Stream content, CancellationToken cancellationToken) =>
        store.SetObject(PathOf(sha256), content, "application/octet-stream", cancellationToken: cancellationToken);

    /// <inheritdoc />
    public override Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default) =>
        store.ObjectExists(PathOf(sha256), cancellationToken);

    /// <inheritdoc />
    public override async Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default)
    {
        var path = PathOf(sha256);
        if (!await store.ObjectExists(path, cancellationToken) || await store.OpenRead(path, cancellationToken) is not { } stream)
        {
            return null;
        }

        if (stream.CanSeek)
        {
            return stream;
        }

        // Downloads resume with range requests, which need a seekable stream: FluentStorage's reads by range.
        await stream.DisposeAsync();
        return await store.OpenSeekable(path, cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var items = await store.ListObjects(new StorageListOptions { FolderPath = $"{prefix}objects", Recurse = true }, cancellationToken);
        foreach (var item in items.Where(i => i.IsFile && IsSha256(i.Name)))
        {
            // When the object was last written: a deduplicated upload writes it again (BsyncStagedBlobStore.RefreshAsync), and
            // the collector's grace period starts from that. A provider that reports no date: the object counts as new, so the
            // collector never removes it too early.
            yield return (item.Name, item.DateModified ?? item.DateCreated ?? DateTimeOffset.UtcNow);
        }
    }

    /// <inheritdoc />
    public override Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) =>
        store.DeleteObjects(new[] { PathOf(sha256) }, cancellationToken); // Azure Blob Storage implements only the plural
}
