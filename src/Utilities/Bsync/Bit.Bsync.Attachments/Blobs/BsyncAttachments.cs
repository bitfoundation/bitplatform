using System.Collections.Concurrent;

namespace Bit.Bsync;

/// <summary>
/// Files beside documents, in one object (D7): verified content-addressed storage with a size budget, durable and
/// resumable uploads and downloads, and pins that keep a file this device added until the server accepted the document
/// that names it. Replaces wiring <see cref="BsyncManagedBlobCache"/>, <see cref="BsyncBlobTransferManager"/>,
/// <see cref="BsyncHttpBlobTransfer"/>, an orchestration store and a cache lock by hand.
/// </summary>
/// <remarks>
/// A typical document flow: <see cref="ImportAsync"/> the file and save the returned <see cref="BsyncBlobReference"/> in the
/// document; pass <see cref="ReadyToPush{TDocument}"/> as <c>BsyncOptions.ReadyToPush</c>, so a document is pushed only
/// once the server holds its files; after the server accepted it, <see cref="ReleaseAcceptedAsync"/> lets the cache
/// evict the files under pressure. Elsewhere, <see cref="EnsureLocalAsync"/> downloads a file and
/// <see cref="OpenAsync(BsyncBlobReference, CancellationToken)"/> reads it. Call <see cref="RunMaintenanceAsync"/> now and then (for example after each sync).
/// </remarks>
public sealed class BsyncAttachments : IAsyncDisposable
{
    private const string OwnerPrefix = "attachment/";

    private readonly ConcurrentDictionary<string, bool> _onServer = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _credentialChecks = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _released = new(StringComparer.Ordinal);
    private readonly BsyncAttachmentOptions _options;
    private readonly IAsyncDisposable? _owned;

    /// <summary>Creates the facade over existing pieces; prefer <see cref="CreateAsync"/>, which also reconciles the cache.</summary>
    /// <param name="bytes">Where verified bytes live (a <see cref="BsyncFileBlobCache"/>, a browser blob store).</param>
    /// <param name="metadata">Durable metadata for cache entries and transfer jobs (the account's orchestration store).</param>
    /// <param name="locks">Coordinates processes or tabs sharing <paramref name="bytes"/>.</param>
    /// <param name="http">A client of the server's blob routes (<c>MapBitBsyncBlobs</c>), with credentials.</param>
    /// <param name="options">Budgets and limits.</param>
    /// <param name="owned">Disposed with this object (for example the metadata store and locks an opener created).</param>
    public BsyncAttachments(IBsyncBlobCache bytes, IBsyncOrchestrationStore metadata, IBsyncBlobCacheLock locks, HttpClient http, BsyncAttachmentOptions? options = null, IAsyncDisposable? owned = null)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(locks);
        ArgumentNullException.ThrowIfNull(http);
        _options = options ?? new BsyncAttachmentOptions();
        _owned = owned;
        Cache = new BsyncManagedBlobCache(bytes, metadata, locks, _options.SoftBudgetBytes, _options.HardBudgetBytes);
        Transfer = new BsyncHttpBlobTransfer(http, _options.Transfer ?? new BsyncHttpBlobTransferOptions());
        Jobs = new BsyncBlobTransferManager(metadata, Cache, Transfer, _options.Jobs);
        Jobs.Changed += () => Changed?.Invoke();
    }

    /// <summary>Creates the facade and reconciles the cache with what is stored (after a crash or another process).</summary>
    public static async Task<BsyncAttachments> CreateAsync(IBsyncBlobCache bytes, IBsyncOrchestrationStore metadata, IBsyncBlobCacheLock locks, HttpClient http, BsyncAttachmentOptions? options = null, IAsyncDisposable? owned = null, CancellationToken cancellationToken = default)
    {
        var attachments = new BsyncAttachments(bytes, metadata, locks, http, options, owned);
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
    public BsyncHttpBlobTransfer Transfer { get; }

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
        if ((await Jobs.GetAsync(attachment.Sha256, BsyncBlobTransferDirection.Download, cancellationToken).ConfigureAwait(false))?.State != BsyncBlobTransferState.Complete)
        {
            throw new IOException("The download did not finish; its durable job and partial content are kept for the next attempt.");
        }

        _onServer[attachment.Sha256] = true; // it came from the server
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
            if (_onServer.ContainsKey(attachment.Sha256) || await Cache.SizeAsync(attachment.Sha256, cancellationToken).ConfigureAwait(false) is null)
            {
                continue; // known to be on the server, or not on this device (it came from the server)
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
                _onServer[attachment.Sha256] = true;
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
    /// Bounded upkeep: reconciles the cache, resumes uploads that waited for credentials, runs queued transfers for up
    /// to <paramref name="budget"/>, and forgets finished jobs whose content was released.
    /// </summary>
    public async Task<BsyncBlobDrainResult> RunMaintenanceAsync(TimeSpan budget, CancellationToken cancellationToken = default)
    {
        await Cache.ReconcileAsync(cancellationToken).ConfigureAwait(false);
        await Jobs.ResumeCredentialWaitsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var drained = await Jobs.DrainAsync(budget, cancellationToken).ConfigureAwait(false);
        await Jobs.ReconcileReleasedAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return drained;
    }

    /// <summary>Forgets what this object learned (call after the signed-in user changes credentials).</summary>
    public void ResetCredentials() => _credentialChecks.Clear();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _owned?.DisposeAsync() ?? ValueTask.CompletedTask;
}
