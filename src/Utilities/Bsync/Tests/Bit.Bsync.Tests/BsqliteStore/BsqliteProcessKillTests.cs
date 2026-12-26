using System.Diagnostics;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BsqliteStore;

/// <summary>
/// O8, as <see cref="Sqlite.ProcessKillTests"/> for the SQLite store: a separate process writes to a Bsqlite replica (the
/// file-system backend's native transport, as in Blazor Hybrid, on a rollback journal) and is terminated at an arbitrary
/// point. Every write it reported as committed must be present, every transaction all-or-nothing, and the file must pass
/// <c>PRAGMA integrity_check</c>. This covers process termination, not power loss, nor a browser tab closed mid-write.
/// </summary>
[TestClass]
public sealed class BsqliteProcessKillTests(TestContext output) : IDisposable
{
    private readonly BsqliteTestDatabase _database = new("replica.db");

    // The recovered database stays open until the test ends (see CrashedProcess).
    private CrashedProcess.Recovered? _recovered;

    public void Dispose()
    {
        _recovered?.Dispose();
        _database.Dispose();
    }

    [TestMethod(DisplayName = "O8 T16 T17 I01: every acknowledged local write on a Bsqlite replica survives a kill, with its pending intent")]
    [DataRow(3)]
    [DataRow(40)]
    [DataRow(150)]
    public async Task LocalWritesSurviveKill(int killAfter)
    {
        var lines = await RunAndKillAsync("bsqlite-writes", killAfter, "100000");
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
        await AssertIntegrityAsync();
        output.WriteLine($"acknowledged {acknowledged.Count}, found {all.Count}");
    }

    [TestMethod(DisplayName = "O8 T19 T20 I03: a page and its checkpoint on a Bsqlite replica are never split by a kill")]
    [DataRow(2)]
    [DataRow(25)]
    [DataRow(80)]
    public async Task PagesAreAtomicUnderKill(int killAfter)
    {
        const int size = 20;
        var lines = await RunAndKillAsync("bsqlite-pages", killAfter, "100000", size.ToString());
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
        await AssertIntegrityAsync();
        output.WriteLine($"acknowledged {lastAcknowledged}, committed {committed}");
    }

    private async Task<BsyncBsqliteLocalStore<Note>> OpenAsync()
    {
        var connection = await _database.SharedAsync();
        return await BsyncBsqliteLocalStore<Note>.OpenAsync(
            new BsyncBsqliteLocalStoreOptions { Connection = _ => ValueTask.FromResult(connection), Collection = "notes" },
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
        foreach (var argument in new[] { host, mode, _database.FilePath }.Concat(extra))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        try
        {
            var lines = new List<string>();
            // Only guards against a hang: each write syncs the rollback journal and the database to disk, so 150 of them take
            // several times as long as on the other stores, and a busy CI runner needed more than a minute.
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            while (lines.Count < killAfter)
            {
                var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
                if (line is null)
                {
                    Assert.Fail($"Host exited early: {await process.StandardError.ReadToEndAsync()}");
                }

                lines.Add(line);
            }

            // Recovery opens the file once the dead process has let go, rolling back a hot journal.
            _recovered = await CrashedProcess.KillAsync(process, timeout.Token, _database.FilePath);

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

    private async Task AssertIntegrityAsync()
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _database.FilePath, Pooling = false }.ToString());
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        Assert.AreEqual("ok", await command.ExecuteScalarAsync());
    }
}
