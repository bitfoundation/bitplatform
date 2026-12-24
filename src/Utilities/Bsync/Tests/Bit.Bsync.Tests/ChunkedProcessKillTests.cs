using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.Bsync.Tests.TestSupport;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class ChunkedProcessKillTests
{
    [TestMethod]
    [DataRow("before", false)]
    [DataRow("after", false)]
    [DataRow("before", true)]
    [DataRow("after", true)]
    public async Task PublicationAndScrubSurviveRealProcessDeath(string boundary, bool scrub)
    {
        var directory = Directory.CreateTempSubdirectory("bsync-chunk-kill-").FullName;
        var path = Path.Combine(directory, "metadata.db");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll"), scrub ? "chunked-scrub" : "chunked-publication", path, boundary }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null) Assert.Fail("Crash host exited early: " + await process.StandardError.ReadToEndAsync(timeout.Token));
            Assert.AreEqual("chunk-publication", line);
            await using var recovered = await CrashedProcess.KillAsync(process, timeout.Token, path);
            var account = new BsyncAccountScope("crash", "test", "account");
            await using var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, account);
            var cache = new BsyncChunkedEncryptedBlobCache(new BsyncBlobCacheChunkStore(new BsyncFileBlobCache(path + ".chunks")), metadata,
                new BsyncFileBlobCacheLock(path + ".operations"), new BsyncFileAccountResourceLock(path + ".lifetimes"), new Keys(), new(account, "chunks", 2), new BsyncPlatformBlobEncryption());
            var bytes = new byte[1048700]; Array.Fill(bytes, (byte)7); var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (scrub)
            {
                var progress = await cache.ScrubAsync(hash, TimeSpan.FromSeconds(10), 1048576, cancellationToken: timeout.Token);
                Assert.AreEqual(boundary == "before" ? 1 : 2, progress.VerifiedChunks);
                Assert.AreEqual(boundary == "before" ? BsyncChunkScrubStatus.Deferred : BsyncChunkScrubStatus.Complete, progress.Status);
            }
            else if (boundary == "before") Assert.IsTrue(await cache.CompletePartialAsync(hash, timeout.Token));
            else Assert.AreEqual(0, await cache.PartialLengthAsync(hash, timeout.Token));
            await cache.CollectAsync(cancellationToken: timeout.Token);
            Assert.AreEqual(bytes.Length + 56, await cache.GetStoredBytesAsync(timeout.Token));
            await using var read = (await cache.OpenReadAsync(hash, timeout.Token))!;
            Assert.AreEqual(hash, Convert.ToHexStringLower(await SHA256.HashDataAsync(read, timeout.Token)));
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
            await BsyncSqliteStorePool.DeleteDatabaseAsync(path); await TestDirectory.DeleteAsync(directory);
        }
    }
    private sealed class Keys : IBsyncLocalKeyProvider
    {
        public ValueTask<BsyncLocalKeyAccess> AcquireAsync(BsyncLocalKeyReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(BsyncLocalKeyAccess.Available(reference, Enumerable.Repeat((byte)reference.Version, 32).ToArray()));
    }
}
