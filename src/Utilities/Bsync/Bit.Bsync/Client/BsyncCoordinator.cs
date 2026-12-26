using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.Bsync;

/// <summary>
/// Schedules and observes the sync sessions of many collections (task C3). It is a thin layer over the sessions: each
/// keeps its own engine, store and loop; the coordinator decides when a session may run (a concurrency limit, priorities,
/// parents before children, a shared backoff when the server is unreachable), listens to one multiplexed hint stream
/// for all of them, and reports one aggregate status. Join a session with <see cref="BsyncSessionOptions{TDocument}.Coordination"/>.
/// </summary>
public sealed partial class BsyncCoordinator : IAsyncDisposable
{
    private static readonly BsyncState[] Severity =
    [
        BsyncState.AttentionRequired, BsyncState.Locked, BsyncState.Offline, BsyncState.Syncing, BsyncState.Starting, BsyncState.Paused,
        BsyncState.Follower, BsyncState.Synced, BsyncState.Stopped,
    ];

    private readonly BsyncCoordinatorOptions _options;
    private readonly ILogger _logger;
    private readonly object _gate = new();
    private readonly Dictionary<string, Member> _members = new(StringComparer.Ordinal);
    private readonly List<(int Priority, long Order, TaskCompletionSource Ready)> _waiting = [];
    private readonly CancellationTokenSource _stopping = new();
    private int _running;
    private long _order;
    // The shared backoff: when the server was found unreachable (a monotonic TimeProvider timestamp, so a wall clock change
    // neither stalls nor skips it) and for how long. Guarded by _gate.
    private (long Since, TimeSpan For)? _unreachable;
    private string? _hintAccount;
    private Task? _hints;
    private CancellationTokenSource? _hintsStopping;
    private bool _hintsFallback;
    private BsyncCoordinatorStatus _status = BsyncCoordinatorStatus.Empty;

    /// <summary>Creates a coordinator.</summary>
    public BsyncCoordinator(BsyncCoordinatorOptions? options = null)
    {
        _options = options ?? new BsyncCoordinatorOptions();
        ArgumentOutOfRangeException.ThrowIfLessThan(_options.MaxConcurrency, 1, nameof(options));
        _logger = _options.Logger ?? NullLogger.Instance;
    }

    /// <summary>Raised when the aggregate <see cref="Status"/> changes (not for timestamp-only updates).</summary>
    public event Action? Changed;

    /// <summary>The worst state of all collections, summed counts, and each collection's status.</summary>
    public BsyncCoordinatorStatus Status => _status;

    /// <summary>The names of the coordinated collections.</summary>
    public IReadOnlyCollection<string> Collections
    {
        get
        {
            lock (_gate)
            {
                return [.. _members.Keys];
            }
        }
    }

    /// <summary>
    /// Host bridge: asks <paramref name="collection"/> to sync soon, for example when the application's own real-time hub
    /// announces a change. Unknown names are ignored. Hints only speed things up; sessions still reconcile on their
    /// interval (I13).
    /// </summary>
    public void Hint(string collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        Member? member;
        lock (_gate)
        {
            _members.TryGetValue(collection, out member);
        }

        member?.Session.RequestSync();
    }

    /// <summary>
    /// Waits until <paramref name="goal"/> is reached in every collection named in <paramref name="collections"/> (all when
    /// <see langword="null"/>) or <paramref name="budget"/> runs out (task C4). Each collection's replica must be open.
    /// A name that is not coordinated throws <see cref="ArgumentException"/>. A goal that no collection evaluates (no
    /// collection named, or none coordinated yet) is not reached, and its result has no observation.
    /// </summary>
    /// <remarks>
    /// Each collection evaluates only the <see cref="BsyncGoal.Documents"/> that name it
    /// (<see cref="BsyncDocumentRevision.Collection"/>, for example <see cref="BsyncGoal.Accepted(string, string, long)"/>), so
    /// the same id in two collections never counts the other's acceptance. A revision without a name is allowed only when the
    /// wait covers exactly one collection; otherwise, and for a name outside the wait, <see cref="ArgumentException"/> is thrown.
    /// A collection left with nothing to wait for (a goal of only <see cref="BsyncGoal.Documents"/>, none of which names it) is
    /// not asked, so its replica need not be open.
    /// </remarks>
    public async Task<BsyncGoalResult> SyncAsync(BsyncGoal goal, TimeSpan budget, IReadOnlyCollection<string>? collections = null, IProgress<BsyncProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(goal);
        var all = Snapshot();
        if (collections?.Where(name => !all.Any(m => string.Equals(m.Coordination.Name, name, StringComparison.Ordinal))).ToList() is { Count: > 0 } unknown)
        {
            throw new ArgumentException($"Not coordinated: {string.Join(", ", unknown.Select(name => $"'{name}'"))}.", nameof(collections));
        }

        var members = all.Where(m => collections is null || collections.Contains(m.Coordination.Name, StringComparer.Ordinal)).ToList();
        if (members.Count == 0)
        {
            // Combining no results would report every part reached although nothing was observed.
            return new BsyncGoalResult(false, false, 0, goal.Documents?.ToArray() ?? [], default) { HasObservation = false };
        }

        var documents = goal.Documents?.ToArray() ?? [];
        foreach (var document in documents)
        {
            ArgumentNullException.ThrowIfNull(document, nameof(goal));
            if (document.Collection is null ? members.Count != 1 : !members.Any(m => string.Equals(m.Coordination.Name, document.Collection, StringComparison.Ordinal)))
            {
                throw new ArgumentException(document.Collection is null
                    ? $"The revision of '{document.Id}' names no collection, but the wait covers {members.Count} collections: name it (BsyncGoal.Accepted(collection, id, revision))."
                    : $"The revision of '{document.Id}' names '{document.Collection}', which this wait does not cover.", nameof(goal));
            }
        }

        // Each collection gets only its own revisions: one collection cannot confirm (or wait forever for) another's ids.
        var goals = members.Select(m => (Member: m, Goal: goal.Documents is null ? goal : goal with
        {
            Documents = [.. documents.Where(d => d.Collection is null || string.Equals(d.Collection, m.Coordination.Name, StringComparison.Ordinal))],
        })).ToList();

        // A collection left with nothing to wait for (only other collections' revisions) is reached trivially: it is not
        // asked, so a wait for one collection's revisions does not need every other collection's replica open.
        if (goals.Where(g => g.Goal is not { CaughtUp: false, AllPendingAccepted: false, Documents: null or { Count: 0 } }).ToList() is { Count: > 0 } waiting)
        {
            goals = waiting;
        }

        var results = await Task.WhenAll(goals.Select(g => g.Member.Session.SyncActiveAsync(g.Goal, budget, progress, cancellationToken))).ConfigureAwait(false);
        return BsyncGoalResult.Combine(results);
    }

    /// <summary>
    /// Deletes <paramref name="account"/>'s replicas of every coordinated collection (task G3): first every collection's
    /// replica of that account is closed, so none still has a shared database open, then each collection's
    /// <see cref="BsyncSessionOptions{TDocument}.DeleteReplica"/> runs. Collections without it are only closed. Collections
    /// sharing an encrypted database are deleted with it, without its key, when every collection the database may hold is
    /// coordinated here (<see cref="BsyncSessionOptions{TDocument}.DeleteReplicas"/>), so an account whose key is gone or
    /// locked can still be removed. A <see cref="BsyncSessionOptions{TDocument}.DeleteReplica"/> the application changed runs
    /// in any case. Changes that were never uploaded are lost: ask the user first when a collection has some
    /// (<see cref="BsyncStatus.Pending"/>), and also when its replica is not open, because they are not counted then.
    /// </summary>
    public async Task DeleteReplicasAsync(string account, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(account);
        var members = Snapshot();
        foreach (var member in members)
        {
            await member.Session.CloseAsync(account).ConfigureAwait(false);
        }

        var deleting = members.Where(m => m.Session.CanDeleteReplica).ToList();
        var together = await DeleteTogetherAsync(account, deleting, cancellationToken).ConfigureAwait(false);
        foreach (var member in deleting.Where(m => !together.Contains(m)))
        {
            await member.Session.DeleteReplicaAsync(account, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Deletes what the members' storages can delete for all of them at once, and returns the members with nothing left to
    /// delete: those whose <see cref="BsyncSessionOptions{TDocument}.DeleteReplica"/> the application changed still have to run it.
    /// </summary>
    private static async Task<HashSet<Member>> DeleteTogetherAsync(string account, IReadOnlyCollection<Member> members, CancellationToken cancellationToken)
    {
        // A storage knows its collections by the names they were registered with, whatever they are coordinated as.
        static string StoredName(Member member) => member.Session.CollectionName ?? member.Coordination.Name;
        string[] names = [.. members.Select(StoredName)];
        var deleted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in members)
        {
            if (!deleted.Contains(StoredName(member)))
            {
                deleted.UnionWith(await member.Session.DeleteReplicasAsync(account, names, cancellationToken).ConfigureAwait(false));
            }
        }

        var done = members.Where(m => deleted.Contains(StoredName(m)) && !m.Session.DeletesMore).ToHashSet();
        foreach (var member in done)
        {
            // A reader may have tried to open the replica since it was closed: that it was locked no longer matters.
            await member.Session.ForgetFailureAsync(account).ConfigureAwait(false);
        }

        return done;
    }

    /// <summary>
    /// Closes the open replica of every coordinated collection and forgets its key: <paramref name="forgetKey"/> clears the
    /// application's copy, once nothing is open and before anything can open again. A component that reads a collection when
    /// it changes (<c>Subscribe</c>, a live query) therefore waits and then finds the replica locked, instead of opening it
    /// again while another collection still holds their database. Unsynced changes stay on the device.
    /// </summary>
    /// <remarks>
    /// Coordinate every collection the key opens, and lock each tab: with a storage that shares the key between tabs, one that
    /// is unlocked unlocks the others. When closing a replica fails, the key is forgotten all the same and the failure is
    /// thrown afterwards.
    /// </remarks>
    public async Task LockAsync(Action forgetKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(forgetKey);
        await _accountLifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        var errors = new List<Exception>();
        var holds = new List<IDisposable>();
        try
        {
            if (_account is not null)
            {
                await SuspendAccountCoreAsync().ConfigureAwait(false);
            }

            foreach (var member in Snapshot())
            {
                holds.Add(await member.Session.HoldClosedAsync(errors, cancellationToken).ConfigureAwait(false));
            }

            forgetKey();
            await ForgetAccountAsync().ConfigureAwait(false);
        }
        finally
        {
            foreach (var hold in holds)
            {
                hold.Dispose();
            }

            _accountLifecycle.Release();
        }

        if (errors.Count > 0)
        {
            throw errors.Count == 1 ? errors[0] : new AggregateException(errors);
        }
    }

    /// <summary>A coordinated session's replica opened: those of <paramref name="account"/> that did not open before may now.</summary>
    internal void OnOpened(IBsyncCoordinatedSession opened, string account)
    {
        foreach (var member in Snapshot())
        {
            if (!ReferenceEquals(member.Session, opened))
            {
                member.Session.ReopenAfterFailure(account);
            }
        }
    }

    /// <summary>Asks every collection to sync soon (for example when the network returns).</summary>
    public void RequestSync()
    {
        foreach (var member in Snapshot())
        {
            member.Session.RequestSync();
        }
    }

    /// <summary>Pauses every collection after its current sync.</summary>
    public void Pause()
    {
        foreach (var member in Snapshot())
        {
            member.Session.Pause();
        }
    }

    /// <summary>Resumes every collection and syncs at once.</summary>
    public void Resume()
    {
        foreach (var member in Snapshot())
        {
            member.Session.Resume();
        }
    }

    /// <summary>Stops the shared hint listener. The sessions are disposed by their owners.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_account is not null) await CloseAccountAsync().ConfigureAwait(false);
        await _stopping.CancelAsync().ConfigureAwait(false);
        await StopHintsAsync().ConfigureAwait(false);
    }

    private async Task StopHintsAsync()
    {
        Task? hints;
        CancellationTokenSource? stopping;
        lock (_gate)
        {
            hints = _hints;
            stopping = _hintsStopping;
            stopping?.Cancel();
        }

        try
        {
            if (hints is not null) await hints.ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_hints, hints))
                {
                    _hints = null;
                    _hintsStopping = null;
                    _hintAccount = null;
                    stopping?.Dispose();
                }
                // A replacement owns this source and disposes it after joining its predecessor.
            }
        }
    }

    /// <summary>Whether the coordinator listens to hints for its sessions (so they must not open their own streams).</summary>
    internal bool MultiplexesHints
    {
        get
        {
            lock (_gate)
            {
                return _options.Hints is not null && !_hintsFallback;
            }
        }
    }

    internal void Attach(IBsyncCoordinatedSession session, BsyncCoordination coordination)
    {
        lock (_gate)
        {
            if (_members.ContainsKey(coordination.Name))
            {
                throw new ArgumentException($"A collection named '{coordination.Name}' is already coordinated.", nameof(coordination));
            }

            foreach (var parent in coordination.DependsOn ?? [])
            {
                if (!_members.ContainsKey(parent))
                {
                    throw new ArgumentException($"'{coordination.Name}' depends on '{parent}', which must be coordinated first.", nameof(coordination));
                }
            }

            _members[coordination.Name] = new Member(coordination, session);
        }

        session.Changed += Recompute;
        Recompute();
    }

    /// <summary>A coordinated session's replica opened for <paramref name="account"/>: start (or move) the shared hint listener.</summary>
    internal void OnActive(string account)
    {
        if (_options.Hints is not { } hints)
        {
            return;
        }

        lock (_gate)
        {
            if (_stopping.IsCancellationRequested || _hintsFallback || (_hints is not null && _hintAccount == account))
            {
                return;
            }

            var previous = _hints;
            var previousStopping = _hintsStopping;
            previousStopping?.Cancel();
            _hintsStopping = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
            _hintAccount = account;
            var stopping = _hintsStopping.Token;
            // Keep ownership of retired listeners. A replacement cannot overlap a provider that ignores cancellation,
            // and awaiting the current task on shutdown also joins every predecessor.
            _hints = Task.Run(async () =>
            {
                using var cause = BsyncCooperativeDeadline.TrackLinkedToken(stopping, _stopping.Token);
                try
                {
                    try { if (previous is not null) await previous.ConfigureAwait(false); }
                    finally
                    {
                        previous = null;
                        previousStopping?.Dispose();
                        previousStopping = null;
                    }
                    _stopping.Token.ThrowIfCancellationRequested();
                    stopping.ThrowIfCancellationRequested();
                    await ListenAsync(hints, account, stopping).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stopping.IsCancellationRequested || _stopping.IsCancellationRequested) { }
                finally
                {
                    // Root CancelAsync can be observed before its linked-token callback has run.
                    BsyncCooperativeDeadline.RecordStop("coordinator_hints", _stopping.IsCancellationRequested ? _stopping.Token : stopping, false, false);
                }
            }, CancellationToken.None);
        }
    }

    /// <summary>
    /// Runs one sync of <paramref name="name"/> when a slot is free (highest priority first), after the collections it
    /// depends on tried to upload their pending changes, unless another collection just found the server unreachable.
    /// </summary>
    /// <remarks>
    /// The order is best effort: a parent change that cannot upload now (held back by <c>ReadyToPush</c>, deferred or
    /// refused by the server, in conflict, or failing) does not hold the child, whose changes may then reach the server
    /// first. A server that needs the parent answers the child with
    /// <c>BsyncWriteDecision.RetryLater(BsyncPushErrorCodes.DependencyMissing)</c>, never a rejection, so the child is sent
    /// again once the parent arrives.
    /// </remarks>
    internal async Task<BsyncResult> RunAsync(string name, Func<CancellationToken, Task<BsyncResult>> sync, CancellationToken cancellationToken)
    {
        Member member;
        lock (_gate)
        {
            member = _members[name];
        }

        if (Unreachable())
        {
            // Shared backoff: fifteen collections must not each discover that the server is down.
            throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "The server was unreachable a moment ago; waiting before trying again.", isTransient: true);
        }

        await EnterAsync(member.Coordination.Priority, cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var parent in Ancestors(name))
            {
                // Parents push before children (C3), best effort: a parent change that cannot upload now does not hold the
                // child (see the remarks), so a server that needs the parent defers the child with RetryLater.
                if (parent.Session.Status.Pending > 0)
                {
                    try
                    {
                        await parent.Session.SyncNowAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception error) when (error is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                    {
                        // The parent's own loop reports and retries its failure; the child goes on.
                        _logger.LogDebug(error, "Syncing {Parent} before {Child} failed.", parent.Coordination.Name, name);
                    }
                }
            }

            return await sync(cancellationToken).ConfigureAwait(false);
        }
        catch (BsyncTransportException error) when (error.IsTransient)
        {
            lock (_gate)
            {
                _unreachable = (_options.TimeProvider.GetTimestamp(), error.RetryAfter ?? _options.SharedBackoff);
            }

            throw;
        }
        finally
        {
            Leave();
        }
    }

    private bool Unreachable()
    {
        lock (_gate)
        {
            return _unreachable is { } unreachable && _options.TimeProvider.GetElapsedTime(unreachable.Since) < unreachable.For;
        }
    }

    private Member[] Snapshot()
    {
        lock (_gate)
        {
            return [.. _members.Values];
        }
    }

    /// <summary>Every collection <paramref name="name"/> depends on, directly or not, parents before their children.</summary>
    private List<Member> Ancestors(string name)
    {
        var ordered = new List<Member>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        lock (_gate)
        {
            Visit(name);
        }

        return ordered;

        void Visit(string current)
        {
            foreach (var parent in _members[current].Coordination.DependsOn ?? [])
            {
                if (seen.Add(parent))
                {
                    Visit(parent);
                    ordered.Add(_members[parent]);
                }
            }
        }
    }

    private Task EnterAsync(int priority, CancellationToken cancellationToken)
    {
        TaskCompletionSource ready;
        lock (_gate)
        {
            if (_running < _options.MaxConcurrency && _waiting.Count == 0)
            {
                _running++;
                return Task.CompletedTask;
            }

            ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiting.Add((priority, _order++, ready));
        }

        cancellationToken.Register(() =>
        {
            lock (_gate)
            {
                _waiting.RemoveAll(w => w.Ready == ready);
            }

            ready.TrySetCanceled(cancellationToken);
        });
        return ready.Task;
    }

    private void Leave()
    {
        lock (_gate)
        {
            if (_waiting.Count == 0)
            {
                _running--;
                return;
            }

            // The slot passes to the highest-priority waiter, oldest first.
            var next = _waiting.OrderByDescending(w => w.Priority).ThenBy(w => w.Order).First();
            _waiting.Remove(next);
            next.Ready.TrySetResult();
        }
    }

    private async Task ListenAsync(Func<string, IReadOnlyList<string>, CancellationToken, IAsyncEnumerable<string>> hints, string account, CancellationToken stopping)
    {
        var failures = 0;
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await foreach (var collection in hints(account, [.. Collections], stopping).ConfigureAwait(false))
                {
                    stopping.ThrowIfCancellationRequested();
                    failures = 0;
                    Hint(collection);
                }

                stopping.ThrowIfCancellationRequested();
                failures++;
            }
            catch (NotSupportedException)
            {
                // An older server has no multiplexed stream: every session listens on its own, as before.
                lock (_gate)
                {
                    // A superseded stream cannot change the new account's capabilities or start fallback listeners.
                    if (stopping.IsCancellationRequested) return;
                    _hintsFallback = true;
                }

                foreach (var member in Snapshot())
                {
                    if (stopping.IsCancellationRequested) return;
                    member.Session.ListenOnOwn();
                }

                return;
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                failures++;
                _logger.LogDebug(error, "The multiplexed hint stream failed.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(30_000, 250 * Math.Pow(2, Math.Min(failures, 8)))), _options.TimeProvider, stopping).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void Recompute()
    {
        bool changed;
        // The sessions' statuses are read under the gate that guards the result: of two calls at once, the one that stores
        // its result last also read last, so an older reading never replaces a newer one.
        lock (_gate)
        {
            var collections = _members.Values.ToDictionary(m => m.Coordination.Name, m => m.Session.Status, StringComparer.Ordinal);
            var state = collections.Count == 0
                ? BsyncState.Starting
                : collections.Values.Select(s => s.State).OrderBy(s => Array.IndexOf(Severity, s)).First();
            var detail = state is BsyncState.AttentionRequired or BsyncState.Locked or BsyncState.Offline
                ? string.Join("; ", collections.Where(kv => kv.Value.State == state).Select(kv => $"{kv.Key}: {kv.Value.Detail ?? state.ToString()}"))
                : null;
            var next = new BsyncCoordinatorStatus(
                state,
                collections.Values.Sum(s => s.Pending),
                collections.Values.Sum(s => s.Conflicts),
                collections.Values.Sum(s => s.Rejected),
                detail,
                collections);
            changed = !_status.SameAs(next);
            _status = next;
        }

        if (changed)
        {
            // Runs inside a session's status update: a throwing handler must not skip the others or reach the session.
            BsyncHandlers.Raise(Changed, _logger, "coordinator", nameof(Changed));
        }
    }

    private sealed record Member(BsyncCoordination Coordination, IBsyncCoordinatedSession Session);
}
