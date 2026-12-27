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
    private readonly Lock _statusGate = new();
    private BsyncStatus _status = BsyncStatus.Starting;
    // Counts of the replica overlap (the loop, local writes, goal waits). Each takes a number before it reads, and only
    // applies if none that started later did, so an older count never replaces a newer one. The last two are guarded by _statusGate.
    private long _countsStarted;
    private long _pendingCount;
    private long _issuesCount;
    private volatile bool _paused;
    private volatile bool _replicationEnabled;
    private int _disposed;
    private readonly List<Waiter> _waiters = [];
    // Written under _lifecycle. The account whose replica did not open, for as long as the status says so.
    private volatile string? _failedAccount;
    // Whether an opening failed since the last one that succeeded, whatever became of the status meanwhile.
    private bool _openingFailed;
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

        return (await OpenEngineAsync(account, onlyAfterFailure: false, cancellationToken).ConfigureAwait(false))!;
    }

    /// <summary>
    /// Opens the replica unless it is open, and tells who waited for it when it did not open before: this session's readers,
    /// and the coordinated sessions of the account that failed too (one key opens them all). With
    /// <paramref name="onlyAfterFailure"/> it opens, and returns, nothing unless the account's last opening failed and nobody
    /// closed the session since.
    /// </summary>
    private async Task<BsyncEngine<TDocument>?> OpenEngineAsync(string account, bool onlyAfterFailure, CancellationToken cancellationToken)
    {
        BsyncEngine<TDocument> engine;
        bool recovered;
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (onlyAfterFailure && (_disposed != 0 || _active is not null || _failedAccount != account))
            {
                return null;
            }

            ObjectDisposedException.ThrowIf(_disposed != 0, this);
            if (_active is { } active)
            {
                if (active.Account == account)
                {
                    return active.Engine;
                }

                await StopActiveAsync().ConfigureAwait(false);
            }

            engine = await OpenActiveAsync(account, cancellationToken).ConfigureAwait(false);
            (recovered, _openingFailed, _failedAccount) = (_openingFailed, false, null);
        }
        finally
        {
            _lifecycle.Release();
        }

        if (recovered)
        {
            // What was read while the replica did not open failed, and no document changes to say that it would not now.
            RaiseDocumentsChanged(BsyncChange.Unknown);
        }

        _options.Coordination?.Coordinator.OnOpened(this, account);
        return engine;
    }

    /// <summary>Opens the replica and starts what runs on it. The caller holds <see cref="_lifecycle"/> and nothing is open.</summary>
    private async Task<BsyncEngine<TDocument>> OpenActiveAsync(string account, CancellationToken cancellationToken)
    {
        var replica = await OpenReplicaAsync(account, cancellationToken).ConfigureAwait(false);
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
            // Each engine instance stamps with a node of its own: several instances writing to one replica (tabs,
            // processes) never issue the same timestamp (unless the node id is too long for the suffix). The replica's
            // identity sent to the server stays its node id.
            var engine = new BsyncEngine<TDocument>(
                replica.Store,
                transport,
                BsyncHybridLogicalClock.ForInstance(replica.NodeId),
                _options.Cloner,
                _options.DocumentType,
                _options.ConflictHandler,
                _options.EngineOptions);
            var subscription = engine.Observe(change =>
            {
                RaiseChanged();
                RaiseDocumentsChanged(change);
                peers?.Post(new BsyncPeerMessage(BsyncPeerSignal.Changed, change.Ids));
            });
            var started = new Active(account, replica, engine, transport, stopping, subscription) { Peers = peers };
            if (peers is not null)
            {
                peers.Received += message => OnPeerMessage(started, message);
            }

            // Together, so no update for the new replica is lost to this reset and none for the previous one follows it.
            SetStatus(_ =>
            {
                _active = started;
                return BsyncStatus.Starting;
            });
            if (_replicationEnabled) StartReplication(started);
            // No loop counts the replica: report the changes an earlier run left in it.
            else await PublishSuspendedAsync(started, cancellationToken).ConfigureAwait(false);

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

    /// <summary>
    /// Opens the replica, publishing why it did not open: no loop runs that could, and the caller may be a render that only
    /// shows the status.
    /// </summary>
    private async Task<BsyncLocalReplica<TDocument>> OpenReplicaAsync(string account, CancellationToken cancellationToken)
    {
        try
        {
            return await _options.OpenReplica(account, cancellationToken).ConfigureAwait(false);
        }
        catch (BsyncReplicaKeyUnavailableException error)
        {
            (_openingFailed, _failedAccount) = (true, account);
            SetStatus(_ => BsyncStatus.Starting with { State = error.Locked ? BsyncState.Locked : BsyncState.AttentionRequired, Detail = error.Message });
            throw;
        }
        catch (BsyncLocalStoreUnavailableException error)
        {
            (_openingFailed, _failedAccount) = (true, account);
            SetStatus(_ => BsyncStatus.Starting with { State = BsyncState.AttentionRequired, Detail = $"Local storage problem: {error.Reason}." });
            throw;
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
            var count = StartCount();
            var pending = await active.Engine.CountDirtyAsync(cancellationToken).ConfigureAwait(false);
            SetStatus(status => ReferenceEquals(_active, active) ? WithCounts(status, count, pending, issues: null) : null);

            // A follower cannot push; ask the lease holder to, instead of leaving the write until its next interval (E1).
            if (IsFollower(active))
            {
                active.Peers?.Post(new BsyncPeerMessage(BsyncPeerSignal.SyncRequested, []));
            }
        }

        RequestSync();
    }

    /// <summary>
    /// <see cref="NotifyLocalWriteAsync"/> after a write that already committed: the write is durable, so it is counted
    /// even if its caller cancelled meanwhile, and a failure to record it (a store error) is logged, never reported as a
    /// failed write; the loop recounts.
    /// </summary>
    internal async Task NotifyCommittedWriteAsync()
    {
        try
        {
            await NotifyLocalWriteAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            BsyncSessionLog.NotifyFailed(_logger, _options.Host, error);
            RequestSync();
        }
    }

    private bool IsFollower(Active active) => _options.AcquireLease is not null && active.Lease is null;

    /// <summary>The most followers' wait tokens the lease holder keeps, requested and answered each (E1).</summary>
    internal const int MaxPeerTokens = 1024;

    /// <summary>How many followers' wait tokens the lease holder keeps for the open replica (tests).</summary>
    internal int PeerTokenCount
    {
        get
        {
            if (_active is not { } active)
            {
                return 0;
            }

            lock (active.PeerRequests)
            {
                return active.PeerRequests.Count + active.PeerAnswers.Count;
            }
        }
    }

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
                RaiseChanged();
                RaiseDocumentsChanged(message.Ids.Count == 0 ? BsyncChange.Unknown : new BsyncChange(BsyncChangeKind.Remote, message.Ids));
                // Another session's commit (an upload acknowledged, a page applied) may reach a goal waited for here.
                WakeWaiters(active, caughtUp: null);
                RecountFollower(active);
                break;
            case BsyncPeerSignal.SyncRequested when !IsFollower(active):
                if (message.Ids.Count > 0)
                {
                    // A follower's goal waits: answered with Synced after a run that started after this request. Bounded:
                    // tokens of waits that ended are never asked for again, and a follower asks again on each tick for
                    // the waits still open, so dropping the older tokens only delays their answer by one tick.
                    lock (active.PeerRequests)
                    {
                        if (active.PeerRequests.Count + message.Ids.Count > MaxPeerTokens) active.PeerRequests.Clear();
                        active.PeerRequests.UnionWith(message.Ids.Take(MaxPeerTokens));
                    }
                }

                RequestSync();
                break;
            case BsyncPeerSignal.Synced:
                WakeWaiters(active, caughtUp: message.Ids);
                RecountFollower(active);
                break;
            case BsyncPeerSignal.Visible when !IsFollower(active) && !_visible:
                // E1: a hidden lease holder is throttled by the browser; let the visible session sync instead.
                _visibleSeenAt = _options.TimeProvider.GetTimestamp();
                active.HandOff = true;
                RequestSync();
                break;
            case BsyncPeerSignal.Visible:
                _visibleSeenAt = _options.TimeProvider.GetTimestamp();
                break;
            case BsyncPeerSignal.Released when IsFollower(active) && _visible:
                RequestSync();
                break;
        }
    }

    /// <summary>
    /// Counts a follower's replica again in the background after another session changed it, instead of showing the old
    /// counts until the next <see cref="BsyncSessionOptions{TDocument}.FollowerRefresh"/>. One count at a time: the
    /// messages that arrive while it reads share the next one.
    /// </summary>
    private void RecountFollower(Active active)
    {
        if (!IsFollower(active)) return;
        lock (active.RecountGate)
        {
            active.RecountAsked = true;
            active.Recount ??= Task.Run(() => RecountAsync(active), CancellationToken.None);
        }
    }

    private async Task RecountAsync(Active active)
    {
        while (true)
        {
            lock (active.RecountGate)
            {
                if (!active.RecountAsked || !ReferenceEquals(_active, active))
                {
                    active.Recount = null;
                    return;
                }

                active.RecountAsked = false;
            }

            try
            {
                var count = StartCount();
                var pending = await active.Engine.CountDirtyAsync().ConfigureAwait(false);
                var issues = await active.Engine.CountIssuesAsync().ConfigureAwait(false);
                ApplyCounts(active, count, pending, issues);
            }
            catch (Exception error)
            {
                // The next refresh counts again.
                BsyncSessionLog.StatusFailed(_logger, _options.Host, error);
            }
        }
    }

    private volatile bool _visible = true;
    // A TimeProvider timestamp (monotonic): a wall clock change must not move the hand-off window.
    private long? _visibleSeenAt;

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
        !_visible && _visibleSeenAt is { } seen && _options.TimeProvider.GetElapsedTime(seen) < _options.FollowerRefresh * 10;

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
            // Only the counts are news here: the state belongs to this session's own loop, which may have changed it meanwhile.
            await PublishAsync(active, state: null, detail: null).ConfigureAwait(false);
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
        // The collection's own name: its coordinated name, else the name it was registered with (none for a hand-built session).
        var own = _options.Coordination?.Name ?? _options.CollectionName;
        foreach (var document in goal.Documents ?? [])
        {
            // A revision of another collection's document would never be accepted here, or worse, counted by a document of
            // this collection with the same id.
            ArgumentNullException.ThrowIfNull(document, nameof(goal));
            if (document.Collection is { } collection && !string.Equals(collection, own, StringComparison.Ordinal))
            {
                throw new ArgumentException(own is null
                    ? $"The revision of '{document.Id}' names the collection '{collection}', but this session has no collection name (it is neither registered with AddCollection nor coordinated): leave the name out."
                    : $"The revision of '{document.Id}' names the collection '{collection}', not this one ('{own}').", nameof(goal));
            }
        }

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
                var errors = new List<Exception>();
                await StopReplicationAsync(active, errors).ConfigureAwait(false);
                await PublishSafelyAsync(active, BsyncState.Paused, ReplicationSuspended).ConfigureAwait(false);
                ThrowIfFailed(errors);
            }
        }
        finally { _lifecycle.Release(); }
    }

    private const string ReplicationSuspended = "Network replication is suspended; local work is preserved.";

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

    // Every step runs whatever an earlier one threw: a faulted task must never leave the lease held (every other tab
    // would stay a follower) or the replica open. Failures are collected in errors for the caller to rethrow.
    private async Task StopReplicationAsync(Active active, List<Exception> errors)
    {
        if (active.NetworkStopping is { } network) await AttemptAsync(errors, network.CancelAsync).ConfigureAwait(false);
        await AttemptAsync(errors, ((BsyncSessionTransport<TDocument>)active.Transport).SuspendAsync).ConfigureAwait(false);
        foreach (var task in new[] { active.Loop, active.Hints })
        {
            if (task is null) continue;
            try { await task.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                // The loop guards itself, so this is a bug: report it, but finish stopping.
                BsyncSessionLog.LoopFaulted(_logger, _options.Host, error);
            }
        }
        active.Loop = null;
        active.Hints = null;
        await AttemptAsync(errors, () => ReleaseLeaseAsync(active)).ConfigureAwait(false);
        active.NetworkStopping?.Dispose();
        active.NetworkStopping = null;
    }

    private static async Task ReleaseLeaseAsync(Active active)
    {
        // Ordinary lease disposal also cancels Lost. Detach and join the observer before initiating that disposal.
        try
        {
            await active.LeaseObservation.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            active.LeaseObservation = default;
            var lease = active.Lease;
            active.Lease = null;
            if (lease is not null) await lease.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task AttemptAsync(List<Exception> errors, Func<Task> step)
    {
        try
        {
            await step().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            errors.Add(error);
        }
    }

    private static void ThrowIfFailed(List<Exception> errors)
    {
        if (errors.Count == 1) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(errors[0]);
        if (errors.Count > 1) throw new AggregateException(errors);
    }

    async Task IBsyncCoordinatedSession.OpenAsync(string account, CancellationToken token) => _ = await GetEngineAsync(account, token).ConfigureAwait(false);

    async Task<BsyncAccountPendingWork> IBsyncCoordinatedSession.PendingWorkAsync(string? account, CancellationToken token)
    {
        BsyncEngine<TDocument> engine;
        if (account is null)
        {
            if (_active is not { } open) return new(0, 0, 0);
            engine = open.Engine;
        }
        else if (_active is { } other && other.Account != account)
        {
            // Never report another account's counts as this one's: deletion would trust them (I24).
            throw new InvalidOperationException($"The '{_options.Host}' session has another account's replica open; open the account through the coordinator first.");
        }
        else
        {
            // The open replica, or the account's replica opened now: its pending work is on storage, not in a status.
            engine = await GetEngineAsync(account, token).ConfigureAwait(false);
        }

        var pending = await engine.CountDirtyAsync(token).ConfigureAwait(false);
        var issues = await engine.CountIssuesAsync(token).ConfigureAwait(false);
        return new(pending, issues.Conflicts, issues.Rejected);
    }

    /// <summary>
    /// Deletes <paramref name="account"/>'s replica from this device (task G3), for example when the user signs out of a
    /// shared device: replication of that account stops, its replica is closed and its lease released, then
    /// <see cref="BsyncSessionOptions{TDocument}.DeleteReplica"/> removes the files. Unsynced changes are lost; check
    /// <see cref="BsyncStatus.Pending"/> first if that matters, and <see cref="Account"/>: the changes of a replica that is not
    /// open (its key is locked, say) are not counted, so ask the user then too. Safe to call while the session runs: a later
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
            if (_active is null || _active.Account == account)
            {
                await StopActiveAsync(account).ConfigureAwait(false);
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
            if (_active is null || _active.Account == account)
            {
                await StopActiveAsync(account).ConfigureAwait(false);
            }
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <inheritdoc />
    async Task IBsyncCoordinatedSession.CloseReplicaAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_active is not null)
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
    async Task IBsyncCoordinatedSession.ForgetFailureAsync(string account)
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_active is null)
            {
                await StopActiveAsync(account).ConfigureAwait(false);
            }
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    /// <inheritdoc />
    async Task<IDisposable> IBsyncCoordinatedSession.HoldClosedAsync(List<Exception> errors, CancellationToken cancellationToken)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        await AttemptAsync(errors, () => StopActiveAsync()).ConfigureAwait(false);
        return new Hold(_lifecycle);
    }

    /// <inheritdoc />
    void IBsyncCoordinatedSession.ReopenAfterFailure(string account)
    {
        if (_failedAccount == account)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await OpenEngineAsync(account, onlyAfterFailure: true, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    // It still does not open: the status says why, and its next use tries again.
                    _logger.LogDebug(error, "Opening the {Host} replica again failed.", _options.Host);
                }
            }, CancellationToken.None);
        }
    }

    private sealed class Hold(SemaphoreSlim lifecycle) : IDisposable
    {
        private SemaphoreSlim? _lifecycle = lifecycle;

        public void Dispose() => Interlocked.Exchange(ref _lifecycle, null)?.Release();
    }

    /// <summary>
    /// Closes <paramref name="account"/>'s replica in the background if it is still the open one: another account was
    /// signed in (I24). Runs outside the caller, which may be the replication loop the close waits for.
    /// </summary>
    internal void CloseInBackground(string account) => _ = Task.Run(async () =>
    {
        try
        {
            await ((IBsyncCoordinatedSession)this).CloseAsync(account).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            BsyncSessionLog.UnexpectedError(_logger, _options.Host, error);
        }
    }, CancellationToken.None);

    /// <inheritdoc />
    bool IBsyncCoordinatedSession.CanDeleteReplica => _options.DeleteReplica is not null;

    /// <inheritdoc />
    bool IBsyncCoordinatedSession.DeletesMore => _options.DeleteReplica is { } delete && !ReferenceEquals(delete, _options.StorageDeleteReplica);

    /// <inheritdoc />
    string? IBsyncCoordinatedSession.CollectionName => _options.CollectionName;

    bool IBsyncCoordinatedSession.ReplicationEnabled => _replicationEnabled;

    /// <inheritdoc />
    async Task<IReadOnlyCollection<string>> IBsyncCoordinatedSession.DeleteReplicasAsync(string account, IReadOnlyCollection<string> collections, CancellationToken cancellationToken)
    {
        if (_options.DeleteReplicas is not { } delete)
        {
            return [];
        }

        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_active is null || _active.Account == account)
            {
                await StopActiveAsync(account).ConfigureAwait(false);
            }

            return await delete(account, collections, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }
    }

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

    /// <summary>
    /// Closes the open replica. When none is open because its opening failed (a locked key, say), that is no longer the
    /// status, unless it was the opening of another account than <paramref name="account"/>.
    /// </summary>
    private async Task StopActiveAsync(string? account = null)
    {
        if (_active is not { } active)
        {
            if (account is not null && _failedAccount is { } failed && failed != account)
            {
                return;
            }

            _failedAccount = null;
            SetStatus(static status => status.State is BsyncState.Locked or BsyncState.AttentionRequired ? BsyncStatus.Starting with { State = BsyncState.Stopped } : null);
            return;
        }

        _active = null;
        Waiter[] abandoned;
        lock (_waiters)
        {
            abandoned = [.. _waiters.Where(w => w.Active == active)];
        }

        // _active is already cleared, so nothing retries this cleanup: every step runs whatever an earlier one threw, and
        // the failures are rethrown at the end.
        var errors = new List<Exception>();
        await AttemptAsync(errors, active.Stopping.CancelAsync).ConfigureAwait(false);
        await StopReplicationAsync(active, errors).ConfigureAwait(false);
        // Goal observations may be inside a provider callback that ignores cancellation. Join them before closing storage.
        await Task.WhenAll(abandoned.Select(w => w.Finished.Task)).ConfigureAwait(false);

        if (active.Lifecycle is { } lifecycle)
        {
            await AttemptAsync(errors, () => lifecycle.DisposeAsync().AsTask()).ConfigureAwait(false);
        }

        try
        {
            active.Subscription.Dispose();
        }
        catch (Exception error)
        {
            errors.Add(error);
        }

        if (active.Peers is { } peers)
        {
            await AttemptAsync(errors, () => peers.DisposeAsync().AsTask()).ConfigureAwait(false);
        }

        // The channel is closed, so no new recount starts: join the one that may still read the store.
        Task? recount;
        lock (active.RecountGate) recount = active.Recount;
        if (recount is not null) await recount.ConfigureAwait(false);

        if (active.Replica.Store is IAsyncDisposable disposable)
        {
            await AttemptAsync(errors, () => disposable.DisposeAsync().AsTask()).ConfigureAwait(false);
        }

        active.Stopping.Dispose();
        SetStatus(static status => status with { State = BsyncState.Stopped, Pending = 0, Detail = null, Conflicts = 0, Rejected = 0, Blocked = 0 });
        ThrowIfFailed(errors);
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    // caughtUp: the run's pull read everything the server had (uploads may remain, or have failed). A caught-up run also
    // answers the followers' waits that asked before it started (E1).
    private void SettleWaiters(Active active, int run, BsyncResult result, bool caughtUp)
    {
        lock (_waiters)
        {
            foreach (var waiter in _waiters.Where(w => w.Active == active))
            {
                waiter.Runs++;
                waiter.Work += result;
                // Only a run that started after the wait began proves the replica caught up with the server.
                if (run >= waiter.FirstRun && caughtUp) waiter.CaughtUp = true;
                // Coalesce notifications, not work counts. Evaluation and callbacks belong to the individual wait.
                if (waiter.Wake.CurrentCount == 0) waiter.Wake.Release();
            }
        }

        if (caughtUp && active.PeerAnswers.Count > 0)
        {
            active.Peers?.Post(new BsyncPeerMessage(BsyncPeerSignal.Synced, [.. active.PeerAnswers]));
            active.PeerAnswers.Clear();
        }
    }

    /// <summary>
    /// Makes the waits on <paramref name="active"/> evaluate again: after another session's commit, or in a follower,
    /// where no run of this session settles them (E1). The waits named in <paramref name="caughtUp"/> are caught up: the
    /// lease holder completed a run that started after they asked.
    /// </summary>
    private void WakeWaiters(Active active, IReadOnlyList<string>? caughtUp)
    {
        lock (_waiters)
        {
            foreach (var waiter in _waiters.Where(w => w.Active == active))
            {
                if (caughtUp?.Contains(waiter.Token, StringComparer.Ordinal) == true) waiter.CaughtUp = true;
                if (waiter.Wake.CurrentCount == 0) waiter.Wake.Release();
            }
        }
    }

    /// <summary>
    /// In a follower, asks the lease holder to sync for the waits that are not caught up yet, and lets every wait evaluate
    /// the shared replica again (E1). Asked again on each follower tick, since a peer message may be lost.
    /// </summary>
    private void AskHolderForWaiters(Active active)
    {
        string[] waiting;
        lock (_waiters)
        {
            waiting = [.. _waiters.Where(w => w.Active == active && !w.CaughtUp).Select(w => w.Token)];
        }

        if (waiting.Length > 0) active.Peers?.Post(new BsyncPeerMessage(BsyncPeerSignal.SyncRequested, waiting));
        WakeWaiters(active, caughtUp: null);
    }

    private async Task<BsyncGoalResult> EvaluateAsync(Waiter waiter, bool caughtUp, BsyncResult work, CancellationToken token)
    {
        var engine = waiter.Active.Engine;
        token.ThrowIfCancellationRequested();
        var count = StartCount();
        var dirty = await engine.CountDirtyAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var issues = await engine.CountIssuesAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        // The wait's answer and the status must agree: a goal reached with nothing pending never leaves an older count shown.
        ApplyCounts(waiter.Active, count, dirty, issues);
        var pending = Math.Max(0, dirty - issues.Rejected);
        var unaccepted = new List<BsyncDocumentRevision>();
        foreach (var wanted in waiter.Goal.Documents ?? [])
        {
            // Accepted at N or later: the server accepted revision N or a later one (the engine records it when an upload
            // settles as accepted). A clean record at a higher revision is no proof: a revert, or a conflict settled with the
            // server's state, also leaves one, and neither was accepted. A document handed away by an accepted write (A4) has
            // no record any more; the engine remembers its accepted revision.
            token.ThrowIfCancellationRequested();
            if (await engine.GetConfirmedRevisionAsync(wanted.Id, token).ConfigureAwait(false) is not { } confirmed || confirmed < wanted.Revision)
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

        /// <summary>Names this wait in a follower's sync request; the lease holder answers with it in Synced (E1).</summary>
        public string Token { get; } = Guid.NewGuid().ToString("N");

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
                await PublishSafelyAsync(active, BsyncState.Paused, null).ConfigureAwait(false);
                try
                {
                    await WaitAsync(Timeout.InfiniteTimeSpan, stopping).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            TimeSpan wait;
            TimeSpan? hold = null;
            long? waitFrom = null;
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
                    AskHolderForWaiters(active);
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
                    lock (active.PeerRequests)
                    {
                        // Followers' waits that asked before this run started: it proves they caught up once it completes.
                        // Answers wait for a run whose pull reads everything; bounded as the requests are (waits still open ask again).
                        if (active.PeerAnswers.Count + active.PeerRequests.Count > MaxPeerTokens) active.PeerAnswers.Clear();
                        active.PeerAnswers.UnionWith(active.PeerRequests);
                        active.PeerRequests.Clear();
                    }

                    // The pull and the push run one after the other, as the engine's SyncAsync does, but separately: a pull
                    // that read everything proves the replica caught up even when uploads remain (held back, deferred or
                    // beyond one run's batch), and the waits for the server's state must not wait for those (C4).
                    var caughtUp = false;
                    async Task<BsyncResult> PullThenPushAsync(CancellationToken token)
                    {
                        var pulled = await active.Engine.PullAsync(token).ConfigureAwait(false);
                        caughtUp = !pulled.HasRemainingWork;
                        try
                        {
                            return pulled + await active.Engine.PushAsync(token).ConfigureAwait(false);
                        }
                        catch when (caughtUp)
                        {
                            // The pull read everything: an upload that fails (offline, unauthorized, refused) must not keep
                            // the waits for the server's state, here or in a follower, waiting for a run that completes.
                            SettleWaiters(active, run, pulled, caughtUp: true);
                            throw;
                        }
                    }

                    var result = await ExecuteSyncAsync(active, stopping, token => _options.Coordination is { } coordination
                        ? coordination.Coordinator.RunAsync(coordination.Name, PullThenPushAsync, token)
                        : PullThenPushAsync(token)).ConfigureAwait(false);
                    var now = _options.TimeProvider.GetUtcNow();
                    lock (_statusGate) _status = _status with { LastPulled = now, LastPushed = now };
                    failures = 0;
                    renewed = false;
                    try
                    {
                        var issues = await active.Engine.CountIssuesAsync().ConfigureAwait(false);
                        if (result.Rejected > 0 || issues.Total > 0)
                        {
                            // Never "synced" while a person must decide something (C5): kept conflicts and parked rejections,
                            // whether they happened in this run or earlier.
                            await PublishAsync(active, BsyncState.AttentionRequired, Describe(issues)).ConfigureAwait(false);
                        }
                        else if (result.IsComplete)
                        {
                            lock (_statusGate) _status = _status with { LastSynced = now };
                            await PublishAsync(active, BsyncState.Synced, null).ConfigureAwait(false);
                        }
                        else
                        {
                            await PublishAsync(active, BsyncState.Syncing, "More work is queued.").ConfigureAwait(false);
                        }
                    }
                    finally
                    {
                        // After the status, so a wait that ends finds the run it waited for there; and whatever the status
                        // update threw, since the run did complete.
                        SettleWaiters(active, run, result, caughtUp);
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
                await PublishSafelyAsync(active, BsyncState.Follower, "Execution ownership was lost; pending work is preserved.").ConfigureAwait(false);
            }
            catch (BsyncTransportException error) when (error.IsTransient)
            {
                failures++;
                wait = Backoff(failures, error.RetryAfter);
                hold = error.RetryAfter; // the server asked us to wait this long, whatever is requested meanwhile
                waitFrom = _options.TimeProvider.GetTimestamp(); // Retry-After counts from the answer, not from the status update below
                await PublishSafelyAsync(active, BsyncState.Offline, "The server is unreachable; changes are kept on this device.").ConfigureAwait(false);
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
                        await PublishSafelyAsync(active, BsyncState.Offline, "Credentials could not be renewed now; changes are kept on this device.").ConfigureAwait(false);
                        break;
                    default:
                        wait = _options.MaxBackoff;
                        await PublishSafelyAsync(active, BsyncState.AttentionRequired, "Sign in again to continue syncing.").ConfigureAwait(false);
                        break;
                }
            }
            catch (BsyncTransportException error)
            {
                wait = _options.MaxBackoff;
                await PublishSafelyAsync(active, BsyncState.AttentionRequired, $"Sync stopped: {error.ErrorCode}.").ConfigureAwait(false);
            }
            catch (BsyncLocalStoreUnavailableException error)
            {
                wait = _options.MaxBackoff;
                await PublishSafelyAsync(active, BsyncState.AttentionRequired, $"Local storage problem: {error.Reason}.").ConfigureAwait(false);
            }
            catch (BsyncProtocolException error)
            {
                BsyncSessionLog.ProtocolError(_logger, _options.Host, error);
                wait = _options.MaxBackoff;
                await PublishSafelyAsync(active, BsyncState.AttentionRequired, "The server sent an invalid response.").ConfigureAwait(false);
            }
            catch (Exception error)
            {
                // Anything else (a store or serializer failure, a bug) must not end the loop silently: report it, keep
                // local work, and try again later or when asked.
                BsyncSessionLog.UnexpectedError(_logger, _options.Host, error);
                wait = _options.MaxBackoff;
                await PublishSafelyAsync(active, BsyncState.AttentionRequired, $"Sync stopped by an unexpected error ({error.GetType().Name}).").ConfigureAwait(false);
            }

            try
            {
                await WaitAsync(wait, stopping, waitFrom, hold).ConfigureAwait(false);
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

    /// <summary>
    /// Waits for <paramref name="wait"/>, or until a sync is requested. Requests made during the first
    /// <paramref name="hold"/> (a server's Retry-After, never longer than the wait) end the wait only once it has passed: the
    /// rest is the session's own backoff, which must not outlast an outage the user knows is over.
    /// </summary>
    private async Task WaitAsync(TimeSpan wait, CancellationToken stopping, long? from = null, TimeSpan? hold = null)
    {
        if (from is { } start && wait != Timeout.InfiniteTimeSpan)
        {
            // The time spent since the wait began (publishing the status reads the local store) is already waited. Measured
            // on the monotonic timestamp: a wall clock set back or forward must neither stall nor skip the retry.
            var elapsed = _options.TimeProvider.GetElapsedTime(start);
            wait -= elapsed;
            hold -= elapsed;
        }

        if (wait <= TimeSpan.Zero && wait != Timeout.InfiniteTimeSpan)
        {
            return;
        }

        if (hold is { } held && held > TimeSpan.Zero)
        {
            // The delay may end late (a suspended device, a throttled tab): all the time that passed is waited.
            var holdStarted = _options.TimeProvider.GetTimestamp();
            await Task.Delay(held, _options.TimeProvider, stopping).ConfigureAwait(false);
            wait -= _options.TimeProvider.GetElapsedTime(holdStarted);
            if (wait <= TimeSpan.Zero)
            {
                return;
            }
        }

        // Cancel whichever wait loses, so no orphaned trigger waiter can swallow a later RequestSync.
        using var round = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var delay = Task.Delay(wait, _options.TimeProvider, round.Token);
        var triggered = _trigger.WaitAsync(round.Token);
        await Task.WhenAny(delay, triggered).ConfigureAwait(false);
        await round.CancelAsync().ConfigureAwait(false);
        stopping.ThrowIfCancellationRequested();
    }

    // Outside the loop's own try: a status update that fails (a store error, say) is logged and must never end the loop;
    // the next turn publishes again.
    private async Task PublishSafelyAsync(Active active, BsyncState state, string? detail)
    {
        try
        {
            await PublishAsync(active, state, detail).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            BsyncSessionLog.StatusFailed(_logger, _options.Host, error);
        }
    }

    /// <summary>
    /// The status of a replica opened with replication off. Part of opening it, so the caller's token (a goal's budget, say)
    /// ends the count; if it fails, the status stays <see cref="BsyncState.Starting"/> rather than claim nothing is pending.
    /// </summary>
    private async Task PublishSuspendedAsync(Active active, CancellationToken cancellationToken)
    {
        try
        {
            var count = StartCount();
            var pending = await active.Engine.CountDirtyAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var issues = await active.Engine.CountIssuesAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            SetStatus(status => ReferenceEquals(_active, active)
                ? WithCounts(status, count, pending, issues) with { State = BsyncState.Paused, Detail = ReplicationSuspended }
                : null);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            BsyncSessionLog.StatusFailed(_logger, _options.Host, error);
        }
    }

    // A null state keeps the state and detail the status has when it is written, and updates the rest.
    private async Task PublishAsync(Active active, BsyncState? state, string? detail)
    {
        var count = StartCount();
        // Null when the store cannot be read: the changes are still in it, so the last known counts stay.
        int? pending = null;
        BsyncIssueCounts? issues = null;
        try
        {
            pending = await active.Engine.CountDirtyAsync().ConfigureAwait(false);
            issues = await active.Engine.CountIssuesAsync().ConfigureAwait(false);
        }
        catch (BsyncLocalStoreUnavailableException)
        {
        }

        await RefreshStorageAsync(active).ConfigureAwait(false);
        SetStatus(status => !ReferenceEquals(_active, active) ? null : WithCounts(status, count, pending, issues) with
        {
            State = state ?? status.State,
            Detail = state is null ? status.Detail : detail,
            Storage = active.Storage,
            StorageNearlyFull = active.Storage?.UsedFraction >= _options.StorageWarningFraction,
        });
    }

    /// <summary>Numbers a count of the replica. Call it before reading: the count includes every write committed by then.</summary>
    private long StartCount() => Interlocked.Increment(ref _countsStarted);

    /// <summary>
    /// <paramref name="status"/> with the counts that started as number <paramref name="count"/>, each unless one that
    /// started later was applied already; <see langword="null"/> counts are unknown and keep the last known ones. Only
    /// within an update of <see cref="SetStatus"/>.
    /// </summary>
    private BsyncStatus WithCounts(BsyncStatus status, long count, int? pending, BsyncIssueCounts? issues)
    {
        if (pending is { } dirty && count > _pendingCount)
        {
            _pendingCount = count;
            status = status with { Pending = dirty };
        }

        if (issues is not null && count > _issuesCount)
        {
            _issuesCount = count;
            status = status with { Conflicts = issues.Conflicts, Rejected = issues.Rejected, Blocked = issues.Blocked };
        }

        return status;
    }

    /// <summary>Applies counts read outside a publish; announced only if they change the status.</summary>
    private void ApplyCounts(Active active, long count, int pending, BsyncIssueCounts issues) => SetStatus(status =>
    {
        if (!ReferenceEquals(_active, active)) return null;
        var counted = WithCounts(status, count, pending, issues);
        return counted == status ? null : counted;
    });

    /// <summary>E3: refreshes the storage estimate, and asks again for persistent storage after a refusal, on their intervals.</summary>
    private async Task RefreshStorageAsync(Active active)
    {
        // Monotonic timestamps: a wall clock change must not stop or hurry these retries.
        var now = _options.TimeProvider.GetTimestamp();
        if (active.Replica.EstimateStorage is { } estimate && (active.StorageCheckedAt is not { } checkedAt || _options.TimeProvider.GetElapsedTime(checkedAt, now) >= _options.StorageCheckInterval))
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
            && _options.TimeProvider.GetElapsedTime(active.PersistenceAskedAt.Value, now) >= _options.PersistenceRetryInterval)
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

    private static string Describe(BsyncIssueCounts issues) => (issues.Conflicts, issues.Rejected) switch
    {
        (0, var rejected) => $"{rejected} change(s) were rejected by the server.",
        (var conflicts, 0) => $"{conflicts} conflict(s) wait for a decision.",
        var (conflicts, rejected) => $"{conflicts} conflict(s) wait for a decision and {rejected} change(s) were rejected by the server.",
    };

    // The loop and local writes update the status concurrently: each change applies to the latest one. The update runs under
    // the gate, so one that is for a replica checks there that it is still the open one, and returns null to change nothing.
    private void SetStatus(Func<BsyncStatus, BsyncStatus?> update)
    {
        BsyncStatus previous, status;
        lock (_statusGate)
        {
            previous = _status;
            if (update(previous) is not { } updated) return;
            status = updated with { PersistentStorage = _active?.PersistentStorage };
            _status = status;
        }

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

        RaiseChanged();

        // Without a peer channel, a follower's tick may hide another tab's writes: readers re-read everything.
        if (status.State == BsyncState.Follower && _active?.Peers is null)
        {
            RaiseDocumentsChanged(BsyncChange.Unknown);
        }
    }

    // Application handlers run on the sync path: one that throws must neither skip the others nor end the loop.
    private void RaiseChanged() => BsyncHandlers.Raise(Changed, _logger, _options.Host, nameof(Changed));

    private void RaiseDocumentsChanged(BsyncChange change) =>
        BsyncHandlers.Raise(DocumentsChanged, change, _logger, _options.Host, nameof(DocumentsChanged));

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

        // E1: tokens of followers' goal waits (a follower asks again on each tick, so sets). Requests arrive from peers
        // (locked); answers are the loop's own: a run that started after them answers with Synced once its pull read everything.
        public HashSet<string> PeerRequests { get; } = new(StringComparer.Ordinal);
        public HashSet<string> PeerAnswers { get; } = new(StringComparer.Ordinal);

        // E1: a follower's background recount, and whether another message asked for one since it last read. RecountGate guards both.
        public Lock RecountGate { get; } = new();
        public Task? Recount { get; set; }
        public bool RecountAsked { get; set; }

        // E3: the replica's current persistence (asked again after a refusal) and storage estimate.
        public bool? PersistentStorage { get; set; } = replica.PersistentStorage;
        public BsyncStorageEstimate? Storage { get; set; }
        public long? StorageCheckedAt { get; set; }
        public long? PersistenceAskedAt { get; set; }
    }
}
