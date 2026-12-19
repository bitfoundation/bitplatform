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
}
