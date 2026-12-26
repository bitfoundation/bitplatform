using System.Text.Json;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// The browser's content-addressed store for attachment bytes (task F1), in IndexedDB
/// (<c>_content/Bit.Bsync.Attachments.Browser/bit-bsync-blobs.js</c>). Content becomes readable only after its SHA-256 was verified, so a
/// partial or corrupted transfer is never opened as complete; transfers in progress are kept in chunks and continue after
/// a reload. Quota and availability failures surface as <see cref="Bit.Bsync.BsyncLocalStoreUnavailableException"/> (reasons
/// <c>quota</c>, <c>unavailable</c>), never as silent success. Use one store per account and delete it on sign-out.
/// </summary>
public sealed class BsyncBrowserBlobStore : IBsyncBlobCacheReplacement, IBsyncBlobCacheInventory, IBsyncBlobCachePagedInventory, IBsyncPlainBlobCache, IBsyncImportStagingCollector
{
    /// <inheritdoc />
    public bool SupportsVerifiedReplacement => true;
    private const string ModulePath = "./_content/Bit.Bsync.Attachments.Browser/bit-bsync-blobs.js";
    private const int ReadChunk = 1024 * 1024;

    private readonly IJSObjectReference _module;

    private BsyncBrowserBlobStore(IJSObjectReference module, string name)
    {
        _module = module;
        Name = name;
    }

    /// <summary>The store's name (for example <c>bsync-{account}</c>).</summary>
    public string Name { get; }

    /// <inheritdoc />
    public Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default) =>
        BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<long>("storedBytes", cancellationToken, Name));

    /// <summary>
    /// Reconciles a bounded page of physical payloads after external modification. Start with restart=true once,
    /// then continue with false until true is returned. Writes refuse while reconciliation is pending; reads remain
    /// available. Payload accounting excludes metadata, indexes and materialized reader snapshots/origin overhead.
    /// Admitted transactions are joined even when cancellation arrives. Schema v3 refuses legacy v1/v2 writers.
    /// </summary>
    public async Task<bool> ReconcileCapacityAsync(int pageSize = 64, bool restart = false, CancellationToken cancellationToken = default)
    {
        if (pageSize is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(pageSize));
        cancellationToken.ThrowIfCancellationRequested();
        return await BsyncIndexedDbLocalStore<NoDocument>.Call(() =>
            _module.InvokeAsync<bool>("reconcileCapacity", Name, pageSize, restart)).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes at most <paramref name="limit"/> import stagings a closed tab or a crash left behind (B6) and returns the bytes
    /// removed. A pass marks each staging it finds idle, and any write to it clears the mark; a later pass at least
    /// <paramref name="minimumAge"/> after the mark removes it. Keep the age well above the longest pause within an import.
    /// <see cref="BsyncManagedBlobCache.ReconcileAsync"/> calls this with <see cref="BsyncManagedBlobCache.AbandonedImportAge"/>.
    /// </summary>
    public async Task<long> CollectAbandonedImportsAsync(TimeSpan minimumAge, int limit = 128, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumAge, TimeSpan.Zero);
        if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
        cancellationToken.ThrowIfCancellationRequested();
        return await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<long>("collectAbandonedImports", CancellationToken.None,
            Name, (long)minimumAge.TotalMilliseconds, limit)).ConfigureAwait(false);
    }

    /// <summary>Origin-wide approximate usage/quota hints. Null means unavailable; estimates never guarantee a write will fit.</summary>
    public async Task<BsyncBrowserStorageEstimate> EstimateStorageAsync(CancellationToken cancellationToken = default)
    {
        // [usage, quota] as safe integers, -1 where unavailable. Read as a JsonElement: a Native AOT app cannot build
        // System.Text.Json's converter for long[] by reflection.
        var values = await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<JsonElement>("estimateStorage", cancellationToken)).ConfigureAwait(false);
        var usage = values[0].GetInt64();
        var quota = values[1].GetInt64();
        return new(usage < 0 ? null : usage, quota < 0 ? null : quota);
    }

    /// <summary>Requests origin persistence. Browser refusal is normal; a grant cannot prevent user deletion or guarantee durability.</summary>
    public Task<bool> RequestPersistenceAsync(CancellationToken cancellationToken = default) =>
        BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<bool>("requestPersistence", cancellationToken));

    /// <summary>Opens the store. Call only after the browser runtime is interactive.</summary>
    public static async Task<BsyncBrowserBlobStore> OpenAsync(IJSRuntime js, string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var module = await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath).ConfigureAwait(false);
        return new BsyncBrowserBlobStore(module, name);
    }

    /// <summary>
    /// Opens a store whose content moves somewhere else, and keeps everyone else out of it for good: tabs that have it open
    /// lose it, and a build of the application from before encrypted attachments, which knows of no lock or marker, fails to
    /// open it. Can be repeated. Call <see cref="ReleaseRetiredAsync"/> when done.
    /// </summary>
    internal static async Task<BsyncBrowserBlobStore> RetireAsync(IJSRuntime js, string name, CancellationToken cancellationToken)
    {
        var store = await OpenAsync(js, name, cancellationToken).ConfigureAwait(false);
        await BsyncIndexedDbLocalStore<NoDocument>.Call(() => store._module.InvokeAsync<bool>("retire", CancellationToken.None, name)).ConfigureAwait(false);
        return store;
    }

    /// <summary>Deletes what is left in a store opened with <see cref="RetireAsync"/>, which stays closed to everyone else.</summary>
    internal Task ClearRetiredAsync() =>
        BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<bool>("clearRetired", CancellationToken.None, Name));

    /// <summary>Closes a store opened with <see cref="RetireAsync"/>: this tab does not open it any more either.</summary>
    internal Task ReleaseRetiredAsync() =>
        BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeVoidAsync("releaseRetired", CancellationToken.None, Name));

    /// <summary>Deletes every blob of a store (sign-out wipe).</summary>
    public static async Task DeleteAllAsync(IJSRuntime js, string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        var module = await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        await BsyncIndexedDbLocalStore<NoDocument>.Call(() => module.InvokeVoidAsync("clear", CancellationToken.None, name)).ConfigureAwait(false);
    }

    /// <summary>The size of the verified content, or <see langword="null"/> when it is not on this device.</summary>
    public async Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default) =>
        await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<long>("size", cancellationToken, Name, sha256)).ConfigureAwait(false) is var size and >= 0 ? size : null;

    /// <summary>How many bytes of an unfinished transfer of <paramref name="sha256"/> are kept.</summary>
    public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) =>
        BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<long>("partialLength", cancellationToken, Name, sha256));

    /// <summary>Appends a chunk to the unfinished transfer of <paramref name="sha256"/>.</summary>
    public Task AppendPartialAsync(string sha256, byte[] chunk, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        cancellationToken.ThrowIfCancellationRequested();
        return BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeVoidAsync("appendPartial", CancellationToken.None, Name, sha256, chunk));
    }

    /// <inheritdoc />
    public Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) =>
        AppendPartialAsync(sha256, bytes.ToArray(), cancellationToken);

    /// <inheritdoc />
    public async Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var snapshot = await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<string[]?>("openSnapshot", CancellationToken.None, Name, sha256)).ConfigureAwait(false);
        if (cancellationToken.IsCancellationRequested)
        {
            if (snapshot is not null) await _module.InvokeVoidAsync("releaseSnapshot", snapshot[0]).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        return snapshot is null ? null : new RangeStream(this, sha256, long.Parse(snapshot[1], System.Globalization.CultureInfo.InvariantCulture), snapshot[0]);
    }

    /// <summary>
    /// Verifies the unfinished transfer against <paramref name="sha256"/> and makes it the content. Returns
    /// <see langword="false"/> (and discards it) on a mismatch.
    /// </summary>
    public async Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default)
    {
        // Admission and commits are joined; cancellation between bounded reads leaves the partial resumable.
        cancellationToken.ThrowIfCancellationRequested();
        var snapshot = await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<string[]>("beginPartialVerification", CancellationToken.None, Name, sha256)).ConfigureAwait(false);
        try
        {
            using var hash = new BsyncStreamingSha256();
            var length = long.Parse(snapshot[1], System.Globalization.CultureInfo.InvariantCulture);
            for (long offset = 0; offset < length; offset += ReadChunk)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var bytes = await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<byte[]>("readSnapshot", CancellationToken.None, snapshot[0], offset, (int)Math.Min(ReadChunk, length - offset))).ConfigureAwait(false);
                hash.AppendData(bytes);
            }
            cancellationToken.ThrowIfCancellationRequested();
            var verified = Convert.ToHexStringLower(hash.GetHashAndReset()) == sha256;
            return await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<bool>("commitPartialVerification", CancellationToken.None, Name, sha256, snapshot[0], verified)).ConfigureAwait(false);
        }
        finally { await _module.InvokeVoidAsync("releaseSnapshot", snapshot[0]).ConfigureAwait(false); }
    }

    /// <summary>Discards the unfinished transfer of <paramref name="sha256"/>.</summary>
    public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeVoidAsync("discardPartial", CancellationToken.None, Name, sha256));
    }

    /// <summary>
    /// Stores <paramref name="content"/> (for example a file the user picked), verified like a download, and returns its
    /// SHA-256 and size. The bytes are stored before this returns, so a document saved afterwards never names missing bytes.
    /// </summary>
    public async Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();
        var staging = $"import-{Guid.NewGuid():N}";
        try
        {
            using var hash = new BsyncStreamingSha256();
            var buffer = new byte[ReadChunk];
            long size = 0;
            int read;
            while ((read = await content.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await AppendPartialAsync(staging, buffer[..read], cancellationToken).ConfigureAwait(false);
                size += read;
                if (read < buffer.Length)
                {
                    break;
                }
            }

            var sha256 = Convert.ToHexStringLower(hash.GetHashAndReset());
            cancellationToken.ThrowIfCancellationRequested();
            await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeVoidAsync("renamePartial", CancellationToken.None, Name, staging, sha256)).ConfigureAwait(false);
            if (!await CompletePartialAsync(sha256, cancellationToken).ConfigureAwait(false))
            {
                throw new IOException("The imported content changed while it was stored.");
            }

            return (sha256, size);
        }
        finally { await DiscardPartialAsync(staging, CancellationToken.None).ConfigureAwait(false); }
    }

    /// <summary>Legacy live range view. Use OpenReadAsync and asynchronous disposal for a reader stable across replacement.</summary>
    public Stream OpenRead(string sha256, long size) => new RangeStream(this, sha256, size);

    /// <summary>Removes verified content (eviction; never content that a pending document still has to upload).</summary>
    public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeVoidAsync("remove", CancellationToken.None, Name, sha256));
    }

    /// <summary>The hashes of the content on this device.</summary>
    public async Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) =>
        await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<string[]>("list", cancellationToken, Name)).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListCompletedPageAsync(string? afterHash = null, int limit = 100, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1); ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 1000);
        return await BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<string[]>("listPage", cancellationToken, Name, afterHash, limit)).ConfigureAwait(false);
    }

    private Task<byte[]> ReadRangeAsync(string sha256, long offset, int count, CancellationToken cancellationToken) =>
        BsyncIndexedDbLocalStore<NoDocument>.Call(() => _module.InvokeAsync<byte[]>("readRange", cancellationToken, Name, sha256, offset, count));

    private sealed class RangeStream(BsyncBrowserBlobStore store, string sha256, long size, string? snapshot = null) : Stream
    {
        private long _position;
        private bool _disposed;

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => size;

        public override long Position
        {
            get => _position;
            set => _position = Math.Clamp(value, 0, size);
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var count = (int)Math.Min(Math.Min(buffer.Length, ReadChunk), size - _position);
            if (count <= 0)
            {
                return 0;
            }

            var bytes = snapshot is null ? await store.ReadRangeAsync(sha256, _position, count, cancellationToken).ConfigureAwait(false)
                : await BsyncIndexedDbLocalStore<NoDocument>.Call(() => store._module.InvokeAsync<byte[]>("readSnapshot", cancellationToken, snapshot, _position, count)).ConfigureAwait(false);
            bytes.CopyTo(buffer);
            _position += bytes.Length;
            return bytes.Length;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        // Synchronous reads would block the browser's only thread on JavaScript; read asynchronously.
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("Read the content asynchronously.");

        public override long Seek(long offset, SeekOrigin origin) => Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            _ => size + offset,
        };

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            if (snapshot is not null) await store._module.InvokeVoidAsync("releaseSnapshot", snapshot).ConfigureAwait(false);
            _disposed = true;
            GC.SuppressFinalize(this);
        }

        protected override void Dispose(bool disposing)
        {
            // A synchronous disposal (StreamContent, a plain using) cannot wait for JavaScript, so the snapshot is released
            // in the background; it would otherwise hold its Blob in memory until the page unloads.
            if (disposing && !_disposed)
            {
                _disposed = true;
                if (snapshot is not null) _ = ReleaseInBackgroundAsync(snapshot);
            }

            base.Dispose(disposing);
        }

        private async Task ReleaseInBackgroundAsync(string held)
        {
            try
            {
                await store._module.InvokeVoidAsync("releaseSnapshot", held).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // Best effort: the page's module is gone or disconnected, and its snapshots with it.
            }
        }
    }

    /// <summary>A type argument for the shared interop helpers of the IndexedDB store.</summary>
    private sealed class NoDocument : IBsyncEntity
    {
        public string Id { get; set; } = string.Empty;

        public BsyncHlcTimestamp UpdatedAt { get; set; }

        public bool Deleted { get; set; }
    }
}
