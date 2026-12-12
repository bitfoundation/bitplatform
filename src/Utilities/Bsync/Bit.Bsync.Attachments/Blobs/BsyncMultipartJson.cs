using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncMultipartResumeState))]
[JsonSerializable(typeof(BsyncMultipartUploadSession))]
[JsonSerializable(typeof(BsyncMultipartPartTicket))]
internal partial class BsyncMultipartJson : JsonSerializerContext;
