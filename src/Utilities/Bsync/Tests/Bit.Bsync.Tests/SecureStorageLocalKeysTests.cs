using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>E4: the secure-storage key provider of Bit.Bsync.Maui.</summary>
[TestClass]
public sealed class SecureStorageLocalKeysTests
{
    private static readonly BsyncLocalKeyReference Reference = new(new BsyncAccountScope("app", "test", "alice"), "replica", 1);

    [TestMethod(DisplayName = "E4: reading never creates a key; provisioning creates one once; a refusing store reads as unavailable")]
    public async Task ProvisionsOnceAndDefersWhenLocked()
    {
        var store = new Dictionary<string, string>(StringComparer.Ordinal);
        var keys = new BsyncSecureStorageLocalKeys(name => Task.FromResult(store.GetValueOrDefault(name)), (name, value) => { store[name] = value; return Task.CompletedTask; });
        var locked = new BsyncSecureStorageLocalKeys(_ => throw new InvalidOperationException("The keychain is locked."));

        using var before = await keys.AcquireAsync(Reference);
        var created = await keys.ProvisionAsync(Reference);
        var again = await keys.ProvisionAsync(Reference);
        using var after = await keys.AcquireAsync(Reference);
        using var refused = await locked.AcquireAsync(Reference);

        Assert.AreEqual(BsyncLocalKeyState.Unavailable, before.State);
        Assert.AreEqual((true, false), (created, again));
        Assert.AreEqual((BsyncLocalKeyState.Available, 32), (after.State, after.Key.Length));
        Assert.AreSequenceEqual([BsyncSecureStorageLocalKeys.StorageName(Reference)], store.Keys);
        Assert.AreEqual(BsyncLocalKeyState.Unavailable, refused.State);
    }
}
