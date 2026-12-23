using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// One record of one collection, as a row of the <c>bsync_records</c> table: the same fields as a record row of the SQLite
/// store, with the documents as JSON text written by the collection's <c>JsonTypeInfo</c>. A document equal to
/// <see cref="Current"/> is stored once, with a flag. Rows are replaced, never changed in place.
/// </summary>
/// <remarks>
/// The field numbers are pinned: they are what identifies a field on storage. The computed properties are index-only (not
/// stored): <see cref="PendingCollection"/> orders the pushable records, the others count and list issues per collection.
/// </remarks>
[BlazeDbTable("bsync_records")]
[BlazeDbCompoundOrderedIndex("ById", nameof(Collection), nameof(Id))]
[BlazeDbCompoundOrderedIndex("Pending", nameof(PendingCollection), nameof(UpdatedAt), nameof(Id))]
[BlazeDbCompoundIndex("Dirty", nameof(Collection), nameof(IsDirty))]
[BlazeDbCompoundIndex("Live", nameof(Collection), nameof(IsLive))]
internal sealed partial class BsyncBlazeDbRecordRow
{
    /// <summary><c>{collection}\u001f{id}</c>.</summary>
    [BlazeDbKey, BlazeDbField(1)] public string Key { get; init; } = "";

    [BlazeDbField(2)] public string Collection { get; init; } = "";

    [BlazeDbField(3)] public string Id { get; init; } = "";

    [BlazeDbField(4)] public string Current { get; init; } = "";

    /// <summary><see cref="BsyncHlcTimestamp.Encode"/> of the current document's timestamp, which sorts as the timestamps do.</summary>
    [BlazeDbField(5)] public string UpdatedAt { get; init; } = "";

    [BlazeDbField(6)] public bool Deleted { get; init; }

    [BlazeDbField(7)] public string? Base { get; init; }

    [BlazeDbField(8)] public bool BaseSame { get; init; }

    [BlazeDbField(9)] public long? BaseVersion { get; init; }

    [BlazeDbField(10)] public bool IsDirty { get; init; }

    [BlazeDbField(11)] public long LocalRevision { get; init; }

    [BlazeDbField(12)] public string? PendingId { get; init; }

    [BlazeDbField(13)] public long? PendingRevision { get; init; }

    [BlazeDbField(14)] public long? PendingBase { get; init; }

    [BlazeDbField(15)] public string? PendingPayload { get; init; }

    [BlazeDbField(16)] public bool PayloadSame { get; init; }

    [BlazeDbField(17)] public long? RejectionRevision { get; init; }

    [BlazeDbField(18)] public string? RejectionCode { get; init; }

    [BlazeDbField(19)] public string? RejectionMessage { get; init; }

    [BlazeDbField(20)] public string? RejectionArguments { get; init; }

    [BlazeDbField(21)] public string? Observed { get; init; }

    [BlazeDbField(22)] public bool ObservedSame { get; init; }

    [BlazeDbField(23)] public long? ObservedVersion { get; init; }

    [BlazeDbField(24)] public long Generation { get; init; }

    [BlazeDbField(25)] public bool Missing { get; init; }

    [BlazeDbField(26)] public string? ConflictServer { get; init; }

    [BlazeDbField(27)] public long? ConflictServerVersion { get; init; }

    [BlazeDbField(28)] public string? ConflictLocal { get; init; }

    [BlazeDbField(29)] public string? ConflictBase { get; init; }

    [BlazeDbField(30)] public string? GroupId { get; init; }

    [BlazeDbField(31)] public string? GroupMembers { get; init; }

    [BlazeDbField(32)] public string? PendingGroup { get; init; }

    [BlazeDbField(33)] public int? PendingGroupSize { get; init; }

    /// <summary>Undecided local changes of earlier conflicts (<see cref="BsyncConflict{TDocument}.Earlier"/>): a JSON array of documents, or null.</summary>
    [BlazeDbField(34)] public string? ConflictEarlier { get; init; }

    /// <summary><see cref="BsyncRecord{TDocument}.SentGeneration"/>; absent in rows written before it (a pending operation then counts as sent).</summary>
    [BlazeDbField(35)] public long? SentGeneration { get; init; }

    /// <summary><see cref="BsyncRecord{TDocument}.ConfirmedRevision"/>; absent in rows written before it.</summary>
    [BlazeDbField(36)] public long? ConfirmedRevision { get; init; }

    /// <summary>The collection while the record is pushable (dirty, not rejected), otherwise null: the pending queue.</summary>
    public string? PendingCollection => IsDirty && RejectionCode is null ? Collection : null;

    /// <summary>Whether the record is a live, visible document (counted by <c>CountLiveAsync</c> and indexed).</summary>
    public bool IsLive => !Missing && !Deleted;

    /// <summary>The collection while the record keeps a conflict, otherwise null.</summary>
    [BlazeDbIndex] public string? ConflictCollection => ConflictServer is null ? null : Collection;

    /// <summary>The collection while the record keeps a rejection, otherwise null.</summary>
    [BlazeDbIndex] public string? RejectedCollection => RejectionCode is null ? null : Collection;
}
