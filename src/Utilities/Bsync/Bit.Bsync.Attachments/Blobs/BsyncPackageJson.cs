using System.Text.Json.Serialization;

namespace Bit.Bsync;

[JsonSerializable(typeof(BsyncOfflinePackageManifest))]
[JsonSerializable(typeof(BsyncPackageVerification))]
internal partial class BsyncPackageJson : JsonSerializerContext;
