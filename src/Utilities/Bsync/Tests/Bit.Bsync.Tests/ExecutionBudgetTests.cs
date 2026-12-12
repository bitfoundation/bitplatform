using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
[DoNotParallelize]
public sealed class ExecutionBudgetTests
{
    private static readonly BsyncAccountScope Account = new("private-app", "private-authority", "private-account");

    [TestMethod]
    public async Task TransferAttemptExpiryAfterNoncooperativeSizeCheckDoesNotAcknowledgeCompletion()
    {
        using var metrics = new Stops();
        var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        using var http = new HttpClient(new NoNetwork()) { BaseAddress = new("https://private-authority.invalid/") };
        var cache = new LateSizeCache(time);
        var manager = new BsyncBlobTransferManager(store, cache, new(http), new() { TimeProvider = time, AttemptBudget = TimeSpan.FromSeconds(1) });
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(new byte[] { 1, 2, 3 }));
        await manager.EnqueueAsync(hash, 3, BsyncBlobTransferDirection.Download);
        var drain = await manager.DrainAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(0, drain.Completed);
        Assert.IsTrue(drain.HasRemainingWork);
        Assert.AreEqual(BsyncBlobTransferState.Queued, (await manager.GetAsync(hash, BsyncBlobTransferDirection.Download))!.State);
        metrics.AssertOne("transfer_attempt", "budget_expired");
    }

    [TestMethod]
    public async Task WorkflowOwnershipAcquisitionUsesTheOriginalBudget()
    {
        using var metrics = new Stops();
        var time = new FakeTimeProvider();
        await using var inner = new BsyncInMemoryOrchestrationStore(time);
        var store = new OpeningStore(inner, () => time.Advance(TimeSpan.FromSeconds(2)));
        var calls = 0;
        var workflow = new BsyncRecoverableWorkflow(store, Account, time);
        BsyncWorkflowStep[] steps = [new("private-step", (_, _) => { calls++; return Task.FromResult(BsyncWorkflowStepOutcome.Complete); })];
        Assert.IsNull(await workflow.RunAsync("private-id", "1", steps, TimeSpan.FromSeconds(1)));
        Assert.AreEqual(0, calls);
        Assert.IsNull(await workflow.GetAsync("private-id"));
        metrics.AssertOne("workflow", "budget_expired");
    }

    [TestMethod]
    [DataRow("workflow", "caller_canceled")]
    [DataRow("workflow", "budget_expired")]
    [DataRow("workflow", "lease_lost")]
    [DataRow("background", "caller_canceled")]
    [DataRow("background", "budget_expired")]
    [DataRow("background", "lease_lost")]
    [DataRow("read_model_rebuild", "caller_canceled")]
    [DataRow("read_model_rebuild", "budget_expired")]
    [DataRow("read_model_rebuild", "lease_lost")]
    public async Task InterruptedInvocationsReportTheirCauseAndPreserveUnacknowledgedWork(string operation, string reason)
    {
        using var metrics = new Stops();
        var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        using var caller = new CancellationTokenSource();
        var budget = reason == "budget_expired" ? TimeSpan.FromSeconds(1) : TimeSpan.FromMinutes(1);
        async Task Interrupt(CancellationToken token)
        {
            if (reason == "caller_canceled") caller.Cancel();
            else if (reason == "budget_expired") time.Advance(TimeSpan.FromSeconds(2));
            else
            {
                var prefix = operation switch { "workflow" => "workflow-owner/", "background" => "background-owner/", _ => "read-model/" };
                var owner = Assert.ContainsSingle(r => r.ExpiresAtUnixMilliseconds is not null, await store.ReadPageAsync(prefix, null, 100));
                Assert.IsTrue(await store.TryWriteAsync([new(owner.Key, owner.Revision, "successor", (time.GetUtcNow() + TimeSpan.FromMinutes(1)).ToUnixTimeMilliseconds())]));
                time.Advance(TimeSpan.FromSeconds(10));
                // Renewal observes the successor. Join its cancellation instead of assuming timer callback ordering.
                try { await Task.Delay(Timeout.Infinite, token).WaitAsync(TimeSpan.FromSeconds(5)); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            }
            // Deliberately return successfully despite the stop signal; it must not acknowledge work.
        }
        if (operation == "workflow")
        {
            var workflow = new BsyncRecoverableWorkflow(store, Account, time);
            BsyncWorkflowStep[] steps = [new("private-step", async (_, token) => { await Interrupt(token); return BsyncWorkflowStepOutcome.Complete; })];
            var run = workflow.RunAsync("private-id", "1", steps, budget, caller.Token);
            if (reason == "caller_canceled") await Assert.ThrowsAsync<OperationCanceledException>(() => run);
            else Assert.AreEqual(0, (await run)!.NextStep);
            Assert.AreEqual("running", (await workflow.GetAsync("private-id"))!.State);
        }
        else if (operation == "background")
        {
            var dispatcher = new BsyncBackgroundWorkDispatcher(store, time);
            await dispatcher.RequestAsync(new(Account, 0, new()), new Scheduler());
            var result = await dispatcher.RunAsync(Account, budget, async (_, token) => { await Interrupt(token); return BsyncBackgroundWorkOutcome.Completed; }, caller.Token);
            Assert.AreEqual(reason == "caller_canceled" ? BsyncBackgroundWorkOutcome.Canceled : BsyncBackgroundWorkOutcome.RemainingWork, result);
            Assert.IsTrue((await dispatcher.GetAsync(Account))!.Pending);
        }
        else
        {
            var model = new BsyncLocalReadModel(store, "private-model", time);
            async IAsyncEnumerable<BsyncReadModelRow> Rows([EnumeratorCancellation] CancellationToken token = default)
            { await Interrupt(token); yield return new("private-row", "private-payload"); }
            var run = model.RebuildAsync("1", "private-source", Rows(), budget, caller.Token);
            if (reason == "caller_canceled") await Assert.ThrowsAsync<OperationCanceledException>(() => run);
            else Assert.IsFalse(await run);
            Assert.IsNull(await model.OpenActiveAsync());
        }
        metrics.AssertOne(operation, reason);
        if (reason == "lease_lost")
            Assert.ContainsSingle(r => r.Payload == "successor", await store.ReadPageAsync("", null, 100));
    }

    [TestMethod]
    public async Task OrdinaryLeaseDisposalDoesNotReportLossAndCallerWinsSimultaneousSignals()
    {
        using var metrics = new Stops();
        var time = new FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        var workflow = new BsyncRecoverableWorkflow(store, Account, time);
        BsyncWorkflowStep[] complete = [new("step", (_, _) => Task.FromResult(BsyncWorkflowStepOutcome.Complete))];
        Assert.AreEqual("complete", (await workflow.RunAsync("one", "1", complete, TimeSpan.FromSeconds(5)))!.State);
        Assert.IsEmpty(metrics.Values);
        using var caller = new CancellationTokenSource();
        BsyncWorkflowStep[] interrupted = [new("step", (_, _) =>
        {
            time.Advance(TimeSpan.FromSeconds(2)); caller.Cancel();
            return Task.FromResult(BsyncWorkflowStepOutcome.Complete);
        })];
        await Assert.ThrowsAsync<OperationCanceledException>(() => workflow.RunAsync("two", "1", interrupted, TimeSpan.FromSeconds(1), caller.Token));
        metrics.AssertOne("workflow", "caller_canceled");
    }

    private sealed class Stops : IDisposable
    {
        private readonly MeterListener _listener = new();
        internal ConcurrentQueue<KeyValuePair<string, object?>[]> Values { get; } = new();
        internal Stops()
        {
            _listener.InstrumentPublished = (i, l) => { if (i.Meter.Name == BsyncDiagnostics.SourceName && i.Name == "bsync.execution.stops") l.EnableMeasurementEvents(i); };
            _listener.SetMeasurementEventCallback<long>((_, value, tags, _) => { Assert.AreEqual(1, value); Values.Enqueue(tags.ToArray()); });
            _listener.Start();
        }
        internal void AssertOne(string operation, string reason)
        {
            var tags = Assert.ContainsSingle(Values);
            Assert.AreEqual(2, tags.Length);
            Assert.Contains(t => t.Key == "bsync.operation" && Equals(t.Value, operation), tags);
            Assert.Contains(t => t.Key == "bsync.reason" && Equals(t.Value, reason), tags);
        }
        public void Dispose() => _listener.Dispose();
    }
    private sealed class Scheduler : IBsyncBackgroundWorkScheduler
    {
        public BsyncBackgroundCapabilities Capabilities => new(true, true, true);
        public Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default) => Task.FromResult(BsyncBackgroundWorkOutcome.Scheduled);
    }
    private sealed class NoNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new InvalidOperationException("Already cached content requires no network.");
    }
    private sealed class LateSizeCache(FakeTimeProvider time) : IBsyncBlobCache
    {
        private int _reads;
        public Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default)
        { if (++_reads == 2) time.Advance(TimeSpan.FromSeconds(2)); return Task.FromResult<long?>(3); }
        public Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default) => Task.FromResult<Stream?>(new MemoryStream([1, 2, 3]));
        public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteAsync(string sha256, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
    private sealed class OpeningStore(IBsyncOrchestrationStore inner, Action delay) : IBsyncOrchestrationStore
    {
        private bool _delayed;
        public Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default)
        {
            if (!_delayed && key.StartsWith("workflow-owner/", StringComparison.Ordinal)) { _delayed = true; delay(); }
            return inner.ReadAsync(key, cancellationToken);
        }
        public Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default) => inner.ReadPageAsync(prefix, afterKey, limit, cancellationToken);
        public Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default) => inner.TryWriteAsync(mutations, fence, cancellationToken);
        public Task DeleteAllAsync(CancellationToken cancellationToken = default) => inner.DeleteAllAsync(cancellationToken);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
