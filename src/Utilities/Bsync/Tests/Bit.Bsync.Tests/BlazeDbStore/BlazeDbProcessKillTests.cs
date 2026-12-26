using System.Diagnostics;
using Bit.BlazeDb;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>
/// O19, as <see cref="Sqlite.ProcessKillTests"/> for the SQLite store: a separate process writes to a BlazeDb replica on
/// BlazeDb's file backend (desktop and Blazor Hybrid) and is terminated at an arbitrary point. Every write it reported as
/// committed must be present (the store acknowledges only after BlazeDb's flush), every transaction all-or-nothing, and
/// BlazeDb's integrity check must find nothing. This covers process termination, not power loss, nor a browser tab closed
/// mid-write.
/// </summary>
[TestClass]
public sealed class BlazeDbProcessKillTests(TestContext output) : IAsyncDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bsync-blazedb-tests", Guid.NewGuid().ToString("N"));
    private BlazeDbDatabase? _database;
    private BlazeDbFileStorage? _storage;

    public async ValueTask DisposeAsync()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }

        _storage?.Dispose();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [TestMethod(DisplayName = "O19 T16 T17 I01: every acknowledged local write on a BlazeDb replica survives a kill, with its pending intent")]
    [DataRow(3)]
    [DataRow(40)]
    [DataRow(150)]
    public async Task LocalWritesSurviveKill(int killAfter)
    {
        var lines = await RunAndKillAsync("blazedb-writes", killAfter, "100000");
        var acknowledged = lines.Select(l => l.Split(' ')).Select(p => (Index: int.Parse(p[1]), Stamp: BsyncHlcTimestamp.Parse(p[2]))).ToList();
        Assert.IsTrue(acknowledged.Count >= killAfter);

        var store = await OpenAsync();
        foreach (var (index, stamp) in acknowledged)
        {
            var record = await store.GetAsync($"w{index:D6}");
            Assert.IsNotNull(record);
            Assert.IsTrue(record!.IsDirty);
            Assert.AreEqual(1, record.LocalRevision);
            Assert.AreEqual(stamp, record.Current.UpdatedAt);
        }

        // Writes committed but not yet reported may also exist; they must be complete records.
        var all = await store.QueryAsync();
        AssertEx.All(all, n => Assert.AreEqual(200, n.Title.Length));
        Assert.AreEqual(all.Count, await store.CountDirtyAsync());
        Assert.IsTrue(await store.GetClockHighWaterAsync() >= acknowledged.Max(a => a.Stamp));
        Assert.AreEqual(0, _database!.VerifyIntegrity().Count);
        output.WriteLine($"acknowledged {acknowledged.Count}, found {all.Count}");
    }

    [TestMethod(DisplayName = "O19 T19 T20 I03: a page and its checkpoint on a BlazeDb replica are never split by a kill")]
    [DataRow(2)]
    [DataRow(25)]
    [DataRow(80)]
    public async Task PagesAreAtomicUnderKill(int killAfter)
    {
        const int size = 20;
        var lines = await RunAndKillAsync("blazedb-pages", killAfter, "100000", size.ToString());
        var lastAcknowledged = lines.Select(l => int.Parse(l.Split(' ')[1])).Max();

        var store = await OpenAsync();
        var cursor = await store.GetCursorAsync();
        var committed = int.Parse(cursor.Checkpoint.Value!["cp".Length..]);
        Assert.IsTrue(committed >= lastAcknowledged);

        var byBatch = (await store.QueryAsync())
            .GroupBy(n => int.Parse(n.Id[1..7]))
            .ToDictionary(g => g.Key, g => g.Count());
        Assert.AreSequenceEqual(Enumerable.Range(0, committed + 1), byBatch.Keys.Order());
        AssertEx.All(byBatch.Values, count => Assert.AreEqual(size, count));
        Assert.AreEqual(0, _database!.VerifyIntegrity().Count);
        output.WriteLine($"acknowledged {lastAcknowledged}, committed {committed}");
    }

    /// <summary>
    /// Opens the replica the killed process wrote, as a restarted app would. Windows releases a killed process's file
    /// handles shortly after it reports the exit, so the writer lock is retried for a while.
    /// </summary>
    private async Task<BsyncBlazeDbLocalStore<Note>> OpenAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            try
            {
                _storage = new BlazeDbFileStorage(_folder);
                break;
            }
            catch (BlazeDbDatabaseLockedException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(50);
            }
        }

        _database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = _storage }.AddBsyncReplicaTables());
        return await BsyncBlazeDbLocalStore<Note>.OpenAsync(
            new BsyncBlazeDbLocalStoreOptions { Database = _database, Collection = "notes" },
            NoteJsonContext.Default.Note);
    }

    private async Task<List<string>> RunAndKillAsync(string mode, int killAfter, params string[] extra)
    {
        var host = Path.Combine(AppContext.BaseDirectory, "Bit.Bsync.Tests.CrashHost.dll");
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in new[] { host, mode, _folder }.Concat(extra))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        try
        {
            var lines = new List<string>();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            while (lines.Count < killAfter)
            {
                var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
                if (line is null)
                {
                    Assert.Fail($"Host exited early: {await process.StandardError.ReadToEndAsync()}");
                }

                lines.Add(line);
            }

            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(timeout.Token);

            // Lines already buffered before the kill are also acknowledged commits.
            while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } rest)
            {
                if (rest.StartsWith("committed ", StringComparison.Ordinal))
                {
                    lines.Add(rest);
                }
            }

            return lines;
        }
        finally
        {
            // A failure above (the timeout, say) must not leave the host writing and holding the test's files.
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
        }
    }
}
