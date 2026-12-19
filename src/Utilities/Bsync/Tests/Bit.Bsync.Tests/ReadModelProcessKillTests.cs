using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.Bsync.Tests.TestSupport;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class ReadModelProcessKillTests
{
    [TestMethod]
    public async Task AnotherProcessReaderProtectsRetiredRowsUntilActualProcessDeath()
    {
        var root = Directory.CreateTempSubdirectory("bsync-readmodel-kill-").FullName;
        var path = Path.Combine(root, "metadata.db");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), "read-model-reader", path }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null) Assert.Fail("Crash host exited early: " + await process.StandardError.ReadToEndAsync(timeout.Token));
            Assert.AreEqual("reader-held", line);
            var account = new BsyncAccountScope("crash", "test", "account");
            await using var store = await BsyncSqliteOrchestrationStore.OpenAsync(path, account, cancellationToken: timeout.Token);
            var model = new BsyncLocalReadModel(store, "tasks", account, new BsyncFileAccountResourceLock(path + ".lifetimes"));
            var protectedPage = await model.CollectRetiredAsync(rowLimit: 17, cancellationToken: timeout.Token);
            Assert.AreEqual(1, protectedPage.ProtectedGenerations);
            Assert.AreEqual(0, protectedPage.RemovedRows);
            Assert.IsTrue(await store.TryWriteAsync([new BsyncOrchestrationMutation("foreground/local-work", null, "pending")], cancellationToken: timeout.Token));
            await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token, path);
            var removed = 0;
            while (removed < 130)
            {
                var page = await model.CollectRetiredAsync(rowLimit: 17, cancellationToken: timeout.Token);
                Assert.IsInRange(0, 17, page.RemovedRows); removed += page.RemovedRows;
                // Collection probes physical ownership without waiting. A fixed number of immediate
                // probes is not a progress guarantee, even after the former reader process has exited.
                // Keep the original deadline and require every retired row to be reclaimed.
                if (page.RemovedRows == 0) await Task.Delay(10, timeout.Token);
            }
            Assert.AreEqual(130, removed);
            Assert.AreEqual("pending", (await store.ReadAsync("foreground/local-work", timeout.Token))!.Payload);
            await using var active = (await model.OpenActiveAsync(timeout.Token))!;
            Assert.ContainsSingle((await active.ReadPageAsync(10, cancellationToken: timeout.Token)).Rows);
            Assert.AreEqual("new", (await model.GetStatusAsync(timeout.Token)).Active!.SourceVersion);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            await BsyncSqliteStorePool.DeleteDatabaseAsync(path); await TestDirectory.DeleteAsync(root);
        }
    }
}
