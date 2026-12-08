using Bit.Bsqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bit.Bsync;

/// <summary>Bsqlite replicas for <see cref="BitBsync.AddBitBsyncServices"/> (D2, port plan O8).</summary>
public static class BitBsyncStorageBsqlite
{
    /// <summary>
    /// Keeps each account's replica of each collection in the application's Bit.Bsqlite database, in Bsync's own tables
    /// (<c>bs_meta</c>, <c>bs_records</c>, <c>bs_index</c>) next to the application's: in the browser on whichever backend
    /// Bsqlite chose for it (OPFS, IndexedDB, Cache Storage, memory), and in a SQLite file on the device in Blazor Hybrid. Call
    /// <c>AddBitBsqliteServices(... .AddDatabase("app.db"))</c> as well; <paramref name="databaseName"/> names the database when
    /// it adds more than one. The application's own tables must not be named <c>bs_*</c>, and nothing else in that database may
    /// set <c>PRAGMA user_version</c>, where Bsync keeps its schema version (EF Core does not use it).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Bsync opens the database in a service scope of its own, so it has a session of its own on it (in the browser a worker
    /// of its own, as a second tab has), closed whenever no replica is open. Close the replicas first
    /// (<see cref="BsyncSession{TDocument}.StopAsync"/> or <see cref="BsyncSession{TDocument}.DeleteReplicaAsync"/>) before
    /// the application deletes or restores the database with <c>BsqliteDatabase.DeleteAsync</c>/<c>RestoreAsync</c>.
    /// </para>
    /// <para>
    /// There is no lease between tabs: every tab with the app open replicates, each update a transaction of its own. Each
    /// account's replica has its own replica identity, and <see cref="BsyncSession{TDocument}.DeleteReplicaAsync"/> deletes
    /// the account's rows of that collection, not the database.
    /// </para>
    /// </remarks>
    public static BsyncClientBuilder UseBsqlite(this BsyncClientBuilder builder, string? databaseName = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (databaseName is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);
        }

        var key = new ReplicaDatabaseKey(databaseName);
        builder.Services.TryAddKeyedSingleton(key, (services, _) => new BsyncBsqliteReplicaDatabase(services, databaseName));
        return builder.UseStorage(new BsqliteClientStorage(key));
    }

    /// <summary>
    /// Deletes the replica of <paramref name="collection"/> for <paramref name="account"/> (or for none) from a Bsqlite
    /// database: its records, index rows, cursor and, for an account, its replica identity. The database and every other
    /// table stay. Close the stores of that replica first. Succeeds when there is nothing to delete.
    /// </summary>
    public static Task DeleteReplicaAsync(BsqliteConnection connection, string collection, string? account = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (!BsyncIds.IsValid(collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(collection));
        }

        return BsyncBsqliteConnections.DeleteScopeAsync(connection, BsyncBsqliteConnections.Scope(account, collection), cancellationToken);
    }

    /// <summary>The service key of the replica database of one <c>UseBsqlite</c> database name.</summary>
    private sealed record ReplicaDatabaseKey(string? DatabaseName);

    private sealed class BsqliteClientStorage(ReplicaDatabaseKey key) : IBsyncClientStorage
    {
        public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
            where TDocument : class, IBsyncEntity
        {
            var database = services.GetRequiredKeyedService<BsyncBsqliteReplicaDatabase>(key);
            return options with
            {
                Host = OperatingSystem.IsBrowser() ? "browser" : "native",
                OpenReplica = async (account, cancellationToken) =>
                {
                    var store = await database.OpenStoreAsync(account, collection, cancellationToken).ConfigureAwait(false);
                    try
                    {
                        var identity = await store.GetReplicaIdentityAsync(cancellationToken).ConfigureAwait(false);
                        return new BsyncLocalReplica<TDocument>(store, identity.Incarnation);
                    }
                    catch
                    {
                        await store.DisposeAsync().ConfigureAwait(false);
                        throw;
                    }
                },

                // Sign-out on a shared device: the session closes the replica first, then its rows go.
                DeleteReplica = (account, cancellationToken) => database.DeleteReplicaAsync(account, collection.Name, cancellationToken),
            };
        }
    }
}
