using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Document = Bit.Bsync.Tests.SessionExecutionTests.Document;
using Store = Bit.Bsync.Tests.SessionExecutionTests.Store;
using TestTransport = Bit.Bsync.Tests.SessionExecutionTests.Transport;

namespace Bit.Bsync.Tests;

[TestClass]
[DoNotParallelize]
public sealed class NestedStopCauseTests
{
    private static readonly BsyncAccountScope Account = new("app", "authority", "private-account");
    private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static BsyncEngine<Document> Engine(Func<CancellationToken, Task> pull, TimeProvider? time = null) =>
        new(new Store(), new TestTransport { OnPull = pull }, new BsyncHybridLogicalClock("node"),
            d => new Document { Id = d.Id, UpdatedAt = d.UpdatedAt, Deleted = d.Deleted },
            options: new() { TimeProvider = time ?? new FakeTimeProvider() });

    private static async Task LoseLease(IBsyncOrchestrationStore store, FakeTimeProvider time, CancellationToken token)
    {
        var owner = Assert.ContainsSingle(r => r.ExpiresAtUnixMilliseconds is not null, await store.ReadPageAsync("", null, 100));
        Assert.IsTrue(await store.TryWriteAsync([new(owner.Key, owner.Revision, "successor", (time.GetUtcNow() + TimeSpan.FromMinutes(2)).ToUnixTimeMilliseconds())]));
        time.Advance(TimeSpan.FromSeconds(10));
        try { await Task.Delay(Timeout.Infinite, token).WaitAsync(TimeSpan.FromSeconds(5)); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    [TestMethod]
    [DataRow("budget", "budget_expired")]
    [DataRow("lease", "lease_lost")]
    [DataRow("caller", "caller_canceled")]
    [DataRow("caller_budget", "caller_canceled")]
    [DataRow("lease_budget", "lease_lost")]
    [DataRow("caller_lease", "caller_canceled")]
    public async Task WorkflowChildPreservesObservedRootCauseAndPrecedence(string signals, string expected)
    {
        using var metrics = new Stops(); using var caller = new CancellationTokenSource(); var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        var budget = signals.Contains("lease") ? TimeSpan.FromSeconds(20) : TimeSpan.FromSeconds(1);
        var engine = Engine(async ct =>
        {
            if (signals.Contains("lease")) await LoseLease(store, time, ct);
            if (signals.Contains("caller")) caller.Cancel();
            if (signals.Contains("budget")) time.Advance(budget);
        });
        var workflow = new BsyncRecoverableWorkflow(store, Account, time);
        BsyncWorkflowStep[] steps = [new("step", async (_, ct) => { await engine.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: ct); return BsyncWorkflowStepOutcome.Complete; })];
        var running = workflow.RunAsync("work", "1", steps, budget, caller.Token);
        if (signals.Contains("caller")) await Assert.ThrowsAsync<OperationCanceledException>(() => running);
        else Assert.AreEqual(0, (await running)!.NextStep);
        Assert.AreEqual("running", (await workflow.GetAsync("work"))!.State);
        metrics.AssertOne("workflow", expected); metrics.AssertOne("sync_for", expected);
        Assert.AreEqual(2, metrics.Values.Count);
    }

    [TestMethod]
    public async Task ThreeLevelsKeepBudgetCauseWithoutChangingCallerRelativeOutcomes()
    {
        using var metrics = new Stops(); var outerTime = new FakeTimeProvider();
        await using var workflows = new BsyncInMemoryOrchestrationStore(outerTime);
        var backgroundTime = new FakeTimeProvider();
        await using var catalog = new BsyncInMemoryOrchestrationStore(backgroundTime);
        var dispatcher = new BsyncBackgroundWorkDispatcher(catalog, backgroundTime);
        await dispatcher.RequestAsync(new(Account, 0, new()), new Scheduler());
        var engine = Engine(_ => { outerTime.Advance(TimeSpan.FromSeconds(2)); return Task.CompletedTask; });
        var workflow = new BsyncRecoverableWorkflow(workflows, Account, outerTime);
        var observed = BsyncBackgroundWorkOutcome.Completed;
        BsyncWorkflowStep[] steps = [new("step", async (_, parent) =>
        {
            observed = await dispatcher.RunAsync(Account, TimeSpan.FromMinutes(1), async (_, child) =>
            { await engine.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: child); return BsyncBackgroundWorkOutcome.Completed; }, parent);
            return BsyncWorkflowStepOutcome.Complete;
        })];
        Assert.AreEqual(0, (await workflow.RunAsync("work", "1", steps, TimeSpan.FromSeconds(1)))!.NextStep);
        Assert.AreEqual(BsyncBackgroundWorkOutcome.Canceled, observed); // Existing public result semantics are caller-relative.
        Assert.IsTrue((await dispatcher.GetAsync(Account))!.Pending);
        foreach (var operation in new[] { "workflow", "background", "sync_for" }) metrics.AssertOne(operation, "budget_expired");
    }

    [TestMethod]
    public async Task InnerExpiryDoesNotInventAParentStop()
    {
        using var metrics = new Stops(); var time = new FakeTimeProvider(); var childTime = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        var engine = Engine(_ => { childTime.Advance(TimeSpan.FromSeconds(2)); return Task.CompletedTask; }, childTime);
        var workflow = new BsyncRecoverableWorkflow(store, Account, time);
        BsyncWorkflowStep[] steps = [new("step", async (_, ct) =>
        { Assert.IsTrue((await engine.SyncForAsync(TimeSpan.FromSeconds(1), cancellationToken: ct)).HasRemainingWork); return BsyncWorkflowStepOutcome.RetryLater; })];
        Assert.AreEqual("pending", (await workflow.RunAsync("work", "1", steps, TimeSpan.FromMinutes(1)))!.State);
        metrics.AssertOne("sync_for", "budget_expired"); Assert.ContainsSingle(metrics.Values);
    }

    [TestMethod]
    public async Task ApplicationLinkedTokenRetainsCallerRelativeClassification()
    {
        using var metrics = new Stops(); var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        var engine = Engine(_ => { time.Advance(TimeSpan.FromSeconds(2)); return Task.CompletedTask; });
        var workflow = new BsyncRecoverableWorkflow(store, Account, time);
        BsyncWorkflowStep[] steps = [new("step", async (_, ct) =>
        {
            using var application = CancellationTokenSource.CreateLinkedTokenSource(ct);
            await engine.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: application.Token);
            return BsyncWorkflowStepOutcome.Complete;
        })];
        Assert.AreEqual(0, (await workflow.RunAsync("work", "1", steps, TimeSpan.FromSeconds(1)))!.NextStep);
        metrics.AssertOne("workflow", "budget_expired"); metrics.AssertOne("sync_for", "caller_canceled");
    }

    [TestMethod]
    public async Task CompletedScopesRemoveTokenAssociations()
    {
        using var metrics = new Stops(); var time = new FakeTimeProvider(); CancellationToken retained = default;
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        var workflow = new BsyncRecoverableWorkflow(store, Account, time);
        BsyncWorkflowStep[] steps = [new("step", (_, ct) =>
        { retained = ct; time.Advance(TimeSpan.FromSeconds(2)); return Task.FromResult(BsyncWorkflowStepOutcome.Complete); })];
        Assert.AreEqual(0, (await workflow.RunAsync("work", "1", steps, TimeSpan.FromSeconds(1)))!.NextStep);
        Assert.IsTrue(retained.IsCancellationRequested);
        await Assert.ThrowsAsync<OperationCanceledException>(() => Engine(_ => Task.CompletedTask).SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: retained));
        metrics.AssertOne("workflow", "budget_expired"); metrics.AssertOne("sync_for", "caller_canceled");
    }

    [TestMethod]
    public async Task ParallelUnrelatedTokensDoNotInheritAnotherInvocationsCause()
    {
        using var metrics = new Stops(); var time = new FakeTimeProvider();
        await using var firstStore = new BsyncInMemoryOrchestrationStore(time);
        var otherTime = new FakeTimeProvider();
        await using var otherStore = new BsyncInMemoryOrchestrationStore(otherTime);
        var entered = Signal(); var release = Signal();
        var unaffected = new BsyncRecoverableWorkflow(otherStore, Account, otherTime);
        var otherEngine = Engine(async ct => { entered.SetResult(); await release.Task.WaitAsync(ct); });
        var other = unaffected.RunAsync("other", "1", [new("step", async (_, ct) =>
        { await otherEngine.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: ct); return BsyncWorkflowStepOutcome.Complete; })], TimeSpan.FromMinutes(1));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            var failed = new BsyncRecoverableWorkflow(firstStore, Account, time);
            var expiring = Engine(_ => { time.Advance(TimeSpan.FromSeconds(2)); return Task.CompletedTask; });
            Assert.AreEqual(0, (await failed.RunAsync("first", "1", [new("step", async (_, ct) =>
            { await expiring.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: ct); return BsyncWorkflowStepOutcome.Complete; })], TimeSpan.FromSeconds(1)))!.NextStep);
            Assert.IsFalse(other.IsCompleted);
        }
        finally { release.TrySetResult(); }
        Assert.AreEqual("complete", (await other)!.State);
        metrics.AssertOne("workflow", "budget_expired"); metrics.AssertOne("sync_for", "budget_expired"); Assert.AreEqual(2, metrics.Values.Count);
    }

    [TestMethod]
    [DataRow("budget", "budget_expired")]
    [DataRow("lease", "lease_lost")]
    [DataRow("caller", "caller_canceled")]
    public async Task TransferAttemptReportsDrainCause(string signal, string expected)
    {
        using var metrics = new Stops(); using var caller = new CancellationTokenSource(); var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        using var http = new HttpClient(new NoNetwork()) { BaseAddress = new("https://example.invalid/") };
        var cache = new CallbackCache(async ct =>
        {
            if (signal == "lease") await LoseLease(store, time, ct);
            else if (signal == "caller") caller.Cancel();
            else time.Advance(TimeSpan.FromSeconds(2));
        });
        var manager = new BsyncBlobTransferManager(store, cache, new(http), new() { TimeProvider = time, AttemptBudget = TimeSpan.FromMinutes(1) });
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3 }));
        await manager.EnqueueAsync(hash, 3, BsyncBlobTransferDirection.Download);
        var drain = manager.DrainAsync(signal == "lease" ? TimeSpan.FromSeconds(20) : TimeSpan.FromSeconds(1), caller.Token);
        if (signal == "caller") await Assert.ThrowsAsync<OperationCanceledException>(() => drain);
        else { var result = await drain; Assert.AreEqual(0, result.Completed); Assert.IsTrue(result.HasRemainingWork); }
        Assert.AreNotEqual(BsyncBlobTransferState.Complete, (await manager.GetAsync(hash, BsyncBlobTransferDirection.Download))!.State);
        metrics.AssertOne("transfer_drain", expected); metrics.AssertOne("transfer_attempt", expected);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ZeroBudgetChildUsesParentCause(bool goal)
    {
        using var metrics = new Stops(); var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        await using var session = SessionExecutionTests.Session(new(), new());
        var workflow = new BsyncRecoverableWorkflow(store, Account, time);
        BsyncWorkflowStep[] steps = [new("step", async (_, ct) =>
        {
            time.Advance(TimeSpan.FromSeconds(2));
            if (goal) await session.SyncAsync("account", BsyncGoal.Background, TimeSpan.Zero, cancellationToken: ct);
            else await Engine(_ => Task.CompletedTask).SyncForAsync(TimeSpan.Zero, cancellationToken: ct);
            return BsyncWorkflowStepOutcome.Complete;
        })];
        Assert.AreEqual(0, (await workflow.RunAsync("work", "1", steps, TimeSpan.FromSeconds(1)))!.NextStep);
        metrics.AssertOne("workflow", "budget_expired"); metrics.AssertOne(goal ? "sync_goal" : "sync_for", "budget_expired");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReadModelChildPreservesBudgetOrLeaseCause(bool loseLease)
    {
        using var metrics = new Stops(); var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        var engine = Engine(async ct =>
        { if (loseLease) await LoseLease(store, time, ct); else time.Advance(TimeSpan.FromSeconds(2)); });
        async IAsyncEnumerable<BsyncReadModelRow> Rows([EnumeratorCancellation] CancellationToken ct = default)
        { await engine.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: ct); yield return new("row", "payload"); }
        var model = new BsyncLocalReadModel(store, "model", time);
        Assert.IsFalse(await model.RebuildAsync("1", "source", Rows(), loseLease ? TimeSpan.FromSeconds(20) : TimeSpan.FromSeconds(1)));
        Assert.IsNull(await model.OpenActiveAsync());
        metrics.AssertOne("read_model_rebuild", loseLease ? "lease_lost" : "budget_expired");
        metrics.AssertOne("sync_for", loseLease ? "lease_lost" : "budget_expired");
    }

    [TestMethod]
    public async Task DirectDeadlineTokenPropagatesWithoutALeaseAlias()
    {
        using var metrics = new Stops(); var time = new FakeTimeProvider();
        var child = Engine(_ => { time.Advance(TimeSpan.FromSeconds(2)); return Task.CompletedTask; });
        var parent = Engine(async ct => { await child.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: ct); }, time);
        Assert.IsTrue((await parent.SyncForAsync(TimeSpan.FromSeconds(1))).HasRemainingWork);
        Assert.AreEqual(2, metrics.Values.Count);
        AssertEx.All(metrics.Values, v => Assert.AreEqual(("sync_for", "budget_expired"), v));
    }

    [TestMethod]
    public async Task TransferAttemptAliasPropagatesToItsOwnChild()
    {
        using var metrics = new Stops(); var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        using var http = new HttpClient(new NoNetwork()) { BaseAddress = new("https://example.invalid/") };
        var engine = Engine(_ => { time.Advance(TimeSpan.FromSeconds(2)); return Task.CompletedTask; });
        var cache = new CallbackCache(async ct => { await engine.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: ct); });
        var manager = new BsyncBlobTransferManager(store, cache, new(http), new() { TimeProvider = time, AttemptBudget = TimeSpan.FromMinutes(1) });
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3 }));
        await manager.EnqueueAsync(hash, 3, BsyncBlobTransferDirection.Download);
        Assert.AreEqual(0, (await manager.DrainAsync(TimeSpan.FromSeconds(1))).Completed);
        foreach (var operation in new[] { "transfer_drain", "transfer_attempt", "sync_for" }) metrics.AssertOne(operation, "budget_expired");
    }

    private sealed class Scheduler : IBsyncBackgroundWorkScheduler
    {
        public BsyncBackgroundCapabilities Capabilities => new(true, true, true);
        public Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default) => Task.FromResult(BsyncBackgroundWorkOutcome.Scheduled);
    }
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SessionRunAliasCarriesLeaseOrLifecycleCauseToNestedWork(bool leaseLoss)
    {
        using var metrics = new Stops(); var entered = Signal(); var observed = Signal();
        var lease = new SessionExecutionTests.Lease();
        var child = Engine(async ct => { entered.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); });
        var transport = new TestTransport
        {
            OnPull = async ct =>
        {
            try { await child.SyncForAsync(TimeSpan.FromMinutes(1), cancellationToken: ct); }
            finally { observed.TrySetResult(); }
        }
        };
        await using var session = SessionExecutionTests.Session(new Store(), transport, lease);
        await session.GetEngineAsync("private-account");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (leaseLoss) { lease.Cancellation.Cancel(); await metrics.RunObserved.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        await session.SetReplicationEnabledAsync(false);
        metrics.AssertOne("sync_for", leaseLoss ? "lease_lost" : "caller_canceled");
        metrics.AssertOne("session_run", leaseLoss ? "lease_lost" : "caller_canceled");
    }

    private sealed class NoNetwork : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new InvalidOperationException("Cached content needs no network."); }
    private sealed class CallbackCache(Func<CancellationToken, Task> callback) : IBsyncBlobCache
    {
        private int _sizes;
        public async Task<long?> SizeAsync(string hash, CancellationToken cancellationToken = default)
        { if (++_sizes == 2) await callback(cancellationToken); return 3; }
        public Task<Stream?> OpenReadAsync(string hash, CancellationToken cancellationToken = default) => Task.FromResult<Stream?>(new MemoryStream([1, 2, 3]));
        public Task<long> PartialLengthAsync(string hash, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AppendPartialAsync(string hash, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> CompletePartialAsync(string hash, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DiscardPartialAsync(string hash, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteAsync(string hash, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
    private sealed class Stops : IDisposable
    {
        private readonly MeterListener _listener = new();
        public ConcurrentQueue<(string Operation, string Reason)> Values { get; } = new();
        public TaskCompletionSource RunObserved { get; } = Signal();
        public Stops()
        {
            _listener.InstrumentPublished = (i, l) => { if (i.Meter.Name == BsyncDiagnostics.SourceName && i.Name == "bsync.execution.stops") l.EnableMeasurementEvents(i); };
            _listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
            {
                Assert.AreEqual(1, value); var all = tags.ToArray(); Assert.AreEqual(2, all.Length);
                Values.Enqueue(((string)all.Single(t => t.Key == "bsync.operation").Value!, (string)all.Single(t => t.Key == "bsync.reason").Value!));
                if (all.Single(t => t.Key == "bsync.operation").Value is "session_run") RunObserved.TrySetResult();
            });
            _listener.Start();
        }
        public void AssertOne(string operation, string reason) => Assert.AreEqual(reason, Assert.ContainsSingle(v => v.Operation == operation, Values).Reason);
        public void Dispose() => _listener.Dispose();
    }
}
