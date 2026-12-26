using System.Collections.Concurrent;
using System.Diagnostics;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>#16054: servers that keep their feeds through EF Core on one PostgreSQL database tell each other about commits.</summary>
[TestClass]
public sealed class PostgreSqlEntityFrameworkCommitHintsTests
{
    private static readonly TimeSpan NoPoll = TimeSpan.Zero;

    private PostgresDatabase _database = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _database = await PostgresDatabase.CreateAsync();
        await using var db = new BsyncTablesDb(new DbContextOptionsBuilder<BsyncTablesDb>().UseNpgsql(_database.ConnectionString).Options);
        await db.Database.EnsureCreatedAsync();
    }

    [TestCleanup]
    public async Task DisposeAsync() => await _database.DisposeAsync();

    [TestMethod(DisplayName = "#16054: a write through one server reaches the other's subscribers within a second, once, and is not echoed")]
    public async Task CommitsReachTheOtherServerAtOnce()
    {
        await using var first = Server(NoPoll);
        await using var second = Server(NoPoll);
        var (writer, writerHeard) = Listen(first);
        var (reader, readerHeard) = Listen(second);
        await ConnectAsync(writer, readerHeard);
        await ConnectAsync(reader, writerHeard);
        await Task.Delay(300);
        writerHeard.Clear();
        readerHeard.Clear();

        var elapsed = Stopwatch.StartNew();
        await PushAsync(writer, "n1");
        await UntilAsync(() => !readerHeard.IsEmpty, TimeSpan.FromSeconds(1), "The other server heard nothing.");
        Assert.IsLessThan(TimeSpan.FromSeconds(1), elapsed.Elapsed);
        await Task.Delay(500);

        Assert.AreEqual(1, readerHeard.Count);
        Assert.IsTrue(readerHeard.TryPeek(out var commit) && commit.Scope == "tenant" && commit.Ids.Count == 0);
        Assert.AreEqual(1, writerHeard.Count, "The writing server hears its own commit once.");
        Assert.IsTrue(writerHeard.TryPeek(out var own) && own.Ids.SequenceEqual(["n1"]));

        // A publisher's write, and a caller's transaction reported after its commit, with or without ids; another process's commit is not sent on.
        readerHeard.Clear();
        await writer.UpsertAsync("tenant", new Note { Id = "n2" });
        await UntilAsync(() => readerHeard.Count == 1, TimeSpan.FromSeconds(1), "A published document was not announced.");
        writer.NotifyCommitted(new BsyncAuthorityCommit("other-tenant", ["n3"]));
        await UntilAsync(() => readerHeard.Any(c => c.Scope == "other-tenant"), TimeSpan.FromSeconds(1), "A caller's transaction was not announced.");
        writer.NotifyCommitted(new BsyncAuthorityCommit("rebuilt", []));
        await UntilAsync(() => readerHeard.Any(c => c.Scope == "rebuilt"), TimeSpan.FromSeconds(1), "A caller's transaction reported without ids was not announced.");
        writer.NotifyCommitted(new BsyncAuthorityCommit("bridged", []) { IsRemote = true });
        await Task.Delay(500);
        Assert.IsFalse(readerHeard.Any(c => c.Scope == "bridged"));
    }

    [TestMethod(DisplayName = "#16054: commits still arrive while the listening connection is silent, and at once again after it is replaced")]
    public async Task SilentListenerLosesNothing()
    {
        var server = new NpgsqlConnectionStringBuilder(_database.ConnectionString);
        await using var proxy = new SilencingProxy(server.Host!, server.Port);
        await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(_database.ConnectionString) { Host = "127.0.0.1", Port = proxy.Port }.ToString());
        var logs = new CapturingLoggerProvider();
        await using var first = Server(NoPoll);
        await using var second = Server(TimeSpan.FromSeconds(1), source, logs);
        var writer = Authority(first);
        var (_, heard) = Listen(second);
        await ConnectAsync(writer, heard);

        proxy.SilenceOpenConnections();
        await Task.Delay(1500); // the poll has seen the writes so far
        heard.Clear();
        await PushAsync(writer, "silent");
        await UntilAsync(() => !heard.IsEmpty, TimeSpan.FromSeconds(5), "The poll did not find the commit.");

        await UntilAsync(() => logs.Warnings.Any(w => w.Contains("commit listener", StringComparison.Ordinal)), TimeSpan.FromSeconds(30), "The silent connection was not noticed.");
    }

    [TestMethod(DisplayName = "#16054: disposing the relay sends everything published, also while an earlier batch is still being sent")]
    public async Task DisposingTheRelayFinishesEverySend()
    {
        // The first connection opens only when the test lets it; any other one opens at once.
        var opening = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var connections = 0;
        var builder = new NpgsqlDataSourceBuilder(_database.ConnectionString);
        builder.UsePhysicalConnectionInitializer(_ => throw new NotSupportedException(), async _ =>
        {
            if (Interlocked.Increment(ref connections) == 1)
            {
                await opening.Task;
            }
        });
        await using var slow = builder.Build();
        await using var listening = Relay(_database.DataSource);
        var heard = new ConcurrentQueue<string>();
        using var subscription = listening.GetRequiredService<IBsyncCommitRelay>().Subscribe("notes", heard.Enqueue);
        await using (var probing = Relay(_database.DataSource))
        {
            for (var i = 0; heard.IsEmpty; i++)
            {
                Assert.IsLessThan(300, i, "The listener did not start.");
                probing.GetRequiredService<IBsyncCommitRelay>().Publish("notes", "probe");
                await Task.Delay(100);
            }
        }

        var sending = Relay(slow);
        var relay = sending.GetRequiredService<IBsyncCommitRelay>();
        relay.Publish("notes", "first");
        await UntilAsync(() => Volatile.Read(ref connections) == 1, TimeSpan.FromSeconds(5), "The first batch was not sent.");
        relay.Publish("notes", "second");
        var disposing = sending.DisposeAsync().AsTask();
        await Task.Delay(1000);
        Assert.IsFalse(disposing.IsCompleted, "The first batch is still being sent.");
        opening.SetResult();
        await disposing;
        await UntilAsync(() => heard.Contains("first") && heard.Contains("second"), TimeSpan.FromSeconds(2), "A published commit was not sent.");

        static ServiceProvider Relay(NpgsqlDataSource source)
        {
            var services = new ServiceCollection();
            services.AddBitBsyncServerServices(bsync => bsync.UsePostgreSqlCommitHints(source, "relay_test"));
            return services.BuildServiceProvider();
        }
    }

    private ServiceProvider Server(TimeSpan poll, NpgsqlDataSource? listening = null, CapturingLoggerProvider? logs = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging =>
        {
            if (logs is not null)
            {
                logging.AddProvider(logs);
            }
        });
        services.AddDbContextFactory<BsyncTablesDb>(options => options.UseNpgsql(_database.ConnectionString));
        services.AddBitBsyncServerServices(bsync => bsync
            .UseEntityFrameworkCore<BsyncTablesDb>(configure: options => (BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>)options with { CommitPollInterval = poll })
            .UsePostgreSqlCommitHints(listening ?? _database.DataSource)
            .AddCollection<Note>("notes", NoteJsonContext.Default));
        return services.BuildServiceProvider();
    }

    private static BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb> Authority(IServiceProvider server) =>
        (BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>)server.GetRequiredService<IBsyncAuthority<Note>>();

    private static (BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb> Authority, ConcurrentQueue<BsyncAuthorityCommit> Heard) Listen(IServiceProvider server)
    {
        var authority = Authority(server);
        var heard = new ConcurrentQueue<BsyncAuthorityCommit>();
        authority.Committed += heard.Enqueue;
        return (authority, heard);
    }

    /// <summary>Writes until the other server's listener is up.</summary>
    private static async Task ConnectAsync(BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb> writer, ConcurrentQueue<BsyncAuthorityCommit> heard)
    {
        heard.Clear();
        for (var i = 0; heard.IsEmpty; i++)
        {
            Assert.IsLessThan(100, i, "The listener did not start.");
            await PushAsync(writer, $"connect-{Guid.NewGuid():N}");
            await Task.Delay(100);
        }
    }

    private static async Task PushAsync(BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb> authority, string id)
    {
        var note = new Note { Id = id, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") };
        var result = await authority.PushAsync(BsyncCallContext.Anonymous with { Scope = "tenant" }, new BsyncPushRequest<Note>([new BsyncPushOperation<Note>(Guid.NewGuid().ToString("N"), id, null, note)]));
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, result.Outcomes[0].Kind);
    }

    private static async Task UntilAsync(Func<bool> condition, TimeSpan limit, string message)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.IsTrue(elapsed.Elapsed < limit, message);
            await Task.Delay(10);
        }
    }
}
