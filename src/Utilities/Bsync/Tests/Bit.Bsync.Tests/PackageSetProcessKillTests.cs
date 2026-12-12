using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.Bsync.Tests.TestSupport;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class PackageSetProcessKillTests
{
    [TestMethod]
    [DataRow("stage", "before")]
    [DataRow("stage", "after")]
    [DataRow("activate", "before")]
    [DataRow("activate", "after")]
    public async Task RootAndActivationSurviveRealProcessDeath(string phase, string boundary)
    {
        var directory = Directory.CreateTempSubdirectory("bsync-set-kill-").FullName;
        var path = Path.Combine(directory, "metadata.db");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), "package-set", path, phase, boundary }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        try
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            Assert.IsTrue(line == "package-boundary", line ?? await process.StandardError.ReadToEndAsync(timeout.Token));
            await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token, path);
            await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, new("crash", "test", "account"));
            var locks = new BsyncFileBlobCacheLock(path + ".locks");
            var cache = new BsyncManagedBlobCache(new BsyncFileBlobCache(path + ".bytes"), metadata, locks, 1024, 1024);
            using var http = new HttpClient { BaseAddress = new("https://offline.invalid/") };
            var manager = new BsyncOfflinePackageManager(metadata, cache, new(metadata, cache, new(http)), locks, (_, _) => Task.FromResult(true));
            var expected = phase == "activate" && boundary == "after" ? "two" : "one";
            await using var snapshot = await manager.OpenActiveSetAsync("set");
            Assert.AreEqual(expected, snapshot.Revision);
            await using var content = await snapshot.OpenAsync("child", "item");
            Assert.AreEqual(expected == "one" ? 1 : 2, content!.ReadByte());
            var child = new BsyncOfflinePackageManifest(1, "child", "two", null, [new("item", Convert.ToHexStringLower(SHA256.HashData(new byte[] { 2 })), 1, true, [])]);
            await manager.StageSetAsync(new(1, "set", "two", null, [new("child", "two", BsyncOfflinePackageManager.GetManifestSha256(child))]), [child]);
            Assert.IsTrue(await manager.TryActivateSetAsync("set", "two"));
            Assert.IsEmpty((await manager.GetSetStatusAsync("set")).MissingRequired);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(true); await process.WaitForExitAsync(); }
            await BsyncSqliteStorePool.DeleteDatabaseAsync(path); await TestDirectory.DeleteAsync(directory);
        }
    }
}
