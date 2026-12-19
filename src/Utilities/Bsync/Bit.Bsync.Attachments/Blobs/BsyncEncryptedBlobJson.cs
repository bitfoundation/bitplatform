using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncEncryptedBlobState))]
internal partial class BsyncEncryptedBlobJson : JsonSerializerContext;
