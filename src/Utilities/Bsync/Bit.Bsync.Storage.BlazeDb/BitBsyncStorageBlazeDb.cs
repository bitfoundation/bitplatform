using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Bit.BlazeDb;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bit.Bsync;

/// <summary>BlazeDb replicas for <see cref="BitBsync.AddBitBsyncServices"/> (D2, port plan O19).</summary>
public static partial class BitBsyncStorageBlazeDb
{
    /// <summary>
    /// Keeps each account's replicas in a Bit.BlazeDb database of their own (<see cref="DatabaseName"/>), every collection of
    /// the account in Bsync's tables there: in the browser on OPFS, or IndexedDB where OPFS cannot be written; in files under
    /// <see cref="BsyncBlazeDbOptions.Directory"/> in Blazor Hybrid, MAUI, WPF, WinForms and console hosts. Rows live in
    /// memory and every write is flushed to storage before it is acknowledged (<see cref="BsyncBlazeDbOptions.Durability"/>);
    /// <see cref="BsyncBlazeDbOptions.EncryptionKey"/> encrypts a database at rest.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One tab or process holds an account's replica at a time. BlazeDb lets one writer hold a database (a Web Lock in the
    /// browser, a lock file elsewhere), and a Bsync replica writes, so the database is opened when the first of the account's
    /// collections opens and closed, its lock released, when the last one closes. Opening it while another tab holds it waits
    /// up to <see cref="BsyncBlazeDbOptions.LockTimeout"/>, then fails with <see cref="BsyncLocalStoreUnavailableException"/>
    /// (<c>blocked</c>); the next operation tries again. The tab that holds it replicates, with no lease between tabs.
    /// With <see cref="BsyncBlazeDbOptions.MultiTab"/> every tab opens it instead: the tab holding BlazeDb's writer lock
    /// replicates and applies the other tabs' writes, which read a replica of the database, and another tab takes over when
    /// it closes.
    /// </para>
    /// <para>
    /// In Blazor WebAssembly add <c>UseBrowserLifecycle()</c> (Bit.Bsync.Blazor) to sync as soon as the network returns or
    /// the tab is shown again. <c>UseBrowserTabCoordination()</c> is not needed: without multi-tab mode one tab holds the
    /// replica at a time, and with it the tabs coordinate through the database's own lease and channel (which that feature
    /// leaves in place).
    /// </para>
    /// <para>
    /// <see cref="BsyncSession{TDocument}.DeleteReplicaAsync"/> deletes the account's rows of that collection, and the account's
    /// database once nothing is left in it and none of its replicas is open. The whole replica is held in memory while it is
    /// open, which suits the replicas of one user's application; for very large replicas prefer IndexedDB or SQLite.
    /// </para>
    /// </remarks>
    public static BsyncClientBuilder UseBlazeDb(this BsyncClientBuilder builder, Action<BsyncBlazeDbOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = new BsyncBlazeDbOptions();
        configure?.Invoke(options);
        if (options.LockTimeout < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(configure), "LockTimeout must not be negative.");
        }

        if (options.Directory is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(options.Directory, nameof(configure));
        }

        var key = new DatabasesKey();
        builder.Services.TryAddKeyedSingleton(key, (services, _) => new BsyncBlazeDbAccountDatabases(services, options, () => builder.CollectionNames));
        builder.Services.AddSingleton(services => services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key));
        return builder.UseStorage(new BlazeDbClientStorage(key));
    }

    /// <summary>
    /// Registers Bsync's tables (<c>bsync_records</c>, <c>bsync_index</c>, <c>bsync_meta</c>) on a database being configured,
    /// so <see cref="BsyncBlazeDbLocalStore{TDocument}"/> can keep replicas in it next to the application's own tables. The
    /// application's tables must not use those names.
    /// </summary>
    public static BlazeDbDatabaseOptions AddBsyncReplicaTables(this BlazeDbDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options
            .AddTable(BsyncBlazeDbRecordRow.Table)
            .AddTable(BsyncBlazeDbIndexRow.Table)
            .AddTable(BsyncBlazeDbMetaRow.Table);
    }

    /// <summary>
    /// Registers Bsync's orchestration table (<c>bsync_orchestration</c>) on a database being configured, so
    /// <see cref="BsyncBlazeDbOrchestrationStore"/> can keep accounts' orchestration metadata (attachments, offline packages,
    /// workflows, read models, the account catalog) in it, next to the replicas and the application's own tables. The
    /// application's tables must not use that name.
    /// </summary>
    public static BlazeDbDatabaseOptions AddBsyncOrchestrationTables(this BlazeDbDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.AddTable(BsyncBlazeDbOrchestrationRow.Table);
    }

    /// <summary>
    /// Deletes the replica of <paramref name="collection"/> from a BlazeDb database: its records, index entries, cursor and
    /// replica identity, in one transaction flushed to storage. Every other row stays. Close the stores of that replica
    /// first. Succeeds when there is nothing to delete.
    /// </summary>
    public static async Task DeleteReplicaAsync(BlazeDbDatabase database, string collection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(database);
        if (!BsyncIds.IsValid(collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(collection));
        }

        var tables = BsyncBlazeDbTables.Of(database);
        await tables.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            database.RunInTransaction(() => tables.DeleteCollection(collection));
            await database.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            tables.Gate.Release();
        }
    }

    /// <summary>
    /// Encrypts <paramref name="account"/>'s replicas with <paramref name="newKey"/> instead of <paramref name="currentKey"/>,
    /// in place (<see cref="UseBlazeDb"/> with <see cref="BsyncBlazeDbOptions.EncryptionKey"/>), for example when the user
    /// registers another passkey. Unsynced changes stay. Close the account's replicas first, in every tab
    /// (<see cref="BsyncSession{TDocument}.StopAsync"/>, <see cref="BsyncCoordinator.CloseAccountAsync"/>), and return
    /// <paramref name="newKey"/> from <see cref="BsyncBlazeDbOptions.EncryptionKey"/> afterwards.
    /// </summary>
    /// <remarks>
    /// Needs room for a second copy of the database while it runs. Interrupted (the tab closed, a crash), the database opens
    /// with one of the two keys, never with neither: keep both until this returned, and call it again with the same keys. A
    /// plain database needs no call: opening it with a key encrypts it. When <see cref="UseBlazeDb"/> was called several
    /// times, the account's database of each call that has an <see cref="BsyncBlazeDbOptions.EncryptionKey"/> gets the new key;
    /// if one fails, the others are still changed, the failure is thrown, and the call can be repeated.
    /// </remarks>
    /// <exception cref="BsyncLocalStoreUnavailableException">
    /// <c>key</c>: <paramref name="currentKey"/> does not open the database, or it is not encrypted. <c>blocked</c>: the
    /// account's replica is open here, or in another tab or process. <c>quota</c>: there is no room for the second copy.
    /// </exception>
    public static async Task RotateBlazeDbKeyAsync(this IServiceProvider services, string account, byte[] currentKey, byte[] newKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(account);
        ArgumentNullException.ThrowIfNull(currentKey);
        ArgumentNullException.ThrowIfNull(newKey);
        if (currentKey.Length != 32 || newKey.Length != 32)
        {
            throw new ArgumentException("An encryption key is 32 bytes (256 bits).");
        }

        if (currentKey.AsSpan().SequenceEqual(newKey))
        {
            throw new ArgumentException("The new key must differ from the current one.", nameof(newKey));
        }

        var registered = services.GetServices<BsyncBlazeDbAccountDatabases>().ToList();
        if (registered.Count == 0)
        {
            throw new InvalidOperationException("No BlazeDb storage is registered (UseBlazeDb).");
        }

        // Without a key a database is plain, which only an application without any encrypted one asks to change: it is told so.
        var encrypted = registered.Where(databases => databases.Options.EncryptionKey is not null).ToList();
        ExceptionDispatchInfo? failure = null;
        foreach (var databases in encrypted.Count > 0 ? encrypted : registered)
        {
            try
            {
                await databases.RotateKeyAsync(account, currentKey, newKey, cancellationToken).ConfigureAwait(false);
            }
            catch (BsyncLocalStoreUnavailableException error)
            {
                failure ??= ExceptionDispatchInfo.Capture(error);
            }
        }

        failure?.Throw();
    }

    /// <summary>
    /// The name of <paramref name="account"/>'s database: <c>bsync-blazedb-{account}</c>, the OPFS folder, IndexedDB database
    /// (<c>blazedb:</c> prefixed) or folder under <see cref="BsyncBlazeDbOptions.Directory"/>. Only plain lowercase names
    /// are kept as they are: in a folder on a case-insensitive file system (Windows, macOS) accounts <c>Alice</c> and
    /// <c>alice</c> would share one database, and Windows drops a trailing dot. Other accounts, and names shaped like a
    /// hashed one, are hashed.
    /// </summary>
    public static string DatabaseName(string account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return "bsync-blazedb-" + (PlainName().IsMatch(account) && !HashedName().IsMatch(account)
            ? account
            : "h" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(account)))[..32]);
    }

    [GeneratedRegex("^[a-z0-9_-](?:[a-z0-9_.-]{0,62}[a-z0-9_-])?$")]
    private static partial Regex PlainName();

    [GeneratedRegex("^h[0-9a-f]{32}$")]
    private static partial Regex HashedName();

    /// <summary>The service key of the databases of one <c>UseBlazeDb</c> call.</summary>
    private sealed class DatabasesKey;

    /// <summary>Multi-tab mode: this tab holds the writer lock, which it keeps until its database closes.</summary>
    private sealed class WriterLease : IAsyncDisposable
    {
        public static readonly WriterLease Instance = new();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class BlazeDbClientStorage(DatabasesKey key) : BsyncReplicaStorage
    {
        protected override string Host => OperatingSystem.IsBrowser() ? "browser" : "native";

        protected override bool CanDeleteReplica => true;

        /// <summary>
        /// Multi-tab mode: the replication lease is BlazeDb's writer lock (a follower takes it over when the writer tab
        /// closes), and the sessions' peer signals travel on the database's own channel, after a follower's replica reloads.
        /// </summary>
        protected override BsyncSessionOptions<TDocument> ConfigureSession<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
        {
            var databases = services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key);
            if (!databases.MultiTab)
            {
                return options;
            }

            return options with
            {
                AcquireLease = async (account, cancellationToken) =>
                    await databases.HubAsync(account, cancellationToken).ConfigureAwait(false) is { } hub
                        && await hub.TryBecomeWriterAsync(cancellationToken).ConfigureAwait(false)
                        ? WriterLease.Instance
                        : null,
                OpenPeerChannel = async (account, cancellationToken) =>
                    await databases.HubAsync(account, cancellationToken).ConfigureAwait(false) is { } hub
                        ? new BsyncBlazeDbTabPeerChannel(hub, collection.Name)
                        : null,
            };
        }

        protected override async Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken) =>
            await services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key).OpenStoreAsync(account, collection, cancellationToken).ConfigureAwait(false);

        // Sign-out on a shared device: the session closes the replica first, then its rows (and the empty database) go.
        protected override Task DeleteReplicaAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken) =>
            services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key).DeleteReplicaAsync(account, collection.Name, cancellationToken);

        // Deleting the whole account: an encrypted database goes without its key.
        protected override Task<IReadOnlyCollection<string>> DeleteReplicasAsync(IServiceProvider services, string account, IReadOnlyCollection<string> collections, CancellationToken cancellationToken) =>
            services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key).DeleteReplicasAsync(account, collections, cancellationToken);

        protected override async Task<BsyncLocalReplica<TDocument>> CreateReplicaAsync<TDocument>(
            IServiceProvider services,
            string account,
            BsyncCollection<TDocument> collection,
            IBsyncReplicaStore<TDocument> store,
            BsyncReplicaIdentity identity,
            CancellationToken cancellationToken)
        {
            var replica = new BsyncLocalReplica<TDocument>(store, identity.Incarnation);
            var options = services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key).Options;
            if (!OperatingSystem.IsBrowser() || options.Backend == BsyncBlazeDbBackend.InMemory)
            {
                return replica;
            }

            // E3, as the IndexedDB store: estimate the quota, ask the browser not to evict the origin's storage (OPFS and
            // IndexedDB alike) unless the app opted out, and report the answer. Opening never waits for a person: an unanswered
            // request is "unknown".
            var database = store switch
            {
                BsyncBlazeDbTabStore<TDocument> shared => shared.Database,
                _ => ((BsyncBlazeDbLocalStore<TDocument>)store).Database,
            };
            replica = replica with
            {
                EstimateStorage = async ct => await database.GetStorageQuotaAsync(ct).ConfigureAwait(false) is { } quota
                    ? new BsyncStorageEstimate(quota.UsageBytes, quota.QuotaBytes)
                    : null,
            };
            if (!options.RequestPersistence)
            {
                return replica;
            }

            bool? persistent;
            try
            {
                persistent = await RequestPersistenceAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is TimeoutException or System.Runtime.InteropServices.JavaScript.JSException)
            {
                persistent = null;
            }

            return replica with
            {
                PersistentStorage = persistent,
                RequestPersistence = RequestPersistenceAsync,
            };
        }

        private static async Task<bool> RequestPersistenceAsync(CancellationToken cancellationToken) =>
            OperatingSystem.IsBrowser()
            && await BlazeDbOpfsStorage.RequestPersistenceAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
    }
}
