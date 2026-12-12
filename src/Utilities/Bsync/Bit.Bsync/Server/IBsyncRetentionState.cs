namespace Bit.Bsync;

/// <summary>
/// Durable retention state (P4), implemented by authorities with a database: head samples that survive restarts, age-based
/// receipt purging (C10) and a lease so only one server instance purges a collection at a time.
/// <see cref="BsyncRetention"/> uses it instead of its in-memory samples when a target implements it.
/// </summary>
public interface IBsyncRetentionState
{
    /// <summary>Records every feed's current head version as of <paramref name="at"/>.</summary>
    Task RecordHeadsAsync(DateTimeOffset at, CancellationToken cancellationToken = default);

    /// <summary>The newest recorded head of each feed at or before <paramref name="cutoff"/>; feeds without one are left out.</summary>
    Task<IReadOnlyDictionary<string, long>> GetHeadsAtAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default);

    /// <summary>Removes head samples recorded before <paramref name="before"/> that no later cutoff can need.</summary>
    Task PruneHeadSamplesAsync(DateTimeOffset before, CancellationToken cancellationToken = default);

    /// <summary>Removes receipts of every kind written before <paramref name="cutoff"/> (P5, C10); returns how many.</summary>
    Task<int> PurgeReceiptsOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tries to become the only instance purging this collection; returns a lease to dispose when done, or
    /// <see langword="null"/> when another instance holds it.
    /// </summary>
    Task<IAsyncDisposable?> TryAcquireRetentionLeaseAsync(CancellationToken cancellationToken = default);
}
