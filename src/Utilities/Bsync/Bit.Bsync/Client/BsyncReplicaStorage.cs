namespace Bit.Bsync;

/// <summary>
/// The extension point for keeping a client's replicas in a local database of your choice: derive from it, implement
/// <see cref="OpenStoreAsync"/> and <see cref="Host"/>, and register an instance with
/// <see cref="BsyncClientBuilder.UseStorage"/> (or an extension method of your own, as <c>UseIndexedDb</c>, <c>UseSqlite</c>,
/// <c>UseBsqlite</c> and <c>UseBlazeDb</c> do). It turns the store into what a <see cref="BsyncSession{TDocument}"/> needs,
/// so an implementation never touches <see cref="BsyncSessionOptions{TDocument}"/>.
/// </summary>
/// <remarks>
/// <para>
/// What an implementation writes:
/// </para>
/// <list type="bullet">
///   <item><see cref="OpenStoreAsync"/> (required): open the replica of one collection for one account and return an
///   <see cref="IBsyncReplicaStore{TDocument}"/>. Each account gets storage of its own; the identity it reports is the
///   account's replica's. The base class reads the identity and uses its incarnation as the replica's HLC node id.</item>
///   <item><see cref="Host"/> (required): what <see cref="BsyncCapabilities.Host"/> reports, such as <c>browser</c> or <c>native</c>.</item>
///   <item><see cref="CanDeleteReplica"/> and <see cref="DeleteReplicaAsync"/> (optional, needed for
///   <see cref="BsyncSession{TDocument}.DeleteReplicaAsync"/> and account deletion): remove everything the device holds
///   for an account's collection, succeeding when there is nothing to delete. The session closes the replica first.</item>
///   <item><see cref="CreateReplicaAsync"/> (optional): report persistent storage, a storage estimate or a way to ask for
///   persistence again (E3), as the browser stores do.</item>
///   <item><see cref="ConfigureSession"/> (optional): for hosts where several instances share a replica, a replication
///   lease (<see cref="BsyncSessionOptions{TDocument}.AcquireLease"/>), a peer channel and platform wake-ups, as the
///   IndexedDB store sets them.</item>
/// </list>
/// <para>
/// The bar a store must clear is <c>Bit.Bsync.Testing</c>: every case of <c>BsyncLocalStoreConformance</c> and, with the
/// indexes it declares, <c>BsyncLocalStoreIndexConformance</c>, in every runtime the store runs in (each browser engine,
/// each backend). Durability ("an acknowledged write survives a crash") is the store's own to prove, for example by
/// killing a writer process. <see cref="IBsyncClientStorage"/> remains the low-level contract for a storage that has to
/// shape the session options itself.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// public sealed class MyStorage(string directory) : BsyncReplicaStorage
/// {
///     protected override string Host => "native";
///
///     protected override async Task&lt;IBsyncReplicaStore&lt;TDocument&gt;&gt; OpenStoreAsync&lt;TDocument&gt;(
///         IServiceProvider services, string account, BsyncCollection&lt;TDocument&gt; collection, CancellationToken cancellationToken) =>
///         await MyStore&lt;TDocument&gt;.OpenAsync(Path.Combine(directory, account), collection.Name, collection.DocumentType, collection.Indexes, cancellationToken);
///
///     protected override bool CanDeleteReplica => true;
///
///     protected override Task DeleteReplicaAsync&lt;TDocument&gt;(
///         IServiceProvider services, string account, BsyncCollection&lt;TDocument&gt; collection, CancellationToken cancellationToken) =>
///         MyStore&lt;TDocument&gt;.DeleteAsync(Path.Combine(directory, account), collection.Name, cancellationToken);
/// }
///
/// builder.Services.AddBitBsyncServices(bsync => bsync
///     .UseHttp(server)
///     .UseStorage(new MyStorage(dataDirectory))
///     .AddCollection&lt;Note&gt;("notes", NotesJson.Default));
/// </code>
/// </example>
public abstract class BsyncReplicaStorage : IBsyncClientStorage
{
    /// <summary>The host reported in <see cref="BsyncCapabilities.Host"/>, for example <c>browser</c> or <c>native</c>.</summary>
    protected abstract string Host { get; }

    /// <summary>
    /// Whether <see cref="DeleteReplicaAsync"/> is implemented. Without it, <see cref="BsyncSession{TDocument}.DeleteReplicaAsync"/>
    /// throws and a <see cref="BsyncCoordinator"/> refuses to delete the account. Default <see langword="false"/>.
    /// </summary>
    protected virtual bool CanDeleteReplica => false;

    /// <summary>
    /// Opens (creating if needed) the replica of <paramref name="collection"/> for <paramref name="account"/>. Called once
    /// each time a session opens the account's replica; the session disposes the store when it closes, if the store is
    /// <see cref="IAsyncDisposable"/>. The store must maintain <see cref="BsyncCollection{TDocument}.Indexes"/> or evaluate
    /// them through the interface's defaults, and store documents with <see cref="BsyncCollection{TDocument}.DocumentType"/>
    /// (no reflection).
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">The storage cannot be used (quota, blocked, outdated, ...).</exception>
    protected abstract Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(
        IServiceProvider services,
        string account,
        BsyncCollection<TDocument> collection,
        CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity;

    /// <summary>
    /// Deletes everything this device holds for <paramref name="account"/>'s replica of <paramref name="collection"/>:
    /// records, cursor, replica identity and the files that are left with nothing in them (task G3). Called after the
    /// session closed the replica. Must succeed when there is nothing to delete. Override it together with
    /// <see cref="CanDeleteReplica"/>.
    /// </summary>
    protected virtual Task DeleteReplicaAsync<TDocument>(
        IServiceProvider services,
        string account,
        BsyncCollection<TDocument> collection,
        CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity =>
        throw new NotSupportedException($"{GetType().Name} cannot delete replicas: override CanDeleteReplica and DeleteReplicaAsync.");

    /// <summary>
    /// Deletes <paramref name="account"/>'s replicas of <paramref name="collections"/> at once without reading them
    /// (<see cref="BsyncSessionOptions{TDocument}.DeleteReplicas"/>), and returns the names it deleted. Override it when
    /// several collections share one encrypted database, so an account can be deleted without its key; delete the database
    /// only when what is stored tells that it holds no other collection, which an earlier version of the application may have
    /// registered. The default deletes nothing, and <see cref="DeleteReplicaAsync"/> runs for each
    /// collection.
    /// </summary>
    protected virtual Task<IReadOnlyCollection<string>> DeleteReplicasAsync(
        IServiceProvider services,
        string account,
        IReadOnlyCollection<string> collections,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyCollection<string>>([]);

    /// <summary>
    /// Builds the replica a session runs on from the opened store and its identity. The default uses the incarnation as the
    /// HLC node id; override it to report <see cref="BsyncLocalReplica{TDocument}.PersistentStorage"/>,
    /// <see cref="BsyncLocalReplica{TDocument}.EstimateStorage"/> or <see cref="BsyncLocalReplica{TDocument}.RequestPersistence"/>
    /// (E3). If it throws, the store is disposed.
    /// </summary>
    protected virtual Task<BsyncLocalReplica<TDocument>> CreateReplicaAsync<TDocument>(
        IServiceProvider services,
        string account,
        BsyncCollection<TDocument> collection,
        IBsyncReplicaStore<TDocument> store,
        BsyncReplicaIdentity identity,
        CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(identity);
        return Task.FromResult(new BsyncLocalReplica<TDocument>(store, identity.Incarnation));
    }

    /// <summary>
    /// Adds what a host needs beyond the replica, after <see cref="BsyncSessionOptions{TDocument}.OpenReplica"/>,
    /// <see cref="BsyncSessionOptions{TDocument}.DeleteReplica"/> and <see cref="BsyncSessionOptions{TDocument}.Host"/> are
    /// set: a replication lease when several instances (tabs, processes) share a replica
    /// (<see cref="BsyncSessionOptions{TDocument}.AcquireLease"/>), a channel between them
    /// (<see cref="BsyncSessionOptions{TDocument}.OpenPeerChannel"/>), platform wake-ups
    /// (<see cref="BsyncSessionOptions{TDocument}.AttachLifecycle"/>). Return a copy (<c>options with { … }</c>). The default
    /// returns <paramref name="options"/>: one instance owns each replica and always replicates.
    /// </summary>
    protected virtual BsyncSessionOptions<TDocument> ConfigureSession<TDocument>(
        IServiceProvider services,
        BsyncCollection<TDocument> collection,
        BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity => options;

    /// <inheritdoc />
    public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(options);
        var delete = CanDeleteReplica
            ? (account, cancellationToken) => DeleteReplicaAsync(services, account, collection, cancellationToken)
            : options.DeleteReplica;
        var configured = options with
        {
            Host = Host,
            OpenReplica = (account, cancellationToken) => OpenReplicaAsync(services, account, collection, cancellationToken),
            DeleteReplica = delete,
            StorageDeleteReplica = delete,
            DeleteReplicas = CanDeleteReplica
                ? (account, collections, cancellationToken) => DeleteReplicasAsync(services, account, collections, cancellationToken)
                : options.DeleteReplicas,
        };
        return ConfigureSession(services, collection, configured);
    }

    private async Task<BsyncLocalReplica<TDocument>> OpenReplicaAsync<TDocument>(
        IServiceProvider services,
        string account,
        BsyncCollection<TDocument> collection,
        CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity
    {
        var store = await OpenStoreAsync(services, account, collection, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"{GetType().Name}.OpenStoreAsync returned null.");
        try
        {
            var identity = await store.GetReplicaIdentityAsync(cancellationToken).ConfigureAwait(false);
            return await CreateReplicaAsync(services, account, collection, store, identity, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"{GetType().Name}.CreateReplicaAsync returned null.");
        }
        catch
        {
            if (store is IAsyncDisposable disposable)
            {
                await disposable.DisposeAsync().ConfigureAwait(false);
            }

            throw;
        }
    }
}
