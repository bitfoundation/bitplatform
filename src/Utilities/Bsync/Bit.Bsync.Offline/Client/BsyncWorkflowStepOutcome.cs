
namespace Bit.Bsync;

/// <summary>A workflow step's durable outcome. Retryable failures remain pending; permanent failures require explicit host action.</summary>
public enum BsyncWorkflowStepOutcome
{
    /// <summary>The idempotent effect is complete.</summary>
    Complete,
    /// <summary>The dependency is not currently available; stop this drain without spinning.</summary>
    RetryLater,
    /// <summary>A domain decision or repair is needed.</summary>
    Failed,
}
