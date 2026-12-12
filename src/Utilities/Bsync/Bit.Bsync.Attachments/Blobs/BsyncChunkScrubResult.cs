
namespace Bit.Bsync;

/// <summary>Durable authentication progress tied to one sealed generation. It is not a simultaneous snapshot of storage health.</summary>
/// <param name="Status">Completion or deferral state.</param>
/// <param name="Generation">Observed generation, or null when no object was observed.</param>
/// <param name="VerifiedChunks">Durably authenticated prefix length.</param>
/// <param name="TotalChunks">Chunks in the observed manifest.</param>
/// <param name="VerifiedBytes">Plaintext bytes in that prefix.</param>
/// <param name="TotalBytes">Plaintext size in the observed manifest.</param>
public sealed record BsyncChunkScrubResult(BsyncChunkScrubStatus Status, string? Generation, int VerifiedChunks, int TotalChunks, long VerifiedBytes, long TotalBytes);
