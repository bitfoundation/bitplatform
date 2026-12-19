
namespace Bit.Bsync;

/// <summary>Receiver outcome. RetryLater retains the exact request; Rejected is a final business refusal.</summary>
public enum BsyncExternalEffectOutcome
{
    /// <summary>The receiver confirmed execution.</summary>
    Succeeded,
    /// <summary>Retry using the same immutable receiver identity.</summary>
    RetryLater,
    /// <summary>Permanent business refusal.</summary>
    Rejected,
    /// <summary>Delivery is ambiguous and requires explicit reconciliation.</summary>
    ReconciliationRequired,
    /// <summary>Credentials or current authorization are unavailable.</summary>
    CredentialsUnavailable
}
