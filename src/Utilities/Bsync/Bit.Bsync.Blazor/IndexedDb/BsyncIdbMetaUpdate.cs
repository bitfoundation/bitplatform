
namespace Bit.Bsync;

internal sealed record BsyncIdbMetaUpdate(string? HighWater, BsyncIdbCursor? Cursor);
