using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.Bsync.Tests.TestSupport;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed partial class ChunkedEncryptedBlobCacheTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bsync-chunked-" + Guid.NewGuid().ToString("N"));
    private readonly BsyncInMemoryOrchestrationStore _metadata = new();
    private readonly Keys _keys = new();
    private static readonly BsyncAccountScope Account = new("tests", "local", "chunks");
    private BsyncFileBlobCache Backing => new(Path.Combine(_root, "chunks"));
    private BsyncChunkedEncryptedBlobCache Cache(int version = 1, IBsyncBlobChunkStore? chunks = null, long budget = long.MaxValue) =>
        new(chunks ?? new BsyncBlobCacheChunkStore(Backing), _metadata, new BsyncFileBlobCacheLock(Path.Combine(_root, "operations")),
            new BsyncFileAccountResourceLock(Path.Combine(_root, "lifetimes")), _keys, new(Account, "files", version), new BsyncPlatformBlobEncryption(), hardBudgetBytes: budget);
    public void Dispose() => TestDirectory.Delete(_root);
    private sealed class Keys : IBsyncLocalKeyProvider
    {
        public bool Locked { get; set; }
        public bool Wrong { get; set; }
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Locked ? BsyncLocalKeyAccess.Locked(reference) : BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)(reference.Version + (Wrong ? 1 : 0)), 32).ToArray()));
    }
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static async Task AssertBytes(IBsyncBlobCache cache, string hash, byte[] bytes)
    {
        await using var read = (await cache.OpenReadAsync(hash))!;
        var actual = new byte[bytes.Length]; await read.ReadExactlyAsync(actual); Assert.AreSequenceEqual(bytes, actual);
    }

    [TestMethod]
    public async Task IndependentNodeFormatVectorOpensAndRejectsReorderedManifest()
    {
        await Bit.Bsync.Tests.Fixtures.ChunkedFormatVector.RunAsync(Backing, _metadata, new BsyncFileBlobCacheLock(Path.Combine(_root, "operations")),
            new BsyncFileAccountResourceLock(Path.Combine(_root, "lifetimes")), new BsyncPlatformBlobEncryption());
    }

    [TestMethod]
    public async Task PartialTailSurvivesRestartAndRangesReadOnlyIntersectingChunks()
    {
        var bytes = RandomNumberGenerator.GetBytes(2 * 1048576 + 123);
        var hash = Hash(bytes); var cache = Cache();
        await cache.AppendPartialAsync(hash, bytes.AsMemory(0, 123));
        Assert.IsNull(await cache.OpenReadAsync(hash));
        cache = Cache(); Assert.AreEqual(123, await cache.PartialLengthAsync(hash));
        await cache.AppendPartialAsync(hash, bytes.AsMemory(123, 1048576));
        await Cache().AppendPartialAsync(hash, bytes.AsMemory(1048576 + 123));
        Assert.IsTrue(await Cache().CompletePartialAsync(hash));
        var observed = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing));
        await using var read = (await Cache(chunks: observed).OpenReadAsync(hash))!;
        Assert.IsEmpty(observed.Reads);
        read.Seek(1048570, SeekOrigin.Begin);
        var range = new byte[20]; await read.ReadExactlyAsync(range);
        Assert.AreSequenceEqual(bytes.AsSpan(1048570, 20).ToArray(), range);
        Assert.AreEqual(2, observed.Reads.Count);
        await AssertBytes(Cache(), hash, bytes);
    }

    [TestMethod]
    public async Task RotationRetainsOldReaderUntilReleasedAndThenReclaimsOldCiphertext()
    {
        var bytes = RandomNumberGenerator.GetBytes(1048700);
        var cache = Cache(); var imported = await cache.ImportAsync(new MemoryStream(bytes));
        var originalBytes = await cache.GetStoredBytesAsync();
        var reader = (await cache.OpenReadAsync(imported.Sha256))!;
        await Cache(2).RotateAsync(imported.Sha256);
        Assert.IsTrue(await cache.GetStoredBytesAsync() > originalBytes);
        await Cache(2).CollectAsync();
        Assert.IsTrue(await cache.GetStoredBytesAsync() > originalBytes);
        var old = new byte[bytes.Length]; await reader.ReadExactlyAsync(old); Assert.AreSequenceEqual(bytes, old);
        await reader.DisposeAsync();
        await Cache(2).CollectAsync();
        Assert.AreEqual(originalBytes, await cache.GetStoredBytesAsync());
        await AssertBytes(Cache(2), imported.Sha256, bytes);
    }

    [TestMethod(DisplayName = "The managed cache rotates chunked content through IBsyncBlobCacheRotation, keeping pins")]
    public async Task ManagedRotationReEncryptsChunkedContent()
    {
        var bytes = RandomNumberGenerator.GetBytes(1048700);
        var imported = await Cache().ImportAsync(new MemoryStream(bytes));
        var originalBytes = await Cache().GetStoredBytesAsync();
        var managed = new BsyncManagedBlobCache(Cache(2), _metadata, new BsyncFileBlobCacheLock(Path.Combine(_root, "managed-locks")), 16_000_000, 16_000_000);
        await managed.PinAsync(imported.Sha256, "app/draft");

        await managed.RotateEncryptionAsync(imported.Sha256);

        Assert.IsGreaterThan(originalBytes, await Cache(2).GetStoredBytesAsync(), "The old generation waits for collection.");
        await Cache(2).CollectAsync();
        Assert.AreEqual(originalBytes, await Cache(2).GetStoredBytesAsync());
        await AssertBytes(managed, imported.Sha256, bytes);
        Assert.AreSequenceEqual(["app/draft"], (await managed.GetEntryAsync(imported.Sha256)).Owners);
    }

    [TestMethod(DisplayName = "A chunked reader disposed synchronously through the managed cache releases its pin and its generation")]
    public async Task SynchronouslyDisposedManagedReaderReleasesPinAndGeneration()
    {
        var bytes = RandomNumberGenerator.GetBytes(1048700);
        var imported = await Cache().ImportAsync(new MemoryStream(bytes));
        var originalBytes = await Cache().GetStoredBytesAsync();
        var managed = new BsyncManagedBlobCache(Cache(), _metadata, new BsyncFileBlobCacheLock(Path.Combine(_root, "managed-locks")), 16_000_000, 16_000_000);
        var reader = (await managed.OpenReadAsync(imported.Sha256))!;
        await Cache(2).RotateAsync(imported.Sha256);
        Assert.IsNotEmpty((await managed.GetEntryAsync(imported.Sha256)).Owners);

        reader.Dispose(); // as StreamContent or a plain using does

        // Released in the background: the reader's pin goes and the old generation can be collected.
        for (var attempt = 0; ; attempt++)
        {
            await Cache(2).CollectAsync();
            if ((await managed.GetEntryAsync(imported.Sha256)).Owners.Length == 0 && await Cache(2).GetStoredBytesAsync() == originalBytes) break;
            if (attempt == 200) Assert.Fail("The synchronously disposed reader kept its pin or its generation.");
            await Task.Delay(25);
        }
        await AssertBytes(Cache(2), imported.Sha256, bytes);
    }

    [TestMethod]
    [DataRow(0, 2097152)]
    [DataRow(123, 2097152)]
    [DataRow(1048576, 1048593)]
    [DataRow(1048576, 0)]
    public async Task AppendsPreserveCallerMemoryAcrossAlignedChunksAndPartialTails(int prefix, int appended)
    {
        var expected = RandomNumberGenerator.GetBytes(prefix + appended);
        var caller = expected.ToArray();
        var hash = Hash(expected);
        var cache = Cache();
        await cache.AppendPartialAsync(hash, caller.AsMemory(0, prefix));
        await cache.AppendPartialAsync(hash, caller.AsMemory(prefix));
        Assert.AreSequenceEqual(expected, caller);
        Assert.AreEqual(expected.Length, await cache.PartialLengthAsync(hash));
        Assert.IsTrue(await cache.CompletePartialAsync(hash));
        // The completed cache owns encrypted bytes independently of the caller's subsequent reuse.
        CryptographicOperations.ZeroMemory(caller);
        await AssertBytes(Cache(), hash, expected);
    }

    [TestMethod]
    public async Task EscapedEnvelopeCiphertextResumesRotatesAndRecoversWithLiteralBase64()
    {
        var bytes = Enumerable.Range(0, 1048593).Select(i => (byte)(i % 251)).ToArray();
        var hash = Hash(bytes);
        var key = "encrypted-blob/v2/" + hash;
        async Task EscapeCiphertext(string slot)
        {
            var record = (await _metadata.ReadAsync(key))!;
            var ciphertext = JsonNode.Parse(record.Payload)![slot]!["Ciphertext"]!.GetValue<string>();
            Assert.Contains("\"Ciphertext\":\"" + ciphertext + "\"", record.Payload);
            // Exercise old JSON escapes deterministically, including Base64 '+' when present.
            var escaped = string.Concat(ciphertext.Select(c => "\\u" + ((int)c).ToString("x4")));
            var payload = record.Payload.Replace("\"" + ciphertext + "\"", "\"" + escaped + "\"", StringComparison.Ordinal);
            Assert.AreNotEqual(record.Payload, payload);
            Assert.IsTrue(await _metadata.TryWriteAsync([new(key, record.Revision, payload)]));
        }
        await Cache().AppendPartialAsync(hash, bytes.AsMemory(0, 1048576));
        await EscapeCiphertext("Partial");
        await Cache().AppendPartialAsync(hash, bytes.AsMemory(1048576));
        Assert.IsTrue(await Cache().CompletePartialAsync(hash));
        await EscapeCiphertext("Complete");
        await AssertBytes(Cache(), hash, bytes);
        await Cache(2).RotateAsync(hash);
        await EscapeCiphertext("Complete");
        await Cache(2).RecoverAsync(hash, new MemoryStream(bytes));
        await AssertBytes(Cache(2), hash, bytes);
        // Recovery's atomic publication uses the same bounded envelope representation as normal saves.
        await EscapeCiphertext("Complete");
        await AssertBytes(Cache(2), hash, bytes);
    }

    [TestMethod]
    public async Task TamperAndWrongKeyPreserveOriginalUntilExplicitRecoveryQuarantinesIt()
    {
        var bytes = RandomNumberGenerator.GetBytes(1000);
        var cache = Cache(); var imported = await cache.ImportAsync(new MemoryStream(bytes));
        var before = (await _metadata.ReadAsync("encrypted-blob/v2/" + imported.Sha256))!;
        _keys.Locked = true;
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => cache.OpenReadAsync(imported.Sha256));
        _keys.Locked = false; _keys.Wrong = true;
        await Assert.ThrowsAsync<CryptographicException>(() => cache.ImportAsync(new MemoryStream(bytes)));
        Assert.AreEqual(before, await _metadata.ReadAsync(before.Key));
        _keys.Wrong = false;
        var physical = Assert.ContainsSingle(await Backing.ListAsync());
        var path = Path.Combine(Backing.Directory, "objects", physical[..2], physical);
        var damaged = await File.ReadAllBytesAsync(path); damaged[20] ^= 1; await File.WriteAllBytesAsync(path, damaged);
        await using (var read = (await cache.OpenReadAsync(imported.Sha256))!)
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() => read.ReadAsync(new byte[20]).AsTask());
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => cache.ImportAsync(new MemoryStream(bytes)));
        var protectedBytes = await cache.GetStoredBytesAsync();
        await cache.RecoverAsync(imported.Sha256, new MemoryStream(bytes));
        Assert.ContainsSingle(await _metadata.ReadPageAsync("encrypted-quarantine/v2/", null, 10));
        await cache.CollectAsync();
        Assert.IsTrue(await cache.GetStoredBytesAsync() >= protectedBytes);
        await AssertBytes(cache, imported.Sha256, bytes);
    }

    [TestMethod]
    public async Task QuarantineObservationIsPagedAndWorksWithLockedKeysWithoutReadingCiphertext()
    {
        var bytes = RandomNumberGenerator.GetBytes(1048600);
        var cache = Cache(); var imported = await cache.ImportAsync(new MemoryStream(bytes));
        await cache.RecoverAsync(imported.Sha256, new MemoryStream(bytes));
        _keys.Locked = true;
        var observed = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing)) { FailRead = true };
        cache = Cache(chunks: observed);
        long reserved = 0, quarantined = 0; int count = 0; string? cursor = null;
        do
        {
            var page = await cache.ObserveStoragePageAsync(cursor, 1);
            Assert.IsInRange(0, 1, page.ExaminedChunks);
            count += page.ExaminedChunks; reserved += page.ReservedBytes; quarantined += page.QuarantinedBytes;
            cursor = page.Continuation;
        } while (cursor is not null);
        Assert.AreEqual(4, count);
        Assert.AreEqual(2 * (bytes.Length + 56), reserved);
        Assert.AreEqual(bytes.Length + 56, quarantined);
        Assert.IsEmpty(observed.Reads);
        Assert.AreEqual(reserved, await cache.GetStoredBytesAsync());
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => cache.ObserveStoragePageAsync("another/namespace"));
        using var canceled = new CancellationTokenSource(); canceled.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => cache.ObserveStoragePageAsync(cancellationToken: canceled.Token));
    }

    [TestMethod]
    public async Task MalformedQuarantineInventoryIsPreservedAndNeverReportedAsZero()
    {
        var key = "encrypted-chunk/v2/" + new string('0', 32) + "/" + new string('a', 64);
        await _metadata.TryWriteAsync([new(key, null, "1048605")]);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => Cache().ObserveStoragePageAsync());
        Assert.AreEqual("1048605", (await _metadata.ReadAsync(key))!.Payload);
    }

    [TestMethod]
    public async Task ManifestSubstitutionAndCapacityRefusalDoNotReplaceReadableGeneration()
    {
        var bytes = RandomNumberGenerator.GetBytes(1000); var cache = Cache();
        var imported = await cache.ImportAsync(new MemoryStream(bytes));
        var record = (await _metadata.ReadAsync("encrypted-blob/v2/" + imported.Sha256))!;
        var other = Hash([1, 2, 3]);
        await _metadata.TryWriteAsync([new("encrypted-blob/v2/" + other, null, record.Payload)]);
        await Assert.ThrowsAsync<CryptographicException>(() => cache.OpenReadAsync(other));
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => Cache(2, budget: 1500).RotateAsync(imported.Sha256));
        await AssertBytes(cache, imported.Sha256, bytes);
    }

    [TestMethod]
    public async Task InterruptedRotationResumesCommittedChunksAndFailedReadCanSeekBack()
    {
        var bytes = RandomNumberGenerator.GetBytes(2 * 1048576 + 17);
        var cache = Cache(); var imported = await cache.ImportAsync(new MemoryStream(bytes));
        var observed = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing)) { FailOnWrite = 2 };
        await Assert.ThrowsExactlyAsync<IOException>(() => Cache(2, observed).RotateAsync(imported.Sha256));
        Assert.AreEqual(1048576, await Cache(2).PartialLengthAsync(imported.Sha256));
        var resumed = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing));
        await Cache(2, resumed).RotateAsync(imported.Sha256);
        Assert.AreEqual(2, resumed.Writes);
        await AssertBytes(Cache(2), imported.Sha256, bytes);
        await using var reader = (await Cache(2, resumed).OpenReadAsync(imported.Sha256))!;
        var first = new byte[32]; await reader.ReadExactlyAsync(first);
        resumed.FailRead = true; reader.Position = 1048576;
        await Assert.ThrowsExactlyAsync<IOException>(() => reader.ReadAsync(new byte[32]).AsTask());
        resumed.FailRead = false; reader.Position = 0;
        var retry = new byte[32]; await reader.ReadExactlyAsync(retry); Assert.AreSequenceEqual(first, retry);
    }

    [TestMethod]
    public async Task InterruptedChunkWriteIsDiscoverableAndDoesNotAdvancePartialProgress()
    {
        var bytes = RandomNumberGenerator.GetBytes(2000); var hash = Hash(bytes);
        var cache = Cache(); await cache.AppendPartialAsync(hash, bytes.AsMemory(0, 1000));
        var observed = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing)) { FailAfterWrite = true };
        await Assert.ThrowsExactlyAsync<IOException>(() => Cache(chunks: observed).AppendPartialAsync(hash, bytes.AsMemory(1000)));
        Assert.AreEqual(1000, await Cache().PartialLengthAsync(hash));
        await Cache().AppendPartialAsync(hash, bytes.AsMemory(1000));
        Assert.IsTrue(await Cache().CompletePartialAsync(hash));
        await AssertBytes(cache, hash, bytes);
        // Abandoned records remain inventoried, never invisible physical writes.
        Assert.IsTrue((await _metadata.ReadPageAsync("encrypted-chunk/v2/", null, 100)).Count >= 2);
        Assert.AreEqual(1, (await cache.ReconcileChunksAsync(hash, partial: false)).RemovedChunks);
        Assert.AreEqual(bytes.Length + 28, await cache.GetStoredBytesAsync());
    }

    [TestMethod]
    [DataRow(17)]
    [DataRow(256)]
    [DataRow(1024)]
    [TestCategory("LargeEncrypted")]
    public async Task LargeObjectsUseBoundedCiphertextChunksAndCorrectFullHash(int mebibytes)
    {
        var chunks = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing));
        var cache = Cache(chunks: chunks);
        using var source = new PatternStream((long)mebibytes * 1048576);
        var result = await cache.ImportAsync(source);
        Assert.AreEqual(source.Length, result.Size);
        Assert.IsInRange(28, 1048604, chunks.MaximumWrite);
        await using var read = (await Cache().OpenReadAsync(result.Sha256))!;
        Assert.AreEqual(result.Sha256, Convert.ToHexStringLower(await SHA256.HashDataAsync(read)));
        Assert.AreEqual(result.Size + 28L * mebibytes, await cache.GetStoredBytesAsync());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task UnlimitedWritesDoNotRescanPayloadsAndFiniteBudgetsStillRejectOverflow(bool finite)
    {
        var bytes = RandomNumberGenerator.GetBytes(2 * 1048576); var hash = Hash(bytes);
        var chunks = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing));
        var cache = Cache(chunks: chunks, budget: finite ? 1048576 + 28 : long.MaxValue);
        await cache.AppendPartialAsync(hash, bytes.AsMemory(0, 1048576));
        if (finite)
        {
            await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.AppendPartialAsync(hash, bytes.AsMemory(1048576)));
            Assert.AreEqual(1, chunks.Writes);
            Assert.AreEqual(1048576, await cache.PartialLengthAsync(hash));
            Assert.AreEqual(2, chunks.InventoryReads);
        }
        else
        {
            await cache.AppendPartialAsync(hash, bytes.AsMemory(1048576));
            Assert.IsTrue(await cache.CompletePartialAsync(hash));
            await AssertBytes(cache, hash, bytes);
            Assert.AreEqual(0, chunks.InventoryReads);
        }
    }

    private sealed class ObservedChunks(IBsyncBlobChunkStore inner) : IBsyncBlobChunkStore
    {
        public List<string> Reads { get; } = [];
        public int MaximumWrite { get; private set; }
        public int Writes { get; private set; }
        public int InventoryReads { get; private set; }
        public int FailOnWrite { get; init; }
        public bool FailRead { get; set; }
        public bool FailAfterWrite { get; init; }
        public async Task WriteAsync(string id, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
        { MaximumWrite = Math.Max(MaximumWrite, bytes.Length); Writes++; await inner.WriteAsync(id, bytes, cancellationToken); if (FailAfterWrite || Writes == FailOnWrite) throw new IOException("Crash after durable chunk before manifest publication."); }
        public Task<byte[]> ReadAsync(string id, int length, CancellationToken cancellationToken = default) { Reads.Add(id); if (FailRead) throw new IOException("Injected read failure."); return inner.ReadAsync(id, length, cancellationToken); }
        public Task DeleteAsync(string id, CancellationToken cancellationToken = default) => inner.DeleteAsync(id, cancellationToken);
        public Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default)
        { InventoryReads++; return inner.GetStoredBytesAsync(cancellationToken); }
    }
    private sealed class PatternStream(long length) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => length;
        public override long Position { get; set; }
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer)
        {
            var count = (int)Math.Min(buffer.Length, length - Position);
            for (var i = 0; i < count; i++) buffer[i] = (byte)((Position + i) % 251);
            Position += count; return count;
        }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) { cancellationToken.ThrowIfCancellationRequested(); return ValueTask.FromResult(Read(buffer.Span)); }
        public override long Seek(long offset, SeekOrigin origin) => Position = (origin switch { SeekOrigin.Begin => 0, SeekOrigin.Current => Position, SeekOrigin.End => Length, _ => throw new ArgumentOutOfRangeException(nameof(origin)) }) + offset;
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
