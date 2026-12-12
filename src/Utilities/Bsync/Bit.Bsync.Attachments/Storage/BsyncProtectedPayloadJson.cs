using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncProtectedPayload))]
internal partial class BsyncProtectedPayloadJson : JsonSerializerContext;
