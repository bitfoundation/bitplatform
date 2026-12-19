
namespace Bit.Bsync;

/// <summary>Read-only operational observation. Version distance is not elapsed time or an event count.</summary>
public sealed record BsyncChangeTrackingHealth(DateTimeOffset ObservedUtc, long? PublishedVersion, long? CurrentVersion,
    Guid? PendingBatchId, int PendingKeys, DateTimeOffset? PendingSinceUtc, long? MinimumValidVersion,
    bool RequiresResnapshot, string? Reason)
{
    /// <summary>Last failed pending publication's exception type. No source content or exception message is retained.</summary>
    public string? PendingFailure { get; init; }
}
