using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Blazor;

/// <summary>
/// I05: an editor's stale save never silently replaces a newer state. The conditional
/// <see cref="IBsyncCollection{TDocument}.SaveAsync(TDocument, BsyncHlcTimestamp, CancellationToken)"/> refuses it on every host,
/// and a server-connected collection's write bases move only on reads that returned a document.
/// </summary>
[TestClass]
public sealed class StaleSaveTests
{
    private static BsyncServerSyncCollection<Note> ServerCollection(IBsyncAuthority<Note> authority, string user = "alice") =>
        new(authority,
            _ => Task.FromResult(new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "test")), "default")),
            new BsyncHybridLogicalClock($"server-{user}", new ManualClock(1_000)),
            NoteJson.Clone);

    private static async Task WaitUntil(Func<bool> condition, string what)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            Assert.IsLessThan(TimeSpan.FromSeconds(10), watch.Elapsed, $"Timed out waiting for: {what}");
            await Task.Delay(10);
        }
    }

    [TestMethod(DisplayName = "I05: a local replica refuses a conditional save of a draft read before another device's edit arrived; saves chain on their results")]
    public async Task LocalConditionalSave()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "device")),
            CreateTransport = _ => new ServerRefTransport(server),
            Interval = TimeSpan.FromMinutes(10),
        });
        IBsyncCollection<Note> notes = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("alice"));
        var created = await notes.SaveAsync(new Note { Id = "doc", Title = "v1" });
        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        var draft = (await notes.GetAsync("doc"))!;
        var readAt = draft.UpdatedAt;
        Assert.AreEqual(created.UpdatedAt, readAt, "The result names the revision the save wrote.");

        // Another device edits the document; this replica pulls it while the draft is open.
        var other = new TestReplica(server, "other", physicalClock: BsyncSystemPhysicalClock.Instance);
        await other.Engine.SyncAsync();
        var theirs = (await other.RecordAsync("doc")).Current;
        theirs.Title = "theirs";
        await other.Engine.WriteAsync(theirs);
        await other.Engine.SyncAsync();
        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Background, TimeSpan.FromSeconds(10))).Reached);

        draft.Title = "stale draft";
        var stale = await notes.SaveAsync(draft, readAt);

        Assert.AreEqual(BsyncConfirmation.Conflict, stale.Confirmation);
        Assert.IsFalse(stale.Succeeded);
        Assert.IsNull(stale.UpdatedAt);
        Assert.AreEqual("theirs", (await notes.GetAsync("doc"))!.Title, "Nothing was written.");
        Assert.AreEqual(BsyncItemState.Synced, (await notes.GetItemStatusAsync("doc"))!.State, "Nothing was queued.");

        // The edit applied to the newer state saves, and the same editor's next save chains on the result.
        var fresh = (await notes.GetAsync("doc"))!;
        fresh.Title = "mine";
        var first = await notes.SaveAsync(fresh, fresh.UpdatedAt);
        Assert.AreEqual(BsyncConfirmation.SavedLocally, first.Confirmation);
        fresh.Title = "mine again";
        var second = await notes.SaveAsync(fresh, first.UpdatedAt!.Value);
        Assert.AreEqual(BsyncConfirmation.SavedLocally, second.Confirmation);
        Assert.AreEqual(BsyncConfirmation.Conflict, (await notes.SaveAsync(fresh, first.UpdatedAt.Value)).Confirmation, "An older token is stale.");
        Assert.AreEqual("mine again", (await notes.GetAsync("doc"))!.Title);

        // MinValue creates only a document the replica does not store.
        Assert.AreEqual(BsyncConfirmation.Conflict, (await notes.SaveAsync(new Note { Id = "doc", Title = "blind" }, BsyncHlcTimestamp.MinValue)).Confirmation);
        Assert.AreEqual(BsyncConfirmation.SavedLocally, (await notes.SaveAsync(new Note { Id = "new", Title = "created" }, BsyncHlcTimestamp.MinValue)).Confirmation);

        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        Assert.AreEqual("mine again", server.Get("doc").Title);
    }

    [TestMethod(DisplayName = "I05: a server-connected conditional save refuses a copy read before another user's edit, whatever was read since; saves chain on their results")]
    public async Task ServerConditionalSave()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var alice = ServerCollection(authority);
        using var bob = ServerCollection(authority, "bob");
        IBsyncCollection<Note> notes = alice;
        await bob.SaveAsync(new Note { Id = "doc", Title = "v1" });
        var read = (await notes.GetAsync("doc"))!;
        var form = NoteJson.Clone(read); // a form model: not an instance the collection returned
        var bobs = (await bob.GetAsync("doc"))!;
        bobs.Title = "bob";
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await bob.SaveAsync(bobs)).Confirmation);
        _ = await notes.QueryAsync(); // a list refresh returns bob's version

        form.Title = "stale form";
        var stale = await notes.SaveAsync(form, read.UpdatedAt);

        Assert.AreEqual(BsyncConfirmation.Conflict, stale.Confirmation);
        Assert.IsNull(stale.UpdatedAt);
        Assert.AreEqual("bob", (await bob.GetAsync("doc"))!.Title);

        var fresh = NoteJson.Clone((await notes.GetAsync("doc"))!);
        fresh.Title = "alice";
        var first = await notes.SaveAsync(fresh, fresh.UpdatedAt);
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, first.Confirmation);
        Assert.AreEqual(first.UpdatedAt, (await bob.GetAsync("doc"))!.UpdatedAt, "The result names the stored revision.");
        fresh.Title = "alice again";
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await notes.SaveAsync(fresh, first.UpdatedAt!.Value)).Confirmation);
        Assert.AreEqual(BsyncConfirmation.Conflict, (await notes.SaveAsync(fresh, first.UpdatedAt.Value)).Confirmation, "An older token is stale.");
        Assert.AreEqual("alice again", (await bob.GetAsync("doc"))!.Title);

        Assert.AreEqual(BsyncConfirmation.Conflict, (await notes.SaveAsync(new Note { Id = "doc", Title = "blind" }, BsyncHlcTimestamp.MinValue)).Confirmation);
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await notes.SaveAsync(new Note { Id = "new" }, BsyncHlcTimestamp.MinValue)).Confirmation);
        Assert.AreEqual(BsyncConfirmation.Conflict, (await notes.SaveAsync(new Note { Id = "missing" }, read.UpdatedAt)).Confirmation, "The expected revision does not exist.");
    }

    [TestMethod(DisplayName = "I05: a save that conflicted keeps its instance on the version it was read at, also after the document is read again")]
    public async Task ConflictingInstanceKeepsItsVersion()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var alice = ServerCollection(authority);
        using var bob = ServerCollection(authority, "bob");
        await bob.SaveAsync(new Note { Id = "doc", Title = "v1" });
        var editor = (await alice.GetAsync("doc"))!;
        var bobs = (await bob.GetAsync("doc"))!;
        bobs.Title = "bob";
        await bob.SaveAsync(bobs);

        editor.Title = "stale";
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(editor)).Confirmation);
        var reloaded = (await alice.GetAsync("doc"))!;
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(editor)).Confirmation, "The stale instance overwrote bob's edit after a reload.");
        Assert.AreEqual("bob", (await bob.GetAsync("doc"))!.Title);

        reloaded.Title = "merged";
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await alice.SaveAsync(reloaded)).Confirmation);
        Assert.AreEqual("merged", (await bob.GetAsync("doc"))!.Title);
    }

    [TestMethod(DisplayName = "I05: an item status read moves neither a copy's base nor a delete's")]
    public async Task StatusReadsMoveNoBase()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var alice = ServerCollection(authority);
        using var bob = ServerCollection(authority, "bob");
        await bob.SaveAllAsync([new Note { Id = "copy", Title = "v1" }, new Note { Id = "delete", Title = "v1" }]);
        var copy = NoteJson.Clone((await alice.GetAsync("copy"))!);
        _ = await alice.GetAsync("delete");
        foreach (var id in new[] { "copy", "delete" })
        {
            var bobs = (await bob.GetAsync(id))!;
            bobs.Title = "bob";
            await bob.SaveAsync(bobs);
        }

        Assert.AreEqual(BsyncItemState.Synced, (await alice.GetItemStatusAsync("copy"))!.State);
        Assert.AreEqual(BsyncItemState.Synced, (await alice.GetItemStatusAsync("delete"))!.State);
        copy.Title = "copy of v1";

        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(copy)).Confirmation);
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.DeleteAsync("delete")).Confirmation);
        Assert.AreEqual("bob", (await bob.GetAsync("copy"))!.Title);
        Assert.IsNotNull(await bob.GetAsync("delete"));
    }

    /// <summary>Delegates to an in-memory authority and counts direct reads of one document.</summary>
    private sealed class CountingAuthority(BsyncInMemorySyncServer<Note> inner) : IBsyncAuthority<Note>, IBsyncDocumentReader<Note>, IBsyncCommitNotifier
    {
        private int _gets;

        public int Gets => Volatile.Read(ref _gets);

        public BsyncAuthorityLimits Limits => inner.Limits;

        public event Action<BsyncAuthorityCommit>? Committed
        {
            add => inner.Committed += value;
            remove => inner.Committed -= value;
        }

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            inner.PullAsync(context, request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            inner.PushAsync(context, request, cancellationToken);

        public Task<BsyncStoredDocument<Note>?> GetAsync(BsyncCallContext context, string id, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _gets);
            return inner.GetAsync(context, id, cancellationToken);
        }

        public Task<IReadOnlyList<BsyncStoredDocument<Note>>> ListAsync(BsyncCallContext context, int limit, string? afterId = null, CancellationToken cancellationToken = default) =>
            inner.ListAsync(context, limit, afterId, cancellationToken);
    }

    [TestMethod(DisplayName = "I05: a live query's probe of a changed document it does not show moves no copy's base")]
    public async Task LiveQueryProbesMoveNoBase()
    {
        var inner = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        var authority = new CountingAuthority(inner);
        using var alice = new BsyncServerSyncCollection<Note>(authority,
            _ => Task.FromResult(new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test")), "default")),
            new BsyncHybridLogicalClock("server-alice", new ManualClock(1_000)),
            NoteJson.Clone)
        { ChangeNotificationDelay = TimeSpan.Zero };
        using var bob = ServerCollection(inner, "bob");
        await bob.SaveAsync(new Note { Id = "doc", Title = "v1" });
        var copy = NoteJson.Clone((await alice.GetAsync("doc"))!);
        await using var query = new BsyncLiveQuery<Note>(alice, new BsyncQuery<Note> { Where = n => n.Title.StartsWith('x') });
        await query.StartAsync();
        Assert.IsEmpty(query.Results);

        var gets = authority.Gets;
        var bobs = (await bob.GetAsync("doc"))!;
        bobs.Title = "bob";
        await bob.SaveAsync(bobs);
        await WaitUntil(() => authority.Gets > gets, "the live query probed the changed document");
        await Task.Delay(50);

        copy.Title = "copy of v1";
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(copy)).Confirmation, "The probe moved the copy's base to bob's version.");
        Assert.AreEqual("bob", (await bob.GetAsync("doc"))!.Title);
    }

    private static BsyncServerSyncCollection<Note> ServerCollection(IBsyncAuthority<Note> authority, string user, long clockMilliseconds) =>
        new(authority,
            _ => Task.FromResult(new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "test")), "default")),
            new BsyncHybridLogicalClock($"server-{user}", new ManualClock(clockMilliseconds)),
            NoteJson.Clone);

    private static BsyncSession<Note> LocalSession(InMemorySyncServerRef server) => new(new BsyncSessionOptions<Note>
    {
        Cloner = NoteJson.Clone,
        OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "device")),
        CreateTransport = _ => new ServerRefTransport(server),
        Interval = TimeSpan.FromMinutes(10),
    });

    [TestMethod(DisplayName = "I05: a server-connected create-only save replaces a deleted document; no other revision matches a tombstone")]
    public async Task ServerCreateOnlySaveReplacesATombstone()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var alice = ServerCollection(authority);
        using var bob = ServerCollection(authority, "bob");
        await bob.SaveAsync(new Note { Id = "doc", Title = "v1" });
        var read = (await alice.GetAsync("doc"))!;
        var deleted = await bob.DeleteAsync("doc");
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, deleted.Confirmation);
        Assert.IsNull(await alice.GetAsync("doc"));

        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(NoteJson.Clone(read), read.UpdatedAt)).Confirmation, "A save on the revision read before the deletion brought the document back.");
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(new Note { Id = "doc" }, deleted.UpdatedAt!.Value)).Confirmation, "A tombstone is no revision.");
        var created = await alice.SaveAsync(new Note { Id = "doc", Title = "again" }, BsyncHlcTimestamp.MinValue);

        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, created.Confirmation, "A create-only save over a tombstone never succeeds.");
        Assert.AreEqual("again", (await bob.GetAsync("doc"))!.Title);
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(new Note { Id = "doc" }, BsyncHlcTimestamp.MinValue)).Confirmation);
    }

    [TestMethod(DisplayName = "I05: a local create-only save replaces a deleted document")]
    public async Task LocalCreateOnlySaveReplacesATombstone()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        await using var session = LocalSession(server);
        IBsyncCollection<Note> notes = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("alice"));
        await notes.SaveAsync(new Note { Id = "doc", Title = "v1" });
        Assert.AreEqual(BsyncConfirmation.SavedLocally, (await notes.DeleteAsync("doc")).Confirmation);
        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        Assert.IsNull(await notes.GetAsync("doc"));

        var created = await notes.SaveAsync(new Note { Id = "doc", Title = "again" }, BsyncHlcTimestamp.MinValue);

        Assert.AreEqual(BsyncConfirmation.SavedLocally, created.Confirmation, "A create-only save over a tombstone never succeeds.");
        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        Assert.AreEqual("again", server.Get("doc").Title);
    }

    [TestMethod(DisplayName = "I05: after a conflict a server-connected delete conflicts again until the document is read again")]
    public async Task ServerDeleteAfterAConflictConflictsAgain()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var alice = ServerCollection(authority);
        using var bob = ServerCollection(authority, "bob");
        await bob.SaveAsync(new Note { Id = "doc", Title = "v1" });
        var editor = (await alice.GetAsync("doc"))!;
        var bobs = (await bob.GetAsync("doc"))!;
        bobs.Title = "bob";
        await bob.SaveAsync(bobs);
        editor.Title = "stale";
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(editor)).Confirmation);

        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.DeleteAsync("doc")).Confirmation, "The delete fell back to a version no read showed.");
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(NoteJson.Clone(editor))).Confirmation);
        Assert.AreEqual("bob", (await bob.GetAsync("doc"))!.Title);

        _ = await alice.GetAsync("doc"); // bob's version is shown now
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await alice.DeleteAsync("doc")).Confirmation);
        Assert.IsNull(await bob.GetAsync("doc"));
    }

    [TestMethod(DisplayName = "protocol 2.3: a server-connected write is stamped after the state it replaces, also by a process whose clock is behind")]
    public async Task ServerWritesAreStampedAfterTheStateTheyReplace()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(new ManualClock(5_000_000)));
        using var ahead = ServerCollection(authority, "bob", 5_000_000);
        using var behind = ServerCollection(authority, "alice", 1_000);
        await ahead.SaveAllAsync([new Note { Id = "plain" }, new Note { Id = "conditional" }, new Note { Id = "group" }, new Note { Id = "deleted" }]);
        var stamps = new Dictionary<string, BsyncHlcTimestamp>();
        foreach (var id in new[] { "plain", "conditional", "group", "deleted" })
        {
            stamps[id] = (await ahead.GetAsync(id))!.UpdatedAt;
        }

        var plain = (await behind.GetAsync("plain"))!;
        plain.Title = "edited";
        var conditional = NoteJson.Clone((await behind.GetAsync("conditional"))!);
        var group = (await behind.GetAsync("group"))!;
        var results = new Dictionary<string, BsyncWriteResult>
        {
            ["plain"] = await behind.SaveAsync(plain),
            ["conditional"] = await behind.SaveAsync(conditional, conditional.UpdatedAt),
            ["group"] = (await behind.SaveAllAsync([group])).Single(),
            ["deleted"] = await behind.DeleteAsync("deleted"),
        };

        foreach (var (id, result) in results)
        {
            Assert.AreEqual(BsyncConfirmation.AcceptedByServer, result.Confirmation, id);
            Assert.IsGreaterThan(stamps[id], result.UpdatedAt!.Value, $"The {id} write carries an earlier timestamp than the state it replaced.");
        }
    }

    /// <summary>Accepts every write as a rebuilt document with a timestamp of its own.</summary>
    private sealed class RebuildingHandler : IBsyncWriteHandler<Note>
    {
        public ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken)
        {
            var rebuilt = NoteJson.Clone(write.Submitted);
            rebuilt.UpdatedAt = new BsyncHlcTimestamp(write.Submitted.UpdatedAt.WallTime, write.Submitted.UpdatedAt.Counter + 1, "handler");
            return ValueTask.FromResult(BsyncWriteDecision<Note>.Accept(rebuilt));
        }
    }

    [TestMethod(DisplayName = "I05: a server-connected save reports the stored document's timestamp, so saves chain also when a write handler rebuilds documents")]
    public async Task ServerSaveReportsTheStoredTimestamp()
    {
        var options = NoteJson.ServerOptions();
        var authority = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            WriteHandler = new RebuildingHandler(),
        });
        using var alice = ServerCollection(authority);
        using var bob = ServerCollection(authority, "bob");

        var created = await alice.SaveAsync(new Note { Id = "doc", Title = "one" }, BsyncHlcTimestamp.MinValue);
        Assert.AreEqual((await bob.GetAsync("doc"))!.UpdatedAt, created.UpdatedAt);
        var second = await alice.SaveAsync(new Note { Id = "doc", Title = "two" }, created.UpdatedAt!.Value);
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, second.Confirmation, "The chained save was refused: the result did not name the stored revision.");
        var plain = await alice.SaveAsync(new Note { Id = "doc", Title = "three" });
        Assert.AreEqual((await bob.GetAsync("doc"))!.UpdatedAt, plain.UpdatedAt);
        Assert.AreEqual("three", (await bob.GetAsync("doc"))!.Title);
    }

    [TestMethod(DisplayName = "I11: a conflict decision made through the collection or an issue is refused once a newer server state arrived; the write result names its local revision")]
    public async Task LocalConditionalResolution()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        await using var session = LocalSession(server);
        IBsyncCollection<Note> notes = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("alice"));
        await notes.SaveAsync(new Note { Id = "doc", Title = "base" });
        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        var other = new TestReplica(server, "other", physicalClock: BsyncSystemPhysicalClock.Instance);
        await other.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "doc", Title = "theirs" });
        await other.Engine.SyncAsync();
        await notes.SaveAsync(new Note { Id = "doc", Title = "mine" });
        await notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10));
        var conflict = (await notes.GetConflictsAsync()).Single();
        var issue = (await notes.GetIssuesAsync()).Items.Single();
        Assert.AreEqual((BsyncIssueKind.Conflict, (BsyncHlcTimestamp?)conflict.Server.UpdatedAt), (issue.Kind, issue.ServerUpdatedAt));
        var item = new BsyncIssueItem<Note>(issue, notes);

        // A newer server state arrives while the decision is shown.
        await other.Engine.WriteAsync(new Note { Id = "doc", Title = "later" });
        await other.Engine.SyncAsync();
        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Background, TimeSpan.FromSeconds(10))).Reached);
        Assert.AreEqual("later", (await notes.GetConflictsAsync()).Single().Server.Title);

        Assert.AreEqual(BsyncConfirmation.Conflict, (await notes.ResolveConflictAsync("doc", new Note { Id = "doc", Title = "merged" }, conflict.Server.UpdatedAt)).Confirmation);
        Assert.AreEqual(BsyncConfirmation.Conflict, (await item.ResolveAsync(new Note { Id = "doc", Title = "merged" })).Confirmation, "The issue's decision overwrote the newer server state.");
        Assert.AreEqual(BsyncItemState.Conflicted, (await notes.GetItemStatusAsync("doc"))!.State, "Nothing was written.");

        // Decided again against the state now offered, the resolution is taken and can be awaited by its revision.
        var fresh = new BsyncIssueItem<Note>((await notes.GetIssuesAsync()).Items.Single(), notes);
        var resolved = await fresh.ResolveAsync(new Note { Id = "doc", Title = "merged" });
        Assert.AreEqual(BsyncConfirmation.SavedLocally, resolved.Confirmation);
        Assert.IsNotNull(resolved.LocalRevision);
        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Accepted("doc", resolved.LocalRevision!.Value), TimeSpan.FromSeconds(10))).Reached);
        Assert.AreEqual("merged", server.Get("doc").Title);
        Assert.AreEqual(BsyncConfirmation.NotFound, (await notes.ResolveConflictAsync("doc", new Note { Id = "doc" }, resolved.UpdatedAt!.Value)).Confirmation);

        var saved = await notes.SaveAsync(new Note { Id = "doc", Title = "after" });
        Assert.IsNotNull(saved.LocalRevision);
        Assert.IsTrue((await notes.SyncAsync(BsyncGoal.Accepted("doc", saved.LocalRevision!.Value), TimeSpan.FromSeconds(10))).Reached);
        Assert.IsNull((await ServerCollection(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions())).SaveAsync(new Note { Id = "x" })).LocalRevision);
    }

    [TestMethod(DisplayName = "I11: a server-connected collection keeps no conflict, also for a conditional resolution")]
    public async Task ServerConditionalResolutionFindsNoConflict()
    {
        using var alice = ServerCollection(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions()));
        IBsyncCollection<Note> notes = alice;

        var result = await notes.ResolveConflictAsync("doc", new Note { Id = "doc" }, BsyncHlcTimestamp.MinValue);

        Assert.AreEqual(BsyncConfirmation.NotFound, result.Confirmation);
        Assert.IsNull(await alice.GetAsync("doc"));
    }
}
