namespace Bit.Bsync;

/// <summary>The kinds of <see cref="BsyncWriteDecision{TDocument}"/>.</summary>
public enum BsyncWriteDecisionKind
{
    /// <summary>Store the canonical document.</summary>
    Accept,

    /// <summary>Answer with a conflict.</summary>
    Conflict,

    /// <summary>Reject permanently.</summary>
    Reject,

    /// <summary>Ask the replica to resend later.</summary>
    RetryLater,
}
