using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Plan item E1: sessions sharing a replica (browser tabs) announce committed changes to each other, a follower refreshes
/// only for real changes, and a follower's write makes the lease holder sync at once.
/// </summary>
[TestClass]
public sealed class SessionPeerChannelTests
{
    private readonly InMemorySyncServerRef _server = InMemorySyncServerRef.Create();
    private readonly BsyncInMemoryLocalStore<Note> _store = new(NoteJson.Clone);
    private readonly Hub _hub = new();
    private readonly List<BsyncSession<Note>> _sessions = [];
    private int _leased;

    [TestInitialize]

    public Task InitializeAsync() => Task.CompletedTask;

    [TestCleanup]

    public async Task DisposeAsync()
    {
        foreach (var session in _sessions)
        {
            await session.DisposeAsync();
        }
    }

    /// <summary>An in-process stand-in for a BroadcastChannel: delivers to every member except the sender.</summary>
    private sealed class Hub
    {
        private readonly List<Member> _members = [];

        public Member Join()
        {
            var member = new Member(this);
            lock (_members)
            {
                _members.Add(member);
            }

            return member;
        }

        public void Send(Member sender, BsyncPeerMessage message)
        {
            Member[] others;
            lock (_members)
            {
                others = [.. _members.Where(m => m != sender)];
            }

            foreach (var other in others)
            {
                ThreadPool.QueueUserWorkItem(_ => other.Deliver(message));
            }
        }

        public void Leave(Member member)
        {
            lock (_members)
            {
                _members.Remove(member);
            }
        }
    }

    private sealed class Member(Hub hub) : IBsyncPeerChannel
    {
        public event Action<BsyncPeerMessage>? Received;

        public void Post(BsyncPeerMessage message) => hub.Send(this, message);

        public void Deliver(BsyncPeerMessage message) => Received?.Invoke(message);

        public ValueTask DisposeAsync()
        {
            hub.Leave(this);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Lease(Action release) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            release();
            return ValueTask.CompletedTask;
        }
    }

    private BsyncSession<Note> Session(TimeSpan followerRefresh, bool peers = true, Func<IBsyncTransport<Note>, IBsyncTransport<Note>>? transport = null)
    {
        var session = new BsyncSession<Note>(new()
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(_store, "node")),
            CreateTransport = _ => transport is null ? new BsyncInProcessTransport<Note>(_server.Server) : transport(new BsyncInProcessTransport<Note>(_server.Server)),
            Cloner = NoteJson.Clone,
            AcquireLease = (_, _) => Task.FromResult<IAsyncDisposable?>(
                Interlocked.CompareExchange(ref _leased, 1, 0) == 0 ? new Lease(() => Volatile.Write(ref _leased, 0)) : null),
            Interval = TimeSpan.FromHours(1),
            FollowerRefresh = followerRefresh,
            OpenPeerChannel = peers ? (_, _) => Task.FromResult<IBsyncPeerChannel?>(_hub.Join()) : null,
        });
        _sessions.Add(session);
        return session;
    }

    private static async Task<BsyncEngine<Note>> StartAsync(BsyncSession<Note> session, BsyncState state)
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Changed += () =>
        {
            if (session.Status.State == state)
            {
                reached.TrySetResult();
            }
        };
        var engine = await session.GetEngineAsync("account");
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        return engine;
    }

    /// <summary>A channel whose messages the test delivers synchronously.</summary>
    private sealed class Direct : IBsyncPeerChannel
    {
        public event Action<BsyncPeerMessage>? Received;

        public void Deliver(BsyncPeerMessage message) => Received?.Invoke(message);

        public void Post(BsyncPeerMessage message)
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [TestMethod(DisplayName = "E1: the lease holder keeps a bounded number of followers' wait tokens, however many waits asked without a run answering them")]
    public async Task FollowerWaitTokensAreBounded()
    {
        var channel = new Direct();
        var session = new BsyncSession<Note>(new()
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(_store, "node")),
            CreateTransport = _ => new BsyncInProcessTransport<Note>(_server.Server),
            Cloner = NoteJson.Clone,
            StartReplication = false, // no run answers the waits
            OpenPeerChannel = (_, _) => Task.FromResult<IBsyncPeerChannel?>(channel),
        });
        _sessions.Add(session);
        await session.GetEngineAsync("account");

        for (var wait = 0; wait < 3 * BsyncSession<Note>.MaxPeerTokens; wait++)
        {
            channel.Deliver(new BsyncPeerMessage(BsyncPeerSignal.SyncRequested, [$"wait-{wait}"]));
        }

        channel.Deliver(new BsyncPeerMessage(BsyncPeerSignal.SyncRequested, [.. Enumerable.Range(0, 2 * BsyncSession<Note>.MaxPeerTokens).Select(i => $"burst-{i}")]));

        Assert.IsGreaterThan(0, session.PeerTokenCount);
        Assert.IsLessThanOrEqualTo(BsyncSession<Note>.MaxPeerTokens, session.PeerTokenCount);
    }

    [TestMethod(DisplayName = "E1: a change committed by the lease holder reaches a follower at once, without its refresh tick")]
    public async Task FollowerHearsChanges()
    {
        var leader = await StartAsync(Session(TimeSpan.FromHours(1)), BsyncState.Synced);
        var follower = Session(TimeSpan.FromHours(1));
        await StartAsync(follower, BsyncState.Follower);
        var heard = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        follower.Changed += () => heard.TrySetResult();

        await leader.WriteAsync(new Note { Id = "n1", Title = "from the leader" });

        await heard.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [TestMethod(DisplayName = "E1: with a peer channel, an idle follower's refresh ticks raise no Changed events")]
    public async Task IdleFollowerIsQuiet()
    {
        await StartAsync(Session(TimeSpan.FromHours(1)), BsyncState.Synced);
        var follower = Session(TimeSpan.FromMilliseconds(20));
        await StartAsync(follower, BsyncState.Follower);
        await Task.Delay(100);
        var events = 0;
        follower.Changed += () => Interlocked.Increment(ref events);

        await Task.Delay(400);

        Assert.AreEqual(0, Volatile.Read(ref events));
    }

    [TestMethod(DisplayName = "E1: when a follower is shown while the lease holder is hidden, the lease moves to the shown session")]
    public async Task LeaseMovesToTheVisibleSession()
    {
        var hidden = Session(TimeSpan.FromSeconds(5));
        await StartAsync(hidden, BsyncState.Synced);
        var shown = Session(TimeSpan.FromSeconds(5));
        await StartAsync(shown, BsyncState.Follower);

        hidden.ReportVisibility(false);
        shown.ReportVisibility(true);

        for (var attempt = 0; attempt < 250 && !(shown.Status.State != BsyncState.Follower && hidden.Status.State == BsyncState.Follower); attempt++)
        {
            await Task.Delay(20);
        }

        Assert.AreNotEqual(BsyncState.Follower, shown.Status.State);
        Assert.AreEqual(BsyncState.Follower, hidden.Status.State); // and it does not take the lease back while hidden
        await Task.Delay(300);
        Assert.AreEqual(BsyncState.Follower, hidden.Status.State);
    }

    [TestMethod(DisplayName = "E1: a shown lease holder keeps the lease when another session is shown")]
    public async Task ShownLeaseHolderKeepsTheLease()
    {
        var first = Session(TimeSpan.FromSeconds(5));
        await StartAsync(first, BsyncState.Synced);
        var second = Session(TimeSpan.FromSeconds(5));
        await StartAsync(second, BsyncState.Follower);

        second.ReportVisibility(true);
        await Task.Delay(300);

        Assert.AreEqual(BsyncState.Follower, second.Status.State);
        Assert.AreNotEqual(BsyncState.Follower, first.Status.State);
    }

    [TestMethod(DisplayName = "E1: a follower's local write makes the lease holder push at once, not at its next interval")]
    public async Task FollowerWriteIsPushedPromptly()
    {
        await StartAsync(Session(TimeSpan.FromHours(1)), BsyncState.Synced);
        var follower = Session(TimeSpan.FromHours(1));
        var engine = await StartAsync(follower, BsyncState.Follower);

        await engine.WriteAsync(new Note { Id = "f1", Title = "from a follower" });
        await follower.NotifyLocalWriteAsync();

        for (var attempt = 0; attempt < 250 && _server.Server.GetVersion("f1") is null; attempt++)
        {
            await Task.Delay(20);
        }

        Assert.IsNotNull(_server.Server.GetVersion("f1"));
    }

    [TestMethod(DisplayName = "E1: a follower's goal wait (the sign-out recipe) completes once the lease holder uploaded and caught up")]
    public async Task FollowerGoalWaitCompletes()
    {
        await StartAsync(Session(TimeSpan.FromHours(1)), BsyncState.Synced);
        var follower = Session(TimeSpan.FromHours(1));
        var engine = await StartAsync(follower, BsyncState.Follower);
        await engine.WriteAsync(new Note { Id = "f2", Title = "before signing out" });

        var result = await follower.SyncAsync("account", BsyncGoal.Complete, TimeSpan.FromSeconds(10));

        Assert.IsTrue(result.Reached);
        Assert.IsTrue(result.CaughtUp);
        Assert.AreEqual(0, result.Pending);
        Assert.IsNotNull(_server.Server.GetVersion("f2"));
    }

    [TestMethod(DisplayName = "E1: a follower's status stops showing a change as pending once the lease holder uploaded it, not at its next refresh")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task FollowerStatusFollowsTheUpload(bool wait)
    {
        await StartAsync(Session(TimeSpan.FromHours(1)), BsyncState.Synced);
        var follower = Session(TimeSpan.FromHours(1));
        await StartAsync(follower, BsyncState.Follower);
        await new BsyncLocalSyncCollection<Note>(follower, _ => Task.FromResult("account")).SaveAsync(new Note { Id = "f5", Title = "uploaded by the holder" });

        if (wait)
        {
            Assert.IsTrue((await follower.SyncAsync("account", BsyncGoal.Complete, TimeSpan.FromSeconds(10))).Reached);
        }
        else
        {
            for (var attempt = 0; attempt < 250 && (_server.Server.GetVersion("f5") is null || follower.Status.Pending != 0); attempt++)
            {
                await Task.Delay(20);
            }
        }

        Assert.IsNotNull(_server.Server.GetVersion("f5"));
        Assert.AreEqual(0, follower.Status.Pending);
        Assert.AreEqual(BsyncState.Follower, follower.Status.State);
    }

    [TestMethod(DisplayName = "E1 C4: a follower's wait for the server's state completes once the lease holder caught up, although its uploads fail")]
    public async Task FollowerCaughtUpWhileUploadsFail()
    {
        await StartAsync(Session(TimeSpan.FromHours(1), transport: inner => new FaultyTransport<Note>(inner)
        {
            BeforePush = _ => throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "uploads fail", isTransient: true),
        }), BsyncState.Synced);
        var follower = Session(TimeSpan.FromHours(1));
        var engine = await StartAsync(follower, BsyncState.Follower);
        await engine.WriteAsync(new Note { Id = "f4", Title = "cannot upload" });

        var result = await follower.SyncAsync("account", BsyncGoal.Background, TimeSpan.FromSeconds(5));

        Assert.IsTrue(result.Reached, "The lease holder never answered the follower's wait because its upload failed.");
        Assert.IsTrue(result.CaughtUp);
        Assert.AreEqual(1, result.Pending);
        Assert.IsNull(_server.Server.GetVersion("f4"));
    }

    [TestMethod(DisplayName = "E1: a follower's wait for an accepted revision wakes on the lease holder's announcement")]
    public async Task FollowerAcceptanceWaitCompletes()
    {
        await StartAsync(Session(TimeSpan.FromHours(1)), BsyncState.Synced);
        var follower = Session(TimeSpan.FromHours(1));
        var engine = await StartAsync(follower, BsyncState.Follower);
        var receipt = await engine.WriteAsync(new Note { Id = "f3", Title = "accepted" });

        var result = await follower.SyncAsync("account", BsyncGoal.Accepted("f3", receipt.LocalRevision), TimeSpan.FromSeconds(10));

        Assert.IsTrue(result.Reached);
    }
}
