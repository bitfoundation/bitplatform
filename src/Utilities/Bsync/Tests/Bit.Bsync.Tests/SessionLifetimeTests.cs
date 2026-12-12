using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Document = Bit.Bsync.Tests.SessionExecutionTests.Document;
using Store = Bit.Bsync.Tests.SessionExecutionTests.Store;
using Lease = Bit.Bsync.Tests.SessionExecutionTests.Lease;

namespace Bit.Bsync.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SessionLifetimeTests
{
    private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static BsyncSession<Document> Session(Store store, HintTransport transport,
        Func<string, CancellationToken, Task<IAsyncDisposable?>>? acquire = null,
        BsyncCoordinator? coordinator = null, TimeProvider? time = null, bool hints = false) => new(new()
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Document>(store, "node")),
            Cloner = d => new Document { Id = d.Id, UpdatedAt = d.UpdatedAt, Deleted = d.Deleted },
            CreateTransport = _ => transport,
            AcquireLease = acquire,
            LiveHints = hints,
            Coordination = coordinator is null ? null : new(coordinator, "documents"),
            Interval = TimeSpan.FromHours(1),
            FollowerRefresh = TimeSpan.FromHours(1),
            MinBackoff = TimeSpan.FromMinutes(1),
            MaxBackoff = TimeSpan.FromMinutes(1),
            TimeProvider = time ?? TimeProvider.System,
        });

    [TestMethod]
    [DataRow("granted")]
    [DataRow("denied")]
    [DataRow("lost")]
    public async Task LateAcquisitionIsJoinedWithoutStartingStatusReadsOrReplication(string outcome)
    {
        using var metrics = new Stops("session_lease");
        var entered = Signal(); var release = Signal(); var canceled = Signal(); var store = new Store(); var transport = new HintTransport();
        var lease = new Lease(); CancellationToken callbackToken = default;
        await using var session = Session(store, transport, async (_, ct) =>
        {
            callbackToken = ct; using var registration = ct.Register(() => canceled.TrySetResult());
            entered.SetResult(); await release.Task;
            if (outcome == "lost") lease.Cancellation.Cancel();
            return outcome == "denied" ? null : lease;
        });
        await session.GetEngineAsync("private-account");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var stopping = session.StopAsync();
        try { await canceled.Task.WaitAsync(TimeSpan.FromSeconds(5)); Assert.IsTrue(callbackToken.IsCancellationRequested); Assert.IsFalse(stopping.IsCompleted); Assert.IsFalse(store.Disposed); }
        finally { release.TrySetResult(); }
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(0, store.Counts); Assert.AreEqual(0, store.IssueReads); Assert.AreEqual(0, transport.Pulls);
        Assert.AreEqual(outcome != "denied", lease.Disposed); Assert.IsTrue(store.Disposed);
        metrics.AssertOne("caller_canceled");
    }

    [TestMethod]
    public async Task CooperativeAcquisitionCancellationReportsOneStop()
    {
        using var metrics = new Stops("session_lease"); var entered = Signal();
        await using var session = Session(new(), new(), async (_, ct) =>
        { entered.SetResult(); await Task.Delay(Timeout.Infinite, ct); return null; });
        await session.GetEngineAsync("private-account"); await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await session.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        metrics.AssertOne("caller_canceled");
    }

    [TestMethod]
    public async Task AlreadyLostLeaseNeverStartsReplicationAndIsNotCountedAgainOnDisposal()
    {
        using var metrics = new Stops("session_lease"); var lease = new Lease(); lease.Cancellation.Cancel();
        var follower = Signal(); var transport = new HintTransport();
        await using var session = Session(new(), transport, (_, _) => Task.FromResult<IAsyncDisposable?>(lease));
        session.Changed += () => { if (session.Status.State == BsyncState.Follower) follower.TrySetResult(); };
        await session.GetEngineAsync("private-account"); await follower.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await session.StopAsync();
        Assert.AreEqual(0, transport.Pulls); Assert.IsTrue(lease.Disposed); metrics.AssertOne("lease_lost");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task OrdinaryGrantOrDenialDoesNotInventAStop(bool denied)
    {
        using var metrics = new Stops("session_lease"); var lease = new Lease(); var settled = Signal();
        await using var session = Session(new(), new(), (_, _) => Task.FromResult<IAsyncDisposable?>(denied ? null : lease));
        session.Changed += () => { if (session.Status.State == (denied ? BsyncState.Follower : BsyncState.Synced)) settled.TrySetResult(); };
        await session.GetEngineAsync("private-account"); await settled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await session.StopAsync(); Assert.IsEmpty(metrics.Reasons); Assert.AreEqual(!denied, lease.Disposed);
    }

    [TestMethod]
    public async Task UnrelatedAcquisitionCancellationRemainsAnErrorWithoutAStopSignal()
    {
        using var metrics = new Stops("session_lease"); var failed = Signal();
        await using var session = Session(new(), new(), (_, _) => throw new OperationCanceledException("provider error"));
        session.Changed += () => { if (session.Status.State == BsyncState.AttentionRequired) failed.TrySetResult(); };
        await session.GetEngineAsync("private-account"); await failed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await session.StopAsync(); Assert.IsEmpty(metrics.Reasons);
    }

    [TestMethod]
    public async Task SessionJoinsLateHintAndDisposesIteratorWithoutConsumingMoreItems()
    {
        using var metrics = new Stops("session_hints");
        var entered = Signal(); var release = Signal(); var disposed = false; var afterYield = 0; var hintToken = CancellationToken.None;
        async IAsyncEnumerable<BsyncStreamEvent<Document>> Hints([EnumeratorCancellation] CancellationToken ct)
        {
            try { hintToken = ct; entered.SetResult(); await release.Task; yield return BsyncStreamEvent<Document>.Resync(); afterYield++; }
            finally { disposed = true; }
        }
        var store = new Store();
        await using var session = Session(store, new() { Hints = Hints }, hints: true);
        await session.GetEngineAsync("private-account"); await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var stopping = session.StopAsync();
        try
        {
            Assert.IsFalse(stopping.IsCompleted); Assert.IsFalse(store.Disposed);
            // StopAsync may still be waiting for the session's lifecycle lock: the hint arrives late only once the stop
            // has been requested, which is the case this test is about.
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!hintToken.IsCancellationRequested && DateTime.UtcNow < deadline) await Task.Delay(5);
            Assert.IsTrue(hintToken.IsCancellationRequested);
        }
        finally { release.TrySetResult(); }
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsTrue(disposed); Assert.IsTrue(store.Disposed); Assert.AreEqual(0, afterYield); metrics.AssertOne("caller_canceled");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task HintBackoffUsesInjectedTimeAndCancellationStopsWithoutReconnecting(bool multiplexed)
    {
        using var metrics = new Stops(multiplexed ? "coordinator_hints" : "session_hints");
        var time = new TimerClock(); var attempts = 0;
        async IAsyncEnumerable<string> Hints([EnumeratorCancellation] CancellationToken ct)
        { Interlocked.Increment(ref attempts); await Task.CompletedTask; if (attempts > 0) throw new OperationCanceledException("unrelated stream error"); yield break; }
        async IAsyncEnumerable<BsyncStreamEvent<Document>> OwnHints([EnumeratorCancellation] CancellationToken ct)
        { await foreach (var _ in Hints(ct)) yield return BsyncStreamEvent<Document>.Resync(); }
        await using var coordinator = new BsyncCoordinator(new() { TimeProvider = time, Hints = multiplexed ? (_, _, ct) => Hints(ct) : null });
        await using var session = Session(new(), new() { Hints = OwnHints }, coordinator: multiplexed ? coordinator : null,
            time: time, hints: true, acquire: (_, _) => Task.FromResult<IAsyncDisposable?>(null));
        // Session follower waits are one hour; only the hint retry creates a timer within one minute.
        time.Observe = delay => delay <= TimeSpan.FromMinutes(1) && Volatile.Read(ref attempts) > 0;
        await session.GetEngineAsync("private-account"); await time.TimerCreated.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(1, attempts); Assert.IsEmpty(metrics.Reasons);
        await session.StopAsync(); await coordinator.DisposeAsync();
        time.Advance(TimeSpan.FromDays(1)); Assert.AreEqual(1, attempts); metrics.AssertOne("caller_canceled");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task UnsupportedHintsFinishWithoutInventingCancellation(bool multiplexed)
    {
        using var metrics = new Stops(multiplexed ? "coordinator_hints" : "session_hints"); var unsupported = Signal();
        async IAsyncEnumerable<string> Hints([EnumeratorCancellation] CancellationToken ct)
        { unsupported.TrySetResult(); await Task.FromException(new NotSupportedException()); yield break; }
        async IAsyncEnumerable<BsyncStreamEvent<Document>> OwnHints([EnumeratorCancellation] CancellationToken ct)
        { await foreach (var _ in Hints(ct)) yield return BsyncStreamEvent<Document>.Resync(); }
        await using var coordinator = new BsyncCoordinator(new() { Hints = multiplexed ? (_, _, ct) => Hints(ct) : null });
        await using var session = Session(new(), new() { Hints = OwnHints }, coordinator: multiplexed ? coordinator : null, hints: true);
        await session.GetEngineAsync("private-account"); await unsupported.Task.WaitAsync(TimeSpan.FromSeconds(5));
        // Completion of fallback is observable through the session's own iterator, after the shared catch has returned.
        await Task.Delay(50);
        Assert.IsEmpty(metrics.Reasons);
        await session.StopAsync(); await coordinator.DisposeAsync(); Assert.IsEmpty(metrics.Reasons);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReplacementHintsJoinPredecessorAndIgnoreLateItemsOrUnsupported(bool unsupported)
    {
        // Exercise root CancelAsync racing a queued replacement's linked-token callback.
        // Both admitted listener lifetimes must still report shutdown, even if the provider never starts.
        for (var iteration = 0; iteration < 25; iteration++) await CheckReplacementShutdown(unsupported);
    }

    private static async Task CheckReplacementShutdown(bool unsupported)
    {
        using var metrics = new Stops("coordinator_hints");
        var entered = Signal(); var release = Signal(); var disposed = false; var afterYield = 0; var accounts = new ConcurrentQueue<string>();
        async IAsyncEnumerable<string> Hints(string account, [EnumeratorCancellation] CancellationToken ct)
        {
            accounts.Enqueue(account);
            try
            {
                entered.TrySetResult(); await release.Task;
                if (unsupported) throw new NotSupportedException();
                yield return "documents"; afterYield++;
            }
            finally { disposed = true; }
        }
        await using var coordinator = new BsyncCoordinator(new() { Hints = (account, _, ct) => Hints(account, ct) });
        var transport = new HintTransport();
        await using var session = Session(new(), transport, coordinator: coordinator, hints: true);
        await session.GetEngineAsync("first-account"); await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await session.GetEngineAsync("second-account");
        var stopping = coordinator.DisposeAsync().AsTask();
        try { Assert.IsFalse(stopping.IsCompleted); Assert.IsFalse(disposed); }
        finally { release.TrySetResult(); }
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreSequenceEqual(new[] { "first-account" }, accounts.ToArray()); Assert.IsTrue(disposed);
        Assert.AreEqual(0, afterYield); Assert.AreEqual(0, transport.Streams);
        Assert.AreSequenceEqual(new[] { "caller_canceled", "caller_canceled" }, metrics.Reasons.ToArray());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AccountSwitchStartsReplacementOnlyAfterOldIteratorDisposal(bool unsupported)
    {
        using var metrics = new Stops("coordinator_hints");
        var firstEntered = Signal(); var release = Signal(); var nextEntered = Signal(); var firstDisposed = false; var afterYield = 0;
        async IAsyncEnumerable<string> Hints(string account, [EnumeratorCancellation] CancellationToken ct)
        {
            if (account == "first")
            {
                try
                {
                    firstEntered.TrySetResult(); await release.Task;
                    if (unsupported) throw new NotSupportedException();
                    yield return "documents"; afterYield++;
                }
                finally { firstDisposed = true; }
            }
            else
            {
                Assert.IsTrue(firstDisposed); nextEntered.TrySetResult(); await Task.Delay(Timeout.Infinite, ct);
            }
        }
        await using var coordinator = new BsyncCoordinator(new() { Hints = (account, _, ct) => Hints(account, ct) });
        var transport = new HintTransport();
        await using var session = Session(new(), transport, coordinator: coordinator, hints: true);
        await session.GetEngineAsync("first"); await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try { await session.GetEngineAsync("second"); Assert.IsFalse(nextEntered.Task.IsCompleted); }
        finally { release.TrySetResult(); }
        await nextEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(0, afterYield); Assert.AreEqual(0, transport.Streams); metrics.AssertOne("caller_canceled");
        await coordinator.DisposeAsync();
        Assert.AreSequenceEqual(new[] { "caller_canceled", "caller_canceled" }, metrics.Reasons.ToArray());
    }

    private sealed class HintTransport : IBsyncTransport<Document>
    {
        private readonly SessionExecutionTests.Transport _inner = new();
        public Func<CancellationToken, IAsyncEnumerable<BsyncStreamEvent<Document>>>? Hints;
        public int Pulls => _inner.Pulls;
        public int Streams;
        public Task<BsyncPullResult<Document>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) => _inner.PullAsync(request, cancellationToken);
        public Task<BsyncPushResult<Document>> PushAsync(BsyncPushRequest<Document> request, CancellationToken cancellationToken = default) => _inner.PushAsync(request, cancellationToken);
        public IAsyncEnumerable<BsyncStreamEvent<Document>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default)
        { Interlocked.Increment(ref Streams); return Hints?.Invoke(cancellationToken) ?? _inner.StreamAsync(since, cancellationToken); }
    }

    private sealed class TimerClock : TimeProvider
    {
        private readonly FakeTimeProvider _inner = new();
        public TaskCompletionSource TimerCreated { get; } = Signal();
        public Func<TimeSpan, bool>? Observe;
        public override long TimestampFrequency => _inner.TimestampFrequency;
        public override long GetTimestamp() => _inner.GetTimestamp();
        public override DateTimeOffset GetUtcNow() => _inner.GetUtcNow();
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        { var timer = _inner.CreateTimer(callback, state, dueTime, period); if (Observe?.Invoke(dueTime) == true) TimerCreated.TrySetResult(); return timer; }
        public void Advance(TimeSpan amount) => _inner.Advance(amount);
    }

    private sealed class Stops : IDisposable
    {
        private readonly MeterListener _listener = new();
        public ConcurrentQueue<string> Reasons { get; } = new();
        public Stops(string operation)
        {
            _listener.InstrumentPublished = (i, l) =>
            { if (i.Meter.Name == BsyncDiagnostics.SourceName && i.Name == "bsync.execution.stops") l.EnableMeasurementEvents(i); };
            _listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
            {
                var all = tags.ToArray();
                if (!all.Any(t => t.Key == "bsync.operation" && Equals(t.Value, operation))) return;
                Assert.AreEqual(1, value); Assert.AreEqual(2, all.Length);
                Reasons.Enqueue((string)all.Single(t => t.Key == "bsync.reason").Value!);
            });
            _listener.Start();
        }
        public void AssertOne(string reason) => Assert.AreEqual(reason, Assert.ContainsSingle(Reasons));
        public void Dispose() => _listener.Dispose();
    }
}
