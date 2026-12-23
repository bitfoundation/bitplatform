
namespace Bit.Bsync;

/// <summary>Stored row accounting; observations are not a transactional snapshot when other model instances are writing.</summary>
/// <param name="Generations">Reader-owned generation markers, including incomplete generations.</param>
/// <param name="Rows">Stored rows across all generations.</param>
/// <param name="PayloadBytes">Serialized UTF-16 row bytes, excluding provider overhead.</param>
public sealed record BsyncReadModelStorageStatus(int Generations, long Rows, long PayloadBytes);
