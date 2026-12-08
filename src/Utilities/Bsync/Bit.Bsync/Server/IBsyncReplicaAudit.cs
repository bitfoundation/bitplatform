namespace Bit.Bsync;

/// <summary>
/// Records which content each replica held, and when (task H, optional): for environments that must prove which
/// revision a device had. The HTTP endpoints record an acknowledgement when <c>BsyncEndpointOptions.ReplicaAudit</c> is
/// set and a replica that identifies itself completes a pull.
/// </summary>
public interface IBsyncReplicaAudit
{
    /// <summary>Records an acknowledgement. Implementations may skip one whose checkpoint equals the replica's previous one.</summary>
    Task RecordAsync(BsyncReplicaAcknowledgement acknowledgement, CancellationToken cancellationToken = default);

    /// <summary>The acknowledgements of <paramref name="replica"/>, oldest first.</summary>
    Task<IReadOnlyList<BsyncReplicaAcknowledgement>> GetAsync(string replica, CancellationToken cancellationToken = default);

    /// <summary>
    /// The latest acknowledgement of each replica, collection and scope whose latest acknowledgement is older than
    /// <paramref name="before"/>: replicas that stopped syncing (O2), oldest first, at most <paramref name="limit"/>.
    /// </summary>
    Task<IReadOnlyList<BsyncReplicaAcknowledgement>> GetQuietAsync(DateTimeOffset before, int limit = 100, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This replica audit cannot list quiet replicas.");
}
