using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncOfflineDiagnosticReport))]
internal partial class BsyncOfflineDiagnosticJson : JsonSerializerContext;
