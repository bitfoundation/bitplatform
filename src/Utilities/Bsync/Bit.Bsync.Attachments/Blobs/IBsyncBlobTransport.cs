namespace Bit.Bsync;

/// <summary>
/// Moves content-addressed bytes between this device and the authority that holds attachments.
/// <see cref="BsyncHttpBlobTransfer"/> implements it over the HTTP blob routes; implement it to move bytes another way (a
/// different protocol, a message bus, a peer). <see cref="BsyncBlobTransferManager"/> keeps everything else: durable jobs,
/// resumption from what the cache holds, verification of every download before it is promoted, repair of missing or
/// corrupt content, retries and credential waits.
/// </summary>
/// <remarks>
/// Report failures as <see cref="BsyncTransportException"/>: <see cref="BsyncTransportException.StatusCode"/> 401 or 403 (or
/// the error code <see cref="BsyncErrorCodes.Unauthorized"/> / <see cref="BsyncErrorCodes.Forbidden"/>) waits for
/// credentials, 404 fails the job as <c>not-found</c>, 413 (or <see cref="BsyncErrorCodes.PayloadTooLarge"/>) as
/// <c>too-large</c>, and anything else is retried later with backoff. <see cref="IOException"/> and
/// <see cref="HttpRequestException"/> are retried too. Throw <see cref="BsyncBlobCorruptedException"/> when the authority
/// discarded an upload whose bytes did not match the hash.
/// </remarks>
public interface IBsyncBlobTransport
{
    /// <summary>
    /// The authority's identity: an absolute URI without user info, query or fragment, in any scheme. Durable transfer jobs
    /// and repair journals are partitioned by it, so keep it stable for one authority and never put credentials in it.
    /// </summary>
    Uri Endpoint { get; }

    /// <summary>
    /// Uploads <paramref name="source"/> as <paramref name="sha256"/>, continuing what the authority already holds, and
    /// returns once the authority has the complete, hash-verified object. Repeating a finished upload must succeed. Returns
    /// the bytes sent by this call.
    /// </summary>
    Task<long> UploadAsync(string sha256, IBsyncBlobSource source, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens the object <paramref name="sha256"/> of <paramref name="size"/> bytes from byte <paramref name="offset"/>: the
    /// returned stream yields exactly the bytes from <paramref name="offset"/> to the end. The manager appends them to the
    /// cache as they arrive (bytes received before a failure are kept, so the next attempt continues there), verifies the
    /// hash before promoting the content and disposes the stream.
    /// </summary>
    Task<Stream> OpenDownloadAsync(string sha256, long offset, long size, CancellationToken cancellationToken = default);
}
