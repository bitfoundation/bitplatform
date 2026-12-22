
namespace Bit.Bsync;

/// <summary>Options of the blob routes.</summary>
public sealed class BsyncBlobEndpointOptions
{
    /// <summary>The largest blob accepted. Default 200 MiB.</summary>
    public long MaxSize { get; init; } = 200L * 1024 * 1024;

    /// <summary>How long a presigned download URL is valid, when the store offers them. Default five minutes.</summary>
    public TimeSpan PresignedReadValidity { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>How long a presigned upload URL is valid, when the store offers them. Default fifteen minutes.</summary>
    public TimeSpan PresignedWriteValidity { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Refuses blob requests without <c>Bsync-Protocol: 1</c> with <c>400 invalid-request</c> (A12). The custom header
    /// makes every browser call CORS-preflighted, so cross-site pages cannot start uploads or probe for content with the
    /// user's cookies. Clients of this release or later send it; clients of earlier releases do not, so the default is
    /// <see langword="false"/> until they are retired. Plain reads (<c>GET {sha256}</c> without <c>proxy=1</c>) are exempt because they may redirect to
    /// an object store, which would then have to allow the header in its CORS rules; use download tickets to cover reads.
    /// A header with another value is always refused with <c>upgrade-required</c>.
    /// </summary>
    public bool RequireProtocolHeader { get; init; }

    /// <summary>
    /// Decides whether the caller's scope may store the content with <c>size</c> bytes (B9), for example against a
    /// per-tenant quota kept in the application's tables. Asked when an upload starts (with the declared size), before
    /// every chunk is stored (with the size the upload reaches with it, or <see cref="MaxSize"/> when the chunk has no
    /// <c>Content-Length</c>; a client may append without starting) and again at finish (with the size received: a presigned
    /// upload's real size is known only then). A refusal answers <c>413 blob-quota-exceeded</c>: a refused chunk is not
    /// stored, and a refused finish discards the upload (<see cref="IBsyncBlobStore.DiscardPartialAsync"/>).
    /// Content the scope already holds is never asked about. Default: no quota.
    /// </summary>
    public Func<BsyncCallContext, string, long, CancellationToken, ValueTask<bool>>? AuthorizeUploadAsync { get; init; }

    /// <summary>
    /// How many partial uploads (started or appended to, and not yet finished, discarded or purged) one scope may hold at a
    /// time. <see cref="MaxSize"/> and <see cref="AuthorizeUploadAsync"/> bound each upload, and a quota usually counts
    /// stored content only, so without this bound a scope could spread unlimited bytes over many uploads it never finishes.
    /// Starting or appending to one more answers <c>429 blob-uploads-exceeded</c> with a <c>Retry-After</c>; clients retry
    /// later, when uploads have finished or <see cref="BsyncBlobCollector"/> purged abandoned ones. Applied when the store
    /// reports the scope's partial uploads (<see cref="IBsyncBlobStore.GetPartialUsageAsync"/>, as
    /// <see cref="BsyncFileSystemBlobStore"/> and <see cref="BsyncStagedBlobStore"/> do), before anything is stored. An
    /// append that starts an upload counts from its admission, before its first byte is stored, so concurrent requests to
    /// one server process cannot pass the bound together; several server processes can, by the uploads they start at once.
    /// Keep it above the uploads one scope runs at once (every device of every user in it). Default 64.
    /// </summary>
    public int MaxPartialUploadsPerScope
    {
        get;
        init => field = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), "At least one partial upload must be allowed.");
    } = 64;

    /// <summary>
    /// How many bytes the partial uploads of one scope may hold together, as <see cref="MaxPartialUploadsPerScope"/> bounds
    /// their number (same refusal, same conditions): an upload is refused when it would grow beyond this with the bytes the
    /// scope's other partial uploads hold, or that appends still running may add (each one counts the size its chunk may
    /// reach from its admission until it is stored, so concurrent chunks to one server process cannot pass the bound
    /// together). A chunk without <c>Content-Length</c> is limited to what the scope may still hold. An upload that is the
    /// scope's only one is bounded by <see cref="MaxSize"/> alone. Default 2 GiB.
    /// </summary>
    public long MaxPartialBytesPerScope
    {
        get;
        init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), "The bound cannot be negative.");
    } = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// How often the routes mark one object stored now (<see cref="IBsyncBlobStore.TouchAsync"/>) when a scope that holds
    /// it attaches it again without uploading. Within this interval of the last touch by this server process they only
    /// check that it still exists (<see cref="IBsyncBlobStore.ExistsAsync"/>). A touch can cost as much as the object
    /// (<see cref="BsyncStagedBlobStore"/> reads it and writes it again by default), so without a bound a caller could make
    /// the server copy large objects over and over with cheap requests. <see cref="BsyncBlobCollector"/>'s grace period
    /// then counts from up to this long before an attachment: keep its <c>minimumAge</c> well above it. Default five
    /// minutes; <see cref="TimeSpan.Zero"/> touches every time.
    /// </summary>
    public TimeSpan TouchInterval
    {
        get;
        init => field = value >= TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value), "The interval cannot be negative.");
    } = TimeSpan.FromMinutes(5);
}
