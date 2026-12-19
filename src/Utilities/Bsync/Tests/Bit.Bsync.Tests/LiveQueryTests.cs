using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// D5: change notifications carry the changed ids, and a live query re-runs only when a change can affect its results.
/// </summary>
[TestClass]
public sealed class LiveQueryTests
{
    private readonly InMemorySyncServerRef _server = InMemorySyncServerRef.Create();
    private BsyncSession<Note> _session = null!;
    private BsyncLocalSyncCollection<Note> _notes = null!;

    [TestInitialize]

    public Task InitializeAsync()
    {
        _session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "node")),
            CreateTransport = _ => new BsyncInProcessTransport<Note>(_server.Server),
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromHours(1),
        });
        _notes = new BsyncLocalSyncCollection<Note>(_session, _ => Task.FromResult("account"));
        return Task.CompletedTask;
    }

    [TestCleanup]

    public async Task DisposeAsync() => await _session.DisposeAsync();

    [TestMethod(DisplayName = "D5: a collection reports the ids of changed documents")]
    public async Task ChangesCarryIds()
    {
        var heard = new System.Collections.Concurrent.ConcurrentQueue<BsyncChange>();
        using var subscription = ((IBsyncCollection<Note>)_notes).Subscribe(heard.Enqueue);

        await _notes.SaveAsync(new Note { Id = "n1", Title = "x" });

        Assert.Contains(change => change.Ids.Contains("n1"), heard);
    }

    private async Task SyncedAsync()
    {
        for (var attempt = 0; attempt < 500 && _session.Status is not { State: BsyncState.Synced, Pending: 0 }; attempt++)
        {
            await Task.Delay(10);
        }

        await Task.Delay(150); // let the live query finish what the sync announced
    }

    [TestMethod(DisplayName = "D5: a live query re-runs for a change to a shown or newly matching document, and not for an unrelated one")]
    public async Task ReRunsOnlyWhenAffected()
    {
        await _notes.SaveAsync(new Note { Id = "a1", Title = "apple" });
        await using var query = new BsyncLiveQuery<Note>(_notes, new BsyncQuery<Note> { Where = n => n.Title.StartsWith('a') });
        await query.StartAsync();
        await SyncedAsync();
        Assert.AreSequenceEqual(["a1"], query.Results.Select(n => n.Id));

        var before = query.Runs;
        await _notes.SaveAsync(new Note { Id = "b1", Title = "banana" }); // neither shown nor matching
        await SyncedAsync();
        Assert.AreEqual(before, query.Runs); // the write and its upload touched nothing the query shows or matches

        await _notes.SaveAsync(new Note { Id = "a2", Title = "apricot" }); // newly matching
        await SyncedAsync();
        Assert.IsTrue(query.Runs > before);
        Assert.AreSequenceEqual(["a1", "a2"], query.Results.Select(n => n.Id));

        await _notes.SaveAsync(new Note { Id = "a1", Title = "avocado" }); // shown
        await SyncedAsync();
        Assert.AreEqual("avocado", query.Results.Single(n => n.Id == "a1").Title);

        await _notes.DeleteAsync("a2"); // shown, now gone
        await SyncedAsync();
        Assert.AreSequenceEqual(["a1"], query.Results.Select(n => n.Id));
    }
}
