using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Bit.Bsync;

/// <summary>SQLite replicas for <see cref="BitBsync.AddBitBsyncServices"/> (D2).</summary>
public static partial class BitBsyncStorageSqlite
{
    /// <summary>
    /// Keeps each account's replica of each collection in its own SQLite file under <paramref name="directory"/>
    /// (<c>bsync-{account}-{collection}.db</c>; names that are not plain lowercase file names are hashed). For MAUI, WPF,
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

    /// <summary>
    /// The file a replica of <paramref name="collection"/> for <paramref name="account"/> lives in, under the storage directory.
    /// Only lowercase names are kept as they are: on a case-insensitive file system (Windows, macOS) accounts <c>Alice</c>
    /// and <c>alice</c> would share one file. Other names, and names shaped like a hashed one, are hashed.
    /// </summary>
    public static string FileName(string account, string collection)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(collection);
        static string Safe(string value) => PlainName().IsMatch(value) && !HashedName().IsMatch(value)
            ? value
            : "h" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
        return $"bsync-{Safe(account)}-{Safe(collection)}.db";
    }

    [GeneratedRegex("^[a-z0-9_.]{1,64}$")]
    private static partial Regex PlainName();

    [GeneratedRegex("^h[0-9a-f]{32}$")]
    private static partial Regex HashedName();

    private sealed class SqliteClientStorage(string directory, Func<IServiceProvider, string, CancellationToken, Task<byte[]?>>? encryptionKey, BsyncSqliteDurability durability) : BsyncReplicaStorage
    {
        protected override string Host => "native";

        protected override bool CanDeleteReplica => true;

        protected override async Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(directory);
            var key = encryptionKey is null ? null : await encryptionKey(services, account, cancellationToken).ConfigureAwait(false);
            return await BsyncSqliteLocalStore<TDocument>.OpenAsync(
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
        }

        // Sign-out on a shared device: the session closes the replica first, then its files go. Only this file's pooled
        // connections are closed: SqliteConnection.ClearAllPools would also close connections other replicas and the
        // application's own SQLite (EF Core) are using at that moment, failing their work mid-transaction.
        protected override Task DeleteReplicaAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken) =>
            BsyncSqliteStorePool.DeleteDatabaseAsync(Path.Combine(directory, FileName(account, collection.Name)), cancellationToken);
    }
}
