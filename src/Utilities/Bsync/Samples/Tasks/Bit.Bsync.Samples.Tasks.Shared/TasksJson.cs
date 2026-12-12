using System.Text.Json.Serialization;

namespace Bit.Bsync.Samples.Tasks;

/// <summary>Source-generated JSON for tasks and the protocol messages (trim/AOT safe).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TaskDocument))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<TaskDocument>))]
[JsonSerializable(typeof(BsyncPushRequest<TaskDocument>))]
[JsonSerializable(typeof(BsyncPushResult<TaskDocument>))]
[JsonSerializable(typeof(TokenRequest))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(NewTask))]
[JsonSerializable(typeof(TaskIntent))]
[JsonSerializable(typeof(BundleManifest))]
[JsonSerializable(typeof(BsyncPullResult<BundleManifest>))]
[JsonSerializable(typeof(BsyncPushRequest<BundleManifest>))]
[JsonSerializable(typeof(BsyncPushResult<BundleManifest>))]
[JsonSerializable(typeof(PublishBundle))]
[JsonSerializable(typeof(BsyncPullResult<TaskIntent>))]
[JsonSerializable(typeof(BsyncPushRequest<TaskIntent>))]
[JsonSerializable(typeof(BsyncPushResult<TaskIntent>))]
public sealed partial class TasksJson : JsonSerializerContext
{
    /// <summary>The collection name.</summary>
    public const string Collection = "tasks";

    /// <summary>The intents collection (task F3).</summary>
    public const string IntentCollection = "task-intents";

    /// <summary>The bundles collection (task F2), published by the server only.</summary>
    public const string BundleCollection = "bundles";

    /// <summary>The application schema id sent with every sync request.</summary>
    public const string SchemaId = "tasks-v1";
}

/// <summary>Development sign-in: asks the sample server for a bearer token.</summary>
public sealed record TokenRequest(string User, string Tenant);

/// <summary>A bearer token issued by the sample server.</summary>
public sealed record TokenResponse(string Token);

/// <summary>A task created by the back office through the ordinary API (not by a replica).</summary>
public sealed record NewTask(string Id, string Title);
