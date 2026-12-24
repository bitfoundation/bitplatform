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

    [TestMethod(DisplayName = "D7: with the local view, editing the shown local edit keeps it local; the server state stays until the conflict is resolved")]
    public async Task LocalViewEditIsNotUploadedUntilResolved()
    {
        var (server, mine, _) = await ConflictAsync(BsyncKeptConflictView.Local);

        await mine.Engine.WriteAsync(new Note { Id = "n1", Title = "mine", Body = "edited" });
        var result = await mine.Engine.SyncAsync();

        Assert.AreEqual(0, result.Pushed);
        Assert.AreEqual("theirs", server.Get("n1").Title);
        Assert.AreEqual(0, await mine.Engine.CountDirtyAsync());
        var record = await mine.RecordAsync("n1");
        Assert.AreEqual("edited", record.Current.Body);
        Assert.AreEqual("edited", record.Conflict!.Local.Body); // the decision offers the latest local edit
        Assert.AreEqual("theirs", record.Conflict.Server.Title);

        await mine.Engine.ResolveConflictAsync("n1", record.Conflict.Local);
        await mine.Engine.SyncAsync();

        Assert.AreEqual(("mine", "edited"), (server.Get("n1").Title, server.Get("n1").Body));
        Assert.IsEmpty(await mine.Engine.GetConflictsAsync());
    }

    [TestMethod(DisplayName = "D7: with the local view, deleting the shown local edit keeps the deletion local until the conflict is resolved")]
    public async Task LocalViewDeleteIsNotUploadedUntilResolved()
    {
        var (server, mine, _) = await ConflictAsync(BsyncKeptConflictView.Local);

        Assert.IsNotNull(await mine.Engine.DeleteAsync("n1"));
        await mine.Engine.SyncAsync();

        Assert.IsFalse(server.Get("n1").Deleted);
        Assert.IsTrue((await mine.RecordAsync("n1")).Conflict!.Local.Deleted);

        Assert.IsTrue(await mine.Engine.DiscardConflictAsync("n1"));
        Assert.AreEqual("theirs", (await mine.Engine.QueryAsync()).Single().Title);
    }

    [TestMethod(DisplayName = "D7 I19: with the local view, a group that includes a kept conflict waits for its decision, then is applied together")]
    public async Task LocalViewGroupWaitsForDecision()
    {
        var (server, mine, _) = await ConflictAsync(BsyncKeptConflictView.Local);

        await mine.Engine.WriteGroupAsync([new Note { Id = "n1", Title = "mine", Body = "grouped" }, new Note { Id = "n2", Title = "line" }]);
        await mine.Engine.SyncAsync();

        Assert.AreEqual("theirs", server.Get("n1").Title);
        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Id == "n2")); // parked with the conflict, never applied alone
        Assert.AreEqual(BsyncPushErrorCodes.GroupFailed, (await mine.RecordAsync("n2")).Rejection?.ErrorCode);

        await mine.Engine.ResolveConflictAsync("n1", (await mine.RecordAsync("n1")).Conflict!.Local);
        await mine.Engine.SyncAsync();

        Assert.AreEqual(("grouped", "line"), (server.Get("n1").Body, server.Get("n2").Title));
    }

    [TestMethod(DisplayName = "D7: with the server view, discarding the conflict keeps an edit made on the server state since, and uploads it")]
    public async Task ServerViewDiscardKeepsLaterEdit()
    {
        var (server, mine, _) = await ConflictAsync(BsyncKeptConflictView.Server);

        await mine.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs", Body = "edited" });
        Assert.IsTrue(await mine.Engine.DiscardConflictAsync("n1"));
        var record = await mine.RecordAsync("n1");
        await mine.Engine.SyncAsync();

        Assert.IsNull(record.Conflict);
        Assert.AreEqual("edited", record.Current.Body);
        Assert.AreEqual("edited", server.Get("n1").Body);
        Assert.AreEqual(0, await mine.Engine.CountDirtyAsync());
    }

    [TestMethod(DisplayName = "D7: with the server view, the kept conflict's server side follows newer server changes")]
    public async Task ServerViewConflictFollowsServer()
    {
        var (_, mine, theirs) = await ConflictAsync(BsyncKeptConflictView.Server);

        await theirs.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs again" });
        await theirs.Engine.SyncAsync();
        await mine.Engine.SyncAsync();
        var record = await mine.RecordAsync("n1");

        Assert.AreEqual("theirs again", record.Current.Title);
        Assert.AreEqual("theirs again", record.Conflict!.Server.Title);
        Assert.AreEqual(record.BaseVersion, record.Conflict.ServerVersion);
        Assert.AreEqual("mine", record.Conflict.Local.Title);
    }

    [TestMethod(DisplayName = "D7: with the server view, an accepted edit of the server state becomes the kept conflict's server side")]
    public async Task ServerViewAcceptedEditUpdatesConflict()
    {
        var (server, mine, _) = await ConflictAsync(BsyncKeptConflictView.Server);

        await mine.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs", Body = "edited" });
        await mine.Engine.SyncAsync();
        var record = await mine.RecordAsync("n1");

        Assert.AreEqual("edited", server.Get("n1").Body);
        Assert.AreEqual("edited", record.Conflict!.Server.Body);
        Assert.AreEqual(record.BaseVersion, record.Conflict.ServerVersion);
        Assert.AreEqual("mine", record.Conflict.Local.Title);
    }

    [TestMethod(DisplayName = "D7 I11: when an edit on a kept conflict's server state conflicts again and is settled, the kept conflict is offered against the newest server state")]
    public async Task KeptConflictFollowsASettledConflict()
    {
        var server = InMemorySyncServerRef.Create();
        var deferring = true;
        var mine = new TestReplica(server, "mine", new BsyncDelegateConflictHandler<Note>(_ =>
            deferring ? BsyncConflictResolution<Note>.Defer() : BsyncConflictResolution<Note>.AcceptMaster()));
        var theirs = new TestReplica(server, "theirs");
        await mine.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await mine.Engine.SyncAsync();
        await theirs.Engine.SyncAsync();
        await theirs.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await theirs.Engine.SyncAsync();
        await mine.Engine.WriteAsync(new Note { Id = "n1", Title = "mine" });
        Assert.AreEqual(1, (await mine.Engine.SyncAsync()).Conflicts); // kept, showing the server state

        // An edit made on the shown server state conflicts with a newer one (not pulled yet) and is settled with it.
        deferring = false;
        await mine.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs", Body = "edited" });
        await theirs.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs again" });
        await theirs.Engine.SyncAsync();
        Assert.AreEqual(1, (await mine.Engine.PushAsync()).Conflicts);

        var record = await mine.RecordAsync("n1");
        Assert.AreEqual(("theirs again", false), (record.Current.Title, record.IsDirty));
        Assert.AreEqual("mine", record.Conflict!.Local.Title); // the kept conflict is still undecided
        Assert.AreEqual(("theirs again", server.Server.GetVersion("n1")), (record.Conflict.Server.Title, (long?)record.Conflict.ServerVersion));
    }
}
