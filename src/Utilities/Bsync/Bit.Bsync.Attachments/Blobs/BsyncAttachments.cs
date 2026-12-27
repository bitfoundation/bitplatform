using System.Collections.Concurrent;

namespace Bit.Bsync;

/// <summary>
/// Files beside documents, in one object (D7): verified content-addressed storage with a size budget, durable and
/// resumable uploads and downloads, and pins that keep a file this device added until the server accepted the document
/// that names it. Replaces wiring <see cref="BsyncManagedBlobCache"/>, <see cref="BsyncBlobTransferManager"/>,
/// <see cref="BsyncHttpBlobTransfer"/> (or another <see cref="IBsyncBlobTransport"/>), an orchestration store and a cache
/// lock by hand.
/// </summary>
/// <remarks>
/// A typical document flow: <see cref="ImportAsync"/> the file and save the returned <see cref="BsyncBlobReference"/> in the
/// document; pass <see cref="ReadyToPush{TDocument}"/> as <c>BsyncOptions.ReadyToPush</c>, so a document is pushed only
/// once the server holds its files; after the server accepted it, <see cref="ReleaseAcceptedAsync"/> lets the cache
/// evict the files under pressure. Elsewhere, <see cref="EnsureLocalAsync"/> downloads a file and
/// <see cref="OpenAsync(BsyncBlobReference, CancellationToken)"/> reads it. Call <see cref="RunMaintenanceAsync"/> now and then (for example after each sync): its work is bounded.
/// </remarks>
public sealed class BsyncAttachments : IAsyncDisposable
{
    internal const string OwnerPrefix = "attachment/";

    // When each file was last known to be on the server. Trusted for the jobs' UploadConfirmationValidity only (B8): the
    // server's collector may delete an upload no document references, so an old answer must be confirmed again.
    private readonly ConcurrentDictionary<string, DateTimeOffset> _onServer = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _credentialChecks = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _released = new(StringComparer.Ordinal);
    private readonly BsyncAttachmentOptions _options;
    private readonly IAsyncDisposable? _owned;
    private readonly BsyncHttpBlobTransfer? _http;
    // Where the next RunMaintenanceAsync continues its pass over the cache's entries; null starts a new pass.
    private string? _reconcileAfter;
    private const int MaintenancePage = 64;

    /// <summary>Creates the facade over existing pieces; prefer <see cref="CreateAsync(IBsyncBlobCache, IBsyncOrchestrationStore, IBsyncBlobCacheLock, HttpClient, BsyncAttachmentOptions?, IAsyncDisposable?, CancellationToken)"/>, which also reconciles the cache.</summary>
    /// <param name="bytes">Where verified bytes live (a <see cref="BsyncFileBlobCache"/>, a browser blob store).</param>
    /// <param name="metadata">Durable metadata for cache entries and transfer jobs (the account's orchestration store).</param>
    /// <param name="locks">Coordinates processes or tabs sharing <paramref name="bytes"/>.</param>
    /// <param name="http">A client of the server's blob routes (<c>MapBitBsyncBlobs</c>), with credentials.</param>
    /// <param name="options">Budgets and limits.</param>
    /// <param name="owned">Disposed with this object (for example the metadata store and locks an opener created).</param>
    public BsyncAttachments(IBsyncBlobCache bytes, IBsyncOrchestrationStore metadata, IBsyncBlobCacheLock locks, HttpClient http, BsyncAttachmentOptions? options = null, IAsyncDisposable? owned = null)
        : this(bytes, metadata, locks, http, null, options, owned)
    {
    }

    /// <summary>Creates the facade over existing pieces and a transport of your own; prefer <see cref="CreateAsync(IBsyncBlobCache, IBsyncOrchestrationStore, IBsyncBlobCacheLock, IBsyncBlobTransport, BsyncAttachmentOptions?, IAsyncDisposable?, CancellationToken)"/>.</summary>
    /// <param name="bytes">Where verified bytes live (a <see cref="BsyncFileBlobCache"/>, a browser blob store).</param>
    /// <param name="metadata">Durable metadata for cache entries and transfer jobs (the account's orchestration store).</param>
    /// <param name="locks">Coordinates processes or tabs sharing <paramref name="bytes"/>.</param>
    /// <param name="transport">
    /// Moves bytes to and from the authority, with credentials. <see cref="BsyncAttachmentOptions.Transfer"/> does not apply;
    /// with a transport other than <see cref="BsyncHttpBlobTransfer"/>, <see cref="Transfer"/> throws and <see cref="Transport"/> is the way in.
    /// </param>
    /// <param name="options">Budgets and limits.</param>
    /// <param name="owned">Disposed with this object (for example the metadata store and locks an opener created).</param>
    public BsyncAttachments(IBsyncBlobCache bytes, IBsyncOrchestrationStore metadata, IBsyncBlobCacheLock locks, IBsyncBlobTransport transport, BsyncAttachmentOptions? options = null, IAsyncDisposable? owned = null)
        : this(bytes, metadata, locks, null, transport ?? throw new ArgumentNullException(nameof(transport)), options, owned)
    {
    }

    private BsyncAttachments(IBsyncBlobCache bytes, IBsyncOrchestrationStore metadata, IBsyncBlobCacheLock locks, HttpClient? http, IBsyncBlobTransport? transport, BsyncAttachmentOptions? options, IAsyncDisposable? owned)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(locks);
        if (transport is null) ArgumentNullException.ThrowIfNull(http);
        _options = options ?? new BsyncAttachmentOptions();
        _owned = owned;
        Cache = new BsyncManagedBlobCache(bytes, metadata, locks, _options.SoftBudgetBytes, _options.HardBudgetBytes);
        Transport = transport ?? new BsyncHttpBlobTransfer(http!, _options.Transfer ?? new BsyncHttpBlobTransferOptions());
        _http = Transport as BsyncHttpBlobTransfer;
        Jobs = _http is not null
            ? new BsyncBlobTransferManager(metadata, Cache, _http, _options.Jobs)
            : new BsyncBlobTransferManager(metadata, Cache, Transport, _options.Jobs);
        Jobs.Changed += () => Changed?.Invoke();
    }

    /// <summary>Creates the facade and reconciles the cache with what is stored (after a crash or another process).</summary>
    public static async Task<BsyncAttachments> CreateAsync(IBsyncBlobCache bytes, IBsyncOrchestrationStore metadata, IBsyncBlobCacheLock locks, HttpClient http, BsyncAttachmentOptions? options = null, IAsyncDisposable? owned = null, CancellationToken cancellationToken = default)
    {
        var attachments = new BsyncAttachments(bytes, metadata, locks, http, options, owned);
        await attachments.Cache.ReconcileAsync(cancellationToken).ConfigureAwait(false);
        return attachments;
    }

    /// <summary>Creates the facade over a transport of your own and reconciles the cache with what is stored.</summary>
    public static async Task<BsyncAttachments> CreateAsync(IBsyncBlobCache bytes, IBsyncOrchestrationStore metadata, IBsyncBlobCacheLock locks, IBsyncBlobTransport transport, BsyncAttachmentOptions? options = null, IAsyncDisposable? owned = null, CancellationToken cancellationToken = default)
    {
        var attachments = new BsyncAttachments(bytes, metadata, locks, transport, options, owned);
        await attachments.Cache.ReconcileAsync(cancellationToken).ConfigureAwait(false);
        return attachments;
    }

    /// <summary>Raised when a transfer job changes state. May run on any thread.</summary>
    public event Action? Changed;

    /// <summary>The managed cache, for budgets, pins and inventory beyond this facade.</summary>
    public BsyncManagedBlobCache Cache { get; }

    /// <summary>The durable transfer jobs, for progress and states.</summary>
    public BsyncBlobTransferManager Jobs { get; }

    /// <summary>The HTTP transfer (progress events).</summary>
    /// <exception cref="InvalidOperationException">The attachments were created with a transport other than <see cref="BsyncHttpBlobTransfer"/>; use <see cref="Transport"/>.</exception>
    public BsyncHttpBlobTransfer Transfer => _http
        ?? throw new InvalidOperationException("These attachments move bytes with a custom IBsyncBlobTransport, not BsyncHttpBlobTransfer; use Transport instead.");

    /// <summary>The transport that moves bytes to and from the authority: the HTTP transfer, or the one these attachments were created with.</summary>
    public IBsyncBlobTransport Transport { get; }

    /// <summary>
    /// Stores a file on this device, verified and pinned until the server accepted the document that names it, and
    /// returns the reference to save in the document. A stream that cannot seek is staged in memory up to
    /// <see cref="BsyncAttachmentOptions.MaxUnseekableImportBytes"/>.
    /// </summary>
    public async Task<BsyncBlobReference> ImportAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var id = Guid.CreateVersion7().ToString();
        Stream input = content;
        MemoryStream? staged = null;
        if (!content.CanSeek)
        {
            staged = new MemoryStream();
            var buffer = new byte[81920];
            int count;
            while ((count = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) != 0)
            {
                if (staged.Length + count > _options.MaxUnseekableImportBytes)
                {
                    await staged.DisposeAsync().ConfigureAwait(false);
                    throw new IOException($"The file is larger than {_options.MaxUnseekableImportBytes} bytes; import it from a seekable stream.");
                }

                await staged.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
            }

            staged.Position = 0;
            input = staged;
        }

        try
        {
            var (sha256, size) = await Cache.ImportPinnedAsync(input, OwnerPrefix + id, cancellationToken).ConfigureAwait(false);
            return new BsyncBlobReference(id, sha256, size, contentType, fileName);
        }
        finally
        {
            if (staged is not null)
            {
                await staged.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Whether the verified file is on this device.</summary>
    public async Task<bool> IsLocalAsync(BsyncBlobReference attachment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        return await Cache.SizeAsync(attachment.Sha256, cancellationToken).ConfigureAwait(false) == attachment.Size;
    }

    /// <summary>Opens the verified file, or returns <see langword="null"/> when it is not on this device.</summary>
    public Task<Stream?> OpenAsync(BsyncBlobReference attachment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        return Cache.OpenReadAsync(attachment.Sha256, cancellationToken);
    }

    /// <summary>
    /// Downloads the file unless it is already here, continuing an interrupted download, within
    /// <see cref="BsyncAttachmentOptions.DownloadBudget"/>. Throws <see cref="IOException"/> when it did not finish; the
    /// durable job and the partial bytes stay, so a later call continues.
    /// </summary>
    /// <exception cref="BsyncBlobCapacityException">
    /// The file is larger than this device can keep: than the budget, or than the files encrypted attachments hold.
    /// </exception>
    public async Task EnsureLocalAsync(BsyncBlobReference attachment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        if (await IsLocalAsync(attachment, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var job = await Jobs.EnqueueAsync(attachment.Sha256, attachment.Size, BsyncBlobTransferDirection.Download, cancellationToken: cancellationToken).ConfigureAwait(false);

        // An explicit request retries a failed or unavailable download; a worker already running keeps ownership.
        if (job.State != BsyncBlobTransferState.Running)
        {
            await Jobs.SetStateAsync(attachment.Sha256, BsyncBlobTransferDirection.Download, BsyncBlobTransferState.Queued, cancellationToken).ConfigureAwait(false);
        }

        await Jobs.DrainAsync(_options.DownloadBudget, cancellationToken).ConfigureAwait(false);
        var finished = await Jobs.GetAsync(attachment.Sha256, BsyncBlobTransferDirection.Download, cancellationToken).ConfigureAwait(false);
        if (finished is { State: BsyncBlobTransferState.Failed, ErrorCode: "capacity-required" })
        {
            throw new BsyncBlobCapacityException();
        }

        if (finished?.State != BsyncBlobTransferState.Complete)
        {
            throw new IOException("The download did not finish; its durable job and partial content are kept for the next attempt.");
        }

        _onServer[attachment.Sha256] = Now(); // it came from the server
    }

    /// <summary>
    /// Uploads the files among <paramref name="attachments"/> that this device holds and the server may not, within
    /// <see cref="BsyncAttachmentOptions.UploadBudget"/>, and returns whether all of them are on the server. Offline, or on a
    /// transfer failure, it returns <see langword="false"/> and the next call continues.
    /// </summary>
    public async ValueTask<bool> EnsureUploadedAsync(IEnumerable<BsyncBlobReference> attachments, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachments);
        var prerequisites = new List<BsyncBlobReference>();
        foreach (var attachment in attachments)
        {
            if (KnownOnServer(attachment.Sha256) || await Cache.SizeAsync(attachment.Sha256, cancellationToken).ConfigureAwait(false) is null)
            {
                continue; // recently known to be on the server, or not on this device (it came from the server)
            }

            prerequisites.Add(attachment);

            // An upload waiting for credentials is resumed once per file and lifetime of this object, so a token that
            // expires again cannot start a retry loop.
            if (_credentialChecks.TryAdd(attachment.Sha256, true))
            {
                try
                {
                    await Jobs.ResumeCredentialWaitAsync(attachment.Sha256, BsyncBlobTransferDirection.Upload, cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    _credentialChecks.TryRemove(attachment.Sha256, out _);
                    throw;
                }
            }
        }

        var uploaded = await Jobs.EnsureUploadsAsync(prerequisites, _options.UploadBudget, cancellationToken).ConfigureAwait(false);
        if (uploaded)
        {
            foreach (var attachment in prerequisites)
            {
                _onServer[attachment.Sha256] = Now();
            }
        }

        return uploaded;
    }

    /// <summary>
    /// A <c>BsyncOptions.ReadyToPush</c> gate: a document is pushed only once the server holds every file it names, so other
    /// devices never see a document whose file cannot be downloaded. Deleted documents are always ready.
    /// </summary>
    public Func<TDocument, CancellationToken, ValueTask<bool>> ReadyToPush<TDocument>(Func<TDocument, IEnumerable<BsyncBlobReference>> attachments)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(attachments);
        return (document, cancellationToken) => document.Deleted ? ValueTask.FromResult(true) : EnsureUploadedAsync(attachments(document), cancellationToken);
    }

    /// <summary>
    /// Releases this device's pins on <paramref name="attachments"/> (B4): the files may then leave the cache under
    /// capacity pressure and be downloaded again on demand. Only files this device imported are pinned.
    /// </summary>
    public async Task ReleaseAsync(IEnumerable<BsyncBlobReference> attachments, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachments);
        foreach (var attachment in attachments)
        {
            var owner = OwnerPrefix + attachment.Id;
            if (_released.ContainsKey(owner))
            {
                continue;
            }

            if ((await Cache.GetEntryAsync(attachment.Sha256, cancellationToken).ConfigureAwait(false)).Owners.Contains(owner, StringComparer.Ordinal))
            {
                await Cache.UnpinAsync(attachment.Sha256, owner, cancellationToken).ConfigureAwait(false);
            }

            _released[owner] = true;
        }
    }

    /// <summary>
    /// Releases the pins of a document's files once the server accepted it (<paramref name="status"/> is
    /// <see cref="BsyncItemState.Synced"/>), as the collection's <c>GetItemStatusAsync</c> reports; otherwise nothing.
    /// </summary>
    public Task ReleaseAcceptedAsync(IEnumerable<BsyncBlobReference> attachments, BsyncItemStatus? status, CancellationToken cancellationToken = default) =>
        status?.State == BsyncItemState.Synced ? ReleaseAsync(attachments, cancellationToken) : Task.CompletedTask;

    /// <summary>
    /// Finds the pins of files whose reference no document needs any more (an import whose draft was discarded, a file
    /// removed from a document or a document deleted before it synced, a push the server refused for good, a crash between
    /// <see cref="ImportAsync"/> and the save) and releases them, so the cache can evict their bytes under pressure.
    /// <paramref name="resolve"/> gets each pinned <see cref="BsyncBlobReference.Id"/> and returns
    /// <see cref="BsyncBlobOwnerResolution.Released"/> only when no local version of any document references it (current,
    /// pending or conflicting); <see cref="BsyncBlobOwnerResolution.Live"/>, <see cref="BsyncBlobOwnerResolution.Unknown"/>
    /// and <see cref="BsyncBlobOwnerResolution.Unavailable"/> keep the pin. Each call examines at most
    /// <paramref name="recordLimit"/> cached files within <paramref name="budget"/>; pass the result's continuation as
    /// <paramref name="afterHash"/> for the next page. Reference ids are never reused, so a released pin is never needed again.
    /// </summary>
    public Task<BsyncBlobOwnerMaintenanceResult> MaintainPinsAsync(
        Func<string, CancellationToken, ValueTask<BsyncBlobOwnerResolution>> resolve,
        TimeSpan budget,
        string? afterHash = null,
        int recordLimit = 16,
        bool dryRun = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resolve);
        return Cache.MaintainOwnersAsync(new PinResolver(resolve), OwnerPrefix, budget, afterHash, recordLimit, dryRun, cancellationToken);
    }

    /// <summary>
    /// Bounded upkeep, cheap enough to run after each sync: reconciles the next page of the cache (at most 64 entries, for
    /// at most a quarter of <paramref name="budget"/>; see below), resumes uploads that waited for credentials, runs queued
    /// transfers for the rest of <paramref name="budget"/>, and forgets finished jobs whose content was released.
    /// </summary>
    /// <remarks>
    /// The full reconciliation (<see cref="BsyncManagedBlobCache.ReconcileAsync"/>) runs once, when
    /// <see cref="CreateAsync(IBsyncBlobCache, IBsyncOrchestrationStore, IBsyncBlobCacheLock, HttpClient, BsyncAttachmentOptions?, IAsyncDisposable?, CancellationToken)"/>
    /// opens the cache: it repairs what a crash left behind and adopts objects that no entry records. After that, each call
    /// continues a pass over the cache's entries where the previous call stopped (the position is kept in this object; a
    /// new one starts with the full reconciliation), releasing the pins of readers whose process or tab ended and
    /// correcting recorded sizes; each pass begins by collecting retired content and abandoned import staging. An entry
    /// that needs no change is not written.
    /// </remarks>
    public async Task<BsyncBlobDrainResult> RunMaintenanceAsync(TimeSpan budget, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(budget, TimeSpan.Zero);
        var time = _options.Jobs?.TimeProvider ?? TimeProvider.System;
        var started = time.GetTimestamp();
        var next = await Cache.ReconcileStepAsync(Volatile.Read(ref _reconcileAfter), MaintenancePage, budget / 4, cancellationToken).ConfigureAwait(false);
        Volatile.Write(ref _reconcileAfter, next);
        await Jobs.ResumeCredentialWaitsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var remaining = budget - time.GetElapsedTime(started);
        var drained = await Jobs.DrainAsync(remaining > budget / 4 ? remaining : budget / 4, cancellationToken).ConfigureAwait(false);
        await Jobs.ReconcileReleasedAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return drained;
    }

    /// <summary>Forgets what this object learned (call after the signed-in user changes credentials).</summary>
    public void ResetCredentials() => _credentialChecks.Clear();

    private DateTimeOffset Now() => (_options.Jobs?.TimeProvider ?? TimeProvider.System).GetUtcNow();

    /// <summary>Whether the file was confirmed on the server within the confirmation validity; an older answer is dropped.</summary>
    private bool KnownOnServer(string sha256)
    {
        if (!_onServer.TryGetValue(sha256, out var at))
        {
            return false;
        }

        var validity = _options.Jobs?.UploadConfirmationValidity ?? TimeSpan.FromMinutes(10);
        if (Now() - at < validity)
        {
            return true;
        }

        _onServer.TryRemove(KeyValuePair.Create(sha256, at));
        return false;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_owned is not null)
        {
            // Running transfers use what is disposed here; interrupted, they continue when the attachments open again.
            await Jobs.StopAsync().ConfigureAwait(false);
            await _owned.DisposeAsync().ConfigureAwait(false);
        }
    }

    private sealed class PinResolver(Func<string, CancellationToken, ValueTask<BsyncBlobOwnerResolution>> resolve) : IBsyncBlobOwnerResolver
    {
        public ValueTask<BsyncBlobOwnerResolution> ResolveAsync(string sha256, string owner, CancellationToken cancellationToken = default) =>
            resolve(owner[OwnerPrefix.Length..], cancellationToken);
    }
}
