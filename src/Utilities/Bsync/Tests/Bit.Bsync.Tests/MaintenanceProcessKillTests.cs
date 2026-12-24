using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.Bsync.Tests.TestSupport;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class MaintenanceProcessKillTests
{
    private static Process Start(string path, string mode)
    {
        var info = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), mode, path }) info.ArgumentList.Add(argument);
        return Process.Start(info)!;
    }

    [TestMethod]
    [DataRow("network-owner", "network-held")]
    [DataRow("maintenance-checkpoint", "maintenance-after-effect")]
    public async Task PhysicalOwnershipAndDurableProgressSurviveProcessBoundaries(string mode, string signal)
    {
        var root = Directory.CreateTempSubdirectory("bsync-maintenance-process-").FullName;
        var path = Path.Combine(root, "state.db");
        using var process = Start(path, mode);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        try
        {
            var line = await process.StandardOutput.ReadLineAsync(token);
            if (line is null) Assert.Fail("Crash host exited early: " + await process.StandardError.ReadToEndAsync(token));
            Assert.AreEqual(signal, line);
            var account = new BsyncAccountScope("crash", "test", "account");
            await using var catalog = await BsyncSqliteOrchestrationStore.OpenAsync(path + ".catalog", account, cancellationToken: token);
            var locks = new BsyncFileAccountResourceLock(path + ".lifetimes");
            var accounts = new BsyncAccountComposition(catalog, locks);
            var runner = new BsyncAccountMaintenance(accounts, catalog);
            BsyncAccountMaintenanceStep[] steps = [new("cleanup", "1", async (_, request, ct) =>
            {
                if (mode == "maintenance-checkpoint")
                {
                    Assert.AreEqual("next", request.Continuation);
                    Assert.AreEqual("done", (await catalog.ReadAsync("effects/two", ct))!.Payload);
                }
                return new(1, 1, null);
            })];
            Assert.AreEqual(BsyncMaintenanceOutcome.Busy, (await runner.MaintainAsync(account, "plan", steps, TimeSpan.FromSeconds(5), (_, _) => Task.FromResult(false), cancellationToken: token)).Outcome);
            await using (var coordinator = accounts.CreateCoordinator())
                await Assert.ThrowsExactlyAsync<BsyncAccountResourcesInUseException>(() => coordinator.DeleteAccountAsync(account, cancellationToken: token));
            if (mode == "network-owner")
            {
                await using var foreground = await accounts.OpenWorkAsync(account, token);
                await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, account, cancellationToken: token);
                Assert.IsNull(await BsyncExecutionLease.TryAcquireAsync(metadata, "network-owner", TimeSpan.FromSeconds(30), cancellationToken: token));
                var local = await BsyncSqliteLocalStore<CrashNote>.OpenAsync(new() { DataSource = path, Collection = "notes" }, CrashJson.Default.CrashNote, token);
                var engine = new BsyncEngine<CrashNote>(local, new NoNetwork(), new BsyncHybridLogicalClock("foreground"), BsyncDocumentCloner.Json(CrashJson.Default.CrashNote));
                Assert.AreEqual("background", (await engine.GetAsync("seed", token))!.Current.Title);
                await engine.WriteAsync(new() { Id = "foreground", Title = "local write while network blocked" }, token);
                Assert.IsTrue((await engine.GetAsync("foreground", token))!.IsDirty);
            }
            else await Assert.ThrowsExactlyAsync<BsyncAccountResourcesInUseException>(() => accounts.OpenWorkAsync(account, token));
            await using var recovered = await CrashedProcess.KillAsync(process, token, path);
            BsyncAccountMaintenanceResult result;
            do
            {
                result = await runner.MaintainAsync(account, "plan", steps, TimeSpan.FromSeconds(5), (_, _) => Task.FromResult(false), cancellationToken: token);
                if (result.Outcome == BsyncMaintenanceOutcome.Busy) await Task.Delay(25, token); // Actual OS handle cleanup can lag process exit.
            } while (result.Outcome == BsyncMaintenanceOutcome.Busy);
            Assert.AreEqual(BsyncMaintenanceOutcome.Completed, result.Outcome);
            if (mode == "maintenance-checkpoint") Assert.AreEqual(2, (await catalog.ReadPageAsync("effects/", null, 10, token)).Count);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            await BsyncSqliteStorePool.DeleteDatabaseAsync(path); await BsyncSqliteStorePool.DeleteDatabaseAsync(path + ".catalog");
            await TestDirectory.DeleteAsync(root);
        }
    }

    private sealed class NoNetwork : IBsyncTransport<CrashNote>
    {
        public Task<BsyncPushResult<CrashNote>> PushAsync(BsyncPushRequest<CrashNote> request, CancellationToken cancellationToken = default) => throw new InvalidOperationException();
        public Task<BsyncPullResult<CrashNote>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) => throw new InvalidOperationException();
        public IAsyncEnumerable<BsyncStreamEvent<CrashNote>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => throw new InvalidOperationException();
    }
}
