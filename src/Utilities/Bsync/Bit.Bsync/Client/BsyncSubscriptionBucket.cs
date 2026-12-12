using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>One subscription's position (C1).</summary>
internal sealed class BsyncSubscriptionBucket
{
    [JsonPropertyName("s")]
    public BsyncSubscription Subscription { get; set; } = new(string.Empty);

    [JsonPropertyName("c")]
    public string? Checkpoint { get; set; }

    [JsonPropertyName("l")]
    public bool Leaving { get; set; }

    [JsonPropertyName("d")]
    public bool Done { get; set; }
}
