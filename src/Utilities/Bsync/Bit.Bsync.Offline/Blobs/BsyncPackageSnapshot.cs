
namespace Bit.Bsync;

/// <summary>An immutable revision handle. Use await using; cache reconciliation reclaims its lifetime pins after process/context termination releases its physical lock.</summary>
public sealed class BsyncPackageSnapshot : IAsyncDisposable
{
    private readonly BsyncOfflinePackageManifest _manifest;
    private readonly BsyncManagedBlobCache _cache;
    private readonly string _owner;
    private readonly IAsyncDisposable _lifetime;
    private bool _disposed;
    internal BsyncPackageSnapshot(BsyncOfflinePackageManifest manifest, BsyncManagedBlobCache cache, string owner, IAsyncDisposable lifetime)
    { _manifest = manifest; _cache = cache; _owner = owner; _lifetime = lifetime; }
    /// <summary>The fixed revision identity of this reader.</summary>
    public string Revision => _manifest.Revision;
    /// <summary>Opens an item from this revision, verifying identity again in case of external storage loss or tampering.</summary>
    public async Task<Stream?> OpenAsync(string itemId, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var item = _manifest.Items.SingleOrDefault(i => i.Id == itemId) ?? throw new KeyNotFoundException("Item is not in this revision.");
        var stream = await _cache.OpenReadAsync(item.Sha256, cancellationToken).ConfigureAwait(false);
        if (stream is null) return null;
        try
        {
            if (stream.Length != item.Size || Convert.ToHexStringLower(await BsyncStreamingSha256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false)) != item.Sha256)
                throw new BsyncBlobCorruptedException("Prepared content is no longer verified.");
            stream.Position = 0; return stream;
        }
        catch { await stream.DisposeAsync().ConfigureAwait(false); throw; }
    }
    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try { foreach (var item in _manifest.Items.DistinctBy(i => i.Sha256)) await _cache.UnpinAsync(item.Sha256, _owner).ConfigureAwait(false); }
        finally { await _lifetime.DisposeAsync().ConfigureAwait(false); }
    }
}
