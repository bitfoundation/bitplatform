using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Task F1: a pending document can be held back until something it names (an attachment's bytes) is on the server.</summary>
[TestClass]
public sealed class ReadyToPushTests
{
    [TestMethod(DisplayName = "F1 I01 I08: a held document stays pending and counts as deferred; the others upload; it uploads once ready")]
    public async Task HeldDocumentWaits()
    {
        var server = InMemorySyncServerRef.Create();
        var ready = new HashSet<string>(StringComparer.Ordinal) { "plain" };
        var replica = new TestReplica(server, "a", options: new BsyncOptions<Note> { ReadyToPush = (note, _) => ValueTask.FromResult(ready.Contains(note.Id)) });
        await replica.Engine.WriteAsync(new Note { Id = "plain" });
        await replica.Engine.WriteAsync(new Note { Id = "with-attachment" });

        var first = await replica.Engine.SyncAsync();

        Assert.AreEqual((1, 1, false), (first.Pushed, first.Deferred, first.IsComplete));
        Assert.IsNull(server.Server.GetVersion("with-attachment"));
        Assert.IsTrue((await replica.RecordAsync("with-attachment")).IsDirty);

        ready.Add("with-attachment");
        var second = await replica.Engine.SyncAsync();

        Assert.AreEqual((1, 0, true), (second.Pushed, second.Deferred, second.IsComplete));
        Assert.IsNotNull(server.Server.GetVersion("with-attachment"));
    }

    [TestMethod(DisplayName = "F1 I19: a held member holds its whole dependency group")]
    public async Task HeldMemberHoldsGroup()
    {
        var server = InMemorySyncServerRef.Create();
        var held = true;
        var replica = new TestReplica(server, "a", options: new BsyncOptions<Note> { ReadyToPush = (note, _) => ValueTask.FromResult(!(held && note.Id == "line")) });
        await replica.Engine.SyncAsync(); // learns the server's features (groups)
        await replica.Engine.WriteGroupAsync([new Note { Id = "order" }, new Note { Id = "line" }]);
        await replica.Engine.WriteAsync(new Note { Id = "other" });

        var first = await replica.Engine.SyncAsync();

        Assert.IsNull(server.Server.GetVersion("order"));
        Assert.IsNull(server.Server.GetVersion("line"));
        Assert.IsNotNull(server.Server.GetVersion("other"));
        Assert.AreEqual(2, first.Deferred);

        held = false;
        await replica.Engine.SyncAsync();

        Assert.IsNotNull(server.Server.GetVersion("order"));
        Assert.IsNotNull(server.Server.GetVersion("line"));
    }

    [TestMethod(DisplayName = "F1 I08: SyncForAsync waits between runs that only defer work, and returns when the next try would come after its budget")]
    public async Task SyncForBacksOffWhileHeld()
    {
        var server = InMemorySyncServerRef.Create();
        var time = new FakeTimeProvider();
        var replica = new TestReplica(server, "a", options: new BsyncOptions<Note> { TimeProvider = time, ReadyToPush = (_, _) => ValueTask.FromResult(false) });
        await replica.Engine.WriteAsync(new Note { Id = "held" });

        // The first wait is at least half a second: a smaller budget ends after one run instead of spinning through it.
        var brief = await replica.Engine.SyncForAsync(TimeSpan.FromMilliseconds(400), maxRuns: 50);
        Assert.AreEqual((true, 1), (brief.HasRemainingWork, replica.Transport.PullCalls));

        var running = replica.Engine.SyncForAsync(TimeSpan.FromMinutes(1), maxRuns: 50);
        await Task.Delay(100);
        Assert.IsFalse(running.IsCompleted);
        Assert.AreEqual(2, replica.Transport.PullCalls, "no run before the wait ends");

        time.Advance(TimeSpan.FromSeconds(1)); // the first wait is between 0.5 and 1 s
        for (var i = 0; i < 100 && replica.Transport.PullCalls < 3; i++)
        {
            await Task.Delay(20);
        }

        Assert.AreEqual(3, replica.Transport.PullCalls);
        time.Advance(TimeSpan.FromMinutes(1));
        var result = await running.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsTrue(result.HasRemainingWork);
        Assert.IsTrue(replica.Transport.PullCalls < 6, $"{replica.Transport.PullCalls} pulls");
        Assert.IsTrue((await replica.RecordAsync("held")).IsDirty);
    }

    [TestMethod(DisplayName = "I08: SyncForAsync whose last run uploaded what an earlier run deferred is complete, with no deferral outstanding")]
    public async Task SyncForThatDrainsTheQueueIsComplete()
    {
        var time = new FakeTimeProvider();
        var calls = 0;
        var replica = new TestReplica(InMemorySyncServerRef.Create(), "a", options: new BsyncOptions<Note>
        {
            TimeProvider = time,
            ReadyToPush = (_, _) => ValueTask.FromResult(++calls > 1), // held once, ready on the next run
        });
        await replica.Engine.WriteAsync(new Note { Id = "d" });

        var running = replica.Engine.SyncForAsync(TimeSpan.FromSeconds(15), maxRuns: 2);
        for (var i = 0; i < 200 && !running.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(250)); // the wait after the first, deferring run
            await Task.Delay(10);
        }

        var result = await running.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.AreEqual(0, await replica.Engine.CountDirtyAsync());
        Assert.AreEqual((1, 0, false, true), (result.Pushed, result.Deferred, result.HasRemainingWork, result.IsComplete));
    }

    [TestMethod(DisplayName = "I08: SyncForAsync that runs out of budget while a document is still held reports it as deferred and incomplete")]
    public async Task SyncForStillHeldAtTheDeadlineIsIncomplete()
    {
        var time = new FakeTimeProvider();
        var replica = new TestReplica(InMemorySyncServerRef.Create(), "a", options: new BsyncOptions<Note>
        {
            TimeProvider = time,
            ReadyToPush = (_, _) => ValueTask.FromResult(false),
        });
        await replica.Engine.WriteAsync(new Note { Id = "held" });

        var running = replica.Engine.SyncForAsync(TimeSpan.FromSeconds(5), maxRuns: 50);
        for (var i = 0; i < 400 && !running.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Delay(5);
        }

        var result = await running.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsTrue(replica.Transport.PullCalls >= 2, $"{replica.Transport.PullCalls} runs");
        Assert.AreEqual((0, 1, true, false), (result.Pushed, result.Deferred, result.HasRemainingWork, result.IsComplete));
        Assert.IsTrue((await replica.RecordAsync("held")).IsDirty);
    }

    /// <summary>Answers every push with a conflict against one server state that pulls never bring.</summary>
    private sealed class AlwaysConflictingTransport(IBsyncTransport<Note> inner) : IBsyncTransport<Note>
    {
        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            inner.PullAsync(request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new BsyncPushResult<Note>([.. request.Operations.Select(o =>
                BsyncPushOutcome<Note>.Conflict(o.OperationId, 7, new Note { Id = o.DocumentId, Title = "server", UpdatedAt = new BsyncHlcTimestamp(1, 0, "server") }))]));

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) =>
            inner.StreamAsync(since, cancellationToken);
    }

    [TestMethod(DisplayName = "I08 I11: SyncForAsync waits between runs in which a document only used up its conflict budget")]
    public async Task SyncForBacksOffWhenTheConflictBudgetIsSpent()
    {
        var time = new FakeTimeProvider();
        var replica = new TestReplica(InMemorySyncServerRef.Create(), "a", new BsyncClientWinsConflictHandler<Note>(),
            options: new BsyncOptions<Note> { TimeProvider = time }, transport: wire => new AlwaysConflictingTransport(wire));
        await replica.Engine.WriteAsync(new Note { Id = "contested" });

        // Every run conflicts until the budget is spent and defers the document: the next run waits instead of spinning.
        var brief = await replica.Engine.SyncForAsync(TimeSpan.FromMilliseconds(400), maxRuns: 50);

        Assert.AreEqual((true, 1), (brief.HasRemainingWork, replica.Transport.PullCalls));
        Assert.AreEqual((3, 1), (brief.Conflicts, brief.Deferred));
        Assert.IsTrue((await replica.RecordAsync("contested")).IsDirty);
    }

    [TestMethod(DisplayName = "F1 I08: an edit made while ReadyToPush decides is checked again before it is sent")]
    public async Task EditDuringReadinessIsCheckedAgain()
    {
        var server = InMemorySyncServerRef.Create();
        TestReplica? replica = null;
        var checkedTitles = new List<string>();
        replica = new TestReplica(server, "a", options: new BsyncOptions<Note>
        {
            ReadyToPush = async (note, _) =>
            {
                checkedTitles.Add(note.Title);
                if (note.Title != "ready")
                {
                    return false;
                }

                await replica!.Engine.WriteAsync(new Note { Id = "a", Title = "not-uploaded" });
                return true;
            },
        });
        await replica.Engine.WriteAsync(new Note { Id = "a", Title = "ready" });

        var result = await replica.Engine.SyncAsync();

        Assert.IsFalse(server.Server.Snapshot().Any(n => n.Title == "not-uploaded"), "a revision ReadyToPush never saw was sent");
        Assert.AreSequenceEqual(["ready", "not-uploaded"], checkedTitles);
        Assert.AreEqual((0, 1), (result.Pushed, result.Deferred));
        Assert.IsEmpty(replica.Transport.PushLog);
    }
}
