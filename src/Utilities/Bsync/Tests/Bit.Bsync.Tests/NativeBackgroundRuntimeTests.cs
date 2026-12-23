using Bit.Bsync.Samples.Background.Native;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class BackgroundSyncRuntimeTests
{
    private readonly BsyncAccountScope _account = new("app", "test", "alice");
    private readonly BsyncInMemoryOrchestrationStore _catalog = new();

    [TestMethod]
    public async Task ReferenceDownloadHostResumesReceiptsAndDeletionFencesEveryReopen()
    {
        var directory = Directory.CreateTempSubdirectory("bsync-native-download-host-").FullName;
        try
        {
            var host = new HeadlessSampleHost(directory);
            Assert.IsNull(await host.OpenDownloadsAsync());
            await host.RequestDemoAsync(new Unsupported());
            var registration = await host.OpenDownloadsAsync(); Assert.IsNotNull(registration);
            var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3 }));
            var id = await registration.Inbox.PrepareAsync(hash, 3, "example");
            var downloaded = Path.Combine(directory, "os-temp"); await File.WriteAllBytesAsync(downloaded, [1, 2, 3]);
            await registration.Inbox.AcceptAsync(id, downloaded, 200);
            await registration.DisposeAsync();
            host = new HeadlessSampleHost(directory);
            registration = await host.OpenDownloadsAsync(); Assert.IsNotNull(registration);
            Assert.AreEqual(1, await registration.Inbox.DrainAsync(host.OpenDownloadScopeAsync));
            Assert.IsTrue((await registration.Inbox.GetAsync(id))!.Imported);
            var canceled = false;
            await host.DeleteDemoAsync(async () =>
            {
                Assert.IsNull(await host.OpenDownloadScopeAsync(HeadlessSampleHost.DemoAccount.StorageKey, default));
                canceled = true; await registration.DisposeAsync();
            });
            Assert.IsTrue(canceled); Assert.IsFalse(Directory.Exists(host.DownloadDirectory));
            Assert.IsNull(await new HeadlessSampleHost(directory).OpenDownloadsAsync());
            Assert.AreEqual(BsyncBackgroundWorkOutcome.DeferredByHost, await host.RequestDemoAsync(new Unsupported()));
            await host.DeleteDemoAsync(() => Task.CompletedTask);
        }
        finally
        {
            await BsyncSqliteStorePool.DeleteDatabaseAsync(Path.Combine(directory, "catalog.db"));
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public async Task ForegroundFallbackOpensFreshScopesAndCompletesDurableDeferredWorkOnce()
    {
        var dispatcher = new BsyncBackgroundWorkDispatcher(_catalog);
        Assert.AreEqual(BsyncBackgroundWorkOutcome.Unsupported, await dispatcher.RequestAsync(new(_account, 0, new()), new Unsupported()));
        var opened = 0; var disposed = 0; var effects = 0;
        var runtime = new BsyncBackgroundSyncRuntime((key, _) =>
        {
            Assert.AreEqual(_account.StorageKey, key); opened++;
            return Task.FromResult<IBsyncBackgroundAccountScope?>(new Scope(_account, dispatcher,
                _ => { effects++; return Task.FromResult(BsyncBackgroundWorkOutcome.Completed); }, () => disposed++));
        }, _ => Task.FromResult<IReadOnlyList<string>>([_account.StorageKey]));
        Assert.IsTrue(await runtime.ReconcileAsync(TimeSpan.FromSeconds(5), default));
        Assert.IsFalse((await dispatcher.GetAsync(_account))!.Pending);
        Assert.IsTrue(await runtime.ReconcileAsync(TimeSpan.FromSeconds(5), default));
        Assert.AreEqual(2, opened); Assert.AreEqual(2, disposed); Assert.AreEqual(1, effects);
    }

    [TestMethod]
    public async Task ExpirationJoinsAccountScopeAndRetainsPendingWork()
    {
        var dispatcher = new BsyncBackgroundWorkDispatcher(_catalog);
        await dispatcher.RequestAsync(new(_account, 0, new()), new Unsupported());
        var stopped = false; var disposed = false;
        var runtime = new BsyncBackgroundSyncRuntime((_, _) => Task.FromResult<IBsyncBackgroundAccountScope?>(new Scope(_account, dispatcher, async ct =>
        {
            try { await Task.Delay(Timeout.Infinite, ct); return BsyncBackgroundWorkOutcome.Completed; }
            finally { stopped = true; }
        }, () => { Assert.IsTrue(stopped); disposed = true; })), _ => Task.FromResult<IReadOnlyList<string>>([_account.StorageKey]));
        Assert.IsFalse(await runtime.ReconcileAsync(TimeSpan.FromMilliseconds(100), default));
        Assert.IsTrue(disposed);
        Assert.IsTrue((await dispatcher.GetAsync(_account))!.Pending);
    }

    [TestMethod]
    public async Task AccountOpeningSharesTheWorkerDeadline()
    {
        var stopped = false;
        var runtime = new BsyncBackgroundSyncRuntime(async (_, ct) =>
        {
            try { await Task.Delay(Timeout.Infinite, ct); return null; }
            finally { stopped = true; }
        }, _ => Task.FromResult<IReadOnlyList<string>>([]));
        Assert.AreEqual(BsyncBackgroundWorkOutcome.Canceled, await runtime.RunAsync(_account.StorageKey, TimeSpan.FromMilliseconds(100), default));
        Assert.IsTrue(stopped);
    }

    [TestMethod]
    public async Task WrongAccountAndLockedKeysCannotExecuteOrClearWork()
    {
        var dispatcher = new BsyncBackgroundWorkDispatcher(_catalog);
        await dispatcher.RequestAsync(new(_account, 0, new()), new Unsupported());
        var calls = 0; var disposed = false;
        var runtime = new BsyncBackgroundSyncRuntime((_, _) => Task.FromResult<IBsyncBackgroundAccountScope?>(new Scope(new("app", "test", "bob"), dispatcher,
            _ => { calls++; return Task.FromResult(BsyncBackgroundWorkOutcome.Completed); }, () => disposed = true)), _ => Task.FromResult<IReadOnlyList<string>>([]));
        Assert.AreEqual(BsyncBackgroundWorkOutcome.Failed, await runtime.RunAsync(_account.StorageKey, TimeSpan.FromSeconds(1), default));
        Assert.IsTrue(disposed); Assert.AreEqual(0, calls);
        runtime = new((_, _) => throw new BsyncReplicaKeyUnavailableException(true), _ => Task.FromResult<IReadOnlyList<string>>([]));
        Assert.AreEqual(BsyncBackgroundWorkOutcome.KeyUnavailable, await runtime.RunAsync(_account.StorageKey, TimeSpan.FromSeconds(1), default));
        Assert.IsTrue((await dispatcher.GetAsync(_account))!.Pending);
    }

    private sealed class Unsupported : IBsyncBackgroundWorkScheduler
    {
        public BsyncBackgroundCapabilities Capabilities => new(false, false, false);
        public Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default) => Task.FromResult(BsyncBackgroundWorkOutcome.Unsupported);
    }
    private sealed class Scope(BsyncAccountScope account, BsyncBackgroundWorkDispatcher dispatcher,
        Func<CancellationToken, Task<BsyncBackgroundWorkOutcome>> execute, Action dispose) : IBsyncBackgroundAccountScope
    {
        public BsyncAccountScope Account => account;
        public BsyncBackgroundWorkDispatcher Dispatcher => dispatcher;
        public Task<BsyncBackgroundWorkOutcome> ExecuteAsync(CancellationToken cancellationToken) => execute(cancellationToken);
        public ValueTask DisposeAsync() { dispose(); return ValueTask.CompletedTask; }
    }
}
