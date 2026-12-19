#pragma warning disable CS0618 // B12 retired these types; they stay tested until they are removed
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class EncryptionUsageBudgetTests
{
    [TestMethod]
    public async Task SqliteRestartDoesNotResetTheSameKeysUsageCeiling()
    {
        var root = Directory.CreateTempSubdirectory("bsync-key-budget-").FullName;
        var path = Path.Combine(root, "budget.db"); var key = RandomNumberGenerator.GetBytes(32);
        try
        {
            await using (var first = await BsyncSqliteOrchestrationStore.OpenAsync(path, new("app", "test", "alice")))
                await new BsyncBudgetedBlobEncryption(new BsyncPlatformBlobEncryption(), new BsyncOrchestrationEncryptionUsageBudget(first, 1)).SealAsync(key, new byte[] { 1 }, default);
            await using (var reopened = await BsyncSqliteOrchestrationStore.OpenAsync(path, new("app", "test", "alice")))
                await Assert.ThrowsExactlyAsync<CryptographicException>(() => new BsyncBudgetedBlobEncryption(new BsyncPlatformBlobEncryption(), new BsyncOrchestrationEncryptionUsageBudget(reopened, 100)).SealAsync(key, new byte[] { 2 }, default).AsTask());
        }
        finally { await BsyncSqliteStorePool.DeleteDatabaseAsync(path); Directory.Delete(root, true); }
    }
    [TestMethod]
    public async Task SameKeyAcrossInstancesAndPurposesSharesDurableCeiling()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var key = RandomNumberGenerator.GetBytes(32);
        var first = new BsyncBudgetedBlobEncryption(new BsyncPlatformBlobEncryption(), new BsyncOrchestrationEncryptionUsageBudget(store, 2));
        var envelope = await first.SealAsync(key, new byte[] { 1 }, "chunk"u8.ToArray());
        var reopened = new BsyncBudgetedBlobEncryption(new BsyncPlatformBlobEncryption(), new BsyncOrchestrationEncryptionUsageBudget(store, 100));
        await reopened.SealAsync(key.ToArray(), new byte[] { 2 }, "metadata"u8.ToArray());
        await Assert.ThrowsExactlyAsync<CryptographicException>(() => reopened.SealAsync(key, new byte[] { 3 }, default).AsTask());
        Assert.AreSequenceEqual(new byte[] { 1 }, await reopened.OpenAsync(key, envelope, "chunk"u8.ToArray()));
        await reopened.SealAsync(RandomNumberGenerator.GetBytes(32), new byte[] { 3 }, default);
    }

    [TestMethod]
    public async Task ConcurrentAdmissionCannotOverspendAndFailedSealIsCharged()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var encryption = new BsyncBudgetedBlobEncryption(new FailingEncryption(), new BsyncOrchestrationEncryptionUsageBudget(store, 3));
        var key = RandomNumberGenerator.GetBytes(32);
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            try { await encryption.SealAsync(key, default, default); return false; }
            catch (IOException) { return true; }
            catch (CryptographicException) { return false; }
        }));
        Assert.AreEqual(3, results.Count(x => x));
        await Assert.ThrowsExactlyAsync<CryptographicException>(() => encryption.SealAsync(key, default, default).AsTask());
    }

    [TestMethod]
    public async Task UnknownLedgerVersionIsRetainedAndRefusesAdmission()
    {
        await using var store = new BsyncInMemoryOrchestrationStore();
        var fingerprint = new string('a', 64);
        var key = "encryption-usage/v1/" + fingerprint;
        await store.TryWriteAsync([new(key, null, "{\"Version\":2,\"Used\":0,\"Limit\":10}")]);
        var before = await store.ReadAsync(key);
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => new BsyncOrchestrationEncryptionUsageBudget(store, 10).ReserveAsync(fingerprint));
        Assert.AreEqual(before, await store.ReadAsync(key));
    }

    private sealed class FailingEncryption : BsyncBlobEncryption
    {
        public override ValueTask<byte[]> SealAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> plaintext, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default) => throw new IOException("Injected failure after admission.");
        public override ValueTask<byte[]> OpenAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> envelope, ReadOnlyMemory<byte> associatedData, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
