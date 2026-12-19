using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// One orchestration record of one account, as a row of the <c>bsync_orchestration</c> table (attachment cache entries,
/// transfer jobs, workflow state, leases). The empty account holds the table's own <c>version</c> row.
/// </summary>
/// <remarks>The field numbers are pinned: they are what identifies a field on storage.</remarks>
[BlazeDbTable("bsync_orchestration")]
[BlazeDbCompoundOrderedIndex("ByName", nameof(Account), nameof(Name))]
internal sealed partial class BsyncBlazeDbOrchestrationRow
{
    /// <summary><c>{account}\u001f{name}</c>.</summary>
    [BlazeDbKey, BlazeDbField(1)] public string Key { get; init; } = "";

    /// <summary>The account's <see cref="BsyncAccountScope.StorageKey"/>, or empty for the table's own rows.</summary>
    [BlazeDbField(2)] public string Account { get; init; } = "";

    /// <summary>The record's key (<see cref="BsyncOrchestrationRecord.Key"/>).</summary>
    [BlazeDbField(3)] public string Name { get; init; } = "";

    [BlazeDbField(4)] public string Revision { get; init; } = "";

    [BlazeDbField(5)] public string Payload { get; init; } = "";

    [BlazeDbField(6)] public long? ExpiresAt { get; init; }
}
