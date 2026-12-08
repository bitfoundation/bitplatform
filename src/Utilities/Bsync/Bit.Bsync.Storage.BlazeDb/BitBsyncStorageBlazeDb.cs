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
        builder.Services.TryAddKeyedSingleton(key, (services, _) => new BsyncBlazeDbAccountDatabases(services, options));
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
    /// The name of <paramref name="account"/>'s database: <c>bsync-blazedb-{account}</c>, the OPFS folder, IndexedDB database
    /// (<c>blazedb:</c> prefixed) or folder under <see cref="BsyncBlazeDbOptions.Directory"/>. Accounts that are not plain
    /// file names are hashed.
    /// </summary>
    public static string DatabaseName(string account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return "bsync-blazedb-" + (PlainName().IsMatch(account)
            ? account
            : "h" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(account)))[..32]);
    }

    [GeneratedRegex("^[A-Za-z0-9_-][A-Za-z0-9_.-]{0,63}$")]
    private static partial Regex PlainName();

    /// <summary>The service key of the databases of one <c>UseBlazeDb</c> call.</summary>
    private sealed class DatabasesKey;

    private sealed class BlazeDbClientStorage(DatabasesKey key) : BsyncReplicaStorage
    {
        protected override string Host => OperatingSystem.IsBrowser() ? "browser" : "native";

        protected override bool CanDeleteReplica => true;

        protected override async Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken) =>
            await services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key).OpenStoreAsync(account, collection, cancellationToken).ConfigureAwait(false);

        // Sign-out on a shared device: the session closes the replica first, then its rows (and the empty database) go.
        protected override Task DeleteReplicaAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken) =>
            services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key).DeleteReplicaAsync(account, collection.Name, cancellationToken);

        protected override async Task<BsyncLocalReplica<TDocument>> CreateReplicaAsync<TDocument>(
            IServiceProvider services,
            string account,
            BsyncCollection<TDocument> collection,
            IBsyncReplicaStore<TDocument> store,
            BsyncReplicaIdentity identity,
            CancellationToken cancellationToken)
        {
            var replica = new BsyncLocalReplica<TDocument>(store, identity.Incarnation);
            if (!OperatingSystem.IsBrowser() || services.GetRequiredKeyedService<BsyncBlazeDbAccountDatabases>(key).Options.Backend == BsyncBlazeDbBackend.InMemory)
            {
                return replica;
            }

            // E3, as the IndexedDB store: ask the browser not to evict the origin's storage (OPFS and IndexedDB alike), report
            // the answer, and estimate the quota. Opening never waits for a person: an unanswered request is "unknown".
            var database = ((BsyncBlazeDbLocalStore<TDocument>)store).Database;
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
                EstimateStorage = async ct => await database.GetStorageQuotaAsync(ct).ConfigureAwait(false) is { } quota
                    ? new BsyncStorageEstimate(quota.UsageBytes, quota.QuotaBytes)
                    : null,
                RequestPersistence = RequestPersistenceAsync,
            };
        }

        private static async Task<bool> RequestPersistenceAsync(CancellationToken cancellationToken) =>
            OperatingSystem.IsBrowser()
            && await BlazeDbOpfsStorage.RequestPersistenceAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
    }
}
