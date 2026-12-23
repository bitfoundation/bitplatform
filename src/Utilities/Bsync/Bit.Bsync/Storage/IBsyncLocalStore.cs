
namespace Bit.Bsync;

/// <summary>
/// The local persistence contract for one synchronized collection on one replica. Implementations are
/// the platform-specific storage layer; all protocol and conflict logic lives in the <c>BsyncEngine</c>.
/// </summary>
/// <remarks>
/// <para>
/// All writes go through <see cref="UpdateAsync"/>, an atomic compare-and-transform over one or more
/// records plus, optionally, the checkpoint. This is what keeps a local edit made during a network
/// round trip from being overwritten by an acknowledgement or a pull that was computed from an older
/// read (invariants I02 and I03 in <c>docs/architecture.md#invariants</c>).
/// </para>
/// <para>
/// Stores must never hand out references to their internal state: records passed in or returned are
/// independent copies.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public interface IBsyncLocalStore<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>Returns the stored record for <paramref name="id"/>, or <see langword="null"/> if absent.</summary>
    Task<BsyncRecord<TDocument>?> GetAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically applies <paramref name="updates"/> and, when <paramref name="cursor"/> is not
    /// <see langword="null"/>, stores it as the new replica cursor. Either every change becomes durable
    /// together or none does.
    /// </summary>
    /// <param name="updates">
    /// One entry per distinct record id. Each transform receives an independent copy of the record's
    /// state at commit time (or <see langword="null"/> if absent) and returns the new state, or
    /// <see langword="null"/> to leave the record unchanged. Transforms must be pure and fast, must not
    /// call the store, and may be invoked more than once by optimistic implementations.
    /// </param>
    /// <param name="cursor">The replica cursor (checkpoint, generation) to commit with the updates, if any.</param>
    /// <param name="cancellationToken">Cancels the operation before it commits.</param>
    /// <returns>One result per update, in order.</returns>
    Task<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>> UpdateAsync(
        IReadOnlyList<BsyncRecordUpdate<TDocument>> updates,
        BsyncReplicaCursor? cursor = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns up to <paramref name="limit"/> pushable records (<see cref="BsyncRecord{TDocument}.IsPushable"/>)
    /// ordered by their current <see cref="IBsyncEntity.UpdatedAt"/> then id, skipping ids in
    /// <paramref name="exclude"/>.
    /// </summary>
    Task<IReadOnlyList<BsyncRecord<TDocument>>> GetPendingAsync(
        int limit,
        IReadOnlySet<string>? exclude = null,
        CancellationToken cancellationToken = default);

    /// <summary>Returns the number of dirty records (pushable or rejected).</summary>
    Task<int> CountDirtyAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the live, visible documents (the ones <see cref="QueryPageAsync"/> returns without deleted ones) without
    /// reading them (P12). The built-in stores count in the database; this default pages through the documents.
    /// </summary>
    async Task<int> CountLiveAsync(CancellationToken cancellationToken = default)
    {
        var count = 0;
        string? after = null;
        while (true)
        {
            var page = await QueryPageAsync(after, 1000, includeDeleted: false, cancellationToken).ConfigureAwait(false);
            count += page.Count;
            if (page.Count < 1000)
            {
                return count;
            }

            after = page[^1].Id;
        }
    }

    /// <summary>
    /// Sets the clock high-water mark to <paramref name="value"/>, also lower than now (ADR-017 part 2). Only the engine
    /// calls it, after re-stamping writes the server rejected with <c>clock-skew</c>; <paramref name="value"/> covers every
    /// timestamp still stored. Stores that cannot do it throw <see cref="NotSupportedException"/> (the default); the engine
    /// then keeps the higher mark, and a restart resumes the clock from it.
    /// </summary>
    Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This store cannot lower its clock high-water mark.");

    /// <summary>
    /// Physically removes clean tombstones of <paramref name="generation"/> whose server version is at or below
    /// <paramref name="throughVersion"/> (task D4: the server already purged them). Records with local changes or a kept
    /// conflict are never removed. The default enumerates; stores override it with one statement. Returns the number removed.
    /// </summary>
    async Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default)
    {
        var ids = new List<string>();
        foreach (var document in await QueryAsync(includeDeleted: true, cancellationToken).ConfigureAwait(false))
        {
            if (document.Deleted
                && await GetAsync(document.Id, cancellationToken).ConfigureAwait(false) is { IsDirty: false, Conflict: null, BaseVersion: { } version } record
                && version <= throughVersion
                && record.Generation == generation)
            {
                ids.Add(document.Id);
            }
        }

        return ids.Count == 0 ? 0 : await PurgeAsync(ids, generation + 1, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Counts records that need a decision: kept conflicts and parked rejections (task C5). The default enumerates them;
    /// stores override it with a count.
    /// </summary>
    async Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default)
    {
        var conflicts = await GetConflictsAsync(int.MaxValue, cancellationToken).ConfigureAwait(false);
        var rejected = await GetRejectedAsync(int.MaxValue, cancellationToken).ConfigureAwait(false);
        return new BsyncIssueCounts(conflicts.Count, rejected.Count, rejected.Count(static r => r.Rejection?.ErrorCode == BsyncPushErrorCodes.GroupFailed));
    }

    /// <summary>
    /// Returns up to <paramref name="limit"/> clean records that are not marked
    /// <see cref="BsyncRecord{TDocument}.MissingAfterReset"/> and whose
    /// <see cref="BsyncRecord{TDocument}.Generation"/> is lower than <paramref name="generation"/>: the
    /// records a completed resnapshot did not see.
    /// </summary>
    Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(
        long generation,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Like <see cref="GetStaleAsync(long, int, CancellationToken)"/>, continuing after the record with id
    /// <paramref name="afterId"/> (ordinal), so a sweep over a large replica reads each record once instead of restarting
    /// from the first id for every batch (P12). The built-in stores read from <paramref name="afterId"/> on; this default
    /// reads every stale record and skips to it, which is correct but slower. Override it in a custom store.
    /// </summary>
    async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(
        long generation,
        int limit,
        string? afterId,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        if (afterId is null)
        {
            return await GetStaleAsync(generation, limit, cancellationToken).ConfigureAwait(false);
        }

        var all = await GetStaleAsync(generation, int.MaxValue, cancellationToken).ConfigureAwait(false);
        return [.. all.Where(r => string.CompareOrdinal(r.Current.Id, afterId) > 0).Take(limit)];
    }

    /// <summary>Returns up to <paramref name="limit"/> records with an unresolved <see cref="BsyncRecord{TDocument}.Conflict"/>, in id order.</summary>
    Task<IReadOnlyList<BsyncRecord<TDocument>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns up to <paramref name="limit"/> records whose latest local change the server rejected
    /// (<see cref="BsyncRecord{TDocument}.Rejection"/> is set), in id order.
    /// </summary>
    Task<IReadOnlyList<BsyncRecord<TDocument>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Physically removes the listed records that are still clean and belong to a generation older than
    /// <paramref name="generation"/> (records a completed resnapshot did not see). Dirty records and records that keep
    /// an unresolved <see cref="BsyncRecord{TDocument}.Conflict"/> are never removed: both hold local changes.
    /// Atomic; returns the number removed.
    /// </summary>
    Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the app-visible documents. By default soft-deleted records are excluded; pass
    /// <paramref name="includeDeleted"/> to include them. Records marked
    /// <see cref="BsyncRecord{TDocument}.MissingAfterReset"/> are never returned.
    /// </summary>
    Task<IReadOnlyList<TDocument>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns up to <paramref name="limit"/> app-visible documents with an id ordinally greater than
    /// <paramref name="afterId"/> (all when <see langword="null"/>), in ordinal id order, using an index, so a caller can
    /// read a large collection in bounded pages. Same visibility rules as <see cref="QueryAsync"/>.
    /// </summary>
    Task<IReadOnlyList<TDocument>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns up to <paramref name="limit"/> live, visible documents within <paramref name="query"/>'s range, in its
    /// order, after <paramref name="after"/> (ADR-018). Stores that maintain the index read it; for an index the store was
    /// not opened with, and in this default implementation, the collection is evaluated in memory.
    /// </summary>
    Task<IReadOnlyList<TDocument>> QueryIndexAsync(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default) =>
        BsyncLocalStoreIndexing.QueryAsync(this, query, after, limit, cancellationToken);

    /// <summary>
    /// Whether <see cref="QueryIndexAsync"/> reads stored keys for <paramref name="index"/> rather than evaluating the
    /// collection in memory (P11). A store that declares the index rebuilds unusable keys first (left by a writer with
    /// another index set), at most once a minute so two writers with different sets do not rebuild in turn. The default
    /// (no stored keys) is <see langword="false"/>; callers then evaluate the collection once instead of once per page.
    /// </summary>
    Task<bool> PrepareIndexAsync(BsyncIndex<TDocument> index, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    /// <summary>Counts the live, visible documents within <paramref name="query"/>'s range (ADR-018).</summary>
    Task<int> CountIndexAsync(BsyncIndexQuery<TDocument> query, CancellationToken cancellationToken = default) =>
        BsyncLocalStoreIndexing.CountAsync(this, query, cancellationToken);

    /// <summary>Gets the replica cursor (pull checkpoint and generation) for this collection.</summary>
    Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the greatest <see cref="IBsyncEntity.UpdatedAt"/> ever committed to this store, so a
    /// restarted replica can seed its clock above every timestamp it may already have issued.
    /// </summary>
    Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default);
}
