
namespace Bit.Bsync;

/// <summary>One bounded chunk reconciliation pass. A busy reader preserves its entire generation.</summary>
/// <param name="RemovedChunks">Unreferenced journal entries removed.</param>
/// <param name="RemovedBytes">Reserved ciphertext bytes of those entries (an interrupted write may not have reached storage).</param>
/// <param name="Continuation">Last scanned inventory key, or null at end.</param>
/// <param name="Busy">A reader still holds the selected generation.</param>
public sealed record BsyncChunkCleanupResult(int RemovedChunks, long RemovedBytes, string? Continuation, bool Busy);
