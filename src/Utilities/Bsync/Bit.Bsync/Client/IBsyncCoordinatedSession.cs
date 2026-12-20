
namespace Bit.Bsync;

/// <summary>What the coordinator needs from a session (implemented by <see cref="BsyncSession{TDocument}"/>).</summary>
internal interface IBsyncCoordinatedSession
{
    Task OpenAsync(string account, CancellationToken token);
    Task SetReplicationEnabledAsync(bool enabled, CancellationToken cancellationToken);

    /// <summary>Whether network work is enabled (<see cref="SetReplicationEnabledAsync"/>).</summary>
    bool ReplicationEnabled { get; }
    Task<BsyncAccountPendingWork> PendingWorkAsync(CancellationToken token);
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

    /// <summary>Closes and deletes <paramref name="account"/>'s replica.</summary>
    Task DeleteReplicaAsync(string account, CancellationToken cancellationToken);
}
