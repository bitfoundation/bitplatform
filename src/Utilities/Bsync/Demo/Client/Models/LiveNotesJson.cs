using System.Text.Json.Serialization;

namespace Bit.Bsync.Demo.Client.Models;

/// <summary>
/// The live page's document and the four protocol messages, source-generated: nothing falls back to reflection, in the
/// browser or on the server. Both sides register the collection with this one context.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(LiveNote))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<LiveNote>))]
[JsonSerializable(typeof(BsyncPushRequest<LiveNote>))]
[JsonSerializable(typeof(BsyncPushResult<LiveNote>))]
public sealed partial class LiveNotesJson : JsonSerializerContext
{
    /// <summary>The collection's name, on the wire and in the server's feed.</summary>
    public const string Collection = "notes";
}
