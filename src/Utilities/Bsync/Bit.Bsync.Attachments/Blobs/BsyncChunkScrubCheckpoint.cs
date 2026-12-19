
namespace Bit.Bsync;

internal sealed record BsyncChunkScrubCheckpoint(int Version, string Manifest, int Next);
