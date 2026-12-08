using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncBackgroundDownloadReceipt))]
internal partial class BsyncDownloadInboxJson : JsonSerializerContext;
