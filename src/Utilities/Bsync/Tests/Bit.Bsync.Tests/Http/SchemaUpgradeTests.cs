using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// Phase 9, I17: a rolling domain-schema upgrade (docs/guide.md#disaster-recovery-and-stuck-replicas, "Schema upgrades"). The
/// server first accepts both schema ids, then drops the old one; an old client stops with upgrade-required and
/// keeps its work, and the upgraded app uploads that work from the same replica without duplicating it.
/// </summary>
[TestClass]
public sealed class SchemaUpgradeTests
{
    [TestMethod(DisplayName = "I01 I04 I17: an app left behind by a schema upgrade keeps its pending work and uploads it once after upgrading")]
    public async Task RollingUpgrade()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        var authority = new RefAuthority(server);
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);

        // Window: the server speaks both versions.
        await using (var both = await SyncTestHost.StartAsync(authority, supportedSchemas: ["notes-v1", "notes-v2"]))
        {
            var oldApp = new BsyncEngine<Note>(store, both.Transport(schemaId: "notes-v1"), new BsyncHybridLogicalClock("device"), NoteJson.Clone);
            await oldApp.WriteAsync(new Note { Id = "n1", Title = "synced by v1" });
            Assert.IsTrue((await oldApp.SyncAsync()).IsComplete);
        }

        // The server drops v1; the old app, not yet upgraded, keeps working offline.
        await using var v2Only = await SyncTestHost.StartAsync(authority, supportedSchemas: ["notes-v2"]);
        var stranded = new BsyncEngine<Note>(store, v2Only.Transport(schemaId: "notes-v1"), new BsyncHybridLogicalClock("device"), NoteJson.Clone);
        await stranded.WriteAsync(new Note { Id = "n2", Title = "written by v1 after the cut-over" });
        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => stranded.SyncAsync());
        Assert.AreEqual(BsyncErrorCodes.UpgradeRequired, error.ErrorCode);
        Assert.IsFalse(error.IsTransient);
        Assert.AreEqual(1, await stranded.CountDirtyAsync());

        // The upgraded app opens the same replica.
        var upgraded = new BsyncEngine<Note>(store, v2Only.Transport(schemaId: "notes-v2"), new BsyncHybridLogicalClock("device"), NoteJson.Clone);
        var result = await upgraded.SyncAsync();

        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual("written by v1 after the cut-over", server.Get("n2").Title);
        Assert.AreEqual(2, server.Server.ReceiptCount);
        Assert.AreEqual(0, await upgraded.CountDirtyAsync());
    }
}
