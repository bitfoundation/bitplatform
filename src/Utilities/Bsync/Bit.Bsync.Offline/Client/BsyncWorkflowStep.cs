
namespace Bit.Bsync;

/// <summary>One registered step. Implementations must deduplicate using the supplied stable operation identity.</summary>
/// <param name="Name">Stable step name, unchanged across retries.</param>
/// <param name="ExecuteAsync">Effect outside the metadata transaction; may be repeated after a crash or lost reply.</param>
public sealed record BsyncWorkflowStep(string Name, Func<string, CancellationToken, Task<BsyncWorkflowStepOutcome>> ExecuteAsync);
