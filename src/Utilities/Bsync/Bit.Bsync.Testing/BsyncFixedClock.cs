
namespace Bit.Bsync;

/// <summary>A physical clock that never moves, so clock-skew decisions are deterministic.</summary>
internal sealed class BsyncFixedClock(long nowMilliseconds) : IBsyncPhysicalClock
{
    public long NowMilliseconds() => nowMilliseconds;
}
