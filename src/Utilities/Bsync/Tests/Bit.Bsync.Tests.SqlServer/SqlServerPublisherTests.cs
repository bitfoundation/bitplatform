using System.Diagnostics;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>Task B3: server-originated writes through <see cref="IBsyncPublisher{TDocument}"/> on SQL Server.</summary>
[TestClass]
public sealed class SqlServerPublisherTests(TestContext output)
{
    private SqlServerDatabase _database = null!;

    [TestInitialize]

    public async Task InitializeAsync()
    {
        _database = await SqlServerDatabase.CreateAsync();
        await _database.ExecuteAsync("CREATE TABLE dbo.audit (id int IDENTITY PRIMARY KEY, what nvarchar(200) NOT NULL)");
    }

    [TestCleanup]

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static Note Projected(int i, string suffix = "") => new() { Id = $"p{i:00000}", Title = $"projection {i}{suffix}" };

    [TestMethod(DisplayName = "B3: rebuilding 10,000 unchanged documents appends no feed entries")]
    public async Task UnchangedRebuildAppendsNothing()
    {
        await using var authority = await _database.AuthorityAsync();
        var documents = Enumerable.Range(0, 10_000).Select(i => Projected(i)).ToList();

        var watch = Stopwatch.StartNew();
        var built = await authority.ReplaceScopeAsync("default", documents);
        var buildTime = watch.Elapsed;
        var head = await authority.GetHighestVersionAsync("default");
        watch.Restart();
        var rebuilt = await authority.ReplaceScopeAsync("default", Enumerable.Range(0, 10_000).Select(i => Projected(i)));
        var rebuildTime = watch.Elapsed;
        output.WriteLine($"build {buildTime.TotalSeconds:F1} s, unchanged rebuild {rebuildTime.TotalSeconds:F1} s");

        Assert.AreEqual(new BsyncPublishResult(10_000, 0, 0), built);
        Assert.AreEqual(new BsyncPublishResult(0, 10_000, 0), rebuilt);
        Assert.AreEqual(head, await authority.GetHighestVersionAsync("default"));
        Assert.AreEqual(10_000, await _database.ScalarAsync("SELECT count(*) FROM bsync.documents"));
    }

    [TestMethod(DisplayName = "B3 I10: a document removed by ReplaceScope reaches a replica as a tombstone, without a reset")]
    public async Task RemovalReachesReplicaWithoutReset()
    {
        await using var authority = await _database.AuthorityAsync();
        var replica = new TestReplica(InMemorySyncServerRef.Create(), "r", physicalClock: BsyncSystemPhysicalClock.Instance, transport: _ => new BsyncInProcessTransport<Note>(authority));
        await authority.ReplaceScopeAsync("default", [Projected(1), Projected(2), Projected(3)]);
        await replica.Engine.SyncAsync();

        await authority.ReplaceScopeAsync("default", [Projected(1), Projected(3, " changed")]);
        var result = await replica.Engine.SyncAsync();

        Assert.IsFalse(result.ResetPerformed);
        Assert.IsTrue((await replica.RecordAsync("p00002")).Current.Deleted);
        Assert.AreSequenceEqual(["p00001", "p00003"], (await replica.Engine.QueryAsync()).Select(n => n.Id).Order());
        Assert.AreEqual("projection 3 changed", (await replica.RecordAsync("p00003")).Current.Title);
    }

    [TestMethod(DisplayName = "B3 ADR-014 I01: a publisher write and a domain write in one transaction commit or roll back together")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PublisherEnlistsInCallerTransaction(bool commit)
    {
        await using var authority = await _database.AuthorityAsync();
        var hints = new List<BsyncAuthorityCommit>();
        authority.Committed += hints.Add;
        await using var connection = await _database.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        await authority.AcquirePublicationLockAsync("default", transaction);
        await using (var audit = new SqlCommand("INSERT INTO dbo.audit (what) VALUES ('price changed')", connection, transaction))
        {
            await audit.ExecuteNonQueryAsync();
        }

        var published = await authority.UpsertAsync("default", new Note { Id = "price", Title = "12.50" }, transaction);
        if (commit)
        {
            transaction.Commit();
            authority.NotifyCommitted(new BsyncAuthorityCommit("default", ["price"]));
        }
        else
        {
            transaction.Rollback();
        }

        Assert.AreEqual(new BsyncPublishResult(1, 0, 0), published);
        Assert.AreEqual(commit ? 1 : 0, await _database.ScalarAsync("SELECT count(*) FROM dbo.audit"));
        Assert.AreEqual(commit, await authority.GetAsync(BsyncCallContext.Anonymous, "price") is not null);
        Assert.AreEqual(commit ? 1 : 0, await authority.GetHighestVersionAsync("default"));
        Assert.AreEqual(commit ? 1 : 0, hints.Count); // no hint for uncommitted work
    }

    [TestMethod(DisplayName = "B3 I13: a publisher commit outside a caller's transaction is announced")]
    public async Task PublisherCommitIsAnnounced()
    {
        await using var authority = await _database.AuthorityAsync();
        var hints = new List<BsyncAuthorityCommit>();
        authority.Committed += hints.Add;

        await authority.UpsertAsync("default", new Note { Id = "n1", Title = "x" });
        await authority.UpsertAsync("default", new Note { Id = "n1", Title = "x" });

        Assert.AreSequenceEqual(["n1"], Assert.ContainsSingle(hints).Ids); // the unchanged republish announces nothing
    }

    [TestMethod]
    public async Task PublicationLockSerializesAnotherConnectionWithoutPublishingOrNotifying()
    {
        await using var authority = await _database.AuthorityAsync();
        await using var other = await _database.AuthorityAsync(connectionString: _database.SecondProcessConnectionString);
        var hints = new List<BsyncAuthorityCommit>(); authority.Committed += hints.Add;
        await using var connection = await _database.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        await authority.AcquirePublicationLockAsync("default", transaction);
        var waiting = other.UpsertAsync("default", new Note { Id = "next", Title = "committed after release" });
        await Task.Delay(100);
        Assert.IsFalse(waiting.IsCompleted);
        Assert.IsEmpty(hints);
        await transaction.RollbackAsync();
        Assert.AreEqual(1, (await waiting.WaitAsync(TimeSpan.FromSeconds(10))).Written);
        Assert.AreEqual(1, await authority.GetHighestVersionAsync("default"));
    }
}
