
namespace Bit.Bsync;

internal sealed record BsyncIdbRead(List<BsyncIdbRecord?> Records, string? HighWater);
