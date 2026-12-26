using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>The connection that listens for other instances' commits (P7), and what <c>UsePostgreSql</c> sets up for it.</summary>
[TestClass]
public sealed class PostgreSqlCommitListenerTests
{
    private PostgresDatabase _database = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _database = await PostgresDatabase.CreateAsync();

    [TestCleanup]
    public async Task DisposeAsync() => await _database.DisposeAsync();

    [TestMethod(DisplayName = "P7: a listening connection that goes silent without being closed is noticed, logged and replaced")]
    public async Task SilentConnectionIsReplaced()
    {
        var server = new NpgsqlConnectionStringBuilder(_database.ConnectionString);
        await using var proxy = new SilencingProxy(server.Host!, server.Port);
        await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(_database.ConnectionString)
        {
            Host = "127.0.0.1",
            Port = proxy.Port,
        }.ToString());
        var logs = new CapturingLoggerProvider();
        await using var listening = await _database.AuthorityAsync(source: source, configure: o => o with { Logger = logs.CreateLogger("listener") });
        await using var writing = await _database.AuthorityAsync();
        var heard = 0;
        listening.Committed += _ => Interlocked.Increment(ref heard);
        await WriteUntilHeardAsync(TimeSpan.FromSeconds(15));

        proxy.SilenceOpenConnections();
        Interlocked.Exchange(ref heard, 0);
        await writing.UpsertAsync("tenant", new Note { Id = "silent" });
        await Task.Delay(1000);
        Assert.AreEqual(0, Volatile.Read(ref heard), "The silenced connection delivers nothing.");

        await WriteUntilHeardAsync(TimeSpan.FromSeconds(45));
        Assert.IsNotEmpty(logs.Warnings.Where(w => w.Contains("commit listener", StringComparison.Ordinal)));

        async Task WriteUntilHeardAsync(TimeSpan limit)
        {
            var deadline = DateTime.UtcNow + limit;
            for (var i = 0; Volatile.Read(ref heard) == 0; i++)
            {
                Assert.IsTrue(DateTime.UtcNow < deadline, $"No commit of the other instance was heard within {limit}.");
                await writing.UpsertAsync("tenant", new Note { Id = $"n{i}" });
                await Task.Delay(500);
            }
        }
    }

    [TestMethod(DisplayName = "P7: UsePostgreSql gives the authority the container's logger, and configure changes single options with a with expression")]
    public async Task UsePostgreSqlPassesTheLogger()
    {
        var logs = new CapturingLoggerProvider();
        BsyncPostgreSqlSyncAuthorityOptions<Note>? configured = null;
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(logs));
        services.AddBitBsyncServerServices(bsync => bsync
            .UsePostgreSql(_database.DataSource, options => configured = (BsyncPostgreSqlSyncAuthorityOptions<Note>)options with { CrossInstanceHints = false })
            .AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var provider = services.BuildServiceProvider();
        var authority = (BsyncPostgreSqlSyncAuthority<Note>)provider.GetRequiredService<IBsyncAuthority<Note>>();
        authority.Committed += _ => throw new InvalidOperationException("a broken subscriber");

        await authority.UpsertAsync("tenant", new Note { Id = "n1" });

        Assert.IsNotNull(configured);
        Assert.IsFalse(configured.CrossInstanceHints);
        Assert.AreEqual("notes", configured.Collection);
        Assert.IsNotEmpty(logs.Warnings.Where(w => w.Contains("commit subscriber failed", StringComparison.Ordinal)));
    }
}
