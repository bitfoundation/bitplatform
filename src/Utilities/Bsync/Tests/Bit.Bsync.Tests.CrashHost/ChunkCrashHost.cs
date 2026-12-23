using System.Text.Json.Nodes;
using Bit.Bsync;

internal static class ChunkCrashHost
{
    internal static async Task RunAsync(string path, bool after)
    {
        var account = new BsyncAccountScope("crash", "test", "account");
        await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, account);
        BsyncChunkedEncryptedBlobCache Cache(IBsyncOrchestrationStore store, int version) => new(new BsyncBlobCacheChunkStore(new BsyncFileBlobCache(path + ".chunks")), store,
            new BsyncFileBlobCacheLock(path + ".operations"), new BsyncFileAccountResourceLock(path + ".lifetimes"), new Keys(), new(account, "chunks", version), new BsyncPlatformBlobEncryption());
        var bytes = new byte[1048700]; Array.Fill(bytes, (byte)7);
        var initial = Cache(metadata, 1);
        var blob = await initial.ImportAsync(new MemoryStream(bytes));
        await using var oldReader = await initial.OpenReadAsync(blob.Sha256);
        await Cache(new Boundary(metadata, after), 2).RotateAsync(blob.Sha256);
        throw new InvalidOperationException("Expected the process to be killed at publication.");
    }
    internal static async Task ScrubAsync(string path, bool after)
    {
        var account = new BsyncAccountScope("crash", "test", "account");
        await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, account);
        BsyncChunkedEncryptedBlobCache Cache(IBsyncOrchestrationStore store) => new(new BsyncBlobCacheChunkStore(new BsyncFileBlobCache(path + ".chunks")), store,
            new BsyncFileBlobCacheLock(path + ".operations"), new BsyncFileAccountResourceLock(path + ".lifetimes"), new Keys(), new(account, "chunks", 1), new BsyncPlatformBlobEncryption());
        var bytes = new byte[1048700]; Array.Fill(bytes, (byte)7);
        var blob = await Cache(metadata).ImportAsync(new MemoryStream(bytes));
        await Cache(new Boundary(metadata, after, scrub: true)).ScrubAsync(blob.Sha256, TimeSpan.FromMinutes(1), long.MaxValue);
        throw new InvalidOperationException("Expected the process to be killed at checkpoint.");
    }
    private sealed class Keys : IBsyncLocalKeyProvider
    {
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)reference.Version, 32).ToArray()));
    }
    private sealed class Boundary(IBsyncOrchestrationStore inner, bool after, bool scrub = false) : IBsyncOrchestrationFeatureStore
    {
        public Task RequireFeatureVersionAsync(int version, CancellationToken cancellationToken = default) => ((IBsyncOrchestrationFeatureStore)inner).RequireFeatureVersionAsync(version, cancellationToken);
        public Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default) => inner.ReadAsync(key, cancellationToken);
        public Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default) => inner.ReadPageAsync(prefix, afterKey, limit, cancellationToken);
        public async Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default)
        {
            var boundary = scrub ? mutations.Any(m => m.Key.StartsWith("encrypted-scrub/v1/", StringComparison.Ordinal) && m.Payload is not null)
                : mutations.Any(m => m.Key.StartsWith("encrypted-blob/v2/", StringComparison.Ordinal) && m.Payload is { } payload &&
                JsonNode.Parse(payload)?["Complete"]?["KeyVersion"]?.GetValue<int>() == 2 && JsonNode.Parse(payload)?["Partial"] is null);
            if (boundary && !after) await Pause();
            var result = await inner.TryWriteAsync(mutations, fence, cancellationToken);
            if (boundary && after && result) await Pause();
            return result;
        }
        private static async Task Pause() { Console.WriteLine("chunk-publication"); await Task.Delay(Timeout.Infinite); }
        public Task DeleteAllAsync(CancellationToken cancellationToken = default) => inner.DeleteAllAsync(cancellationToken);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
