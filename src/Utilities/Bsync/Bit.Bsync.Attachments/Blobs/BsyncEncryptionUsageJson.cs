using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncEncryptionUsageState))]
internal partial class BsyncEncryptionUsageJson : JsonSerializerContext;
