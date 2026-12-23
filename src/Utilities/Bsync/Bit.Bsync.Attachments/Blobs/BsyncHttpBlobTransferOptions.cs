
namespace Bit.Bsync;

/// <summary>Options of <see cref="BsyncHttpBlobTransfer"/>.</summary>
public sealed class BsyncHttpBlobTransferOptions
{
    /// <summary>The blob routes' prefix (<c>MapBitBsyncBlobs</c>'s <c>prefix</c>). Default <c>sync/blobs</c>.</summary>
    public string BasePath { get; init; } = "sync/blobs";

    /// <summary>
    /// The size of one upload request and of one appended download chunk (a download is read until a whole chunk arrived,
    /// then appended once). Default 4 MiB, a multiple of the default chunked-encryption chunk size (1 MiB).
    /// </summary>
    public int ChunkSize { get; init; } = 4 * 1024 * 1024;

    /// <summary>
    /// Whether content is sent straight to a presigned URL when the server offers one (its store is an object store), so
    /// the bytes do not pass through the application server. Such an upload is one request; after an interruption it
    /// starts again from the beginning. Default <see langword="true"/>.
    /// </summary>
    public bool DirectUploads { get; init; } = true;

    /// <summary>
    /// The largest content sent to a presigned URL (B3). A direct upload is one request that restarts from the beginning
    /// after any interruption, including a transfer manager's attempt budget, so larger content goes in resumable chunks
    /// through the server instead. Default 8 MiB.
    /// </summary>
    public long MaxDirectUploadBytes { get; init; } = 8 * 1024 * 1024;

    /// <summary>
    /// Opts into the additive authenticated download-ticket endpoint. Requires a supporting server; unsupported routes
    /// fail explicitly. Presigned downloads use DirectClient and refresh once on 401/403. Default false preserves 0.2 clients/servers.
    /// </summary>
    public bool DownloadTickets { get; init; }

    /// <summary>
    /// The client for presigned URLs. It must not add the sync credentials (an object store refuses a second
    /// authorization). Do not attach application cookies, default credential headers or authentication handlers.
    /// Default a shared client without application handlers. Used for presigned uploads and opted-in download tickets.
    /// </summary>
    public HttpClient? DirectClient { get; init; }

    /// <summary>Optional durable multipart transport over the same account's metadata/ownership. Unsupported authorities fall back to the existing path.</summary>
    public BsyncResumableMultipartUpload? MultipartUploads { get; init; }
}
