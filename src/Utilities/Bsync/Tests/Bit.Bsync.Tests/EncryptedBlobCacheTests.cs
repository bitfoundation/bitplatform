using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.Bsync.Tests.TestSupport;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class EncryptedBlobCacheTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bsync-encrypted-blobs-" + Guid.NewGuid().ToString("N"));
    private readonly BsyncAccountScope _account = new("tests", "local", "account");
    private readonly Keys _keys = new();
    private readonly BsyncInMemoryOrchestrationStore _metadata = new();
    private BsyncFileBlobCache Backing => new(Path.Combine(_root, "ciphertext"));
    private BsyncEncryptedBlobCache Cache(IBsyncOrchestrationStore? metadata = null, int version = 1, BsyncBlobEncryption? encryption = null, int maximum = 16 * 1024 * 1024) =>
        new(Backing, metadata ?? _metadata, new BsyncFileBlobCacheLock(Path.Combine(_root, "locks")), _keys, new(_account, "blobs", version), encryption ?? new BsyncPlatformBlobEncryption(), maximum);
    [TestInitialize]
    public Task InitializeAsync() => Task.CompletedTask;
    [TestCleanup]
    public async Task DisposeAsync()
    {
        if (!Directory.Exists(_root)) return;
        await BsyncSqliteStorePool.DeleteDatabaseAsync(Path.Combine(_root, "metadata.db"));
        Directory.Delete(_root, true);
    }
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static byte[] Content => Encoding.UTF8.GetBytes("Private offline attachment with a stable plaintext identity.");

    [TestMethod]
    public async Task ManagedRotationKeepsLifetimeReservationWithoutHoldingMetadataDuringCrypto()
    {
        var blob = await Cache().ImportAsync(new MemoryStream(Content));
        var crypto = new InspectEncryption();
        var managed = new BsyncManagedBlobCache(Cache(version: 2, encryption: crypto), _metadata,
            new BsyncFileBlobCacheLock(Path.Combine(_root, "managed-locks")), 10000, 10000);
        await managed.PinAsync(blob.Sha256, "app/draft");
        var calls = 0;
        crypto.Inspect = async ct =>
        {
            var entry = await managed.GetEntryAsync(blob.Sha256, ct);
            Assert.Contains("app/draft", entry.Owners);
            Assert.Contains(owner => owner.StartsWith("reader-v2/", StringComparison.Ordinal), entry.Owners);
            Assert.IsTrue(entry.Bytes >= 2 * Content.Length + 56);
            calls++;
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await managed.RotateEncryptionAsync(blob.Sha256, timeout.Token);
        Assert.AreEqual(1, calls);
        Assert.AreSequenceEqual(["app/draft"], (await managed.GetEntryAsync(blob.Sha256)).Owners);
    }

    private sealed class InspectEncryption : BsyncBlobEncryption
    {
        public Func<CancellationToken, Task>? Inspect;
        private readonly BsyncPlatformBlobEncryption _inner = new();
        public override async ValueTask<byte[]> SealAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> plaintext, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default)
        {
            if (Inspect is not null) await Inspect(cancellationToken);
            return await _inner.SealAsync(key, plaintext, associatedData, cancellationToken);
        }
        public override ValueTask<byte[]> OpenAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> envelope, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default) => _inner.OpenAsync(key, envelope, associatedData, cancellationToken);
    }

    [TestMethod]
    public async Task AutomaticPreparationDefersLockedKeysAndNeverOverwritesWrongKeyCiphertext()
    {
        var encrypted = Cache();
        var blob = await encrypted.ImportAsync(new MemoryStream(Content));
        var locks = new BsyncFileBlobCacheLock(Path.Combine(_root, "managed-locks"));
        var managed = new BsyncManagedBlobCache(encrypted, _metadata, locks, 4096, 4096);
        using var http = new HttpClient(new NoRepairNetwork()) { BaseAddress = new("https://repair.test/") };
        var transfers = new BsyncBlobTransferManager(_metadata, managed, new(http));
        var packages = new BsyncOfflinePackageManager(_metadata, managed, transfers, locks, (_, _) => Task.FromResult(true));
        await packages.StageAsync(new(1, "manual", "one", null, [new("file", blob.Sha256, blob.Size, true, [])]));
        await packages.PrepareAsync("manual", TimeSpan.FromSeconds(5));
        var before = await _metadata.ReadAsync("encrypted-blob/v1/" + blob.Sha256);
        _keys.Locked = true;
        Assert.AreEqual(BsyncBlobVerificationResult.KeyLocked, await BsyncBlobVerification.VerifyAsync(managed, blob.Sha256, blob.Size));
        Assert.AreEqual(BsyncOfflinePackageReadiness.Incomplete, (await packages.PrepareAsync("manual", TimeSpan.FromSeconds(5))).Readiness);
        Assert.AreEqual(BsyncBlobRepairState.Deferred, (await transfers.GetRepairAsync(blob.Sha256))!.State);
        _keys.Locked = false; _keys.Wrong = true;
        await transfers.SetStateAsync(blob.Sha256, BsyncBlobTransferDirection.Download, BsyncBlobTransferState.Queued);
        Assert.AreEqual(BsyncBlobVerificationResult.AuthenticationFailed, await BsyncBlobVerification.VerifyAsync(managed, blob.Sha256, blob.Size));
        await packages.PrepareAsync("manual", TimeSpan.FromSeconds(5));
        Assert.AreEqual(BsyncBlobRepairState.RecoveryRequired, (await transfers.GetRepairAsync(blob.Sha256))!.State);
        Assert.AreEqual(before, await _metadata.ReadAsync(before!.Key));
        _keys.Wrong = false;
        Assert.AreEqual(BsyncBlobVerificationResult.Verified, await BsyncBlobVerification.VerifyAsync(managed, blob.Sha256, blob.Size));
    }

    private sealed class NoRepairNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new Exception("Unreadable encrypted content must never trigger replacement.");
    }

    [TestMethod]
    public async Task PartialRestartCompleteAndSeekNeverPersistPlaintext()
    {
        var bytes = Content; var hash = Hash(bytes);
        var cache = Cache();
        await cache.AppendPartialAsync(hash, bytes.AsMemory(0, 13));
        cache = Cache();
        Assert.AreEqual(13, await cache.PartialLengthAsync(hash));
        Assert.IsNull(await cache.SizeAsync(hash));
        await cache.AppendPartialAsync(hash, bytes.AsMemory(13));
        Assert.IsTrue(await cache.CompletePartialAsync(hash));
        Assert.AreEqual(bytes.Length, await Cache().SizeAsync(hash));
        await using var stream = await cache.OpenReadAsync(hash);
        stream!.Seek(8, SeekOrigin.Begin);
        var range = new byte[12]; await stream.ReadExactlyAsync(range);
        Assert.AreSequenceEqual(bytes[8..20], range);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(_root, "ciphertext"), "*", SearchOption.AllDirectories))
            Assert.DoesNotContain("Private offline", Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path)));
        Assert.AreEqual(0, await cache.ReconcileAsync());
        Assert.AreEqual(bytes.Length + 28, await cache.GetStoredBytesAsync());
    }

    [TestMethod]
    public async Task WrongKeyLockedKeyAndTamperingNeverEraseOrReplaceCiphertext()
    {
        var cache = Cache(); var blob = await cache.ImportAsync(new MemoryStream(Content));
        var before = await _metadata.ReadAsync("encrypted-blob/v1/" + blob.Sha256);
        _keys.Wrong = true;
        await Assert.ThrowsAsync<CryptographicException>(() => cache.OpenReadAsync(blob.Sha256));
        await Assert.ThrowsAsync<CryptographicException>(() => cache.ImportAsync(new MemoryStream(Content)));
        Assert.AreEqual(before, await _metadata.ReadAsync(before!.Key));
        _keys.Wrong = false; _keys.Locked = true;
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => cache.SizeAsync(blob.Sha256));
        _keys.Locked = false;
        var cipher = Assert.ContainsSingle(await Backing.ListAsync());
        var path = Path.Combine(_root, "ciphertext", "objects", cipher[..2], cipher);
        var original = await File.ReadAllBytesAsync(path);
        var corrupt = original.ToArray(); corrupt[14] ^= 1; await File.WriteAllBytesAsync(path, corrupt);
        await Assert.ThrowsAsync<CryptographicException>(() => cache.OpenReadAsync(blob.Sha256));
        await Assert.ThrowsAsync<CryptographicException>(() => cache.RotateAsync(blob.Sha256));
        await Assert.ThrowsAsync<CryptographicException>(() => cache.ReconcileAsync());
        Assert.AreSequenceEqual(corrupt, await File.ReadAllBytesAsync(path));
        await File.WriteAllBytesAsync(path, original[..^1]);
        await Assert.ThrowsAsync<CryptographicException>(() => cache.OpenReadAsync(blob.Sha256));
        Assert.AreEqual(before, await _metadata.ReadAsync(before.Key));
    }

    [TestMethod]
    public async Task AuthenticatedLengthModeIdentityAndAccountPreventMetadataSubstitution()
    {
        var cache = Cache(); var hash = Hash(Content);
        await cache.AppendPartialAsync(hash, Content);
        var record = (await _metadata.ReadAsync("encrypted-blob/v1/" + hash))!;
        var state = System.Text.Json.JsonSerializer.Deserialize(record.Payload, BsyncEncryptedBlobJson.Default.BsyncEncryptedBlobState)!;
        await _metadata.TryWriteAsync([new(record.Key, record.Revision, System.Text.Json.JsonSerializer.Serialize(state with { Complete = state.Partial, Partial = null }, BsyncEncryptedBlobJson.Default.BsyncEncryptedBlobState))]);
        await Assert.ThrowsAsync<CryptographicException>(() => cache.OpenReadAsync(hash));
        var otherAccount = new BsyncEncryptedBlobCache(Backing, _metadata, new BsyncFileBlobCacheLock(Path.Combine(_root, "locks")), _keys, new(new("tests", "local", "other"), "blobs", 1), new BsyncPlatformBlobEncryption());
        await Assert.ThrowsAsync<CryptographicException>(() => otherAccount.OpenReadAsync(hash));
    }

    [TestMethod]
    public async Task RotationFailureKeepsBothOldReferencesThenRetryCommitsBoth()
    {
        var cache = Cache(); var blob = await cache.ImportAsync(new MemoryStream(Content));
        await cache.AppendPartialAsync(blob.Sha256, Content.AsMemory(0, 8));
        var record = await _metadata.ReadAsync("encrypted-blob/v1/" + blob.Sha256);
        var failed = Cache(version: 2, encryption: new FailSecondSeal());
        await Assert.ThrowsExactlyAsync<IOException>(() => failed.RotateAsync(blob.Sha256));
        Assert.AreEqual(record, await _metadata.ReadAsync(record!.Key));
        Assert.AreEqual(8, await cache.PartialLengthAsync(blob.Sha256));
        Assert.AreEqual(Content.Length, await cache.SizeAsync(blob.Sha256));
        Assert.AreEqual(1, await cache.ReconcileAsync());
        await Cache(version: 2).RotateAsync(blob.Sha256);
        _keys.MinimumVersion = 2;
        cache = Cache(version: 2);
        Assert.AreEqual(8, await cache.PartialLengthAsync(blob.Sha256));
        await using var stream = await cache.OpenReadAsync(blob.Sha256);
        Assert.AreSequenceEqual(Content, await ReadAll(stream!));
        Assert.AreEqual(0, await cache.ReconcileAsync());
    }

    [TestMethod]
    public async Task SqliteRestartPreservesEncryptedPendingUploadMigrationAndUnknownBackingObjects()
    {
        Directory.CreateDirectory(_root);
        var legacy = new BsyncFileBlobCache(Path.Combine(_root, "legacy"));
        var blob = await legacy.ImportAsync(new MemoryStream(Content));
        var unknown = await Backing.ImportAsync(new MemoryStream([1, 2, 3]));
        var database = Path.Combine(_root, "metadata.db");
        await using (var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(database, _account))
        {
            var cache = Cache(metadata);
            await cache.MigrateAsync(legacy, blob.Sha256);
            await cache.MigrateAsync(legacy, blob.Sha256); // repeated after an uncertain response
        }
        await using (var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(database, _account))
        {
            var cache = Cache(metadata);
            Assert.AreEqual(blob.Size, await cache.SizeAsync(blob.Sha256));
            Assert.AreEqual(blob.Size, await legacy.SizeAsync(blob.Sha256));
            Assert.AreEqual(0, await cache.ReconcileAsync());
            Assert.AreEqual(3, await Backing.SizeAsync(unknown.Sha256));
        }
    }

    [TestMethod]
    public async Task BoundsAndHashMismatchLeavePriorCompleteUsable()
    {
        var cache = Cache(maximum: 64); var blob = await cache.ImportAsync(new MemoryStream(Content));
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.ImportAsync(new MemoryStream(new byte[65])));
        await cache.AppendPartialAsync(blob.Sha256, new byte[64]);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => cache.AppendPartialAsync(blob.Sha256, new byte[1]));
        Assert.AreEqual(64, await cache.PartialLengthAsync(blob.Sha256));
        Assert.IsFalse(await cache.CompletePartialAsync(blob.Sha256));
        Assert.AreEqual(0, await cache.PartialLengthAsync(blob.Sha256));
        Assert.AreEqual(Content.Length, await cache.SizeAsync(blob.Sha256));
    }

    [TestMethod]
    public async Task ManagedBudgetCountsEncryptionAndReplacementBeforeWriting()
    {
        var encrypted = Cache(); var locks = new BsyncFileBlobCacheLock(Path.Combine(_root, "locks"));
        var managed = new BsyncManagedBlobCache(encrypted, _metadata, locks, 35, 35);
        var blob = await managed.ImportPinnedAsync(new MemoryStream(new byte[4]), "pending/upload");
        Assert.AreEqual(32, await encrypted.GetStoredBytesAsync());
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => managed.AppendPartialAsync(blob.Sha256, new byte[1]));
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => managed.RotateEncryptionAsync(blob.Sha256));
        Assert.AreEqual(32, await encrypted.GetStoredBytesAsync());
        Assert.AreEqual(4, await managed.SizeAsync(blob.Sha256));
        Assert.Contains("pending/upload", (await managed.GetEntryAsync(blob.Sha256)).Owners);
        var roomy = new BsyncManagedBlobCache(Cache(version: 2), _metadata, locks, 128, 128);
        await roomy.RotateEncryptionAsync(blob.Sha256);
        _keys.MinimumVersion = 2;
        Assert.AreEqual(4, await roomy.SizeAsync(blob.Sha256));
        Assert.AreEqual(32, await encrypted.GetStoredBytesAsync());
    }

    [TestMethod(DisplayName = "Content over the encrypted cache's size limit is refused as capacity before the managed cache reserves (and evicts) anything")]
    public async Task OversizedImportIsRefusedBeforeEviction()
    {
        var encrypted = Cache(maximum: 100);
        var managed = new BsyncManagedBlobCache(encrypted, _metadata, new BsyncFileBlobCacheLock(Path.Combine(_root, "managed-locks")), 200, 200);
        var kept = await managed.ImportAsync(new MemoryStream(new byte[50])); // unpinned: evictable
        Assert.AreEqual(78, await encrypted.GetStoredBytesAsync());

        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => managed.ImportAsync(new MemoryStream(new byte[150])));

        Assert.AreEqual(50, await managed.SizeAsync(kept.Sha256), "Nothing was evicted for content that can never fit.");
        Assert.AreEqual(78, await encrypted.GetStoredBytesAsync());
    }

    [TestMethod(DisplayName = "The encrypted cache refuses content over its size limit as capacity, seekable or not")]
    public async Task OversizedEncryptedImportIsCapacity()
    {
        var encrypted = Cache(maximum: 100);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => encrypted.ImportAsync(new MemoryStream(new byte[101])));
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => encrypted.ImportAsync(new UnseekableStream(new byte[101])));
        Assert.AreEqual(100, (await encrypted.ImportAsync(new UnseekableStream(new byte[100]))).Size);
    }

    private sealed class UnseekableStream(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public override bool CanSeek => false;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ProcessDeathAtRotationCommitKeepsExactlyOneUsableGeneration(bool afterCommit)
    {
        Directory.CreateDirectory(_root);
        var database = Path.Combine(_root, "metadata.db");
        var start = new System.Diagnostics.ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), "encrypted-rotation", database, afterCommit ? "after" : "before" }) start.ArgumentList.Add(argument);
        using var process = System.Diagnostics.Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null) Assert.Fail("Crash host exited: " + await process.StandardError.ReadToEndAsync(timeout.Token));
            Assert.AreEqual("rotation-boundary", line);
            await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token, database);
            await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(database, _account);
            var hash = Hash([1, 2, 3, 4]);
            var record = (await metadata.ReadAsync("encrypted-blob/v1/" + hash))!;
            var state = System.Text.Json.JsonSerializer.Deserialize(record.Payload, BsyncEncryptedBlobJson.Default.BsyncEncryptedBlobState)!;
            Assert.AreEqual(afterCommit ? 2 : 1, state.Complete!.KeyVersion);
            Assert.AreEqual(state.Complete.KeyVersion, state.Partial!.KeyVersion);
            var cache = Cache(metadata, version: 2);
            Assert.AreEqual(4, await cache.SizeAsync(hash, timeout.Token));
            Assert.AreEqual(2, await cache.PartialLengthAsync(hash, timeout.Token));
            Assert.AreEqual(2, await cache.ReconcileAsync(timeout.Token));
            await cache.RotateAsync(hash, timeout.Token);
            _keys.MinimumVersion = 2;
            Assert.AreEqual(4, await cache.SizeAsync(hash, timeout.Token));
        }
        finally { if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); } }
    }

    [TestMethod]
    public async Task NativeAeadRejectsReorderedCiphertextAndFreshNonceChangesEveryEnvelope()
    {
        var encryption = new BsyncPlatformBlobEncryption(); var key = new byte[32]; var content = new byte[64];
        RandomNumberGenerator.Fill(content);
        var one = await encryption.SealAsync(key, content, new byte[] { 1 });
        var two = await encryption.SealAsync(key, content, new byte[] { 1 });
        Assert.AreNotSequenceEqual(one[..12], two[..12]);
        Assert.AreSequenceEqual(content, await encryption.OpenAsync(key, one, new byte[] { 1 }));
        (one[13], one[48]) = (one[48], one[13]);
        await Assert.ThrowsAsync<CryptographicException>(() => encryption.OpenAsync(key, one, new byte[] { 1 }).AsTask());
        await Assert.ThrowsAsync<CryptographicException>(() => encryption.OpenAsync(key, two, new byte[] { 2 }).AsTask());
    }

    [TestMethod(DisplayName = "A download over the memory limit ends its job as capacity-required before fetching a byte, and is not retried")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DownloadOverMemoryLimitFailsWithoutRetrying(bool managed)
    {
        var content = RandomNumberGenerator.GetBytes(100);
        IBsyncBlobCache cache = managed
            ? new BsyncManagedBlobCache(Cache(maximum: 64), _metadata, new BsyncFileBlobCacheLock(Path.Combine(_root, "managed-locks")), 10000, 10000)
            : Cache(maximum: 64);
        var handler = new ServingHandler(content);
        using var http = new HttpClient(handler) { BaseAddress = new("https://blobs.test/") };
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var transfers = new BsyncBlobTransferManager(new BsyncInMemoryOrchestrationStore(time), cache, new BsyncHttpBlobTransfer(http), new() { TimeProvider = time });
        await transfers.EnqueueAsync(Hash(content), content.Length, BsyncBlobTransferDirection.Download);

        await transfers.DrainAsync(TimeSpan.FromSeconds(10));
        time.Advance(TimeSpan.FromHours(1)); // past any retry delay
        await transfers.DrainAsync(TimeSpan.FromSeconds(10));

        var job = (await transfers.GetAsync(Hash(content), BsyncBlobTransferDirection.Download))!;
        Assert.AreEqual(BsyncBlobTransferState.Failed, job.State);
        Assert.AreEqual("capacity-required", job.ErrorCode);
        Assert.AreEqual(1, job.Attempts);
        Assert.AreEqual(0, handler.Requests);
        Assert.AreEqual(0, await cache.PartialLengthAsync(Hash(content)));
    }

    private sealed class ServingHandler(byte[] content) : HttpMessageHandler
    {
        public int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Requests);
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        }
    }

    private static async Task<byte[]> ReadAll(Stream stream) { using var output = new MemoryStream(); await stream.CopyToAsync(output); return output.ToArray(); }
    private sealed class Keys : IBsyncLocalKeyProvider
    {
        public bool Wrong, Locked; public int MinimumVersion = 1;
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Locked ? BsyncLocalKeyAccess.Locked(reference) : reference.Version < MinimumVersion ? BsyncLocalKeyAccess.Unavailable(reference) :
                BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)(Wrong ? 99 : reference.Version), 32).ToArray()));
    }
    private sealed class FailSecondSeal : BsyncBlobEncryption
    {
        private int _count; private readonly BsyncPlatformBlobEncryption _inner = new();
        public override ValueTask<byte[]> SealAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> plaintext, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default) =>
            ++_count == 2 ? throw new IOException("Interrupted rotation") : _inner.SealAsync(key, plaintext, associatedData, cancellationToken);
        public override ValueTask<byte[]> OpenAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> envelope, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default) =>
            _inner.OpenAsync(key, envelope, associatedData, cancellationToken);
    }
}
