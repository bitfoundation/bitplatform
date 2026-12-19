namespace Bit.Bsync;

/// <summary>An authority whose tombstones and receipts <see cref="BsyncRetention"/> can purge (task D5).</summary>
public interface IBsyncRetentionTarget
{
    /// <summary>The current head version of every feed (scope) this authority serves.</summary>
    Task<IReadOnlyDictionary<string, long>> GetFeedHeadsAsync(CancellationToken cancellationToken = default);

    /// <summary>Purges tombstones of <paramref name="scope"/> at or below <paramref name="throughVersion"/>.</summary>
    Task<int> PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default);

    /// <summary>Purges receipts of operations of <paramref name="scope"/> accepted at or below <paramref name="throughVersion"/>.</summary>
    Task<int> PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default);
}
