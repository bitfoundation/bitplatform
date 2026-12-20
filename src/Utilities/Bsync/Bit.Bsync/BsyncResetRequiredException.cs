namespace Bit.Bsync;

/// <summary>
/// Thrown when the server can no longer serve the client's checkpoint. The engine then resnapshots, keeping
/// pending local work (docs/protocol.md §6.1).
/// </summary>
public sealed class BsyncResetRequiredException : BsyncProtocolException
{
    /// <summary>Creates the exception.</summary>
    public BsyncResetRequiredException(string message, string reason = BsyncResetReasons.Epoch)
        : base(message)
    {
        Reason = reason;
    }

    /// <summary>Why the checkpoint cannot be served; one of <see cref="BsyncResetReasons"/>.</summary>
    public string Reason { get; }

    /// <summary>
    /// The checkpoint the new snapshot starts from, when a transport keeps state of its own inside the checkpoint (the
    /// subscriptions of a sync-rules collection); null for <see cref="BsyncCheckpoint.Start"/>.
    /// </summary>
    internal BsyncCheckpoint? Restart { get; set; }
}
