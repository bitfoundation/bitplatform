using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncWorkflowProgress))]
internal partial class BsyncWorkflowJson : JsonSerializerContext;
