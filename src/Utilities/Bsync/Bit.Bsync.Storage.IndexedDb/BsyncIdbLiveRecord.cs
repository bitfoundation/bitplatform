
namespace Bit.Bsync;

/// <summary>A live record as read for an index rebuild.</summary>
internal sealed record BsyncIdbLiveRecord(string Id, string Stamp, string Current);
