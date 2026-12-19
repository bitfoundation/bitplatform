
namespace Bit.Bsync;

internal sealed record BsyncChunkManifest(int Version, string Hash, string Generation, int ChunkSize, long Length, BsyncChunkDescriptor[] Chunks);
