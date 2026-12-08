using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SessionExecutionTests
{
    [TestMethod]
    public async Task PausedSessionSleepsUntilTriggeredAndCanResumeOrStop()
    {
        var store = new Store(); var transport = new Transport();
        await using var session = Session(store, transport);
        var synced = Signal(); var paused = Signal();
        session.Changed += () =>
        {
            if (session.Status.State == BsyncState.Synced) synced.TrySetResult();
            if (session.Status.State == BsyncState.Paused) paused.TrySetResult();
        };
        await session.GetEngineAsync("private-account");
        await synced.Task.WaitAsync(TimeSpan.FromSeconds(5));
        session.Pause(); session.RequestSync();
        await paused.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var counts = Volatile.Read(ref store.Counts); var pulls = transport.Pulls;
        await Task.Delay(100); // Let an erroneous tight loop perform observable storage work.
        Assert.AreEqual(counts, Volatile.Read(ref store.Counts));
        Assert.AreEqual(pulls, transport.Pulls);
        synced = Signal(); session.Resume();
        await synced.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsTrue(transport.Pulls > pulls);
        paused = Signal(); session.Pause(); session.RequestSync();
        await paused.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await session.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ZeroBudgetDoesNotOpenStorageAndCallerCancellationWins(bool canceled)
    {
        using var metrics = new Stops();
        using var caller = new CancellationTokenSource();
        if (canceled) caller.Cancel();
        var store = new Store(); var transport = new Transport();
        var engine = Engine(store, transport, new FakeTimeProvider());
        if (canceled) await Assert.ThrowsAsync<OperationCanceledException>(() => engine.SyncForAsync(TimeSpan.Zero, cancellationToken: caller.Token));
        else Assert.IsTrue((await engine.SyncForAsync(TimeSpan.Zero)).HasRemainingWork);
        Assert.AreEqual(0, store.Openings); Assert.AreEqual(0, transport.Pulls);
        metrics.AssertOne("sync_for", canceled ? "caller_canceled" : "budget_expired");
    }

    [TestMethod]
    public async Task UnrelatedCancellationIsNotReportedAsBudgetExpiry()
    {
        using var metrics = new Stops();
        var transport = new Transport { OnPull = _ => throw new OperationCanceledException("provider-specific stop") };
        await Assert.ThrowsAsync<OperationCanceledException>(() => Engine(new Store(), transport, new FakeTimeProvider()).SyncForAsync(TimeSpan.FromSeconds(10)));
        Assert.IsEmpty(metrics.Values);
    }

    [TestMethod]
    public async Task DeadlineIncludesTheReplicationGateAndDoesNotCancelItsOwner()
    {
        using var metrics = new Stops();
        var entered = Signal(); var release = Signal(); var time = new FakeTimeProvider();
        var transport = new Transport { OnPull = async ct => { entered.TrySetResult(); await release.Task.WaitAsync(ct); } };
        var engine = Engine(new Store(), transport, time);
        var owner = engine.SyncAsync();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var waiting = engine.SyncForAsync(TimeSpan.FromSeconds(1));
        time.Advance(TimeSpan.FromSeconds(2));
        try
        {
            Assert.IsTrue((await waiting.WaitAsync(TimeSpan.FromSeconds(5))).HasRemainingWork);
            Assert.IsFalse(owner.IsCompleted);
            Assert.AreEqual(1, transport.Pulls);
        }
        finally { release.TrySetResult(); await owner; }
        metrics.AssertOne("sync_for", "budget_expired");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CooperativeNetworkStopUsesInjectedTimeAndPreservesCallerReason(bool callerCanceled)
    {
        using var metrics = new Stops(); using var caller = new CancellationTokenSource();
        var entered = Signal(); var time = new FakeTimeProvider();
        var transport = new Transport { OnPull = async ct => { entered.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); } };
        var running = Engine(new Store(), transport, time).SyncForAsync(TimeSpan.FromSeconds(1), cancellationToken: caller.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (callerCanceled) caller.Cancel(); else time.Advance(TimeSpan.FromSeconds(2));
        if (callerCanceled) await Assert.ThrowsAsync<OperationCanceledException>(() => running);
        else Assert.IsTrue((await running.WaitAsync(TimeSpan.FromSeconds(5))).HasRemainingWork);
        metrics.AssertOne("sync_for", callerCanceled ? "caller_canceled" : "budget_expired");
    }

    [TestMethod]
    public async Task LateDiagnosticCallbackCannotTurnExpiredRunIntoCompletion()
    {
        using var metrics = new Stops(measureQueue: true);
        var time = new FakeTimeProvider();
        var store = new Store { OnCount = () => time.Advance(TimeSpan.FromSeconds(2)) };
        var result = await Engine(store, new Transport(), time).SyncForAsync(TimeSpan.FromSeconds(1));
        Assert.IsTrue(result.HasRemainingWork);
        Assert.AreEqual(1, store.Counts);
        metrics.AssertOne("sync_for", "budget_expired");
    }

    [TestMethod]
    public async Task CompleteAndRunLimitedResultsDoNotInventStopSignals()
    {
        using var metrics = new Stops();
        Assert.IsFalse((await Engine(new Store(), new Transport(), new FakeTimeProvider()).SyncForAsync(TimeSpan.FromSeconds(10))).HasRemainingWork);
        var transport = new Transport { More = true };
        var engine = new BsyncEngine<Document>(new Store(), transport, new BsyncHybridLogicalClock("node"), Clone,
            options: new() { TimeProvider = new FakeTimeProvider(), MaxPullPages = 1 });
        Assert.IsTrue((await engine.SyncForAsync(TimeSpan.FromSeconds(10), maxRuns: 2)).HasRemainingWork);
        Assert.AreEqual(2, transport.Pulls);
        Assert.IsEmpty(metrics.Values);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SessionRunReportsLeaseLossOrLifecycleStop(bool leaseLoss)
    {
        using var metrics = new Stops();
        var entered = Signal(); var lease = new Lease();
        var transport = new Transport { OnPull = async ct => { entered.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); } };
        await using var session = Session(new Store(), transport, lease);
        await session.GetEngineAsync("private-account");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (leaseLoss)
        {
            lease.Cancellation.Cancel();
            await metrics.Observed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        await session.SetReplicationEnabledAsync(false);
        Assert.IsTrue(lease.Disposed);
        metrics.AssertOne("session_run", leaseLoss ? "lease_lost" : "caller_canceled");
    }

    [TestMethod]
    public async Task NormalSessionLeaseDisposalDoesNotReportLoss()
    {
        using var metrics = new Stops(); var lease = new Lease(); var synced = Signal();
        await using var session = Session(new Store(), new Transport(), lease);
        session.Changed += () => { if (session.Status.State == BsyncState.Synced) synced.TrySetResult(); };
        await session.GetEngineAsync("private-account");
        await synced.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await session.SetReplicationEnabledAsync(false);
        Assert.IsTrue(lease.Disposed);
        Assert.IsEmpty(metrics.Values);
    }

    internal static BsyncSession<Document> Session(Store store, Transport transport, Lease? lease = null) => new(new()
    {
        Cloner = Clone,
        OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Document>(store, "node")),
        CreateTransport = _ => transport,
        Interval = TimeSpan.FromHours(1),
        FollowerRefresh = TimeSpan.FromHours(1),
        AcquireLease = lease is null ? null : (_, _) => Task.FromResult<IAsyncDisposable?>(lease),
    });
    private static BsyncEngine<Document> Engine(Store store, Transport transport, TimeProvider time) =>
        new(store, transport, new BsyncHybridLogicalClock("node"), Clone, options: new() { TimeProvider = time });
    internal static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal sealed class Document : IBsyncEntity
    {
        public string Id { get; set; } = "doc";
        public BsyncHlcTimestamp UpdatedAt { get; set; }
        public bool Deleted { get; set; }
    }
    private static Document Clone(Document doc) => new() { Id = doc.Id, UpdatedAt = doc.UpdatedAt, Deleted = doc.Deleted };
    internal sealed class Transport : IBsyncTransport<Document>
    {
        public int Pulls;
        public bool More;
        public Func<CancellationToken, Task>? OnPull;
        public async Task<BsyncPullResult<Document>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            var page = Interlocked.Increment(ref Pulls);
            if (OnPull is not null) await OnPull(cancellationToken);
            return new([], new BsyncCheckpoint($"page-{page}"), More);
        }
        public Task<BsyncPushResult<Document>> PushAsync(BsyncPushRequest<Document> request, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No pending documents.");
        public async IAsyncEnumerable<BsyncStreamEvent<Document>> StreamAsync(BsyncCheckpoint since, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        { await Task.CompletedTask; yield break; }
    }
    internal sealed class Lease : IBsyncExecutionLease
    {
        public CancellationTokenSource Cancellation { get; } = new();
        public bool Disposed;
        public CancellationToken Lost => Cancellation.Token;
        public ValueTask DisposeAsync() { Disposed = true; Cancellation.Cancel(); return ValueTask.CompletedTask; }
    }
    internal sealed class Store : IBsyncLocalStore<Document>, IAsyncDisposable
    {
        private readonly BsyncInMemoryLocalStore<Document> _inner = new(Clone);
        public int Counts; public int Openings;
        public Action? OnCount;
        public Func<CancellationToken, Task>? CountAsync;
        public int IssueReads;
        public bool Disposed;
        public async Task<int> CountDirtyAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Counts); OnCount?.Invoke();
            if (CountAsync is not null) await CountAsync(cancellationToken);
            return await _inner.CountDirtyAsync(CancellationToken.None);
        }
        public Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default)
        { Interlocked.Increment(ref IssueReads); return _inner.CountIssuesAsync(cancellationToken); }
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
        public Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default)
        { Interlocked.Increment(ref Openings); return _inner.GetClockHighWaterAsync(cancellationToken); }
        public Task<BsyncRecord<Document>?> GetAsync(string id, CancellationToken cancellationToken = default) => _inner.GetAsync(id, cancellationToken);
        public Task<IReadOnlyList<BsyncRecordUpdateResult<Document>>> UpdateAsync(IReadOnlyList<BsyncRecordUpdate<Document>> updates, BsyncReplicaCursor? cursor = null, CancellationToken cancellationToken = default) => _inner.UpdateAsync(updates, cursor, cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Document>>> GetPendingAsync(int limit, IReadOnlySet<string>? exclude = null, CancellationToken cancellationToken = default) => _inner.GetPendingAsync(limit, exclude, cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Document>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) => _inner.GetStaleAsync(generation, limit, cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Document>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default) => _inner.GetConflictsAsync(limit, cancellationToken);
        public Task<IReadOnlyList<BsyncRecord<Document>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default) => _inner.GetRejectedAsync(limit, cancellationToken);
        public Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default) => _inner.PurgeAsync(ids, generation, cancellationToken);
        public Task<IReadOnlyList<Document>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default) => _inner.QueryAsync(includeDeleted, cancellationToken);
        public Task<IReadOnlyList<Document>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default) => _inner.QueryPageAsync(afterId, limit, includeDeleted, cancellationToken);
        public Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default) => _inner.GetCursorAsync(cancellationToken);
    }
    private sealed class Stops : IDisposable
    {
        private readonly MeterListener _listener = new();
        public ConcurrentQueue<KeyValuePair<string, object?>[]> Values { get; } = new();
        public TaskCompletionSource Observed { get; } = Signal();
        public Stops(bool measureQueue = false)
        {
            _listener.InstrumentPublished = (i, l) =>
            { if (i.Meter.Name == BsyncDiagnostics.SourceName && (i.Name == "bsync.execution.stops" || measureQueue && i.Name == "bsync.queue.depth")) l.EnableMeasurementEvents(i); };
            _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            {
                var values = tags.ToArray();
                if (instrument.Name == "bsync.execution.stops" && !values.Any(t => t.Key == "bsync.operation" &&
                    t.Value is "sync_for" or "session_run")) return;
                Assert.AreEqual(1, value); Values.Enqueue(values); Observed.TrySetResult();
            });
            _listener.Start();
        }
        public void AssertOne(string operation, string reason)
        {
            var tags = Assert.ContainsSingle(Values); Assert.AreEqual(2, tags.Length);
            Assert.Contains(t => t.Key == "bsync.operation" && Equals(t.Value, operation), tags);
            Assert.Contains(t => t.Key == "bsync.reason" && Equals(t.Value, reason), tags);
        }
        public void Dispose() => _listener.Dispose();
    }
}
