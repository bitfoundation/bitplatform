using Bit.Bsqlite;

namespace Bit.Bsync;

/// <summary>Options for <see cref="BsyncBsqliteLocalStore{TDocument}"/>.</summary>
public sealed class BsyncBsqliteLocalStoreOptions
{
    /// <summary>
    /// Returns the open connection of the Bsqlite database the replica lives in, for example
    /// <c>async ct =&gt; (await database.OpenAsync(ct)).Connection</c> for a <see cref="BsqliteDatabase"/>. It is called before
    /// every operation, so a database that was closed and opened again (a restore, a backend migration) is picked up; the
    /// store re-checks its tables on a connection it has not seen. The store never closes the connection.
    /// </summary>
    public required Func<CancellationToken, ValueTask<BsqliteConnection>> Connection { get; init; }

    /// <summary>
    /// Collection name. Several collections, and the application's own tables, may share one database; each collection
    /// has its own records, checkpoint, generation and clock high-water mark.
    /// </summary>
    public string Collection { get; init; } = "default";

    /// <summary>
    /// The account the replica belongs to, or <see langword="null"/> for none. Each account's replica of a collection is
    /// kept apart in the same tables, with a replica identity of its own, and is deleted on its own by
    /// <see cref="BitBsyncStorageBsqlite.DeleteReplicaAsync"/>. Without an account the layout is exactly the SQLite store's
    /// (<c>Bit.Bsync.Storage.Sqlite</c>): the replica identity belongs to the database.
    /// </summary>
    public string? Account { get; init; }
}
