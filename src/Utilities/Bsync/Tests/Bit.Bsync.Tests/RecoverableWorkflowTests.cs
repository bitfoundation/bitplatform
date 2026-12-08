using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class RecoverableWorkflowTests
{
    private readonly BsyncInMemoryOrchestrationStore _store = new();
    private readonly BsyncAccountScope _account = new("app", "test", "alice");
    private BsyncRecoverableWorkflow Workflow() => new(_store, _account);

    [TestMethod]
    public async Task LostReplyReplaysStableOperationIdentityAndSkipsConfirmedSteps()
    {
        var effects = new HashSet<string>(StringComparer.Ordinal); var firstCalls = 0; var lastCalls = 0; var crash = true;
        BsyncWorkflowStep[] steps =
        [
            new("save-reference", (key, _) => { firstCalls++; effects.Add(key); return Task.FromResult(BsyncWorkflowStepOutcome.Complete); }),
            new("upload", async (key, _) =>
            {
                var progress = await Workflow().GetAsync("work");
                Assert.AreEqual("running", progress!.State); Assert.AreEqual(1, progress.NextStep);
                effects.Add(key);
                if (crash) { crash = false; throw new IOException("Simulated process loss after effect, before progress acknowledgement."); }
                return BsyncWorkflowStepOutcome.Complete;
            }),
            new("publish", (key, _) => { lastCalls++; effects.Add(key); return Task.FromResult(BsyncWorkflowStepOutcome.Complete); }),
        ];
        await Assert.ThrowsExactlyAsync<IOException>(() => Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5)));
        Assert.AreEqual(1, (await Workflow().GetAsync("work"))!.NextStep);
        Assert.AreEqual("complete", (await Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5)))!.State);
        Assert.AreEqual(3, effects.Count); Assert.AreEqual(1, firstCalls); Assert.AreEqual(1, lastCalls);
        await Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5));
        Assert.AreEqual(1, lastCalls);
    }

    [TestMethod]
    public async Task DependencyFailureStopsDrainAndPermanentFailureRequiresExplicitRetry()
    {
        var outcome = BsyncWorkflowStepOutcome.RetryLater; var calls = 0;
        BsyncWorkflowStep[] steps = [new("dependency", (_, _) => { calls++; return Task.FromResult(outcome); })];
        Assert.AreEqual("pending", (await Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5)))!.State);
        Assert.AreEqual(1, calls);
        outcome = BsyncWorkflowStepOutcome.Failed;
        Assert.AreEqual("failed", (await Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5)))!.State);
        outcome = BsyncWorkflowStepOutcome.Complete;
        Assert.AreEqual("failed", (await Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5)))!.State);
        Assert.AreEqual(2, calls);
        Assert.IsTrue(await Workflow().RetryFailedAsync("work"));
        Assert.AreEqual("complete", (await Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5)))!.State);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Workflow().RunAsync("work", "2", steps, TimeSpan.FromSeconds(5)));
    }

    [TestMethod]
    public async Task CompetingExecutorDoesNotRunAndCancellationPreservesRecoverableStep()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        BsyncWorkflowStep[] steps = [new("blocked", async (_, token) => { entered.SetResult(); await Task.Delay(Timeout.Infinite, token); return BsyncWorkflowStepOutcome.Complete; })];
        using var stop = new CancellationTokenSource();
        var running = Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5), stop.Token);
        await entered.Task;
        Assert.IsNull(await Workflow().RunAsync("work", "1", steps, TimeSpan.FromSeconds(5)));
        stop.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => running);
        Assert.AreEqual("running", (await Workflow().GetAsync("work"))!.State);
    }
}
