namespace Bit.Bsync;

/// <summary>Default <see cref="IBsyncPhysicalClock"/> backed by the system UTC clock.</summary>
public sealed class BsyncSystemPhysicalClock : IBsyncPhysicalClock
{
    /// <summary>A shared, stateless instance.</summary>
    public static readonly BsyncSystemPhysicalClock Instance = new();

    /// <inheritdoc />
    public long NowMilliseconds() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}
