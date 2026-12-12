using System.Text.Json.Serialization;

namespace Bit.Bsync.Samples.Core;

/// <summary>Source-generated JSON for notes and the protocol messages (trim/AOT safe).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Note))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<Note>))]
[JsonSerializable(typeof(BsyncPushRequest<Note>))]
[JsonSerializable(typeof(BsyncPushResult<Note>))]
public sealed partial class NotesJson : JsonSerializerContext
{
    /// <summary>The application schema id sent with every sync request.</summary>
    public const string SchemaId = "notes-v1";
}
