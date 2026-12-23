using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Conditional saves and conflict resolutions: an editor that kept a copy open while sync ran saves only on the revision it
/// read, checked atomically with the write, instead of silently overwriting a newer state.
/// </summary>
[TestClass]
public sealed class ConditionalWriteTests
{
    private static Note NoteOf(string id, string title = "") => new() { Id = id, Title = title };

    [TestMethod(DisplayName = "I01: a detached editor's save is refused after a background pull replaced the revision it read; the newer edit stays")]
    public async Task DetachedEditorIsNotRebasedSilently()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        await a.Engine.WriteAsync(NoteOf("d", "initial"));
        await a.Engine.SyncAsync();
        var draft = (await a.Engine.QueryAsync()).Single();
        var read = draft.UpdatedAt;
        await b.Engine.SyncAsync();
        await b.Engine.WriteAsync(NoteOf("d", "other edit"));
        await b.Engine.SyncAsync();
        await a.Engine.SyncAsync(); // the background pull: the open draft is now based on an older revision

        draft.Body = "my edit";
        var refused = await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.WriteAsync(draft, read));
        await a.Engine.SyncAsync();

        Assert.AreEqual(("d", (BsyncHlcTimestamp?)read), (refused.DocumentId, refused.Expected));
        Assert.AreEqual((await a.RecordAsync("d")).Current.UpdatedAt, refused.Actual);
        Assert.AreEqual(("other edit", ""), (server.Get("d").Title, server.Get("d").Body));
        Assert.IsFalse((await a.RecordAsync("d")).IsDirty);
    }

    [TestMethod(DisplayName = "I01: conditional saves chain on their receipts while each edit uploads in the background")]
    public async Task SavesChainOnTheirReceipts()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var created = await a.Engine.WriteAsync(NoteOf("d", "one"), BsyncHlcTimestamp.MinValue);
        await a.Engine.SyncAsync();

        var second = await a.Engine.WriteAsync(NoteOf("d", "two"), created.UpdatedAt);
        var third = await a.Engine.WriteAsync(NoteOf("d", "three"), second.UpdatedAt); // before the second uploads
        await a.Engine.SyncAsync();
        await a.Engine.WriteAsync(NoteOf("d", "four"), third.UpdatedAt); // after the third was accepted
        await a.Engine.SyncAsync();

        Assert.AreEqual("four", server.Get("d").Title);
    }

    [TestMethod(DisplayName = "I01: a conditional save is refused after another local save, and a create-only save when the record exists")]
    public async Task LocalSavesAndCreatesAreChecked()
    {
        var a = new TestReplica(InMemorySyncServerRef.Create(), "a");
        var first = await a.Engine.WriteAsync(NoteOf("d", "first"), BsyncHlcTimestamp.MinValue);
        await a.Engine.WriteAsync(NoteOf("d", "another editor"));

        await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.WriteAsync(NoteOf("d", "stale"), first.UpdatedAt));
        var exists = await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.WriteAsync(NoteOf("d", "create"), BsyncHlcTimestamp.MinValue));

        Assert.AreEqual(("d", (BsyncHlcTimestamp?)null), (exists.DocumentId, exists.Expected)); // expected no document: no sentinel
        Assert.AreEqual(("another editor", 2L), ((await a.RecordAsync("d")).Current.Title, (await a.RecordAsync("d")).LocalRevision));
        await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.WriteAsync(NoteOf("absent"), first.UpdatedAt));
        Assert.IsNull(await a.Engine.GetAsync("absent"));
    }

    [TestMethod(DisplayName = "I11: a conflict decision made against an older server state is refused once a newer one arrived")]
    public async Task StaleConflictDecisionIsRefused()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        await a.Engine.WriteAsync(NoteOf("d", "old"));
        await a.Engine.SyncAsync();
        await b.Engine.SyncAsync();
        await b.Engine.WriteAsync(NoteOf("d", "them"));
        await b.Engine.SyncAsync();
        await a.Engine.WriteAsync(NoteOf("d", "us"));
        await a.Engine.SyncAsync();
        var conflict = (await a.Engine.GetConflictsAsync()).Single().Conflict!;
        var resolution = conflict.Local;
        var seen = conflict.Server.UpdatedAt;
        await b.Engine.WriteAsync(NoteOf("d", "later"));
        await b.Engine.SyncAsync();
        await a.Engine.PullAsync();

        var refused = await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.ResolveConflictAsync("d", resolution, seen));
        await a.Engine.SyncAsync();

        Assert.AreEqual(("d", (BsyncHlcTimestamp?)seen), (refused.DocumentId, refused.Expected));
        Assert.AreEqual("later", server.Get("d").Title);
        var kept = (await a.RecordAsync("d")).Conflict!;
        Assert.AreEqual(("later", "us"), (kept.Server.Title, kept.Local.Title)); // still offered, against the newer state

        // Decided again against the state it now offers, the resolution is taken.
        Assert.IsNotNull(await a.Engine.ResolveConflictAsync("d", kept.Local, kept.Server.UpdatedAt));
        await a.Engine.SyncAsync();
        Assert.AreEqual("us", server.Get("d").Title);
    }

    [TestMethod(DisplayName = "I11: a conditional resolution of a document without a conflict returns null")]
    public async Task ConditionalResolutionWithoutConflictReturnsNull()
    {
        var a = new TestReplica(InMemorySyncServerRef.Create(), "a");
        var receipt = await a.Engine.WriteAsync(NoteOf("d", "x"));

        Assert.IsNull(await a.Engine.ResolveConflictAsync("d", NoteOf("d", "y"), receipt.UpdatedAt));
        Assert.IsNull(await a.Engine.ResolveConflictAsync("absent", NoteOf("absent"), receipt.UpdatedAt));
        Assert.AreEqual("x", (await a.RecordAsync("d")).Current.Title);
    }

    [TestMethod(DisplayName = "I01: a create-only save replaces a deleted document or one hidden after a reset; no other revision matches them")]
    public async Task CreateOnlySaveReplacesATombstoneOrAHiddenRecord()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var read = await a.Engine.WriteAsync(NoteOf("deleted", "v1"));
        var tombstone = (await a.Engine.DeleteAsync("deleted"))!.Value;
        await a.Engine.SyncAsync();

        // A save on the revision read before the deletion, or on the tombstone's own stamp, matches no live document.
        await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.WriteAsync(NoteOf("deleted", "stale"), read.UpdatedAt));
        var onTombstone = await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.WriteAsync(NoteOf("deleted", "stale"), tombstone.UpdatedAt));
        Assert.IsNull(onTombstone.Actual, "A tombstone is no revision.");
        await a.Engine.WriteAsync(NoteOf("deleted", "again"), BsyncHlcTimestamp.MinValue);

        await a.Engine.WriteAsync(NoteOf("kept"));
        await a.Engine.SyncAsync();
        var backup = server.Server.CreateBackup();
        var hiddenRead = await a.Engine.WriteAsync(NoteOf("hidden", "after the backup"));
        await a.Engine.SyncAsync();
        server.Restore(backup);
        Assert.IsTrue((await a.Engine.SyncAsync()).ResetPerformed);
        Assert.IsTrue((await a.RecordAsync("hidden")).MissingAfterReset);

        await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.WriteAsync(NoteOf("hidden", "stale"), hiddenRead.UpdatedAt));
        await a.Engine.WriteAsync(NoteOf("hidden", "recreated"), BsyncHlcTimestamp.MinValue);
        await a.Engine.SyncAsync();

        Assert.AreEqual(("again", "recreated"), (server.Get("deleted").Title, server.Get("hidden").Title));
    }

    [TestMethod(DisplayName = "I11: a conditional resolution that expected no server state reports no expected revision")]
    public async Task ConditionalResolutionExpectingNoStateHasNoExpectedRevision()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a");
        var b = new TestReplica(server, "b");
        await a.Engine.WriteAsync(NoteOf("d", "old"));
        await a.Engine.SyncAsync();
        await b.Engine.SyncAsync();
        await b.Engine.WriteAsync(NoteOf("d", "them"));
        await b.Engine.SyncAsync();
        await a.Engine.WriteAsync(NoteOf("d", "us"));
        await a.Engine.SyncAsync();
        var conflict = (await a.Engine.GetConflictsAsync()).Single().Conflict!;

        var refused = await Assert.ThrowsExactlyAsync<BsyncStaleWriteException>(() => a.Engine.ResolveConflictAsync("d", conflict.Local, BsyncHlcTimestamp.MinValue));

        Assert.AreEqual(("d", (BsyncHlcTimestamp?)null, (BsyncHlcTimestamp?)conflict.Server.UpdatedAt), (refused.DocumentId, refused.Expected, refused.Actual));
    }
}
