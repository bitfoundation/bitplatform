using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncBlobRepairJob))]
internal partial class BsyncRepairJson : JsonSerializerContext;
