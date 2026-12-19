using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncSubscriptionState))]
internal sealed partial class BsyncSubscriptionJson : JsonSerializerContext;
