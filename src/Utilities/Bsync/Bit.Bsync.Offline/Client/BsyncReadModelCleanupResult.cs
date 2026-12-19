
namespace Bit.Bsync;

/// <summary>Bounded collection progress. A non-null continuation resumes the scan; protected readers may be revisited later.</summary>
/// <param name="RemovedRows">Rows removed in this call.</param>
/// <param name="RemovedGenerations">Generation markers removed.</param>
/// <param name="ProtectedGenerations">Retired generations held by live readers.</param>
/// <param name="Continuation">Next scan position, or null at the end.</param>
/// <param name="Busy">Another writer owns the model or the execution fence was lost.</param>
public sealed record BsyncReadModelCleanupResult(int RemovedRows, int RemovedGenerations, int ProtectedGenerations, string? Continuation, bool Busy);
