using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncBackgroundWorkState))]
internal partial class BsyncBackgroundJson : JsonSerializerContext;
