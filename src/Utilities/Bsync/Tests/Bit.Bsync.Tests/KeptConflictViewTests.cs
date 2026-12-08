using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Task D7: a kept conflict can show the local edit instead of the server state.</summary>
[TestClass]
public sealed class KeptConflictViewTests
{
    private static async Task<(InMemorySyncServerRef Server, TestReplica Mine, TestReplica Theirs)> ConflictAsync(BsyncKeptConflictView view)
    {
        var server = InMemorySyncServerRef.Create();
        var mine = new TestReplica(server, "mine", options: new BsyncOptions<Note> { KeptConflictView = view });
        var theirs = new TestReplica(server, "theirs");
        await mine.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await mine.Engine.SyncAsync();
        await theirs.Engine.SyncAsync();
        await theirs.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await theirs.Engine.SyncAsync();
        await mine.Engine.WriteAsync(new Note { Id = "n1", Title = "mine" });
        Assert.AreEqual(1, (await mine.Engine.SyncAsync()).Conflicts);
        return (server, mine, theirs);
    }

    [TestMethod(DisplayName = "D7 F20 I11: with the local view, the user's edit stays visible after a deferred conflict, and a newer server change does not hide it")]
    public async Task LocalEditStaysVisible()
    {
        var (_, mine, theirs) = await ConflictAsync(BsyncKeptConflictView.Local);

        Assert.AreEqual("mine", (await mine.Engine.QueryAsync()).Single().Title);
        Assert.ContainsSingle(await mine.Engine.GetConflictsAsync());
        Assert.AreEqual(0, await mine.Engine.CountDirtyAsync()); // not uploaded until decided

        await theirs.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs again" });
        await theirs.Engine.SyncAsync();
        await mine.Engine.SyncAsync();
        var record = await mine.RecordAsync("n1");

        Assert.AreEqual("mine", record.Current.Title);
        Assert.AreEqual("theirs again", record.Conflict!.Server.Title); // decided against the latest server state

        Assert.IsTrue(await mine.Engine.DiscardConflictAsync("n1"));
        Assert.AreEqual("theirs again", (await mine.Engine.QueryAsync()).Single().Title);
    }

    [TestMethod(DisplayName = "D7 I11: the default (server) view is unchanged; resolving uploads the decision")]
    public async Task ServerViewIsDefault()
    {
        var (server, mine, _) = await ConflictAsync(BsyncKeptConflictView.Server);

        Assert.AreEqual("theirs", (await mine.Engine.QueryAsync()).Single().Title);
        await mine.Engine.ResolveConflictAsync("n1", new Note { Id = "n1", Title = "merged" });
        await mine.Engine.SyncAsync();

        Assert.AreEqual("merged", server.Get("n1").Title);
    }
}
