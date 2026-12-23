using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Blazor;

/// <summary>Task C4: awaitable sync goals on top of the background loop.</summary>
[TestClass]
public sealed class SyncGoalTests
{
    /// <summary>A transport whose pushes can be held at a gate and that records concurrency.</summary>
    private sealed class GatedTransport(IBsyncTransport<Note> inner) : IBsyncTransport<Note>
    {
        private int _active;

        public TaskCompletionSource? PushGate { get; set; }

        public Exception? Failure { get; set; }

        public int Pushes;

        public int MaxConcurrent;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            Failure is { } failure ? throw failure : inner.PullAsync(request, cancellationToken);

        public async Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default)
        {
            var now = Interlocked.Increment(ref _active);
            InterlockedMax(ref MaxConcurrent, now);
            try
            {
                Interlocked.Increment(ref Pushes);
                if (Failure is { } failure)
                {
                    throw failure;
                }

                var result = await inner.PushAsync(request, cancellationToken);
                if (PushGate is { } gate)
                {
                    await gate.Task.WaitAsync(cancellationToken); // the server committed; the response is delayed
                }

                return result;
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => inner.StreamAsync(since, cancellationToken);

        private static void InterlockedMax(ref int target, int value)
        {
            int current;
            while (value > (current = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, current) != current)
            {
            }
        }
    }

    private sealed class Setup : IAsyncDisposable
    {
        public Setup()
        {
            Server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
            Session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
            {
                Cloner = NoteJson.Clone,
                OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(Stores.GetOrAdd(account, _ => new BsyncInMemoryLocalStore<Note>(NoteJson.Clone)), $"node-{account}")),
                CreateTransport = account => Transports.GetOrAdd(account, _ => new GatedTransport(new ServerRefTransport(Server))),
                Interval = TimeSpan.FromMinutes(10),
                MinBackoff = TimeSpan.FromMilliseconds(50),
                MaxBackoff = TimeSpan.FromMilliseconds(200),
            });
            Notes = new BsyncLocalSyncCollection<Note>(Session, _ => Task.FromResult(Account));
        }

        public InMemorySyncServerRef Server { get; }

        public System.Collections.Concurrent.ConcurrentDictionary<string, BsyncInMemoryLocalStore<Note>> Stores { get; } = new();

        public System.Collections.Concurrent.ConcurrentDictionary<string, GatedTransport> Transports { get; } = new();

        public BsyncSession<Note> Session { get; }

        public BsyncLocalSyncCollection<Note> Notes { get; }

        public string Account { get; set; } = "alice";

        public GatedTransport Transport => Transports[Account];

        public ValueTask DisposeAsync() => Session.DisposeAsync();
    }

    private static async Task WaitUntil(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.IsTrue(DateTime.UtcNow < deadline, $"Timed out waiting for: {what}");
            await Task.Delay(10);
        }
    }

    [TestMethod(DisplayName = "C4 T10: compatible waits share runs; replication stays single-flight; the Complete profile reports progress")]
    public async Task CompatibleWaitsCoalesce()
    {
        await using var setup = new Setup();
        await setup.Notes.QueryAsync();
        for (var i = 0; i < 5; i++)
        {
            await setup.Notes.SaveAsync(new Note { Id = $"n{i}" });
        }

        var reports = new List<BsyncProgress>();
        var waits = await Task.WhenAll(
            setup.Notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10), new SynchronousProgress(reports)),
            setup.Notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10)),
            setup.Notes.SyncAsync(BsyncGoal.Background, TimeSpan.FromSeconds(10)));

        AssertEx.All(waits, w => Assert.IsTrue(w.Reached));
        Assert.AreEqual(1, setup.Transport.MaxConcurrent);
        Assert.IsNotEmpty(reports);
        Assert.AreEqual(0, waits[0].Pending);
        Assert.AreEqual(5, setup.Server.Server.Snapshot().Count);
    }

    [TestMethod(DisplayName = "C4 I02: a wait for revision N is never completed by the acceptance of an older revision")]
    public async Task OlderAcknowledgementDoesNotComplete()
    {
        await using var setup = new Setup();
        await setup.Notes.QueryAsync();
        var engine = await setup.Session.GetEngineAsync("alice");
        setup.Transport.PushGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = await engine.WriteAsync(new Note { Id = "doc", Title = "v1" });
        setup.Session.RequestSync();
        await WaitUntil(() => setup.Server.Server.GetVersion("doc") is not null, "revision 1 committed on the server, response held");
        var second = await engine.WriteAsync(new Note { Id = "doc", Title = "v2" });
        var wait = setup.Notes.SyncAsync(BsyncGoal.Accepted("doc", second.LocalRevision), TimeSpan.FromSeconds(10));

        setup.Transport.PushGate.SetResult(); // revision 1 is acknowledged
        await WaitUntil(() => engine.GetAsync("doc").Result!.Pending is not { } pending || pending.Revision == second.LocalRevision, "revision 1 acknowledged");
        var completedEarly = wait.IsCompletedSuccessfully && (await wait).Reached && setup.Server.Get("doc").Title != "v2";
        setup.Transport.PushGate = null;
        var result = await wait;

        Assert.AreEqual(1, first.LocalRevision);
        Assert.IsFalse(completedEarly);
        Assert.IsTrue(result.Reached);
        Assert.AreEqual("v2", setup.Server.Get("doc").Title);
    }

    private static BsyncSessionOptions<Note> Options(InMemorySyncServerRef server, IBsyncTransport<Note>? transport = null) => new()
    {
        Cloner = NoteJson.Clone,
        OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "a")),
        CreateTransport = _ => transport ?? new ServerRefTransport(server),
        Interval = TimeSpan.FromMinutes(10),
    };

    [TestMethod(DisplayName = "C4: reverting an unsent create is not its acceptance")]
    public async Task RevertedUnsentCreateIsNotAccepted()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        await using var session = new BsyncSession<Note>(Options(server) with { StartReplication = false });
        var engine = await session.GetEngineAsync("alice");
        var receipt = await engine.WriteAsync(new Note { Id = "gone" });
        await engine.RevertAsync("gone");

        var result = await session.SyncAsync("alice", BsyncGoal.Accepted("gone", receipt.LocalRevision), TimeSpan.FromMilliseconds(250));

        Assert.IsEmpty(server.Server.Snapshot());
        Assert.IsFalse(result.Reached, "No request ever reached the authority.");
        Assert.AreSequenceEqual([new BsyncDocumentRevision("gone", receipt.LocalRevision)], result.Unaccepted);
    }

    // A session that does not replicate, over a store another engine syncs: the goal is evaluated on what that engine did.
    private static BsyncSessionOptions<Note> Evaluating(InMemorySyncServerRef server, IBsyncLocalStore<Note> store) => Options(server) with
    {
        StartReplication = false,
        OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, "a")),
    };

    [TestMethod(DisplayName = "C4: reverting an edit of a document the server confirmed is not the edit's acceptance")]
    public async Task RevertedEditOfAConfirmedDocumentIsNotAccepted()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        var device = new TestReplica(server, "a", store: store);
        await using var session = new BsyncSession<Note>(Evaluating(server, store));
        var created = await device.Engine.WriteAsync(new Note { Id = "doc", Title = "confirmed" });
        await device.Engine.SyncAsync();
        var edit = await device.Engine.WriteAsync(new Note { Id = "doc", Title = "offline edit" });
        await device.Engine.RevertAsync("doc");
        Assert.IsFalse((await device.RecordAsync("doc")).IsDirty);

        var reverted = await session.SyncAsync("alice", BsyncGoal.Accepted("doc", edit.LocalRevision), TimeSpan.FromMilliseconds(250));
        var first = await session.SyncAsync("alice", BsyncGoal.Accepted("doc", created.LocalRevision), TimeSpan.FromMilliseconds(250));

        Assert.AreEqual("confirmed", server.Get("doc").Title);
        Assert.IsFalse(reverted.Reached, "The server never received the reverted edit.");
        Assert.AreSequenceEqual([new BsyncDocumentRevision("doc", edit.LocalRevision)], reverted.Unaccepted);
        Assert.IsTrue(first.Reached, "The server accepted the first revision.");
        Assert.AreEqual(created.LocalRevision, (await device.RecordAsync("doc")).ConfirmedRevision);
    }

    [TestMethod(DisplayName = "C4: an edit settled with the server's state after a conflict is not accepted; a later accepted edit is")]
    public async Task EditSettledWithTheServerStateIsNotAccepted()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        var other = new TestReplica(server, "other");
        await other.Engine.WriteAsync(new Note { Id = "doc", Title = "v1" });
        await other.Engine.SyncAsync();
        var store = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);
        var device = new TestReplica(server, "a", new BsyncServerWinsConflictHandler<Note>(), store: store);
        await using var session = new BsyncSession<Note>(Evaluating(server, store));
        await device.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "doc", Title = "theirs" });
        await other.Engine.SyncAsync();
        var lost = await device.Engine.WriteAsync(new Note { Id = "doc", Title = "mine" });
        await device.Engine.PushAsync(); // conflict: the server's state wins
        Assert.IsFalse((await device.RecordAsync("doc")).IsDirty);

        var settled = await session.SyncAsync("alice", BsyncGoal.Accepted("doc", lost.LocalRevision), TimeSpan.FromMilliseconds(250));
        Assert.IsFalse(settled.Reached, "The server kept its own state, not the edit.");

        var next = await device.Engine.WriteAsync(new Note { Id = "doc", Title = "again" });
        await device.Engine.SyncAsync();
        var accepted = await session.SyncAsync("alice", BsyncGoal.Accepted("doc", lost.LocalRevision), TimeSpan.FromMilliseconds(250));
        Assert.IsTrue(accepted.Reached, "A later revision was accepted.");
        Assert.AreEqual(next.LocalRevision, (await device.RecordAsync("doc")).ConfirmedRevision);
    }

    [TestMethod(DisplayName = "C4: a wait for the server's state completes after a full pull while an upload is held back")]
    public async Task CaughtUpWhileAnUploadIsHeld()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        var transport = new FaultyTransport<Note>(new ServerRefTransport(server));
        await using var session = new BsyncSession<Note>(Options(server, transport) with
        {
            EngineOptions = new BsyncOptions<Note> { ReadyToPush = (_, _) => ValueTask.FromResult(false) },
            MinBackoff = TimeSpan.FromMilliseconds(20),
            MaxBackoff = TimeSpan.FromMilliseconds(50),
        });
        var engine = await session.GetEngineAsync("alice");
        await engine.WriteAsync(new Note { Id = "held" });

        var background = await session.SyncAsync("alice", BsyncGoal.Background, TimeSpan.FromSeconds(10));
        Assert.IsTrue(background.Reached, "A deferred upload prevented the completed pull from counting.");
        Assert.IsTrue(background.CaughtUp);
        Assert.AreEqual(1, background.Pending);
        Assert.IsGreaterThanOrEqualTo(1, transport.PullCalls);

        // The upload itself is still awaited by a goal that needs it.
        var complete = await session.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromMilliseconds(300));
        Assert.IsFalse(complete.Reached);
        Assert.IsTrue(complete.CaughtUp);
        Assert.AreEqual(1, complete.Pending);
        Assert.IsEmpty(server.Server.Snapshot());
    }

    [TestMethod(DisplayName = "C4: a wait for the server's state completes after a full pull even when every upload that follows fails")]
    public async Task CaughtUpWhileUploadsFail()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        var other = new TestReplica(server, "other", physicalClock: BsyncSystemPhysicalClock.Instance);
        await other.Engine.WriteAsync(new Note { Id = "theirs" });
        await other.Engine.SyncAsync();
        var transport = new FaultyTransport<Note>(new ServerRefTransport(server))
        {
            BeforePush = _ => throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "uploads fail", isTransient: true),
        };
        await using var session = new BsyncSession<Note>(Options(server, transport) with
        {
            MinBackoff = TimeSpan.FromMilliseconds(20),
            MaxBackoff = TimeSpan.FromMilliseconds(50),
        });
        var engine = await session.GetEngineAsync("alice");
        await engine.WriteAsync(new Note { Id = "unsent" });

        var background = await session.SyncAsync("alice", BsyncGoal.Background, TimeSpan.FromSeconds(5));

        Assert.IsTrue(background.Reached, "A failing upload kept the wait for the server's state waiting.");
        Assert.IsTrue(background.CaughtUp);
        Assert.AreEqual(1, background.Pending);
        Assert.IsNotNull(await engine.GetAsync("theirs"));
        Assert.IsNull(server.Server.GetVersion("unsent"));
    }

    [TestMethod(DisplayName = "C4 I01 I15: budget expiry returns an unreached result; cancelling a wait keeps the local write")]
    public async Task BudgetAndCancellation()
    {
        await using var setup = new Setup();
        await setup.Notes.QueryAsync();
        setup.Transport.Failure = new BsyncTransportException(BsyncErrorCodes.Unavailable, "offline", isTransient: true);
        await setup.Notes.SaveAsync(new Note { Id = "offline" });

        var expired = await setup.Notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromMilliseconds(200));
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAsync<OperationCanceledException>(() => setup.Notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10), cancellationToken: cancel.Token));

        Assert.IsFalse(expired.Reached);
        Assert.AreEqual(1, expired.Pending);
        Assert.IsNotNull(await setup.Notes.GetAsync("offline")); // nothing undone
        Assert.AreEqual(BsyncItemState.Pending, (await setup.Notes.GetItemStatusAsync("offline"))!.State);

        setup.Transport.Failure = null;
        Assert.IsTrue((await setup.Notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
    }

    [TestMethod(DisplayName = "C4 I07 I15: switching account ends the old account's wait unreached, and its in-flight sync cannot write the new account's status")]
    public async Task AccountSwitchEndsWait()
    {
        await using var setup = new Setup();
        await setup.Notes.QueryAsync();
        setup.Transport.PushGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var alicesTransport = setup.Transport;
        await setup.Notes.SaveAsync(new Note { Id = "alice-note" });
        var wait = setup.Notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10));
        await WaitUntil(() => setup.Server.Server.GetVersion("alice-note") is not null, "alice's push in flight");

        setup.Account = "bob";
        await setup.Notes.QueryAsync(); // opens bob's replica, closing alice's
        alicesTransport.PushGate.SetResult();
        var result = await wait;
        await Task.Delay(100);

        Assert.IsFalse(result.Reached);
        Assert.AreEqual("bob", setup.Session.Account);
        Assert.AreEqual(0, setup.Notes.Status.Pending); // bob has nothing pending; alice's late callback did not leak into his status
    }

    [TestMethod(DisplayName = "C4 I08: the one-shot helper stops at its time budget with resumable work and finishes on the next call")]
    public async Task OneShotHelper()
    {
        var server = InMemorySyncServerRef.Create();
        var source = new TestReplica(server, "source");
        for (var i = 0; i < 50; i++)
        {
            await source.Engine.WriteAsync(new Note { Id = $"n{i:00}" });
        }

        await source.Engine.SyncAsync();
        var slow = new TestReplica(server, "slow", options: new BsyncOptions<Note> { PullBatchSize = 5, MaxPullPages = 1 }, transport: inner => new DelayedPulls(inner));

        // Establish committed progress independently of thread scheduling during the short budget.
        await slow.Engine.SyncAsync();
        var committed = (await slow.Engine.QueryAsync()).Count;
        Assert.AreEqual(5, committed);
        var first = await slow.Engine.SyncForAsync(TimeSpan.FromMilliseconds(150));
        var pulledSoFar = (await slow.Engine.QueryAsync()).Count;
        var rest = await slow.Engine.SyncForAsync(TimeSpan.FromSeconds(30));

        Assert.IsTrue(first.HasRemainingWork);
        Assert.IsInRange(committed, 49, pulledSoFar); // even zero new pages must retain committed progress
        Assert.IsFalse(rest.HasRemainingWork);
        Assert.AreEqual(50, (await slow.Engine.QueryAsync()).Count);
    }

    private sealed class DelayedPulls(IBsyncTransport<Note> inner) : IBsyncTransport<Note>
    {
        public async Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            await Task.Delay(40, cancellationToken);
            return await inner.PullAsync(request, cancellationToken);
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) => inner.PushAsync(request, cancellationToken);

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => inner.StreamAsync(since, cancellationToken);
    }

    private sealed class SynchronousProgress(List<BsyncProgress> reports) : IProgress<BsyncProgress>
    {
        public void Report(BsyncProgress value)
        {
            lock (reports)
            {
                reports.Add(value);
            }
        }
    }
}
