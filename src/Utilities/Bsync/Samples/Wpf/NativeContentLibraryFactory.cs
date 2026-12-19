using System.IO;
using Bit.Bsync.Samples.Core;

namespace Bit.Bsync.Samples.Wpf;

public sealed class NativeContentLibraryFactory(string directory) : IContentLibraryFactory
{
    public async Task<ContentLibrarySession> OpenAsync(CancellationToken cancellationToken = default)
    {
        var account = new BsyncAccountScope("notes-library", "sample", "default");
        var root = Path.Combine(directory, "library", account.StorageKey);
        Directory.CreateDirectory(root);
        var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(root, "metadata.db"), account, cancellationToken: cancellationToken);
        var locks = new BsyncFileBlobCacheLock(Path.Combine(root, "locks"));
        var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(Path.Combine(root, "bytes")), metadata, locks, 1024 * 1024, 2 * 1024 * 1024);
        await cache.ReconcileAsync(cancellationToken);
        return new(metadata, cache, locks, metadata.DisposeAsync);
    }
}
