namespace Bit.Bsync;

/// <summary>What a collection's synchronization is doing, for the UI.</summary>
/// <param name="State">The overall state. Never <see cref="BsyncState.Synced"/> while conflicts or rejections wait for a decision.</param>
/// <param name="Pending">
/// Local changes not yet accepted by the server (including parked ones). Counted in the open replica: 0 says nothing while
/// none is open (<see cref="BsyncState.Locked"/>, <see cref="BsyncState.Stopped"/>, a replica that did not open), so before
/// deleting such a replica ask the user as if there were some.
/// </param>
/// <param name="Detail">A short explanation for the UI, or <see langword="null"/>.</param>
/// <param name="LastSynced">When a sync last completed without remaining work, if ever.</param>
public sealed record BsyncStatus(BsyncState State, int Pending, string? Detail, DateTimeOffset? LastSynced)
{
    /// <summary>Before the first sync of the session.</summary>
    public static BsyncStatus Starting { get; } = new(BsyncState.Starting, 0, null, null);

    /// <summary>Local changes kept after a conflict, waiting for a decision.</summary>
    public int Conflicts { get; init; }

    /// <summary>Local changes the server rejected, parked until retried or reverted.</summary>
    public int Rejected { get; init; }

    /// <summary>Of <see cref="Rejected"/>, members of a dependency group parked because another member failed.</summary>
    public int Blocked { get; init; }

    /// <summary>When server changes were last pulled successfully in this session.</summary>
    public DateTimeOffset? LastPulled { get; init; }

    /// <summary>When local changes were last pushed successfully (or found nothing to push) in this session.</summary>
    public DateTimeOffset? LastPushed { get; init; }

    /// <summary>
    /// Whether the replica's storage is protected from eviction by the platform: <see langword="true"/> when a browser
    /// granted persistent storage, <see langword="false"/> when it refused (the browser may delete the replica under
    /// storage pressure, so unsynced changes could be lost), <see langword="null"/> when unknown or not applicable
    /// (native files). Taken from <see cref="BsyncLocalReplica{TDocument}.PersistentStorage"/>.
    /// </summary>
    public bool? PersistentStorage { get; init; }

    /// <summary>The platform's latest storage estimate for the replica's origin, if the host provides one (E3).</summary>
    public BsyncStorageEstimate? Storage { get; init; }

    /// <summary>
    /// Whether <see cref="Storage"/> shows the origin at or above
    /// <see cref="BsyncSessionOptions{TDocument}.StorageWarningFraction"/> of its quota (E3): writes may soon fail and, without
    /// <see cref="PersistentStorage"/>, the browser may evict the replica. Sync pending changes and free space.
    /// </summary>
    public bool StorageNearlyFull { get; init; }

    /// <summary>How old the replica's view of the server is at <paramref name="now"/>; <see langword="null"/> if it never pulled.</summary>
    public TimeSpan? Staleness(DateTimeOffset now) => LastPulled is { } pulled ? now - pulled : null;

    /// <summary>Whether the replica has not pulled within <paramref name="threshold"/> of <paramref name="now"/> (or never).</summary>
    public bool IsStale(TimeSpan threshold, DateTimeOffset now) => Staleness(now) is not { } age || age > threshold;
}
