using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Task D3: a transient condition (a dependency not yet on the server) is answered retry-later, which the replica retries
/// with backoff until it is accepted; terminal problems are rejections and park the record.
/// </summary>
[TestClass]
public sealed class RetryLaterTests
{
    /// <summary>A child note (Body "parent:ID") is accepted only once its parent exists on the server.</summary>
    private sealed class ParentRequired(Func<BsyncInMemorySyncServer<Note>> server) : IBsyncWriteHandler<Note>
    {
        public ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken cancellationToken) =>
            ValueTask.FromResult(
                write.Submitted.Body.StartsWith("parent:", StringComparison.Ordinal) && server().GetVersion(write.Submitted.Body["parent:".Length..]) is null
                    ? BsyncWriteDecision<Note>.RetryLater(BsyncPushErrorCodes.DependencyMissing, "The parent is not on the server yet.")
                    : BsyncWriteDecision<Note>.Accept(write.Submitted));
    }

    private static BsyncInMemorySyncServer<Note> Server()
    {
        BsyncInMemorySyncServer<Note>? server = null;
        var options = NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance);
        server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            Cloner = options.Cloner,
            Fingerprint = options.Fingerprint,
            PhysicalClock = options.PhysicalClock,
            WriteHandler = new ParentRequired(() => server!),
        });
        return server;
    }

    [TestMethod(DisplayName = "D3 I04 I19: retry-later stores no receipt; the same operation is accepted once its dependency arrives")]
    public async Task SameOperationAcceptedLater()
    {
        var server = new InMemorySyncServerRef(Server());
        var child = new TestReplica(server, "child", physicalClock: BsyncSystemPhysicalClock.Instance);
        var parent = new TestReplica(server, "parent", physicalClock: BsyncSystemPhysicalClock.Instance);
        await child.Engine.WriteAsync(new Note { Id = "line", Body = "parent:order" });

        var early = await child.Engine.SyncAsync();
        var waiting = await child.RecordAsync("line");
        await parent.Engine.WriteAsync(new Note { Id = "order" });
        await parent.Engine.SyncAsync();
        var later = await child.Engine.SyncAsync();
        var sent = child.Transport.PushLog.Select(p => p.Operations.Single().OperationId).ToList();

        Assert.AreEqual((0, 1, 0), (early.Pushed, early.Deferred, early.Rejected));
        Assert.IsNull(waiting.Rejection); // not parked: nothing for the user to do
        Assert.IsTrue(waiting.IsDirty);
        Assert.AreEqual(1, later.Pushed);
        Assert.AreEqual(2, sent.Count);
        Assert.ContainsSingle(sent.Distinct()); // the same operation id, decided only the second time
        Assert.IsFalse((await child.RecordAsync("line")).IsDirty);
    }

    [TestMethod(DisplayName = "D3 I08 I19: the session retries deferred work with backoff, not in a tight loop, and it is accepted without user action")]
    public async Task SessionBacksOffThenSucceeds()
    {
        var authority = Server();
        var pushes = 0;
        var services = new ServiceCollection();
        services.AddLocalSyncCollection<Note>(_ => new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "child")),
            CreateTransport = _ => new CountingTransport(new BsyncInProcessTransport<Note>(authority), () => Interlocked.Increment(ref pushes)),
            Interval = TimeSpan.FromSeconds(30),
            MinBackoff = TimeSpan.FromMilliseconds(50),
            MaxBackoff = TimeSpan.FromMilliseconds(400),
        });
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();

        await notes.SaveAsync(new Note { Id = "line", Body = "parent:order" });
        await Task.Delay(1_000);
        var pushesWhileWaiting = Volatile.Read(ref pushes);
        authority.Push(new BsyncPushRequest<Note>([new BsyncPushOperation<Note>("o-parent", "order", null, new Note { Id = "order", UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "p") })]));

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while ((await notes.GetItemStatusAsync("line"))!.State != BsyncItemState.Synced && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25);
        }

        Assert.AreEqual(BsyncItemState.Synced, (await notes.GetItemStatusAsync("line"))!.State);
        Assert.IsInRange(2, 12, pushesWhileWaiting); // retried, with growing waits; a tight loop would push hundreds of times
        Assert.IsNotNull(authority.GetVersion("line"));
    }

    private sealed class CountingTransport(IBsyncTransport<Note> inner, Action onPush) : IBsyncTransport<Note>
    {
        public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) => inner.PullAsync(request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default)
        {
            onPush();
            return inner.PushAsync(request, cancellationToken);
        }

        public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => inner.StreamAsync(since, cancellationToken);
    }
}
