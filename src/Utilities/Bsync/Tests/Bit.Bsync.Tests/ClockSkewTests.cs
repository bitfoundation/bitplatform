using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Task D2: the server advertises its time; a replica whose clock is ahead corrects it before stamping writes.</summary>
[TestClass]
public sealed class ClockSkewTests
{
    private const long ServerNow = 1_790_000_000_000;

    [TestMethod(DisplayName = "D2 I12: a device clock two hours ahead stamps accepted writes after its first pull, over the wire encoding")]
    public async Task AheadClockConverges()
    {
        var server = InMemorySyncServerRef.Create(new ManualClock(ServerNow));
        var device = new ManualClock(ServerNow + (long)TimeSpan.FromHours(2).TotalMilliseconds);
        var client = new TestReplica(server, "fast", physicalClock: device, transport: inner => new JsonWireTransport<Note>(inner, NoteJsonContext.Default));

        await client.Engine.SyncAsync(); // learns the server's time
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "written with a fast clock" });
        var result = await client.Engine.SyncAsync();
        var stored = server.Get("n1");

        Assert.AreEqual(1, result.Pushed);
        Assert.AreEqual(0, result.Rejected);
        Assert.IsInRange(ServerNow - 5_000, ServerNow + 5_000, stored.UpdatedAt.WallTime);
        Assert.IsInRange(TimeSpan.FromHours(-2.01), TimeSpan.FromHours(-1.99), client.Clock.PhysicalOffset);
    }

    [TestMethod(DisplayName = "D2 I12: the correction never makes timestamps go backwards, and is dropped when the device clock is fixed")]
    public async Task CorrectionIsMonotonicAndRecovers()
    {
        var server = InMemorySyncServerRef.Create(new ManualClock(ServerNow));
        var device = new ManualClock(ServerNow + (long)TimeSpan.FromHours(2).TotalMilliseconds);
        var client = new TestReplica(server, "fast", physicalClock: device);
        var before = client.Clock.Now(); // issued with the uncorrected clock

        await client.Engine.SyncAsync();
        var after = client.Clock.Now();
        device.Set(ServerNow);
        await client.Engine.SyncAsync();

        Assert.IsTrue(after > before); // HLC stays strictly monotonic even though the offset is negative
        Assert.AreEqual(TimeSpan.Zero, client.Clock.PhysicalOffset);
    }

    [TestMethod(DisplayName = "ADR-017 I12 I19: writes stamped offline with a clock two hours ahead are re-stamped in order and accepted in the same sync; a restart stays corrected")]
    public async Task OfflineWritesAreRestamped()
    {
        var server = InMemorySyncServerRef.Create(new ManualClock(ServerNow));
        var device = new ManualClock(ServerNow + (long)TimeSpan.FromHours(2).TotalMilliseconds);
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        var client = new TestReplica(server, "fast", physicalClock: device, store: store);
        await client.Engine.WriteAsync(new Note { Id = "first", Title = "1" }); // before any pull: stamped two hours ahead
        await client.Engine.WriteGroupAsync([new Note { Id = "order" }, new Note { Id = "line" }]);
        await client.Engine.WriteAsync(new Note { Id = "first", Title = "2" });
        var fast = (await client.Engine.GetAsync("first"))!.Current.UpdatedAt;

        var result = await client.Engine.SyncAsync();

        Assert.AreEqual((3, 0, true), (result.Pushed, result.Rejected, result.IsComplete));
        Assert.AreEqual("2", server.Get("first").Title);
        AssertEx.All(new[] { "first", "order", "line" }, id => Assert.IsInRange(ServerNow - 5_000, ServerNow + 5_000, server.Get(id).UpdatedAt.WallTime));
        Assert.IsTrue(server.Get("order").UpdatedAt < server.Get("line").UpdatedAt && server.Get("line").UpdatedAt < server.Get("first").UpdatedAt); // original order kept (the second edit of "first" came last)
        Assert.IsTrue(await store.GetClockHighWaterAsync() < fast); // lowered, so a restart does not jump ahead again

        var restarted = new TestReplica(server, "fast", physicalClock: device, store: store);
        await restarted.Engine.SyncAsync();
        await restarted.Engine.WriteAsync(new Note { Id = "later" });
        var after = await restarted.Engine.SyncAsync();
        Assert.AreEqual((1, 0), (after.Pushed, after.Rejected));
    }

    [TestMethod(DisplayName = "ADR-017 I12: a write held back does not keep the clock ahead: a server with a tighter MaxClockSkew still accepts the re-stamped write")]
    public async Task HeldBackWriteDoesNotKeepClockAhead()
    {
        var options = NoteJson.ServerOptions(new ManualClock(ServerNow));
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            MaxClockSkew = TimeSpan.FromMinutes(1),
        }));
        var device = new ManualClock(ServerNow + (long)TimeSpan.FromMinutes(3).TotalMilliseconds);
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        var client = new TestReplica(server, "fast", physicalClock: device, store: store,
            options: new BsyncOptions<Note> { ReadyToPush = (note, _) => ValueTask.FromResult(note.Id != "held") });
        await client.Engine.WriteAsync(new Note { Id = "held" }); // both stamped three minutes ahead, within the default allowance
        await client.Engine.WriteAsync(new Note { Id = "sent" });

        var result = await client.Engine.SyncAsync();

        Assert.AreEqual((1, 0), (result.Pushed, result.Rejected));
        Assert.IsInRange(ServerNow - 5_000, ServerNow + 5_000, server.Get("sent").UpdatedAt.WallTime);
        Assert.IsTrue(await store.GetClockHighWaterAsync() < (await client.Engine.GetAsync("held"))!.Current.UpdatedAt); // a restart does not jump ahead again
    }

    [TestMethod(DisplayName = "ADR-017: with re-stamping turned off, a write stamped before the first pull stays parked with clock-skew")]
    public async Task RestampingCanBeTurnedOff()
    {
        var server = InMemorySyncServerRef.Create(new ManualClock(ServerNow));
        var device = new ManualClock(ServerNow + (long)TimeSpan.FromHours(2).TotalMilliseconds);
        var client = new TestReplica(server, "fast", physicalClock: device, options: new BsyncOptions<Note> { RestampSkewedWrites = false });
        await client.Engine.WriteAsync(new Note { Id = "n1" });

        var result = await client.Engine.SyncAsync();

        Assert.AreEqual(1, result.Rejected);
        Assert.AreEqual(BsyncPushErrorCodes.ClockSkew, (await client.Engine.GetAsync("n1"))!.Rejection!.ErrorCode);
    }

    [TestMethod(DisplayName = "D2: pull responses carry the server time and feature")]
    public void ServerAdvertisesTime()
    {
        var server = InMemorySyncServerRef.Create(new ManualClock(ServerNow));

        var page = server.Server.Pull(new BsyncPullRequest(BsyncCheckpoint.Start, 1));

        Assert.Contains(BsyncFeatures.ServerTime, page.Features!);
        Assert.AreEqual(ServerNow, page.ServerTime);
    }
}
