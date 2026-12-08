using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Bit.Bsync;

/// <summary>SQLite replicas for <see cref="BitBsync.AddBitBsyncServices"/> (D2).</summary>
public static partial class BitBsyncStorageSqlite
{
    /// <summary>
    /// Keeps each account's replica of each collection in its own SQLite file under <paramref name="directory"/>
    /// (<c>bsync-{account}-{collection}.db</c>; accounts that are not plain file names are hashed). For MAUI, WPF,
    /// WinForms, Avalonia, console and service hosts. <paramref name="encryptionKey"/> returns a 32-byte key to encrypt
    /// a replica with SQLCipher (the app must reference an SQLCipher build), or <see langword="null"/> for none.
    /// </summary>
    public static BsyncClientBuilder UseSqlite(
        this BsyncClientBuilder builder,
        string directory,
        Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? encryptionKey = null,
        BsyncSqliteDurability durability = BsyncSqliteDurability.Full)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(directory);
        return builder.UseStorage(new SqliteClientStorage(directory, encryptionKey, durability));
    }

    /// <summary>The file a replica of <paramref name="collection"/> for <paramref name="account"/> lives in, under the storage directory.</summary>
    public static string FileName(string account, string collection)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(collection);
        static string Safe(string value) => PlainName().IsMatch(value)
            ? value
            : "h" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
        return $"bsync-{Safe(account)}-{Safe(collection)}.db";
    }

    [GeneratedRegex("^[A-Za-z0-9_.]{1,64}$")]
    private static partial Regex PlainName();

    private sealed class SqliteClientStorage(string directory, Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? encryptionKey, BsyncSqliteDurability durability) : IBsyncClientStorage
    {
        public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
            where TDocument : class, IBsyncEntity =>
            options with
            {
                Host = "native",
                OpenReplica = async (account, cancellationToken) =>
                {
                    Directory.CreateDirectory(directory);
                    var key = encryptionKey is null ? null : await encryptionKey(services, account, cancellationToken).ConfigureAwait(false);
                    var store = await BsyncSqliteLocalStore<TDocument>.OpenAsync(
                        new BsyncSqliteLocalStoreOptions
                        {
                            DataSource = Path.Combine(directory, FileName(account, collection.Name)),
                            Collection = collection.Name,
                            Durability = durability,
                            EncryptionKey = key,
                        },
                        collection.DocumentType,
                        collection.Indexes,
                        cancellationToken).ConfigureAwait(false);
                    var identity = await store.GetReplicaIdentityAsync(cancellationToken).ConfigureAwait(false);
                    return new BsyncLocalReplica<TDocument>(store, identity.Incarnation);
                },

                // Sign-out on a shared device: the session closes the replica first, then its files go.
                DeleteReplica = (account, _) =>
                {
                    var path = Path.Combine(directory, FileName(account, collection.Name));
                    SqliteConnection.ClearAllPools();
                    foreach (var file in new[] { path, path + "-wal", path + "-shm" })
                    {
                        File.Delete(file);
                    }

                    return Task.CompletedTask;
                },
            };
    }
}
