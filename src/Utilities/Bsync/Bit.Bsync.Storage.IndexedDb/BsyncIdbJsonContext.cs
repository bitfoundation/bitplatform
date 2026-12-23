using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<BsyncIdbCommitEntry>))]
[JsonSerializable(typeof(BsyncIdbMetaUpdate))]
[JsonSerializable(typeof(BsyncIdbRead))]
[JsonSerializable(typeof(BsyncIdbCommitResult))]
[JsonSerializable(typeof(BsyncIdbMeta))]
[JsonSerializable(typeof(List<BsyncIdbRecord>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(List<BsyncIdbLiveRecord>))]
[JsonSerializable(typeof(List<BsyncIdbIndexKeys>))]
[JsonSerializable(typeof(BsyncIssueCounts))]
internal sealed partial class BsyncIdbJsonContext : JsonSerializerContext;
