using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Resumable, chunked transfers against the blob routes (protocol §8.6, task F1). Every step can fail (network loss,
/// process death); calling again continues from what the other side already holds. When the server offers presigned
/// URLs, downloads follow its redirect and uploads go straight to the object store (see
/// <see cref="BsyncHttpBlobTransferOptions.DirectUploads"/>). Records <c>bsync.blob.bytes</c> and
/// <c>bsync.blob.transfers</c> on the <c>Bsync</c> meter.
/// </summary>
public sealed class BsyncHttpBlobTransfer
{
    private static readonly Lazy<HttpClient> SharedDirectClient = new(() => new HttpClient { Timeout = TimeSpan.FromMinutes(30) });

    private readonly HttpClient _http;
    private readonly BsyncHttpBlobTransferOptions _options;
    private readonly string _base;

    /// <summary>Creates the transfer client on <paramref name="http"/> (credentials as for sync).</summary>
    public BsyncHttpBlobTransfer(HttpClient http, BsyncHttpBlobTransferOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        _http = http;
        _options = options ?? new BsyncHttpBlobTransferOptions();
        ArgumentOutOfRangeException.ThrowIfLessThan(_options.ChunkSize, 1024, nameof(options));
        _base = _options.BasePath.Trim('/');
    }

    /// <summary>The absolute blob route identity, used to partition durable transfer jobs. Contains no presigned URLs.</summary>
    public Uri Endpoint => Uri.TryCreate(_base, UriKind.Absolute, out var absolute) ? absolute
        : new Uri(_http.BaseAddress ?? throw new InvalidOperationException("Configure an absolute HttpClient.BaseAddress for managed transfers."), _base + "/");

    /// <summary>Best-effort progress for UI observers. Notifications can be lost; durable offsets/job states remain authoritative. Throwing observers are isolated.</summary>
    public event Action<BsyncBlobTransferProgress>? Progress;

    private void Report(string hash, BsyncBlobTransferDirection direction, long available, long total, bool verified = false)
    {
        if (available < 0 || available > total) throw new InvalidDataException("Invalid transfer progress offset.");
        if (verified) VerifiedBytes.Add(total, direction == BsyncBlobTransferDirection.Upload ? Up : Down);
        if (Progress is not { } observers) return;
        var value = new BsyncBlobTransferProgress(hash, direction, available, total, verified);
        foreach (Action<BsyncBlobTransferProgress> observer in observers.GetInvocationList())
        { try { observer(value); } catch (Exception) { /* UI observers cannot affect a durable transfer. */ } }
    }

    /// <summary>
    /// Uploads <paramref name="source"/> as <paramref name="sha256"/>, continuing a partial upload, and finishes it. A finish
    /// whose response was lost is safe to repeat: the server keeps one object per hash. Returns the bytes sent by this call.
    /// </summary>
    /// <exception cref="BsyncBlobCorruptedException">The server discarded the upload: the bytes did not match the hash.</exception>
    public async Task<long> UploadAsync(string sha256, IBsyncBlobSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(source.Length);
        var sent = 0L;
        var refreshedDirectUrl = false;
        var result = "failed";
        try
        {
            if (_options.MultipartUploads is { } multipart)
            {
                var multipartBytes = await multipart.UploadAsync(sha256, source,
                    (available, verified) => Report(sha256, BsyncBlobTransferDirection.Upload, available, source.Length, verified), cancellationToken).ConfigureAwait(false);
                if (multipartBytes is { } uploaded) { Bytes.Add(uploaded, Up); result = "complete"; return uploaded; }
            }
            var status = await StatusAsync(await SendAsync(HttpMethod.Post, $"{_base}/{sha256}/uploads?size={source.Length}", null, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
            var buffer = new byte[(int)Math.Min(_options.ChunkSize, Math.Max(source.Length, 1))];
            while (!status.Complete)
            {
                if (status.Received < 0 || status.Received > source.Length) throw new InvalidDataException("The server returned an invalid upload offset.");
                Report(sha256, BsyncBlobTransferDirection.Upload, status.Received, source.Length);
                if (status.UploadUrl is { } direct && status.Received == 0 && _options.DirectUploads && source.Length <= _options.MaxDirectUploadBytes)
                {
                    // Straight to the object store, in one request; the server verifies the hash at finish as usual.
                    await using (var stream = await source.OpenAsync(0, cancellationToken).ConfigureAwait(false))
                    {
                        using var whole = new StreamContent(stream);
                        whole.Headers.ContentLength = source.Length;
                        whole.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                        using var stored = await (_options.DirectClient ?? SharedDirectClient.Value).PutAsync(direct, whole, cancellationToken).ConfigureAwait(false);
                        if (stored.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                        {
                            if (refreshedDirectUrl) throw new IOException("The refreshed object-store upload URL was refused.");
                            refreshedDirectUrl = true;
                            status = await StatusAsync(await SendAsync(HttpMethod.Post, $"{_base}/{sha256}/uploads?size={source.Length}", null, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
                            continue;
                        }
                        stored.EnsureSuccessStatusCode();
                    }

                    sent += source.Length;
                    Bytes.Add(source.Length, Up);
                    status = new BsyncBlobUploadStatus(source.Length, false);
                    continue;
                }

                if (status.Received >= source.Length)
                {
                    var finish = await SendAsync(HttpMethod.Post, $"{_base}/{sha256}/uploads/finish", null, cancellationToken).ConfigureAwait(false);
                    if (finish.StatusCode == HttpStatusCode.UnprocessableEntity)
                    {
                        result = "corrupt";
                        throw new BsyncBlobCorruptedException($"The server discarded the upload of {sha256}: the bytes did not match the hash.");
                    }

                    status = await StatusAsync(finish, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                int count;
                await using (var stream = await source.OpenAsync(status.Received, cancellationToken).ConfigureAwait(false))
                {
                    count = await stream.ReadAtLeastAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, source.Length - status.Received)), 1, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
                }

                if (count == 0) throw new EndOfStreamException("The upload source ended before its declared length.");

                using var content = new ByteArrayContent(buffer, 0, count);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                var response = await SendAsync(HttpMethod.Put, $"{_base}/{sha256}/uploads/{status.Received}", content, cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    sent += count;
                    Bytes.Add(count, Up);
                }

                // 409: another device moved the upload on; continue from where the server is.
                status = await StatusAsync(response, cancellationToken, HttpStatusCode.Conflict).ConfigureAwait(false);
            }

            if (status.Received != source.Length) throw new InvalidDataException("Completed upload has an unexpected length.");
            Report(sha256, BsyncBlobTransferDirection.Upload, status.Received, source.Length, verified: true);
            result = "complete";
            return sent;
        }
        finally
        {
            Transfers.Add(1, Up, new KeyValuePair<string, object?>("bsync.result", result));
        }
    }

    /// <summary>Uploads verified content of <paramref name="cache"/>, continuing a partial upload.</summary>
    public async Task<long> UploadAsync(IBsyncBlobCache cache, string sha256, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cache);
        var size = await cache.SizeAsync(sha256, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The content {sha256} is not on this device.");
        return await UploadAsync(sha256, new CacheSource(cache, sha256, size), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Downloads the blob into <paramref name="cache"/>, continuing what it already holds, and verifies it (range requests;
    /// a server may redirect to a presigned URL). Returns the bytes received by this call; 0 when the content was already
    /// there. On a hash mismatch the partial transfer is discarded and <see cref="BsyncBlobCorruptedException"/> is thrown.
    /// </summary>
    public Task<long> DownloadAsync(IBsyncBlobCache cache, string sha256, long size, CancellationToken cancellationToken = default) =>
        DownloadCoreAsync(cache, sha256, size, false, null, cancellationToken);

    // The manager holds the physical content lock from revalidation through promotion and durable acknowledgement.
    internal Task<long> DownloadReplacementAsync(BsyncManagedBlobCache cache, string sha256, long size,
        Func<CancellationToken, Task> beforePromotion, CancellationToken cancellationToken)
    {
        if (!cache.SupportsVerifiedReplacement) throw new NotSupportedException("This provider has not opted into verified replacement.");
        return DownloadCoreAsync(cache, sha256, size, true, beforePromotion, cancellationToken);
    }

    private async Task<long> DownloadCoreAsync(IBsyncBlobCache cache, string sha256, long size, bool replacement,
        Func<CancellationToken, Task>? beforePromotion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        if (!replacement && await cache.SizeAsync(sha256, cancellationToken).ConfigureAwait(false) is { } existing)
        {
            if (existing != size) throw new BsyncBlobCorruptedException("Existing content length disagrees with the requested blob length; content was retained.");
            await using var verified = await cache.OpenReadAsync(sha256, cancellationToken).ConfigureAwait(false);
            // A recorded size without readable content (bytes lost under stale size metadata) is missing content, which
            // downloading restores; only readable bytes that fail verification are retained for explicit repair.
            if (verified is not null)
            {
                if (verified.Length != size ||
                    Convert.ToHexStringLower(await BsyncStreamingSha256.HashDataAsync(verified, cancellationToken).ConfigureAwait(false)) != sha256)
                    throw new BsyncBlobCorruptedException("Existing content failed verification; content was retained for explicit repair.");
                Report(sha256, BsyncBlobTransferDirection.Download, size, size, verified: true);
                return 0;
            }
        }

        var received = 0L;
        var result = "failed";
        try
        {
            var held = await cache.PartialLengthAsync(sha256, cancellationToken).ConfigureAwait(false);
            if (held > size)
            {
                await cache.DiscardPartialAsync(sha256, cancellationToken).ConfigureAwait(false);
                held = 0;
            }
            Report(sha256, BsyncBlobTransferDirection.Download, held, size);

            if (held < size)
            {
                using var response = await DownloadResponseAsync(sha256, held, cancellationToken).ConfigureAwait(false);
                if (held > 0 && response.StatusCode != HttpStatusCode.PartialContent)
                {
                    throw new HttpRequestException($"The server did not resume the download at {held} ({(int)response.StatusCode}).", null, response.StatusCode);
                }

                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentRange is { } range &&
                    (range.From != held || range.Length != size || range.To != size - 1))
                    throw new InvalidDataException("Download Content-Range disagrees with the requested object.");
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                var buffer = new byte[_options.ChunkSize];
                while (held < size)
                {
                    // Appended in whole chunks (B1): one append per ChunkSize bytes, not per socket read, since each append
                    // costs a durable write. Bytes that arrived before a failure are still kept, so a retry continues there.
                    var wanted = (int)Math.Min(buffer.Length, size - held);
                    var read = 0;
                    Exception? failure = null;
                    try
                    {
                        while (read < wanted)
                        {
                            var count = await stream.ReadAsync(buffer.AsMemory(read, wanted - read), cancellationToken).ConfigureAwait(false);
                            if (count == 0)
                            {
                                break;
                            }

                            read += count;
                        }
                    }
                    catch (Exception error) when (read > 0 && error is IOException or HttpRequestException or OperationCanceledException)
                    {
                        failure = error;
                    }

                    if (read == 0)
                    {
                        break;
                    }

                    await cache.AppendPartialAsync(sha256, buffer.AsMemory(0, read), CancellationToken.None).ConfigureAwait(false);
                    held += read;
                    received += read;
                    Bytes.Add(read, Down);
                    Report(sha256, BsyncBlobTransferDirection.Download, held, size);
                    if (failure is not null)
                    {
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
                    }

                    if (read < wanted)
                    {
                        break;
                    }
                }

                if (held < size)
                {
                    throw new IOException($"The download of {sha256} ended at {held} of {size} bytes.");
                }
                if (await stream.ReadAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false) != 0)
                {
                    await cache.DiscardPartialAsync(sha256, cancellationToken).ConfigureAwait(false);
                    throw new InvalidDataException("Download exceeds its announced content length; partial discarded.");
                }
            }

            if (size == 0) await cache.AppendPartialAsync(sha256, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
            if (beforePromotion is not null) await beforePromotion(cancellationToken).ConfigureAwait(false);
            if (!await cache.CompletePartialAsync(sha256, cancellationToken).ConfigureAwait(false))
            {
                result = "corrupt";
                throw new BsyncBlobCorruptedException($"The downloaded content of {sha256} does not match its hash; it was discarded.");
            }

            result = "complete";
            Report(sha256, BsyncBlobTransferDirection.Download, size, size, verified: true);
            return received;
        }
        finally
        {
            Transfers.Add(1, Down, new KeyValuePair<string, object?>("bsync.result", result));
        }
    }

    private const string ProtocolHeader = "Bsync-Protocol";

    private const string ProtocolVersion = "1";

    /// <summary>
    /// A request to the authority's blob routes, with <c>Bsync-Protocol: 1</c> so servers can require it (A12); older
    /// servers ignore it. Never used for presigned object-store URLs.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string uri, HttpContent? content, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, uri) { Content = content };
        request.Headers.Add(ProtocolHeader, ProtocolVersion);
        return await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> DownloadResponseAsync(string hash, long held, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            Uri? direct = null;
            if (_options.DownloadTickets)
            {
                using var ticketRequest = new HttpRequestMessage(HttpMethod.Get, $"{_base}/{hash}/download");
                ticketRequest.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                ticketRequest.Headers.Add(ProtocolHeader, ProtocolVersion);
                using var ticket = await _http.SendAsync(ticketRequest, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                ticket.EnsureSuccessStatusCode(); // No redirect fallback to an older server.
                await using var body = await ticket.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                var buffer = new byte[8193]; var length = await body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct).ConfigureAwait(false);
                if (length > 8192) throw new InvalidDataException("Download ticket exceeds 8 KiB.");
                using var document = JsonDocument.Parse(buffer.AsMemory(0, length), new() { MaxDepth = 4 });
                var root = document.RootElement;
                if (root.GetProperty("schema").GetInt32() != 1) throw new InvalidDataException("Unsupported download ticket schema.");
                if (root.GetProperty("downloadUrl").ValueKind != JsonValueKind.Null)
                {
                    if (!Uri.TryCreate(root.GetProperty("downloadUrl").GetString(), UriKind.Absolute, out direct) ||
                        direct.Scheme is not ("https" or "http") || direct.UserInfo.Length != 0 || direct.Fragment.Length != 0)
                        throw new InvalidDataException("Invalid presigned download URL.");
                }
            }
            using var request = new HttpRequestMessage(HttpMethod.Get, direct?.AbsoluteUri ?? $"{_base}/{hash}" + (_options.DownloadTickets ? "?proxy=1" : ""));
            if (held > 0) request.Headers.Range = new RangeHeaderValue(held, null);
            // Proxied reads carry the protocol header (A12); a plain read may be redirected to an object store, which
            // would then need the header in its CORS rules, so it is sent without.
            if (direct is null && _options.DownloadTickets) request.Headers.Add(ProtocolHeader, ProtocolVersion);
            var client = direct is null ? _http : _options.DirectClient ?? SharedDirectClient.Value;
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (direct is not null && response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                response.Dispose();
                if (attempt == 0) continue;
                throw new IOException("The refreshed object-store download URL was refused.");
            }
            return response;
        }
    }

    private static readonly KeyValuePair<string, object?> Up = new("bsync.direction", "upload");
    private static readonly KeyValuePair<string, object?> Down = new("bsync.direction", "download");

    private static readonly System.Diagnostics.Metrics.Counter<long> Bytes = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.blob.bytes", "By", "Attachment bytes transferred, by direction (upload, download).");

    private static readonly System.Diagnostics.Metrics.Counter<long> VerifiedBytes = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.blob.verified_bytes", "By", "Bytes locally hash-verified or acknowledged complete by the upload authority; repeat verification is counted again.");

    private static readonly System.Diagnostics.Metrics.Counter<long> Transfers = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.blob.transfers", "{transfer}", "Attachment transfers, by direction and result (complete, failed, corrupt).");

    private static async Task<BsyncBlobUploadStatus> StatusAsync(HttpResponseMessage response, CancellationToken cancellationToken, HttpStatusCode? alsoAccepted = null)
    {
        using (response)
        {
            if (!response.IsSuccessStatusCode && response.StatusCode != alsoAccepted)
            {
                response.EnsureSuccessStatusCode();
            }

            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = document.RootElement;
            var direct = root.TryGetProperty("uploadUrl", out var url) && url.ValueKind == JsonValueKind.String ? new Uri(url.GetString()!, UriKind.Absolute) : null;
            return new BsyncBlobUploadStatus(root.GetProperty("received").GetInt64(), root.GetProperty("complete").GetBoolean(), direct);
        }
    }

    /// <summary>Verified content of a cache, as an upload source.</summary>
    private sealed class CacheSource(IBsyncBlobCache cache, string sha256, long length) : IBsyncBlobSource
    {
        public long Length => length;

        public async ValueTask<Stream> OpenAsync(long offset, CancellationToken cancellationToken = default)
        {
            var stream = await cache.OpenReadAsync(sha256, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"The content {sha256} is not on this device.");
            stream.Seek(offset, SeekOrigin.Begin);
            return stream;
        }
    }
}
