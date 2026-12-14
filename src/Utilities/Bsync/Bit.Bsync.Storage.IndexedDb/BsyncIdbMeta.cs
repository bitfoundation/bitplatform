
namespace Bit.Bsync;

internal sealed record BsyncIdbMeta(string? Checkpoint, string Generation, bool Resnapshot, bool PurgeMissing, string? HighWater, string? ReplicaId, string? Incarnation);
