
namespace Bit.Bsync;

internal sealed record BsyncIdbCommitEntry(string Id, BsyncIdbRecord? Record, string? ExpectedStamp);
