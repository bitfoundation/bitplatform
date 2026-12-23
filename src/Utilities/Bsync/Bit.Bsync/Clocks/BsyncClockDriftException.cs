namespace Bit.Bsync;

/// <summary>Thrown when a remote timestamp is further ahead of local physical time than allowed.</summary>
public sealed class BsyncClockDriftException : InvalidOperationException
{
    /// <summary>Creates the exception.</summary>
    public BsyncClockDriftException(BsyncHlcTimestamp remote, long physicalNow, TimeSpan maxForwardDrift)
        : base($"Remote timestamp {remote} is more than {maxForwardDrift} ahead of local physical time {physicalNow}.")
    {
        Remote = remote;
    }

    /// <summary>The rejected remote timestamp.</summary>
    public BsyncHlcTimestamp Remote { get; }
}
