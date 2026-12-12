using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncReadModelStatus))]
[JsonSerializable(typeof(BsyncReadModelRow))]
internal partial class BsyncReadModelJson : JsonSerializerContext;
