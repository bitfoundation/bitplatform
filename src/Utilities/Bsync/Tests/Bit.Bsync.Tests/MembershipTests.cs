using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Task C1 / ADR-015: read membership in the feed and removals without a resnapshot, end to end through the engine.</summary>
[TestClass]
public sealed class MembershipTests
{
    [TestMethod]
    public async Task DirectReadsApplyMembershipBeforePaginationAndRespectRevocation()
    {
        var server = Server().Server;
        await MembershipReadContract.VerifyAsync(server, server);
    }

    // Readers are listed in the note's body: "alice,bob".
    private static InMemorySyncServerRef Server(Func<Note, IEnumerable<string>>? readers = null)
    {
        var options = NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance);
        return new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            Readers = readers ?? (note => note.Body.Split(',', StringSplitOptions.RemoveEmptyEntries)),
            PrincipalKey = caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value,
        }));
    }

    private static BsyncCallContext User(string name) => new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "test")), "team");

    private static TestReplica Replica(InMemorySyncServerRef server, string user) =>
        new(server, user, physicalClock: BsyncSystemPhysicalClock.Instance, transport: _ => new BsyncInProcessTransport<Note>(server.Server, User(user)));

    [TestMethod(DisplayName = "A4: handing a document away from oneself ends clean: accepted on the server, removed from the device")]
    public async Task HandingAwayEndsClean()
    {
        var server = Server();
        var alice = Replica(server, "alice");
        await alice.Engine.WriteAsync(new Note { Id = "task", Title = "report", Body = "alice,bob" });
        await alice.Engine.SyncAsync();

        await alice.Engine.WriteAsync(new Note { Id = "task", Title = "report", Body = "bob" });
        var result = await alice.Engine.SyncAsync();

        Assert.AreEqual((1, 0), (result.Pushed, result.Rejected));
        Assert.IsNull(await alice.Engine.GetAsync("task")); // the copy left the device
        Assert.AreEqual(0, await alice.Engine.CountDirtyAsync());
        var onServer = await server.Server.GetAsync(User("bob"), "task");
        Assert.AreEqual(("bob", 2L), (onServer!.Document.Body, onServer.Version));
    }

    [TestMethod(DisplayName = "C1 I05 I11: two readers editing one shared document get a real conflict")]
    public async Task SharedDocumentConflicts()
    {
        var server = Server();
        var alice = Replica(server, "alice");
        var bob = Replica(server, "bob");
        await alice.Engine.WriteAsync(new Note { Id = "plan", Title = "v1", Body = "alice,bob" });
        await alice.Engine.SyncAsync();
        await bob.Engine.SyncAsync();

        await alice.Engine.WriteAsync(new Note { Id = "plan", Title = "alice's", Body = "alice,bob" });
        await bob.Engine.WriteAsync(new Note { Id = "plan", Title = "bob's", Body = "alice,bob" });
        await alice.Engine.SyncAsync();
        var second = await bob.Engine.SyncAsync();

        Assert.AreEqual(1, second.Conflicts);
        Assert.IsNotNull((await bob.RecordAsync("plan")).Conflict); // kept for bob to decide (default policy)
        Assert.AreEqual("alice's", server.Get("plan").Title);
    }

    [TestMethod(DisplayName = "C1 I10 I14: revoking access removes a clean copy without a reset; a dirty draft is hidden, parked, and back after a regrant")]
    public async Task RevocationRemovesWithoutReset()
    {
        var server = Server();
        var alice = Replica(server, "alice");
        var bob = Replica(server, "bob");
        await alice.Engine.WriteAsync(new Note { Id = "clean", Title = "x", Body = "alice,bob" });
        await alice.Engine.WriteAsync(new Note { Id = "draft", Title = "x", Body = "alice,bob" });
        await alice.Engine.WriteAsync(new Note { Id = "other", Title = "x", Body = "alice,bob" });
        await alice.Engine.SyncAsync();
        await bob.Engine.SyncAsync();
        await bob.Engine.WriteAsync(new Note { Id = "draft", Title = "bob's unsent edit", Body = "alice,bob" });

        // Alice takes bob off two documents.
        await alice.Engine.WriteAsync(new Note { Id = "clean", Title = "x", Body = "alice" });
        await alice.Engine.WriteAsync(new Note { Id = "draft", Title = "x", Body = "alice" });
        await alice.Engine.SyncAsync();
        var result = await bob.Engine.SyncAsync();

        Assert.IsFalse(result.ResetPerformed);
        Assert.AreEqual(2, result.Removed);
        Assert.IsNull(await bob.Engine.GetAsync("clean")); // gone from the device, still on the server
        Assert.IsNotNull(server.Server.GetVersion("clean"));
        var draft = await bob.RecordAsync("draft");
        Assert.IsTrue(draft.MissingAfterReset); // hidden from queries, kept
        Assert.AreEqual(BsyncPushErrorCodes.Forbidden, draft.Rejection!.ErrorCode); // its upload was refused and parked
        Assert.AreSequenceEqual(["other"], (await bob.Engine.QueryAsync()).Select(n => n.Id));
        Assert.AreEqual("x", server.Get("draft").Title); // the draft never reached the server

        // Regranted: the clean copy returns; the draft is visible again with its edit.
        await alice.Engine.WriteAsync(new Note { Id = "clean", Title = "x", Body = "alice,bob" });
        await alice.Engine.WriteAsync(new Note { Id = "draft", Title = "x", Body = "alice,bob" });
        await alice.Engine.SyncAsync();
        await bob.Engine.SyncAsync();

        Assert.IsNotNull(await bob.Engine.GetAsync("clean"));
        Assert.AreEqual("bob's unsent edit", (await bob.Engine.QueryAsync()).Single(n => n.Id == "draft").Title);
    }

    [TestMethod(DisplayName = "C1 I14 protocol 3.2: a replica that never pulled pulls before its first push, so a later revocation reaches its pushed document as a removal")]
    public async Task PushBeforeFirstPullStillGetsRemoval()
    {
        var server = Server();
        var alice = Replica(server, "alice");
        var bob = Replica(server, "bob");
        await bob.Engine.WriteAsync(new Note { Id = "shared", Title = "x", Body = "alice,bob" });

        var pushed = await bob.Engine.PushAsync(); // bob never pulled
        Assert.AreEqual(1, pushed.Pushed);
        Assert.IsFalse((await bob.Store.GetCursorAsync()).Checkpoint.IsStart); // the push pulled first

        // Alice takes bob off the document before bob ever pulls.
        await alice.Engine.SyncAsync();
        await alice.Engine.WriteAsync(new Note { Id = "shared", Title = "x", Body = "alice" });
        await alice.Engine.SyncAsync();
        var result = await bob.Engine.SyncAsync();

        Assert.AreEqual(1, result.Removed);
        Assert.IsNull(await bob.Engine.GetAsync("shared")); // the copy left the device
        Assert.IsNotNull(server.Server.GetVersion("shared"));
    }

    [TestMethod(DisplayName = "C1 I10 I14: reverting an edit made after a revocation hid the draft keeps it hidden: no state of the revoked document is shown again")]
    public async Task RevertAfterRevocationStaysHidden()
    {
        var server = Server();
        var alice = Replica(server, "alice");
        var bob = Replica(server, "bob");
        await alice.Engine.WriteAsync(new Note { Id = "draft", Title = "x", Body = "alice,bob" });
        await alice.Engine.SyncAsync();
        await bob.Engine.SyncAsync();
        await bob.Engine.WriteAsync(new Note { Id = "draft", Title = "bob's edit", Body = "alice,bob" });
        await alice.Engine.WriteAsync(new Note { Id = "draft", Title = "y", Body = "alice,bob" });
        await alice.Engine.SyncAsync();
        await bob.Engine.PullAsync(); // observed while bob's edit waits
        await alice.Engine.WriteAsync(new Note { Id = "draft", Title = "z", Body = "alice" });
        await alice.Engine.SyncAsync();
        await bob.Engine.PullAsync(); // the removal hides bob's draft
        Assert.IsTrue((await bob.RecordAsync("draft")).MissingAfterReset);

        await bob.Engine.WriteAsync(new Note { Id = "draft", Title = "bob's second edit", Body = "alice,bob" }); // his own change shows
        Assert.AreSequenceEqual(["bob's second edit"], (await bob.Engine.QueryAsync()).Select(n => n.Title));
        Assert.IsTrue(await bob.Engine.RevertAsync("draft"));

        var draft = await bob.RecordAsync("draft");
        Assert.AreEqual((false, true), (draft.IsDirty, draft.MissingAfterReset));
        Assert.IsEmpty(await bob.Engine.QueryAsync(includeDeleted: true));
    }

    [TestMethod(DisplayName = "A4 I14: reverting an edit of a document handed away keeps it hidden: the state from before the handover is not shown again")]
    public async Task RevertAfterHandingAwayStaysHidden()
    {
        var server = Server();
        var alice = Replica(server, "alice");
        await alice.Engine.WriteAsync(new Note { Id = "task", Title = "report", Body = "alice,bob" });
        await alice.Engine.SyncAsync();

        await alice.Engine.WriteAsync(new Note { Id = "task", Title = "report", Body = "bob" });
        alice.Transport.AfterPush = async result =>
        {
            alice.Transport.AfterPush = null;
            await alice.Engine.WriteAsync(new Note { Id = "task", Title = "edited meanwhile", Body = "bob" });
            return result;
        };
        await alice.Engine.SyncAsync();
        Assert.IsTrue((await alice.RecordAsync("task")).MissingAfterReset); // the later edit is hidden (and parked)

        await alice.Engine.WriteAsync(new Note { Id = "task", Title = "edited again", Body = "alice,bob" });
        Assert.IsTrue(await alice.Engine.RevertAsync("task"));

        var task = await alice.RecordAsync("task");
        Assert.AreEqual((false, true), (task.IsDirty, task.MissingAfterReset));
        Assert.IsEmpty(await alice.Engine.QueryAsync(includeDeleted: true));
    }

    [TestMethod(DisplayName = "C1 I14: a moving time window based on membership never emits scope-changed")]
    public async Task MovingWindowDoesNotReset()
    {
        var today = 10;
        var server = Server(note => int.Parse(note.Title, System.Globalization.CultureInfo.InvariantCulture) > today - 3 ? ["bob"] : []);
        var bob = Replica(server, "bob");
        for (var day = 1; day <= 10; day++)
        {
            await server.Server.UpsertAsync("team", new Note { Id = $"day{day:00}", Title = $"{day}" });
        }

        await bob.Engine.SyncAsync();
        var before = (await bob.Engine.QueryAsync()).Select(n => n.Id).ToList();
        var resets = 0;
        for (var day = 11; day <= 14; day++)
        {
            today = day;
            await server.Server.UpsertAsync("team", new Note { Id = $"day{day:00}", Title = $"{day}" });
            await server.Server.ReplaceScopeAsync("team", Enumerable.Range(1, day).Select(d => new Note { Id = $"day{d:00}", Title = $"{d}" }));
            resets += (await bob.Engine.SyncAsync()).ResetPerformed ? 1 : 0;
        }

        Assert.AreSequenceEqual(["day08", "day09", "day10"], before);
        Assert.AreEqual(0, resets);
        Assert.AreSequenceEqual(["day12", "day13", "day14"], (await bob.Engine.QueryAsync()).Select(n => n.Id).Order());
    }

    [TestMethod(DisplayName = "A4 C4: the accepted revision of a write that handed the document away is still known after its record left the device")]
    public async Task HandoverRevisionStaysConfirmed()
    {
        var server = Server();
        var alice = Replica(server, "alice");
        await alice.Engine.WriteAsync(new Note { Id = "task", Title = "report", Body = "alice,bob" });
        await alice.Engine.SyncAsync();
        var receipt = await alice.Engine.WriteAsync(new Note { Id = "task", Title = "report", Body = "bob" });

        await alice.Engine.SyncAsync();

        Assert.IsNull(await alice.Engine.GetAsync("task"));
        Assert.AreEqual(receipt.LocalRevision, await alice.Engine.GetConfirmedRevisionAsync("task", CancellationToken.None));
        Assert.IsNull(await alice.Engine.GetConfirmedRevisionAsync("never-written", CancellationToken.None));
    }

    [TestMethod(DisplayName = "A4 C4: a goal waiting for the acceptance of a write that hands the document away is reached")]
    public async Task GoalForAHandoverIsReached()
    {
        var server = Server();
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, "alice-node")),
            CreateTransport = _ => new BsyncInProcessTransport<Note>(server.Server, User("alice")),
            Interval = TimeSpan.FromMinutes(10),
        });
        var engine = await session.GetEngineAsync("alice");
        await engine.WriteAsync(new Note { Id = "task", Title = "report", Body = "alice,bob" });
        Assert.IsTrue((await session.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        var receipt = await engine.WriteAsync(new Note { Id = "task", Title = "report", Body = "bob" });

        var result = await session.SyncAsync("alice", BsyncGoal.Accepted("task", receipt.LocalRevision), TimeSpan.FromSeconds(3));

        Assert.IsTrue(result.Reached, "The accepted handover was never reported accepted: its record left the device.");
        Assert.IsNull(await engine.GetAsync("task"));
        Assert.AreEqual("bob", (await server.Server.GetAsync(User("bob"), "task"))!.Document.Body);
    }
}
