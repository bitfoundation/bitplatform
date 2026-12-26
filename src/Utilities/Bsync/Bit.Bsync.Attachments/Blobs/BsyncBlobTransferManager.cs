using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Durable, account-scoped jobs over the resumable HTTP blob protocol (<see cref="BsyncHttpBlobTransfer"/>) or any other
/// <see cref="IBsyncBlobTransport"/>. Use metadata/cache/transport bound to one account. Endpoint identity partitions jobs;
/// credentials and presigned URLs are never persisted. Resumption, verification before promotion, repair and retries are
/// the manager's for every transport. The host must
/// keep pending-upload bytes pinned until completion/cancellation. Managed caches pin jobs until ReleaseTerminalAsync;
/// other cache implementations require host-owned pinning.
/// </summary>
public sealed partial class BsyncBlobTransferManager
{
    private readonly IBsyncOrchestrationStore _store;
    private readonly IBsyncBlobCache _cache;
    private readonly IBsyncBlobTransport _transport;
    // The built-in transport keeps its own download loop so its Progress event reports manager-driven downloads too.
    private readonly BsyncHttpBlobTransfer? _http;
    private readonly BsyncBlobTransferManagerOptions _options;
    private readonly string _prefix;
    private readonly string _leaseKey;
    private readonly string _cursorKey;
    private readonly SemaphoreSlim _drain = new(1, 1);
    private readonly Dictionary<string, CancellationTokenSource> _running = new(StringComparer.Ordinal);

    /// <summary>Creates a manager over the HTTP blob routes. Opening does not execute network work.</summary>
    public BsyncBlobTransferManager(IBsyncOrchestrationStore store, IBsyncBlobCache cache, BsyncHttpBlobTransfer transfer, BsyncBlobTransferManagerOptions? options = null)
        : this(store, cache, transfer, options, nameof(transfer), requireHttp: true)
    {
    }

    /// <summary>
    /// Creates a manager over any transport. Its <see cref="IBsyncBlobTransport.Endpoint"/> must be an absolute URI (any
    /// scheme) without user info, query or fragment. Opening does not execute network work.
    /// </summary>
    public BsyncBlobTransferManager(IBsyncOrchestrationStore store, IBsyncBlobCache cache, IBsyncBlobTransport transport, BsyncBlobTransferManagerOptions? options = null)
        : this(store, cache, transport, options, nameof(transport), requireHttp: transport is BsyncHttpBlobTransfer)
    {
    }

    private BsyncBlobTransferManager(IBsyncOrchestrationStore store, IBsyncBlobCache cache, IBsyncBlobTransport transfer, BsyncBlobTransferManagerOptions? options, string parameter, bool requireHttp)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(transfer, parameter);
        _store = store;
        _cache = cache;
        _transport = transfer;
        _http = transfer as BsyncHttpBlobTransfer;
        _options = options ?? new();
        if (_options.Concurrency is < 1 or > 16 || _options.ScanLimit is < 1 or > 10000
            || _options.AttemptBudget <= TimeSpan.Zero || _options.RetryDelay <= TimeSpan.Zero
            || (_options.TerminalJobRetention <= TimeSpan.Zero && _options.TerminalJobRetention != Timeout.InfiniteTimeSpan)
            || _options.UploadConfirmationValidity < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(options));
        var endpoint = transfer.Endpoint;
        if (requireHttp)
        {
            if (endpoint.Scheme is not ("http" or "https") || endpoint.UserInfo.Length != 0 || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0)
                throw new ArgumentException("Blob endpoint must be an HTTP(S) route without embedded credentials, query or fragment.", parameter);
        }
        else if (endpoint is null || !endpoint.IsAbsoluteUri || endpoint.UserInfo.Length != 0 || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0)
            throw new ArgumentException("The transport's endpoint must be an absolute URI without embedded credentials, query or fragment.", parameter);
        var key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint.AbsoluteUri.TrimEnd('/'))));
        _prefix = "transfers/" + key + "/";
        _leaseKey = "transfer-owner/" + key;
        _cursorKey = "transfer-scan/" + key;
    }

    /// <summary>What the jobs keep in the metadata store, for deleting an account's attachments.</summary>
    internal static IReadOnlyList<string> MetadataPrefixes { get; } = ["transfers/", "transfer-owner/", "transfer-scan/", "transfer-cleanup/v1/", "repair/v1/"];

    /// <summary>
    /// Whether <paramref name="owner"/> is the pin of an upload that has not finished: its content may exist nowhere else. A
    /// finished one keeps its pin until the job is released.
    /// </summary>
    internal static async Task<bool> IsUnfinishedUploadAsync(IBsyncOrchestrationStore store, string owner, CancellationToken cancellationToken) =>
        owner.Split('/') is ["transfers", _, "up", _]
        && await store.ReadAsync(owner, cancellationToken).ConfigureAwait(false) is { } record
        && Decode(record).State is not (BsyncBlobTransferState.Complete or BsyncBlobTransferState.Canceled);

    /// <summary>
    /// Interrupts the running jobs, which stay queued, and starts no more in this object. Waits for them to let go of the cache
    /// and the store, though not for long on a transport that ignores cancellation.
    /// </summary>
    internal async Task StopAsync()
    {
        _stopped = true;
        lock (_running) foreach (var running in _running.Values) running.Cancel();
        if (await _drain.WaitAsync(StopTimeout).ConfigureAwait(false)) _drain.Release();
    }

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);
    private volatile bool _stopped;

    /// <summary>Notification after durable state transitions. Observers must re-read; notifications can be lost across restarts.</summary>
    public event Action? Changed;

    /// <summary>
    /// A ReadyToPush helper for at most 256 application-selected local prerequisites. Enqueues idempotently, drains within
    /// budget and returns true only when each upload is authority-confirmed complete. Server handlers must still validate
    /// blob availability/authorization. Pass only prerequisites this device must upload, not every remote reference.
    /// </summary>
    public async ValueTask<bool> EnsureUploadsAsync(IReadOnlyList<BsyncBlobReference> prerequisites, TimeSpan budget, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prerequisites);
        using var deadline = new BsyncCooperativeDeadline(budget, _options.TimeProvider, cancellationToken, "upload_prerequisites");
        cancellationToken = deadline.Token;
        if (prerequisites.Count > 256) throw new ArgumentException("Upload prerequisites are bounded to 256 items.", nameof(prerequisites));
        var items = prerequisites.ToArray();
        // Validate the complete request before creating durable jobs.
        foreach (var item in items)
        { ArgumentNullException.ThrowIfNull(item); _ = Key(item.Sha256, BsyncBlobTransferDirection.Upload); ArgumentOutOfRangeException.ThrowIfNegative(item.Size); }
        if (items.GroupBy(item => item.Sha256).Any(group => group.Select(item => item.Size).Distinct().Count() != 1))
            throw new ArgumentException("One hash cannot have different prerequisite lengths.", nameof(prerequisites));
        foreach (var item in items.DistinctBy(item => item.Sha256))
        {
            await EnqueueAsync(item.Sha256, item.Size, BsyncBlobTransferDirection.Upload, priority: 1, cancellationToken).ConfigureAwait(false);
            // Complete is historical. The server may have collected an unpublished upload during a long offline period.
            var key = Key(item.Sha256, BsyncBlobTransferDirection.Upload);
            while (await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false) is { } record)
            {
                var job = Decode(record);
                if (job.State != BsyncBlobTransferState.Complete) break; // Never override a concurrent pause/cancel/failure.
                // Confirmed recently enough (B8): trust it rather than asking the server on every ReadyToPush.
                if (job.FinishedUtc is { } confirmed && _options.TimeProvider.GetUtcNow() - confirmed < _options.UploadConfirmationValidity) break;
                if (await _store.TryWriteAsync([new(key, record.Revision, Encode(job with { State = BsyncBlobTransferState.Queued, NextAttemptUtc = null, ErrorCode = null }))], cancellationToken: cancellationToken).ConfigureAwait(false))
                { Notify(); break; }
            }
        }
        if (items.Length == 0) return true;
        await DrainAsync(deadline.Remaining, cancellationToken).ConfigureAwait(false);
        foreach (var item in items)
            if ((await GetAsync(item.Sha256, BsyncBlobTransferDirection.Upload, cancellationToken).ConfigureAwait(false))?.State != BsyncBlobTransferState.Complete) return false;
        return true;
    }

    private string Key(string hash, BsyncBlobTransferDirection direction)
    {
        ArgumentNullException.ThrowIfNull(hash);
        if (hash.Length != 64 || hash.Any(c => !(c is >= '0' and <= '9' or >= 'a' and <= 'f'))) throw new ArgumentException("Expected a lowercase SHA-256.", nameof(hash));
        if (!Enum.IsDefined(direction)) throw new ArgumentOutOfRangeException(nameof(direction));
        return _prefix + (direction == BsyncBlobTransferDirection.Upload ? "up/" : "down/") + hash;
    }

    private static string Encode(BsyncBlobTransferJob job) => JsonSerializer.Serialize(job, BsyncTransferJson.Default.BsyncBlobTransferJob);
    private static BsyncBlobTransferJob Decode(BsyncOrchestrationRecord record)
    {
        var job = JsonSerializer.Deserialize(record.Payload, BsyncTransferJson.Default.BsyncBlobTransferJob)!;
        if (job.SchemaVersion != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported transfer job schema; nothing was changed.");
        return job;
    }

    /// <summary>
    /// Queues/deduplicates an exact endpoint/hash/direction job. Existing terminal jobs remain terminal until explicitly
    /// resumed. With <paramref name="keepOffline"/>, a download keeps its content pinned after it finished (B4); asking for
    /// it again on an existing job turns it on.
    /// </summary>
    public async Task<BsyncBlobTransferJob> EnqueueAsync(string sha256, long size, BsyncBlobTransferDirection direction, int priority = 0, CancellationToken cancellationToken = default, bool keepOffline = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        var key = Key(sha256, direction);
        await using var contentLock = _cache is BsyncManagedBlobCache locked
            ? await locked.AcquireTransferAsync(sha256, cancellationToken).ConfigureAwait(false) : null;
        await FinishReleaseAsync(key, sha256, cancellationToken).ConfigureAwait(false);
        while (true)
        {
            var existing = await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                var job = Decode(existing);
                if (job.Size != size) throw new ArgumentException("The same content identity was queued with a different length.", nameof(size));
                if (!keepOffline || job.KeepOffline) return job;
                var kept = job with { KeepOffline = true };
                if (_cache is BsyncManagedBlobCache keeping) await keeping.PinAsync(sha256, key, cancellationToken).ConfigureAwait(false);
                if (await _store.TryWriteAsync([new(key, existing.Revision, Encode(kept))], cancellationToken: cancellationToken).ConfigureAwait(false)) { Notify(); return kept; }
                continue;
            }
            var created = new BsyncBlobTransferJob(1, sha256, size, direction, BsyncBlobTransferState.Queued, priority, 0, null, null)
            { CreatedUtc = _options.TimeProvider.GetUtcNow(), KeepOffline = keepOffline };
            if (_cache is BsyncManagedBlobCache managed) await managed.PinAsync(sha256, key, cancellationToken).ConfigureAwait(false);
            if (await _store.TryWriteAsync([new(key, null, Encode(created))], cancellationToken: cancellationToken).ConfigureAwait(false)) { Notify(); return created; }
        }
    }

    /// <summary>Reads one persisted job.</summary>
    public async Task<BsyncBlobTransferJob?> GetAsync(string sha256, BsyncBlobTransferDirection direction, CancellationToken cancellationToken = default) =>
        await _store.ReadAsync(Key(sha256, direction), cancellationToken).ConfigureAwait(false) is { } record ? Decode(record) : null;

    /// <summary>
    /// Removes a complete/canceled job and releases its managed-cache pin. Pending documents/packages must own separate
    /// pins before calling. A durable cleanup record recovers interruption between record removal and unpinning;
    /// call ReconcileReleasedAsync on startup or maintenance, or repeat this operation.
    /// </summary>
    public async Task<bool> ReleaseTerminalAsync(string sha256, BsyncBlobTransferDirection direction, CancellationToken cancellationToken = default)
    {
        var key = Key(sha256, direction);
        await using var contentLock = _cache is BsyncManagedBlobCache managed
            ? await managed.AcquireTransferAsync(sha256, cancellationToken).ConfigureAwait(false) : null;
        var record = await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false);
        if (record is null) { await FinishReleaseAsync(key, sha256, cancellationToken).ConfigureAwait(false); return true; }
        if (Decode(record).State is not (BsyncBlobTransferState.Complete or BsyncBlobTransferState.Canceled)) return false;
        var cleanup = await _store.ReadAsync(ReleaseKey(key), cancellationToken).ConfigureAwait(false);
        if (!await _store.TryWriteAsync([new(key, record.Revision, null), new(ReleaseKey(key), cleanup?.Revision, "1")], cancellationToken: cancellationToken).ConfigureAwait(false)) return false;
        await FinishReleaseAsync(key, sha256, cancellationToken).ConfigureAwait(false);
        Notify();
        return true;
    }

    private static string ReleaseKey(string jobKey) => "transfer-cleanup/v1/" + jobKey;

    // Caller holds the physical content lock. A new enqueue first finishes old cleanup, then creates its pin/job.
    private async Task FinishReleaseAsync(string key, string hash, CancellationToken ct)
    {
        var journal = await _store.ReadAsync(ReleaseKey(key), ct).ConfigureAwait(false);
        if (journal is null) return;
        if (journal.Payload != "1") throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported transfer cleanup journal; pins retained.");
        if (await _store.ReadAsync(key, ct).ConfigureAwait(false) is null && _cache is BsyncManagedBlobCache managed)
            await managed.UnpinAsync(hash, key, ct).ConfigureAwait(false);
        if (!await _store.TryWriteAsync([new(journal.Key, journal.Revision, null)], cancellationToken: ct).ConfigureAwait(false))
            throw new IOException("Transfer cleanup changed outside content ownership.");
    }

    /// <summary>
    /// Finishes at most limit terminal-job pin releases after interruption. Other owners are preserved. Repeat while the
    /// returned count equals limit. Run within the host's account lifetime scope; cancellation retains the cleanup journal.
    /// </summary>
    public async Task<int> ReconcileReleasedAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
        var records = await _store.ReadPageAsync(ReleaseKey(_prefix), null, limit, cancellationToken).ConfigureAwait(false);
        foreach (var record in records)
        {
            var key = record.Key["transfer-cleanup/v1/".Length..];
            var hash = key[(key.LastIndexOf('/') + 1)..];
            if (key != Key(hash, BsyncBlobTransferDirection.Download) && key != Key(hash, BsyncBlobTransferDirection.Upload))
                throw new InvalidDataException("Invalid transfer cleanup identity; pins retained.");
            await using var held = _cache is BsyncManagedBlobCache managed ? await managed.AcquireTransferAsync(hash, cancellationToken).ConfigureAwait(false) : null;
            await FinishReleaseAsync(key, hash, cancellationToken).ConfigureAwait(false);
        }
        return records.Count;
    }

    /// <summary>After a host restores credentials, resumes only a credential-waiting job. A concurrent pause/cancel is preserved.</summary>
    public async Task<bool> ResumeCredentialWaitAsync(string sha256, BsyncBlobTransferDirection direction, CancellationToken cancellationToken = default)
    {
        var key = Key(sha256, direction);
        while (await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false) is { } record)
        {
            var job = Decode(record);
            if (job.State != BsyncBlobTransferState.WaitingForCredentials) return false;
            if (await _store.TryWriteAsync([new(key, record.Revision, Encode(job with { State = BsyncBlobTransferState.Queued, NextAttemptUtc = null, ErrorCode = null }))], cancellationToken: cancellationToken).ConfigureAwait(false))
            { Notify(); return true; }
        }
        return false;
    }

    /// <summary>Pauses, cancels or resumes a job. Cancellation never claims to undo a committed upload.</summary>
    public async Task SetStateAsync(string sha256, BsyncBlobTransferDirection direction, BsyncBlobTransferState state, CancellationToken cancellationToken = default)
    {
        if (state is not (BsyncBlobTransferState.Queued or BsyncBlobTransferState.Paused or BsyncBlobTransferState.Canceled)) throw new ArgumentOutOfRangeException(nameof(state));
        var key = Key(sha256, direction);
        while (await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false) is { } record)
        {
            var job = Decode(record);
            var finished = state == BsyncBlobTransferState.Canceled ? _options.TimeProvider.GetUtcNow() : (DateTimeOffset?)null;
            if (await _store.TryWriteAsync([new(key, record.Revision, Encode(job with { State = state, NextAttemptUtc = null, ErrorCode = null, FinishedUtc = finished }))], cancellationToken: cancellationToken).ConfigureAwait(false))
            {
                lock (_running) if (_running.TryGetValue(key, out var running)) running.Cancel();
                Notify();
                return;
            }
        }
        throw new KeyNotFoundException("Transfer job not found.");
    }

    /// <summary>Drains one bounded queue window. A restarted worker resumes Running jobs from verified cache/server offsets.</summary>
    public async Task<BsyncBlobDrainResult> DrainAsync(TimeSpan budget, CancellationToken cancellationToken = default)
    {
        using var deadline = new BsyncCooperativeDeadline(budget, _options.TimeProvider, cancellationToken, "transfer_drain");
        var acquired = false;
        var completed = 0;
        var owned = false;
        try
        {
            await _drain.WaitAsync(deadline.Token).ConfigureAwait(false);
            acquired = true;
            await using var lease = await BsyncExecutionLease.TryAcquireAsync(_store, _leaseKey, TimeSpan.FromSeconds(30), _options.TimeProvider, deadline.Token).ConfigureAwait(false);
            if (lease is null) return new(0, true, false);
            using var observation = deadline.ObserveLease(lease.Lost);
            owned = true;
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, lease.Lost);
            using var cause = deadline.TrackToken(stopping.Token, lease.Lost);
            var records = new List<BsyncOrchestrationRecord>();
            var cursor = await _store.ReadAsync(_cursorKey, stopping.Token).ConfigureAwait(false);
            string? after = cursor?.Payload;
            var startedAfter = after;
            var exhausted = false;
            while (records.Count < _options.ScanLimit)
            {
                var count = Math.Min(1000, _options.ScanLimit - records.Count);
                var page = await _store.ReadPageAsync(_prefix, after, count, stopping.Token).ConfigureAwait(false);
                records.AddRange(page);
                if (page.Count > 0) after = page[^1].Key;
                if (page.Count < count) { exhausted = true; break; }
            }
            await _store.TryWriteAsync([new(_cursorKey, cursor?.Revision, exhausted ? null : after)], lease.Fence, stopping.Token).ConfigureAwait(false);
            var eligible = records.Select(r => (Record: r, Job: Decode(r))).Where(r =>
                r.Job.State is BsyncBlobTransferState.Queued or BsyncBlobTransferState.Running or BsyncBlobTransferState.WaitingForConnectivity
                && (r.Job.NextAttemptUtc is null || r.Job.NextAttemptUtc <= _options.TimeProvider.GetUtcNow()))
                .OrderByDescending(r => r.Job.Priority).ThenBy(r => r.Job.Attempts).ThenBy(r => r.Record.Key, StringComparer.Ordinal).ToArray();
            using var slots = new SemaphoreSlim(_options.Concurrency);
            var tasks = eligible.Select(async item =>
            {
                try { await slots.WaitAsync(stopping.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
                try { if (await RunAsync(item.Record, item.Job, lease.Fence, stopping.Token).ConfigureAwait(false)) Interlocked.Increment(ref completed); }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    // A fault around a job (its lock, its state write) leaves it for the next drain; the others continue (B5).
                }
                finally { slots.Release(); }
            });
            await Task.WhenAll(tasks).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await PruneAsync(records, stopping.Token).ConfigureAwait(false);
            // Scan the same bounded window again; if a full window was read there may also be work beyond it.
            var remaining = !exhausted || startedAfter is not null;
            foreach (var record in records)
            {
                var current = await _store.ReadAsync(record.Key, stopping.Token).ConfigureAwait(false);
                if (current is not null && Decode(current).State is not (BsyncBlobTransferState.Complete or BsyncBlobTransferState.Canceled)) remaining = true;
            }
            return new(completed, remaining, true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return new(completed, true, owned); }
        finally { if (acquired) _drain.Release(); }
    }

    private async Task<bool> RunAsync(BsyncOrchestrationRecord record, BsyncBlobTransferJob job, BsyncOrchestrationFence fence, CancellationToken stopping)
    {
        using var attempt = new BsyncCooperativeDeadline(_options.AttemptBudget, _options.TimeProvider, stopping, "transfer_attempt");
        using var token = CancellationTokenSource.CreateLinkedTokenSource(attempt.Token);
        using var cause = attempt.TrackToken(token.Token);
        lock (_running)
        {
            if (_stopped) return false;
            _running[record.Key] = token;
        }
        try
        {
            var managed = _cache as BsyncManagedBlobCache;
            await using var contentLock = managed is not null
                ? await managed.AcquireTransferAsync(job.Sha256, token.Token).ConfigureAwait(false) : null;
            // A download finished earlier released its pin (B4); a resumed one holds it again while it runs.
            if (managed is not null && job.Direction == BsyncBlobTransferDirection.Download) await managed.PinAsync(job.Sha256, record.Key, token.Token).ConfigureAwait(false);
            job = job with { State = BsyncBlobTransferState.Running, Attempts = job.Attempts + 1, ErrorCode = null, FinishedUtc = null };
            _ = attempt.Remaining;
            if (!await _store.TryWriteAsync([new(record.Key, record.Revision, Encode(job))], fence, token.Token).ConfigureAwait(false)) return false;
            record = (await _store.ReadAsync(record.Key, token.Token).ConfigureAwait(false))!;
            if (record.Payload != Encode(job)) return false;
            Notify();
            try
            {
                if (job.Direction == BsyncBlobTransferDirection.Download)
                {
                    await DownloadManagedAsync(job, fence, token.Token).ConfigureAwait(false);
                    if (await _cache.SizeAsync(job.Sha256, token.Token).ConfigureAwait(false) != job.Size) throw new BsyncBlobCorruptedException("Verified content has an unexpected length.");
                }
                else
                {
                    if (await _cache.SizeAsync(job.Sha256, token.Token).ConfigureAwait(false) != job.Size) throw new FileNotFoundException("Verified upload content is unavailable.");
                    var source = new CacheSource(_cache, job.Sha256, job.Size);
                    if (_http is not null) await _http.UploadAsync(job.Sha256, source, token.Token).ConfigureAwait(false);
                    else await BsyncBlobDownloader.UploadAsync(_transport, job.Sha256, source, token.Token).ConfigureAwait(false);
                }
                _ = attempt.Remaining;
                token.Token.ThrowIfCancellationRequested();
                job = job with { State = BsyncBlobTransferState.Complete, NextAttemptUtc = null, FinishedUtc = _options.TimeProvider.GetUtcNow() };
            }
            catch (OperationCanceledException) { job = job with { State = BsyncBlobTransferState.Queued, ErrorCode = "interrupted", NextAttemptUtc = null }; }
            catch (BlobVerificationException error) { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = error.Code }; }
            catch (BsyncBlobCapacityException) { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = "capacity-required" }; }
            // A locked key opens again later (device unlocked, user signed in): retry with backoff instead of failing (B5).
            catch (BsyncReplicaKeyUnavailableException error) when (error.Locked) { job = Deferred(job, "key-locked"); }
            catch (BsyncReplicaKeyUnavailableException) { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = "key-unavailable" }; }
            catch (CryptographicException) { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = "authentication-failed" }; }
            catch (BsyncBlobCorruptedException) { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = "hash-or-length-mismatch" }; }
            catch (InvalidDataException) { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = "invalid-transfer-data" }; }
            catch (FileNotFoundException) { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = "missing-local-content" }; }
            catch (HttpRequestException error) when (error.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            { job = job with { State = BsyncBlobTransferState.WaitingForCredentials, ErrorCode = "credentials-required" }; }
            // 410: the authority no longer holds it (a multipart upload gone even under a new operation); retrying cannot help.
            catch (HttpRequestException error) when (error.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone or HttpStatusCode.RequestEntityTooLarge)
            { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = error.StatusCode == HttpStatusCode.RequestEntityTooLarge ? "too-large" : "not-found" }; }
            catch (Exception error) when (error is HttpRequestException or IOException) { job = Deferred(job, "unavailable"); }
            // The same outcomes for any other transport (IBsyncBlobTransport).
            catch (BsyncTransportException error) when (error.StatusCode is 401 or 403 || error.StatusCode is null && error.ErrorCode is BsyncErrorCodes.Unauthorized or BsyncErrorCodes.Forbidden)
            { job = job with { State = BsyncBlobTransferState.WaitingForCredentials, ErrorCode = "credentials-required" }; }
            catch (BsyncTransportException error) when (error.StatusCode is 404 or 410 or 413 || error.StatusCode is null && error.ErrorCode is BsyncErrorCodes.PayloadTooLarge)
            { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = error.StatusCode is 404 or 410 ? "not-found" : "too-large" }; }
            catch (BsyncTransportException) { job = Deferred(job, "unavailable"); }
            // Anything else is recorded on this job (B5): never left Running, never stopping the drain. A few retries cover
            // transient faults; a persistent one needs a host decision.
            catch (Exception) when (job.Attempts < UnexpectedRetries) { job = Deferred(job, "unexpected-error"); }
            catch (Exception) { job = job with { State = BsyncBlobTransferState.Failed, ErrorCode = "unexpected-error" }; }
            await ReconcileRepairAsync(job, fence).ConfigureAwait(false);
            // A concurrent pause/cancel/resume changes the revision and wins over this worker's completion.
            var saved = await _store.TryWriteAsync([new(record.Key, record.Revision, Encode(job))], fence, CancellationToken.None).ConfigureAwait(false);
            if (saved && managed is not null && job is { State: BsyncBlobTransferState.Complete, Direction: BsyncBlobTransferDirection.Download, KeepOffline: false })
            {
                // B4: the content is verified and stays until capacity needs it; owners that must keep it pin it themselves.
                await managed.UnpinAsync(job.Sha256, record.Key, CancellationToken.None).ConfigureAwait(false);
            }
            if (saved) Notify();
            return saved && job.State == BsyncBlobTransferState.Complete;
        }
        catch (OperationCanceledException) { return false; }
        finally { lock (_running) _running.Remove(record.Key); }
    }

    private const int UnexpectedRetries = 5;

    private BsyncBlobTransferJob Deferred(BsyncBlobTransferJob job, string code) => job with
    {
        State = BsyncBlobTransferState.WaitingForConnectivity,
        ErrorCode = code,
        NextAttemptUtc = _options.TimeProvider.GetUtcNow() + _options.RetryDelay * Math.Min(128, Math.Pow(2, Math.Min(job.Attempts - 1, 7))),
    };

    /// <summary>
    /// Lists at most <paramref name="limit"/> jobs (1..1000), optionally only those in <paramref name="state"/>, in key order
    /// (B5). Reads at most the options' scan limit of job records.
    /// </summary>
    public async Task<IReadOnlyList<BsyncBlobTransferJob>> ListAsync(BsyncBlobTransferState? state = null, int limit = 100, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
        var found = new List<BsyncBlobTransferJob>();
        string? after = null;
        var scanned = 0;
        while (found.Count < limit && scanned < _options.ScanLimit)
        {
            var page = await _store.ReadPageAsync(_prefix, after, Math.Min(256, _options.ScanLimit - scanned), cancellationToken).ConfigureAwait(false);
            if (page.Count == 0) break;
            scanned += page.Count;
            after = page[^1].Key;
            foreach (var record in page)
            {
                var job = Decode(record);
                if (state is null || job.State == state)
                {
                    found.Add(job);
                    if (found.Count == limit) break;
                }
            }
        }

        return found;
    }

    /// <summary>
    /// After the host restored credentials, resumes every job waiting for them, at most <paramref name="limit"/> (B5).
    /// Returns how many resumed; concurrent pauses and cancellations are preserved.
    /// </summary>
    public async Task<int> ResumeCredentialWaitsAsync(int limit = 1000, CancellationToken cancellationToken = default)
    {
        var resumed = 0;
        foreach (var job in await ListAsync(BsyncBlobTransferState.WaitingForCredentials, limit, cancellationToken).ConfigureAwait(false))
        {
            if (await ResumeCredentialWaitAsync(job.Sha256, job.Direction, cancellationToken).ConfigureAwait(false)) resumed++;
        }

        return resumed;
    }

    /// <summary>Releases at most 32 finished jobs of the scanned window older than the retention (B4).</summary>
    private async Task PruneAsync(List<BsyncOrchestrationRecord> scanned, CancellationToken cancellationToken)
    {
        if (_options.TerminalJobRetention == Timeout.InfiniteTimeSpan) return;
        var horizon = _options.TimeProvider.GetUtcNow() - _options.TerminalJobRetention;
        var pruned = 0;
        foreach (var record in scanned)
        {
            if (pruned == 32) return;
            var job = Decode(record);
            if (job.State is BsyncBlobTransferState.Complete or BsyncBlobTransferState.Canceled && job.FinishedUtc is { } finished && finished < horizon
                && await ReleaseTerminalAsync(job.Sha256, job.Direction, cancellationToken).ConfigureAwait(false))
            {
                pruned++;
            }
        }
    }

    private void Notify()
    {
        foreach (var observer in Changed?.GetInvocationList() ?? [])
            try { ((Action)observer)(); } catch { /* A UI observer cannot undo a durable transition. */ }
    }

    private sealed class CacheSource(IBsyncBlobCache cache, string hash, long length) : IBsyncBlobSource
    {
        public long Length => length;
        public async ValueTask<Stream> OpenAsync(long offset, CancellationToken cancellationToken = default)
        {
            var stream = await cache.OpenReadAsync(hash, cancellationToken).ConfigureAwait(false) ?? throw new FileNotFoundException("Verified upload content is unavailable.");
            stream.Position = offset;
            return stream;
        }
    }
}
