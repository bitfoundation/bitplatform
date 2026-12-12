
namespace Bit.Bsync;

/// <summary>The server's clock for writes made on behalf of users (one per process).</summary>
public sealed class BsyncServerSyncClock
{
    /// <summary>The clock; its node id is unique to this server process.</summary>
    public BsyncHybridLogicalClock Clock { get; } = new($"server-{Guid.NewGuid():N}"[..20]);
}
