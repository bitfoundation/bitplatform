using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncBlobCacheEntry))]
[JsonSerializable(typeof(BsyncBlobCacheSummary))]
internal partial class BsyncCacheJson : JsonSerializerContext;
