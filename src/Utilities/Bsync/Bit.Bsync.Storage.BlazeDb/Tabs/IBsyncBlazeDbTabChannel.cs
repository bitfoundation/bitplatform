namespace Bit.Bsync;

/// <summary>
/// The channel between the tabs sharing an account's BlazeDb database (multi-tab mode): a BroadcastChannel in the browser,
/// in-process in tests. A message reaches every other tab on the channel, never the sender.
/// </summary>
internal interface IBsyncBlazeDbTabChannel : IAsyncDisposable
{
    /// <summary>Raised for each message another tab posts.</summary>
    event Action<BsyncBlazeDbTabMessage>? Received;

    /// <summary>Sends <paramref name="message"/> to every other tab.</summary>
    void Post(BsyncBlazeDbTabMessage message);
}
