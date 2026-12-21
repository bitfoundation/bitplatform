using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>Task H: the server can record which content each replica reached.</summary>
[TestClass]
public sealed class ReplicaAuditTests
{
    [TestMethod(DisplayName = "H: a completed pull records the replica's checkpoint once per new checkpoint; replicas that do not identify themselves are not recorded")]
    public async Task AcknowledgementsAreRecorded()
    {
        var server = InMemorySyncServerRef.Create();
        var audit = new BsyncInMemorySyncReplicaAudit();
        await using var host = await SyncTestHost.StartAsync(new RefAuthority(server), replicaAudit: audit);
        var writer = new TestReplica(server, "writer", transport: _ => host.Transport());
        var reader = new TestReplica(server, "reader", transport: _ => host.Transport());

        await writer.Engine.WriteAsync(new Note { Id = "n1" });
        await writer.Engine.SyncAsync();
        await reader.Engine.SyncAsync();
        await reader.Engine.SyncAsync(); // nothing new: not recorded again
        var first = (await reader.Store.GetCursorAsync()).Checkpoint.Value;
        await writer.Engine.WriteAsync(new Note { Id = "n2" });
        await writer.Engine.SyncAsync();
        await reader.Engine.SyncAsync();
        var second = (await reader.Store.GetCursorAsync()).Checkpoint.Value;
        await host.Transport().PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10)); // an older client: no replica id

        var acknowledgements = await audit.GetAsync("reader"); // the clock node id of the reader

        Assert.AreSequenceEqual([first, second], acknowledgements.Select(a => a.Checkpoint));
        AssertEx.All(acknowledgements, a => Assert.AreEqual(("notes", "default"), (a.Collection, a.Scope)));
        Assert.AreNotEqual(first, second);
        Assert.IsEmpty(await audit.GetAsync(string.Empty));
    }

    [TestMethod(DisplayName = "H: replica ids come from clients, so retention purges acknowledgements older than ReplicaAuditHorizon")]
    public async Task RetentionPurgesOldAcknowledgements()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.Parse("2026-01-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var audit = new BsyncInMemorySyncReplicaAudit();
        var server = InMemorySyncServerRef.Create();
        await using var host = await SyncTestHost.StartAsync(new RefAuthority(server), replicaAudit: audit, time: time);

        // A caller that invents a replica id for every pull adds one acknowledgement each time.
        for (var i = 0; i < 20; i++)
        {
            await host.Transport().PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10) { Replica = $"invented-{i}" });
        }

        time.Advance(TimeSpan.FromDays(31));
        await host.Transport().PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10) { Replica = "recent" });
        var retention = new BsyncRetention(new BsyncRetentionOptions { ReplicaAuditHorizon = TimeSpan.FromDays(30), ReplicaAudits = { audit }, TimeProvider = time });

        await retention.RunOnceAsync();

        Assert.IsEmpty(await audit.GetAsync("invented-0"));
        Assert.HasCount(1, await audit.GetAsync("recent"));
        Assert.AreSequenceEqual(["recent"], (await audit.GetQuietAsync(DateTimeOffset.MaxValue)).Select(a => a.Replica));
    }

    [TestMethod(DisplayName = "H: a listed audit is purged after 400 days by default; a null horizon keeps it forever")]
    public async Task DefaultHorizonIsBoundedAndNullKeepsForever()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.Parse("2026-01-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var audit = new BsyncInMemorySyncReplicaAudit();
        var server = InMemorySyncServerRef.Create();
        await using var host = await SyncTestHost.StartAsync(new RefAuthority(server), replicaAudit: audit, time: time);
        await host.Transport().PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10) { Replica = "old" });
        time.Advance(TimeSpan.FromDays(300));
        await host.Transport().PullAsync(new BsyncPullRequest(BsyncCheckpoint.Start, 10) { Replica = "recent" });
        time.Advance(TimeSpan.FromDays(101));

        // Keeping forever is explicit, and valid with audits listed.
        var forever = new BsyncRetentionOptions { ReplicaAuditHorizon = null, ReplicaAudits = { audit }, TimeProvider = time };
        Assert.IsEmpty(forever.Validate());
        await new BsyncRetention(forever).RunOnceAsync();
        Assert.HasCount(1, await audit.GetAsync("old"));

        var defaults = new BsyncRetentionOptions { ReplicaAudits = { audit }, TimeProvider = time };
        Assert.AreEqual(TimeSpan.FromDays(400), defaults.ReplicaAuditHorizon);
        Assert.IsEmpty(defaults.Validate());
        await new BsyncRetention(defaults).RunOnceAsync();
        Assert.IsEmpty(await audit.GetAsync("old"));
        Assert.HasCount(1, await audit.GetAsync("recent"));
    }
}
