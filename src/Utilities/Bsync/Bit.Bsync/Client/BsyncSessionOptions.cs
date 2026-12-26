using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>Configuration of a <see cref="BsyncSession{TDocument}"/>.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed record BsyncSessionOptions<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Opens the replica for an account. Each account must get its own storage.</summary>
    public required Func<string, CancellationToken, Task<BsyncLocalReplica<TDocument>>> OpenReplica { get; init; }

    /// <summary>Creates the transport used for an account (its credentials belong to that account).</summary>
    public required Func<string, IBsyncTransport<TDocument>> CreateTransport { get; init; }

    /// <summary>Deep-clone function for documents (trim/AOT safe, for example <c>BsyncDocumentCloner.Json</c>).</summary>
    public required Func<TDocument, TDocument> Cloner { get; init; }

    /// <summary>
    /// The collection's JSON metadata, set by <see cref="BsyncClientBuilder"/>: the engine compares documents' contents with
    /// it to recognize its own writes, whatever <see cref="Cloner"/> is.
    /// </summary>
    internal System.Text.Json.Serialization.Metadata.JsonTypeInfo<TDocument>? DocumentType { get; init; }

    /// <summary>
    /// The collection's registered name, set by <see cref="BsyncClientBuilder"/>: without <see cref="Coordination"/>, the name
    /// a revision of the session's own wait may carry (<see cref="BsyncDocumentRevision.Collection"/>).
    /// </summary>
    internal string? CollectionName { get; init; }

    /// <summary>
    /// Takes the replication lease for an account, or returns <see langword="null"/> if another instance (tab)
    /// holds it. When not set, this session always replicates. Shutdown joins a callback that ignores cancellation,
    /// disposes any late lease, and does not begin a new run. An already-lost execution lease cannot authorize a run.
    /// </summary>
    public Func<string, CancellationToken, Task<IAsyncDisposable?>>? AcquireLease { get; init; }

    /// <summary>Conflict policy. Default: the engine's default.</summary>
    public IBsyncConflictHandler<TDocument>? ConflictHandler { get; init; }

    /// <summary>Engine batch sizes and budgets.</summary>
    public BsyncOptions<TDocument>? EngineOptions { get; init; }

    /// <summary>A short host description reported in <see cref="BsyncCapabilities.Host"/>. Default <c>local</c>.</summary>
    public string Host { get; init; } = "local";

    /// <summary>Time between syncs when idle. Default 30 seconds.</summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>First retry delay after a transient failure. Default 1 second.</summary>
    public TimeSpan MinBackoff { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Longest retry delay. Default 5 minutes.</summary>
    public TimeSpan MaxBackoff { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How often a follower (no lease) tries to take the lease. Without <see cref="OpenPeerChannel"/> each try also
    /// announces possible changes made by the owner. Default 2 seconds.
    /// </summary>
    public TimeSpan FollowerRefresh { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Opens the channel between sessions sharing the account's replica (E1; the browser uses a BroadcastChannel). With a
    /// channel, every committed change is announced to the other sessions with its ids, a follower raises
    /// <see cref="BsyncSession{TDocument}.Changed"/> only for real changes (not on every <see cref="FollowerRefresh"/>), and
    /// a follower's local write asks the lease holder to sync at once instead of at its next interval. Default: none.
    /// </summary>
    public Func<string, CancellationToken, Task<IBsyncPeerChannel?>>? OpenPeerChannel { get; init; }

    /// <summary>How often the session refreshes <see cref="BsyncStatus.Storage"/> (E3). Default 5 minutes.</summary>
    public TimeSpan StorageCheckInterval { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>The used share of the quota at which <see cref="BsyncStatus.StorageNearlyFull"/> is set (E3). Default 0.8.</summary>
    public double StorageWarningFraction { get; init; } = 0.8;

    /// <summary>How often the session asks again for persistent storage after a refusal (E3). Default one hour.</summary>
    public TimeSpan PersistenceRetryInterval { get; init; } = TimeSpan.FromHours(1);

    /// <summary>Time source for delays (tests use a fake). Default <see cref="TimeProvider.System"/>.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>
    /// Listen to the transport's hint stream (<see cref="IBsyncTransport{TDocument}.StreamAsync"/>) and sync as soon
    /// as the server announces a change. Hints only shorten the wait: a missed hint delays synchronization until
    /// the next interval, never loses data (I13). Default <see langword="false"/>.
    /// </summary>
    public bool LiveHints { get; init; }

    /// <summary>Whether opening a replica starts network work. False supports offline cold open; enable later with SetReplicationEnabledAsync.</summary>
    public bool StartReplication { get; init; } = true;

    /// <summary>
    /// Called when a replica opens; returns something to dispose when it closes. Hosts use it to connect platform
    /// events (browser <c>online</c>/visibility, native resume) to <see cref="BsyncSession{TDocument}.RequestSync"/>.
    /// </summary>
    public Func<BsyncSession<TDocument>, string, CancellationToken, Task<IAsyncDisposable?>>? AttachLifecycle { get; init; }

    /// <summary>
    /// Called once per failure streak when the server answers <c>unauthorized</c>, with the account. Return
    /// <see cref="BsyncCredentialRenewal.Renewed"/> to retry at once, <see cref="BsyncCredentialRenewal.Offline"/> when the identity
    /// provider could not be reached (the session keeps everything and tries again with backoff; an exception counts as
    /// offline), or <see cref="BsyncCredentialRenewal.SignInRequired"/> when only the user can fix it (uploads stop with
    /// <see cref="BsyncState.AttentionRequired"/>). Share one renewal between an account's sessions with
    /// <see cref="BsyncCredentialRenewals.Coalesce"/>.
    /// </summary>
    public Func<string, CancellationToken, Task<BsyncCredentialRenewal>>? RenewCredentials { get; init; }

    /// <summary>
    /// Joins a <see cref="BsyncCoordinator"/>: the coordinator decides when this session may sync (concurrency limit,
    /// priority, parents first, shared backoff), listens to hints for it, and includes it in its aggregate status.
    /// </summary>
    public BsyncCoordination? Coordination { get; init; }

    /// <summary>
    /// Deletes everything this device holds for an account: database files, blob content, keys (task G3). Called by
    /// <see cref="BsyncSession{TDocument}.DeleteReplicaAsync"/> after the account's replica is closed. Must succeed when
    /// there is nothing to delete. Without it, <c>DeleteReplicaAsync</c> throws.
    /// </summary>
    public Func<string, CancellationToken, Task>? DeleteReplica { get; init; }

    /// <summary>
    /// Deletes an account's replicas of several collections at once, without reading them, so an encrypted account can be
    /// deleted without its key. Called by a <see cref="BsyncCoordinator"/> deleting an account, with the account and the names
    /// of every collection being deleted (as they were registered), after all of them are closed. Returns the names it
    /// deleted, or none when it cannot (for example because the storage may also hold a collection that is not being deleted);
    /// <see cref="DeleteReplica"/> then runs for the others, and for each collection whose <see cref="DeleteReplica"/> is not
    /// the storage's own. Optional. A <see cref="BsyncReplicaStorage"/> sets it.
    /// </summary>
    public Func<string, IReadOnlyCollection<string>, CancellationToken, Task<IReadOnlyCollection<string>>>? DeleteReplicas { get; init; }

    /// <summary>The <see cref="DeleteReplica"/> the storage set, to tell whether the application changed it.</summary>
    internal Func<string, CancellationToken, Task>? StorageDeleteReplica { get; init; }

    /// <summary>
    /// Receives state changes and failures (category <c>Bsync.SyncSession</c>). Messages carry states, counts and
    /// error codes, never document data or account names. The DI recipes use the container's logger factory.
    /// </summary>
    public ILogger? Logger { get; init; }
}
