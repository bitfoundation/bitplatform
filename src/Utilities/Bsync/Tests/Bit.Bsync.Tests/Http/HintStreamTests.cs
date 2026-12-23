using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>The Server-Sent Events hint stream (docs/protocol.md §8) through the real endpoint and client.</summary>
[TestClass]
public sealed class HintStreamTests
{
    private static BsyncPushRequest<Note> Push(string op, string id) =>
        new([new BsyncPushOperation<Note>(op, id, null, new Note { Id = id, UpdatedAt = new BsyncHlcTimestamp(1_000, 0, "n") })]);

    /// <summary>
    /// Reads hints with timeouts. A read that times out stays pending and is reused, because an async iterator allows
    /// only one outstanding MoveNextAsync; disposal cancels first.
    /// </summary>
    private sealed class HintReader(IAsyncEnumerable<BsyncStreamEvent<Note>> stream) : IAsyncDisposable
    {
        private readonly CancellationTokenSource _cancel = new(TimeSpan.FromSeconds(30));
        private IAsyncEnumerator<BsyncStreamEvent<Note>>? _enumerator;
        private Task<bool>? _pending;

        public BsyncStreamEvent<Note>? Current => _enumerator?.Current;

        public async Task<bool> NextAsync(TimeSpan within)
        {
            _enumerator ??= stream.GetAsyncEnumerator(_cancel.Token);
            _pending ??= _enumerator.MoveNextAsync().AsTask();
            if (await Task.WhenAny(_pending, Task.Delay(within)) != _pending)
            {
                return false;
            }

            var moved = await _pending;
            _pending = null;
            return moved;
        }

        public async ValueTask DisposeAsync()
        {
            await _cancel.CancelAsync();
            if (_pending is { } pending)
            {
                try
                {
                    await pending;
                }
                catch (OperationCanceledException)
                {
                }
            }

            if (_enumerator is { } enumerator)
            {
                await enumerator.DisposeAsync();
            }

            _cancel.Dispose();
        }
    }

    [TestMethod(DisplayName = "I13: the hint stream announces on connect and after each commit")]
    public async Task AnnouncesCommits()
    {
        var server = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        await using var host = await SyncTestHost.StartAsync(server);
        await using var hints = new HintReader(host.Transport().StreamAsync(BsyncCheckpoint.Start));

        Assert.IsTrue(await hints.NextAsync(TimeSpan.FromSeconds(5)), "no event on connect");
        Assert.AreEqual(BsyncStreamEventKind.Resync, hints.Current!.Kind);

        await host.Transport().PushAsync(Push("o1", "n1"));
        Assert.IsTrue(await hints.NextAsync(TimeSpan.FromSeconds(5)), "no event after commit");
    }

    [TestMethod(DisplayName = "I07 I13: hints are scoped; another tenant's commits are not announced")]
    public async Task HintsAreScoped()
    {
        var authority = new BsyncScopedAuthority<Note>(_ => new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions()), new BsyncAuthorityLimits(100, 100));
        await using var host = await SyncTestHost.StartAsync(authority, requireAuthentication: true);
        await using var aliceHints = new HintReader(host.Transport("alice", "tenant-a").StreamAsync(BsyncCheckpoint.Start));
        Assert.IsTrue(await aliceHints.NextAsync(TimeSpan.FromSeconds(5)));

        await host.Transport("bob", "tenant-b").PushAsync(Push("o1", "n1"));
        Assert.IsFalse(await aliceHints.NextAsync(TimeSpan.FromMilliseconds(700)), "tenant-b's commit was announced to tenant-a");

        await host.Transport("alice2", "tenant-a").PushAsync(Push("o2", "n2"));
        Assert.IsTrue(await aliceHints.NextAsync(TimeSpan.FromSeconds(5)));
    }

    [TestMethod(DisplayName = "I13: a server without hints reports NotSupported, and unauthenticated callers are refused")]
    public async Task NotSupportedAndUnauthenticated()
    {
        await using var plain = await SyncTestHost.StartAsync(new NoHints(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions())));
        await Assert.ThrowsExactlyAsync<NotSupportedException>(async () =>
        {
            await foreach (var _ in plain.Transport().StreamAsync(BsyncCheckpoint.Start))
            {
            }
        });

        var authority = new BsyncScopedAuthority<Note>(_ => new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions()), new BsyncAuthorityLimits(100, 100));
        await using var secured = await SyncTestHost.StartAsync(authority, requireAuthentication: true);
        var error = await Assert.ThrowsExactlyAsync<BsyncTransportException>(async () =>
        {
            await foreach (var _ in secured.Transport().StreamAsync(BsyncCheckpoint.Start))
            {
            }
        });
        Assert.AreEqual(BsyncErrorCodes.Unauthorized, error.ErrorCode);
    }

    /// <summary>Hides the commit notifier so the endpoint maps no hint stream.</summary>
    private sealed class NoHints(IBsyncAuthority<Note> inner) : IBsyncAuthority<Note>
    {
        public BsyncAuthorityLimits Limits => inner.Limits;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            inner.PullAsync(context, request, cancellationToken);

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            inner.PushAsync(context, request, cancellationToken);
    }
}
