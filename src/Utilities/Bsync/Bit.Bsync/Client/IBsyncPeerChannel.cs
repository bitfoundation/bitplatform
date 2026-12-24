namespace Bit.Bsync;

/// <summary>
/// Signals between sessions that share one replica, such as the tabs of one browser profile (E1). Messages are hints: a
/// lost message only delays a refresh until the next follower refresh, or a push until the next interval. A channel never
/// delivers a message back to the session that posted it.
/// </summary>
public interface IBsyncPeerChannel : IAsyncDisposable
{
    /// <summary>Raised for each message from another session. May run on any thread; handlers must be quick.</summary>
    event Action<BsyncPeerMessage>? Received;

    /// <summary>Sends <paramref name="message"/> to every other session on the channel. Never blocks and never throws.</summary>
    void Post(BsyncPeerMessage message);
}
