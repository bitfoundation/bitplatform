using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class ProtectedOrchestrationStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "bsync-protected-store-" + Guid.NewGuid().ToString("N") + ".db");
    public void Dispose() { BsyncSqliteStorePool.Release(_path); if (File.Exists(_path)) File.Delete(_path); }
    private static readonly BsyncAccountScope Account = new("tests", "local", "protected");
    private sealed class Keys : IBsyncLocalKeyProvider
    {
        public bool Locked { get; set; }
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Locked ? BsyncLocalKeyAccess.Locked(reference) : BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)reference.Version, 32).ToArray()));
    }
    private static BsyncProtectedOrchestrationStore Wrap(IBsyncOrchestrationStore store, Keys keys, int version = 1, BsyncAccountScope? account = null) =>
        new(store, new(account ?? Account, "metadata", version), keys, new BsyncPlatformBlobEncryption(), key => key.StartsWith("data/", StringComparison.Ordinal) ? "workflow" : null, true);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CiphertextPreservesAtomicCasAndFencesWithoutPublishingSecrets(bool sqlite)
    {
        await using IBsyncOrchestrationStore raw = sqlite ? await BsyncSqliteOrchestrationStore.OpenAsync(_path, Account) : new BsyncInMemoryOrchestrationStore();
        await using var store = Wrap(raw, new());
        var expiration = DateTimeOffset.UtcNow.AddMinutes(1).ToUnixTimeMilliseconds();
        Assert.IsTrue(await store.TryWriteAsync([new("owner", null, "token", expiration), new("data/a", null, "private-a")]));
        var a = (await store.ReadAsync("data/a"))!;
        Assert.DoesNotContain("private-a", (await raw.ReadAsync("data/a"))!.Payload);
        Assert.IsFalse(await store.TryWriteAsync([new("data/a", a.Revision, "changed"), new("data/b", null, "private-b")], new("owner", "stale")));
        Assert.IsNull(await raw.ReadAsync("data/b"));
        Assert.AreEqual(a, await store.ReadAsync("data/a"));
        Assert.IsTrue(await store.TryWriteAsync([new("data/a", a.Revision, "changed"), new("data/b", null, "private-b")], new("owner", "token")));
        Assert.AreSequenceEqual(new[] { "changed", "private-b" }, (await store.ReadPageAsync("data/", null, 10)).Select(r => r.Payload));
        Assert.IsFalse(await store.TryWriteAsync([new("data/a", a.Revision, "stale")], new("owner", "token")));
    }

    [TestMethod]
    public async Task RegisteredPolicyRejectsUnknownPayloadsBeforeAnyBatchMutation()
    {
        var policy = new BsyncOrchestrationPayloadPolicy().Protect("work/", "workflow").Control("work/owner");
        Assert.ThrowsExactly<ArgumentException>(() => policy.Protect("work/nested/", "other"));
        var selector = policy.CreateSelector();
        Assert.ThrowsExactly<InvalidOperationException>(() => policy.Control("later"));
        await using var raw = new BsyncInMemoryOrchestrationStore();
        await using var store = new BsyncProtectedOrchestrationStore(raw, new(Account, "metadata", 1), new Keys(), new BsyncPlatformBlobEncryption(), selector, true);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => store.TryWriteAsync([new("work/owner", null, "lease"), new("unregistered", null, "secret")]));
        Assert.IsEmpty(await raw.ReadPageAsync("", null, 10));
        Assert.IsTrue(await store.TryWriteAsync([new("work/owner", null, "lease"), new("work/payload", null, "secret")]));
        Assert.AreEqual("lease", (await raw.ReadAsync("work/owner"))!.Payload);
        Assert.DoesNotContain("secret", (await raw.ReadAsync("work/payload"))!.Payload);
    }

    [TestMethod]
    public async Task SubstitutionAccountMismatchAndExpirationTamperingAreRejected()
    {
        await using var raw = new BsyncInMemoryOrchestrationStore();
        await using var store = Wrap(raw, new());
        await store.TryWriteAsync([new("data/a", null, "secret")]);
        var encrypted = (await raw.ReadAsync("data/a"))!;
        await raw.TryWriteAsync([new("data/b", null, encrypted.Payload)]);
        await Assert.ThrowsAsync<CryptographicException>(() => store.ReadAsync("data/b"));
        await using var foreign = Wrap(raw, new(), account: new("tests", "local", "other"));
        await Assert.ThrowsAsync<CryptographicException>(() => foreign.ReadAsync("data/a"));
        await raw.TryWriteAsync([new("data/a", encrypted.Revision, encrypted.Payload, 123)]);
        await Assert.ThrowsAsync<CryptographicException>(() => store.ReadAsync("data/a"));
    }

    [TestMethod]
    public async Task LockedKeyAndExpansionFailureLeaveWholeBatchUnchanged()
    {
        await using var raw = new BsyncInMemoryOrchestrationStore();
        var keys = new Keys { Locked = true };
        await using var store = Wrap(raw, keys);
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => store.TryWriteAsync([new("owner", null, "token"), new("data/a", null, "secret")]));
        Assert.IsEmpty(await raw.ReadPageAsync("", null, 10));
        keys.Locked = false;
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => store.TryWriteAsync([new("owner", null, "token"), new("data/a", null, new string('\u4e00', 200000))]));
        Assert.IsEmpty(await raw.ReadPageAsync("", null, 10));
    }

    [TestMethod]
    public async Task ExplicitMigrationAndRotationRetainReadableValuesAndStrictDowngradeBoundary()
    {
        await using var raw = new BsyncInMemoryOrchestrationStore();
        await raw.TryWriteAsync([new("data/a", null, "legacy"), new("data/b", null, "second"), new("owner", null, "token")]);
        await using var store = Wrap(raw, new());
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => store.ReadAsync("data/a"));
        var continuation = await store.ProtectPageAsync("data/", null, 1);
        Assert.IsNotNull(continuation);
        Assert.AreEqual("legacy", (await store.ReadAsync("data/a"))!.Payload);
        await store.ProtectPageAsync("data/", continuation, 10);
        var before = (await raw.ReadAsync("data/a"))!.Payload;
        await using var rotated = Wrap(raw, new(), 2);
        await rotated.ProtectPageAsync("data/", null);
        Assert.AreNotEqual(before, (await raw.ReadAsync("data/a"))!.Payload);
        Assert.AreEqual("legacy", (await rotated.ReadAsync("data/a"))!.Payload);
        Assert.AreEqual("token", (await raw.ReadAsync("owner"))!.Payload);
        // Explicit marker versions are refused without any provider mutation.
        var record = (await raw.ReadAsync("data/a"))!;
        await raw.TryWriteAsync([new(record.Key, record.Revision, record.Payload.Replace("protected/1:", "protected/99:", StringComparison.Ordinal))]);
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => rotated.ReadAsync("data/a"));
    }
}
