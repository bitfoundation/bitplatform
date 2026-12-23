using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>Per-subscription progress, inside the replica's checkpoint (C1).</summary>
internal sealed class BsyncSubscriptionState
{
    [JsonPropertyName("b")]
    public List<BsyncSubscriptionBucket> Buckets { get; set; } = [];
}
