using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.Bsync;

/// <summary>
/// Owns one local replica and its replication loop: opens the replica for the current account, syncs when
/// asked, on an interval and after local writes, backs off with jitter on transient failures (honouring
/// <c>Retry-After</c>), yields to the tab that holds the lease, and reports <see cref="Status"/>.
/// </summary>
/// <remarks>
/// <para>
/// Switching account (<see cref="GetEngineAsync"/> with a different account, or <see cref="StopAsync"/>) stops
/// the loop and waits for it before the next account's replica opens, so a response started for the previous
/// account is never applied to the new one. Each account's data stays in its own storage.
/// </para>
/// <para>
/// Register one session per app instance (a WebAssembly tab, a native app). Never share one across users on a
/// server.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncSession<TDocument> : IAsyncDisposable, IBsyncCoordinatedSession
    where TDocument : class, IBsyncEntity
{
    private readonly BsyncSessionOptions<TDocument> _options;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly SemaphoreSlim _trigger = new(0, 1);
    private Active? _active;
    private BsyncStatus _status = BsyncStatus.Starting;
    private volatile bool _paused;
    private volatile bool _replicationEnabled;
    private int _disposed;
    private readonly List<Waiter> _waiters = [];
    private int _runsStarted;

    /// <summary>Creates a session. Nothing is opened until first use.</summary>
    public BsyncSession(BsyncSessionOptions<TDocument> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.Interval, TimeSpan.Zero, nameof(options.Interval));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.MinBackoff, TimeSpan.Zero, nameof(options.MinBackoff));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxBackoff, options.MinBackoff, nameof(options.MaxBackoff));
        _options = options;
        _replicationEnabled = options.StartReplication;
        _logger = options.Logger ?? NullLogger.Instance;
        options.Coordination?.Coordinator.Attach(this, options.Coordination);
    }

    /// <summary>Raised when documents or <see cref="Status"/> may have changed. May run on any thread.</summary>
    public event Action? Changed;

    /// <summary>
    /// Raised when documents changed, with their ids (D5): this session's commits, and other sessions' commits announced
    /// over the peer channel. <see cref="BsyncChange.Unknown"/> when another session may have changed the replica without
    /// saying which records. May run on any thread.
    /// </summary>
    public event Action<BsyncChange>? DocumentsChanged;

    /// <summary>The current status.</summary>
    public BsyncStatus Status => _status;

    /// <summary>The account whose replica is open, if any.</summary>
    public string? Account => _active?.Account;

    /// <summary>The host description from the options.</summary>
    public string Host => _options.Host;

    /// <summary>Whether the session listens to server hints.</summary>
    public bool LiveHints => _options.LiveHints;

    /// <summary>Whether the replica is <see cref="BsyncMode.PullOnly"/> (read-only).</summary>
    public bool PullOnly => _options.EngineOptions?.Mode == BsyncMode.PullOnly;

    /// <summary>
    /// Returns the engine for <paramref name="account"/>, opening its replica and starting replication if needed.
    /// If another account's replica is open, it is stopped first.
    /// </summary>
    public async Task<BsyncEngine<TDocument>> GetEngineAsync(string account, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(account);
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (_active is { } current && current.Account == account)
        {
            return current.Engine;
        }

        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed != 0, this);
            if (_active is { } active)
            {
                if (active.Account == account)
                {
                    return active.Engine;
                }

                await StopActiveAsync().ConfigureAwait(false);
            }

            var replica = await _options.OpenReplica(account, cancellationToken).ConfigureAwait(false);
            var stopping = new CancellationTokenSource();
            IBsyncPeerChannel? peers = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_options.OpenPeerChannel is { } openPeers)
                {
                    peers = await openPeers(account, cancellationToken).ConfigureAwait(false);
                }

                var transport = new BsyncSessionTransport<TDocument>(() => _options.CreateTransport(account), stopping.Token, _replicationEnabled);
                var engine = new BsyncEngine<TDocument>(
                    replica.Store,
                    transport,
                    new BsyncHybridLogicalClock(replica.NodeId),
                    _options.Cloner,
                    _options.ConflictHandler,
                    _options.EngineOptions);
                var subscription = engine.Observe(change =>
                {
                    Changed?.Invoke();
                    DocumentsChanged?.Invoke(change);
                    peers?.Post(new BsyncPeerMessage(BsyncPeerSignal.Changed, change.Ids));
                });
                var started = new Active(account, replica, engine, transport, stopping, subscription) { Peers = peers };
                if (peers is not null)
                {
                    peers.Received += message => OnPeerMessage(started, message);
                }

                _active = started;
                SetStatus(BsyncStatus.Starting);
                if (_replicationEnabled) StartReplication(started);

                if (_options.AttachLifecycle is { } attach)
                {
                    started.Lifecycle = await attach(this, account, cancellationToken).ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return engine;
            }
            catch
            {
                if (_active is { } failed && ReferenceEquals(failed.Stopping, stopping)) await StopActiveAsync().ConfigureAwait(false);
                else
                {
                    stopping.Dispose();
                    if (peers is not null) await peers.DisposeAsync().ConfigureAwait(false);
                    if (replica.Store is IAsyncDisposable disposable) await disposable.DisposeAsync().ConfigureAwait(false);
                }
                throw;
            }
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <summary>
    /// Records that a local write committed: updates <see cref="BsyncStatus.Pending"/> at once (so the UI never shows
    /// a stale "nothing pending") and asks the loop to sync.
    /// </summary>
    public async Task NotifyLocalWriteAsync(CancellationToken cancellationToken = default)
    {
        if (_active is { } active)
        {
            var pending = await active.Engine.CountDirtyAsync(cancellationToken).ConfigureAwait(false);
            if (ReferenceEquals(_active, active))
            {
                SetStatus(_status with { Pending = pending });
            }

            // A follower cannot push; ask the lease holder to, instead of leaving the write until its next interval (E1).
            if (IsFollower(active))
            {
                active.Peers?.Post(new BsyncPeerMessage(BsyncPeerSignal.SyncRequested, []));
            }
        }

        RequestSync();
    }

    private bool IsFollower(Active active) => _options.AcquireLease is not null && active.Lease is null;

    /// <summary>Another session sharing the replica changed it, or asks the lease holder to sync (E1).</summary>
    private void OnPeerMessage(Active active, BsyncPeerMessage message)
    {
        if (!ReferenceEquals(_active, active))
        {
            return;
        }

        switch (message.Signal)
        {
            case BsyncPeerSignal.Changed:
                Changed?.Invoke();
                DocumentsChanged?.Invoke(message.Ids.Count == 0 ? BsyncChange.Unknown : new BsyncChange(BsyncChangeKind.Remote, message.Ids));
                break;
            case BsyncPeerSignal.SyncRequested when !IsFollower(active):
                RequestSync();
                break;
            case BsyncPeerSignal.Visible when !IsFollower(active) && !_visible:
                // E1: a hidden lease holder is throttled by the browser; let the visible session sync instead.
                _visibleSeenAt = _options.TimeProvider.GetUtcNow();
                active.HandOff = true;
                RequestSync();
                break;
            case BsyncPeerSignal.Visible:
                _visibleSeenAt = _options.TimeProvider.GetUtcNow();
                break;
            case BsyncPeerSignal.Released when IsFollower(active) && _visible:
                RequestSync();
                break;
        }
    }

    private volatile bool _visible = true;
    private DateTimeOffset? _visibleSeenAt;

    /// <summary>
    /// Tells the session whether its tab or window is shown (E1). A shown follower asks a hidden lease holder to hand
    /// over the replication lease, so syncing happens in a tab the browser does not throttle; a hidden session does not
    /// take the lease back while another session was shown in the last <see cref="BsyncSessionOptions{TDocument}.FollowerRefresh"/>
    /// times ten. Sessions start as shown. The browser registration reports visibility automatically.
    /// </summary>
    public void ReportVisibility(bool visible)
    {
        _visible = visible;
        if (visible && _active is { } active && IsFollower(active))
        {
            active.Peers?.Post(new BsyncPeerMessage(BsyncPeerSignal.Visible, []));
            RequestSync();
        }
    }

    // A hidden session leaves the lease to a session that was shown recently (E1).
    private bool YieldsLease() =>
        !_visible && _visibleSeenAt is { } seen && _options.TimeProvider.GetUtcNow() - seen < _options.FollowerRefresh * 10;

    /// <inheritdoc />
    async Task IBsyncCoordinatedSession.SyncNowAsync(CancellationToken cancellationToken)
    {
        if (_replicationEnabled && _active is { } active
            && (_options.AcquireLease is null || active.Lease is not null))
        {
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,
                active.NetworkStopping?.Token ?? active.Stopping.Token);
            using var cause = BsyncCooperativeDeadline.TrackLinkedToken(stopping.Token, cancellationToken,
                additionalCaller: active.NetworkStopping?.Token ?? active.Stopping.Token);
            await ExecuteSyncAsync(active, stopping.Token, active.Engine.SyncAsync).ConfigureAwait(false);
            await PublishAsync(active, _status.State, _status.Detail).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    void IBsyncCoordinatedSession.ListenOnOwn()
    {
        if (_replicationEnabled && _options.LiveHints && _active is { Hints: null, NetworkStopping: not null } active)
        {
            active.Hints = Task.Run(() => ListenAsync(active, active.NetworkStopping.Token), CancellationToken.None);
        }
    }

    /// <summary>
    /// Waits until <paramref name="goal"/> is reached for <paramref name="account"/>, or <paramref name="budget"/> runs out
    /// (task C4). The session's own loop does the work, so replication stays single-flight and compatible waits share runs.
    /// Budget expiry returns a result with <see cref="BsyncGoalResult.Reached"/> false; cancelling the wait never undoes a
    /// local write. A wait for revision N is never completed by the acceptance of an older revision.
    /// The cooperative budget includes replica opening and goal observations. Expiry returns the last completed
    /// observation without new storage reads; HasObservation is false if none completed. Zero budget does no I/O.
    /// Started callbacks are joined. Progress exceptions affect this wait, not the shared replication loop.
    /// </summary>
    public Task<BsyncGoalResult> SyncAsync(string account, BsyncGoal goal, TimeSpan budget, IProgress<BsyncProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(account);
        return SyncGoalAsync(_ => Task.FromResult(account), goal, budget, progress, cancellationToken);
    }

    internal async Task<BsyncGoalResult> SyncGoalAsync(Func<CancellationToken, Task<string>> resolveAccount, BsyncGoal goal,
        TimeSpan budget, IProgress<BsyncProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(goal);
        ArgumentOutOfRangeException.ThrowIfLessThan(budget, TimeSpan.Zero);
        goal = goal with { Documents = goal.Documents?.ToArray() };
        var observed = new BsyncGoalResult(false, false, 0, goal.Documents ?? [], default) { HasObservation = false };
        if (budget == TimeSpan.Zero)
        {
            BsyncCooperativeDeadline.RecordStop("sync_goal", cancellationToken, false, true);
            cancellationToken.ThrowIfCancellationRequested();
            return observed;
        }
        using var deadline = new BsyncCooperativeDeadline(budget, _options.TimeProvider, cancellationToken, "sync_goal");
        Waiter? waiter = null;
        try
        {
            _ = deadline.Remaining;
            var account = await resolveAccount(deadline.Token).ConfigureAwait(false);
            _ = deadline.Remaining;
            var engine = await GetEngineAsync(account, deadline.Token).ConfigureAwait(false);
            _ = deadline.Remaining;
            Active active;
            lock (_waiters)
            {
                if (_active is not { } current || current.Account != account || !ReferenceEquals(current.Engine, engine)) return observed;
                active = current;
                waiter = new Waiter(goal, active, Volatile.Read(ref _runsStarted));
                _waiters.Add(waiter);
            }
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, active.Stopping.Token);
            using var cause = deadline.TrackToken(linked.Token);
            RequestSync();
            var reportedRuns = 0;
            while (true)
            {
                _ = deadline.Remaining;
                linked.Token.ThrowIfCancellationRequested();
                int runs; bool caughtUp; BsyncResult work;
                lock (_waiters) { runs = waiter.Runs; caughtUp = waiter.CaughtUp; work = waiter.Work; }
                var state = await EvaluateAsync(waiter, caughtUp, work, linked.Token).ConfigureAwait(false);
                _ = deadline.Remaining;
                linked.Token.ThrowIfCancellationRequested();
                observed = state;
                if (runs > reportedRuns)
                {
                    progress?.Report(new BsyncProgress(runs, work.Pulled, work.Pushed, state.Pending));
                    reportedRuns = runs;
                    _ = deadline.Remaining;
                    linked.Token.ThrowIfCancellationRequested();
                }
                if (state.Reached) return state;
                await waiter.Wake.WaitAsync(linked.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested &&
            (deadline.Expired || waiter?.Active.Stopping.IsCancellationRequested == true))
        {
            return observed with { Reached = false };
        }
        finally
        {
            if (waiter is not null)
            {
                lock (_waiters) _waiters.Remove(waiter);
                waiter.Wake.Dispose();
                waiter.Finished.TrySetResult();
            }
        }
    }

    /// <inheritdoc />
    Task<BsyncGoalResult> IBsyncCoordinatedSession.SyncActiveAsync(BsyncGoal goal, TimeSpan budget, IProgress<BsyncProgress>? progress, CancellationToken cancellationToken) =>
        _active is { } active
            ? SyncAsync(active.Account, goal, budget, progress, cancellationToken)
            : throw new InvalidOperationException("The session has no open replica yet.");

    /// <summary>Asks the loop to sync soon (for example after a local write or when the network returns).</summary>
    public void RequestSync()
    {
        try
        {
            _trigger.Release();
        }
        catch (SemaphoreFullException)
        {
            // A sync is already requested.
        }
    }

    /// <summary>
    /// Pauses replication after the current sync (for example when a native app is suspended). Local reads and
    /// writes keep working. Call <see cref="Resume"/> to continue.
    /// </summary>
    public void Pause() => _paused = true;

    /// <summary>Resumes replication and syncs at once (for example when a native app returns to the foreground).</summary>
    public void Resume()
    {
        _paused = false;
        RequestSync();
    }

    /// <summary>
    /// Enables network work, or cancels and waits for the loop, hints and lease while preserving the open replica.
    /// Disable every account session before replacing shared credentials. Local reads/writes remain available.
    /// </summary>
    public async Task SetReplicationEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed != 0 && !enabled) return;
            ObjectDisposedException.ThrowIf(_disposed != 0, this);
            _replicationEnabled = enabled;
            if (_active is not { } active) return;
            if (enabled)
            {
                _paused = false;
                if (active.Loop is null) StartReplication(active);
                RequestSync();
            }
            else
            {
                await StopReplicationAsync(active).ConfigureAwait(false);
                await PublishAsync(active, BsyncState.Paused, "Network replication is suspended; local work is preserved.").ConfigureAwait(false);
            }
        }
        finally { _lifecycle.Release(); }
    }

    private void StartReplication(Active active)
    {
        ((BsyncSessionTransport<TDocument>)active.Transport).Resume();
        active.NetworkStopping = CancellationTokenSource.CreateLinkedTokenSource(active.Stopping.Token);
        var token = active.NetworkStopping.Token;
        active.Loop = Task.Run(() => RunAsync(active, token), CancellationToken.None);
        if (_options.LiveHints && _options.Coordination?.Coordinator.MultiplexesHints != true)
            active.Hints = Task.Run(() => ListenAsync(active, token), CancellationToken.None);
        _options.Coordination?.Coordinator.OnActive(active.Account);
    }

    private static async Task StopReplicationAsync(Active active)
    {
        if (active.NetworkStopping is { } network) await network.CancelAsync().ConfigureAwait(false);
        await ((BsyncSessionTransport<TDocument>)active.Transport).SuspendAsync().ConfigureAwait(false);
        foreach (var task in new[] { active.Loop, active.Hints })
        {
            if (task is null) continue;
            try { await task.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        active.Loop = null;
        active.Hints = null;
        await ReleaseLeaseAsync(active).ConfigureAwait(false);
        active.NetworkStopping?.Dispose();
        active.NetworkStopping = null;
    }

    private static async Task ReleaseLeaseAsync(Active active)
    {
        // Ordinary lease disposal also cancels Lost. Detach and join the observer before initiating that disposal.
        await active.LeaseObservation.DisposeAsync().ConfigureAwait(false);
        active.LeaseObservation = default;
        if (active.Lease is { } lease) await lease.DisposeAsync().ConfigureAwait(false);
        active.Lease = null;
    }

    async Task IBsyncCoordinatedSession.OpenAsync(string account, CancellationToken token) => _ = await GetEngineAsync(account, token).ConfigureAwait(false);

    async Task<BsyncAccountPendingWork> IBsyncCoordinatedSession.PendingWorkAsync(CancellationToken token)
    {
        if (_active is not { } active) return new(0, 0, 0);
        var pending = await active.Engine.CountDirtyAsync(token).ConfigureAwait(false);
        var issues = await active.Replica.Store.CountIssuesAsync(token).ConfigureAwait(false);
        return new(pending, issues.Conflicts, issues.Rejected);
    }

    /// <summary>
    /// Deletes <paramref name="account"/>'s replica from this device (task G3), for example when the user signs out of a
    /// shared device: replication of that account stops, its replica is closed and its lease released, then
    /// <see cref="BsyncSessionOptions{TDocument}.DeleteReplica"/> removes the files. Unsynced changes are lost; check
    /// <see cref="BsyncStatus.Pending"/> first if that matters. Safe to call while the session runs: a later
    /// <see cref="GetEngineAsync"/> for the account opens a new, empty replica. When several collections share one
    /// database, use <see cref="BsyncCoordinator.DeleteReplicasAsync"/> so all of them are closed first.
    /// </summary>
    public async Task DeleteReplicaAsync(string account, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(account);
        var delete = _options.DeleteReplica
            ?? throw new InvalidOperationException("Set BsyncSessionOptions.DeleteReplica to delete replicas.");
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_active?.Account == account)
            {
                await StopActiveAsync().ConfigureAwait(false);
            }

            await delete(account, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <inheritdoc />
    async Task IBsyncCoordinatedSession.CloseAsync(string account)
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_active?.Account == account)
            {
                await StopActiveAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <inheritdoc />
    bool IBsyncCoordinatedSession.CanDeleteReplica => _options.DeleteReplica is not null;

    bool IBsyncCoordinatedSession.ReplicationEnabled => _replicationEnabled;

    /// <inheritdoc />
    Task IBsyncCoordinatedSession.DeleteReplicaAsync(string account, CancellationToken cancellationToken) => DeleteReplicaAsync(account, cancellationToken);

    /// <summary>Stops replication and closes the current replica (for example on sign-out).</summary>
    public async Task StopAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopActiveAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            await StopAsync().ConfigureAwait(false);
        }
    }

    /// <summary>The delay before retry number <paramref name="failures"/>: exponential, capped, with jitter, never shorter than <paramref name="retryAfter"/>.</summary>
    internal TimeSpan Backoff(int failures, TimeSpan? retryAfter)
    {
        var exponential = _options.MinBackoff.TotalMilliseconds * Math.Pow(2, Math.Min(failures - 1, 30));
        var capped = Math.Min(exponential, _options.MaxBackoff.TotalMilliseconds);
        var jittered = TimeSpan.FromMilliseconds(capped * (0.5 + (Random.Shared.NextDouble() / 2)));
        return retryAfter is { } server && server > jittered ? server : jittered;
    }

    private async Task StopActiveAsync()
    {
        if (_active is not { } active)
        {
            return;
        }

        _active = null;
        Waiter[] abandoned;
        lock (_waiters)
        {
            abandoned = [.. _waiters.Where(w => w.Active == active)];
        }

        await active.Stopping.CancelAsync().ConfigureAwait(false);
        await StopReplicationAsync(active).ConfigureAwait(false);
        // Goal observations may be inside a provider callback that ignores cancellation. Join them before closing storage.
        await Task.WhenAll(abandoned.Select(w => w.Finished.Task)).ConfigureAwait(false);

        if (active.Lifecycle is { } lifecycle)
        {
            await lifecycle.DisposeAsync().ConfigureAwait(false);
        }

        active.Subscription.Dispose();
        if (active.Peers is { } peers)
        {
            await peers.DisposeAsync().ConfigureAwait(false);
        }

        if (active.Replica.Store is IAsyncDisposable disposable)
        {
            await disposable.DisposeAsync().ConfigureAwait(false);
        }

        active.Stopping.Dispose();
        SetStatus(_status with { State = BsyncState.Stopped, Pending = 0, Detail = null });
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    private void SettleWaiters(Active active, int run, BsyncResult result)
    {
        lock (_waiters)
        {
            foreach (var waiter in _waiters.Where(w => w.Active == active))
            {
                waiter.Runs++;
                waiter.Work += result;
                // Only a run that started after the wait began proves the replica caught up with the server.
                if (run >= waiter.FirstRun && !result.HasRemainingWork) waiter.CaughtUp = true;
                // Coalesce notifications, not work counts. Evaluation and callbacks belong to the individual wait.
                if (waiter.Wake.CurrentCount == 0) waiter.Wake.Release();
            }
        }
    }

    private static async Task<BsyncGoalResult> EvaluateAsync(Waiter waiter, bool caughtUp, BsyncResult work, CancellationToken token)
    {
        var engine = waiter.Active.Engine;
        token.ThrowIfCancellationRequested();
        var dirty = await engine.CountDirtyAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var issues = await engine.CountIssuesAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var pending = Math.Max(0, dirty - issues.Rejected);
        var unaccepted = new List<BsyncDocumentRevision>();
        foreach (var wanted in waiter.Goal.Documents ?? [])
        {
            // Accepted at N or later: the record is clean (no local change waits) and its revision reached N.
            token.ThrowIfCancellationRequested();
            if (await engine.GetAsync(wanted.Id, token).ConfigureAwait(false) is not { IsDirty: false, Conflict: null } record || record.LocalRevision < wanted.Revision)
            {
                unaccepted.Add(wanted);
            }
        }

        token.ThrowIfCancellationRequested();
        var reached = (!waiter.Goal.CaughtUp || caughtUp)
            && (!waiter.Goal.AllPendingAccepted || pending == 0)
            && unaccepted.Count == 0;
        return new BsyncGoalResult(reached, caughtUp, pending, unaccepted, work);
    }

    private sealed class Waiter(BsyncGoal goal, Active active, int firstRun)
    {
        public BsyncGoal Goal { get; } = goal;

        public Active Active { get; } = active;

        public int FirstRun { get; } = firstRun;

        public SemaphoreSlim Wake { get; } = new(0, 1);
        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Runs { get; set; }

        public BsyncResult Work { get; set; }

        public bool CaughtUp { get; set; }
    }

    private async Task RunAsync(Active active, CancellationToken stopping)
    {
        var failures = 0;
        var deferrals = 0;
        var renewed = false;
        while (!stopping.IsCancellationRequested)
        {
            if (_paused)
            {
                await PublishAsync(active, BsyncState.Paused, null).ConfigureAwait(false);
                try
                {
                    await WaitAsync(Timeout.InfiniteTimeSpan, honourTriggers: true, stopping).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            TimeSpan wait;
            var honourTriggers = true;
            DateTimeOffset? waitFrom = null;
            try
            {
                if (active.Lease is IBsyncExecutionLease { Lost.IsCancellationRequested: true })
                {
                    await ReleaseLeaseAsync(active).ConfigureAwait(false);
                }

                if (active.HandOff)
                {
                    // E1: hand the lease to the visible session between runs, never during one.
                    active.HandOff = false;
                    if (active.Lease is not null && !_visible)
                    {
                        await ReleaseLeaseAsync(active).ConfigureAwait(false);
                        active.Peers?.Post(new BsyncPeerMessage(BsyncPeerSignal.Released, []));
                    }
                }

                if (_options.AcquireLease is { } acquire && active.Lease is null && !YieldsLease())
                {
                    try
                    {
                        stopping.ThrowIfCancellationRequested();
                        // Retain even a late lease so shutdown joins and disposes it before closing the replica.
                        active.Lease = await acquire(active.Account, stopping).ConfigureAwait(false);
                        stopping.ThrowIfCancellationRequested();
                        if (active.Lease is IBsyncExecutionLease execution)
                        {
                            execution.Lost.ThrowIfCancellationRequested();
                            active.LeaseObservation = execution.Lost.UnsafeRegister(_ =>
                            {
                                // One notification per admitted lease, even between runs or while paused. The existing
                                // trigger path preserves pause and Retry-After semantics and coalesces concurrent hints.
                                RequestSync();
                                BsyncCooperativeDeadline.RecordStop("session_ownership", stopping, true, false);
                            }, null);
                        }
                    }
                    finally
                    {
                        BsyncCooperativeDeadline.RecordStop("session_lease", stopping,
                            active.Lease is IBsyncExecutionLease { Lost.IsCancellationRequested: true }, false);
                    }
                }

                if (_options.AcquireLease is not null && active.Lease is null)
                {
                    await PublishAsync(active, BsyncState.Follower, "Another instance syncs this replica.").ConfigureAwait(false);
                    wait = _options.FollowerRefresh;
                }
                else
                {
                    if (_status is not { State: BsyncState.Synced, Pending: 0 })
                    {
                        // A background refresh of an idle, synced replica is not announced: subscribers hear about it only
                        // if data or status actually change (F14).
                        await PublishAsync(active, BsyncState.Syncing, null).ConfigureAwait(false);
                    }

                    var run = Interlocked.Increment(ref _runsStarted) - 1;
                    var result = await ExecuteSyncAsync(active, stopping, token => _options.Coordination is { } coordination
                        ? coordination.Coordinator.RunAsync(coordination.Name, active.Engine.SyncAsync, token)
                        : active.Engine.SyncAsync(token)).ConfigureAwait(false);
                    var now = _options.TimeProvider.GetUtcNow();
                    _status = _status with { LastPulled = now, LastPushed = now };
                    var issues = await IssuesAsync(active).ConfigureAwait(false);
                    SettleWaiters(active, run, result);
                    failures = 0;
                    renewed = false;
                    if (result.Rejected > 0 || issues.Total > 0)
                    {
                        // Never "synced" while a person must decide something (C5): kept conflicts and parked rejections,
                        // whether they happened in this run or earlier.
                        await PublishAsync(active, BsyncState.AttentionRequired, Describe(issues)).ConfigureAwait(false);
                    }
                    else if (result.IsComplete)
                    {
                        _status = _status with { LastSynced = now };
                        await PublishAsync(active, BsyncState.Synced, null).ConfigureAwait(false);
                    }
                    else
                    {
                        await PublishAsync(active, BsyncState.Syncing, "More work is queued.").ConfigureAwait(false);
                    }

                    // Work the server deferred (retry-later, for example a missing dependency) stays pending and counts as
                    // remaining work; retry it with backoff, never in a tight loop.
                    deferrals = result.Deferred > 0 ? deferrals + 1 : 0;
                    wait = deferrals > 0 ? Min(Backoff(deferrals, null), _options.Interval)
                        : result.HasRemainingWork ? TimeSpan.Zero
                        : _options.Interval;
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException) when (active.Lease is IBsyncExecutionLease { Lost.IsCancellationRequested: true })
            {
                wait = _options.FollowerRefresh;
                await PublishAsync(active, BsyncState.Follower, "Execution ownership was lost; pending work is preserved.").ConfigureAwait(false);
            }
            catch (BsyncTransportException error) when (error.IsTransient)
            {
                failures++;
                wait = Backoff(failures, error.RetryAfter);
                honourTriggers = error.RetryAfter is null; // the server asked us to wait
                waitFrom = _options.TimeProvider.GetUtcNow(); // Retry-After counts from the answer, not from the status update below
                await PublishAsync(active, BsyncState.Offline, "The server is unreachable; changes are kept on this device.").ConfigureAwait(false);
            }
            catch (BsyncTransportException error) when (
                error.ErrorCode == BsyncErrorCodes.Unauthorized && !renewed && _options.RenewCredentials is { } renew)
            {
                // One renewal attempt per failure streak; a second unauthorized answer after a renewal needs the user. A
                // renewal that could not reach the identity provider is a connection problem, never a reason to sign out.
                renewed = true;
                BsyncCredentialRenewal renewal;
                try
                {
                    renewal = await renew(active.Account, stopping).ConfigureAwait(false);
                }
                catch (Exception renewalError) when (renewalError is not OperationCanceledException || !stopping.IsCancellationRequested)
                {
                    renewal = BsyncCredentialRenewal.Offline;
                }

                switch (renewal)
                {
                    case BsyncCredentialRenewal.Renewed:
                        wait = TimeSpan.Zero;
                        break;
                    case BsyncCredentialRenewal.Offline:
                        renewed = false;
                        failures++;
                        wait = Backoff(failures, null);
                        await PublishAsync(active, BsyncState.Offline, "Credentials could not be renewed now; changes are kept on this device.").ConfigureAwait(false);
                        break;
                    default:
                        wait = _options.MaxBackoff;
                        await PublishAsync(active, BsyncState.AttentionRequired, "Sign in again to continue syncing.").ConfigureAwait(false);
                        break;
                }
            }
            catch (BsyncTransportException error)
            {
                wait = _options.MaxBackoff;
                await PublishAsync(active, BsyncState.AttentionRequired, $"Sync stopped: {error.ErrorCode}.").ConfigureAwait(false);
            }
            catch (BsyncLocalStoreUnavailableException error)
            {
                wait = _options.MaxBackoff;
                await PublishAsync(active, BsyncState.AttentionRequired, $"Local storage problem: {error.Reason}.").ConfigureAwait(false);
            }
            catch (BsyncProtocolException error)
            {
                BsyncSessionLog.ProtocolError(_logger, _options.Host, error);
                wait = _options.MaxBackoff;
                await PublishAsync(active, BsyncState.AttentionRequired, "The server sent an invalid response.").ConfigureAwait(false);
            }
            catch (Exception error)
            {
                // Anything else (a store or serializer failure, a bug) must not end the loop silently: report it, keep
                // local work, and try again later or when asked.
                BsyncSessionLog.UnexpectedError(_logger, _options.Host, error);
                wait = _options.MaxBackoff;
                await PublishAsync(active, BsyncState.AttentionRequired, $"Sync stopped by an unexpected error ({error.GetType().Name}).").ConfigureAwait(false);
            }

            try
            {
                await WaitAsync(wait, honourTriggers, stopping, waitFrom).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static async Task<BsyncResult> ExecuteSyncAsync(Active active, CancellationToken stopping,
        Func<CancellationToken, Task<BsyncResult>> execute)
    {
        var lost = (active.Lease as IBsyncExecutionLease)?.Lost ?? CancellationToken.None;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, lost);
        using var cause = BsyncCooperativeDeadline.TrackLinkedToken(linked.Token, stopping, lost);
        try
        {
            linked.Token.ThrowIfCancellationRequested();
            var result = await execute(linked.Token).ConfigureAwait(false);
            linked.Token.ThrowIfCancellationRequested();
            return result;
        }
        finally
        {
            // A normal lease disposal happens after the loop joins, outside this observation boundary.
            BsyncCooperativeDeadline.RecordStop("session_run", stopping, lost.IsCancellationRequested, false);
        }
    }

    /// <summary>Turns server hints into sync requests; reconnects with backoff; stops if the transport has no hints.</summary>
    private async Task ListenAsync(Active active, CancellationToken stopping)
    {
        try { await ListenCoreAsync(active, stopping).ConfigureAwait(false); }
        finally { BsyncCooperativeDeadline.RecordStop("session_hints", stopping, false, false); }
    }

    private async Task ListenCoreAsync(Active active, CancellationToken stopping)
    {
        var failures = 0;
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await foreach (var _ in active.Transport.StreamAsync(BsyncCheckpoint.Start, stopping).ConfigureAwait(false))
                {
                    stopping.ThrowIfCancellationRequested();
                    failures = 0;
                    RequestSync();
                }

                stopping.ThrowIfCancellationRequested();
                failures++;
            }
            catch (NotSupportedException)
            {
                return;
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                // Network or server trouble: the sync loop reports it; hints just reconnect later.
                failures++;
            }

            try
            {
                await Task.Delay(Backoff(Math.Max(failures, 1), null), _options.TimeProvider, stopping).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task WaitAsync(TimeSpan wait, bool honourTriggers, CancellationToken stopping, DateTimeOffset? from = null)
    {
        if (from is { } start && wait != Timeout.InfiniteTimeSpan)
        {
            // The time spent since the wait began (publishing the status reads the local store) is already waited.
            wait -= _options.TimeProvider.GetUtcNow() - start;
        }

        if (wait <= TimeSpan.Zero && wait != Timeout.InfiniteTimeSpan)
        {
            return;
        }

        if (!honourTriggers)
        {
            await Task.Delay(wait, _options.TimeProvider, stopping).ConfigureAwait(false);
            return;
        }

        // Cancel whichever wait loses, so no orphaned trigger waiter can swallow a later RequestSync.
        using var round = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var delay = Task.Delay(wait, _options.TimeProvider, round.Token);
        var triggered = _trigger.WaitAsync(round.Token);
        await Task.WhenAny(delay, triggered).ConfigureAwait(false);
        await round.CancelAsync().ConfigureAwait(false);
        stopping.ThrowIfCancellationRequested();
    }

    private async Task PublishAsync(Active active, BsyncState state, string? detail)
    {
        var pending = 0;
        try
        {
            pending = await active.Engine.CountDirtyAsync().ConfigureAwait(false);
        }
        catch (BsyncLocalStoreUnavailableException)
        {
        }

        var issues = await IssuesAsync(active).ConfigureAwait(false);
        await RefreshStorageAsync(active).ConfigureAwait(false);
        if (ReferenceEquals(_active, active))
        {
            SetStatus(_status with
            {
                State = state,
                Pending = pending,
                Detail = detail,
                Conflicts = issues.Conflicts,
                Rejected = issues.Rejected,
                Blocked = issues.Blocked,
                Storage = active.Storage,
                StorageNearlyFull = active.Storage?.UsedFraction >= _options.StorageWarningFraction,
            });
        }
    }

    /// <summary>E3: refreshes the storage estimate, and asks again for persistent storage after a refusal, on their intervals.</summary>
    private async Task RefreshStorageAsync(Active active)
    {
        var now = _options.TimeProvider.GetUtcNow();
        if (active.Replica.EstimateStorage is { } estimate && (active.StorageCheckedAt is not { } checkedAt || now - checkedAt >= _options.StorageCheckInterval))
        {
            active.StorageCheckedAt = now;
            try
            {
                active.Storage = await estimate(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // An estimate is a hint; keep the last one.
            }
        }

        // Opening the replica asked once already: the first retry waits a full interval.
        active.PersistenceAskedAt ??= now;
        if (active.PersistentStorage == false && active.Replica.RequestPersistence is { } request
            && now - active.PersistenceAskedAt.Value >= _options.PersistenceRetryInterval)
        {
            active.PersistenceAskedAt = now;
            try
            {
                if (await request(CancellationToken.None).ConfigureAwait(false))
                {
                    active.PersistentStorage = true;
                }
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
            }
        }
    }

    private static async Task<BsyncIssueCounts> IssuesAsync(Active active)
    {
        try
        {
            return await active.Engine.CountIssuesAsync().ConfigureAwait(false);
        }
        catch (BsyncLocalStoreUnavailableException)
        {
            return BsyncIssueCounts.None;
        }
    }

    private static string Describe(BsyncIssueCounts issues) => (issues.Conflicts, issues.Rejected) switch
    {
        (0, var rejected) => $"{rejected} change(s) were rejected by the server.",
        (var conflicts, 0) => $"{conflicts} conflict(s) wait for a decision.",
        var (conflicts, rejected) => $"{conflicts} conflict(s) wait for a decision and {rejected} change(s) were rejected by the server.",
    };

    private void SetStatus(BsyncStatus status)
    {
        status = status with { PersistentStorage = _active?.PersistentStorage };
        var previous = _status;
        _status = status;

        // Timestamps alone are not a change worth announcing (F14). Without a peer channel a follower's tick is: another
        // tab may have changed the shared replica, so readers refresh. With one, the changing tab announces itself (E1).
        if ((status.State != BsyncState.Follower || _active?.Peers is not null) && previous with { LastSynced = null, LastPulled = null, LastPushed = null } == status with { LastSynced = null, LastPulled = null, LastPushed = null })
        {
            return;
        }

        if (previous.State != status.State)
        {
            var level = status.State is BsyncState.Offline or BsyncState.AttentionRequired ? LogLevel.Warning
                : status.State is BsyncState.Syncing or BsyncState.Synced ? LogLevel.Debug
                : LogLevel.Information;
            BsyncSessionLog.StateChanged(_logger, level, _options.Host, previous.State, status.State, status.Pending, status.Detail);
        }

        Changed?.Invoke();

        // Without a peer channel, a follower's tick may hide another tab's writes: readers re-read everything.
        if (status.State == BsyncState.Follower && _active?.Peers is null)
        {
            DocumentsChanged?.Invoke(BsyncChange.Unknown);
        }
    }

    private sealed class Active(string account, BsyncLocalReplica<TDocument> replica, BsyncEngine<TDocument> engine, IBsyncTransport<TDocument> transport, CancellationTokenSource stopping, IDisposable subscription)
    {
        public IBsyncTransport<TDocument> Transport { get; } = transport;

        public Task? Hints { get; set; }

        public IAsyncDisposable? Lifecycle { get; set; }

        public string Account { get; } = account;

        public BsyncLocalReplica<TDocument> Replica { get; } = replica;

        public BsyncEngine<TDocument> Engine { get; } = engine;

        public CancellationTokenSource Stopping { get; } = stopping;

        public IDisposable Subscription { get; } = subscription;

        public Task? Loop { get; set; }

        public IAsyncDisposable? Lease { get; set; }
        public IBsyncPeerChannel? Peers { get; init; }
        public CancellationTokenRegistration LeaseObservation { get; set; }
        public CancellationTokenSource? NetworkStopping { get; set; }

        // E1: a visible session asked for the lease; released at the top of the next loop turn.
        public volatile bool HandOff;

        // E3: the replica's current persistence (asked again after a refusal) and storage estimate.
        public bool? PersistentStorage { get; set; } = replica.PersistentStorage;
        public BsyncStorageEstimate? Storage { get; set; }
        public DateTimeOffset? StorageCheckedAt { get; set; }
        public DateTimeOffset? PersistenceAskedAt { get; set; }
    }
}
