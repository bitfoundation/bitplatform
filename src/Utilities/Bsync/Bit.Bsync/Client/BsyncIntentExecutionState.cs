
namespace Bit.Bsync;

/// <summary>Server-owned business outcome, independent of transport acceptance.</summary>
public enum BsyncIntentExecutionState
{
    /// <summary>Accepted for later dispatch; the effect is not yet confirmed.</summary>
    Queued,
    /// <summary>The server confirmed successful execution.</summary>
    Succeeded,
    /// <summary>A final business refusal, not a transport rejection.</summary>
    Rejected,
    /// <summary>The server confirmed cancellation through a separate cancellation request.</summary>
    Cancelled,
}
