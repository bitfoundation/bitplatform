namespace Bit.Bsync;

/// <summary>Lookup must describe this exact immutable idempotency key. NotExecuted is a definitive terminal non-execution.</summary>
public enum BsyncExternalEffectStatus
{
    /// <summary>The receiver cannot establish an outcome.</summary>
    Unknown,
    /// <summary>Definitive terminal non-execution.</summary>
    NotExecuted,
    /// <summary>Execution is still pending.</summary>
    Pending,
    /// <summary>Execution succeeded.</summary>
    Succeeded,
    /// <summary>Execution was permanently rejected.</summary>
    Rejected
}
