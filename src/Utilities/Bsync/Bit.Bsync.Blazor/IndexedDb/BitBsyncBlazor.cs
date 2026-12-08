using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>The browser (Blazor WebAssembly) registration recipe.</summary>
public static partial class BitBsyncBlazor
{
    /// <summary>
    /// Registers an <see cref="IBsyncCollection{TDocument}"/> backed by an IndexedDB replica per signed-in account,
    /// replicated by the one tab that holds the Web Locks lease. Call it in the WebAssembly client's
    /// <c>Program.cs</c> only; the replica opens on first use, after the runtime is interactive.
    /// </summary>
    /// <param name="services">The WebAssembly client's services.</param>
    /// <param name="collection">The collection name (also used in the lease name).</param>
    /// <param name="documentType">Source-generated JSON metadata for the document type.</param>
    /// <param name="transport">Creates the transport for an account (for example an <c>BsyncHttpSyncTransport</c> with that account's credentials).</param>
    /// <param name="resolveAccount">
    /// Returns the signed-in account id; each account gets its own database (<c>bsync-{account}</c>).
    /// Default: <c>"default"</c> (single-user apps).
    /// </param>
    /// <param name="configure">Optional changes to intervals, backoff or conflict policy.</param>
    /// <param name="indexes">Secondary indexes the replica maintains for <see cref="BsyncQuery{TDocument}.Index"/> queries (ADR-018).</param>
    /// <param name="encryptionKey">
    /// Returns the account's 32-byte key to encrypt its replica at rest (ADR-016), or <see langword="null"/> for none. Supply
    /// it from somewhere the browser profile does not keep it (for example fetched from your server after sign-in). A plain
    /// replica opened with a key is sealed in place first; from then on it refuses plain values and opens only with the key.
    /// </param>
    public static IServiceCollection AddBrowserSyncCollection<TDocument>(
        this IServiceCollection services,
        string collection,
        JsonTypeInfo<TDocument> documentType,
        Func<IServiceProvider, string, IBsyncTransport<TDocument>> transport,
        Func<IServiceProvider, CancellationToken, Task<string>>? resolveAccount = null,
        Func<BsyncSessionOptions<TDocument>, BsyncSessionOptions<TDocument>>? configure = null,
        IEnumerable<BsyncIndex<TDocument>>? indexes = null,
        Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? encryptionKey = null)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(documentType);
        ArgumentNullException.ThrowIfNull(transport);
        if (!BsyncIds.IsValid(collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(collection));
        }

        var declared = new BsyncCollection<TDocument>(collection, documentType, BsyncLocalStoreIndexing.Validate(indexes));
        var storage = new IndexedDbClientStorage(encryptionKey);
        return services.AddLocalSyncCollection<TDocument>(
            sp =>
            {
                var options = storage.Configure(sp, declared, new BsyncSessionOptions<TDocument>
                {
                    Cloner = BsyncDocumentCloner.Json(documentType),
                    CreateTransport = account => transport(sp, account),
                    OpenReplica = static (_, _) => throw new InvalidOperationException(),
                });
                return configure is null ? options : configure(options);
            },
            resolveAccount);
    }

    /// <summary>
    /// Keeps the replicas of <see cref="BitBsync.AddBitBsyncServices"/> in IndexedDB (D2): one database
    /// per account, a Web Locks lease per collection so one tab replicates, a peer channel between tabs, and wake-ups on
    /// network and visibility changes. <paramref name="encryptionKey"/> as for <see cref="AddBrowserSyncCollection{TDocument}"/>.
    /// </summary>
    public static BsyncClientBuilder UseIndexedDb(this BsyncClientBuilder builder, Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? encryptionKey = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseStorage(new IndexedDbClientStorage(encryptionKey));
    }

    /// <summary>The browser's part of a session: replica, deletion, lease, peer channel and lifecycle.</summary>
    private sealed class IndexedDbClientStorage(Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? encryptionKey) : BsyncReplicaStorage
    {
        protected override string Host => "browser";

        protected override bool CanDeleteReplica => true;

        protected override async Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken)
        {
            var key = encryptionKey is null ? null : await encryptionKey(services, account, cancellationToken).ConfigureAwait(false);
            return await BsyncIndexedDbLocalStore<TDocument>.OpenAsync(
                services.GetRequiredService<IJSRuntime>(),
                new BsyncIndexedDbStoreOptions { DatabaseName = $"bsync-{account}", Collection = collection.Name, EncryptionKey = key },
                collection.DocumentType,
                collection.Indexes,
                cancellationToken).ConfigureAwait(false);
        }

        protected override async Task<BsyncLocalReplica<TDocument>> CreateReplicaAsync<TDocument>(
            IServiceProvider services,
            string account,
            BsyncCollection<TDocument> collection,
            IBsyncReplicaStore<TDocument> store,
            BsyncReplicaIdentity identity,
            CancellationToken cancellationToken)
        {
            var indexedDb = (BsyncIndexedDbLocalStore<TDocument>)store;

            // Ask the browser not to evict the replica under storage pressure; the answer is reported in
            // BsyncStatus.PersistentStorage (task G3). Browsers may refuse, grant only to installed apps, or
            // ask the user (Firefox): opening never waits for a person, so an unanswered request is "unknown".
            bool? persistent;
            try
            {
                persistent = await indexedDb.RequestPersistenceAsync(cancellationToken).WaitAsync(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is TimeoutException or BsyncLocalStoreUnavailableException)
            {
                persistent = null;
            }

            return new BsyncLocalReplica<TDocument>(store, identity.Incarnation)
            {
                PersistentStorage = persistent,

                // E3: storage pressure in BsyncStatus, and another request for persistence later after a refusal.
                EstimateStorage = indexedDb.EstimateStorageAsync,
                RequestPersistence = async ct => await indexedDb.RequestPersistenceAsync(ct).WaitAsync(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false),
            };
        }

        // Sign-out on a shared device: removes the account's database (every collection in it).
        protected override Task DeleteReplicaAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken) =>
            BsyncIndexedDbLocalStore<TDocument>.DeleteDatabaseAsync(services.GetRequiredService<IJSRuntime>(), $"bsync-{account}", cancellationToken);

        protected override BsyncSessionOptions<TDocument> ConfigureSession<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options) =>
            BrowserSession(services.GetRequiredService<IJSRuntime>(), collection.Name, options);

        /// <summary>The lease and peer channel of a collection's replica between tabs, and the page's wake-ups.</summary>
        private static BsyncSessionOptions<TDocument> BrowserSession<TDocument>(IJSRuntime js, string collection, BsyncSessionOptions<TDocument> options)
            where TDocument : class, IBsyncEntity =>
            options with
            {
                AcquireLease = async (account, cancellationToken) =>
                    await BsyncIndexedDbReplicaLease.TryAcquireAsync(js, $"bsync-{account}-{collection}", cancellationToken).ConfigureAwait(false),

                // Tabs sharing the replica announce their changes and ask the lease holder to push (E1).
                OpenPeerChannel = async (account, cancellationToken) =>
                    await BsyncBrowserPeerChannel.OpenAsync(js, $"bsync-{account}-{collection}", cancellationToken).ConfigureAwait(false),

                // Sync when the network returns or the tab is shown again, and on server hints when offered.
                // E1: visibility changes let a shown tab take the replication lease from a hidden, throttled one.
                AttachLifecycle = async (session, _, cancellationToken) =>
                    await BsyncBrowserLifecycleWatcher.StartAsync(js, session.RequestSync, session.ReportVisibility, cancellationToken).ConfigureAwait(false),
                LiveHints = true,
            };
    }
}
