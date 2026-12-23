using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.Bsync.Tests.TestSupport;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class OrchestrationProcessKillTests
{
    [TestMethod]
    [DataRow("before")]
    [DataRow("after")]
    public async Task RepairSurvivesProcessDeathAroundPromotionWithoutLosingPins(string boundary)
    {
        var directory = Directory.CreateTempSubdirectory("bsync-repair-kill-").FullName;
        var path = Path.Combine(directory, "metadata.db");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), "blob-repair", path, boundary }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null) Assert.Fail("Crash host exited early: " + await process.StandardError.ReadToEndAsync(timeout.Token));
            Assert.AreEqual("repair-boundary", line);
            await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token, path);
            var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(1));
            await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, new("crash", "test", "account"), timeProvider: time);
            var locks = new BsyncFileBlobCacheLock(path + ".locks");
            var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(path + ".blobs"), metadata, locks, 100, 100);
            var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3, 4 }));
            await using (var released = await cache.AcquireTransferAsync(hash, timeout.Token)) { }
            using var http = new HttpClient(new NoRepairRequest()) { BaseAddress = new("https://repair.test/") };
            var transfers = new BsyncBlobTransferManager(metadata, cache, new(http), new() { TimeProvider = time });
            Assert.AreEqual(BsyncBlobRepairState.Promoting, (await transfers.GetRepairAsync(hash))!.State);
            Assert.AreSequenceEqual(boundary == "after" ? new byte[] { 1, 2, 3, 4 } : [9, 9, 9, 9],
                await File.ReadAllBytesAsync(Path.Combine(path + ".blobs", "objects", hash[..2], hash), timeout.Token));
            var owners = (await cache.GetEntryAsync(hash)).Owners;
            var packages = new BsyncOfflinePackageManager(metadata, cache, transfers, locks, (_, _) => Task.FromResult(true), time);
            Assert.AreEqual(BsyncOfflinePackageReadiness.ReadyFreshnessUnknown, (await packages.PrepareAsync("manual", TimeSpan.FromSeconds(10), timeout.Token)).Readiness);
            Assert.AreEqual(BsyncBlobRepairState.Completed, (await transfers.GetRepairAsync(hash))!.State);
            Assert.AreEqual(BsyncBlobTransferState.Complete, (await transfers.GetAsync(hash, BsyncBlobTransferDirection.Download))!.State);
            // Other owners survive; the finished repair download released its own transfer pin (B4).
            static IEnumerable<string> Others(IEnumerable<string> all) => all.Where(o => !o.StartsWith("transfers/", StringComparison.Ordinal)).Order();
            Assert.AreSequenceEqual(Others(owners), Others((await cache.GetEntryAsync(hash)).Owners));
            Assert.DoesNotContain(o => o.StartsWith("transfers/", StringComparison.Ordinal), (await cache.GetEntryAsync(hash)).Owners);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            await BsyncSqliteStorePool.DeleteDatabaseAsync(path);
            await TestDirectory.DeleteAsync(directory);
        }
    }

    private sealed class NoRepairRequest : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new Exception("Verified staging or promoted bytes should recover without another request.");
    }
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public async Task WorkflowResumesAfterProcessDeathBetweenEffectAndProgressCommit(int killedStep)
    {
        var directory = Directory.CreateTempSubdirectory("bsync-workflow-kill-").FullName;
        var path = Path.Combine(directory, "metadata.db");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), "workflow", path, killedStep.ToString(System.Globalization.CultureInfo.InvariantCulture) }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null) Assert.Fail("Crash host exited early: " + await process.StandardError.ReadToEndAsync(timeout.Token));
            Assert.AreEqual("effect " + killedStep, line);
            await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token, path);
            var account = new BsyncAccountScope("crash", "test", "account");
            // Both store and lease observe a controlled clock after the killed owner's 30-second lease expiration.
            var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(1));
            await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, account, timeProvider: time);
            var workflow = new BsyncRecoverableWorkflow(metadata, account, time);
            Assert.AreEqual(killedStep, (await workflow.GetAsync("work"))!.NextStep);
            var calls = new int[2];
            var steps = Enumerable.Range(0, 2).Select(index => new BsyncWorkflowStep("step-" + index, async (operation, ct) =>
            {
                calls[index]++;
                var key = "effects/" + index;
                if (await metadata.ReadAsync(key, ct) is { } prior) Assert.AreEqual(prior.Payload, operation);
                else Assert.IsTrue(await metadata.TryWriteAsync([new(key, null, operation)], cancellationToken: ct));
                return BsyncWorkflowStepOutcome.Complete;
            })).ToArray();
            Assert.AreEqual("complete", (await workflow.RunAsync("work", "1", steps, TimeSpan.FromSeconds(10), timeout.Token))!.State);
            Assert.AreEqual(2, (await metadata.ReadPageAsync("effects/", null, 10)).Count);
            Assert.AreEqual(killedStep == 0 ? 1 : 0, calls[0]);
            Assert.AreEqual(1, calls[1]);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            await BsyncSqliteStorePool.DeleteDatabaseAsync(path);
            await TestDirectory.DeleteAsync(directory);
        }
    }

    [TestMethod]
    public async Task ExclusiveAccountDeletionWaitsForBothProcessAndLocalReaderLifetimes()
    {
        var directory = Directory.CreateTempSubdirectory("bsync-account-kill-").FullName;
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), "account-resource", directory }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            Assert.AreEqual("account-open", await process.StandardOutput.ReadLineAsync(timeout.Token));
            var locks = new BsyncFileAccountResourceLock(directory);
            var account = new BsyncAccountScope("crash", "test", "account");
            await using (var local = await locks.TryAcquireAsync(account, exclusive: false, timeout.Token))
            {
                Assert.IsNotNull(local);
                Assert.IsNull(await locks.TryAcquireAsync(account, exclusive: true, timeout.Token));
                await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token);
                Assert.IsNull(await locks.TryAcquireAsync(account, exclusive: true, timeout.Token));
            }
            IAsyncDisposable? exclusive;
            while ((exclusive = await locks.TryAcquireAsync(account, exclusive: true, timeout.Token)) is null)
                await Task.Delay(25, timeout.Token); // Observe actual OS handle cleanup after process exit.
            await using (exclusive)
                Assert.IsNull(await locks.TryAcquireAsync(account, exclusive: false, timeout.Token));
            Assert.ContainsSingle(Directory.GetFiles(directory, "*.account-lock")); // Never unlink stable lock identities.
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            await TestDirectory.DeleteAsync(directory);
        }
    }

    [TestMethod]
    public async Task ReaderAndSnapshotPinsAreReclaimedOnlyAfterOwningProcessDies()
    {
        var directory = Directory.CreateTempSubdirectory("bsync-reader-kill-").FullName;
        var path = Path.Combine(directory, "metadata.db");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), "managed-reader", path }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null) Assert.Fail("Crash host exited early: " + await process.StandardError.ReadToEndAsync(timeout.Token));
            Assert.StartsWith("reader ", line);
            var hash = line[7..];
            await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, new("crash", "test", "account"));
            var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(path + ".blobs"), metadata, new BsyncFileBlobCacheLock(path + ".locks"), 100, 100);
            await cache.ReconcileAsync(timeout.Token);
            var before = (await cache.GetEntryAsync(hash)).Owners;
            Assert.ContainsSingle(p => p.StartsWith("reader-v2/", StringComparison.Ordinal), before);
            Assert.ContainsSingle(p => p.StartsWith("snapshot-v2/", StringComparison.Ordinal), before);
            await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token, path);
            // Windows can signal process exit before asynchronous file-handle cleanup is observable.
            // Wait for actual lock release, not an arbitrary delay, before testing the nonblocking reconciliation pass.
            foreach (var owner in before.Where(p => p.StartsWith("reader-v2/", StringComparison.Ordinal) || p.StartsWith("snapshot-v2/", StringComparison.Ordinal)))
            {
                await using var released = await new BsyncFileBlobCacheLock(path + ".locks").AcquireAsync("lifetime-" + owner[(owner.IndexOf('/') + 1)..], timeout.Token);
            }
            await cache.ReconcileAsync(timeout.Token);
            var after = (await cache.GetEntryAsync(hash)).Owners;
            Assert.DoesNotContain(p => p.StartsWith("reader-v2/", StringComparison.Ordinal) || p.StartsWith("snapshot-v2/", StringComparison.Ordinal), after);
            Assert.Contains("pending/work", after);
            Assert.ContainsSingle(p => p.StartsWith("package/", StringComparison.Ordinal), after);
            Assert.AreEqual(3, await cache.SizeAsync(hash));
            Assert.IsEmpty(Directory.GetFiles(path + ".locks", "lifetime-*.lock"));
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            await BsyncSqliteStorePool.DeleteDatabaseAsync(path);
            await TestDirectory.DeleteAsync(directory);
        }
    }

    [TestMethod]
    public async Task AcknowledgedMetadataSurvivesProcessKillAndPhysicalLockIsReleased()
    {
        var directory = Directory.CreateTempSubdirectory("bsync-metadata-kill-").FullName;
        var path = Path.Combine(directory, "metadata.db");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), "orchestration", path, "10000" }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            for (var i = 0; i < 50; i++)
            {
                var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
                if (line is null) Assert.Fail("Crash host exited early: " + await process.StandardError.ReadToEndAsync(timeout.Token));
                Assert.AreEqual($"committed {i}", line);
            }
            var locks = new BsyncFileBlobCacheLock(path + ".locks");
            using (var blocked = new CancellationTokenSource(TimeSpan.FromMilliseconds(100)))
                await Assert.ThrowsAsync<OperationCanceledException>(async () => await locks.AcquireAsync("metadata", blocked.Token));
            await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token, path);
            await using var acquired = await locks.AcquireAsync("metadata", timeout.Token);
            await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, new("crash", "test", "account"));
            var cursor = int.Parse((await metadata.ReadAsync("cursor"))!.Payload, System.Globalization.CultureInfo.InvariantCulture);
            Assert.IsTrue(cursor >= 49);
            for (var i = 0; i <= cursor; i++) Assert.AreEqual("pending", (await metadata.ReadAsync($"jobs/{i:D6}"))!.Payload);
            Assert.IsNull(await metadata.ReadAsync($"jobs/{cursor + 1:D6}"));
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            await BsyncSqliteStorePool.DeleteDatabaseAsync(path);
            await TestDirectory.DeleteAsync(directory);
        }
    }
}
