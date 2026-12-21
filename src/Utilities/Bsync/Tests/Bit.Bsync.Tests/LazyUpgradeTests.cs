using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// C5: documents an older app stored are upgraded lazily on read and before they are pushed, and can be rewritten in
/// pages without changing their sync state.
/// </summary>
[TestClass]
public sealed class LazyUpgradeTests
{
    // Version 2 of the app fills Body, which version 1 left empty. Pure and idempotent.
    private static Note Upgrade(Note note) =>
        note.Body.Length > 0 ? note : new Note { Id = note.Id, UpdatedAt = note.UpdatedAt, Deleted = note.Deleted, Title = note.Title, Body = "v2:" + note.Title };

    [TestMethod(DisplayName = "C5: an older app's documents read and push in the current shape, and are rewritten in pages with their sync state kept")]
    public async Task OlderDocumentsUpgrade()
    {
        var server = InMemorySyncServerRef.Create();
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);

        // Version 1 of the app wrote one synced and one pending document.
        var v1 = new TestReplica(server, "device", store: store);
        await v1.Engine.WriteAsync(new Note { Id = "synced", Title = "a" });
        await v1.Engine.SyncAsync();
        await v1.Engine.WriteAsync(new Note { Id = "pending", Title = "b" });

        // Version 2 opens the same store with an upgrade.
        var v2 = new TestReplica(server, "device", store: store, options: new BsyncOptions<Note> { Upgrade = Upgrade });
        var read = await v2.Engine.QueryAsync();
        var record = (await v2.Engine.GetAsync("pending"))!;

        AssertEx.All(read, note => Assert.StartsWith("v2:", note.Body));
        Assert.AreEqual("v2:b", record.Current.Body);
        Assert.AreEqual("", (await store.GetAsync("pending"))!.Current.Body); // lazily: the store still holds version 1

        await v2.Engine.SyncAsync();
        Assert.AreEqual("v2:b", server.Get("pending").Body); // pushed in the current shape

        await v1.Engine.WriteAsync(new Note { Id = "later", Title = "c" }); // pending, written by version 1 again
        string? after = null;
        var pages = 0;
        do
        {
            after = await v2.Engine.UpgradeStoredAsync(after, limit: 1);
            pages++;
        }
        while (after is not null);

        var rewritten = (await store.GetAsync("later"))!;
        Assert.IsTrue(pages >= 3);
        Assert.AreEqual("v2:c", rewritten.Current.Body);
        Assert.IsTrue(rewritten.IsDirty); // still waiting to be pushed
        Assert.AreEqual("v2:a", (await store.GetAsync("synced"))!.Current.Body);
    }

    [TestMethod(DisplayName = "C5: a kept conflict reads in the current shape, including the earlier local changes it keeps")]
    public async Task KeptConflictUpgrades()
    {
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        static Note V1(string title) => new() { Id = "n1", Title = title, UpdatedAt = new BsyncHlcTimestamp(1, 0, "device") };
        await store.UpdateAsync([new BsyncRecordUpdate<Note>("n1", _ => new BsyncRecord<Note>(V1("server"), V1("server"), IsDirty: false)
        {
            BaseVersion = 2,
            Conflict = new BsyncConflict<Note>(V1("server"), 2, V1("local"), V1("base")) { Earlier = [V1("earlier")] },
        })]);
        var v2 = new TestReplica(InMemorySyncServerRef.Create(), "device", store: store, options: new BsyncOptions<Note> { Upgrade = Upgrade });

        var conflict = (await v2.Engine.GetAsync("n1"))!.Conflict!;

        Assert.AreEqual(("v2:server", "v2:local", "v2:base"), (conflict.Server.Body, conflict.Local.Body, conflict.Base!.Body));
        Assert.AreSequenceEqual(["v2:earlier"], conflict.Earlier.Select(n => n.Body));
    }
}
