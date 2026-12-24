using System.Text.Json.Serialization;
using Bit.Bsync;

internal sealed class NoNetwork : IBsyncTransport<CrashNote>
{
    public Task<BsyncPullResult<CrashNote>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) => throw new IOException("offline");

    public Task<BsyncPushResult<CrashNote>> PushAsync(BsyncPushRequest<CrashNote> request, CancellationToken cancellationToken = default) => throw new IOException("offline");

    public IAsyncEnumerable<BsyncStreamEvent<CrashNote>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => throw new IOException("offline");
}
