
namespace Bit.Bsync;

internal sealed record BsyncChunkState(int Version, BsyncChunkEnvelope? Complete, BsyncChunkEnvelope? Partial, bool RecoveryAuthorized = false, string? PartialPurpose = null);
