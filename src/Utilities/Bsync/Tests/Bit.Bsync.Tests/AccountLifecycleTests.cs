using System.Runtime.CompilerServices;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class AccountLifecycleTests
{
    private readonly Dictionary<string, BsyncInMemoryLocalStore<Note>> _stores = [];
    private readonly BsyncAccountScope _alice = new("app", "test", "alice");
    private readonly BsyncAccountScope _bob = new("app", "test", "bob");

    private BsyncSession<Note> Session(BsyncCoordinator coordinator, IBsyncTransport<Note> transport,
        Func<string, CancellationToken, Task<BsyncLocalReplica<Note>>>? open = null) => new(new()
        {
            Coordination = new(coordinator, "notes"),
            Cloner = NoteJson.Clone,
            OpenReplica = open ?? ((account, _) =>
            {
                if (!_stores.TryGetValue(account, out var store)) _stores[account] = store = new(NoteJson.Clone);
                return Task.FromResult(new BsyncLocalReplica<Note>(store, Guid.NewGuid().ToString("N")));
            }),
            CreateTransport = _ => transport,
            DeleteReplica = (account, _) => { _stores.Remove(account); return Task.CompletedTask; },
            LiveHints = true,
            Interval = TimeSpan.FromHours(1),
        });

    [TestMethod]
    public async Task DefaultDeletionRetainsNonDocumentWorkAndUnknownResources()
    {
        await using var catalog = new BsyncInMemoryOrchestrationStore();
        var deleted = false;
        var known = false;
        long pending = 2;
        await using var coordinator = new BsyncCoordinator(new()
        {
            AccountCatalog = catalog,
            AccountResources = [new("workflows", (_, _) => Task.CompletedTask, (_, _) => { deleted = true; return Task.CompletedTask; })
            { InspectPendingAsync = (_, _) => Task.FromResult(new BsyncAccountResourcePendingWork(pending, known)) }],
        });
        await using var session = Session(coordinator, new ControlledTransport());
        var opened = await coordinator.OpenAccountAsync(_alice);
        Assert.AreEqual(0, opened.PendingWork!.Pending);
        Assert.AreEqual(2, opened.PendingWork.ResourcePending);
        Assert.AreEqual(1, opened.PendingWork.UnknownResources);
        Assert.IsFalse(await coordinator.DeleteAccountAsync(_alice));
        pending = 0;
        Assert.IsFalse(await coordinator.DeleteAccountAsync(_alice));
        Assert.IsFalse(deleted);
        known = true;
        Assert.IsTrue(await coordinator.DeleteAccountAsync(_alice));
        Assert.IsTrue(deleted);
    }

    [TestMethod]
    public async Task RefusedDeletionResumesReplicationItSuspended()
    {
        await using var catalog = new BsyncInMemoryOrchestrationStore();
        await using var coordinator = new BsyncCoordinator(new() { AccountCatalog = catalog });
        var transport = new ControlledTransport();
        await using var session = Session(coordinator, transport);
        await coordinator.OpenAccountAsync(_alice, enableReplication: true);
        await (await session.GetEngineAsync(_alice.StorageKey)).WriteAsync(new Note { Id = "unsynced" });
        await transport.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var calls = Volatile.Read(ref transport.Calls);

        Assert.IsFalse(await coordinator.DeleteAccountAsync(_alice));

        Assert.IsTrue(((IBsyncCoordinatedSession)session).ReplicationEnabled); // the unsynced write can still upload
        for (var attempt = 0; attempt < 500 && Volatile.Read(ref transport.Calls) == calls; attempt++) await Task.Delay(10);
        Assert.IsTrue(Volatile.Read(ref transport.Calls) > calls);

        await coordinator.SuspendAccountAsync();
        Assert.IsFalse(await coordinator.DeleteAccountAsync(_alice));
        Assert.IsFalse(((IBsyncCoordinatedSession)session).ReplicationEnabled); // suspended by the host before: stays suspended
    }

    [TestMethod]
    public async Task SharedAccountLifetimesPreventDeletionAndExclusiveDeletionPreventsOpen()
    {
        var directory = Directory.CreateTempSubdirectory("bsync-account-lock-").FullName;
        try
        {
            var locks = new BsyncFileAccountResourceLock(directory);
            await using var catalog = new BsyncInMemoryOrchestrationStore();
            var deleting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var options = new BsyncCoordinatorOptions
            {
                AccountCatalog = catalog,
                AccountResourceLock = locks,
                AccountResources = [new("hold-deletion", (_, _) => Task.CompletedTask, async (_, _) =>
                { deleting.TrySetResult(); await finish.Task.WaitAsync(TimeSpan.FromSeconds(5)); })],
            };
            await using var first = new BsyncCoordinator(options);
            await using var second = new BsyncCoordinator(options);
            await using var one = Session(first, new ControlledTransport());
            await using var two = Session(second, new ControlledTransport());
            Assert.AreEqual(BsyncAccountOpenState.Opened, (await first.OpenAccountAsync(_alice)).State);
            Assert.AreEqual(BsyncAccountOpenState.Opened, (await second.OpenAccountAsync(_alice)).State);
            await (await two.GetEngineAsync(_alice.StorageKey)).WriteAsync(new Note { Id = "pending" });
            await Assert.ThrowsExactlyAsync<BsyncAccountResourcesInUseException>(() => first.DeleteAccountAsync(_alice, BsyncAccountDeletionPolicy.DiscardPending));
            Assert.IsNull(first.Account);
            Assert.AreEqual(1, (await second.GetPendingWorkAsync()).Pending);
            Assert.IsNull(await catalog.ReadAsync("deleting/" + _alice.StorageKey));
            await second.CloseAccountAsync();
            await first.OpenAccountAsync(_alice);
            Assert.IsFalse(await first.DeleteAccountAsync(_alice));
            Assert.IsNull(first.Account);
            await first.OpenAccountAsync(_alice);
            var removal = first.DeleteAccountAsync(_alice, BsyncAccountDeletionPolicy.DiscardPending);
            try
            {
                await deleting.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.AreEqual(BsyncAccountOpenState.InUse, (await second.OpenAccountAsync(_alice)).State);
            }
            finally { finish.TrySetResult(); }
            Assert.IsTrue(await removal);
            Assert.IsTrue(await first.DeleteAccountAsync(_alice));
            Assert.AreEqual(BsyncAccountOpenState.Opened, (await second.OpenAccountAsync(_alice)).State);
            Assert.AreEqual(0, (await second.GetPendingWorkAsync()).Pending);
        }
        finally { Directory.Delete(directory, true); }
    }

    [TestMethod]
    public async Task DeletionRechecksWritesCommittedDuringSharedToExclusiveTransition()
    {
        var directory = Directory.CreateTempSubdirectory("bsync-account-gap-").FullName;
        try
        {
            var locks = new BsyncFileAccountResourceLock(directory);
            await using var catalog = new BsyncInMemoryOrchestrationStore();
            await using var other = new BsyncCoordinator(new() { AccountResourceLock = locks, AccountCatalog = catalog });
            await using var otherSession = Session(other, new ControlledTransport());
            var injected = false;
            var hook = new HookLock(locks, async () =>
            {
                if (injected) return;
                injected = true;
                await other.OpenAccountAsync(_alice);
                await (await otherSession.GetEngineAsync(_alice.StorageKey)).WriteAsync(new Note { Id = "gap-write" });
                await other.CloseAccountAsync();
            });
            await using var coordinator = new BsyncCoordinator(new() { AccountResourceLock = hook, AccountCatalog = catalog });
            await using var session = Session(coordinator, new ControlledTransport());
            await coordinator.OpenAccountAsync(_alice);
            Assert.AreEqual(0, (await coordinator.GetPendingWorkAsync()).Pending);
            Assert.IsFalse(await coordinator.DeleteAccountAsync(_alice));
            Assert.IsNull(await catalog.ReadAsync("deleting/" + _alice.StorageKey));
            Assert.AreEqual(1, (await coordinator.OpenAccountAsync(_alice)).PendingWork!.Pending);
        }
        finally { Directory.Delete(directory, true); }
    }

    private sealed class HookLock(IBsyncAccountResourceLock inner, Func<Task> beforeExclusive) : IBsyncAccountResourceLock
    {
        public async ValueTask<IAsyncDisposable?> TryAcquireAsync(BsyncAccountScope account, bool exclusive, CancellationToken cancellationToken = default)
        {
            if (exclusive) await beforeExclusive();
            return await inner.TryAcquireAsync(account, exclusive, cancellationToken);
        }
    }

    [TestMethod]
    public async Task ColdOpenHasNoNetworkAndRetainsPendingWorkAcrossSwitches()
    {
        var transport = new ControlledTransport();
        await using var coordinator = new BsyncCoordinator();
        await using var session = Session(coordinator, transport);
        Assert.AreEqual(BsyncAccountOpenState.Opened, (await coordinator.OpenAccountAsync(_alice)).State);
        var old = await session.GetEngineAsync(_alice.StorageKey);
        await old.WriteAsync(new Note { Id = "pending" });
        Assert.AreEqual(1, (await coordinator.GetPendingWorkAsync()).Pending);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => old.SyncAsync());
        Assert.AreEqual(0, transport.Calls);
        await coordinator.OpenAccountAsync(_bob);
        Assert.AreEqual(0, (await coordinator.GetPendingWorkAsync()).Pending);
        await Assert.ThrowsAsync<OperationCanceledException>(() => old.SyncAsync());
        var reopened = await coordinator.OpenAccountAsync(_alice);
        Assert.AreEqual(1, reopened.PendingWork!.Pending);
        Assert.AreEqual(0, transport.Calls);
        await coordinator.CloseAccountAsync();
        await coordinator.CloseAccountAsync();
    }

    [TestMethod]
    public async Task SuspendCancelsAndJoinsBeforeCredentialsMayChange()
    {
        var transport = new ControlledTransport();
        await using var coordinator = new BsyncCoordinator();
        await using var session = Session(coordinator, transport);
        await coordinator.OpenAccountAsync(_alice, enableReplication: true);
        await transport.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await coordinator.SuspendAccountAsync();
        Assert.IsTrue(transport.Canceled.Task.IsCompletedSuccessfully);
        var calls = transport.Calls;
        await (await session.GetEngineAsync(_alice.StorageKey)).WriteAsync(new Note { Id = "offline" });
        session.RequestSync();
        Assert.AreEqual(calls, transport.Calls);
        Assert.AreEqual(1, (await coordinator.GetPendingWorkAsync()).Pending);
    }

    [TestMethod]
    public async Task InterruptedDeletionResumesAndDoesNotDeleteOtherAccounts()
    {
        await using var catalog = new BsyncInMemoryOrchestrationStore();
        var fails = true;
        var removed = new List<string>();
        var options = new BsyncCoordinatorOptions
        {
            AccountCatalog = catalog,
            AccountResources = [new("blobs", (_, _) => Task.CompletedTask, (account, _) =>
            {
                if (fails) throw new IOException("simulated process interruption");
                removed.Add(account.StorageKey);
                return Task.CompletedTask;
            })],
        };
        await using (var first = new BsyncCoordinator(options))
        await using (var session = Session(first, new ControlledTransport()))
        {
            await first.OpenAccountAsync(_bob);
            await (await session.GetEngineAsync(_bob.StorageKey)).WriteAsync(new Note { Id = "bob" });
            await first.OpenAccountAsync(_alice);
            await (await session.GetEngineAsync(_alice.StorageKey)).WriteAsync(new Note { Id = "alice" });
            Assert.IsFalse(await first.DeleteAccountAsync(_alice));
            Assert.IsTrue(_stores.ContainsKey(_alice.StorageKey));
            await Assert.ThrowsExactlyAsync<IOException>(() => first.DeleteAccountAsync(_alice, BsyncAccountDeletionPolicy.DiscardPending));
        }
        fails = false;
        await using var second = new BsyncCoordinator(options);
        await using var reopened = Session(second, new ControlledTransport());
        Assert.AreEqual(BsyncAccountOpenState.Stopped, (await second.OpenAccountAsync(_alice)).State);
        Assert.IsTrue(await second.DeleteAccountAsync(_alice));
        Assert.ContainsSingle(removed);
        Assert.IsFalse(_stores.ContainsKey(_alice.StorageKey));
        Assert.AreEqual("bob", Assert.ContainsSingle(await _stores[_bob.StorageKey].QueryAsync()).Id);
        Assert.AreEqual(BsyncAccountOpenState.Opened, (await second.OpenAccountAsync(_alice)).State);
        Assert.AreEqual(0, (await second.GetPendingWorkAsync()).Pending);
    }

    [TestMethod]
    public async Task LockedKeyReturnsUnknownPendingCountWithoutDeletingAnything()
    {
        await using var coordinator = new BsyncCoordinator();
        await using var session = Session(coordinator, new ControlledTransport(), (_, _) => throw new BsyncReplicaKeyUnavailableException(locked: true));
        var result = await coordinator.OpenAccountAsync(_alice);
        Assert.AreEqual(BsyncAccountOpenState.Locked, result.State);
        Assert.IsNull(result.PendingWork);
        Assert.IsNull(coordinator.Account);
    }

    [TestMethod]
    public async Task MissingCredentialsPreserveLocalWritesAndOfflineOpenNeverRenews()
    {
        var available = false; var checks = 0;
        var transport = new ControlledTransport();
        await using var coordinator = new BsyncCoordinator(new()
        {
            CheckNetworkCredentialsAsync = (account, _) =>
            { Assert.AreEqual(_alice, account); checks++; return Task.FromResult(available); },
        });
        await using var session = Session(coordinator, transport);
        Assert.AreEqual(BsyncAccountOpenState.Opened, (await coordinator.OpenAccountAsync(_alice)).State);
        Assert.AreEqual(0, checks);
        await (await session.GetEngineAsync(_alice.StorageKey)).WriteAsync(new Note { Id = "local" });
        var result = await coordinator.OpenAccountAsync(_alice, enableReplication: true);
        Assert.AreEqual(BsyncAccountOpenState.CredentialsRequired, result.State);
        Assert.AreEqual(1, result.PendingWork!.Pending);
        Assert.AreEqual(_alice, coordinator.Account);
        Assert.AreEqual(0, transport.Calls);
        await Assert.ThrowsExactlyAsync<BsyncAccountCredentialsUnavailableException>(() => coordinator.ResumeAccountAsync());
        Assert.AreEqual(1, (await coordinator.GetPendingWorkAsync()).Pending);
        available = true;
        await coordinator.ResumeAccountAsync();
        await transport.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await coordinator.SuspendAccountAsync();
    }

    [TestMethod]
    public async Task DeferredMigrationDoesNotOpenReplacementStorage()
    {
        await using var coordinator = new BsyncCoordinator();
        await using var session = Session(coordinator, new ControlledTransport(), (_, _) => throw new BsyncReplicaMigrationPendingException());
        var result = await coordinator.OpenAccountAsync(_alice);
        Assert.AreEqual(BsyncAccountOpenState.Migrating, result.State);
        Assert.IsNull(result.PendingWork);
        Assert.IsNull(coordinator.Account);
        Assert.IsEmpty(_stores);
    }

    [TestMethod]
    public async Task PendingWorkIsCountedInTheDeletedAccountsReplicaOnly()
    {
        await using var catalog = new BsyncInMemoryOrchestrationStore();
        await using var coordinator = new BsyncCoordinator(new() { AccountCatalog = catalog });
        await using var session = Session(coordinator, new ControlledTransport());
        await coordinator.OpenAccountAsync(_alice);
        await (await session.GetEngineAsync(_alice.StorageKey)).WriteAsync(new Note { Id = "unsynced" });

        // The session switched to another account outside the coordinator: its counts are not Alice's.
        await session.GetEngineAsync(_bob.StorageKey);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => coordinator.GetPendingWorkAsync());
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => coordinator.DeleteAccountAsync(_alice));
        Assert.IsNull(await catalog.ReadAsync("deleting/" + _alice.StorageKey));
        Assert.HasCount(1, await _stores[_alice.StorageKey].QueryAsync());

        // No replica open: Alice's own replica is read, so her unsynced write still refuses the deletion.
        await session.StopAsync();
        Assert.AreEqual(1, (await coordinator.GetPendingWorkAsync()).Pending);
        Assert.IsFalse(await coordinator.DeleteAccountAsync(_alice));
        Assert.HasCount(1, await _stores[_alice.StorageKey].QueryAsync());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RetriedDeletionLeavesAnotherOpenAccountOpen(bool resourceLock)
    {
        var directory = Directory.CreateTempSubdirectory("bsync-account-retry-").FullName;
        try
        {
            await using var catalog = new BsyncInMemoryOrchestrationStore();
            var fails = true;
            await using var coordinator = new BsyncCoordinator(new()
            {
                AccountCatalog = catalog,
                AccountResourceLock = resourceLock ? new BsyncFileAccountResourceLock(directory) : null,
                AccountResources = [new("blobs", (_, _) => Task.CompletedTask, (_, _) => fails ? throw new IOException("simulated interruption") : Task.CompletedTask)],
            });
            await using var session = Session(coordinator, new ControlledTransport());
            await coordinator.OpenAccountAsync(_alice);
            await Assert.ThrowsExactlyAsync<IOException>(() => coordinator.DeleteAccountAsync(_alice, BsyncAccountDeletionPolicy.DiscardPending));
            Assert.AreEqual(BsyncAccountOpenState.Opened, (await coordinator.OpenAccountAsync(_bob)).State);
            await (await session.GetEngineAsync(_bob.StorageKey)).WriteAsync(new Note { Id = "bob" });

            fails = false;
            Assert.IsTrue(await coordinator.DeleteAccountAsync(_alice));

            Assert.AreEqual(_bob, coordinator.Account);
            Assert.AreEqual(_bob.StorageKey, session.Account);
            Assert.AreEqual(1, (await coordinator.GetPendingWorkAsync()).Pending);
            Assert.IsFalse(_stores.ContainsKey(_alice.StorageKey));
        }
        finally { Directory.Delete(directory, true); }
    }

    private sealed class ControlledTransport : IBsyncTransport<Note>
    {
        public int Calls;
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Canceled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Calls);
            Started.TrySetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); }
            catch (OperationCanceledException) { Canceled.TrySetResult(); throw; }
            throw new InvalidOperationException();
        }
        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) => throw new InvalidOperationException();
        public async IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Calls);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            yield break;
        }
    }
}
