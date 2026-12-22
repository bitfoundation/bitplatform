using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>
/// A request for the next page of the server's change feed, starting strictly after
/// <see cref="Since"/>.
/// </summary>
/// <param name="Since">The client's stored checkpoint. <see cref="BsyncCheckpoint.Start"/> for a full sync.</param>
/// <param name="BatchSize">The maximum number of changes the server may return (at least 1).</param>
public readonly record struct BsyncPullRequest(
    [property: JsonPropertyName("checkpoint"), JsonRequired] BsyncCheckpoint Since,
    [property: JsonPropertyName("limit"), JsonRequired] int BatchSize)
{
    /// <summary>
    /// Optional protocol features the replica understands in the response (for example <see cref="BsyncFeatures.Removals"/>);
    /// absent means none. Older servers ignore it.
    /// </summary>
    [JsonPropertyName("features")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Features { get; init; }

    /// <summary>
    /// Identifies the replica with a stable id, the same across sessions and across the engine instances that share its
    /// store (the engine sends its replica id, without the per-instance suffix its timestamps' node may carry), so a server
    /// can record which content each replica reached (optional, task H). Servers that do not audit ignore it.
    /// </summary>
    [JsonPropertyName("replica")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Replica { get; init; }

    /// <summary>
    /// The sync rule subscription this pull reads (C1, feature <see cref="BsyncFeatures.Rules"/>): the checkpoint is a
    /// position in that subscription's view. Absent for collections without rules.
    /// </summary>
    [JsonPropertyName("subscription")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BsyncSubscription? Subscription { get; init; }

    /// <summary>
    /// The replica's other subscriptions (C1): a document that leaves <see cref="Subscription"/> but stays in one of these
    /// is not removed. The server ignores subscriptions the caller may not hold.
    /// </summary>
    [JsonPropertyName("also")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BsyncSubscription>? Also { get; init; }

    /// <summary>
    /// The replica is leaving <see cref="Subscription"/> (C1): the pull, from the start, returns as removals the documents
    /// of the subscription that none of <see cref="Also"/> holds, and no changes.
    /// </summary>
    [JsonPropertyName("leaving")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Leaving { get; init; }
}
