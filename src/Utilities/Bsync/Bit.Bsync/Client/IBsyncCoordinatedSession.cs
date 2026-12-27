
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

    /// <summary>The name the collection was registered with, which its storage knows it by; null for a session built by hand.</summary>
    string? CollectionName { get; }

    /// <summary>Whether the session can delete replicas.</summary>
    bool CanDeleteReplica { get; }

    /// <summary>Whether the application changed how the session deletes a replica, so its own deletion runs whatever the storage deleted already.</summary>
    bool DeletesMore { get; }

    /// <summary>Closes the replica if <paramref name="account"/>'s is open, or forgets that it did not open.</summary>
    Task CloseAsync(string account);

    /// <summary>Closes the open replica, if any; that one did not open stays the status.</summary>
    Task CloseReplicaAsync();

    /// <summary>Forgets that <paramref name="account"/>'s replica did not open; an open replica stays open.</summary>
    Task ForgetFailureAsync(string account);

    /// <summary>Closes the replica and lets none open until the result is disposed. What closing it failed with goes to <paramref name="errors"/>.</summary>
    Task<IDisposable> HoldClosedAsync(List<Exception> errors, CancellationToken cancellationToken);

    /// <summary>Opens <paramref name="account"/>'s replica in the background if it did not open before: another collection's just did.</summary>
    void ReopenAfterFailure(string account);

    /// <summary>
    /// Deletes <paramref name="account"/>'s replicas of <paramref name="collections"/> (<see cref="CollectionName"/>) at once without reading them, if the
    /// storage can, and returns the names it deleted.
    /// </summary>
    Task<IReadOnlyCollection<string>> DeleteReplicasAsync(string account, IReadOnlyCollection<string> collections, CancellationToken cancellationToken);

    /// <summary>Closes and deletes <paramref name="account"/>'s replica.</summary>
    Task DeleteReplicaAsync(string account, CancellationToken cancellationToken);
}
