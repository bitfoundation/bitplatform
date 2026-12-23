using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class AccountCompositionTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "bsync-composition-" + Guid.NewGuid().ToString("N"));
    private static readonly BsyncAccountScope Account = new("tests", "local", "alice");
    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
    private static BsyncAccountResource Resource(string name, List<string> deleted) => new(name, (_, _) => Task.CompletedTask,
        (_, _) => { deleted.Add(name); return Task.CompletedTask; })
    { InspectPendingAsync = (_, _) => Task.FromResult(new BsyncAccountResourcePendingWork(0)) };
    private sealed class Lifetime(Func<ValueTask> dispose) : IAsyncDisposable { public ValueTask DisposeAsync() => dispose(); }

    [TestMethod]
    public async Task SharedHeadlessScopeBlocksDeletionAndClosesResourcesBeforeReleasingOwnership()
    {
        await using var catalog = new BsyncInMemoryOrchestrationStore();
        var locks = new BsyncFileAccountResourceLock(_directory);
        var deleted = new List<string>(); var closed = new List<string>();
        var composition = new BsyncAccountComposition(catalog, locks)
            .Register(Resource("keys", deleted), (_, _) => Task.FromResult<IAsyncDisposable>(new Lifetime(() => { closed.Add("keys"); return ValueTask.CompletedTask; })), true)
            .Register(Resource("cache", deleted), (_, _) => Task.FromResult<IAsyncDisposable>(new Lifetime(() => { closed.Add("cache"); return ValueTask.CompletedTask; })));
        await using var coordinator = composition.CreateCoordinator();
        Assert.AreEqual(BsyncAccountOpenState.Opened, (await coordinator.OpenAccountAsync(Account)).State);
        var worker = await composition.OpenWorkAsync(Account);
        await Assert.ThrowsExactlyAsync<BsyncAccountResourcesInUseException>(() => coordinator.DeleteAccountAsync(Account));
        Assert.IsEmpty(deleted);
        await worker.DisposeAsync();
        Assert.AreSequenceEqual(new[] { "cache", "keys" }, closed);
        await coordinator.OpenAccountAsync(Account);
        Assert.IsTrue(await coordinator.DeleteAccountAsync(Account));
        Assert.AreSequenceEqual(new[] { "cache", "keys" }, deleted);
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => composition.OpenWorkAsync(Account));
    }

    [TestMethod]
    public async Task OpeningAndNoncooperativeWorkConsumeSameBudgetAndAreJoined()
    {
        await using var catalog = new BsyncInMemoryOrchestrationStore();
        var time = new FakeTimeProvider(); var closed = false; var invoked = false;
        var composition = new BsyncAccountComposition(catalog, new BsyncFileAccountResourceLock(_directory))
            .Register(Resource("database", []), (_, _) =>
            {
                time.Advance(TimeSpan.FromSeconds(3));
                return Task.FromResult<IAsyncDisposable>(new Lifetime(() => { closed = true; return ValueTask.CompletedTask; }));
            });
        await Assert.ThrowsAsync<OperationCanceledException>(() => composition.RunAsync(Account, TimeSpan.FromSeconds(5),
            (_, _) => { invoked = true; time.Advance(TimeSpan.FromSeconds(3)); return Task.FromResult(42); }, time));
        Assert.IsTrue(invoked); Assert.IsTrue(closed);
        await using var exclusive = await new BsyncFileAccountResourceLock(_directory).TryAcquireAsync(Account, true);
        Assert.IsNotNull(exclusive);
    }

    [TestMethod]
    public async Task FailedCloseRetainsOwnershipAndUnknownPendingBlocksDefaultDeletion()
    {
        await using var catalog = new BsyncInMemoryOrchestrationStore();
        var locks = new BsyncFileAccountResourceLock(_directory); var fail = true;
        var composition = new BsyncAccountComposition(catalog, locks).Register(new("unknown", (_, _) => Task.CompletedTask, (_, _) => Task.CompletedTask),
            (_, _) => Task.FromResult<IAsyncDisposable>(new Lifetime(() => fail ? ValueTask.FromException(new IOException("Close failed.")) : ValueTask.CompletedTask)));
        var scope = await composition.OpenWorkAsync(Account);
        await Assert.ThrowsExactlyAsync<IOException>(() => scope.DisposeAsync().AsTask());
        Assert.IsNull(await locks.TryAcquireAsync(Account, true));
        fail = false; await scope.DisposeAsync();
        await using var coordinator = composition.CreateCoordinator();
        Assert.AreEqual(1, (await coordinator.OpenAccountAsync(Account)).PendingWork!.UnknownResources);
        Assert.IsFalse(await coordinator.DeleteAccountAsync(Account));
    }
}
