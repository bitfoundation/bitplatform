
namespace Bit.Bsync;

/// <summary>A bounded journal observation, without decrypting content. These are reserved bytes, not a physical snapshot.</summary>
/// <param name="ExaminedChunks">Chunk journal records examined.</param>
/// <param name="ReservedBytes">Ciphertext bytes reserved by these records, including writes interrupted before storage.</param>
/// <param name="QuarantinedBytes">Subset reserved by generations protected by explicit recovery quarantine.</param>
/// <param name="Continuation">Last scanned chunk journal key, or null at end. Concurrent changes may require another scan.</param>
public sealed record BsyncChunkStorageObservation(int ExaminedChunks, long ReservedBytes, long QuarantinedBytes, string? Continuation);
