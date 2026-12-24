namespace Bit.Bsync;

/// <summary>
/// A session's peer channel in multi-tab mode: the sessions of one collection in the tabs sharing the account's BlazeDb
/// database, over the database's own channel (<see cref="BsyncBlazeDbTabHub"/>), so a follower reloads its replica before
/// its session hears that the writer changed it.
/// </summary>
internal sealed class BsyncBlazeDbTabPeerChannel : IBsyncPeerChannel
{
    private readonly BsyncBlazeDbTabHub _hub;
    private readonly string _collection;

    public BsyncBlazeDbTabPeerChannel(BsyncBlazeDbTabHub hub, string collection)
    {
        _hub = hub;
        _collection = collection;
        _hub.PeerReceived += OnPeer;
    }

    /// <inheritdoc />
    public event Action<BsyncPeerMessage>? Received;

    /// <inheritdoc />
    public void Post(BsyncPeerMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _hub.PostPeer(_collection, message);
    }

    private void OnPeer(string collection, BsyncPeerMessage message)
    {
        if (string.Equals(collection, _collection, StringComparison.Ordinal))
        {
            Received?.Invoke(message);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _hub.PeerReceived -= OnPeer;
        return ValueTask.CompletedTask;
    }
}
