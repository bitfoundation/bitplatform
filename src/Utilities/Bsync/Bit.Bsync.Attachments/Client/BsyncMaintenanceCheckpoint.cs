
namespace Bit.Bsync;

internal sealed record BsyncMaintenanceCheckpoint(int Version, string Signature, int Step, string? Continuation);
