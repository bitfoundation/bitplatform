using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(BsyncOrchestrationRecord))]
[JsonSerializable(typeof(BsyncOrchestrationRecord[]))]
[JsonSerializable(typeof(BsyncOrchestrationMutation[]))]
internal partial class BsyncOrchestrationJson : JsonSerializerContext;
