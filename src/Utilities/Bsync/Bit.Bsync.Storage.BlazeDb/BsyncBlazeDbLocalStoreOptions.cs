using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>Options for <see cref="BsyncBlazeDbLocalStore{TDocument}"/>.</summary>
public sealed class BsyncBlazeDbLocalStoreOptions
{
    /// <summary>
    /// The open, writable BlazeDb database the replica lives in, opened with Bsync's tables
    /// (<see cref="BitBsyncStorageBlazeDb.AddBsyncReplicaTables"/>). The store never disposes it. Bsync's operations on one
    /// database take turns with each other; on a multi-threaded host, nothing else may read or write the database on another
    /// thread meanwhile (BlazeDb's threading model).
    /// </summary>
    public required BlazeDbDatabase Database { get; init; }

    /// <summary>
    /// Collection name. Several collections may share one database; each has its own records, cursor, clock high-water
    /// mark and replica identity.
    /// </summary>
    public string Collection { get; init; } = "default";

    /// <summary>When a write is acknowledged. Default <see cref="BsyncBlazeDbDurability.Flushed"/>.</summary>
    public BsyncBlazeDbDurability Durability { get; init; } = BsyncBlazeDbDurability.Flushed;

    /// <summary>
    /// Multi-tab mode, on a follower's private copy: each write's rows go to the writer tab instead of storage; false (a
    /// row changed since it was read) takes the write back and throws <see cref="BsyncBlazeDbForwardConflictException"/>.
    /// </summary>
    internal Func<BsyncBlazeDbChangeSet, CancellationToken, Task<bool>>? Forward { get; init; }
}
