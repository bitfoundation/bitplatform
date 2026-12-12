using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>
/// The limits a server enforces, advertised in <see cref="BsyncPullResult{TDocument}.Limits"/> with feature
/// <see cref="BsyncFeatures.Limits"/> (protocol §8). Replicas clamp their batch sizes to them.
/// </summary>
/// <param name="MaxOperationsPerPush">Maximum operations the server accepts in one push request.</param>
/// <param name="MaxPageSize">Maximum changes the server returns in one pull page.</param>
public sealed record BsyncLimits(
    [property: JsonPropertyName("maxOperationsPerPush")] int MaxOperationsPerPush,
    [property: JsonPropertyName("maxPageSize")] int MaxPageSize);
