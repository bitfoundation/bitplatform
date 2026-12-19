using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncOfflinePackageSetManifest))]
internal partial class BsyncPackageSetJson : JsonSerializerContext;
