
namespace Bit.Bsync;

/// <summary>Durable isolated-generation progress. Completed pages are safe to resume after restart.</summary>
public sealed record BsyncChangeTrackingGeneration(Guid Id, Guid BatchId, int CompletedKeys, int TotalKeys,
    long Boundary, string Status, DateTimeOffset UpdatedUtc, string? Failure);
