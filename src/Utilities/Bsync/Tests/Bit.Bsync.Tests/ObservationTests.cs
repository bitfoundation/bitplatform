using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>I03 I15 I16: observers see each committed transaction once, after commit; disposal stops delivery.</summary>
[TestClass]
public sealed class ObservationTests
{
    [TestMethod(DisplayName = "I16: local writes, pull pages and push metadata are each reported once per commit")]
    public async Task ReportsEachCommit()
    {
        var server = InMemorySyncServerRef.Create();
        var writer = new TestReplica(server, "w");
        for (var i = 0; i < 5; i++)
        {
            await writer.Engine.WriteAsync(new Note { Id = $"r{i}" });
        }

        await writer.Engine.SyncAsync();

        var client = new TestReplica(server, "a", options: new BsyncOptions<Note> { PullBatchSize = 3 });
        var seen = new List<BsyncChange>();
        using var _ = client.Engine.Observe(seen.Add);

        await client.Engine.WriteAsync(new Note { Id = "local" });
        await client.Engine.SyncAsync();

        Assert.AreEqual(BsyncChangeKind.Local, seen[0].Kind);
        Assert.AreSequenceEqual(["local"], seen[0].Ids);
        Assert.AreSequenceEqual([3, 2], seen.Where(c => c.Kind == BsyncChangeKind.Remote).Select(c => c.Ids.Count));
        Assert.AreSequenceEqual(["r0", "r1", "r2", "r3", "r4"], seen.Where(c => c.Kind == BsyncChangeKind.Remote).SelectMany(c => c.Ids));
        Assert.AreEqual(2, seen.Count(c => c.Kind == BsyncChangeKind.Sync)); // operation prepared, then acknowledged
        AssertEx.All(seen, c => Assert.IsNotEmpty(c.Ids));
    }

    [TestMethod(DisplayName = "I03: observers run after the commit is visible")]
    public async Task ObserverSeesCommittedState()
    {
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        string? observedTitle = null;
        using var _ = client.Engine.Observe(change => observedTitle = client.Engine.GetAsync(change.Ids[0]).Result?.Current.Title);

        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "committed" });

        Assert.AreEqual("committed", observedTitle);
    }

    [TestMethod(DisplayName = "I16: a sync that changes nothing reports nothing")]
    public async Task NoChangeNoNotification()
    {
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        var count = 0;
        using var _ = client.Engine.Observe(_ => count++);

        await client.Engine.SyncAsync();
        await client.Engine.DeleteAsync("unknown");

        Assert.AreEqual(0, count);
    }

    [TestMethod(DisplayName = "I15: a throwing observer does not affect replication and its error is reported")]
    public async Task ThrowingObserverIsIsolated()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a");
        var errors = new List<Exception>();
        var healthy = 0;
        using var bad = client.Engine.Observe(_ => throw new InvalidOperationException("ui bug"), errors.Add);
        using var good = client.Engine.Observe(_ => healthy++);

        await client.Engine.WriteAsync(new Note { Id = "n1" });
        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual("n1", server.Get("n1").Id);
        Assert.AreEqual(healthy, errors.Count);
        Assert.IsTrue(healthy >= 3);
    }

    [TestMethod(DisplayName = "I15: disposing a subscription stops delivery, and disposing twice is harmless")]
    public async Task DisposeStops()
    {
        var client = new TestReplica(InMemorySyncServerRef.Create(), "a");
        var count = 0;
        var subscription = client.Engine.Observe(_ => count++);

        await client.Engine.WriteAsync(new Note { Id = "n1" });
        subscription.Dispose();
        subscription.Dispose();
        await client.Engine.WriteAsync(new Note { Id = "n2" });

        Assert.AreEqual(1, count);
    }

    [TestMethod(DisplayName = "I10 I14: records marked missing after a reset are reported as remote changes")]
    public async Task ResetMissingReported()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a");
        var backup = server.Server.CreateBackup();
        await client.Engine.WriteAsync(new Note { Id = "lost" });
        await client.Engine.SyncAsync();
        server.Restore(backup);

        var seen = new List<BsyncChange>();
        using var _ = client.Engine.Observe(seen.Add);
        await client.Engine.SyncAsync();

        Assert.Contains(c => c.Kind == BsyncChangeKind.Remote && c.Ids.SequenceEqual(["lost"]), seen);
    }
}
