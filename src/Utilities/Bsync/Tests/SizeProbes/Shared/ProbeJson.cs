using System.Text.Json.Serialization;

namespace Bit.Bsync.SizeProbes;

/// <summary>Source-generated JSON for the note and the protocol messages, as an app registers it.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ProbeNote))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<ProbeNote>))]
[JsonSerializable(typeof(BsyncPushRequest<ProbeNote>))]
[JsonSerializable(typeof(BsyncPushResult<ProbeNote>))]
public sealed partial class ProbeJson : JsonSerializerContext
{
    public const string SchemaId = "probe-notes-v1";
}
