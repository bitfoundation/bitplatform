
namespace Bit.Bsync;

/// <summary>
/// Server-side blob storage (task F1): one object per SHA-256, plus partial uploads per uploader. Implementations keep
/// objects in a file system (<see cref="BsyncFileSystemBlobStore"/>), an S3-compatible bucket (a recipe in the Tasks sample, docs/guide.md#attachments-and-managed-content)
/// or elsewhere; the routes of <see cref="BsyncBlobEndpoints"/> do not care. For an object store that cannot append (S3,
/// Azure Blob Storage, FluentStorage), derive from <see cref="BsyncStagedBlobStore"/>, which stages uploads on disk.
/// </summary>
public interface IBsyncBlobStore
{
    /// <summary>Whether a verified object with this hash exists.</summary>
    Task<bool> ExistsAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a verified object, or returns <see langword="null"/>. Return a seekable stream so proxied downloads resume
    /// with range requests: one that cannot seek is always served whole, and a client holding part of it cannot continue.
    /// </summary>
    Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>How many bytes the partial upload <paramref name="upload"/> holds.</summary>
    Task<long> GetReceivedAsync(string upload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Appends <paramref name="content"/> to the partial upload if it currently holds exactly <paramref name="offset"/>
    /// bytes, writing at most <paramref name="limit"/> bytes in total. Returns the bytes held afterwards, or
    /// <see langword="null"/> (and leaves the upload unchanged) when it holds a different number of bytes. An upload that
    /// does not exist holds 0 bytes: only an append at offset 0 may create it (the blob routes count partial uploads that
    /// appends start against <see cref="BsyncBlobEndpointOptions.MaxPartialUploadsPerScope"/>).
    /// </summary>
    /// <exception cref="InvalidDataException">The upload would exceed <paramref name="limit"/>.</exception>
    Task<long?> AppendAsync(string upload, long offset, Stream content, long limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies that the partial upload hashes to <paramref name="sha256"/> and makes it the object (keeping an existing
    /// object instead, so there is never a second one). Returns <see langword="false"/> and discards the partial upload on a
    /// mismatch.
    /// </summary>
    Task<bool> CompleteAsync(string upload, string sha256, CancellationToken cancellationToken = default);

    /// <summary>
    /// The size of <paramref name="upload"/> when <see cref="CompleteAsync"/> verified it as <paramref name="sha256"/> and the
    /// completion was not yet forgotten, else <see langword="null"/>. Lets a finish repeated after a fault (recording access
    /// failed, the process stopped) record access without a new upload (A13). Default: <see langword="null"/>, so such a
    /// finish restarts the upload.
    /// </summary>
    Task<long?> GetCompletedSizeAsync(string upload, string sha256, CancellationToken cancellationToken = default) => Task.FromResult<long?>(null);

    /// <summary>Forgets a completion recorded by <see cref="CompleteAsync"/> once access was recorded (A13). Default: nothing.</summary>
    Task ForgetCompletedAsync(string upload, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// A short-lived URL to which a client sends the whole content of the upload <paramref name="upload"/> in one
    /// <c>PUT</c>, bypassing the application server, or <see langword="null"/> when the store has none (the default).
    /// Content stored that way is verified by <see cref="CompleteAsync"/> like a chunked upload, and
    /// <see cref="GetReceivedAsync"/> reports its full length once stored.
    /// </summary>
    Task<Uri?> PresignWriteAsync(string upload, long size, TimeSpan validity, CancellationToken cancellationToken = default) => Task.FromResult<Uri?>(null);

    /// <summary>A short-lived URL serving the object directly, or <see langword="null"/> when the store has none.</summary>
    Task<Uri?> PresignReadAsync(string sha256, TimeSpan validity, CancellationToken cancellationToken = default) => Task.FromResult<Uri?>(null);

    /// <summary>
    /// Every object, with when it was last stored (for <see cref="BsyncBlobCollector"/>). A <see cref="CompleteAsync"/> that
    /// finds the object already stored (deduplication) counts as storing it again: the collector's grace period protects
    /// content from its latest upload until the document naming it is written, not from its first. So does <see cref="TouchAsync"/>.
    /// </summary>
    IAsyncEnumerable<(string Sha256, DateTimeOffset Stored)> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the existing object <paramref name="sha256"/> as stored now, so <see cref="ListAsync"/> reports the time, and
    /// returns whether it exists (<see langword="false"/> when it does not). The blob routes call it when they answer an
    /// upload "complete" without new bytes, because the caller's scope already holds the content: the collector's grace
    /// period then protects the content until the document attaching it again is written, however long ago it was stored.
    /// The routes touch one object at most once per <see cref="BsyncBlobEndpointOptions.TouchInterval"/> and only check
    /// <see cref="ExistsAsync"/> in between, so a touch may cost a copy of the object without letting callers repeat it.
    /// </summary>
    Task<bool> TouchAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>Deletes an object.</summary>
    Task DeleteAsync(string sha256, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the object <paramref name="sha256"/> unless it was stored (<see cref="CompleteAsync"/>, <see cref="TouchAsync"/>)
    /// at or after <paramref name="storedBefore"/>, and returns whether it deleted it (for <see cref="BsyncBlobCollector"/>).
    /// The default deletes without checking, which leaves a short window: content stored again between the collector's last
    /// listing and this call is lost. Override it when the store can check and delete in one step (a conditional delete, or
    /// a lock shared with <see cref="CompleteAsync"/> and <see cref="TouchAsync"/>, as <see cref="BsyncFileSystemBlobStore"/> does).
    /// </summary>
    async Task<bool> DeleteStaleAsync(string sha256, DateTimeOffset storedBefore, CancellationToken cancellationToken = default)
    {
        await DeleteAsync(sha256, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Deletes partial uploads not appended to since <paramref name="before"/>, and completions older than that which were
    /// never forgotten. Returns how many partial uploads.
    /// </summary>
    Task<int> PurgePartialsAsync(DateTimeOffset before, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the partial upload <paramref name="upload"/>, also one stored through a presigned URL: the blob routes call it
    /// when a finish is refused (too large, over the quota), so the refused bytes are not kept. Default: nothing, so the
    /// partial upload stays until <see cref="PurgePartialsAsync"/> removes it.
    /// </summary>
    Task DiscardPartialAsync(string upload, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// How many partial uploads the caller scope <paramref name="scope"/> holds and how many bytes they hold together: the
    /// uploads whose keys <see cref="BsyncFileSystemBlobStore.UploadKey"/> made for the scope (their names start with
    /// <see cref="BsyncFileSystemBlobStore.UploadKeyPrefix"/>), also those stored through a presigned URL. The blob routes
    /// bound them per scope (<see cref="BsyncBlobEndpointOptions.MaxPartialUploadsPerScope"/>,
    /// <see cref="BsyncBlobEndpointOptions.MaxPartialBytesPerScope"/>). Default <see langword="null"/>: unknown, and the
    /// routes apply no such bound.
    /// </summary>
    Task<(int Count, long Bytes)?> GetPartialUsageAsync(string scope, CancellationToken cancellationToken = default) => Task.FromResult<(int Count, long Bytes)?>(null);
}
