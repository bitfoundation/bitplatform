using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// D7: <see cref="BsyncAttachments.RunMaintenanceAsync"/> is cheap enough to run after each sync. The full cache
/// reconciliation runs when the attachments open; each maintenance call reconciles a bounded page of entries, writes no entry
/// that needs no change, and still releases the pins of readers whose process ended within a pass.
/// </summary>
[TestClass]
public sealed class AttachmentsMaintenanceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bsync-maintenance-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [TestMethod(DisplayName = "D7: maintenance reconciles a bounded page of the cache per call, writes no unchanged entry, and still releases dead readers' pins")]
    public async Task MaintenanceIsBoundedAndWritesOnlyChanges()
    {
        var store = new Counting(new BsyncInMemoryOrchestrationStore());
        var locks = new BsyncFileBlobCacheLock(Path.Combine(_root, "locks"));
        using var http = new HttpClient { BaseAddress = new("http://localhost/") };
        await using var attachments = await BsyncAttachments.CreateAsync(new BsyncFileBlobCache(Path.Combine(_root, "cache")), store, locks, http);
        var references = new List<BsyncBlobReference>();
        for (var i = 0; i < 100; i++)
            references.Add(await attachments.ImportAsync(new MemoryStream(RandomNumberGenerator.GetBytes(16)), $"file{i}.bin", "application/octet-stream"));

        // Nothing changed since the import: a call reads at most one page of entries and writes none.
        store.Reset();
        await attachments.RunMaintenanceAsync(TimeSpan.FromSeconds(30));
        Assert.AreEqual(0, store.EntryWrites, "An unchanged entry is not written.");
        Assert.IsTrue(store.EntriesRead.Count is > 0 and <= 64, $"One bounded page per call, not the whole cache ({store.EntriesRead.Count} entries read).");

        // A reader whose process ended left its pin behind: the pass reaches it within a few calls and releases it.
        var dead = references[99].Sha256;
        await attachments.Cache.PinAsync(dead, "reader-v2/" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)));
        var seen = new HashSet<string>(store.EntriesRead, StringComparer.Ordinal);
        for (var call = 0; call < 3 && (await attachments.Cache.GetEntryAsync(dead)).Owners.Any(o => o.StartsWith("reader-v2/", StringComparison.Ordinal)); call++)
        {
            store.Reset();
            await attachments.RunMaintenanceAsync(TimeSpan.FromSeconds(30));
            seen.UnionWith(store.EntriesRead);
            Assert.IsTrue(store.EntryWrites <= 1, $"Only the changed entry is written ({store.EntryWrites} writes).");
        }
        Assert.AreSequenceEqual(["attachment/" + references[99].Id], (await attachments.Cache.GetEntryAsync(dead)).Owners);
        Assert.AreEqual(100, seen.Count, "A pass visits every entry.");
    }

    /// <summary>Counts the cache entries read and written (keys under <c>cache/</c>).</summary>
    private sealed class Counting(IBsyncOrchestrationStore inner) : IBsyncOrchestrationStore
    {
        public HashSet<string> EntriesRead { get; } = new(StringComparer.Ordinal);
        public int EntryWrites;

        public void Reset() { lock (EntriesRead) EntriesRead.Clear(); EntryWrites = 0; }

        public Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default)
        {
            if (key.StartsWith("cache/", StringComparison.Ordinal)) lock (EntriesRead) EntriesRead.Add(key);
            return inner.ReadAsync(key, cancellationToken);
        }

        public Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default) =>
            inner.ReadPageAsync(prefix, afterKey, limit, cancellationToken);

        public Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default)
        {
            if (mutations.Any(m => m.Key.StartsWith("cache/", StringComparison.Ordinal))) Interlocked.Increment(ref EntryWrites);
            return inner.TryWriteAsync(mutations, fence, cancellationToken);
        }

        public Task DeleteAllAsync(CancellationToken cancellationToken = default) => inner.DeleteAllAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
