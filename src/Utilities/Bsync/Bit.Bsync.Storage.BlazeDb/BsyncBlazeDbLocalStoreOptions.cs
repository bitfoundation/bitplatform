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
    /// Multi-tab mode, on a follower's read-only replica inside a speculative BlazeDb transaction whose turn on the database
    /// the caller holds (<see cref="BsyncBlazeDbTabHub.SpeculateAsync"/>): the store takes no turn of its own, and each
    /// write's touched rows are added here instead of being flushed; the caller rolls the transaction back and sends them
    /// to the writer tab.
    /// </summary>
    internal List<BsyncBlazeDbChangeSet>? Capture { get; init; }
}
