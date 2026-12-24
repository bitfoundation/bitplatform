using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.Bsync;

/// <summary>
/// The blob routes (protocol §8.6, task F1). Uploads are resumable and per scope: a scope proves it has the content by
/// uploading it, even when another scope already stored the same bytes, so a hash never reveals what others hold; the
/// object itself is stored once. Anonymous callers are refused with 401 unless
/// <see cref="BsyncEndpointOptions.AllowAnonymous"/> is set. Reads are allowed by <see cref="IBsyncBlobAccess.CanReadAsync"/> and answered with 404
/// otherwise (whether content exists is not disclosed). Records <c>bsync.server.blob.bytes</c> and
/// <c>bsync.server.blob.requests</c> on the <c>Bsync.Server</c> meter.
/// </summary>
internal static class BsyncBlobEndpoints
{
    private static readonly Counter<long> Bytes = BsyncEndpoints.ServerMeter.CreateCounter<long>(
        "bsync.server.blob.bytes", "By", "Attachment bytes received and served (not counting presigned downloads), by direction.");

    private static readonly Counter<long> Requests = BsyncEndpoints.ServerMeter.CreateCounter<long>(
        "bsync.server.blob.requests", "{request}", "Blob requests, by endpoint and result.");

    /// <summary>
    /// Maps <c>POST {prefix}/{sha256}/uploads</c>, <c>PUT {prefix}/{sha256}/uploads/{offset}</c>,
    /// <c>POST {prefix}/{sha256}/uploads/finish</c> and <c>GET {prefix}/{sha256}</c>. The caller's scope comes from
    /// <paramref name="options"/> (<see cref="BsyncEndpointOptions.ResolveScope"/>), as for the sync routes.
    /// </summary>
    /// <returns>The route group, for adding authorization.</returns>
    internal static RouteGroupBuilder MapBitBsyncBlobs(
        IEndpointRouteBuilder endpoints,
        IBsyncBlobStore store,
        IBsyncBlobAccess access,
        BsyncEndpointOptions options,
        BsyncBlobEndpointOptions? blobOptions = null,
        string prefix = "sync/blobs")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(options);
        blobOptions ??= new BsyncBlobEndpointOptions();
        options.WarnIfShared(
            endpoints.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("Bsync.Server") ?? NullLogger.Instance,
            prefix.Trim('/'));
        var group = endpoints.MapGroup($"{prefix.Trim('/')}/{{sha256}}");
        var touches = new Touches(store, blobOptions.TouchInterval, options.TimeProvider);
        var partials = new Partials(store, blobOptions);

        // Starts or resumes an upload: how much the server already holds, and a presigned upload URL when the store offers
        // one and nothing is held yet.
        group.MapPost("/uploads", Admitted(options, blobOptions, "start", async http =>
        {
            if (Caller(http, options) is not { } caller || !long.TryParse(http.Request.Query["size"], out var size) || size < 0)
            {
                await RefuseAsync(http, "start", StatusCodes.Status400BadRequest);
                return;
            }

            if (size > blobOptions.MaxSize)
            {
                await RefuseAsync(http, "start", StatusCodes.Status413PayloadTooLarge, BsyncBlobCodes.TooLarge);
                return;
            }

            var sha256 = Sha(http);
            if (await HoldsAsync(access, touches, caller, sha256, http.RequestAborted))
            {
                Requests.Add(1, Tag("start"), Ok);
                await StatusAsync(http, StatusCodes.Status200OK, size, complete: true);
            }
            else if (blobOptions.AuthorizeUploadAsync is { } quota && !await quota(caller, sha256, size, http.RequestAborted))
            {
                await RefuseAsync(http, "start", StatusCodes.Status413PayloadTooLarge, QuotaExceeded);
            }
            else
            {
                var upload = BsyncFileSystemBlobStore.UploadKey(caller.Scope, sha256);
                var received = await store.GetReceivedAsync(upload, http.RequestAborted);
                if (await partials.ExceededAsync(caller.Scope, received, size, http.RequestAborted))
                {
                    await RefuseAsync(http, "start", StatusCodes.Status429TooManyRequests, UploadsExceeded, PartialsRetryAfter);
                    return;
                }

                Requests.Add(1, Tag("start"), Ok);
                var direct = received == 0 ? await store.PresignWriteAsync(upload, size, blobOptions.PresignedWriteValidity, http.RequestAborted) : null;
                await StatusAsync(http, StatusCodes.Status200OK, received, complete: false, direct);
            }
        }));

        // Appends one chunk at the offset the client believes the server is at; 409 with the real offset otherwise.
        group.MapPut("/uploads/{offset:long}", Admitted(options, blobOptions, "append", async http =>
        {
            if (Caller(http, options) is not { } caller || !long.TryParse(http.Request.RouteValues["offset"]?.ToString(), out var offset) || offset < 0)
            {
                await RefuseAsync(http, "append", StatusCodes.Status400BadRequest);
                return;
            }

            // The size the upload reaches with this chunk; a body of unknown length may grow it to the limit.
            var length = http.Request.ContentLength;
            if (length > blobOptions.MaxSize - offset)
            {
                await RefuseAsync(http, "append", StatusCodes.Status413PayloadTooLarge, BsyncBlobCodes.TooLarge);
                return;
            }

            var total = length is { } known ? offset + known : blobOptions.MaxSize;
            var sha256 = Sha(http);
            var upload = BsyncFileSystemBlobStore.UploadKey(caller.Scope, sha256);
            if (blobOptions.AuthorizeUploadAsync is { } quota && !await quota(caller, sha256, total, http.RequestAborted))
            {
                // B9: every chunk is stored only within the quota, also when the client appends without starting: asking
                // only at the first chunk would let later ones grow the upload to MaxSize.
                await RefuseAsync(http, "append", StatusCodes.Status413PayloadTooLarge, QuotaExceeded);
                return;
            }

            // Asked at every chunk too, as the quota: a client may append without starting. The reservation holds the bytes
            // this chunk may still add until it is stored, so concurrent chunks of the scope cannot pass the bound together.
            // An append counts as starting an upload when the store holds none for it, whatever offset the client claims
            // (a store that created one at a non-zero offset would otherwise start uploads past the count).
            var held = offset > 0 && await store.GetReceivedAsync(upload, http.RequestAborted) == 0 ? 0 : offset;
            using var reservation = await partials.ReserveAsync(caller.Scope, held, total, length is not null, http.RequestAborted);
            if (reservation is null)
            {
                await RefuseAsync(http, "append", StatusCodes.Status429TooManyRequests, UploadsExceeded, PartialsRetryAfter);
                return;
            }

            try
            {
                // Limited to the authorized size, so a body longer than its Content-Length stores no more; a body of unknown
                // length is also limited to what the scope's partial uploads may still hold.
                if (await store.AppendAsync(upload, offset, http.Request.Body, reservation.Limit, http.RequestAborted) is { } received)
                {
                    Bytes.Add(received - offset, new KeyValuePair<string, object?>("bsync.direction", "upload"));
                    Requests.Add(1, Tag("append"), Ok);
                    await StatusAsync(http, StatusCodes.Status200OK, received, complete: false);
                    return;
                }

                Requests.Add(1, Tag("append"), Result("offset-mismatch"));
                await StatusAsync(http, StatusCodes.Status409Conflict, await store.GetReceivedAsync(upload, http.RequestAborted), complete: false);
            }
            catch (InvalidDataException) when (reservation.Limit < total)
            {
                await RefuseAsync(http, "append", StatusCodes.Status429TooManyRequests, UploadsExceeded, PartialsRetryAfter);
            }
            catch (InvalidDataException)
            {
                await RefuseAsync(http, "append", StatusCodes.Status413PayloadTooLarge, BsyncBlobCodes.TooLarge);
            }
        }));

        // Verifies the hash and records that this scope holds the content. Repeating it (a lost response, a failed access
        // record) is harmless and needs no new upload when the store keeps completions (A13).
        group.MapPost("/uploads/finish", Admitted(options, blobOptions, "finish", async http =>
        {
            if (Caller(http, options) is not { } caller)
            {
                await RefuseAsync(http, "finish", StatusCodes.Status400BadRequest);
                return;
            }

            var sha256 = Sha(http);
            if (await HoldsAsync(access, touches, caller, sha256, http.RequestAborted))
            {
                Requests.Add(1, Tag("finish"), Ok);
                await StatusAsync(http, StatusCodes.Status200OK, 0, complete: true);
                return;
            }

            var upload = BsyncFileSystemBlobStore.UploadKey(caller.Scope, sha256);
            if (await store.GetCompletedSizeAsync(upload, sha256, http.RequestAborted) is { } completed
                && await touches.TouchAsync(sha256, http.RequestAborted))
            {
                // A13: verified earlier, but recording access failed or its answer was lost. The content is still stored
                // (the collector may have removed it since) and counts as stored now, like the upload being finished again.
                await access.RecordAsync(caller, sha256, completed, http.RequestAborted);
                await store.ForgetCompletedAsync(upload, http.RequestAborted);
                Requests.Add(1, Tag("finish"), Ok);
                await StatusAsync(http, StatusCodes.Status200OK, completed, complete: true);
                return;
            }

            var size = await store.GetReceivedAsync(upload, http.RequestAborted);
            if (size == 0 && sha256 != EmptySha256)
            {
                // Nothing held to verify (purged, or completed by a store that keeps no completions): restart the upload
                // rather than reporting a hash mismatch, which clients treat as corruption (A13).
                Requests.Add(1, Tag("finish"), Result("restart"));
                await StatusAsync(http, StatusCodes.Status200OK, 0, complete: false);
                return;
            }

            if (size > blobOptions.MaxSize)
            {
                // Only possible through a presigned upload, which the store cannot limit.
                await store.DiscardPartialAsync(upload, http.RequestAborted);
                await RefuseAsync(http, "finish", StatusCodes.Status413PayloadTooLarge, BsyncBlobCodes.TooLarge);
                return;
            }

            if (blobOptions.AuthorizeUploadAsync is { } quota && !await quota(caller, sha256, size, http.RequestAborted))
            {
                // The refused bytes are not kept (a mismatch is discarded by CompleteAsync).
                await store.DiscardPartialAsync(upload, http.RequestAborted);
                await RefuseAsync(http, "finish", StatusCodes.Status413PayloadTooLarge, QuotaExceeded);
                return;
            }

            if (size == 0)
            {
                // The empty content has no bytes to append: hold an empty upload so it is verified like any other.
                await store.AppendAsync(upload, 0, Stream.Null, blobOptions.MaxSize, http.RequestAborted);
            }

            if (!await store.CompleteAsync(upload, sha256, http.RequestAborted))
            {
                // A concurrent finish of the same upload may have completed it first (it held the upload's lock): its
                // completion record lasts until it has recorded access, so check that first, then the access itself.
                if (await store.GetCompletedSizeAsync(upload, sha256, http.RequestAborted) is { } concurrent)
                {
                    await access.RecordAsync(caller, sha256, concurrent, http.RequestAborted);
                    Requests.Add(1, Tag("finish"), Ok);
                    await StatusAsync(http, StatusCodes.Status200OK, concurrent, complete: true);
                    return;
                }

                if (await HoldsAsync(access, touches, caller, sha256, http.RequestAborted))
                {
                    Requests.Add(1, Tag("finish"), Ok);
                    await StatusAsync(http, StatusCodes.Status200OK, size, complete: true);
                    return;
                }

                await RefuseAsync(http, "finish", StatusCodes.Status422UnprocessableEntity, BsyncBlobCodes.HashMismatch);
                return;
            }

            await access.RecordAsync(caller, sha256, size, http.RequestAborted);
            await store.ForgetCompletedAsync(upload, http.RequestAborted);
            Requests.Add(1, Tag("finish"), Ok);
            await StatusAsync(http, StatusCodes.Status200OK, size, complete: true);
        }));

        // Optional v1 tickets keep application credentials on the authority request. Old clients retain redirect behavior.
        group.MapGet("/download", Admitted(options, blobOptions, "ticket", async http =>
        {
            if (Caller(http, options) is not { } caller)
            { await RefuseAsync(http, "ticket", StatusCodes.Status400BadRequest); return; }
            var sha256 = Sha(http);
            if (!await access.CanReadAsync(caller, sha256, http.RequestAborted) || !await store.ExistsAsync(sha256, http.RequestAborted))
            { await RefuseAsync(http, "ticket", StatusCodes.Status404NotFound); return; }
            var direct = await store.PresignReadAsync(sha256, blobOptions.PresignedReadValidity, http.RequestAborted);
            http.Response.Headers.CacheControl = "no-store";
            http.Response.ContentType = "application/json; charset=utf-8";
            Requests.Add(1, Tag("ticket"), Ok);
            await WriteJsonAsync(http, writer =>
            {
                writer.WriteNumber("schema", 1);
                if (direct is null) writer.WriteNull("downloadUrl"); else writer.WriteString("downloadUrl", direct.AbsoluteUri);
            });
        }));

        // Reads a blob the caller may read: a redirect to a presigned URL when the store has them, else the bytes, with
        // range requests (resumable downloads) either way.
        group.MapGet("/", Admitted(options, blobOptions, "read", async http =>
        {
            if (Caller(http, options) is not { } caller)
            {
                await RefuseAsync(http, "read", StatusCodes.Status400BadRequest);
                return;
            }

            var sha256 = Sha(http);
            if (!await access.CanReadAsync(caller, sha256, http.RequestAborted))
            {
                await RefuseAsync(http, "read", StatusCodes.Status404NotFound);
                return;
            }

            if (http.Request.Query["proxy"] != "1" && await store.PresignReadAsync(sha256, blobOptions.PresignedReadValidity, http.RequestAborted) is { } direct)
            {
                Requests.Add(1, Tag("read"), Result("redirect"));
                await Results.Redirect(direct.ToString(), permanent: false, preserveMethod: true).ExecuteAsync(http);
                return;
            }

            if (await store.OpenReadAsync(sha256, http.RequestAborted) is not { } stream)
            {
                await RefuseAsync(http, "read", StatusCodes.Status404NotFound);
                return;
            }

            Requests.Add(1, Tag("read"), Ok);
            http.Response.Headers.ContentDisposition = $"attachment; filename=\"{sha256}\"";
            await Results.Stream(new CountingStream(stream), "application/octet-stream", enableRangeProcessing: true).ExecuteAsync(http);
        }));

        return group;
    }

    private static readonly KeyValuePair<string, object?> Ok = Result("ok");

    /// <summary>The problem code of an upload the application's quota refused (B9).</summary>
    private const string QuotaExceeded = "blob-quota-exceeded";

    /// <summary>The problem code of an upload refused because its scope holds too many partial uploads, or too many bytes in them.</summary>
    private const string UploadsExceeded = "blob-uploads-exceeded";

    /// <summary>How long a scope refused for its partial uploads waits before it tries again.</summary>
    private static readonly TimeSpan PartialsRetryAfter = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The bounds on a scope's partial uploads (<see cref="BsyncBlobEndpointOptions.MaxPartialUploadsPerScope"/>,
    /// <see cref="BsyncBlobEndpointOptions.MaxPartialBytesPerScope"/>) in this process. The store reports what the scope's
    /// partial uploads hold (<see cref="IBsyncBlobStore.GetPartialUsageAsync"/>), but not what appends still streaming will
    /// add: each append therefore holds a reservation, from its admission until the store returns, for the bytes it may still
    /// write, and counts as a partial upload when it started one. Admissions of one scope run one at a time, so two concurrent
    /// requests cannot both see room that only one of them may take. A reservation counts the bytes already written by its
    /// append twice (once in the store's report), so concurrent appends are bounded conservatively; several server
    /// processes still pass the bounds by the appends they admit at once.
    /// </summary>
    private sealed class Partials(IBsyncBlobStore store, BsyncBlobEndpointOptions options)
    {
        private readonly Dictionary<string, ScopeState> _scopes = new(StringComparer.Ordinal);

        /// <summary>Whether an upload holding <paramref name="held"/> bytes may not grow to <paramref name="total"/> (a start: nothing is reserved).</summary>
        public async Task<bool> ExceededAsync(string scope, long held, long total, CancellationToken cancellationToken)
        {
            using var reservation = await ReserveAsync(scope, held, total, lengthKnown: true, cancellationToken).ConfigureAwait(false);
            return reservation is null;
        }

        /// <summary>
        /// Admits an append to an upload holding <paramref name="held"/> bytes that grows it to at most <paramref name="total"/>,
        /// or returns <see langword="null"/> when the scope's bounds refuse it: a new upload (nothing held) when the scope
        /// already holds <see cref="BsyncBlobEndpointOptions.MaxPartialUploadsPerScope"/> partial uploads, or an upload that
        /// would take the bytes of the scope's partial uploads beyond <see cref="BsyncBlobEndpointOptions.MaxPartialBytesPerScope"/>
        /// while others hold or reserve some. A body of unknown length (<paramref name="lengthKnown"/> false, <paramref name="total"/>
        /// the size limit) is admitted with a <see cref="Reservation.Limit"/> lowered to what the scope may still hold. Dispose
        /// the reservation once the append returned. Unbounded when the store does not report partial uploads.
        /// </summary>
        public async Task<Reservation?> ReserveAsync(string scope, long held, long total, bool lengthKnown, CancellationToken cancellationToken)
        {
            ScopeState state;
            lock (_scopes)
            {
                if (_scopes.TryGetValue(scope, out var existing))
                {
                    state = existing;
                }
                else
                {
                    _scopes[scope] = state = new ScopeState();
                }

                state.Users++;
            }

            var admitted = false;
            try
            {
                await state.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    // Read under the gate: an append admitted earlier has either stored its bytes (they are in the report) or
                    // still holds its reservation.
                    if (await store.GetPartialUsageAsync(scope, cancellationToken).ConfigureAwait(false) is not { } usage)
                    {
                        admitted = true;
                        return new Reservation(this, scope, state, total, isNew: false, growth: 0);
                    }

                    int starting;
                    long reserved;
                    lock (state)
                    {
                        starting = state.Starting;
                        reserved = state.Reserved;
                    }

                    if (held == 0 && usage.Count + starting >= options.MaxPartialUploadsPerScope)
                    {
                        return null;
                    }

                    var others = Math.Max(0, usage.Bytes - held) + reserved;
                    var limit = total;
                    if (others > 0 && others + total > options.MaxPartialBytesPerScope)
                    {
                        limit = options.MaxPartialBytesPerScope - others;
                        if (lengthKnown || limit <= held)
                        {
                            return null;
                        }
                    }

                    admitted = true;
                    return new Reservation(this, scope, state, limit, isNew: held == 0, growth: Math.Max(0, limit - held));
                }
                finally
                {
                    state.Gate.Release();
                }
            }
            finally
            {
                if (!admitted)
                {
                    Leave(scope, state);
                }
            }
        }

        private void Leave(string scope, ScopeState state)
        {
            lock (_scopes)
            {
                if (--state.Users == 0)
                {
                    _scopes.Remove(scope);
                }
            }
        }

        /// <summary>A scope's admission gate and the appends it admitted that are still running.</summary>
        public sealed class ScopeState
        {
            public readonly SemaphoreSlim Gate = new(1, 1);

            /// <summary>Admissions in progress and reservations not yet disposed; the state is dropped at zero.</summary>
            public int Users;

            /// <summary>Running appends that started a new upload.</summary>
            public int Starting;

            /// <summary>The bytes running appends may still add.</summary>
            public long Reserved;
        }

        /// <summary>An admitted append: what it may grow its upload to, held against the scope's bounds until disposed.</summary>
        public sealed class Reservation : IDisposable
        {
            private readonly Partials _owner;
            private readonly string _scope;
            private readonly ScopeState _state;
            private readonly bool _isNew;
            private readonly long _growth;
            private int _disposed;

            internal Reservation(Partials owner, string scope, ScopeState state, long limit, bool isNew, long growth)
            {
                (_owner, _scope, _state, Limit, _isNew, _growth) = (owner, scope, state, limit, isNew, growth);
                lock (state)
                {
                    state.Starting += isNew ? 1 : 0;
                    state.Reserved += growth;
                }
            }

            /// <summary>The size the upload may reach with this append.</summary>
            public long Limit { get; }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                {
                    return;
                }

                lock (_state)
                {
                    _state.Starting -= _isNew ? 1 : 0;
                    _state.Reserved -= _growth;
                }

                _owner.Leave(_scope, _state);
            }
        }
    }

    /// <summary>The SHA-256 of empty content.</summary>
    private const string EmptySha256 = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

    /// <summary>
    /// Runs before every blob handler: refuses anonymous callers with 401 unless the options allow them (A1), checks the
    /// <c>Bsync-Protocol</c> header (A12) and sets <c>X-Content-Type-Options: nosniff</c> on every answer.
    /// </summary>
    private static RequestDelegate Admitted(BsyncEndpointOptions options, BsyncBlobEndpointOptions blobOptions, string endpoint, RequestDelegate handler) => http =>
    {
        http.Response.Headers.XContentTypeOptions = "nosniff";
        if (!options.Admits(http))
        {
            return RefuseAsync(http, endpoint, StatusCodes.Status401Unauthorized, BsyncErrorCodes.Unauthorized);
        }

        var protocol = http.Request.Headers["Bsync-Protocol"];
        if (protocol.Count > 0 && (protocol.Count != 1 || protocol[0] != BsyncEndpoints.ProtocolVersion))
        {
            return RefuseAsync(http, endpoint, StatusCodes.Status400BadRequest, BsyncErrorCodes.UpgradeRequired);
        }

        // Plain reads may redirect to an object store and stay exempt (see RequireProtocolHeader).
        var exempt = endpoint == "read" && http.Request.Query["proxy"] != "1";
        if (protocol.Count == 0 && blobOptions.RequireProtocolHeader && !exempt)
        {
            return RefuseAsync(http, endpoint, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest);
        }

        return handler(http);
    };

    private static KeyValuePair<string, object?> Tag(string endpoint) => new("bsync.endpoint", endpoint);

    private static KeyValuePair<string, object?> Result(string result) => new("bsync.result", result);

    /// <summary>
    /// Whether the caller's scope holds <paramref name="sha256"/> and the content is still stored, which then counts as
    /// stored now (<see cref="IBsyncBlobStore.TouchAsync"/>). An access record alone is not enough: when the collector
    /// removed the object but its record stayed (the application did not drop it), answering "complete" would leave the
    /// client sure of an upload the server cannot serve, so it uploads again. And the answer "complete" stands for an
    /// upload: the content is being attached again, possibly long after it was stored and after its last document was
    /// deleted, so the collector's grace period must start again or it could remove the content before that document is
    /// written. Touches are bounded per object (<see cref="Touches"/>).
    /// </summary>
    private static async Task<bool> HoldsAsync(IBsyncBlobAccess access, Touches touches, BsyncCallContext caller, string sha256, CancellationToken cancellationToken) =>
        await access.HoldsAsync(caller, sha256, cancellationToken) && await touches.TouchAsync(sha256, cancellationToken);

    /// <summary>
    /// <see cref="IBsyncBlobStore.TouchAsync"/> at most once per <see cref="BsyncBlobEndpointOptions.TouchInterval"/> and
    /// object in this process; in between only <see cref="IBsyncBlobStore.ExistsAsync"/>. The objects touched recently are
    /// remembered up to <paramref name="capacity"/>: forgetting one only costs one more touch, never a missed one. When the
    /// objects remembered are all recent, the one touched longest ago is forgotten, not all of them.
    /// </summary>
    internal sealed class Touches(IBsyncBlobStore store, TimeSpan interval, TimeProvider time, int capacity = 10_000)
    {

        private readonly ConcurrentDictionary<string, DateTimeOffset> _recent = new(StringComparer.Ordinal);

        /// <summary>Marks the object stored now, or checks that it exists when it was marked recently; false when it is gone.</summary>
        public async Task<bool> TouchAsync(string sha256, CancellationToken cancellationToken)
        {
            var now = time.GetUtcNow();
            if (interval > TimeSpan.Zero && _recent.TryGetValue(sha256, out var touched) && now - touched < interval && now >= touched)
            {
                if (await store.ExistsAsync(sha256, cancellationToken).ConfigureAwait(false))
                {
                    return true;
                }

                _recent.TryRemove(new KeyValuePair<string, DateTimeOffset>(sha256, touched));
                return false;
            }

            if (!await store.TouchAsync(sha256, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            if (interval > TimeSpan.Zero)
            {
                if (_recent.Count >= capacity && !_recent.ContainsKey(sha256))
                {
                    KeyValuePair<string, DateTimeOffset>? oldest = null;
                    foreach (var entry in _recent)
                    {
                        if (now - entry.Value >= interval || now < entry.Value)
                        {
                            _recent.TryRemove(entry);
                        }
                        else if (oldest is null || entry.Value < oldest.Value.Value)
                        {
                            oldest = entry;
                        }
                    }

                    if (_recent.Count >= capacity && oldest is { } evicted)
                    {
                        _recent.TryRemove(evicted);
                    }
                }

                // The time before the touch began: the object's stored time is at least this.
                _recent[sha256] = now;
            }

            return true;
        }
    }

    /// <summary>The route's content hash, which <see cref="Caller"/> has checked is 64 lowercase hexadecimal digits.</summary>
    private static string Sha(HttpContext http) =>
        http.Request.RouteValues["sha256"] is string sha256 && IsSha256(sha256)
            ? sha256
            : throw new InvalidOperationException("The route's content hash was not validated.");

    /// <summary>A lowercase hexadecimal SHA-256: the only form a hash from the URL may take before it names a file or key.</summary>
    private static bool IsSha256(string value) => value.Length == 64 && value.All(char.IsAsciiHexDigitLower);

    private static Task RefuseAsync(HttpContext http, string endpoint, int status, string? code = null, TimeSpan? retryAfter = null)
    {
        Requests.Add(1, Tag(endpoint), Result(code ?? status.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        http.Response.StatusCode = status;
        if (retryAfter is { } delay)
        {
            http.Response.Headers.RetryAfter = ((int)Math.Ceiling(delay.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        if (code is null)
        {
            return Task.CompletedTask;
        }

        http.Response.ContentType = "application/problem+json";
        return WriteJsonAsync(http, writer =>
        {
            writer.WriteNumber("status", status);
            writer.WriteString("title", code);
            writer.WriteString("code", code);
        });
    }

    private static Task StatusAsync(HttpContext http, int status, long received, bool complete, Uri? uploadUrl = null)
    {
        http.Response.StatusCode = status;
        http.Response.ContentType = "application/json; charset=utf-8";
        return WriteJsonAsync(http, writer =>
        {
            writer.WriteNumber("received", received);
            writer.WriteBoolean("complete", complete);
            if (uploadUrl is not null)
            {
                writer.WriteString("uploadUrl", uploadUrl.AbsoluteUri);
            }
        });
    }

    private static async Task WriteJsonAsync(HttpContext http, Action<System.Text.Json.Utf8JsonWriter> members)
    {
        http.Response.Headers.CacheControl = "no-store";
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        await using (var writer = new System.Text.Json.Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            members(writer);
            writer.WriteEndObject();
        }

        await http.Response.Body.WriteAsync(buffer.WrittenMemory, http.RequestAborted);
    }

    private static BsyncCallContext? Caller(HttpContext http, BsyncEndpointOptions options) =>
        http.Request.RouteValues["sha256"] is string sha256 && IsSha256(sha256)
        && options.ResolveScope(http) is { } scope && BsyncIds.IsValid(scope)
            ? new BsyncCallContext(http.User, scope)
            : null;

    /// <summary>Counts the bytes served.</summary>
    private sealed class CountingStream(Stream inner) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => false;

        public override long Length => inner.Length;

        public override long Position { get => inner.Position; set => inner.Position = value; }

        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Count(await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }

        private static int Count(int read)
        {
            Bytes.Add(read, new KeyValuePair<string, object?>("bsync.direction", "download"));
            return read;
        }
    }
}
