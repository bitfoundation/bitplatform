using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>
/// Deleting one account's <c>UseSqlite</c> replica closes only that file's connections. It used to call
/// <c>SqliteConnection.ClearAllPools()</c>, which also closed connections other replicas (and the application's own
/// SQLite) were using at that moment: their writes failed with a disposed <c>sqlite3</c> handle or, from a pooled handle
/// torn down mid-transaction, with "cannot start a transaction within a transaction".
/// </summary>
[TestClass]
public sealed class SqliteReplicaDeletionIsolationTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("bsync-delete-isolation-").FullName;

    public void Dispose() => TestDirectory.Delete(_directory);

    [TestMethod(DisplayName = "G3: deleting one account's SQLite replica keeps other databases' pooled connections")]
    public async Task DeletingAReplicaKeepsOtherPools()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(new Uri("http://127.0.0.1:9/"), _ => new HttpClient())
            .UseSqlite(Path.Combine(_directory, "replicas"))
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { StartReplication = false }));
        await using var provider = services.BuildServiceProvider();
        var session = provider.GetRequiredService<BsyncSession<Note>>();
        await (await session.GetEngineAsync("alice")).WriteAsync(new Note { Id = "a1" });

        // The application's own pooled SQLite connection to another file (for example EF Core's).
        var connectionString = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = Path.Combine(_directory, "app.db"), Pooling = true }.ToString();
        SQLitePCL.sqlite3 before;
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(connectionString))
        {
            await connection.OpenAsync();
            before = connection.Handle!;
        }

        await session.DeleteReplicaAsync("alice");

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(connectionString))
        {
            await connection.OpenAsync();
            // A process-wide pool clear would have closed the idle handle; the replica's deletion must leave it pooled.
            Assert.AreSame(before, connection.Handle);
        }

        Assert.IsEmpty(Directory.EnumerateFiles(Path.Combine(_directory, "replicas"), "*alice*"));
        Microsoft.Data.Sqlite.SqliteConnection.ClearPool(new Microsoft.Data.Sqlite.SqliteConnection(connectionString));
    }

    [TestMethod(DisplayName = "G3: deleting one account's SQLite replica never disturbs writes to another SQLite database")]
    public async Task DeletingAReplicaLeavesOtherDatabasesWritable()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(new Uri("http://127.0.0.1:9/"), _ => new HttpClient())
            .UseSqlite(Path.Combine(_directory, "replicas"))
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { StartReplication = false }));
        await using var provider = services.BuildServiceProvider();
        var session = provider.GetRequiredService<BsyncSession<Note>>();

        // Another database of the same process, written concurrently the whole time (another collection, or the app's own).
        var otherPath = Path.Combine(_directory, "other.db");
        var other = await BsyncSqliteLocalStore<Note>.OpenAsync(new BsyncSqliteLocalStoreOptions { DataSource = otherPath, Collection = "other" }, NoteJsonContext.Default.Note);
        await other.UpdateAsync([new("counter", _ => new BsyncRecord<Note>(new Note { Id = "counter" }, null, true) { LocalRevision = 0 })]);
        using var stop = new CancellationTokenSource();
        var increments = 0;
        var writing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                await other.UpdateAsync([new("counter", r => r! with { LocalRevision = r.LocalRevision + 1 })]);
                Interlocked.Increment(ref increments);
                writing.TrySetResult();
            }
        })).ToArray();

        try
        {
            // On a busy machine the thread pool may start the writers only after every deletion is done. A writer that
            // fails ends the wait too, and rethrows below.
            await Task.WhenAny([writing.Task, .. writers]);
            for (var round = 0; round < 10; round++)
            {
                var account = $"user{round}";
                await (await session.GetEngineAsync(account)).WriteAsync(new Note { Id = $"n{round}" });
                await session.DeleteReplicaAsync(account);
                Assert.IsEmpty(Directory.EnumerateFiles(Path.Combine(_directory, "replicas"), $"*{account}*"));

                // Deleting accounts that are not open goes straight to the storage: many quick deletions widen the
                // window in which a process-wide pool clear would hit a connection the writers are using.
                for (var gone = 0; gone < 300; gone++)
                {
                    await session.DeleteReplicaAsync($"gone{round}-{gone}");
                }
            }
        }
        finally
        {
            await stop.CancelAsync();
        }

        // A writer that failed rethrows here.
        await Task.WhenAll(writers);
        Assert.IsGreaterThan(0, increments);
        Assert.AreEqual(increments, (await other.GetAsync("counter"))!.LocalRevision);
        BsyncSqliteStorePool.Release(otherPath);
    }
}
