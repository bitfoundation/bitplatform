using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>IndexedDB replicas for Blazor WebAssembly and PWAs (D2).</summary>
public static class BitBsyncStorageIndexedDb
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
    /// <param name="encryptionKey">As <see cref="BsyncIndexedDbOptions.EncryptionKey"/>.</param>
    /// <param name="storage">
    /// The rest of <see cref="BsyncIndexedDbOptions"/>: the tab lease, the wake-ups and the persistence request, all on by
    /// default. Its <see cref="BsyncIndexedDbOptions.EncryptionKey"/> is ignored in favour of <paramref name="encryptionKey"/>.
    /// </param>
    public static IServiceCollection AddBrowserSyncCollection<TDocument>(
        this IServiceCollection services,
        string collection,
        JsonTypeInfo<TDocument> documentType,
        Func<IServiceProvider, string, IBsyncTransport<TDocument>> transport,
        Func<IServiceProvider, CancellationToken, Task<string>>? resolveAccount = null,
        Func<BsyncSessionOptions<TDocument>, BsyncSessionOptions<TDocument>>? configure = null,
        IEnumerable<BsyncIndex<TDocument>>? indexes = null,
        Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? encryptionKey = null,
        Action<BsyncIndexedDbOptions>? storage = null)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(documentType);
        ArgumentNullException.ThrowIfNull(transport);
        if (!BsyncIds.IsValid(collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(collection));
        }

        var options = new BsyncIndexedDbOptions();
        storage?.Invoke(options);
        options.EncryptionKey = encryptionKey;
        var declared = new BsyncCollection<TDocument>(collection, documentType, BsyncLocalStoreIndexing.Validate(indexes));
        var replicas = new IndexedDbClientStorage(options);
        var features = Features(options).ToArray();
        return services.AddLocalSyncCollection<TDocument>(
            sp =>
            {
                var session = replicas.Configure(sp, declared, new BsyncSessionOptions<TDocument>
                {
                    Cloner = BsyncDocumentCloner.Json(documentType),
                    CreateTransport = account => transport(sp, account),
                    OpenReplica = static (_, _) => throw new InvalidOperationException(),
                    LiveHints = true,
                });
                foreach (var feature in features)
                {
                    session = feature.Configure(sp, declared, session);
                }

                return configure is null ? session : configure(session);
            },
            resolveAccount);
    }

    /// <summary>
    /// Keeps the replicas of <see cref="BitBsync.AddBitBsyncServices"/> in IndexedDB (D2): one database per account
    /// (<c>bsync-{account}</c>). Unless <paramref name="configure"/> turns them off it also adds
    /// <see cref="BitBsyncBlazor.UseBrowserTabCoordination"/> (a Web Locks lease per collection so one tab replicates, and
    /// a peer channel between tabs) and <see cref="BitBsyncBlazor.UseBrowserLifecycle"/> (wake-ups on network and
    /// visibility changes), and always <see cref="BitBsyncBlazor.UseBrowserPersistence"/> (the storage estimate, and the
    /// persistence request unless turned off). All three come from Bit.Bsync.Blazor and work with any storage; call
    /// <see cref="BsyncClientBuilder.RemoveSessionFeature"/> after this to drop one.
    /// </summary>
    public static BsyncClientBuilder UseIndexedDb(this BsyncClientBuilder builder, Action<BsyncIndexedDbOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = new BsyncIndexedDbOptions();
        configure?.Invoke(options);
        builder.UseStorage(new IndexedDbClientStorage(options));
        foreach (var feature in Features(options))
        {
            builder.AddSessionFeature(feature);
        }

        return builder;
    }

    private static IEnumerable<IBsyncSessionFeature> Features(BsyncIndexedDbOptions options)
    {
        if (options.TabCoordination)
        {
            yield return BsyncBrowserTabCoordinationFeature.Instance;
        }

        if (options.Lifecycle)
        {
            yield return BsyncBrowserLifecycleFeature.Instance;
        }

        yield return options.RequestPersistence ? BsyncBrowserPersistenceFeature.Instance : BsyncBrowserPersistenceFeature.ReportOnly;
    }

    /// <summary>The browser's replica: the account's IndexedDB database and its deletion.</summary>
    private sealed class IndexedDbClientStorage(BsyncIndexedDbOptions options) : BsyncReplicaStorage
    {
        private readonly Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? _encryptionKey = options.EncryptionKey;

        protected override string Host => "browser";

        protected override bool CanDeleteReplica => true;

        protected override async Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken)
        {
            var key = _encryptionKey is null ? null : await _encryptionKey(services, account, cancellationToken).ConfigureAwait(false);
            return await BsyncIndexedDbLocalStore<TDocument>.OpenAsync(
                services.GetRequiredService<IJSRuntime>(),
                new BsyncIndexedDbStoreOptions { DatabaseName = $"bsync-{account}", Collection = collection.Name, EncryptionKey = key },
                collection.DocumentType,
                collection.Indexes,
                cancellationToken).ConfigureAwait(false);
        }

        // Removes this collection's replica from the account's database, as the contract asks (other collections of the
        // account keep theirs); the database goes with the last one, so sign-out on a shared device (every collection's
        // replica deleted) still leaves nothing behind. Stores of the collection that other tabs opened before can no longer
        // write it (their writes fail with "closed"), so a tab still running the signed-out account's replica cannot bring
        // its data back.
        protected override Task DeleteReplicaAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken)
        {
            var store = new BsyncIndexedDbStoreOptions { DatabaseName = $"bsync-{account}", Collection = collection.Name };
            return BsyncIndexedDbLocalStore<TDocument>.DeleteCollectionAsync(
                services.GetRequiredService<IJSRuntime>(), store.DatabaseName, store.Collection, store.BlockedTimeout, cancellationToken);
        }
    }
}
