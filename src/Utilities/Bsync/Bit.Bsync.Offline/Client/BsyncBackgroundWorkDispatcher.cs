using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Persists requests before invoking the platform scheduler and preserves them when scheduling is unsupported or
/// deferred. Foreground/resume calls RunAsync as the dependable fallback. Host callbacks open a fresh account-scoped
/// service lifetime and obey cancellation; the library cannot guarantee OS scheduling or stop a noncooperative callback.
/// </summary>
public sealed class BsyncBackgroundWorkDispatcher
{
    private readonly IBsyncOrchestrationStore _catalog;
    private readonly TimeProvider _time;
    /// <summary>Uses a durable catalog available to fresh host lifetimes, outside replicas that may be locked.</summary>
    public BsyncBackgroundWorkDispatcher(IBsyncOrchestrationStore catalog, TimeProvider? timeProvider = null)
    { _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); _time = timeProvider ?? TimeProvider.System; }
    private static string Key(BsyncAccountScope account) => "background/" + account.StorageKey;
    private static string Encode(BsyncBackgroundWorkState state) => JsonSerializer.Serialize(state, BsyncBackgroundJson.Default.BsyncBackgroundWorkState);
    private static BsyncBackgroundWorkState Decode(BsyncOrchestrationRecord record)
    {
        var state = JsonSerializer.Deserialize(record.Payload, BsyncBackgroundJson.Default.BsyncBackgroundWorkState)!;
        if (state.SchemaVersion != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported background request schema; request retained.");
        return state;
    }
    /// <summary>Returns persisted state, independently of any live worker.</summary>
    public async Task<BsyncBackgroundWorkState?> GetAsync(BsyncAccountScope account, CancellationToken cancellationToken = default) =>
        await _catalog.ReadAsync(Key(account), cancellationToken).ConfigureAwait(false) is { } record ? Decode(record) : null;
    /// <summary>Persists before calling the host. Repeating requests coalesces by account and never clears pending work.</summary>
    public async Task<BsyncBackgroundWorkOutcome> RequestAsync(BsyncBackgroundWorkRequest request, IBsyncBackgroundWorkScheduler scheduler, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request); ArgumentNullException.ThrowIfNull(request.Account); ArgumentNullException.ThrowIfNull(request.Constraints);
        ArgumentNullException.ThrowIfNull(scheduler);
        var key = Key(request.Account); BsyncOrchestrationRecord? record;
        var initial = new BsyncBackgroundWorkState(1, request, true, BsyncBackgroundWorkOutcome.DeferredByHost, Guid.NewGuid().ToString("N"));
        while (true)
        {
            record = await _catalog.ReadAsync(key, cancellationToken).ConfigureAwait(false);
            if (record is not null) _ = Decode(record);
            if (await _catalog.TryWriteAsync([new(key, record?.Revision, Encode(initial))], cancellationToken: cancellationToken).ConfigureAwait(false)) break;
        }
        record = await _catalog.ReadAsync(key, cancellationToken).ConfigureAwait(false);
        var outcome = BsyncBackgroundWorkOutcome.Unsupported;
        if ((!request.Constraints.RequiresNetwork || scheduler.Capabilities.NetworkConstraint)
            && (!request.Constraints.RequiresCharging || scheduler.Capabilities.ChargingConstraint))
        {
            try { outcome = await scheduler.ScheduleAsync(request, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { outcome = BsyncBackgroundWorkOutcome.Canceled; }
            catch (Exception) { outcome = BsyncBackgroundWorkOutcome.Failed; }
        }
        if (outcome is not (BsyncBackgroundWorkOutcome.Scheduled or BsyncBackgroundWorkOutcome.DeferredByHost or BsyncBackgroundWorkOutcome.Unsupported or BsyncBackgroundWorkOutcome.Canceled or BsyncBackgroundWorkOutcome.Failed))
            throw new InvalidOperationException("A scheduler cannot claim an execution outcome.");
        if (record is not null && record.Payload == Encode(initial))
            await _catalog.TryWriteAsync([new(key, record.Revision, Encode(initial with { LastOutcome = outcome }))], cancellationToken: CancellationToken.None).ConfigureAwait(false);
        return outcome;
    }
    /// <summary>
    /// Runs fresh account work under execution ownership. The callback returns only execution outcomes, and must finish
    /// before returning. A request arriving during execution stays pending even if the older execution completes.
    /// </summary>
    public async Task<BsyncBackgroundWorkOutcome> RunAsync(BsyncAccountScope account, TimeSpan budget,
        Func<BsyncAccountScope, CancellationToken, Task<BsyncBackgroundWorkOutcome>> execute, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execute);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(budget, TimeSpan.Zero);
        using var deadline = new BsyncCooperativeDeadline(budget, _time, cancellationToken, "background");
        try
        {
            await using var lease = await BsyncExecutionLease.TryAcquireAsync(_catalog, "background-owner/" + account.StorageKey, TimeSpan.FromSeconds(30), _time, deadline.Token).ConfigureAwait(false);
            if (lease is null) return BsyncBackgroundWorkOutcome.RemainingWork;
            using var observation = deadline.ObserveLease(lease.Lost);
            var key = Key(account); var record = await _catalog.ReadAsync(key, deadline.Token).ConfigureAwait(false);
            _ = deadline.Remaining;
            if (record is null || !Decode(record).Pending) return BsyncBackgroundWorkOutcome.Completed;
            var state = Decode(record);
            if (state.Request.Account != account) throw new InvalidDataException("Background request account mismatch.");
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token, lease.Lost);
            using var cause = deadline.TrackToken(stop.Token, lease.Lost);
            BsyncBackgroundWorkOutcome outcome;
            try { outcome = await execute(account, stop.Token).ConfigureAwait(false); _ = deadline.Remaining; }
            catch (BsyncReplicaKeyUnavailableException) { outcome = BsyncBackgroundWorkOutcome.KeyUnavailable; }
            catch (OperationCanceledException) { outcome = cancellationToken.IsCancellationRequested ? BsyncBackgroundWorkOutcome.Canceled : BsyncBackgroundWorkOutcome.RemainingWork; }
            catch (Exception) { outcome = BsyncBackgroundWorkOutcome.Failed; }
            if (!Enum.IsDefined(outcome) || outcome == BsyncBackgroundWorkOutcome.Scheduled) throw new InvalidOperationException("A worker must return an execution outcome.");
            // A host callback may swallow expiration/cancellation. Do not acknowledge its request after the granted run ended.
            if (stop.IsCancellationRequested)
                outcome = cancellationToken.IsCancellationRequested ? BsyncBackgroundWorkOutcome.Canceled : BsyncBackgroundWorkOutcome.RemainingWork;
            var saved = await _catalog.TryWriteAsync([new(key, record.Revision, Encode(state with { Pending = outcome != BsyncBackgroundWorkOutcome.Completed, LastOutcome = outcome }))],
                lease.Fence, CancellationToken.None).ConfigureAwait(false);
            return !saved && outcome == BsyncBackgroundWorkOutcome.Completed ? BsyncBackgroundWorkOutcome.RemainingWork : outcome;
        }
        catch (OperationCanceledException) { return cancellationToken.IsCancellationRequested ? BsyncBackgroundWorkOutcome.Canceled : BsyncBackgroundWorkOutcome.RemainingWork; }
    }
}
