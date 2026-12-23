using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// A collection's replica in multi-tab mode (<see cref="BsyncBlazeDbOptions.MultiTab"/>), over the account's
/// <see cref="BsyncBlazeDbTabHub"/>. In the writer tab it is the ordinary store on the writer's database. In a follower it
/// reads the read-only replica, reloaded when the writer changed it, and runs each write on that replica in a speculative
/// BlazeDb transaction that is always rolled back; the writer applies the rows it touched only if they are still as read,
/// so the write is atomic and isolated across tabs; a write that lost such a race runs again on fresh state, as the store
/// contract allows (transforms are pure).
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
internal sealed class BsyncBlazeDbTabStore<TDocument> : IBsyncReplicaStore<TDocument>, IAsyncDisposable
    where TDocument : class, IBsyncEntity
{
    // A write that keeps losing races (or a writer that keeps refusing) fails after this many runs.
    private const int MaxAttempts = 20;

    private readonly BsyncBlazeDbTabHub _hub;
    private readonly string _collection;
    private readonly JsonTypeInfo<TDocument> _typeInfo;
    private readonly IReadOnlyList<BsyncIndex<TDocument>> _indexes;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private BsyncBlazeDbLocalStore<TDocument>? _inner;
    private int _innerGeneration = -1;
    private bool _disposed;

    private BsyncBlazeDbTabStore(BsyncBlazeDbTabHub hub, string collection, JsonTypeInfo<TDocument> typeInfo, IReadOnlyList<BsyncIndex<TDocument>> indexes)
    {
        _hub = hub;
        _collection = collection;
        _typeInfo = typeInfo;
        _indexes = indexes;
    }

    /// <summary>Called once the store is disposed (the registration closes an idle database with it).</summary>
    internal Func<ValueTask>? Released { get; set; }

    /// <summary>The account's database this tab has open: the writer's, or the follower's replica.</summary>
    internal Bit.BlazeDb.BlazeDbDatabase Database => _hub.Database;

    /// <summary>Opens the collection's replica, preparing it through the writer tab when a follower finds it not ready.</summary>
    public static async Task<BsyncBlazeDbTabStore<TDocument>> OpenAsync(BsyncBlazeDbTabHub hub, BsyncCollection<TDocument> collection, CancellationToken cancellationToken)
    {
        var store = new BsyncBlazeDbTabStore<TDocument>(hub, collection.Name, collection.DocumentType, collection.Indexes);
        _ = await store.InnerAsync(cancellationToken).ConfigureAwait(false);
        return store;
    }

    /// <summary>
    /// The store to read with: the writer's store, or a reader of the follower's replica, reloaded first if the writer
    /// changed it. A follower whose replica lacks the collection's identity or index entries prepares them through the writer.
    /// </summary>
    private async Task<BsyncBlazeDbLocalStore<TDocument>> InnerAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _hub.EnsureFreshAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                var generation = _hub.Generation;
                if (_inner is { } current && _innerGeneration == generation)
                {
                    return current;
                }

                var options = new BsyncBlazeDbLocalStoreOptions { Database = _hub.Database, Collection = _collection, Durability = BsyncBlazeDbDurability.Flushed };
                var opened = _hub.IsWriter
                    ? await BsyncBlazeDbLocalStore<TDocument>.OpenAsync(options, _typeInfo, _indexes, cancellationToken).ConfigureAwait(false)
                    : await BsyncBlazeDbLocalStore<TDocument>.OpenReaderAsync(options, _typeInfo, _indexes, cancellationToken).ConfigureAwait(false);
                if (opened is null)
                {
                    if (attempt >= MaxAttempts)
                    {
                        throw new BsyncLocalStoreUnavailableException("blocked", "The tab holding this account's BlazeDb replica did not prepare the collection.");
                    }

                    // Opening a store on the replica, speculatively, creates the identity and index entries; the writer applies them.
                    await RunOnReplicaAsync(_ => Task.FromResult(true), cancellationToken).ConfigureAwait(false);
                    await _hub.EnsureFreshAsync(cancellationToken).ConfigureAwait(false);
                    continue;
                }

                _inner = opened;
                _innerGeneration = generation;
                return opened;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<T> ReadAsync<T>(Func<BsyncBlazeDbLocalStore<TDocument>, Task<T>> read, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var generation = _hub.Generation;
            try
            {
                return await read(await InnerAsync(cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
            }
            catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "closed" && attempt < MaxAttempts && generation != _hub.Generation)
            {
                // The tab became the writer while reading the replica it closed: read again on the writer's database.
            }
        }
    }

    private async Task<T> WriteAsync<T>(Func<IBsyncReplicaStore<TDocument>, Task<T>> write, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            if (_hub.IsWriter)
            {
                var writer = await InnerAsync(cancellationToken).ConfigureAwait(false);
                if (_hub.IsWriter && writer.Database == _hub.Database)
                {
                    var result = await write(writer).ConfigureAwait(false);
                    _hub.AnnounceChanged(_collection);
                    return result;
                }
            }

            try
            {
                return await RunOnReplicaAsync(write, cancellationToken).ConfigureAwait(false);
            }
            catch (BsyncBlazeDbForwardConflictException error)
            {
                if (attempt >= MaxAttempts)
                {
                    throw new BsyncLocalStoreUnavailableException("blocked", "The tab holding this account's BlazeDb replica did not apply the write.", error);
                }
            }
        }
    }

    /// <summary>
    /// Runs a write on the follower's replica in a speculative transaction (<see cref="BsyncBlazeDbTabHub.SpeculateAsync"/>),
    /// rolled back before the rows it touched go to the writer tab, which applies them or refuses them
    /// (<see cref="BsyncBlazeDbForwardConflictException"/>: the write runs again on fresh state). Once sent, the answer is
    /// awaited even if the caller cancels: the writer may apply it.
    /// </summary>
    private async Task<T> RunOnReplicaAsync<T>(Func<IBsyncReplicaStore<TDocument>, Task<T>> write, CancellationToken cancellationToken)
    {
        var (result, changes) = await _hub.SpeculateAsync(
            async (replica, capture) =>
            {
                var store = await BsyncBlazeDbLocalStore<TDocument>.OpenAsync(
                    new BsyncBlazeDbLocalStoreOptions { Database = replica, Collection = _collection, Durability = BsyncBlazeDbDurability.Background, Capture = capture },
                    _typeInfo,
                    _indexes,
                    cancellationToken).ConfigureAwait(false);
                await using (store.ConfigureAwait(false))
                {
                    return await write(store).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);

        if (changes.Changes.Length > 0 && !await _hub.ForwardAsync(changes, CancellationToken.None).ConfigureAwait(false))
        {
            throw new BsyncBlazeDbForwardConflictException();
        }

        return result;
    }

    /// <inheritdoc />
    public Task<BsyncRecord<TDocument>?> GetAsync(string id, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetAsync(id, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>> UpdateAsync(IReadOnlyList<BsyncRecordUpdate<TDocument>> updates, BsyncReplicaCursor? cursor = null, CancellationToken cancellationToken = default) =>
        WriteAsync(store => store.UpdateAsync(updates, cursor, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetPendingAsync(int limit, IReadOnlySet<string>? exclude = null, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetPendingAsync(limit, exclude, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<int> CountDirtyAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.CountDirtyAsync(cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<int> CountLiveAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.CountLiveAsync(cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default) =>
        WriteAsync(async store =>
        {
            await store.ResetClockHighWaterAsync(value, cancellationToken).ConfigureAwait(false);
            return true;
        }, cancellationToken);

    /// <inheritdoc />
    public Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default) =>
        WriteAsync(store => store.PurgeTombstonesAsync(throughVersion, generation, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.CountIssuesAsync(cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetStaleAsync(generation, limit, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, string? afterId, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetStaleAsync(generation, limit, afterId, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetConflictsAsync(limit, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetRejectedAsync(limit, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default) =>
        WriteAsync(store => store.PurgeAsync(ids, generation, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<TDocument>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.QueryAsync(includeDeleted, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<TDocument>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.QueryPageAsync(afterId, limit, includeDeleted, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<TDocument>> QueryIndexAsync(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.QueryIndexAsync(query, after, limit, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<int> CountIndexAsync(BsyncIndexQuery<TDocument> query, CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.CountIndexAsync(query, cancellationToken), cancellationToken);

    /// <inheritdoc />
    /// <remarks>A follower's replica was prepared when the store opened; only the writer rebuilds.</remarks>
    public async Task<bool> PrepareIndexAsync(BsyncIndex<TDocument> index, CancellationToken cancellationToken = default) =>
        _hub.IsWriter && await (await InnerAsync(cancellationToken).ConfigureAwait(false)).PrepareIndexAsync(index, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetCursorAsync(cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetClockHighWaterAsync(cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<BsyncReplicaIdentity> GetReplicaIdentityAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(store => store.GetReplicaIdentityAsync(cancellationToken), cancellationToken);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Released is { } released)
        {
            await released().ConfigureAwait(false);
        }
    }
}
