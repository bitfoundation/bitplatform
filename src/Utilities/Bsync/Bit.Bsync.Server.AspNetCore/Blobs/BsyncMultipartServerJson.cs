using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncMultipartUploadSession))]
[JsonSerializable(typeof(BsyncMultipartPartTicket))]
internal partial class BsyncMultipartServerJson : JsonSerializerContext;
