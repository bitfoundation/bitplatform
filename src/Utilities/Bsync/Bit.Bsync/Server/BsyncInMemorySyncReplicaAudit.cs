namespace Bit.Bsync;

/// <summary>An <see cref="IBsyncReplicaAudit"/> in memory (tests, development). Repeated checkpoints are recorded once.</summary>
public sealed class BsyncInMemorySyncReplicaAudit : IBsyncReplicaAudit
{
    private readonly Lock _gate = new();
    private readonly List<BsyncReplicaAcknowledgement> _acknowledgements = [];

    /// <inheritdoc />
    public Task RecordAsync(BsyncReplicaAcknowledgement acknowledgement, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(acknowledgement);
        lock (_gate)
        {
            var previous = _acknowledgements.FindLast(a => a.Replica == acknowledgement.Replica && a.Collection == acknowledgement.Collection && a.Scope == acknowledgement.Scope);
            if (previous?.Checkpoint != acknowledgement.Checkpoint)
            {
                _acknowledgements.Add(acknowledgement);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncReplicaAcknowledgement>> GetAsync(string replica, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<BsyncReplicaAcknowledgement>>([.. _acknowledgements.Where(a => a.Replica == replica)]);
        }
    }

    /// <inheritdoc />
    public Task<int> PurgeAsync(DateTimeOffset before, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_acknowledgements.RemoveAll(a => a.At < before));
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncReplicaAcknowledgement>> GetQuietAsync(DateTimeOffset before, int limit = 100, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<BsyncReplicaAcknowledgement>>([.. _acknowledgements
                .GroupBy(a => (a.Replica, a.Collection, a.Scope))
                .Select(g => g.MaxBy(a => a.At)!)
                .Where(a => a.At < before)
                .OrderBy(a => a.At)
                .Take(limit)]);
        }
    }
}
