
namespace Bit.Bsync;

/// <summary>What caused a <see cref="BsyncChange"/>.</summary>
public enum BsyncChangeKind
{
    /// <summary>A local write or delete through the engine.</summary>
    Local = 0,

    /// <summary>State received from the server by pull, or records marked missing after a reset.</summary>
    Remote = 1,

    /// <summary>Replication metadata: operations prepared, acknowledged, rejected or resolved after a conflict.</summary>
    Sync = 2,
}
