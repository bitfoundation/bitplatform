using System.Security.Cryptography;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>#16054: encrypting an account's browser attachments, changing their key and opening them, when something is in the way.</summary>
[TestClass]
public sealed class BrowserAttachmentEncryptionTests
{
    private const int MiB = 1024 * 1024;
    private static readonly byte[] Key = [.. Enumerable.Range(0, 32).Select(i => (byte)i)];
    private static readonly byte[] OtherKey = [.. Enumerable.Range(0, 32).Select(i => (byte)(i + 100))];

    private readonly FakeBrowserOrigin _origin = new();
    private readonly BsyncAccountScope _account = new("tests", "browser", "alice");
    private readonly InMemoryBlobTransport _server = new();

    private string PlainStore => $"bsync-blobs-{_account.StorageKey}";

    private Task<BsyncAttachments> PlainAsync(FakeBrowserTab? tab = null) => BsyncBrowserAttachments.OpenAsync(tab ?? new FakeBrowserTab(_origin), _account, _server);

    private Task<BsyncAttachments> SealedAsync(byte[]? key = null, FakeBrowserTab? tab = null) =>
        BsyncBrowserAttachments.OpenEncryptedAsync(tab ?? new FakeBrowserTab(_origin), _account, _server, key ?? Key);

    private Task RotateAsync() => BsyncBrowserAttachments.RotateKeyAsync(new FakeBrowserTab(_origin), _account, Key, OtherKey);

    private static async Task<BsyncBlobReference> ImportAsync(BsyncAttachments files, byte[] content) => await files.ImportAsync(new MemoryStream(content), "f", "f");

    private static async Task<byte[]?> ReadAsync(BsyncAttachments files, BsyncBlobReference file)
    {
        await using var stream = await files.OpenAsync(file);
        if (stream is null)
        {
            return null;
        }

        using var content = new MemoryStream();
        await stream.CopyToAsync(content);
        return content.ToArray();
    }

    [TestMethod(DisplayName = "#16054: a file too large to encrypt that the server has does not keep the account out; one that is nowhere else is refused before anything changes")]
    public async Task OnlyAnUnsentLargeFileRefusesEncryption()
    {
        var content = RandomNumberGenerator.GetBytes(BsyncBrowserAttachments.MaximumEncryptedFileBytes + 1);
        BsyncBlobReference large;
        await using (var plain = await PlainAsync())
        {
            large = await ImportAsync(plain, content);
        }

        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => SealedAsync());
        await using (var plain = await PlainAsync())
        {
            Assert.IsTrue(await plain.EnsureUploadedAsync([large]));
            await plain.ReleaseAsync([large]);
            _ = await plain.OpenAsync(large); // the tab closes while the file is read
            Assert.HasCount(2, (await plain.Cache.GetEntryAsync(large.Sha256)).Owners, "The finished upload and the reader still pin it.");
        }

        await using var files = await SealedAsync();
        Assert.IsFalse(await files.IsLocalAsync(large));
        await Assert.ThrowsExactlyAsync<BsyncBlobCapacityException>(() => files.EnsureLocalAsync(large));
    }

    [TestMethod(DisplayName = "#16054: a damaged file is left out when the files are encrypted, and downloaded again")]
    public async Task DamagedFileDoesNotStopEncryption()
    {
        BsyncBlobReference damaged, unsent;
        await using (var plain = await PlainAsync())
        {
            damaged = await ImportAsync(plain, [1, 2, 3]);
            Assert.IsTrue(await plain.EnsureUploadedAsync([damaged]));
            unsent = await ImportAsync(plain, [4, 5, 6]);
        }

        _origin.Blobs[PlainStore].Objects[damaged.Sha256] = [9, 9, 9];
        await using var files = await SealedAsync();
        Assert.AreSequenceEqual(new byte[] { 4, 5, 6 }, await ReadAsync(files, unsent));
        Assert.IsFalse(await files.IsLocalAsync(damaged));
        await files.EnsureLocalAsync(damaged);
        Assert.AreSequenceEqual(new byte[] { 1, 2, 3 }, await ReadAsync(files, damaged));
        Assert.IsEmpty(_origin.Blobs[PlainStore].Objects);
    }

    [TestMethod(DisplayName = "#16054: a build from before encrypted attachments cannot store files beside encrypted ones, until the account's are deleted")]
    public async Task OlderBuildIsKeptOut()
    {
        BsyncBlobReference file;
        await using (var plain = await PlainAsync())
        {
            file = await ImportAsync(plain, [1, 2, 3]);
        }

        // Such a build opens the plain store without a look at the lock or the state; this tab has it open all along.
        var older = await BsyncBrowserBlobStore.OpenAsync(new FakeBrowserTab(_origin), PlainStore);
        Assert.IsNotNull(await older.SizeAsync(file.Sha256));

        // The tab that encrypts the files closes once the store is retired, before any has moved.
        var closing = new FakeBrowserTab(_origin);
        closing.CloseAt = (method, _) => method == "commitPartialVerification";
        _ = SealedAsync(tab: closing);
        for (var i = 0; !closing.Closed; i++)
        {
            Assert.IsLessThan(1000, i);
            await Task.Delay(10);
        }

        lock (_origin.Gate)
        {
            _origin.Locks.Clear();
        }

        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => older.AppendPartialAsync("import-1", new byte[] { 9 }));
        var sealing = new FakeBrowserTab(_origin);
        await using (var files = await SealedAsync(tab: sealing))
        {
            Assert.AreSequenceEqual(new byte[] { 1, 2, 3 }, await ReadAsync(files, file));
        }

        await RotateAsync();
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => older.AppendPartialAsync("import-1", new byte[] { 9 }));
        await BsyncBrowserAttachments.DeleteAsync(new FakeBrowserTab(_origin), _account);

        // Another tab deleted them: the one that had encrypted them opens a plain store every tab can open.
        await using var again = await PlainAsync(sealing);
        var stored = await ImportAsync(again, [9]);
        Assert.AreSequenceEqual(new byte[] { 9 }, await ReadAsync(again, stored));
        Assert.IsNotNull(await older.SizeAsync(stored.Sha256));
    }

    [TestMethod(DisplayName = "#16054: files are encrypted with room for one more, and what an attempt without any room did is kept")]
    public async Task EncryptionNeedsRoomForOneFile()
    {
        var unsent = new List<BsyncBlobReference>();
        await using (var plain = await PlainAsync())
        {
            for (var i = 0; i < 5; i++)
            {
                unsent.Add(await ImportAsync(plain, RandomNumberGenerator.GetBytes(MiB)));
            }
        }

        _origin.BlobQuota = _origin.BlobBytes() + MiB / 2;
        Assert.AreEqual("quota", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => SealedAsync())).Reason);
        Assert.AreEqual("quota", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => SealedAsync())).Reason);

        _origin.BlobQuota = 5 * MiB + MiB + 1024;
        await using var files = await SealedAsync();
        foreach (var file in unsent)
        {
            Assert.IsTrue(await files.IsLocalAsync(file));
        }

        Assert.IsLessThan(5 * MiB + 1024, _origin.BlobBytes(), "Nothing of the refused attempts is left.");
    }

    [TestMethod(DisplayName = "#16054: without room, a file the server has is dropped instead of keeping the account out")]
    public async Task UploadedFilesMakeRoom()
    {
        BsyncBlobReference sent, unsent;
        await using (var plain = await PlainAsync())
        {
            sent = await ImportAsync(plain, RandomNumberGenerator.GetBytes(2 * MiB));
            Assert.IsTrue(await plain.EnsureUploadedAsync([sent]));
            await plain.ReleaseAsync([sent]);
            unsent = await ImportAsync(plain, RandomNumberGenerator.GetBytes(1000));
        }

        _origin.BlobQuota = _origin.BlobBytes() + 5000;
        await using var files = await SealedAsync();
        Assert.IsFalse(await files.IsLocalAsync(sent));
        Assert.IsTrue(await files.IsLocalAsync(unsent));
        _origin.BlobQuota = long.MaxValue;
        await files.EnsureLocalAsync(sent);
        Assert.IsTrue(await files.IsLocalAsync(sent));
    }

    [TestMethod(DisplayName = "#16054: a missing encrypted file does not stop a key change, and is downloaded again")]
    public async Task MissingFileDoesNotStopAKeyChange()
    {
        BsyncBlobReference missing, unsent;
        await using (var files = await SealedAsync())
        {
            missing = await ImportAsync(files, [1, 2, 3]);
            var stored = _origin.Blobs["encrypted-" + PlainStore].Objects.Keys.Single();
            Assert.IsTrue(await files.EnsureUploadedAsync([missing]));
            unsent = await ImportAsync(files, [4, 5, 6]);
            _origin.Blobs["encrypted-" + PlainStore].Objects.Remove(stored);
        }

        await RotateAsync();
        await RotateAsync();
        Assert.AreEqual("key", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => SealedAsync())).Reason);
        await using var rotated = await SealedAsync(OtherKey);
        Assert.AreSequenceEqual(new byte[] { 4, 5, 6 }, await ReadAsync(rotated, unsent));
        await rotated.EnsureLocalAsync(missing);
        Assert.AreSequenceEqual(new byte[] { 1, 2, 3 }, await ReadAsync(rotated, missing));
    }

    [TestMethod(DisplayName = "#16054: tabs that open plain attachments with a key at the same moment all open")]
    [DataRow(0)]
    [DataRow(3)]
    public async Task TabsOpenTogether(int latency)
    {
        BsyncBlobReference file;
        await using (var plain = await PlainAsync())
        {
            file = await ImportAsync(plain, [1, 2, 3]);
        }

        // None is disposed before all are open, as tabs keep their attachments open.
        var opened = await Task.WhenAll(Enumerable.Range(0, 3).Select(i => SealedAsync(tab: new FakeBrowserTab(_origin, latency, "tab" + i))));
        foreach (var files in opened)
        {
            Assert.AreSequenceEqual(new byte[] { 1, 2, 3 }, await ReadAsync(files, file));
            await files.DisposeAsync();
        }
    }

    [TestMethod(DisplayName = "#16054: what a tab closed during an import left behind is removed from encrypted attachments too")]
    public async Task AbandonedImportsAreCollected()
    {
        await using (await SealedAsync())
        {
        }

        var tab = new FakeBrowserTab(_origin);
        var files = await SealedAsync(tab: tab);
        var appended = 0;
        tab.CloseAt = (method, _) => method == "appendPartial" && ++appended > 2;
        _ = files.ImportAsync(new MemoryStream(RandomNumberGenerator.GetBytes(4 * MiB)), "f", "f");
        for (var i = 0; !tab.Closed; i++)
        {
            Assert.IsLessThan(1000, i);
            await Task.Delay(10);
        }

        lock (_origin.Gate)
        {
            _origin.Locks.Clear(); // the browser lets a closed tab's locks go
        }

        Assert.IsGreaterThan(MiB, _origin.BlobBytes());
        for (var pass = 0; pass < 2; pass++)
        {
            await using var again = await SealedAsync();
        }

        Assert.AreEqual(0, _origin.BlobBytes());
    }

    [TestMethod(DisplayName = "#16054: more than 10,000 encrypted files are listed and reconciled")]
    public async Task ManyFiles()
    {
        await using var metadata = new BsyncInMemoryOrchestrationStore();
        var directory = Path.Combine(Path.GetTempPath(), "bsync-attachment-tests", Guid.NewGuid().ToString("N"));
        using var key = new BsyncBrowserAttachmentKey(Key);
        var cache = new BsyncEncryptedBlobCache(
            new BsyncFileBlobCache(Path.Combine(directory, "files")),
            metadata,
            new BsyncFileBlobCacheLock(Path.Combine(directory, "locks")),
            key,
            new BsyncLocalKeyReference(_account, key.Id, 1),
            new BsyncPlatformBlobEncryption());
        var (hash, _) = await cache.ImportAsync(new MemoryStream([1]));
        var record = (await metadata.ReadPageAsync("encrypted-blob/v1/", null, 1)).Single();
        foreach (var chunk in Enumerable.Range(0, 10_001).Select(i => $"{i:x64}").Chunk(500))
        {
            Assert.IsTrue(await metadata.TryWriteAsync([.. chunk.Select(name => new BsyncOrchestrationMutation("encrypted-blob/v1/" + name, null, record.Payload))]));
        }

        Assert.HasCount(10_002, await cache.ListAsync());
        Assert.HasCount(10_002, await cache.ListRecordedAsync(CancellationToken.None));
        await cache.ReconcileAbandonedAsync(CancellationToken.None);
        await using (var content = await cache.OpenReadAsync(hash))
        {
            Assert.IsNotNull(content);
        }

        await TestDirectory.DeleteAsync(directory);
    }

    [TestMethod(DisplayName = "#16054: attachments disposed during an upload (the app locks) go on with it when they open again")]
    public async Task InterruptedUploadGoesOn()
    {
        var held = new HeldTransport(_server);
        BsyncBlobReference file;
        var files = await BsyncBrowserAttachments.OpenEncryptedAsync(new FakeBrowserTab(_origin), _account, held, Key);
        file = await ImportAsync(files, [1, 2, 3]);
        var uploading = files.EnsureUploadedAsync([file]).AsTask();
        await held.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await files.DisposeAsync();
        Assert.IsFalse(await uploading.WaitAsync(TimeSpan.FromSeconds(10)));

        await using var again = await SealedAsync();
        Assert.AreEqual(BsyncBlobTransferState.Queued, (await again.Jobs.GetAsync(file.Sha256, BsyncBlobTransferDirection.Upload))!.State);
        Assert.IsTrue(await again.EnsureUploadedAsync([file]));

        // A transfer that still asks for the key afterwards is told it is locked, not gone, which would fail it for good.
        var key = new BsyncBrowserAttachmentKey(Key);
        key.Dispose();
        using var access = await key.AcquireAsync(new BsyncLocalKeyReference(_account, key.Id, 1));
        Assert.AreEqual(BsyncLocalKeyState.Locked, access.State);
    }

    /// <summary>Uploads never end until they are cancelled.</summary>
    private sealed class HeldTransport(InMemoryBlobTransport inner) : IBsyncBlobTransport
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Uri Endpoint => inner.Endpoint;

        public async Task<long> UploadAsync(string sha256, IBsyncBlobSource source, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public Task<Stream> OpenDownloadAsync(string sha256, long offset, long size, CancellationToken cancellationToken = default) =>
            inner.OpenDownloadAsync(sha256, offset, size, cancellationToken);
    }
}
