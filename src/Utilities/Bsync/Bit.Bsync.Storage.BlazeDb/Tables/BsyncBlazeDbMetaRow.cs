using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// One value of a collection's replica state, as a row of the <c>bsync_meta</c> table: its cursor (<c>checkpoint</c>,
/// <c>generation</c>, <c>resnapshot</c>, <c>purge_missing</c>), <c>clock_high_water</c>, the <c>indexes</c> its index rows
/// were built for, and its identity (<c>replica_id</c>, <c>incarnation</c>). The empty collection holds the database's
/// <c>schema</c> version.
/// </summary>
[BlazeDbTable("bsync_meta")]
internal sealed partial class BsyncBlazeDbMetaRow
{
    /// <summary><c>{collection}\u001f{name}</c>.</summary>
    [BlazeDbKey, BlazeDbField(1)] public string Key { get; init; } = "";

    [BlazeDbIndex, BlazeDbField(2)] public string Collection { get; init; } = "";

    [BlazeDbField(3)] public string Name { get; init; } = "";

    [BlazeDbField(4)] public string Value { get; init; } = "";
}
