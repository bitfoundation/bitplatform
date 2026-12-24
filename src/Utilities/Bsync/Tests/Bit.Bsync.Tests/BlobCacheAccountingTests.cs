using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Plan item B2: a managed cache reserves capacity from a running total and evicts through an LRU index instead of
/// measuring every entry on every write, and the v1 encrypted cache answers sizes without decrypting.
/// </summary>
[TestClass]
public sealed class BlobCacheAccountingTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bsync-b2-").FullName;
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-11-25T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
    private readonly BsyncInMemoryOrchestrationStore _store = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Counts how often the managed cache measures stored content.</summary>
    private sealed class Counting(BsyncFileBlobCache inner) : IBsyncBlobCache, IBsyncBlobCacheInventory, IBsyncPlainBlobCache
    {
        public int Sizes;
        public int Inventories;

        public Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Sizes);
            return inner.SizeAsync(sha256, cancellationToken);
        }

        public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) => inner.PartialLengthAsync(sha256, cancellationToken);

        public Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) => inner.AppendPartialAsync(sha256, bytes, cancellationToken);

        public Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.CompletePartialAsync(sha256, cancellationToken);

        public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.DiscardPartialAsync(sha256, cancellationToken);

        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => inner.OpenReadAsync(sha256, cancellationToken);

        public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => inner.ImportAsync(content, cancellationToken);

        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => inner.DeleteAsync(sha256, cancellationToken);

        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);

        public Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Inventories);
            return inner.GetStoredBytesAsync(cancellationToken);
        }
    }

    private BsyncManagedBlobCache Cache(IBsyncBlobCache inner, long budget) =>
        new(inner, _store, new BsyncFileBlobCacheLock(Path.Combine(_root, "locks")), budget, budget, _time);

    private static MemoryStream Bytes(int seed, int count = 4)
    {
        var bytes = new byte[count];
        new Random(seed).NextBytes(bytes);
        return new MemoryStream(bytes);
    }

    private async Task<BsyncBlobCacheSummary> Summary() =>
        JsonSerializer.Deserialize((await _store.ReadAsync("cache-index/summary"))!.Payload, BsyncCacheJson.Default.BsyncBlobCacheSummary)!;

    private async Task<long> RecordedBytes()
    {
        long total = 0;
        foreach (var record in await _store.ReadPageAsync("cache/", null, 1000))
        {
            total += JsonSerializer.Deserialize(record.Payload, BsyncCacheJson.Default.BsyncBlobCacheEntry)!.Bytes;
        }

        return total;
    }

    [TestMethod(DisplayName = "B2: a write measures neither every entry nor the whole directory")]
    public async Task WriteCostDoesNotGrowWithTheCache()
    {
        var inner = new Counting(new BsyncFileBlobCache(Path.Combine(_root, "bytes")));
        var cache = Cache(inner, 1024 * 1024);
        for (var i = 0; i < 40; i++)
        {
            await cache.ImportAsync(Bytes(i));
        }

        (inner.Sizes, inner.Inventories) = (0, 0);
        await cache.ImportAsync(Bytes(1000));

        Assert.AreEqual(0, inner.Inventories);
        Assert.IsInRange(1, 8, inner.Sizes);
        Assert.AreEqual(await RecordedBytes(), (await Summary()).Bytes);
    }

    [TestMethod(DisplayName = "B2: eviction through the index removes the least recently used unpinned content first")]
    public async Task IndexEvictsLeastRecentlyUsed()
    {
        var cache = Cache(new BsyncFileBlobCache(Path.Combine(_root, "bytes")), 12);
        var blobs = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            blobs.Add((await cache.ImportAsync(Bytes(i))).Sha256);
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        await cache.PinAsync(blobs[0], "app/keep");
        var added = await cache.ImportAsync(Bytes(10));

        Assert.IsNotNull(await cache.SizeAsync(blobs[0])); // Pinned, although oldest.
        Assert.IsNull(await cache.SizeAsync(blobs[1])); // Oldest unpinned.
        Assert.IsNotNull(await cache.SizeAsync(blobs[2]));
        Assert.IsNotNull(await cache.SizeAsync(added.Sha256));
        Assert.AreEqual(await RecordedBytes(), (await Summary()).Bytes);
        Assert.AreEqual(2, (await _store.ReadPageAsync("cache-index/lru/", null, 1000)).Count);
    }

    [TestMethod(DisplayName = "B2: bytes outside any entry are measured again once the measurement interval passes")]
    public async Task StaleMeasurementIsRefreshed()
    {
        var cache = Cache(new BsyncFileBlobCache(Path.Combine(_root, "bytes")), 16);
        var first = await cache.ImportAsync(Bytes(1));
        var staging = Path.Combine(_root, "bytes", "partial", "import-" + Guid.NewGuid().ToString("N"));
        await File.WriteAllBytesAsync(staging, new byte[10]);

        _time.Advance(cache.MeasurementInterval);
        var second = await cache.ImportAsync(Bytes(2));

        Assert.IsNull(await cache.SizeAsync(first.Sha256)); // 4 + 10 staged + 4 exceeds 16: the older entry goes.
        Assert.IsNotNull(await cache.SizeAsync(second.Sha256));
        Assert.AreEqual(10, (await Summary()).Unaccounted);
    }

    [TestMethod(DisplayName = "B2: measuring the file cache tolerates files deleted while it runs")]
    public async Task MeasureToleratesVanishedFiles()
    {
        var cache = new BsyncFileBlobCache(Path.Combine(_root, "churn"));
        var folders = new[] { Path.Combine(cache.Directory, "partial"), Path.Combine(cache.Directory, "objects", "ab") };
        Directory.CreateDirectory(folders[1]);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        // Imports, completed partials and evictions add and remove files while the cache is measured.
        var churn = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                var names = Enumerable.Range(0, 64).Select(i => Path.Combine(folders[i % 2], "ab" + Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"))).ToList();
                foreach (var name in names)
                {
                    File.WriteAllBytes(name, [1, 2, 3]);
                }

                foreach (var name in names)
                {
                    File.Delete(name);
                }
            }
        });

        var measures = 0;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                Assert.IsGreaterThanOrEqualTo(0L, await cache.GetStoredBytesAsync());
                Assert.AreEqual(0L, cache.Evict(long.MaxValue, new HashSet<string>()));
                measures++;
            }
        }
        finally
        {
            await stop.CancelAsync();
            await churn;
        }

        Assert.IsGreaterThan(0, measures);
    }

    [TestMethod(DisplayName = "B2: reconciliation rebuilds a lost index and total")]
    public async Task ReconcileRebuildsIndexAndTotal()
    {
        var cache = Cache(new BsyncFileBlobCache(Path.Combine(_root, "bytes")), 1024);
        for (var i = 0; i < 5; i++)
        {
            await cache.ImportAsync(Bytes(i));
        }

        var index = await _store.ReadPageAsync("cache-index/", null, 1000);
        Assert.IsTrue(await _store.TryWriteAsync(index.Select(r => new BsyncOrchestrationMutation(r.Key, r.Revision, null)).ToList()));

        await cache.ReconcileAsync();

        Assert.AreEqual(20, (await Summary()).Bytes);
        Assert.AreEqual(5, (await _store.ReadPageAsync("cache-index/lru/", null, 1000)).Count);
    }

    private sealed class Keys : IBsyncLocalKeyProvider
    {
        public bool Locked;

        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Locked ? BsyncLocalKeyAccess.Locked(reference) : BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)7, 32).ToArray()));
    }

    private sealed class CountingEncryption : BsyncBlobEncryption
    {
        private readonly BsyncPlatformBlobEncryption _inner = new();
        public int Opens;

        public override ValueTask<byte[]> SealAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> plaintext, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default) =>
            _inner.SealAsync(key, plaintext, associatedData, cancellationToken);

        public override ValueTask<byte[]> OpenAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> envelope, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Opens);
            return _inner.OpenAsync(key, envelope, associatedData, cancellationToken);
        }
    }

    [TestMethod(DisplayName = "B2: a managed cache's largest blob is its hard budget (less what the inner cache's storage overhead needs while a download completes), so a larger download is refused before a byte is fetched")]
    public async Task HardBudgetBoundsTheLargestBlob()
    {
        var plain = Cache(new BsyncFileBlobCache(Path.Combine(_root, "plain")), 100);
        Assert.AreEqual(100, ((IBsyncBlobSizeLimit)plain).MaximumBlobBytes);

        var opened = 0;
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => BsyncBlobDownloader.DownloadAsync(plain, new string('a', 64), 101, replacement: false, null,
            (_, _) => { opened++; return Task.FromResult<Stream>(new MemoryStream(new byte[101])); }, BsyncBlobDownloader.DefaultChunkSize, (_, _, _) => { }, CancellationToken.None));
        Assert.AreEqual(0, opened, "Nothing was fetched.");

        // AES-GCM stores 28 bytes more than the content; the inner cache's own limit (16 MiB) is far above the budget.
        var encrypted = new BsyncEncryptedBlobCache(new BsyncFileBlobCache(Path.Combine(_root, "ciphertext")), new BsyncInMemoryOrchestrationStore(),
            new BsyncFileBlobCacheLock(Path.Combine(_root, "encrypted-locks")), new Keys(), new(new BsyncAccountScope("tests", "local", "account"), "blobs", 1), new BsyncPlatformBlobEncryption());
        // A completion holds the stored partial and the stored object at once: 2 * (472 + 28) = 1000.
        Assert.AreEqual(472, ((IBsyncBlobSizeLimit)Cache(encrypted, 1000)).MaximumBlobBytes);
        Assert.AreEqual(16 * 1024 * 1024, ((IBsyncBlobSizeLimit)Cache(encrypted, long.MaxValue)).MaximumBlobBytes);
    }

    [TestMethod(DisplayName = "B2: over the v1 encrypted cache, a download the size check admits also completes, and one the budget cannot complete is refused before a byte is fetched")]
    public async Task EncryptedCacheLimitCoversTheCompletionPeak()
    {
        var encrypted = new BsyncEncryptedBlobCache(new BsyncFileBlobCache(Path.Combine(_root, "ciphertext")), new BsyncInMemoryOrchestrationStore(),
            new BsyncFileBlobCacheLock(Path.Combine(_root, "encrypted-locks")), new Keys(), new(new BsyncAccountScope("tests", "local", "account"), "blobs", 1), new BsyncPlatformBlobEncryption());
        var cache = Cache(encrypted, 1000);
        var largest = ((IBsyncBlobSizeLimit)cache).MaximumBlobBytes;

        var opened = 0;
        Task<long> Download(int size)
        {
            var content = RandomNumberGenerator.GetBytes(size);
            return BsyncBlobDownloader.DownloadAsync(cache, Convert.ToHexStringLower(SHA256.HashData(content)), size, replacement: false, null,
                (offset, _) => { opened++; return Task.FromResult<Stream>(new MemoryStream(content, (int)offset, size - (int)offset)); },
                BsyncBlobDownloader.DefaultChunkSize, (_, _, _) => { }, CancellationToken.None);
        }

        // One byte more than the limit is refused before anything is fetched...
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => Download(checked((int)largest + 1)));
        Assert.AreEqual(0, opened);
        // ...and the limit itself completes: the size check never admits a download that fails at its completion.
        Assert.AreEqual(largest, await Download((int)largest));
        Assert.AreEqual(1, opened);
    }

    [TestMethod(DisplayName = "B2: the v1 encrypted cache answers sizes without decrypting, and still refuses with a locked key")]
    public async Task EncryptedSizesDoNotDecrypt()
    {
        var keys = new Keys();
        var encryption = new CountingEncryption();
        var cache = new BsyncEncryptedBlobCache(new BsyncFileBlobCache(Path.Combine(_root, "ciphertext")), _store, new BsyncFileBlobCacheLock(Path.Combine(_root, "locks")),
            keys, new(new BsyncAccountScope("tests", "local", "account"), "blobs", 1), encryption);
        var content = RandomNumberGenerator.GetBytes(1000);
        var blob = await cache.ImportAsync(new MemoryStream(content));
        await cache.AppendPartialAsync(blob.Sha256, content.AsMemory(0, 10));
        encryption.Opens = 0;

        Assert.AreEqual(1000, await cache.SizeAsync(blob.Sha256));
        Assert.AreEqual(10, await cache.PartialLengthAsync(blob.Sha256));
        Assert.AreEqual(0, encryption.Opens);

        keys.Locked = true;
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => cache.SizeAsync(blob.Sha256));
    }
}
