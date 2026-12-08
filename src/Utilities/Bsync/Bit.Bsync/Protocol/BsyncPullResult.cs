using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>One page of the change feed.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Changes">
/// Changes after the requested checkpoint in feed order. A page contains at most one change per
/// document and at most <see cref="BsyncPullRequest.BatchSize"/> changes.
/// </param>
/// <param name="Checkpoint">
/// The checkpoint to store once <paramref name="Changes"/> are durably applied, and to send on the next
/// request.
/// </param>
/// <param name="HasMore">
/// <see langword="true"/> when more changes are immediately available. A page with
/// <paramref name="HasMore"/> set must advance the checkpoint.
/// </param>
public sealed record BsyncPullResult<TDocument>(
    [property: JsonPropertyName("changes"), JsonRequired] IReadOnlyList<BsyncRemoteChange<TDocument>> Changes,
    [property: JsonPropertyName("checkpoint"), JsonRequired] BsyncCheckpoint Checkpoint,
    [property: JsonPropertyName("hasMore"), JsonRequired] bool HasMore)
    where TDocument : class, IBsyncEntity
{
    /// <summary>Optional protocol features this server supports (see <see cref="BsyncFeatures"/>); absent means none.</summary>
    [JsonPropertyName("features")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Features { get; init; }

    /// <summary>The server's limits (feature <see cref="BsyncFeatures.Limits"/>); absent from older servers.</summary>
    [JsonPropertyName("limits")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BsyncLimits? Limits { get; init; }

    /// <summary>The server's time in Unix milliseconds when it served the page (feature <see cref="BsyncFeatures.ServerTime"/>).</summary>
    [JsonPropertyName("serverTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(BsyncWireNullableInt64JsonConverter))]
    public long? ServerTime { get; init; }

    /// <summary>
    /// The version at or below which the server purged tombstones (feature <see cref="BsyncFeatures.Retention"/>); 0 when
    /// nothing was purged.
    /// </summary>
    [JsonPropertyName("retentionHorizon")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(BsyncWireNullableInt64JsonConverter))]
    public long? RetentionHorizon { get; init; }

    /// <summary>
    /// Ids of documents that left the caller's view in this page's range (feature <see cref="BsyncFeatures.Removals"/>, sent
    /// only to replicas that asked for it). Replicas remove clean copies and hide ones with local changes; nothing is
    /// deleted on the server. A page never lists an id both here and in <see cref="Changes"/>.
    /// </summary>
    [JsonPropertyName("removals")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Removals { get; init; }
}
