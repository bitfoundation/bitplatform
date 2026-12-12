
namespace Bit.Bsync;

internal sealed record BsyncIdbCursor(string? Checkpoint, string Generation, bool Resnapshot, bool PurgeMissing);
