
namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// Wraps a store and runs a hook before each <see cref="UpdateAsync"/> is committed. The hook can
/// interleave a concurrent local edit (to model a race between a read and a commit) or throw to model a
/// crash at a commit boundary.
/// </summary>
public sealed class InterceptingStore<T>(IBsyncLocalStore<T> inner) : IBsyncLocalStore<T>
    where T : class, IBsyncEntity
{
    public IBsyncLocalStore<T> Inner { get; } = inner;

    public int UpdateCalls { get; private set; }

    /// <summary>Receives the 1-based call number, the updates and the cursor.</summary>
    public Func<int, IReadOnlyList<BsyncRecordUpdate<T>>, BsyncReplicaCursor?, Task>? BeforeUpdate { get; set; }

    public async Task<IReadOnlyList<BsyncRecordUpdateResult<T>>> UpdateAsync(
        IReadOnlyList<BsyncRecordUpdate<T>> updates,
        BsyncReplicaCursor? cursor = null,
        CancellationToken cancellationToken = default)
    {
        var call = ++UpdateCalls;
        if (BeforeUpdate is { } hook)
        {
            await hook(call, updates, cursor);
        }

        return await Inner.UpdateAsync(updates, cursor, cancellationToken);
    }

    public Task<BsyncRecord<T>?> GetAsync(string id, CancellationToken cancellationToken = default) => Inner.GetAsync(id, cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetPendingAsync(int limit, IReadOnlySet<string>? exclude = null, CancellationToken cancellationToken = default) =>
        Inner.GetPendingAsync(limit, exclude, cancellationToken);

    /// <summary>Runs after a count was read and before it is returned, with the 1-based call number.</summary>
    public Func<int, Task>? AfterCountDirty { get; set; }

    private int _dirtyCounts;

    public async Task<int> CountDirtyAsync(CancellationToken cancellationToken = default)
    {
        // The in-memory store ignores the token; the stores on disk do not.
        cancellationToken.ThrowIfCancellationRequested();
        var call = Interlocked.Increment(ref _dirtyCounts);
        var count = await Inner.CountDirtyAsync(cancellationToken);
        if (AfterCountDirty is { } hook)
        {
            await hook(call);
        }

        return count;
    }

    public int FullQueries => Volatile.Read(ref _fullQueries);

    private int _fullQueries;

    public Task<IReadOnlyList<T>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _fullQueries);
        return Inner.QueryAsync(includeDeleted, cancellationToken);
    }

    public Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default) => Inner.GetCursorAsync(cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) =>
        GetStaleAsync(generation, limit, null, cancellationToken);

    /// <summary>The continuation id of every stale page the engine asked for, in order.</summary>
    public List<string?> StaleRequests { get; } = [];

    public Task<IReadOnlyList<BsyncRecord<T>>> GetStaleAsync(long generation, int limit, string? afterId, CancellationToken cancellationToken = default)
    {
        StaleRequests.Add(afterId);
        return Inner.GetStaleAsync(generation, limit, afterId, cancellationToken);
    }

    public Task<int> CountLiveAsync(CancellationToken cancellationToken = default) => Inner.CountLiveAsync(cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default) =>
        Inner.GetConflictsAsync(limit, cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default) =>
        Inner.GetRejectedAsync(limit, cancellationToken);

    public Task<IReadOnlyList<T>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default) =>
        Inner.QueryPageAsync(afterId, limit, includeDeleted, cancellationToken);

    public Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default) =>
        Inner.PurgeAsync(ids, generation, cancellationToken);

    public Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default) => Inner.GetClockHighWaterAsync(cancellationToken);

    // Members with default implementations: forward them, so tests exercise the real store's version.
    public Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default) => Inner.ResetClockHighWaterAsync(value, cancellationToken);

    public Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default) => Inner.PurgeTombstonesAsync(throughVersion, generation, cancellationToken);

    public Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default) => Inner.CountIssuesAsync(cancellationToken);

    /// <summary>How many index pages were asked for.</summary>
    public int IndexQueries { get; private set; }

    public Task<IReadOnlyList<T>> QueryIndexAsync(BsyncIndexQuery<T> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default)
    {
        IndexQueries++;
        return Inner.QueryIndexAsync(query, after, limit, cancellationToken);
    }

    public Task<bool> PrepareIndexAsync(BsyncIndex<T> index, CancellationToken cancellationToken = default) => Inner.PrepareIndexAsync(index, cancellationToken);

    public Task<int> CountIndexAsync(BsyncIndexQuery<T> query, CancellationToken cancellationToken = default) => Inner.CountIndexAsync(query, cancellationToken);
}
