using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

public sealed partial class ChunkedEncryptedBlobCacheTests
{
    [TestMethod]
    public async Task ScrubResumesDurableChunksWithoutReadingPreviousChunksAndCanRestart()
    {
        var bytes = RandomNumberGenerator.GetBytes(2 * 1048576 + 19);
        var item = await Cache().ImportAsync(new MemoryStream(bytes));
        var observed = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing));
        var first = await Cache(chunks: observed).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1048576);
        Assert.AreEqual(BsyncChunkScrubStatus.Deferred, first.Status); Assert.AreEqual(1, first.VerifiedChunks);
        Assert.AreEqual(1048576, first.VerifiedBytes); Assert.ContainsSingle(observed.Reads);
        var second = await Cache(chunks: observed).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), long.MaxValue, 1);
        Assert.AreEqual(2, second.VerifiedChunks); Assert.AreEqual(2, observed.Reads.Distinct().Count());
        var third = await Cache(chunks: observed).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 19);
        Assert.AreEqual(BsyncChunkScrubStatus.Complete, third.Status); Assert.AreEqual(bytes.Length, third.VerifiedBytes);
        Assert.AreEqual(3, observed.Reads.Distinct().Count());
        Assert.AreEqual(third, await Cache(chunks: observed).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 0));
        Assert.AreEqual(3, observed.Reads.Count);
        var restarted = await Cache(chunks: observed).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 0, restart: true);
        Assert.AreEqual(0, restarted.VerifiedChunks); Assert.AreEqual(first.Generation, restarted.Generation);
    }

    [TestMethod]
    public async Task ScrubDoesNotStartChunkThatExceedsAllowanceOrTreatMissingAsComplete()
    {
        var item = await Cache().ImportAsync(new MemoryStream(new byte[1048576]));
        var observed = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing)) { FailRead = true };
        var result = await Cache(chunks: observed).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1048575);
        Assert.AreEqual(BsyncChunkScrubStatus.Deferred, result.Status); Assert.IsEmpty(observed.Reads);
        Assert.IsEmpty(await _metadata.ReadPageAsync("encrypted-scrub/v1/", null, 100));
        Assert.AreEqual(BsyncChunkScrubStatus.Missing, (await Cache().ScrubAsync(Hash([1]), TimeSpan.FromSeconds(10), 100)).Status);
    }

    [TestMethod]
    public async Task ScrubDoesNotCheckpointFailedReadAndRejectsCheckpointTampering()
    {
        var item = await Cache().ImportAsync(new MemoryStream(new byte[1048577]));
        await Cache().ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1048576);
        var progress = Assert.ContainsSingle(await _metadata.ReadPageAsync("encrypted-scrub/v1/", null, 100));
        var observed = new ObservedChunks(new BsyncBlobCacheChunkStore(Backing)) { FailRead = true };
        await Assert.ThrowsExactlyAsync<IOException>(() => Cache(chunks: observed).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1));
        Assert.AreEqual(progress, await _metadata.ReadAsync(progress.Key));
        var cipher = Convert.FromBase64String(progress.Payload); cipher[^1] ^= 1;
        Assert.IsTrue(await _metadata.TryWriteAsync([new(progress.Key, progress.Revision, Convert.ToBase64String(cipher))]));
        await Assert.ThrowsAsync<CryptographicException>(() => Cache().ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1));
        Assert.IsNotNull(await _metadata.ReadAsync(progress.Key));
    }

    [TestMethod]
    public async Task ScrubRotationStartsFreshAndCollectionRetiresOnlyOldProgress()
    {
        var item = await Cache().ImportAsync(new MemoryStream(new byte[1048577]));
        var old = await Cache().ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1048576);
        await Cache(2).RotateAsync(item.Sha256);
        var current = await Cache(2).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 0);
        Assert.AreNotEqual(old.Generation, current.Generation); Assert.AreEqual(0, current.VerifiedChunks);
        await Cache(2).CollectAsync();
        Assert.IsNull(await _metadata.ReadAsync("encrypted-scrub/v1/" + old.Generation));
        Assert.AreEqual(BsyncChunkScrubStatus.Complete, (await Cache(2).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), long.MaxValue)).Status);
    }

    [TestMethod]
    public async Task ScrubExpiryAfterNoncooperativeReadRetainsLastCommittedProgress()
    {
        var item = await Cache().ImportAsync(new MemoryStream(new byte[1048577]));
        await Cache().ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1048576);
        var time = new FakeTimeProvider();
        var chunks = new ScrubReadHook(new BsyncBlobCacheChunkStore(Backing), () => time.Advance(TimeSpan.FromSeconds(2)));
        var result = await Cache(chunks: chunks).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(1), 1, timeProvider: time);
        Assert.AreEqual(BsyncChunkScrubStatus.Deferred, result.Status); Assert.AreEqual(1, result.VerifiedChunks);
        Assert.AreEqual(BsyncChunkScrubStatus.Complete, (await Cache().ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1)).Status);
    }

    [TestMethod]
    public async Task ScrubCallerCancellationAndLockedKeyDoNotEraseProgress()
    {
        var item = await Cache().ImportAsync(new MemoryStream(new byte[1048577]));
        await Cache().ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1048576);
        var progress = Assert.ContainsSingle(await _metadata.ReadPageAsync("encrypted-scrub/v1/", null, 100));
        using var stop = new CancellationTokenSource();
        var chunks = new ScrubReadHook(new BsyncBlobCacheChunkStore(Backing), stop.Cancel);
        await Assert.ThrowsAsync<OperationCanceledException>(() => Cache(chunks: chunks).ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1, cancellationToken: stop.Token));
        _keys.Locked = true;
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => Cache().ScrubAsync(item.Sha256, TimeSpan.FromSeconds(10), 1));
        Assert.AreEqual(progress, await _metadata.ReadAsync(progress.Key));
    }

    [TestMethod]
    public async Task KeyRetentionIncludesPartialRetiredReaderAndQuarantinedGenerations()
    {
        var bytes = new byte[1048577]; var item = await Cache().ImportAsync(new MemoryStream(bytes));
        var reader = (await Cache().OpenReadAsync(item.Sha256))!;
        await Cache(2).RotateAsync(item.Sha256); await Cache(2).CollectAsync();
        var page = await Cache(2).GetKeyRetentionPageAsync();
        Assert.AreSequenceEqual(new[] { 1, 2 }, page.Generations.Select(g => g.Key!.Version).Order().ToArray());
        await reader.DisposeAsync(); await Cache(2).CollectAsync();
        Assert.AreEqual(2, Assert.ContainsSingle((await Cache(2).GetKeyRetentionPageAsync()).Generations).Key!.Version);
        await Cache(3).AppendPartialAsync(Hash([1, 2]), new byte[] { 1 });
        await Cache(3).RecoverAsync(item.Sha256, new MemoryStream(bytes));
        await Cache(3).CollectAsync();
        var retained = (await Cache(3).GetKeyRetentionPageAsync()).Generations;
        Assert.AreEqual(3, retained.Count); Assert.Contains(g => g.Key!.Version == 2, retained);
        _keys.Locked = true;
        Assert.AreEqual(3, (await Cache(3).GetKeyRetentionPageAsync()).Generations.Count);
    }

    [TestMethod]
    public async Task KeyRetentionLegacyUnknownBlocksInferenceAndPagingIsBounded()
    {
        for (var i = 0; i < 3; i++) await Cache().AppendPartialAsync(Hash([(byte)i]), new byte[] { (byte)i });
        var key = (await _metadata.ReadPageAsync("encrypted-generation-key/v1/", null, 100))[0];
        Assert.IsTrue(await _metadata.TryWriteAsync([new(key.Key, key.Revision, null)]));
        var all = new List<BsyncChunkKeyRetention>(); string? cursor = null;
        do
        {
            var page = await Cache().GetKeyRetentionPageAsync(cursor, 1);
            Assert.IsInRange(0, 1, page.Generations.Count); all.AddRange(page.Generations); cursor = page.Continuation;
        } while (cursor is not null);
        Assert.AreEqual(3, all.Count); Assert.ContainsSingle(g => g.Key is null, all);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Cache().GetKeyRetentionPageAsync("foreign/cursor"));
    }

    private sealed class ScrubReadHook(IBsyncBlobChunkStore inner, Action afterRead) : IBsyncBlobChunkStore
    {
        public async Task<byte[]> ReadAsync(string id, int length, CancellationToken cancellationToken = default)
        { var bytes = await inner.ReadAsync(id, length, cancellationToken); afterRead(); return bytes; }
        public Task WriteAsync(string id, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) => inner.WriteAsync(id, bytes, cancellationToken);
        public Task DeleteAsync(string id, CancellationToken cancellationToken = default) => inner.DeleteAsync(id, cancellationToken);
        public Task<long> GetStoredBytesAsync(CancellationToken cancellationToken = default) => inner.GetStoredBytesAsync(cancellationToken);
    }
}
