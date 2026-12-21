using Bit.Bsync.Tests.Conformance;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>Writes through one store instance and reads through another sharing the same storage.</summary>
public sealed class SplitStore<T>(IBsyncLocalStore<T> writer, IBsyncLocalStore<T> reader) : IBsyncLocalStore<T>
    where T : class, IBsyncEntity
{
    public Task<BsyncRecord<T>?> GetAsync(string id, CancellationToken cancellationToken = default) => reader.GetAsync(id, cancellationToken);

    public Task<IReadOnlyList<BsyncRecordUpdateResult<T>>> UpdateAsync(IReadOnlyList<BsyncRecordUpdate<T>> updates, BsyncReplicaCursor? cursor = null, CancellationToken cancellationToken = default) =>
        writer.UpdateAsync(updates, cursor, cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetPendingAsync(int limit, IReadOnlySet<string>? exclude = null, CancellationToken cancellationToken = default) =>
        reader.GetPendingAsync(limit, exclude, cancellationToken);

    public Task<int> CountDirtyAsync(CancellationToken cancellationToken = default) => reader.CountDirtyAsync(cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) =>
        reader.GetStaleAsync(generation, limit, cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetStaleAsync(long generation, int limit, string? afterId, CancellationToken cancellationToken = default) =>
        reader.GetStaleAsync(generation, limit, afterId, cancellationToken);

    public Task<int> CountLiveAsync(CancellationToken cancellationToken = default) => reader.CountLiveAsync(cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default) =>
        reader.GetConflictsAsync(limit, cancellationToken);

    public Task<IReadOnlyList<BsyncRecord<T>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default) =>
        reader.GetRejectedAsync(limit, cancellationToken);

    public Task<IReadOnlyList<T>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default) =>
        reader.QueryPageAsync(afterId, limit, includeDeleted, cancellationToken);

    public Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default) =>
        writer.PurgeAsync(ids, generation, cancellationToken);

    public Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default) =>
        writer.PurgeTombstonesAsync(throughVersion, generation, cancellationToken);

    public Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default) => reader.CountIssuesAsync(cancellationToken);

    public Task<IReadOnlyList<T>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default) =>
        reader.QueryAsync(includeDeleted, cancellationToken);

    public Task<IReadOnlyList<T>> QueryIndexAsync(BsyncIndexQuery<T> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default) =>
        reader.QueryIndexAsync(query, after, limit, cancellationToken);

    public Task<int> CountIndexAsync(BsyncIndexQuery<T> query, CancellationToken cancellationToken = default) =>
        reader.CountIndexAsync(query, cancellationToken);

    public Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default) =>
        writer.ResetClockHighWaterAsync(value, cancellationToken);

    public Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default) => reader.GetCursorAsync(cancellationToken);

    public Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default) => reader.GetClockHighWaterAsync(cancellationToken);
}
