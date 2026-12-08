namespace Bit.Bsync;

/// <summary>
/// Account-scoped durable metadata, separate from document pending operations. Implementations must atomically check
/// every revision and optional execution fence before applying all mutations, or apply none. No callbacks or network
/// operations run inside a transaction. A page is ordinal keyset pagination, not a snapshot across concurrent writes.
/// </summary>
public interface IBsyncOrchestrationStore : IAsyncDisposable
{
    /// <summary>Reads one record, including expired records.</summary>
    Task<BsyncOrchestrationRecord?> ReadAsync(string key, CancellationToken cancellationToken = default);
    /// <summary>Reads at most limit records matching prefix, strictly after afterKey. Limit is 1..1000.</summary>
    Task<IReadOnlyList<BsyncOrchestrationRecord>> ReadPageAsync(string prefix, string? afterKey, int limit, CancellationToken cancellationToken = default);
    /// <summary>Atomically applies 1..1000 changes if revisions and fence still match. False changes nothing.</summary>
    Task<bool> TryWriteAsync(IReadOnlyList<BsyncOrchestrationMutation> mutations, BsyncOrchestrationFence? fence = null, CancellationToken cancellationToken = default);
    /// <summary>Deletes this account's metadata only. Stop all account work before calling.</summary>
    Task DeleteAllAsync(CancellationToken cancellationToken = default);
}
