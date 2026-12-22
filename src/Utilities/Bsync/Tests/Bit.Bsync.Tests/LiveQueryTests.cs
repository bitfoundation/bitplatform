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

    [TestMethod(DisplayName = "D5: a paged live query shifts when a document skipped before its page is deleted or stops matching")]
    public async Task SkippedChangeShiftsPage()
    {
        for (var i = 1; i <= 6; i++)
        {
            await _notes.SaveAsync(new Note { Id = $"n{i}", Title = "a" });
        }

        await using var query = new BsyncLiveQuery<Note>(_notes, new BsyncQuery<Note> { Where = n => n.Title == "a", Skip = 2, Limit = 2 });
        await query.StartAsync();
        await SyncedAsync();
        Assert.AreSequenceEqual(["n3", "n4"], query.Results.Select(n => n.Id));

        await _notes.DeleteAsync("n1");
        await SyncedAsync();
        Assert.AreSequenceEqual(["n4", "n5"], query.Results.Select(n => n.Id));

        await _notes.SaveAsync(new Note { Id = "n2", Title = "b" }); // stops matching
        await SyncedAsync();
        Assert.AreSequenceEqual(["n5", "n6"], query.Results.Select(n => n.Id));
    }

    [TestMethod(DisplayName = "D5: changes announced from many threads while the query re-runs are all reflected once the burst ends")]
    public async Task ConcurrentChangesAreNotLost()
    {
        await using var query = new BsyncLiveQuery<Note>(_notes, new BsyncQuery<Note> { Where = n => n.Title == "a", Limit = 1000 });
        await query.StartAsync();

        for (var round = 0; round < 20; round++)
        {
            await Task.WhenAll(Enumerable.Range(0, 16).Select(i => Task.Run(() => _notes.SaveAsync(new Note { Id = $"r{round:00}-{i:00}", Title = "a" }))));
            var expected = (round + 1) * 16;
            for (var attempt = 0; attempt < 200 && query.Results.Count != expected; attempt++)
            {
                await Task.Delay(10);
            }

            Assert.AreEqual(expected, query.Results.Count, $"round {round}");
        }
    }

    [TestMethod(DisplayName = "D5: a change during a run in flight is judged against what that run publishes")]
    [DataRow(false, false, DisplayName = "deletion during the first run")]
    [DataRow(false, true, DisplayName = "a row leaving the filter during the first run")]
    [DataRow(true, false, DisplayName = "deletion during a manual refresh")]
    [DataRow(true, true, DisplayName = "a row leaving the filter during a manual refresh")]
    public async Task ChangeDuringRunInFlightIsJudgedAfterItPublishes(bool manualRefresh, bool leavesFilter)
    {
        var collection = System.Reflection.DispatchProxy.Create<IBsyncCollection<Note>, HeldCollection>();
        var fake = (HeldCollection)collection;
        await using var query = new BsyncLiveQuery<Note>(collection, new BsyncQuery<Note> { Where = n => n.Title.StartsWith('a') });
        Task run;
        if (manualRefresh)
        {
            await query.StartAsync();
            Assert.IsEmpty(query.Results);
            fake.Documents["d"] = new Note { Id = "d", Title = "apple" }; // arrives unannounced, as after an unknown change
            fake.HoldNextQuery();
            run = query.RefreshAsync();
        }
        else
        {
            fake.Documents["d"] = new Note { Id = "d", Title = "apple" };
            fake.HoldNextQuery();
            run = query.StartAsync();
        }

        // The run has read d; d changes and the change is announced before the run publishes.
        await fake.Captured.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (leavesFilter)
        {
            fake.Documents["d"] = new Note { Id = "d", Title = "banana" };
        }
        else
        {
            fake.Documents.TryRemove("d", out _);
        }

        fake.Notify!(new BsyncChange(BsyncChangeKind.Remote, ["d"]));
        await Task.WhenAny(fake.Probed.Task, Task.Delay(300)); // before the fix the change was judged (and dropped) here
        fake.Release.SetResult();
        await run;
        for (var attempt = 0; attempt < 200 && query.Results.Count > 0; attempt++)
        {
            await Task.Delay(10);
        }

        Assert.IsEmpty(query.Results, $"runs={query.Runs}");
    }

    /// <summary>A collection whose next query reads its documents at once and returns them only when released.</summary>
    public class HeldCollection : System.Reflection.DispatchProxy
    {
        private bool _hold;

        public System.Collections.Concurrent.ConcurrentDictionary<string, Note> Documents { get; } = new(StringComparer.Ordinal);

        public TaskCompletionSource Captured { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Probed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Action<BsyncChange>? Notify { get; private set; }

        public void HoldNextQuery() => _hold = true;

        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod!.Name)
            {
                case nameof(IBsyncCollection<Note>.Subscribe) when args![0] is Action<BsyncChange> onChanged:
                    Notify = onChanged;
                    return new BsyncUnsubscriber(() => Notify = null);
                case nameof(IBsyncCollection<Note>.QueryAsync):
                    var query = (BsyncQuery<Note>?)args![0] ?? new BsyncQuery<Note>();
                    IReadOnlyList<Note> snapshot = query.Apply(Documents.Values.Select(NoteJson.Clone));
                    if (!_hold)
                    {
                        return Task.FromResult(snapshot);
                    }

                    _hold = false;
                    Captured.TrySetResult();
                    return Release.Task.ContinueWith(_ => snapshot, TaskScheduler.Default);
                case nameof(IBsyncCollection<Note>.GetAsync):
                    Probed.TrySetResult();
                    return Task.FromResult(Documents.TryGetValue((string)args![0]!, out var document) ? NoteJson.Clone(document) : null);
                default:
                    throw new NotSupportedException(targetMethod.Name);
            }
        }
    }
}
