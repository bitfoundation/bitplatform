using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class SyncEngineTests
{
    private static BsyncEngine<Note> CreateClient(
        BsyncInMemorySyncServer<Note> server,
        string node,
        IBsyncConflictHandler<Note>? conflictHandler = null)
    {
        var store = new BsyncInMemoryLocalStore<Note>();
        var transport = new BsyncInProcessTransport<Note>(server);
        var clock = new BsyncHybridLogicalClock(node);
        return new BsyncEngine<Note>(store, transport, clock, conflictHandler);
    }

    [TestMethod]
    public async Task LocalInsert_SyncsToServer()
    {
        var server = new BsyncInMemorySyncServer<Note>();
        var client = CreateClient(server, "client-a");

        await client.WriteAsync(new Note { Id = "n1", Title = "Hello" });
        var result = await client.SyncAsync();

        Assert.AreEqual(1, result.Pushed);
        var master = server.Snapshot();
        Assert.ContainsSingle(master);
        Assert.AreEqual("Hello", master[0].Title);
    }

    [TestMethod]
    public async Task TwoClients_Converge()
    {
        var server = new BsyncInMemorySyncServer<Note>();
        var clientA = CreateClient(server, "client-a");
        var clientB = CreateClient(server, "client-b");

        await clientA.WriteAsync(new Note { Id = "n1", Title = "from A" });
        await clientA.SyncAsync();

        await clientB.SyncAsync();

        var notesOnB = await clientB.QueryAsync();
        Assert.ContainsSingle(notesOnB);
        Assert.AreEqual("from A", notesOnB[0].Title);
    }

    [TestMethod]
    public async Task Update_PropagatesToOtherClient()
    {
        var server = new BsyncInMemorySyncServer<Note>();
        var clientA = CreateClient(server, "client-a");
        var clientB = CreateClient(server, "client-b");

        await clientA.WriteAsync(new Note { Id = "n1", Title = "v1" });
        await clientA.SyncAsync();
        await clientB.SyncAsync();

        // Update on A, sync both ways.
        await clientA.WriteAsync(new Note { Id = "n1", Title = "v2" });
        await clientA.SyncAsync();
        await clientB.SyncAsync();

        var notesOnB = await clientB.QueryAsync();
        Assert.ContainsSingle(notesOnB);
        Assert.AreEqual("v2", notesOnB[0].Title);
    }

    [TestMethod]
    public async Task SoftDelete_PropagatesAndIsHiddenFromQueries()
    {
        var server = new BsyncInMemorySyncServer<Note>();
        var clientA = CreateClient(server, "client-a");
        var clientB = CreateClient(server, "client-b");

        await clientA.WriteAsync(new Note { Id = "n1", Title = "doomed" });
        await clientA.SyncAsync();
        await clientB.SyncAsync();

        await clientA.DeleteAsync("n1");
        await clientA.SyncAsync();
        await clientB.SyncAsync();

        Assert.IsEmpty(await clientB.QueryAsync());
        Assert.ContainsSingle(await clientB.QueryAsync(includeDeleted: true));
    }

    [TestMethod]
    public async Task ConcurrentEdit_ClientWins_LateClientOverwritesServer()
    {
        var server = new BsyncInMemorySyncServer<Note>();
        var clientA = CreateClient(server, "client-a", new BsyncClientWinsConflictHandler<Note>());
        var clientB = CreateClient(server, "client-b", new BsyncClientWinsConflictHandler<Note>());

        // Both start from the same synced baseline.
        await clientA.WriteAsync(new Note { Id = "n1", Title = "base" });
        await clientA.SyncAsync();
        await clientB.SyncAsync();

        // Both edit offline.
        await clientA.WriteAsync(new Note { Id = "n1", Title = "A edit" });
        await clientB.WriteAsync(new Note { Id = "n1", Title = "B edit" });

        // A pushes first and wins the race to the server.
        await clientA.SyncAsync();

        // B syncs: its push conflicts, client-wins re-pushes B's version over the server's.
        await clientB.SyncAsync();

        Assert.AreEqual("B edit", server.Snapshot()[0].Title);

        // A converges to B's value on its next pull.
        await clientA.SyncAsync();
        var notesOnA = await clientA.QueryAsync();
        Assert.AreEqual("B edit", notesOnA[0].Title);
    }

    [TestMethod]
    public async Task ConcurrentEdit_ServerWins_DiscardsLateClientChange()
    {
        var server = new BsyncInMemorySyncServer<Note>();
        var clientA = CreateClient(server, "client-a");
        var clientB = CreateClient(server, "client-b", new BsyncServerWinsConflictHandler<Note>());

        await clientA.WriteAsync(new Note { Id = "n1", Title = "base" });
        await clientA.SyncAsync();
        await clientB.SyncAsync();

        await clientA.WriteAsync(new Note { Id = "n1", Title = "A edit" });
        await clientB.WriteAsync(new Note { Id = "n1", Title = "B edit" });

        await clientA.SyncAsync(); // A wins the server
        await clientB.SyncAsync(); // B's conflict resolves to server-wins

        Assert.AreEqual("A edit", server.Snapshot()[0].Title);
        var notesOnB = await clientB.QueryAsync();
        Assert.AreEqual("A edit", notesOnB[0].Title);
    }

    [TestMethod]
    public async Task NoSpuriousConflict_WhenOwnWriteEchoesBackThroughPull()
    {
        var server = new BsyncInMemorySyncServer<Note>();
        var client = CreateClient(server, "client-a");

        await client.WriteAsync(new Note { Id = "n1", Title = "hello" });
        await client.SyncAsync();

        // A second sync pulls the server's echo of our own write. It must not be seen as a conflict
        // and the record must end up clean (not dirty).
        var result = await client.SyncAsync();

        Assert.AreEqual(0, result.Conflicts);
        var record = await client.GetAsync("n1");
        Assert.IsNotNull(record);
        Assert.IsFalse(record!.IsDirty);
    }

    [TestMethod]
    public async Task RepeatedSync_IsIdempotent()
    {
        var server = new BsyncInMemorySyncServer<Note>();
        var client = CreateClient(server, "client-a");

        await client.WriteAsync(new Note { Id = "n1", Title = "x" });
        await client.SyncAsync();
        await client.SyncAsync();
        await client.SyncAsync();

        Assert.ContainsSingle(server.Snapshot());
        Assert.ContainsSingle(await client.QueryAsync());
    }
}
