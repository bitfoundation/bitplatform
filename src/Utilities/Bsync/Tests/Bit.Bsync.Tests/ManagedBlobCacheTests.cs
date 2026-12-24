using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class ManagedBlobCacheTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bsync-managed-" + Guid.NewGuid().ToString("N"));
    private readonly BsyncInMemoryOrchestrationStore _store = new();
    private BsyncManagedBlobCache Cache(long limit = 8) => new(new BsyncFileBlobCache(Path.Combine(_root, "bytes")), _store, new BsyncFileBlobCacheLock(Path.Combine(_root, "locks")), limit, limit);
    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
    private static MemoryStream Bytes(byte value, int count = 4) => new(Enumerable.Repeat(value, count).ToArray());

    [TestMethod(DisplayName = "B6: reconciliation removes import staging a crash left behind, and keeps recent staging")]
    public async Task ReconcileCollectsAbandonedImports()
    {
        var cache = Cache(1024);
        var partial = Path.Combine(_root, "bytes", "partial");
        Directory.CreateDirectory(partial);
        var abandoned = Path.Combine(partial, "import-" + Guid.NewGuid().ToString("N"));
        var recent = Path.Combine(partial, "import-" + Guid.NewGuid().ToString("N"));
        await File.WriteAllBytesAsync(abandoned, new byte[300]);
        await File.WriteAllBytesAsync(recent, new byte[200]);
        File.SetLastWriteTimeUtc(abandoned, DateTime.UtcNow - TimeSpan.FromHours(2));
        var before = await new BsyncFileBlobCache(Path.Combine(_root, "bytes")).GetStoredBytesAsync();

        await cache.ReconcileAsync();

        Assert.IsFalse(File.Exists(abandoned));
        Assert.IsTrue(File.Exists(recent));
        Assert.AreEqual(before - 300, await new BsyncFileBlobCache(Path.Combine(_root, "bytes")).GetStoredBytesAsync());
    }

    [TestMethod(DisplayName = "B7: disposing a cache reader synchronously still releases its pin")]
    public async Task SynchronousDisposeReleasesPin()
    {
        var cache = Cache(8);
        var blob = await cache.ImportAsync(Bytes(3));
        var reader = (await cache.OpenReadAsync(blob.Sha256))!;
        Assert.ContainsSingle((await cache.GetEntryAsync(blob.Sha256)).Owners);

        reader.Dispose(); // using, not await using

        for (var attempt = 0; attempt < 100 && (await cache.GetEntryAsync(blob.Sha256)).Owners.Length > 0; attempt++)
        {
            await Task.Delay(20);
        }

        Assert.IsEmpty((await cache.GetEntryAsync(blob.Sha256)).Owners);
        await cache.DeleteAsync(blob.Sha256); // unpinned content can be deleted again
    }

    [TestMethod]
    public async Task ReimportRepairsSameLengthCorruptionAndPreservesOwnersAndOpenHandles()
    {
        var cache = Cache(8);
        var blob = await cache.ImportPinnedAsync(Bytes(1), "pending/work");
        var file = Path.Combine(_root, "bytes", "objects", blob.Sha256[..2], blob.Sha256);
        await File.WriteAllBytesAsync(file, [9, 9, 9, 9]);
        await using var old = await cache.OpenReadAsync(blob.Sha256);
        await cache.ImportAsync(Bytes(1));
        Assert.AreEqual(9, old!.ReadByte()); // A pre-existing handle is not rewritten in place.
        await using var repaired = await cache.OpenReadAsync(blob.Sha256);
        Assert.AreEqual(1, repaired!.ReadByte());
        Assert.Contains("pending/work", (await cache.GetEntryAsync(blob.Sha256)).Owners);
        Assert.AreEqual(4, (await cache.GetEntryAsync(blob.Sha256)).Bytes);
    }

    [TestMethod]
    public async Task RepairCapacityRefusalRetainsCorruptBytesAndPins()
    {
        var cache = Cache(4);
        var blob = await cache.ImportPinnedAsync(Bytes(1), "pending/work");
        var file = Path.Combine(_root, "bytes", "objects", blob.Sha256[..2], blob.Sha256);
        await File.WriteAllBytesAsync(file, [9, 9, 9, 9]);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.ImportAsync(Bytes(1)));
        Assert.AreSequenceEqual(new byte[] { 9, 9, 9, 9 }, await File.ReadAllBytesAsync(file));
        Assert.Contains("pending/work", (await cache.GetEntryAsync(blob.Sha256)).Owners);
    }

    [TestMethod]
    public async Task SourceChangingDuringRepairCannotReplaceExistingBytes()
    {
        var cache = Cache(8);
        var blob = await cache.ImportPinnedAsync(Bytes(1), "pending/work");
        var file = Path.Combine(_root, "bytes", "objects", blob.Sha256[..2], blob.Sha256);
        await File.WriteAllBytesAsync(file, [9, 9, 9, 9]);
        await Assert.ThrowsExactlyAsync<BsyncBlobCorruptedException>(() => cache.ImportAsync(new ChangingSource()));
        Assert.AreSequenceEqual(new byte[] { 9, 9, 9, 9 }, await File.ReadAllBytesAsync(file));
        await cache.ReconcileAsync();
        await cache.ImportAsync(Bytes(1));
        Assert.AreSequenceEqual(new byte[] { 1, 1, 1, 1 }, await File.ReadAllBytesAsync(file));
    }

    private sealed class ChangingSource() : MemoryStream(new byte[] { 1, 1, 1, 1 })
    {
        public override long Position
        {
            get => base.Position;
            set
            {
                if (base.Position == Length && value == 0)
                {
                    base.Position = 0;
                    Write(new byte[] { 2, 2, 2, 2 });
                }
                base.Position = value;
            }
        }
    }

    [TestMethod]
    public async Task ReconciliationRemovesOnlyReleasedReaderLifetimePins()
    {
        var cache = Cache();
        var blob = await cache.ImportAsync(Bytes(1));
        await using var reader = await cache.OpenReadAsync(blob.Sha256);
        var abandoned = "reader-v2/" + new string('a', 64);
        await cache.PinAsync(blob.Sha256, abandoned);
        await cache.PinAsync(blob.Sha256, "reader/legacy-retained");
        await cache.PinAsync(blob.Sha256, "pending/work");
        await Cache().ReconcileAsync();
        var owners = (await cache.GetEntryAsync(blob.Sha256)).Owners;
        Assert.DoesNotContain(abandoned, owners);
        Assert.Contains("reader/legacy-retained", owners);
        Assert.Contains("pending/work", owners);
        Assert.ContainsSingle(owner => owner.StartsWith("reader-v2/", StringComparison.Ordinal), owners);
        Assert.AreEqual(1, reader!.ReadByte());
    }

    [TestMethod]
    public async Task PendingPinSurvivesReconstructionAndEvictionRemovesOnlyUnprotectedBytes()
    {
        var cache = Cache();
        var pinned = await cache.ImportPinnedAsync(Bytes(1), "pending/one");
        var expendable = await cache.ImportAsync(Bytes(2));
        cache = Cache();
        await cache.ImportAsync(Bytes(3));
        Assert.IsNotNull(await cache.SizeAsync(pinned.Sha256));
        Assert.IsNull(await cache.SizeAsync(expendable.Sha256));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => cache.DeleteAsync(pinned.Sha256));
        await cache.UnpinAsync(pinned.Sha256, "pending/one");
        await cache.DeleteAsync(pinned.Sha256);
        Assert.IsNull(await cache.SizeAsync(pinned.Sha256));
    }

    [TestMethod]
    public async Task ReaderPinAndPartialReservationPreventCapacityOvercommit()
    {
        var cache = Cache();
        var first = await cache.ImportAsync(Bytes(1));
        await using (var reader = await cache.OpenReadAsync(first.Sha256))
        {
            await cache.ImportPinnedAsync(Bytes(2), "pending/two");
            await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.ImportAsync(Bytes(3)));
            Assert.AreEqual(1, reader!.ReadByte());
        }
        await cache.ImportAsync(Bytes(3));
        Assert.IsNull(await cache.SizeAsync(first.Sha256));
        var partial = new string('a', 64);
        await cache.PinAsync(partial, "transfer");
        await cache.AppendPartialAsync(partial, new byte[4]);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.AppendPartialAsync(partial, new byte[1]));
        Assert.AreEqual(4, await cache.PartialLengthAsync(partial));
    }

    [TestMethod]
    public async Task SharedOwnerDoesNotUseReferenceCountingAndReconciliationPreservesPins()
    {
        var cache = Cache();
        var blob = await cache.ImportPinnedAsync(Bytes(1), "work");
        await cache.PinAsync(blob.Sha256, "work");
        Assert.ContainsSingle((await cache.GetEntryAsync(blob.Sha256)).Owners);
        await new BsyncFileBlobCache(Path.Combine(_root, "bytes")).DeleteAsync(blob.Sha256);
        await cache.ReconcileAsync();
        var entry = await cache.GetEntryAsync(blob.Sha256);
        Assert.AreEqual(0, entry.Bytes);
        Assert.ContainsSingle(entry.Owners);
        Assert.IsNull(await cache.OpenReadAsync(blob.Sha256));
    }

    [TestMethod]
    public async Task IndependentLockInstancesDoNotOverlapAndCanceledWaitDoesNotStealOwnership()
    {
        var directory = Path.Combine(_root, "locks");
        var first = new BsyncFileBlobCacheLock(directory);
        var second = new BsyncFileBlobCacheLock(directory);
        await using (await first.AcquireAsync("metadata"))
        {
            using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            await Assert.ThrowsAsync<OperationCanceledException>(async () => await second.AcquireAsync("metadata", cancel.Token));
        }
        await using var acquired = await second.AcquireAsync("metadata");
    }

    [TestMethod]
    public async Task ConcurrentPinAndEvictionAlwaysLeavePinnedBytesOrAnExplicitMissingResult()
    {
        var cache = Cache(4);
        var blob = await cache.ImportAsync(Bytes(1));
        await Task.WhenAll(cache.PinAsync(blob.Sha256, "work"), Task.Run(async () =>
        {
            try { await Cache(4).ImportAsync(Bytes(2)); } catch (BsyncBlobCapacityException) { }
        }));
        Assert.ContainsSingle((await cache.GetEntryAsync(blob.Sha256)).Owners);
        if (await cache.SizeAsync(blob.Sha256) is not null)
            await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.ImportAsync(Bytes(3)));
    }

    [TestMethod]
    public async Task UnknownPartialAndLegacyObjectsConsumeCapacityWithoutBeingDeleted()
    {
        var raw = new BsyncFileBlobCache(Path.Combine(_root, "bytes"));
        var orphan = new string('b', 64);
        await raw.AppendPartialAsync(orphan, new byte[5]);
        var cache = Cache(8);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.ImportAsync(Bytes(1)));
        Assert.AreEqual(5, await raw.PartialLengthAsync(orphan));
        await raw.DiscardPartialAsync(orphan);
        var legacy = await raw.ImportAsync(Bytes(2));
        await cache.ReconcileAsync();
        Assert.Contains("recovered/unknown", (await cache.GetEntryAsync(legacy.Sha256)).Owners);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.ImportAsync(Bytes(3, 8)));
        Assert.IsNotNull(await raw.SizeAsync(legacy.Sha256));
    }

    [TestMethod(DisplayName = "A cache of your own gets retired-content collection, overhead reservations and rotation through the interfaces")]
    public async Task CustomCacheIsPluggedInThroughInterfaces()
    {
        var custom = new CustomCache(new BsyncFileBlobCache(Path.Combine(_root, "custom")));
        BsyncManagedBlobCache Managed(long budget) => new(custom, _store, new BsyncFileBlobCacheLock(Path.Combine(_root, "locks")), budget, budget);

        await Managed(1024).ReconcileAsync();
        Assert.AreEqual(1, custom.Collections);
        var blob = await Managed(1024).ImportPinnedAsync(Bytes(1), "app/keep");
        Assert.AreEqual(2, custom.Collections, "Each reservation first reclaims retired content.");

        // Appending 4 bytes to an empty partial stores the 4 bytes plus the old part rewritten with its overhead (0 + 100).
        var hash = new string('c', 64);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => Managed(4 + 103).AppendPartialAsync(hash, new byte[4]));
        await Managed(4 + 104).AppendPartialAsync(hash, new byte[4]);
        Assert.AreEqual(4, (await Managed(4 + 104).GetEntryAsync(hash)).Bytes, "Measured again after the append.");
        await Managed(1024).DiscardPartialAsync(hash);

        // Rotation reserves both generations with their overhead: 2 * (4 + 100) for a 4-byte object.
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => Managed(207).RotateEncryptionAsync(blob.Sha256));
        Assert.AreEqual(0, custom.Rotations);
        await Managed(208).RotateEncryptionAsync(blob.Sha256);
        Assert.AreEqual(1, custom.Rotations);
        Assert.AreSequenceEqual(["app/keep"], (await Managed(208).GetEntryAsync(blob.Sha256)).Owners);

        // Without IBsyncBlobCacheRotation, rotation is refused.
        var plain = new BsyncManagedBlobCache(new BsyncFileBlobCache(Path.Combine(_root, "plain")), new BsyncInMemoryOrchestrationStore(), new BsyncFileBlobCacheLock(Path.Combine(_root, "plain-locks")), 1024, 1024);
        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => plain.RotateEncryptionAsync(blob.Sha256));
    }

    private sealed class CustomCache(BsyncFileBlobCache inner) : IBsyncBlobCache, IBsyncBlobCacheInventory, IBsyncRetiredContentCollector, IBsyncBlobStorageOverhead, IBsyncBlobCacheRotation
    {
        public int Collections;
        public int Rotations;
        public Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default) => inner.SizeAsync(sha256, cancellationToken);
        public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) => inner.PartialLengthAsync(sha256, cancellationToken);
        public Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) => inner.AppendPartialAsync(sha256, bytes, cancellationToken);
        public Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.CompletePartialAsync(sha256, cancellationToken);
        public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.DiscardPartialAsync(sha256, cancellationToken);
        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => inner.OpenReadAsync(sha256, cancellationToken);
        public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => inner.ImportAsync(content, cancellationToken);
        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => inner.DeleteAsync(sha256, cancellationToken);
        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);
        public Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default) => inner.GetStoredBytesAsync(cancellationToken);
        public Task<long> CollectRetiredAsync(int limit = 128, CancellationToken cancellationToken = default) { Interlocked.Increment(ref Collections); return Task.FromResult(0L); }
        public long StoredBytes(long logicalBytes) => logicalBytes + 100;
        public Task RotateAsync(string sha256, CancellationToken cancellationToken = default) { Interlocked.Increment(ref Rotations); return Task.CompletedTask; }
    }
}
