
namespace Bit.Bsync;

/// <summary>A fixed package-set revision. Child streams retain existing verified managed-cache reader ownership.</summary>
public sealed class BsyncPackageSetSnapshot : IAsyncDisposable
{
    private readonly Dictionary<string, BsyncPackageSnapshot> _children;
    private bool _disposed;
    internal BsyncPackageSetSnapshot(string revision, Dictionary<string, BsyncPackageSnapshot> children, BsyncPackageSetOptionalFailure[] unavailable)
    { Revision = revision; _children = children; UnavailableOptionalChildren = Array.AsReadOnly(unavailable); }
    /// <summary>Optional children excluded when this snapshot was opened. Later repairs require opening a new snapshot.</summary>
    public IReadOnlyList<BsyncPackageSetOptionalFailure> UnavailableOptionalChildren { get; }
    /// <summary>Root revision captured when this snapshot was opened.</summary>
    public string Revision { get; }
    /// <summary>Opens an item through its exact child revision, verifying content on every open.</summary>
    public Task<Stream?> OpenAsync(string packageId, string itemId, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (UnavailableOptionalChildren.Any(c => c.PackageId == packageId)) return Task.FromResult<Stream?>(null);
        return (_children.TryGetValue(packageId, out var child) ? child : throw new KeyNotFoundException("Unknown child package.")).OpenAsync(itemId, cancellationToken);
    }
    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var child in _children.Values) await child.DisposeAsync().ConfigureAwait(false);
    }
}
