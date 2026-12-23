using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class AccountMaintenanceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bsync-maintenance-").FullName;
    private readonly BsyncInMemoryOrchestrationStore _catalog = new();
    private readonly BsyncAccountScope _account = new("tests", "local", "maintenance");
    private BsyncAccountComposition Composition => new(_catalog, new BsyncFileAccountResourceLock(_root));
    private BsyncAccountMaintenance Runner => new(Composition, _catalog);
    private static Task<bool> NoUrgent(BsyncAccountWorkScope scope, CancellationToken ct) => Task.FromResult(false);
    public void Dispose() => Directory.Delete(_root, true);

    [TestMethod]
    public async Task ExclusiveOwnershipRefusesForegroundAndOtherMaintenanceWithoutExecutingCallbacks()
    {
        var calls = 0;
        BsyncAccountMaintenanceStep[] steps = [new("cache", "1", (_, _, _) => { calls++; return Task.FromResult(new BsyncMaintenancePageResult(1, 1, null)); })];
        await using (var reader = await Composition.OpenWorkAsync(_account))
            Assert.AreEqual(BsyncMaintenanceOutcome.Busy, (await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), NoUrgent)).Outcome);
        await using (var maintenance = await Composition.OpenMaintenanceAsync(_account))
        {
            Assert.AreEqual(BsyncMaintenanceOutcome.Busy, (await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), NoUrgent)).Outcome);
            await Assert.ThrowsExactlyAsync<BsyncAccountResourcesInUseException>(() => Composition.OpenWorkAsync(_account));
        }
        Assert.AreEqual(0, calls);
        Assert.AreEqual(BsyncMaintenanceOutcome.Completed, (await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), NoUrgent)).Outcome);
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public async Task DurableCursorsResumeAcrossInstancesAndUrgentWorkWinsBetweenPages()
    {
        var seen = new List<string?>(); var urgent = false;
        BsyncAccountMaintenanceStep[] steps = [new("cache", "1", (_, page, _) =>
        {
            seen.Add(page.Continuation); urgent = true;
            return Task.FromResult(new BsyncMaintenancePageResult(1, 4, page.Continuation is null ? "next" : null));
        })];
        var result = await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), (_, _) => Task.FromResult(urgent));
        Assert.AreEqual(BsyncMaintenanceOutcome.UrgentWork, result.Outcome); Assert.AreEqual(1, result.Items);
        Assert.ContainsSingle(await _catalog.ReadPageAsync("maintenance/", null, 10));
        urgent = false;
        result = await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), (_, _) => Task.FromResult(urgent));
        Assert.AreEqual(BsyncMaintenanceOutcome.Completed, result.Outcome);
        Assert.AreSequenceEqual(new string?[] { null, "next" }, seen);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => Runner.MaintainAsync(_account, "plan",
            [steps[0] with { Version = "2" }], TimeSpan.FromSeconds(5), NoUrgent));
    }

    [TestMethod]
    public async Task DryRunDoesNotAdvancePersistentCursorOrWriteCatalog()
    {
        var seen = new List<bool>();
        BsyncAccountMaintenanceStep[] steps = [new("cache", "1", (_, request, _) =>
        { seen.Add(request.DryRun); return Task.FromResult(new BsyncMaintenancePageResult(1, 2, "next")); })];
        var result = await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), NoUrgent, maximumItems: 1, dryRun: true);
        Assert.AreEqual(BsyncMaintenanceOutcome.RemainingWork, result.Outcome);
        Assert.IsEmpty(await _catalog.ReadPageAsync("maintenance/", null, 10));
        await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), NoUrgent, maximumItems: 1);
        var before = Assert.ContainsSingle(await _catalog.ReadPageAsync("maintenance/", null, 10));
        await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), NoUrgent, maximumItems: 1, dryRun: true);
        Assert.AreEqual(before, Assert.ContainsSingle(await _catalog.ReadPageAsync("maintenance/", null, 10)));
        Assert.AreSequenceEqual(new[] { true, false, true }, seen);
    }

    [TestMethod]
    public async Task InterruptedPageReplaysWithoutLosingWorkAndBoundsCarryAcrossSteps()
    {
        var applied = new HashSet<string>(); var fail = true;
        BsyncAccountMaintenanceStep[] steps = [new("first", "1", (_, request, _) =>
        {
            applied.Add("effect");
            if (fail) { fail = false; throw new IOException("Lost acknowledgement after idempotent mutation."); }
            return Task.FromResult(new BsyncMaintenancePageResult(2, 7, null));
        }), new("second", "1", (_, request, _) =>
        {
            Assert.AreEqual(1, request.MaximumItems); Assert.AreEqual(3, request.MaximumBytes);
            return Task.FromResult(new BsyncMaintenancePageResult(0, 0, request.Continuation, true));
        })];
        await Assert.ThrowsExactlyAsync<IOException>(() => Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), NoUrgent, 3, 10));
        Assert.IsEmpty(await _catalog.ReadPageAsync("maintenance/", null, 10));
        var result = await Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(5), NoUrgent, 3, 10);
        Assert.AreEqual(BsyncMaintenanceOutcome.RequiresLargerBudget, result.Outcome); Assert.AreEqual(2, result.Items); Assert.AreEqual(7, result.Bytes);
        Assert.ContainsSingle(applied);
    }

    [TestMethod]
    public async Task DeadlineIncludesNoncooperativeWorkAndJoinedResourceDisposal()
    {
        var time = new FakeTimeProvider(); var closing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var composition = Composition.Register(new("resource", (_, _) => Task.CompletedTask, (_, _) => Task.CompletedTask),
            (_, _) => Task.FromResult<IAsyncDisposable>(new Resource(async () => { closing.SetResult(); await release.Task; })));
        var runner = new BsyncAccountMaintenance(composition, _catalog, time);
        var run = runner.MaintainAsync(_account, "plan", [new("step", "1", (_, _, _) =>
        { time.Advance(TimeSpan.FromSeconds(2)); return Task.FromResult(new BsyncMaintenancePageResult(1, 1, null)); })], TimeSpan.FromSeconds(1), NoUrgent);
        await closing.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsFalse(run.IsCompleted);
        Assert.IsNull(await new BsyncFileAccountResourceLock(_root).TryAcquireAsync(_account, false));
        release.SetResult();
        Assert.AreEqual(BsyncMaintenanceOutcome.BudgetExpired, (await run).Outcome);
        Assert.IsEmpty(await _catalog.ReadPageAsync("maintenance/", null, 10));
        await using var access = await new BsyncFileAccountResourceLock(_root).TryAcquireAsync(_account, true);
        Assert.IsNotNull(access);
    }

    [TestMethod]
    public async Task CallerCancellationAndDeletionNeverAcknowledgeOrProvisionWork()
    {
        var calls = 0;
        BsyncAccountMaintenanceStep[] steps = [new("step", "1", (_, _, _) => { calls++; return Task.FromResult(new BsyncMaintenancePageResult(0, 0, null)); })];
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(1), NoUrgent, cancellationToken: cancellation.Token));
        await _catalog.TryWriteAsync([new("deleting/" + _account.StorageKey, null, "tombstone")]);
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => Runner.MaintainAsync(_account, "plan", steps, TimeSpan.FromSeconds(1), NoUrgent));
        Assert.AreEqual(0, calls); Assert.IsEmpty(await _catalog.ReadPageAsync("maintenance/", null, 10));
    }

    [TestMethod]
    public async Task CallbackCannotReleaseAccountOwnershipAndThenAcknowledgeProgress()
    {
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => Runner.MaintainAsync(_account, "plan",
            [new("step", "1", async (scope, _, _) => { await scope.DisposeAsync(); return new(1, 1, null); })],
            TimeSpan.FromSeconds(5), NoUrgent));
        Assert.IsEmpty(await _catalog.ReadPageAsync("maintenance/", null, 10));
    }

    [TestMethod]
    public async Task NonAdvancingOrOverBudgetCallbacksCannotPersistProgress()
    {
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => Runner.MaintainAsync(_account, "plan",
            [new("step", "1", (_, _, _) => Task.FromResult(new BsyncMaintenancePageResult(2, 1, null)))], TimeSpan.FromSeconds(5), NoUrgent, maximumItems: 1));
        Assert.IsEmpty(await _catalog.ReadPageAsync("maintenance/", null, 10));
        var calls = 0;
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => Runner.MaintainAsync(_account, "plan",
            [new("step", "1", (_, _, _) => { calls++; return Task.FromResult(new BsyncMaintenancePageResult(0, 0, "stuck")); })], TimeSpan.FromSeconds(5), NoUrgent));
        Assert.AreEqual(2, calls);
    }

    private sealed class Resource(Func<Task> dispose) : IAsyncDisposable
    { public async ValueTask DisposeAsync() => await dispose(); }
}
