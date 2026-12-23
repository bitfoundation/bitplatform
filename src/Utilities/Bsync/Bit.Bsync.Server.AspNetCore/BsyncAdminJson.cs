using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<BsyncAdminCollection>))]
[JsonSerializable(typeof(BsyncAdminEpochRequest))]
[JsonSerializable(typeof(List<BsyncReplicaAcknowledgement>))]
internal sealed partial class BsyncAdminJson : JsonSerializerContext;
