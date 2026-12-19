
namespace Bit.Bsync.Tests.TestSupport;

/// <summary>Routes calls to whatever server an <see cref="InMemorySyncServerRef"/> currently holds.</summary>
public sealed class ServerRefTransport(InMemorySyncServerRef server) : IBsyncTransport<Note>
{
    public Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
        new BsyncInProcessTransport<Note>(server.Server).PullAsync(request, cancellationToken);

    public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
        new BsyncInProcessTransport<Note>(server.Server).PushAsync(request, cancellationToken);

    public IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) =>
        new BsyncInProcessTransport<Note>(server.Server).StreamAsync(since, cancellationToken);
}
