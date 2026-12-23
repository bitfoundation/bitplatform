namespace Bit.Bsync;

/// <summary>
/// What an operator can see and do on an authority (O2), mapped as HTTP by <c>MapBitBsyncAdmin</c>
/// (Bit.Bsync.Server.AspNetCore): feed heads, retention horizons and receipt counts per scope, the epoch, and starting a new
/// epoch after a restore.
/// </summary>
public interface IBsyncAdministration
{
    /// <summary>Identifies the authority's feed history; changes with <see cref="BeginNewEpochAsync"/>.</summary>
    string Epoch { get; }

    /// <summary>The state of every feed of the collection.</summary>
    Task<IReadOnlyList<BsyncFeedState>> GetFeedStatesAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts a new epoch above <paramref name="versionFloor"/> (after a restore; replicas reset).</summary>
    Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default);
}
