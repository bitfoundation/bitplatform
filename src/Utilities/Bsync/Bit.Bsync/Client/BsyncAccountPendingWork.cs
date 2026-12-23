
namespace Bit.Bsync;

/// <summary>Counts read from open replicas and registered resources, not a stale status snapshot. Categories may overlap.</summary>
/// <param name="Pending">Unconfirmed local revisions.</param>
/// <param name="Conflicts">Retained conflicts.</param>
/// <param name="Rejected">Parked protocol rejections.</param>
public sealed record BsyncAccountPendingWork(int Pending, int Conflicts, int Rejected)
{
    /// <summary>Pending work reported by registered non-replica resources, such as workflows or transfer queues.</summary>
    public long ResourcePending { get; init; }
    /// <summary>Resources that cannot establish a pending count; default deletion conservatively refuses them.</summary>
    public int UnknownResources { get; init; }
    /// <summary>Whether deletion would discard known work or cannot prove that registered resources are empty.</summary>
    public bool HasWork => Pending != 0 || Conflicts != 0 || Rejected != 0 || ResourcePending != 0 || UnknownResources != 0;
}
