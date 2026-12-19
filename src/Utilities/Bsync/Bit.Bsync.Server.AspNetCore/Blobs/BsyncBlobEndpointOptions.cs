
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
    /// user's cookies. Clients from 0.6.0 send it; earlier clients do not, so the default is <see langword="false"/> until
    /// they are retired. Plain reads (<c>GET {sha256}</c> without <c>proxy=1</c>) are exempt because they may redirect to
    /// an object store, which would then have to allow the header in its CORS rules; use download tickets to cover reads.
    /// A header with another value is always refused with <c>upgrade-required</c>.
    /// </summary>
    public bool RequireProtocolHeader { get; init; }

    /// <summary>
    /// Decides whether the caller's scope may store <c>size</c> more bytes of the content (B9), for example against a
    /// per-tenant quota kept in the application's tables. Asked when an upload starts, when its first chunk arrives (with
    /// the chunk's length; a client may append without starting) and again at finish (a presigned upload's real size is
    /// known only then); a refusal answers <c>413 blob-quota-exceeded</c> and keeps nothing.
    /// Content the scope already holds is never asked about. Default: no quota.
    /// </summary>
    public Func<BsyncCallContext, string, long, CancellationToken, ValueTask<bool>>? AuthorizeUploadAsync { get; init; }
}
