using Bit.Bsync.Samples.Background.Native;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class HeadlessSampleHostTests
{
    [TestMethod]
    public async Task BootstrapWithoutUiDiscoversWorkAndDeletedRegistrationCannotBeResurrected()
    {
        var root = Directory.CreateTempSubdirectory("bsync-headless-").FullName;
        var previous = BsyncBackgroundSyncRuntime.Current;
        try
        {
            var host = new HeadlessSampleHost(root); host.Initialize();
            Assert.AreEqual(BsyncBackgroundWorkOutcome.DeferredByHost, await host.RequestDemoAsync(new Deferred()));
            new HeadlessSampleHost(root).Initialize();
            Assert.IsTrue(await BsyncBackgroundSyncRuntime.Current!.ReconcileAsync(TimeSpan.FromSeconds(5), default));
            await using var catalog = await BsyncSqliteOrchestrationStore.OpenAsync(Path.Combine(root, "catalog.db"), new("Bsync.HeadlessSample", "local", "catalog"));
            Assert.IsEmpty(await catalog.ReadPageAsync("demo-work/", null, 100));
            Assert.ContainsSingle(await catalog.ReadPageAsync("demo-result/", null, 100));
            var key = "registered/" + HeadlessSampleHost.DemoAccount.StorageKey;
            var registration = (await catalog.ReadAsync(key))!;
            await catalog.TryWriteAsync([new(key, registration.Revision, null)]);
            Assert.AreEqual(BsyncBackgroundWorkOutcome.DeferredByHost, await BsyncBackgroundSyncRuntime.Current.RunAsync(HeadlessSampleHost.DemoAccount.StorageKey, TimeSpan.FromSeconds(5), default));
            Assert.IsNull(await catalog.ReadAsync(key));
        }
        finally { BsyncBackgroundSyncRuntime.Current = previous; BsyncSqliteStorePool.Release(Path.Combine(root, "catalog.db")); Directory.Delete(root, true); }
    }
    private sealed class Deferred : IBsyncBackgroundWorkScheduler
    {
        public BsyncBackgroundCapabilities Capabilities { get; } = new(true, true, true);
        public Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default) => Task.FromResult(BsyncBackgroundWorkOutcome.DeferredByHost);
    }
}
