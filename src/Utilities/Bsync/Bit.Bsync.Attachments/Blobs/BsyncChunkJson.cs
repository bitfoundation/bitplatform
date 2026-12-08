using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncChunkState))]
[JsonSerializable(typeof(BsyncChunkManifest))]
[JsonSerializable(typeof(BsyncChunkGenerationKey))]
[JsonSerializable(typeof(BsyncChunkScrubCheckpoint))]
internal partial class BsyncChunkJson : JsonSerializerContext;
