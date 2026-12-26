using System.Runtime.CompilerServices;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>What <see cref="BsyncSession{TDocument}.Status"/> says while the replication loop and local writes both update it.</summary>
[TestClass]
public sealed class SessionStatusTests
{
    [TestMethod(DisplayName = "A write saved while the loop publishes its status stays pending: the loop's older count does not replace it")]
    public async Task OlderCountDoesNotHideALocalWrite()
    {
        var counted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new InterceptingStore<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone))
        {
            // The loop's first count, read before the write below, is held until that write was reported.
            AfterCountDirty = call =>
            {
                if (call != 1) return Task.CompletedTask;
                counted.SetResult();
                return publish.Task;
            },
        };
        var transport = new HeldTransport();
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, $"node-{account}")),
            CreateTransport = _ => transport,
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromMinutes(10),
        });
        try
        {
            var notes = Notes(session);
            await session.GetEngineAsync("alice");
            await counted.Task.WaitAsync(TimeSpan.FromSeconds(30));

            await notes.SaveAsync(new Note { Id = "n1", Title = "one" });
            Assert.AreEqual(1, session.Status.Pending);

            // The pull starts once the loop has published, and never ends, so nothing is uploaded.
            publish.SetResult();
            await transport.Pulling.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.AreEqual(BsyncState.Syncing, session.Status.State);
            Assert.AreEqual(1, session.Status.Pending);
        }
        finally
        {
            // Disposing the session joins the loop: held, it would hang the test instead of reporting its failure.
            publish.TrySetResult();
        }
    }

    [TestMethod(DisplayName = "Two local writes that overlap: the one that counted first does not put its older count back")]
    public async Task OlderCountOfAWriteDoesNotHideAnother()
    {
        var counted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hold = 0;
        var store = new InterceptingStore<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone))
        {
            AfterCountDirty = _ =>
            {
                if (Interlocked.Exchange(ref hold, 0) == 0) return Task.CompletedTask;
                counted.SetResult();
                return release.Task;
            },
        };
        await using var session = Suspended(store);
        var notes = Notes(session);
        try
        {
            await notes.SaveAsync(new Note { Id = "n1", Title = "one" });
            Assert.AreEqual(1, session.Status.Pending);

            Volatile.Write(ref hold, 1);
            var reverting = notes.RevertAsync("n1");
            await counted.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await notes.SaveAsync(new Note { Id = "n2", Title = "two" });
            Assert.AreEqual(1, session.Status.Pending);

            release.SetResult();
            Assert.IsTrue(await reverting);
            Assert.AreEqual(1, session.Status.Pending);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    [TestMethod(DisplayName = "A write whose caller cancels once it committed is still counted")]
    public async Task CancelledCallerIsCounted()
    {
        await using var session = Suspended(new InterceptingStore<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone)));
        var notes = Notes(session);
        using var closing = new CancellationTokenSource();
        session.DocumentsChanged += _ => closing.Cancel();

        await notes.SaveAsync(new Note { Id = "n1", Title = "one" }, closing.Token);

        Assert.IsTrue(closing.IsCancellationRequested);
        Assert.AreEqual(1, session.Status.Pending);
    }

    [TestMethod(DisplayName = "A write notification that fails to count does not discard the count the loop is about to publish")]
    public async Task FailedNotificationKeepsTheLoopsCount()
    {
        var replica = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        await using (var earlier = Suspended(replica))
        {
            await Notes(earlier).SaveAsync(new Note { Id = "n1", Title = "one" });
        }

        var counted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new InterceptingStore<Note>(replica)
        {
            // The loop's count, which saw the write, is held while the notification's own count fails.
            AfterCountDirty = call =>
            {
                if (call != 1) throw new IOException("The store failed.");
                counted.SetResult();
                return publish.Task;
            },
        };
        var transport = new HeldTransport();
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, $"node-{account}")),
            CreateTransport = _ => transport,
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromMinutes(10),
        });
        try
        {
            await session.GetEngineAsync("alice");
            await counted.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await Assert.ThrowsExactlyAsync<IOException>(() => session.NotifyLocalWriteAsync());

            publish.SetResult();
            await transport.Pulling.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.AreEqual(1, session.Status.Pending);
        }
        finally
        {
            publish.TrySetResult();
        }
    }

    [TestMethod(DisplayName = "A replica opened with replication off reports the changes an earlier run left in it")]
    public async Task SuspendedReplicaIsCounted()
    {
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        await using (var earlier = Suspended(store))
        {
            await Notes(earlier).SaveAsync(new Note { Id = "n1", Title = "one" });
        }

        await using var coordinator = new BsyncCoordinator();
        await using var session = Suspended(store, coordinator);
        await session.GetEngineAsync("alice");

        Assert.AreEqual(BsyncState.Paused, session.Status.State);
        Assert.AreEqual(1, session.Status.Pending);
        Assert.AreEqual(1, coordinator.Status.Pending);
    }

    [TestMethod(DisplayName = "A store that cannot be read keeps the last known counts, and a stopped session reports none")]
    public async Task CountsOfAnUnavailableStoreAndAStoppedSession()
    {
        var options = NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance);
        var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            WriteHandler = new RejectAll(),
        });
        var unavailable = false;
        var store = new InterceptingStore<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone))
        {
            AfterCountDirty = _ => Volatile.Read(ref unavailable) ? throw new BsyncLocalStoreUnavailableException("outdated", "Upgraded by another tab.") : Task.CompletedTask,
        };
        await using var coordinator = new BsyncCoordinator();
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, $"node-{account}")),
            CreateTransport = _ => new BsyncInProcessTransport<Note>(server),
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromMinutes(10),
            Coordination = new BsyncCoordination(coordinator, "notes"),
        });
        await Notes(session).SaveAsync(new Note { Id = "n1", Title = "refused" });
        await WaitUntilAsync(() => session.Status is { State: BsyncState.AttentionRequired, Rejected: 1 }, "rejected");
        Assert.AreEqual(1, session.Status.Pending);

        Volatile.Write(ref unavailable, true);
        await session.SetReplicationEnabledAsync(false);
        Assert.AreEqual(BsyncState.Paused, session.Status.State);
        Assert.AreEqual(1, session.Status.Pending);
        Assert.AreEqual(1, session.Status.Rejected);

        await session.StopAsync();
        Assert.AreEqual(BsyncState.Stopped, session.Status.State);
        Assert.AreEqual(0, session.Status.Pending);
        Assert.AreEqual(0, session.Status.Rejected);
        Assert.AreEqual(0, coordinator.Status.Rejected);
    }

    [TestMethod(DisplayName = "C3: a child's run that syncs its parent never puts back the state the parent's loop has replaced meanwhile")]
    public async Task SyncNowKeepsTheLoopsState()
    {
        var syncNow = new AsyncLocal<bool>();
        var counted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new InterceptingStore<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone))
        {
            // SyncNowAsync's count is held until the loop has published the end of its run.
            AfterCountDirty = _ =>
            {
                if (!syncNow.Value) return Task.CompletedTask;
                counted.TrySetResult();
                return publish.Task;
            },
        };
        var pulling = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pulls = 0;
        var transport = new FaultyTransport<Note>(new ServerRefTransport(InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance)))
        {
            AfterPull = async page =>
            {
                if (Interlocked.Increment(ref pulls) == 1)
                {
                    pulling.SetResult();
                    await answer.Task;
                }

                return page;
            },
        };
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, $"node-{account}")),
            CreateTransport = _ => transport,
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromMinutes(10),
        });
        try
        {
            await session.GetEngineAsync("alice");
            await pulling.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.AreEqual(BsyncState.Syncing, session.Status.State);

            // As a child's run does (BsyncCoordinator.RunAsync): it waits for the loop's pull, then syncs before the loop's push.
            syncNow.Value = true;
            var running = ((IBsyncCoordinatedSession)session).SyncNowAsync(CancellationToken.None);
            syncNow.Value = false;
            answer.SetResult();
            await counted.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await WaitUntilAsync(() => session.Status.State == BsyncState.Synced, "the loop's run ended");

            publish.SetResult();
            await running;
            Assert.AreEqual(BsyncState.Synced, session.Status.State);
        }
        finally
        {
            answer.TrySetResult();
            publish.TrySetResult();
        }
    }

    [TestMethod(DisplayName = "C3: the coordinator never replaces a session's status with one it read earlier")]
    public async Task CoordinatorKeepsTheNewestStatus()
    {
        await using var coordinator = new BsyncCoordinator();
        var session = new StatusOnlySession();
        coordinator.Attach(session, new BsyncCoordination(coordinator, "notes"));
        using var read = new ManualResetEventSlim();
        using var stored = new ManualResetEventSlim();
        var first = 1;
        session.AfterRead = () =>
        {
            if (Interlocked.Exchange(ref first, 0) == 0) return;
            read.Set();
            // Until the newer status is stored, or long enough for it to be if nothing orders the two.
            stored.Wait(TimeSpan.FromMilliseconds(500));
        };

        var older = Task.Run(session.RaiseChanged);
        Assert.IsTrue(read.Wait(TimeSpan.FromSeconds(30)));
        session.Current = BsyncStatus.Starting with { Pending = 1 };
        var newer = Task.Run(() =>
        {
            session.RaiseChanged();
            stored.Set();
        });
        await Task.WhenAll(older, newer).WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(1, coordinator.Status.Pending);
    }

    private static BsyncLocalSyncCollection<Note> Notes(BsyncSession<Note> session) => new(session, _ => Task.FromResult("alice"));

    /// <summary>A session with replication off: only local writes and the opening update its status.</summary>
    private static BsyncSession<Note> Suspended(IBsyncLocalStore<Note> store, BsyncCoordinator? coordinator = null) => new(new BsyncSessionOptions<Note>
    {
        OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, $"node-{account}")),
        CreateTransport = _ => new HeldTransport(),
        Cloner = NoteJson.Clone,
        StartReplication = false,
        Coordination = coordinator is null ? null : new BsyncCoordination(coordinator, "notes"),
    });

    private static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            Assert.IsTrue(DateTime.UtcNow < deadline, $"Timed out waiting until {what}.");
            await Task.Delay(10);
        }
    }

    private sealed class RejectAll : IBsyncWriteHandler<Note>
    {
        public ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken) =>
            ValueTask.FromResult(BsyncWriteDecision<Note>.Reject("refused"));
    }

    /// <summary>A coordinated session of which the coordinator only reads the status.</summary>
    private sealed class StatusOnlySession : IBsyncCoordinatedSession
    {
        private BsyncStatus _current = BsyncStatus.Starting;

        public event Action? Changed;

        public Action? AfterRead { get; set; }

        public BsyncStatus Current { set => Volatile.Write(ref _current, value); }

        public BsyncStatus Status
        {
            get
            {
                var status = Volatile.Read(ref _current);
                AfterRead?.Invoke();
                return status;
            }
        }

        public bool ReplicationEnabled => false;

        public bool CanDeleteReplica => false;

        public void RaiseChanged() => Changed?.Invoke();

        public Task OpenAsync(string account, CancellationToken token) => throw new NotSupportedException();

        public Task SetReplicationEnabledAsync(bool enabled, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<BsyncAccountPendingWork> PendingWorkAsync(string? account, CancellationToken token) => throw new NotSupportedException();

        public Task StopAsync() => throw new NotSupportedException();

        public void RequestSync() => throw new NotSupportedException();

        public void Pause() => throw new NotSupportedException();

        public void Resume() => throw new NotSupportedException();

        public Task SyncNowAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public void ListenOnOwn() => throw new NotSupportedException();

        public Task<BsyncGoalResult> SyncActiveAsync(BsyncGoal goal, TimeSpan budget, IProgress<BsyncProgress>? progress, CancellationToken cancellationToken) => throw new NotSupportedException();

        public string? CollectionName => null;

        public bool DeletesMore => false;

        public Task CloseAsync(string account) => throw new NotSupportedException();

        public Task CloseReplicaAsync() => throw new NotSupportedException();

        public Task ForgetFailureAsync(string account) => throw new NotSupportedException();

        public Task<IDisposable> HoldClosedAsync(List<Exception> errors, CancellationToken cancellationToken) => throw new NotSupportedException();

        public void ReopenAfterFailure(string account) => throw new NotSupportedException();

        public Task DeleteReplicaAsync(string account, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<string>> DeleteReplicasAsync(string account, IReadOnlyCollection<string> collections, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class HeldTransport : IBsyncTransport<Note>
    {
        public TaskCompletionSource Pulling { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            Pulling.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Nothing is uploaded before the pull ends.");

        public async IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            yield break;
        }
    }
}
