
namespace Bit.Bsync;

/// <summary>The answer of a commit (P10): new stamps and the dirty count, or the current records after a conflict.</summary>
internal sealed record BsyncIdbCommitResult(string Outcome, List<string?>? Stamps, int Dirty, List<BsyncIdbRecord?>? Records);
