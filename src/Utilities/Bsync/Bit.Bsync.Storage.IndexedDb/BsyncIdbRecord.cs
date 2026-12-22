
namespace Bit.Bsync;

/// <summary>Serialized form of one record in IndexedDB. 64-bit numbers are strings.</summary>
internal sealed class BsyncIdbRecord
{
    public string Id { get; set; } = string.Empty;

    public string? Stamp { get; set; }

    public string Current { get; set; } = string.Empty;

    public string UpdatedAt { get; set; } = string.Empty;

    public bool Deleted { get; set; }

    public string? Base { get; set; }

    public string? BaseVersion { get; set; }

    public bool IsDirty { get; set; }

    public string LocalRevision { get; set; } = "0";

    public string? PendingId { get; set; }

    public string? PendingRevision { get; set; }

    public string? PendingBaseVersion { get; set; }

    public string? PendingPayload { get; set; }

    public string? RejectionRevision { get; set; }

    public string? RejectionCode { get; set; }

    public string? RejectionMessage { get; set; }

    public Dictionary<string, string>? RejectionArguments { get; set; }

    public string? Observed { get; set; }

    public string? ObservedVersion { get; set; }

    public string Generation { get; set; } = "0";

    public bool Missing { get; set; }

    public string? ConflictServer { get; set; }

    public string? ConflictServerVersion { get; set; }

    public string? ConflictLocal { get; set; }

    public string? ConflictBase { get; set; }

    /// <summary>Undecided local changes of earlier conflicts (<see cref="BsyncConflict{TDocument}.Earlier"/>): a JSON array of documents, or null.</summary>
    public string? ConflictEarlier { get; set; }

    public string? GroupId { get; set; }

    public List<string>? GroupMembers { get; set; }

    public string? PendingGroup { get; set; }

    public int? PendingGroupSize { get; set; }

    /// <summary>
    /// <see cref="BsyncRecord{TDocument}.SentGeneration"/>. Absent in records written before it (no version change): a pending
    /// operation without it counts as sent.
    /// </summary>
    public string? SentGeneration { get; set; }

    /// <summary><see cref="BsyncRecord{TDocument}.ConfirmedRevision"/>. Absent in records written before it (no version change).</summary>
    public string? ConfirmedRevision { get; set; }

    /// <summary>Encoded keys of the declared indexes (ADR-018), by index name.</summary>
    public Dictionary<string, string>? IndexKeys { get; set; }

    /// <summary>The base is the current document and is not stored again (schema 5, P10).</summary>
    public bool BaseSame { get; set; }

    /// <summary>The pending payload is the current document and is not stored again (schema 5, P10).</summary>
    public bool PayloadSame { get; set; }

    /// <summary>The observed document is the current document and is not stored again (schema 5, P10).</summary>
    public bool ObservedSame { get; set; }
}
