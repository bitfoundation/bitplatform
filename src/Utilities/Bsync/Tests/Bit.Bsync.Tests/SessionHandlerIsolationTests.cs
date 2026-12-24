using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Application handlers run on the sync path (a UI update off its dispatcher throws, for example): a throwing handler
/// must not stop replication, fail a committed write, leak the lease or the replica on stop, or freeze a live query.
/// </summary>
[TestClass]
public sealed class SessionHandlerIsolationTests
{
    private static async Task WaitUntil(Func<bool> condition, string what)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(10))
        {
            if (condition()) return;
            await Task.Delay(10);
        }

        Assert.Fail($"Timed out waiting for: {what}");
    }

    private static bool OnServer(InMemorySyncServerRef server, string id) => server.Server.Snapshot().Any(n => n.Id == id);

    private sealed class Harness
    {
        public Harness(BsyncCoordinator? coordinator = null, Func<BsyncSession<Note>, string, CancellationToken, Task<IAsyncDisposable?>>? lifecycle = null)
        {
            Session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
            {
                OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(Store, $"node-{account}")),
                CreateTransport = _ => new ServerRefTransport(Server),
                Cloner = NoteJson.Clone,
                AcquireLease = Lock.AcquireAsync,
                AttachLifecycle = lifecycle,
                Coordination = coordinator is null ? null : new BsyncCoordination(coordinator, "notes"),
                Host = "test",
                Interval = TimeSpan.FromMinutes(10),
                MinBackoff = TimeSpan.FromSeconds(1),
                MaxBackoff = TimeSpan.FromMinutes(1),
                FollowerRefresh = TimeSpan.FromMinutes(10),
            });
            Collection = new BsyncLocalSyncCollection<Note>(Session, _ => Task.FromResult("alice"));
        }

        public InMemorySyncServerRef Server { get; } = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);

        public TrackingStore Store { get; } = new();

        public ExclusiveLock Lock { get; } = new();

        public BsyncSession<Note> Session { get; }

        public BsyncLocalSyncCollection<Note> Collection { get; }
    }

    [TestMethod(DisplayName = "A throwing session Changed handler neither stops replication nor fails writes; stopping releases the lease and the store")]
    public async Task ThrowingSessionHandlerKeepsSyncingAndStopReleasesEverything()
    {
        var harness = new Harness();
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Session.Status.State == BsyncState.Synced, "first sync");

        var throwing = 0;
        harness.Session.Changed += () => { Interlocked.Increment(ref throwing); throw new InvalidOperationException("not on the dispatcher"); };
        var documents = 0;
        harness.Session.DocumentsChanged += _ => Interlocked.Increment(ref documents);

        var first = await harness.Collection.SaveAsync(new Note { Id = "n1", Title = "one" });
        Assert.AreEqual(BsyncConfirmation.SavedLocally, first.Confirmation);
        Assert.IsGreaterThan(0, Volatile.Read(ref documents), "a throwing Changed handler must not skip DocumentsChanged");
        await WaitUntil(() => OnServer(harness.Server, "n1"), "the first write uploaded");

        var second = await harness.Collection.SaveAsync(new Note { Id = "n2", Title = "two" });
        Assert.AreEqual(BsyncConfirmation.SavedLocally, second.Confirmation);
        await WaitUntil(() => OnServer(harness.Server, "n2"), "a later write uploaded by the same loop");
        await WaitUntil(() => harness.Session.Status is { State: BsyncState.Synced, Pending: 0 }, "synced again");
        Assert.IsGreaterThan(0, Volatile.Read(ref throwing));

        await harness.Session.StopAsync();
        Assert.IsTrue(harness.Store.Disposed, "the replica is closed");
        Assert.IsFalse(harness.Lock.Held, "the lease is released, so another session can take it");
    }

    [TestMethod(DisplayName = "A throwing coordinator Changed handler skips no other handler and does not stop the session")]
    public async Task ThrowingCoordinatorHandlerKeepsSyncing()
    {
        await using var coordinator = new BsyncCoordinator();
        var harness = new Harness(coordinator);
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => coordinator.Status.State == BsyncState.Synced, "first sync");

        coordinator.Changed += () => throw new InvalidOperationException("not on the dispatcher");
        var seen = 0;
        coordinator.Changed += () => Interlocked.Increment(ref seen);

        var receipt = await harness.Collection.SaveAsync(new Note { Id = "n1" });
        Assert.AreEqual(BsyncConfirmation.SavedLocally, receipt.Confirmation);
        await WaitUntil(() => OnServer(harness.Server, "n1"), "the write uploaded");
        await harness.Collection.SaveAsync(new Note { Id = "n2" });
        await WaitUntil(() => OnServer(harness.Server, "n2"), "a later write uploaded");
        Assert.IsGreaterThan(0, Volatile.Read(ref seen), "the handler after the throwing one still runs");

        await harness.Session.StopAsync();
        Assert.IsTrue(harness.Store.Disposed);
        Assert.IsFalse(harness.Lock.Held);
    }

    [TestMethod(DisplayName = "A committed write returns its receipt even when recording it afterwards fails")]
    public async Task CommittedWriteReturnsItsReceiptWhenTheStatusRefreshFails()
    {
        var harness = new Harness();
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Session.Status.State == BsyncState.Synced, "first sync");

        harness.Store.FailCountsAfterNextCommit();
        var receipt = await harness.Collection.SaveAsync(new Note { Id = "n1" });

        Assert.AreEqual(BsyncConfirmation.SavedLocally, receipt.Confirmation);
        harness.Store.Heal();
        harness.Session.RequestSync();
        await WaitUntil(() => OnServer(harness.Server, "n1"), "the committed write uploaded");
    }

    [TestMethod(DisplayName = "Stopping runs every cleanup step even when one of them throws")]
    public async Task StopReleasesTheStoreAndLeaseWhenACleanupStepThrows()
    {
        var harness = new Harness(lifecycle: (_, _, _) => Task.FromResult<IAsyncDisposable?>(new ThrowingDisposable()));
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Session.Status.State == BsyncState.Synced, "first sync");

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(harness.Session.StopAsync);

        Assert.IsTrue(harness.Store.Disposed, "the replica is closed");
        Assert.IsFalse(harness.Lock.Held, "the lease is released");
        Assert.AreEqual(BsyncState.Stopped, harness.Session.Status.State);
    }

    [TestMethod(DisplayName = "A throwing live-query handler does not stop later refreshes")]
    public async Task ThrowingLiveQueryHandlerDoesNotFreezeIt()
    {
        var harness = new Harness();
        await using var _ = harness.Session;
        await using var query = new BsyncLiveQuery<Note>(harness.Collection);
        await query.StartAsync();
        query.Changed += () => throw new InvalidOperationException("not on the dispatcher");

        await harness.Collection.SaveAsync(new Note { Id = "n1" });
        await WaitUntil(() => query.Results.Any(n => n.Id == "n1"), "the first change shown");
        await harness.Collection.SaveAsync(new Note { Id = "n2" });
        await WaitUntil(() => query.Results.Any(n => n.Id == "n2"), "a later change shown");
        Assert.IsNull(query.Error, "a handler's exception is not a query failure");
    }

    [TestMethod(DisplayName = "Live queries started concurrently leave no subscription behind once disposed")]
    public async Task ConcurrentStartsLeaveNoSubscriptionAfterDispose()
    {
        var harness = new Harness();
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        var field = typeof(BsyncSession<Note>).GetField(nameof(BsyncSession<Note>.DocumentsChanged), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        for (var round = 0; round < 50; round++)
        {
            var query = new BsyncLiveQuery<Note>(harness.Collection);
            using var start = new Barrier(4);
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => { start.SignalAndWait(); return query.StartAsync(); })));
            await query.DisposeAsync();
            Assert.IsNull(field.GetValue(harness.Session), $"round {round}: a subscription outlived the dispose");
        }
    }

    /// <summary>A Web Lock stand-in: one holder at a time.</summary>
    private sealed class ExclusiveLock
    {
        private int _held;

        public bool Held => Volatile.Read(ref _held) == 1;

        public Task<IAsyncDisposable?> AcquireAsync(string account, CancellationToken cancellationToken) =>
            Task.FromResult<IAsyncDisposable?>(Interlocked.CompareExchange(ref _held, 1, 0) == 0 ? new Release(this) : null);

        private sealed class Release(ExclusiveLock owner) : IAsyncDisposable
        {
            public ValueTask DisposeAsync()
            {
                Volatile.Write(ref owner._held, 0);
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class ThrowingDisposable : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => throw new InvalidOperationException("lifecycle cleanup failed");
    }

    /// <summary>An in-memory store that records its disposal and can fail one count of pending work.</summary>
    private sealed class TrackingStore : IBsyncLocalStore<Note>, IAsyncDisposable
    {
        private readonly BsyncInMemoryLocalStore<Note> _inner = new(NoteJson.Clone);
        private volatile bool _armed;
        private volatile bool _failCounts;

        public bool Disposed { get; private set; }

        /// <summary>Counting pending work fails from the next commit on, until <see cref="Heal"/>.</summary>
        public void FailCountsAfterNextCommit() => _armed = true;

        public void Heal() => _failCounts = _armed = false;

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }

        public Task<int> CountDirtyAsync(CancellationToken cancellationToken = default) =>
            _failCounts ? throw new InvalidOperationException("count failed") : _inner.CountDirtyAsync(cancellationToken);

        public async Task<IReadOnlyList<BsyncRecordUpdateResult<Note>>> UpdateAsync(IReadOnlyList<BsyncRecordUpdate<Note>> updates, BsyncReplicaCursor? cursor = null, CancellationToken cancellationToken = default)
        {
            var results = await _inner.UpdateAsync(updates, cursor, cancellationToken);
            if (_armed)
            {
                _armed = false;
                _failCounts = true;
            }

            return results;
        }
        public Task<BsyncRecord<Note>?> GetAsync(string id, CancellationToken cancellationToken = default) => _inner.GetAsync(id, cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Note>>> GetPendingAsync(int limit, IReadOnlySet<string>? exclude = null, CancellationToken cancellationToken = default) => _inner.GetPendingAsync(limit, exclude, cancellationToken);
        public Task<IReadOnlyList<Note>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default) => _inner.QueryAsync(includeDeleted, cancellationToken);
        public Task<IReadOnlyList<Note>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default) => _inner.QueryPageAsync(afterId, limit, includeDeleted, cancellationToken);
        public Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default) => _inner.GetCursorAsync(cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Note>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) => _inner.GetStaleAsync(generation, limit, cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Note>>> GetStaleAsync(long generation, int limit, string? afterId, CancellationToken cancellationToken = default) => _inner.GetStaleAsync(generation, limit, afterId, cancellationToken);
        public Task<int> CountLiveAsync(CancellationToken cancellationToken = default) => _inner.CountLiveAsync(cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Note>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default) => _inner.GetConflictsAsync(limit, cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Note>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default) => _inner.GetRejectedAsync(limit, cancellationToken);
        public Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default) => _inner.PurgeAsync(ids, generation, cancellationToken);
        public Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default) => _inner.GetClockHighWaterAsync(cancellationToken);
        public Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default) => _inner.CountIssuesAsync(cancellationToken);
    }
}
