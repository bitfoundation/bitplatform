using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncBlobTransferJob))]
internal partial class BsyncTransferJson : JsonSerializerContext;
