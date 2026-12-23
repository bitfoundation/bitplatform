using System.Security.Cryptography;
using Bit.Bsync.Samples.Background.Native;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class BackgroundDownloadInboxTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bsync-download-inbox-" + Guid.NewGuid().ToString("N"));
    private readonly BsyncAccountScope _account = new("sample", "test", "alice");
    private readonly BsyncInMemoryOrchestrationStore _cacheStore = new();
    private static readonly byte[] Bytes = "Downloaded without a live UI instance"u8.ToArray();
    private static string Hash => Convert.ToHexStringLower(SHA256.HashData(Bytes));
    private BsyncBackgroundDownloadInbox Inbox(IBsyncOrchestrationStore store, long budget = 1024) => new(_account, store,
        new BsyncFileBlobCacheLock(Path.Combine(_root, "inbox-locks")), Path.Combine(_root, "spool"), budget);
    private BsyncManagedBlobCache Cache(long budget = 1024) => new(new BsyncFileBlobCache(Path.Combine(_root, "cache")), _cacheStore,
        new BsyncFileBlobCacheLock(Path.Combine(_root, "cache-locks")), budget, budget);
    private Task<IBsyncBackgroundDownloadScope?> Open(string key, CancellationToken ct)
    {
        Assert.AreEqual(_account.StorageKey, key);
        return Task.FromResult<IBsyncBackgroundDownloadScope?>(new Scope(_account, Cache()));
    }
    [TestInitialize]
    public Task InitializeAsync() { Directory.CreateDirectory(_root); return Task.CompletedTask; }
    [TestCleanup]
    public async Task DisposeAsync()
    {
        await BsyncSqliteStorePool.DeleteDatabaseAsync(Path.Combine(_root, "receipts.db"));
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }
    private async Task<string> Temporary(byte[]? bytes = null)
    {
        var path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".tmp");
        await File.WriteAllBytesAsync(path, bytes ?? Bytes);
        return path;
    }

    [TestMethod]
    public async Task RelaunchUsesDurableReceiptAndImportsOnceWithoutOriginalScope()
    {
        string id;
        await using (var store = await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(_root, "receipts.db"), _account))
        {
            var inbox = Inbox(store);
            id = await inbox.PrepareAsync(Hash, Bytes.Length, "package/one");
            var temporary = await Temporary();
            await inbox.AcceptAsync(id, temporary, 200);
            Assert.IsFalse(File.Exists(temporary));
        }
        await using var reopened = await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(_root, "receipts.db"), _account);
        var restarted = Inbox(reopened);
        Assert.AreEqual(id, Assert.ContainsSingle(await restarted.ListAsync()).Id);
        Assert.AreEqual(1, await restarted.DrainAsync(Open));
        Assert.AreEqual(0, await restarted.DrainAsync(Open));
        Assert.IsTrue((await restarted.GetAsync(id))!.Imported);
        Assert.IsFalse(restarted.HasStagedFile(id));
        Assert.AreSequenceEqual(["package/one"], (await Cache().GetEntryAsync(Hash)).Owners);
        // A duplicate callback delivered after completion cannot replace the verified bytes.
        var late = await Temporary(new byte[Bytes.Length]);
        await restarted.AcceptAsync(id, late, 200);
        Assert.IsTrue(File.Exists(late));
        Assert.IsFalse(restarted.HasStagedFile(id));
    }

    [TestMethod]
    public async Task LockedKeysWrongAccountAndCapacityFailureRetainDownload()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var inbox = Inbox(store);
        var id = await inbox.PrepareAsync(Hash, Bytes.Length, "attachment/one");
        await inbox.AcceptAsync(id, await Temporary(), 200);
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => inbox.DrainAsync((_, _) => throw new BsyncReplicaKeyUnavailableException(true)));
        Assert.AreEqual(0, await inbox.DrainAsync((_, _) => Task.FromResult<IBsyncBackgroundDownloadScope?>(null)));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => inbox.DrainAsync((_, _) => Task.FromResult<IBsyncBackgroundDownloadScope?>(new Scope(new("sample", "test", "bob"), Cache()))));
        // A cache too small for the download records it as too large, retained; a later drain imports it once the cache can.
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.DrainAsync((_, _) => Task.FromResult<IBsyncBackgroundDownloadScope?>(new Scope(_account, Cache(1)))));
        Assert.IsTrue(inbox.HasStagedFile(id));
        Assert.AreEqual(("too-large", false), ((await inbox.GetAsync(id))!.Failure, (await inbox.GetAsync(id))!.Imported));
        Assert.IsNull(await Cache().SizeAsync(Hash));
        Assert.AreEqual(1, await inbox.DrainAsync(Open));
        Assert.AreEqual((null, true), ((await inbox.GetAsync(id))!.Failure, (await inbox.GetAsync(id))!.Imported));
    }

    [TestMethod(DisplayName = "A download larger than the cache can hold, or one a full cache refuses, never stops the drain of the others")]
    public async Task CapacityRefusalsDoNotBlockLaterDownloads()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var inbox = Inbox(store);
        var large = RandomNumberGenerator.GetBytes(200);
        var big = await inbox.PrepareAsync(Convert.ToHexStringLower(SHA256.HashData(large)), large.Length, "package/big");
        var small = await inbox.PrepareAsync(Hash, Bytes.Length, "package/small");
        await inbox.AcceptAsync(big, await Temporary(large), 200);
        await inbox.AcceptAsync(small, await Temporary(), 200);
        Func<string, CancellationToken, Task<IBsyncBackgroundDownloadScope?>> Small(long budget) => (_, _) => Task.FromResult<IBsyncBackgroundDownloadScope?>(new Scope(_account, Cache(budget)));

        // Whichever is drained first, the 200-byte download is recorded as too large for the 64-byte cache and the other is imported.
        var error = await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.DrainAsync(Small(64)));
        StringAssert.Contains(error.Message, big);
        Assert.AreEqual("too-large", (await inbox.GetAsync(big))!.Failure);
        Assert.IsTrue((await inbox.GetAsync(small))!.Imported);
        Assert.AreEqual(0, await inbox.DrainAsync(Small(64)), "Reported once; retained while it still does not fit.");
        Assert.IsTrue(inbox.HasStagedFile(big));

        // A download that fits a cache full of protected content is retained without a failure, after the others drained:
        // 37 + 40 pinned bytes leave 23 of 100 for a 30-byte download.
        var pinned = RandomNumberGenerator.GetBytes(40);
        await Cache(100).ImportPinnedAsync(new MemoryStream(pinned), "app/keep");
        var other = RandomNumberGenerator.GetBytes(30);
        var waiting = await inbox.PrepareAsync(Convert.ToHexStringLower(SHA256.HashData(other)), other.Length, "package/waiting");
        await inbox.AcceptAsync(waiting, await Temporary(other), 200);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => inbox.DrainAsync(Small(100)));
        Assert.AreEqual((null, false), ((await inbox.GetAsync(waiting))!.Failure, (await inbox.GetAsync(waiting))!.Imported));
        Assert.IsTrue(inbox.HasStagedFile(waiting));

        // Once the cache can hold them, both are imported and the recorded failure is cleared.
        Assert.AreEqual(2, await inbox.DrainAsync(Open));
        Assert.AreEqual((null, true), ((await inbox.GetAsync(big))!.Failure, (await inbox.GetAsync(big))!.Imported));
        Assert.IsTrue((await inbox.GetAsync(waiting))!.Imported);
    }

    [TestMethod(DisplayName = "The OS download callback is accepted promptly while a drain imports slowly: the import runs outside the inbox's metadata lock")]
    public async Task AcceptDoesNotWaitForASlowImport()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var inbox = Inbox(store);
        var first = await inbox.PrepareAsync(Hash, Bytes.Length, "package/one");
        await inbox.AcceptAsync(first, await Temporary(), 200);
        var second = await inbox.PrepareAsync(Hash, Bytes.Length, "package/two");
        var slow = new Slow(new BsyncFileBlobCache(Path.Combine(_root, "cache")));
        Task<IBsyncBackgroundDownloadScope?> OpenSlow(string _, CancellationToken __) => Task.FromResult<IBsyncBackgroundDownloadScope?>(new Scope(_account,
            new BsyncManagedBlobCache(slow, _cacheStore, new BsyncFileBlobCacheLock(Path.Combine(_root, "cache-locks")), 1024, 1024)));

        var drain = inbox.DrainAsync(OpenSlow);
        await slow.Started.Task.WaitAsync(TimeSpan.FromSeconds(30));
        // A second drain waits on the receipt being imported instead of importing it twice.
        var concurrent = inbox.DrainAsync(OpenSlow);
        // iOS deletes its temporary file when the callback returns, so the callback cannot wait for the import.
        using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            await inbox.AcceptAsync(second, await Temporary(), 200, deadline.Token);
        Assert.IsTrue(inbox.HasStagedFile(second));
        Assert.IsFalse(drain.IsCompleted);

        slow.Gate.SetResult();
        var imported = await drain + await concurrent;
        imported += await inbox.DrainAsync(Open);
        Assert.AreEqual(2, imported);
        Assert.IsTrue((await inbox.GetAsync(first))!.Imported);
        Assert.IsTrue((await inbox.GetAsync(second))!.Imported);
        string[] owners = ["package/one", "package/two"];
        Assert.AreSequenceEqual(owners, (await Cache().GetEntryAsync(Hash)).Owners.Order(StringComparer.Ordinal).ToArray());
    }

    [TestMethod]
    public async Task BadStatusLengthAndHashNeverBecomeCompleteAndRequireExplicitRepair()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var inbox = Inbox(store);
        var id = await inbox.PrepareAsync(Hash, Bytes.Length, "package/one");
        var denied = await Temporary(); var shortFile = await Temporary([1]);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.AcceptAsync(id, denied, 403));
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.AcceptAsync(id, shortFile, 200));
        await inbox.AcceptAsync(id, await Temporary(new byte[Bytes.Length]), 200);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.DrainAsync(Open));
        Assert.IsNull(await Cache().SizeAsync(Hash));
        Assert.IsTrue(inbox.HasStagedFile(id));
        await inbox.ForgetAsync(id);
        Assert.IsNull(await inbox.GetAsync(id));
        Assert.IsFalse(inbox.HasStagedFile(id));
        var late = await Temporary();
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.AcceptAsync(id, late, 200));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => inbox.GetAsync("../outside"));
    }

    [TestMethod(DisplayName = "A corrupt spool file is recorded on its receipt and skipped; it never blocks the other downloads")]
    public async Task CorruptSpoolFileDoesNotBlockLaterDownloads()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var inbox = Inbox(store);
        var ids = new[] { await inbox.PrepareAsync(Hash, Bytes.Length, "package/one"), await inbox.PrepareAsync(Hash, Bytes.Length, "package/two") }
            .Order(StringComparer.Ordinal).ToArray();
        // The first download drained is corrupt; the one after it is sound.
        await inbox.AcceptAsync(ids[0], await Temporary(new byte[Bytes.Length]), 200);
        await inbox.AcceptAsync(ids[1], await Temporary(), 200);

        var error = await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.DrainAsync(Open));
        StringAssert.Contains(error.Message, ids[0]);
        Assert.IsTrue((await inbox.GetAsync(ids[1]))!.Imported, "The sound download was imported despite the corrupt one before it.");
        var failed = (await inbox.GetAsync(ids[0]))!;
        Assert.AreEqual(("verification-failed", false), (failed.Failure, failed.Imported));
        Assert.IsTrue(inbox.HasStagedFile(ids[0]), "The spool is retained for explicit repair.");

        // Later drains skip the recorded failure instead of stopping at it again.
        Assert.AreEqual(0, await inbox.DrainAsync(Open));
        var id = await inbox.PrepareAsync(Hash, Bytes.Length, "package/three");
        await inbox.AcceptAsync(id, await Temporary(), 200);
        Assert.AreEqual(1, await inbox.DrainAsync(Open));
        string[] owners = ["package/three", (await inbox.GetAsync(ids[1]))!.PinOwner];
        Assert.AreSequenceEqual(owners.Order(StringComparer.Ordinal).ToArray(), (await Cache().GetEntryAsync(Hash)).Owners.Order(StringComparer.Ordinal).ToArray());
    }

    [TestMethod(DisplayName = "A receipt the inbox can no longer read (budget lowered by an update) is left out, still charged by its spool, reported by one drain, and forgettable")]
    public async Task UnreadableReceiptDoesNotBlockTheInbox()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var big = await Inbox(store).PrepareAsync(Hash, 500, "package/big");
        await File.WriteAllBytesAsync(Path.Combine(_root, "spool", big + ".download"), new byte[100]);

        // An update lowered the budget below the prepared size: the receipt no longer decodes.
        var inbox = Inbox(store, 400);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.GetAsync(big));
        Assert.IsEmpty(await inbox.ListAsync());
        var id = await inbox.PrepareAsync(Hash, Bytes.Length, "package/one");
        Assert.AreEqual(id, Assert.ContainsSingle(await inbox.ListAsync()).Id);
        // The unreadable receipt reserves nothing, but its spool file is charged: 400 - 37 - 100 = 263 bytes remain.
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => inbox.PrepareAsync(Hash, 400 - Bytes.Length - 100 + 1, "package/two"));
        await inbox.AcceptAsync(id, await Temporary(), 200);

        var error = await Assert.ThrowsExactlyAsync<InvalidDataException>(() => inbox.DrainAsync(Open));
        StringAssert.Contains(error.Message, big);
        Assert.IsTrue((await inbox.GetAsync(id))!.Imported, "The readable download was imported despite the unreadable one.");
        Assert.AreEqual(0, await inbox.DrainAsync(Open), "A later drain does not report the same receipt again.");
        Assert.AreEqual(0, await Inbox(store, 400).DrainAsync(Open), "Nor does a drain of a new inbox instance.");

        await inbox.ForgetAsync(big);
        Assert.IsNull(await inbox.GetAsync(big));
        Assert.IsFalse(File.Exists(Path.Combine(_root, "spool", big + ".download")));
        Assert.AreSequenceEqual(["native-download/v1/" + id], (await store.ReadPageAsync("native-download/", null, 10)).Select(r => r.Key));
        await inbox.ForgetAsync(big);
    }

    [TestMethod]
    public async Task ReservationsAndUnknownFilesConsumeBoundedCapacity()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var inbox = Inbox(store, Bytes.Length);
        var id = await inbox.PrepareAsync(Hash, Bytes.Length, "package/one");
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => inbox.PrepareAsync(Hash, 1, "package/two"));
        await inbox.ForgetAsync(id);
        await File.WriteAllBytesAsync(Path.Combine(_root, "spool", "unknown"), Bytes);
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => inbox.PrepareAsync(Hash, 1, "package/two"));
        Assert.IsTrue(File.Exists(Path.Combine(_root, "spool", "unknown")));
    }

    [TestMethod]
    public async Task CrashAfterImportBeforeReceiptCommitReplaysWithTheSamePin()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var crash = new FailCommit(store);
        var inbox = Inbox(crash);
        var id = await inbox.PrepareAsync(Hash, Bytes.Length, "package/one");
        await inbox.AcceptAsync(id, await Temporary(), 200);
        crash.Fail = true;
        await Assert.ThrowsExactlyAsync<IOException>(() => inbox.DrainAsync(Open));
        Assert.AreEqual(Bytes.Length, await Cache().SizeAsync(Hash));
        Assert.IsTrue(inbox.HasStagedFile(id));
        Assert.IsFalse((await inbox.GetAsync(id))!.Imported);
        Assert.AreEqual(1, await Inbox(store).DrainAsync(Open));
        Assert.AreSequenceEqual(["package/one"], (await Cache().GetEntryAsync(Hash)).Owners);
    }

    private sealed class Scope(BsyncAccountScope account, BsyncManagedBlobCache cache) : IBsyncBackgroundDownloadScope
    {
        public BsyncAccountScope Account => account;
        public BsyncManagedBlobCache Cache => cache;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
    /// <summary>Holds the first append of an import until <see cref="Gate"/> opens.</summary>
    private sealed class Slow(BsyncFileBlobCache inner) : IBsyncBlobCache, IBsyncBlobCacheInventory
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default) => inner.SizeAsync(sha256, cancellationToken);
        public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) => inner.PartialLengthAsync(sha256, cancellationToken);
        public async Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Gate.Task.WaitAsync(cancellationToken);
            await inner.AppendPartialAsync(sha256, bytes, cancellationToken);
        }
        public Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.CompletePartialAsync(sha256, cancellationToken);
        public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default) => inner.DiscardPartialAsync(sha256, cancellationToken);
        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => inner.OpenReadAsync(sha256, cancellationToken);
        public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => inner.ImportAsync(content, cancellationToken);
        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => inner.DeleteAsync(sha256, cancellationToken);
        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);
        public Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default) => inner.GetStoredBytesAsync(cancellationToken);
    }
    private sealed class FailCommit(IBsyncOrchestrationStore inner) : IBsyncOrchestrationStore
    {
        public bool Fail { get; set; }
        public Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken ct = default) => inner.ReadAsync(key, ct);
        public Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken ct = default) => inner.ReadPageAsync(prefix, afterKey, limit, ct);
        public Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default) =>
            Fail ? throw new IOException("Injected receipt commit failure after cache import.") : inner.TryWriteAsync(mutations, fence, cancellationToken);
        public Task DeleteAllAsync(CancellationToken ct = default) => inner.DeleteAllAsync(ct);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
