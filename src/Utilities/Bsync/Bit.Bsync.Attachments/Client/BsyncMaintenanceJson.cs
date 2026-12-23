using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncMaintenanceCheckpoint))]
internal partial class BsyncMaintenanceJson : JsonSerializerContext;
