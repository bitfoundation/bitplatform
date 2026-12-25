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
        var notes = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("alice"));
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
