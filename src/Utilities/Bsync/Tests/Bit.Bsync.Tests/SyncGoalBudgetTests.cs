using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Document = Bit.Bsync.Tests.SessionExecutionTests.Document;
using Store = Bit.Bsync.Tests.SessionExecutionTests.Store;
using GoalTransport = Bit.Bsync.Tests.SessionExecutionTests.Transport;

namespace Bit.Bsync.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SyncGoalBudgetTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(1);
    private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static BsyncSession<Document> Session(Store store, FakeTimeProvider time,
        Func<BsyncSessionOptions<Document>, BsyncSessionOptions<Document>>? configure = null)
    {
        var options = new BsyncSessionOptions<Document>
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Document>(store, "node")),
            CreateTransport = _ => new GoalTransport(),
            StartReplication = false,
            TimeProvider = time,
            Cloner = d => new Document { Id = d.Id, UpdatedAt = d.UpdatedAt, Deleted = d.Deleted },
            Interval = TimeSpan.FromHours(1),
        };
        return new(configure is null ? options : configure(options));
    }

    [TestMethod]
    public async Task ZeroBudgetDoesNotResolveOrOpenAndReportsUnknownObservation()
    {
        var store = new Store(); var resolves = 0; var opens = 0;
        await using var session = Session(store, new(), o => o with
        { OpenReplica = (_, _) => { opens++; return Task.FromResult(new BsyncLocalReplica<Document>(store, "node")); } });
        var collection = new BsyncLocalSyncCollection<Document>(session, _ => { resolves++; return Task.FromResult("account"); });
        var result = await collection.SyncAsync(BsyncGoal.Accepted("wanted", 1), TimeSpan.Zero);
        Assert.IsFalse(result.Reached); Assert.IsFalse(result.HasObservation);
        Assert.ContainsSingle(result.Unaccepted);
        Assert.AreEqual(0, resolves); Assert.AreEqual(0, opens); Assert.AreEqual(0, store.Counts);
    }

    [TestMethod]
    public async Task AccountResolutionConsumesOriginalBudgetBeforeOpening()
    {
        var time = new FakeTimeProvider(); var opens = 0;
        await using var session = Session(new(), time, o => o with
        { OpenReplica = (_, _) => { opens++; return Task.FromResult(new BsyncLocalReplica<Document>(new Store(), "node")); } });
        var collection = new BsyncLocalSyncCollection<Document>(session, _ => { time.Advance(TimeSpan.FromSeconds(2)); return Task.FromResult("account"); });
        var waiting = collection.SyncAsync(BsyncGoal.Background, Budget);
        // Also complete the old implementation's incorrectly restarted timer for the immutable baseline reproducer.
        time.Advance(TimeSpan.FromSeconds(2));
        Assert.IsFalse((await waiting.WaitAsync(TimeSpan.FromSeconds(5))).Reached);
        Assert.AreEqual(0, opens);
    }

    [TestMethod]
    public async Task LateReplicaOpeningIsJoinedAndClosedWithoutCreatingTransport()
    {
        var store = new Store(); var time = new FakeTimeProvider(); var transports = 0;
        var entered = Signal(); var release = Signal();
        await using var session = Session(store, time, o => o with
        {
            StartReplication = true,
            OpenReplica = async (_, _) => { entered.SetResult(); await release.Task; return new(store, "node"); },
            CreateTransport = _ => { transports++; return new GoalTransport(); },
        });
        var waiting = session.SyncAsync("account", BsyncGoal.Background, Budget);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        time.Advance(TimeSpan.FromSeconds(2));
        Assert.IsFalse(waiting.IsCompleted); // provider is still owned, not abandoned
        release.SetResult();
        var result = await waiting.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsFalse(result.Reached); Assert.IsFalse(result.HasObservation);
        Assert.IsTrue(store.Disposed); Assert.AreEqual(0, transports); Assert.IsNull(session.Account);
    }

    [TestMethod]
    public async Task LifecycleGateWaitConsumesBudgetWithoutCancelingTheOpeningOwner()
    {
        var entered = Signal(); var release = Signal(); var time = new FakeTimeProvider(); var store = new Store();
        await using var session = Session(store, time, o => o with
        { OpenReplica = async (_, _) => { entered.SetResult(); await release.Task; return new(store, "node"); } });
        var opening = session.GetEngineAsync("account");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var waiting = session.SyncAsync("account", BsyncGoal.Background, Budget);
        time.Advance(TimeSpan.FromSeconds(2));
        try
        {
            Assert.IsFalse((await waiting.WaitAsync(TimeSpan.FromSeconds(5))).HasObservation);
            Assert.IsFalse(opening.IsCompleted);
        }
        finally { release.TrySetResult(); await opening; }
    }

    [TestMethod]
    public async Task ExpiryReturnsLastObservationWithoutNewStorageReads()
    {
        var store = new Store(); var time = new FakeTimeProvider();
        await using var session = Session(store, time);
        var waiting = session.SyncAsync("account", BsyncGoal.Accepted("wanted", 1), Budget);
        // One read for the status of the opened replica, one for the goal.
        Assert.AreEqual(2, store.Counts); Assert.AreEqual(2, store.IssueReads);
        time.Advance(TimeSpan.FromSeconds(2));
        var result = await waiting.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsFalse(result.Reached); Assert.IsTrue(result.HasObservation); Assert.ContainsSingle(result.Unaccepted);
        Assert.AreEqual(2, store.Counts); Assert.AreEqual(2, store.IssueReads);
    }

    [TestMethod]
    public async Task LateGoalReadIsJoinedAndCannotStartTheNextReadOrClaimSuccess()
    {
        var store = new Store(); var time = new FakeTimeProvider(); var entered = Signal(); var release = Signal();
        await using var session = Session(store, time);
        await session.GetEngineAsync("account"); // opening reads too: hold only the goal's read
        var reads = store.IssueReads;
        store.CountAsync = async _ => { entered.SetResult(); await release.Task; };
        var waiting = session.SyncAsync("account", new BsyncGoal(AllPendingAccepted: true), Budget);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        time.Advance(TimeSpan.FromSeconds(2));
        Assert.IsFalse(waiting.IsCompleted);
        release.SetResult();
        var result = await waiting.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsFalse(result.Reached); Assert.IsFalse(result.HasObservation); Assert.AreEqual(reads, store.IssueReads);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public async Task CooperativeReadStopDistinguishesCallerAndBudget(bool callerCanceled, bool opened)
    {
        var store = new Store(); var time = new FakeTimeProvider(); var entered = Signal();
        using var caller = new CancellationTokenSource(); using var metrics = new Stops();
        await using var session = Session(store, time);
        // Unless the replica is open, the read held is the one that opening makes for the status: the same budget ends it.
        if (opened) await session.GetEngineAsync("account");
        var reads = store.IssueReads;
        store.CountAsync = async ct => { entered.SetResult(); await Task.Delay(Timeout.Infinite, ct); };
        var waiting = session.SyncAsync("account", BsyncGoal.Background, Budget, cancellationToken: caller.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (callerCanceled) caller.Cancel(); else time.Advance(TimeSpan.FromSeconds(2));
        if (callerCanceled) await Assert.ThrowsAsync<OperationCanceledException>(() => waiting);
        else Assert.IsFalse((await waiting.WaitAsync(TimeSpan.FromSeconds(5))).HasObservation);
        Assert.AreEqual(reads, store.IssueReads);
        Assert.AreEqual(callerCanceled ? "caller_canceled" : "budget_expired", Assert.ContainsSingle(metrics.Reasons));
    }

    [TestMethod]
    public async Task StopJoinsGoalObservationBeforeClosingItsStore()
    {
        var store = new Store(); var entered = Signal(); var release = Signal(); var observation = CancellationToken.None;
        await using var session = Session(store, new());
        await session.GetEngineAsync("account"); // opening reads too: hold only the goal's read
        var reads = store.IssueReads;
        store.CountAsync = async ct => { observation = ct; entered.SetResult(); await release.Task; Assert.IsFalse(store.Disposed); };
        var waiting = session.SyncAsync("account", BsyncGoal.Background, TimeSpan.FromMinutes(1));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var stopping = session.StopAsync();
        Assert.IsFalse(stopping.IsCompleted); Assert.IsFalse(store.Disposed);
        // StopAsync may still be waiting for the session's lifecycle lock: release the observation only once the stop has
        // been requested, or the goal can be reached first.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!observation.IsCancellationRequested && DateTime.UtcNow < deadline) await Task.Delay(5);
        Assert.IsTrue(observation.IsCancellationRequested);
        release.SetResult();
        Assert.IsFalse((await waiting.WaitAsync(TimeSpan.FromSeconds(5))).Reached);
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsTrue(store.Disposed); Assert.AreEqual(reads, store.IssueReads);
    }

    [TestMethod]
    public async Task ExpiringOneWaitDoesNotCancelSharedReplicationOrAnotherWait()
    {
        var entered = Signal(); var release = Signal(); var time = new FakeTimeProvider(); var canceled = false;
        var transport = new GoalTransport
        {
            OnPull = async ct =>
        { using var registration = ct.Register(() => canceled = true); entered.TrySetResult(); await release.Task.WaitAsync(ct); }
        };
        await using var session = Session(new(), time, o => o with { StartReplication = true, CreateTransport = _ => transport });
        var shortWait = session.SyncAsync("account", BsyncGoal.Background, Budget);
        var longWait = session.SyncAsync("account", BsyncGoal.Background, TimeSpan.FromMinutes(1));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        time.Advance(TimeSpan.FromSeconds(2));
        try
        {
            Assert.IsFalse((await shortWait.WaitAsync(TimeSpan.FromSeconds(5))).Reached);
            Assert.IsFalse(canceled); Assert.IsFalse(longWait.IsCompleted);
        }
        finally { release.TrySetResult(); }
        Assert.IsTrue((await longWait.WaitAsync(TimeSpan.FromSeconds(5))).Reached);
    }

    [TestMethod]
    public async Task ThrowingProgressAffectsOnlyItsWaitAndGoalInputsAreCopied()
    {
        await using var session = Session(new(), new(), o => o with { StartReplication = true });
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => session.SyncAsync("account", BsyncGoal.Background,
            TimeSpan.FromSeconds(10), new ThrowingProgress()));
        Assert.IsTrue((await session.SyncAsync("account", BsyncGoal.Background, TimeSpan.FromSeconds(10))).Reached);
        var time = new FakeTimeProvider();
        await using var offline = Session(new(), time);
        var documents = new List<BsyncDocumentRevision> { new("wanted", 1) };
        var waiting = offline.SyncAsync("account", new(Documents: documents), Budget);
        documents.Clear(); time.Advance(TimeSpan.FromSeconds(2));
        Assert.AreEqual("wanted", Assert.ContainsSingle((await waiting).Unaccepted).Id);
    }

    [TestMethod]
    public async Task UnrelatedGoalReadCancellationPropagatesWithoutInventingAStopReason()
    {
        var store = new Store { CountAsync = _ => throw new OperationCanceledException("provider stop") };
        using var metrics = new Stops();
        await using var session = Session(store, new());
        await Assert.ThrowsAsync<OperationCanceledException>(() => session.SyncAsync("account", BsyncGoal.Background, TimeSpan.FromSeconds(10)));
        Assert.IsEmpty(metrics.Reasons);
    }

    [TestMethod]
    public void AggregatePreservesUnknownObservation()
    {
        var known = new BsyncGoalResult(false, false, 3, [], default);
        var unknown = new BsyncGoalResult(false, false, 0, [], default) { HasObservation = false };
        Assert.IsFalse(BsyncGoalResult.Combine([known, unknown]).HasObservation);
        Assert.AreEqual(3, BsyncGoalResult.Combine([known, unknown]).Pending);
    }

    private sealed class ThrowingProgress : IProgress<BsyncProgress>
    { public void Report(BsyncProgress value) => throw new InvalidOperationException("consumer progress error"); }
    private sealed class Stops : IDisposable
    {
        private readonly MeterListener _listener = new();
        public ConcurrentQueue<string> Reasons { get; } = new();
        public Stops()
        {
            _listener.InstrumentPublished = (i, l) =>
            { if (i.Meter.Name == BsyncDiagnostics.SourceName && i.Name == "bsync.execution.stops") l.EnableMeasurementEvents(i); };
            _listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
            {
                var values = tags.ToArray();
                if (values.Any(t => t.Key == "bsync.operation" && Equals(t.Value, "sync_goal")))
                { Assert.AreEqual(2, values.Length); Reasons.Enqueue((string)values.Single(t => t.Key == "bsync.reason").Value!); }
            });
            _listener.Start();
        }
        public void Dispose() => _listener.Dispose();
    }
}
