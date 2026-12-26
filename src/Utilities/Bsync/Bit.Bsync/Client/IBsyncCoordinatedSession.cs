
namespace Bit.Bsync;

/// <summary>What the coordinator needs from a session (implemented by <see cref="BsyncSession{TDocument}"/>).</summary>
internal interface IBsyncCoordinatedSession
{
    Task OpenAsync(string account, CancellationToken token);
    Task SetReplicationEnabledAsync(bool enabled, CancellationToken cancellationToken);

    /// <summary>Whether network work is enabled (<see cref="SetReplicationEnabledAsync"/>).</summary>
    bool ReplicationEnabled { get; }

    /// <summary>
    /// Counts the pending work of <paramref name="account"/>'s replica, opening it if no replica is open; throws when
    /// another account's replica is open. With <see langword="null"/>, counts the open replica, if any.
    /// </summary>
    Task<BsyncAccountPendingWork> PendingWorkAsync(string? account, CancellationToken token);
    Task StopAsync();
    event Action? Changed;

    BsyncStatus Status { get; }

    void RequestSync();

    void Pause();

    void Resume();

    /// <summary>Syncs the active replica now, if one is open.</summary>
    Task SyncNowAsync(CancellationToken cancellationToken);

    /// <summary>Starts the session's own hint listener (fallback when the server has no multiplexed stream).</summary>
    void ListenOnOwn();

    /// <summary>Waits for a goal on the open replica.</summary>
    Task<BsyncGoalResult> SyncActiveAsync(BsyncGoal goal, TimeSpan budget, IProgress<BsyncProgress>? progress, CancellationToken cancellationToken);

    /// <summary>Whether the session can delete replicas.</summary>
    bool CanDeleteReplica { get; }

    /// <summary>Closes the replica if <paramref name="account"/>'s is open.</summary>
    Task CloseAsync(string account);

    /// <summary>
    /// Deletes <paramref name="account"/>'s replicas of <paramref name="collections"/> at once without reading them, if the
    /// storage can, and returns the names it deleted.
    /// </summary>
    Task<IReadOnlyCollection<string>> DeleteReplicasAsync(string account, IReadOnlyCollection<string> collections, CancellationToken cancellationToken);

    /// <summary>Closes and deletes <paramref name="account"/>'s replica.</summary>
    Task DeleteReplicaAsync(string account, CancellationToken cancellationToken);
}
