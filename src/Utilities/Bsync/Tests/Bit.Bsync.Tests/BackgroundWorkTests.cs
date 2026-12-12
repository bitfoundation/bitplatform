using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class BackgroundWorkTests
{
    private readonly BsyncInMemoryOrchestrationStore _store = new();
    private readonly BsyncAccountScope _account = new("app", "test", "alice");

    [TestMethod]
    public async Task UnsupportedSchedulingKeepsPendingRequestForForegroundFallback()
    {
        var dispatcher = new BsyncBackgroundWorkDispatcher(_store);
        var scheduler = new Scheduler(new(false, false, false));
        Assert.AreEqual(BsyncBackgroundWorkOutcome.Unsupported, await dispatcher.RequestAsync(new(_account, 0, new()), scheduler));
        Assert.AreEqual(0, scheduler.Calls);
        Assert.IsTrue((await dispatcher.GetAsync(_account))!.Pending);
        Assert.AreEqual(BsyncBackgroundWorkOutcome.Completed, await new BsyncBackgroundWorkDispatcher(_store).RunAsync(_account, TimeSpan.FromSeconds(5),
            (account, _) => { Assert.AreEqual(_account, account); return Task.FromResult(BsyncBackgroundWorkOutcome.Completed); }));
        Assert.IsFalse((await dispatcher.GetAsync(_account))!.Pending);
    }

    [TestMethod]
    public async Task NewRequestDuringExecutionCannotBeAcknowledgedByOldRun()
    {
        var dispatcher = new BsyncBackgroundWorkDispatcher(_store);
        var scheduler = new Scheduler(new(true, true, true));
        var request = new BsyncBackgroundWorkRequest(_account, 0, new());
        Assert.AreEqual(BsyncBackgroundWorkOutcome.Scheduled, await dispatcher.RequestAsync(request, scheduler));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = dispatcher.RunAsync(_account, TimeSpan.FromSeconds(5), async (_, _) => { entered.SetResult(); await finish.Task; return BsyncBackgroundWorkOutcome.Completed; });
        await entered.Task;
        await dispatcher.RequestAsync(request, scheduler);
        Assert.AreEqual(BsyncBackgroundWorkOutcome.RemainingWork, await dispatcher.RunAsync(_account, TimeSpan.FromSeconds(5), (_, _) => throw new Exception("Competing worker ran.")));
        finish.SetResult();
        Assert.AreEqual(BsyncBackgroundWorkOutcome.RemainingWork, await run);
        Assert.IsTrue((await dispatcher.GetAsync(_account))!.Pending);
    }

    [TestMethod]
    public async Task LockedKeysAndCancellationPreserveQueuedWork()
    {
        var dispatcher = new BsyncBackgroundWorkDispatcher(_store);
        await dispatcher.RequestAsync(new(_account, 0, new()), new Scheduler(new(true, true, true)));
        Assert.AreEqual(BsyncBackgroundWorkOutcome.KeyUnavailable, await dispatcher.RunAsync(_account, TimeSpan.FromSeconds(5), (_, _) => throw new BsyncReplicaKeyUnavailableException(true)));
        Assert.IsTrue((await dispatcher.GetAsync(_account))!.Pending);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stop = new CancellationTokenSource();
        var run = dispatcher.RunAsync(_account, TimeSpan.FromSeconds(5), async (_, token) => { entered.SetResult(); await Task.Delay(Timeout.Infinite, token); return BsyncBackgroundWorkOutcome.Completed; }, stop.Token);
        await entered.Task; stop.Cancel();
        Assert.AreEqual(BsyncBackgroundWorkOutcome.Canceled, await run);
        Assert.IsTrue((await dispatcher.GetAsync(_account))!.Pending);
    }

    [TestMethod]
    public async Task CallbackThatIgnoresDeadlineCannotClearPendingRequest()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        await using var store = new BsyncInMemoryOrchestrationStore(time);
        var dispatcher = new BsyncBackgroundWorkDispatcher(store, time);
        await dispatcher.RequestAsync(new(_account, 0, new()), new Scheduler(new(true, true, true)));
        var outcome = await dispatcher.RunAsync(_account, TimeSpan.FromSeconds(1), (_, _) =>
        {
            time.Advance(TimeSpan.FromSeconds(2));
            return Task.FromResult(BsyncBackgroundWorkOutcome.Completed);
        });
        Assert.AreEqual(BsyncBackgroundWorkOutcome.RemainingWork, outcome);
        Assert.IsTrue((await dispatcher.GetAsync(_account))!.Pending);
    }

    private sealed class Scheduler(BsyncBackgroundCapabilities capabilities) : IBsyncBackgroundWorkScheduler
    {
        public int Calls { get; private set; }
        public BsyncBackgroundCapabilities Capabilities => capabilities;
        public Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default)
        { Calls++; return Task.FromResult(BsyncBackgroundWorkOutcome.Scheduled); }
    }
}
