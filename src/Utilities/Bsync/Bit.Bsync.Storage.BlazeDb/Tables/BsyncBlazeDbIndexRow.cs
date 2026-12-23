using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// One entry of one declared <see cref="BsyncIndex{TDocument}"/> (ADR-018), as a row of the <c>bsync_index</c> table: the
/// encoded key of a live, visible record. The <c>Entries</c> ordered index (collection, index, key, id), which compares
/// strings ordinally, is what index queries read.
/// </summary>
[BlazeDbTable("bsync_index")]
[BlazeDbCompoundOrderedIndex("Entries", nameof(Collection), nameof(Name), nameof(Value), nameof(Id))]
internal sealed partial class BsyncBlazeDbIndexRow
{
    /// <summary><c>{collection}\u001f{index}\u001f{id}</c>.</summary>
    [BlazeDbKey, BlazeDbField(1)] public string Key { get; init; } = "";

    [BlazeDbIndex, BlazeDbField(2)] public string Collection { get; init; } = "";

    [BlazeDbField(3)] public string Name { get; init; } = "";

    /// <summary>The key <see cref="BsyncIndex{TDocument}.KeyOf"/> encoded.</summary>
    [BlazeDbField(4)] public string Value { get; init; } = "";

    [BlazeDbField(5)] public string Id { get; init; } = "";
}
