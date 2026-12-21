using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Phase 8: access changes (revoke, regrant, filter change) and retention (purged tombstones, expired checkpoints,
/// receipt expiry), all through the reset machinery (docs/protocol.md §6.1).
/// </summary>
[TestClass]
public sealed class SelectiveSyncTests
{
    /// <summary>An authority whose read/write rules come from a mutable set of grants, fingerprinted per caller.</summary>
    private sealed class Grants
    {
        public HashSet<string> Visible { get; } = new(StringComparer.Ordinal);

        public int Version { get; private set; }

        public void Grant(params string[] ids)
        {
            Visible.UnionWith(ids);
            Version++;
        }

        public void Revoke(params string[] ids)
        {
            Visible.ExceptWith(ids);
            Version++;
        }

        public BsyncInMemorySyncServer<Note> Server()
        {
            var options = NoteJson.ServerOptions();
            return new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
            {
                Cloner = options.Cloner,
                Fingerprint = options.Fingerprint,
                PhysicalClock = options.PhysicalClock,
                CanRead = (context, note) => IsAdmin(context) || Visible.Contains(note.Id),
                CanWrite = (context, op, _) => IsAdmin(context) || Visible.Contains(op.DocumentId),
                ScopeFingerprint = context => IsAdmin(context) ? "admin" : $"grants:{Version}",
            });
        }

        private static bool IsAdmin(BsyncCallContext context) => context.Principal.Identity?.Name == "admin";
    }

    private static BsyncCallContext As(string user) => new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "test")), "default");

    private static TestReplica Replica(BsyncInMemorySyncServer<Note> server, string user, IBsyncConflictHandler<Note>? handler = null) =>
        new(new InMemorySyncServerRef(server), user, handler, transport: _ => new BsyncInProcessTransport<Note>(server, As(user)));

    [TestMethod(DisplayName = "T37 I07 I10: revoked documents are removed from the device; regranted ones return unchanged")]
    public async Task RevokeAndRegrant()
    {
        var grants = new Grants();
        var server = grants.Server();
        var admin = Replica(server, "admin");
        await admin.Engine.WriteAsync(new Note { Id = "a", Title = "shared" });
        await admin.Engine.WriteAsync(new Note { Id = "b", Title = "secret later" });
        await admin.Engine.SyncAsync();
        grants.Grant("a", "b");

        var alice = Replica(server, "alice");
        await alice.Engine.SyncAsync();
        Assert.AreSequenceEqual(["a", "b"], (await alice.Engine.QueryAsync()).Select(n => n.Id).Order());

        grants.Revoke("b");
        var afterRevoke = await alice.Engine.SyncAsync();

        Assert.IsTrue(afterRevoke.ResetPerformed);
        Assert.AreEqual(1, afterRevoke.PurgedAfterReset);
        Assert.IsNull(await alice.Engine.GetAsync("b")); // removed from the device, not merely hidden
        Assert.IsNotNull(server.GetVersion("b")); // not deleted on the server

        grants.Grant("b");
        var afterRegrant = await alice.Engine.SyncAsync();

        Assert.IsTrue(afterRegrant.ResetPerformed);
        Assert.AreEqual("secret later", (await alice.RecordAsync("b")).Current.Title);
        Assert.AreSequenceEqual(["a", "b"], (await alice.Engine.QueryAsync()).Select(n => n.Id).Order());
    }

    [TestMethod(DisplayName = "T36 I07 I19: a pending edit to a document that is no longer authorized is rejected and kept, never dropped")]
    public async Task PendingEditOnRevokedDocument()
    {
        var grants = new Grants();
        var server = grants.Server();
        var admin = Replica(server, "admin");
        await admin.Engine.WriteAsync(new Note { Id = "b", Title = "original" });
        await admin.Engine.SyncAsync();
        grants.Grant("b");
        var alice = Replica(server, "alice");
        await alice.Engine.SyncAsync();

        await alice.Engine.WriteAsync(new Note { Id = "b", Title = "edited offline" });
        grants.Revoke("b");
        var result = await alice.Engine.SyncAsync();

        Assert.AreEqual(1, result.Rejected);
        var record = await alice.RecordAsync("b");
        Assert.AreEqual("edited offline", record.Current.Title);
        Assert.AreEqual(BsyncPushErrorCodes.Forbidden, record.Rejection!.ErrorCode);
        Assert.AreEqual("original", server.Snapshot().Single().Title);
    }

    [TestMethod(DisplayName = "T37 I01 I11: a revoked document with a kept conflict is hidden, not purged, and the conflict stays listed")]
    public async Task RevokedConflictIsKept()
    {
        var grants = new Grants();
        var server = grants.Server();
        var admin = Replica(server, "admin");
        await admin.Engine.WriteAsync(new Note { Id = "b", Title = "base" });
        await admin.Engine.SyncAsync();
        grants.Grant("b");
        var alice = Replica(server, "alice");
        await alice.Engine.SyncAsync();
        await admin.Engine.WriteAsync(new Note { Id = "b", Title = "theirs" });
        await admin.Engine.SyncAsync();
        await alice.Engine.WriteAsync(new Note { Id = "b", Title = "mine" });
        Assert.AreEqual(1, (await alice.Engine.SyncAsync()).Conflicts);

        grants.Revoke("b");
        var result = await alice.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreEqual((0, 1), (result.PurgedAfterReset, result.MissingAfterReset));
        var record = await alice.RecordAsync("b");
        Assert.IsTrue(record.MissingAfterReset);
        Assert.AreEqual("mine", record.Conflict!.Local.Title);
        Assert.IsEmpty(await alice.Engine.QueryAsync());
        Assert.ContainsSingle(await alice.Engine.GetConflictsAsync());

        // Resolving is still possible; the server decides (here: forbidden, so it is kept as a rejection).
        await alice.Engine.ResolveConflictAsync("b", new Note { Id = "b", Title = "mine, resolved" });
        Assert.AreEqual(1, (await alice.Engine.SyncAsync()).Rejected);
        Assert.AreEqual("theirs", server.Snapshot().Single().Title);
    }

    [TestMethod(DisplayName = "T38 I07: a changed filter cannot reuse the old checkpoint")]
    public async Task FilterChange()
    {
        var category = "work";
        var options = NoteJson.ServerOptions();
        var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            CanRead = (_, note) => note.Body == category,
            ScopeFingerprint = _ => $"category={category}",
        });
        server.Push(new BsyncPushRequest<Note>(
        [
            new("o1", "w1", null, new Note { Id = "w1", Body = "work" }),
            new("o2", "h1", null, new Note { Id = "h1", Body = "home" }),
        ]));
        var client = Replica(server, "alice");
        await client.Engine.SyncAsync();
        Assert.AreSequenceEqual(["w1"], (await client.Engine.QueryAsync()).Select(n => n.Id));

        category = "home";
        var result = await client.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreSequenceEqual(["h1"], (await client.Engine.QueryAsync()).Select(n => n.Id)); // not ["h1", "w1"] and not []
    }

    [TestMethod(DisplayName = "T33 I10 I14: after tombstones are purged, a long-offline replica resets and does not resurrect the deleted document")]
    public async Task PurgedTombstonesDoNotResurrect()
    {
        var server = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        var active = Replica(server, "active");
        var offline = Replica(server, "offline");
        await active.Engine.WriteAsync(new Note { Id = "doomed" });
        await active.Engine.WriteAsync(new Note { Id = "kept" });
        await active.Engine.SyncAsync();
        await offline.Engine.SyncAsync();

        await active.Engine.DeleteAsync("doomed");
        await active.Engine.SyncAsync();
        var deletedAt = server.GetVersion("doomed")!.Value;
        await active.Engine.WriteAsync(new Note { Id = "kept", Title = "after purge" });
        await active.Engine.SyncAsync(); // its pull reaches the tombstone before it pushes the new write

        // The horizon trails the newest data (a retention period); purge through the tombstone.
        Assert.AreEqual(1, server.PurgeTombstones(deletedAt));

        // A replica that has pulled up to the horizon keeps syncing incrementally.
        Assert.IsFalse((await active.Engine.SyncAsync()).ResetPerformed);

        var result = await offline.Engine.SyncAsync();

        Assert.IsTrue(result.ResetPerformed);
        Assert.AreEqual(1, result.PurgedAfterReset);
        Assert.IsNull(await offline.Engine.GetAsync("doomed"));
        Assert.AreEqual("after purge", (await offline.RecordAsync("kept")).Current.Title);
        Assert.IsNull(server.GetVersion("doomed"));
    }

    [TestMethod(DisplayName = "T32 I10: an edit based on a purged document is rejected; writing it again recreates it explicitly")]
    public async Task ExplicitRestoreAfterPurge()
    {
        var server = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        var active = Replica(server, "active");
        var offline = Replica(server, "offline");
        await active.Engine.WriteAsync(new Note { Id = "doc", Title = "v1" });
        await active.Engine.SyncAsync();
        await offline.Engine.SyncAsync();
        await offline.Engine.WriteAsync(new Note { Id = "doc", Title = "edited long ago" });

        await active.Engine.DeleteAsync("doc");
        await active.Engine.SyncAsync();
        server.PurgeTombstones(server.HighestVersion);

        var rejected = await offline.Engine.SyncAsync();
        Assert.AreEqual(1, rejected.Rejected);
        var parked = await offline.RecordAsync("doc");
        Assert.AreEqual(BsyncPushErrorCodes.BaseExpired, parked.Rejection!.ErrorCode);
        Assert.IsNull(server.GetVersion("doc"));

        await offline.Engine.WriteAsync(new Note { Id = "doc", Title = "restored on purpose" });
        var restored = await offline.Engine.SyncAsync();

        Assert.AreEqual(1, restored.Pushed);
        Assert.AreEqual("restored on purpose", server.Snapshot().Single().Title);
    }

    [TestMethod(DisplayName = "T32 I10: an edit made while an edit based on a purged document was in flight is parked too, never sent as a new document")]
    public async Task LaterEditOfPurgedDocumentIsParked()
    {
        var server = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        var active = Replica(server, "active");
        var offline = Replica(server, "offline");
        var faulty = offline.Transport;
        await active.Engine.WriteAsync(new Note { Id = "doc", Title = "v1" });
        await active.Engine.SyncAsync();
        await offline.Engine.SyncAsync();
        await offline.Engine.WriteAsync(new Note { Id = "doc", Title = "edited long ago" });

        await active.Engine.DeleteAsync("doc");
        await active.Engine.SyncAsync();
        server.PurgeTombstones(server.HighestVersion);

        // The user edits again while the first edit is answered base-expired.
        faulty.AfterPush = async result =>
        {
            faulty.AfterPush = null;
            await offline.Engine.WriteAsync(new Note { Id = "doc", Title = "edited again" });
            return result;
        };
        await offline.Engine.SyncAsync();
        await offline.Engine.SyncAsync();

        var parked = await offline.RecordAsync("doc");
        Assert.AreEqual(BsyncPushErrorCodes.BaseExpired, parked.Rejection?.ErrorCode);
        Assert.AreEqual("edited again", parked.Current.Title);
        Assert.IsNull(server.GetVersion("doc"), "the deleted document must not come back without an explicit choice");

        Assert.IsNotNull(await offline.Engine.RetryRejectedAsync("doc"));
        await offline.Engine.SyncAsync();
        Assert.AreEqual("edited again", server.Snapshot().Single().Title);
    }

    [TestMethod(DisplayName = "T11 I04 I11: after its receipt expires, a replayed operation is answered as a conflict with its own write, never applied twice, and taken as accepted")]
    public async Task ReceiptExpiry()
    {
        var server = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        var client = Replica(server, "a", new BsyncServerWinsConflictHandler<Note>());
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "once" });
        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());
        var version = server.GetVersion("n1");
        Assert.AreEqual(1, server.PurgeReceipts(server.HighestVersion));

        var retry = await client.Engine.PushAsync();

        Assert.AreEqual((1, 0), (retry.Pushed, retry.Conflicts)); // a conflict with its own write is its acknowledgement
        Assert.AreEqual(version, server.GetVersion("n1")); // not written a second time
        Assert.IsFalse((await client.RecordAsync("n1")).IsDirty);
    }

    [TestMethod(DisplayName = "T11 I04 I11: a resend the server serializes differently (a changed document type) is sent again as a new operation, never parked or applied twice")]
    public async Task ResendAcrossShapeChangeIsReissued()
    {
        // The authority's serialization of the same document changes between two attempts, as after deploying a type
        // with a new member: the receipt's fingerprint no longer matches the resent operation.
        var shape = "v1";
        var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = NoteJson.Clone,
            Fingerprint = note => shape + NoteJson.Fingerprint(note),
            PhysicalClock = new ManualClock(1_000),
        });
        var client = Replica(server, "a", new BsyncServerWinsConflictHandler<Note>());
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "once" });
        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());
        var version = server.GetVersion("n1");

        shape = "v2";
        var retry = await client.Engine.PushAsync();

        // Reissued in the same run, not counted as rejected; a conflict with its own write is its acknowledgement.
        Assert.AreEqual((1, 0, 0), (retry.Pushed, retry.Conflicts, retry.Rejected));
        Assert.AreEqual(version, server.GetVersion("n1")); // not written a second time
        var record = await client.RecordAsync("n1");
        Assert.IsNull(record.Rejection, "a resend answered operation-id-reused is not parked");
        Assert.IsFalse(record.IsDirty);
        Assert.AreEqual("once", record.Current.Title);
    }

    // The server's serialization of a document changes when shape() does, as after deploying a type with a new member.
    private static BsyncInMemorySyncServer<Note> ShapeServer(Func<string> shape) => new(new BsyncInMemorySyncServerOptions<Note>
    {
        Cloner = NoteJson.Clone,
        Fingerprint = note => shape() + NoteJson.Fingerprint(note),
        PhysicalClock = new ManualClock(1_000),
    });

    // A counter in the title: a conflict adds the local increments since the base to the server's value.
    private static BsyncDelegateConflictHandler<Note> CounterMerge() => new(context =>
    {
        static int Count(Note? note) => note is null ? 0 : int.Parse(note.Title, System.Globalization.CultureInfo.InvariantCulture);
        var merged = context.Fork;
        merged.Title = (Count(context.RealMaster) + Count(context.Fork) - Count(context.AssumedMaster)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return BsyncConflictResolution<Note>.Resolve(merged);
    });

    [TestMethod(DisplayName = "T11 I04 I11: a change edited again after its response was lost is reissued unchanged under a new id: its own write is recognized and a counter counts each increment once")]
    public async Task ReissueKeepsTheOriginalOperation()
    {
        var shape = "v1";
        var server = ShapeServer(() => shape);
        var client = Replica(server, "a", CounterMerge());
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "1" });
        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "2" }); // one more increment, after the lost response

        shape = "v2";
        var first = await client.Engine.SyncAsync();
        var second = await client.Engine.SyncAsync();

        Assert.AreEqual((0, 0), (first.Rejected + second.Rejected, first.Conflicts + second.Conflicts));
        Assert.AreEqual("2", server.Snapshot().Single().Title); // the first increment was not applied twice
        var record = await client.RecordAsync("n1");
        Assert.AreEqual((false, "2"), (record.IsDirty, record.Current.Title));
        Assert.IsNull(record.Rejection);
    }

    [TestMethod(DisplayName = "T11 I04 I19: a dependency group answered operation-id-reused is reissued as a whole: never parked, applied once, and a later edit of a member counts once")]
    public async Task GroupReissueIsNotParked()
    {
        var shape = "v1";
        var server = ShapeServer(() => shape);
        var client = Replica(server, "a", CounterMerge());
        await client.Engine.SyncAsync(); // learns the server's features (groups)
        await client.Engine.WriteGroupAsync([new Note { Id = "order", Title = "1" }, new Note { Id = "line", Title = "1" }]);
        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());
        var line = server.GetVersion("line");
        await client.Engine.WriteAsync(new Note { Id = "order", Title = "2" });

        shape = "v2";
        var result = await client.Engine.SyncAsync();

        Assert.AreEqual((0, 0), (result.Rejected, result.Conflicts));
        Assert.IsEmpty(await client.Engine.GetRejectedAsync()); // nothing parked with group-failed
        Assert.AreEqual(0, await client.Engine.CountDirtyAsync());
        Assert.AreEqual(line, server.GetVersion("line")); // not written a second time
        Assert.AreEqual(("2", "1"), (server.Snapshot().Single(n => n.Id == "order").Title, server.Snapshot().Single(n => n.Id == "line").Title));
    }
}
