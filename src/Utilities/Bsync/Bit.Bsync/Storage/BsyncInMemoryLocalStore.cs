using System.Diagnostics.CodeAnalysis;

namespace Bit.Bsync;

/// <summary>
/// An in-memory <see cref="IBsyncLocalStore{TDocument}"/>. Useful for tests, prototypes and ephemeral
/// scenarios. It is <b>not durable</b>: everything is lost when the process ends. All stored states
/// are deep-cloned on the way in and out so callers can never mutate the store's internal copies.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncInMemoryLocalStore<TDocument> : IBsyncLocalStore<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly Dictionary<string, BsyncRecord<TDocument>> _records = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _ids = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (BsyncIndex<TDocument> Index, SortedSet<BsyncIndexCursor> Entries, Dictionary<string, string> Keys)> _indexes = new(StringComparer.Ordinal);
    private readonly Func<TDocument, TDocument> _clone;
    private readonly object _gate = new();
    private BsyncReplicaCursor _cursor = BsyncReplicaCursor.Initial;
    private BsyncHlcTimestamp _highWater = BsyncHlcTimestamp.MinValue;

    /// <summary>Creates a store that clones with reflection-based JSON (not trim/AOT safe).</summary>
    [RequiresUnreferencedCode("Clones documents with reflection-based JSON. Use the constructor that takes a cloner for trimmed or AOT targets.")]
    [RequiresDynamicCode("Clones documents with reflection-based JSON. Use the constructor that takes a cloner for trimmed or AOT targets.")]
    public BsyncInMemoryLocalStore()
        : this(static doc => BsyncDocumentCloner.JsonClone(doc))
    {
    }

    /// <summary>Creates a store using the supplied deep-clone function.</summary>
    public BsyncInMemoryLocalStore(Func<TDocument, TDocument> cloner)
        : this(cloner, null)
    {
    }

    /// <summary>Creates a store using the supplied deep-clone function, maintaining <paramref name="indexes"/> (ADR-018).</summary>
    public BsyncInMemoryLocalStore(Func<TDocument, TDocument> cloner, IEnumerable<BsyncIndex<TDocument>>? indexes)
    {
        ArgumentNullException.ThrowIfNull(cloner);
        _clone = cloner;
        foreach (var index in BsyncLocalStoreIndexing.Validate(indexes))
        {
            _indexes[index.Name] = (index, new SortedSet<BsyncIndexCursor>(EntryOrder.Instance), new Dictionary<string, string>(StringComparer.Ordinal));
        }
    }

    /// <inheritdoc />
    public Task<BsyncRecord<TDocument>?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        lock (_gate)
        {
            return Task.FromResult(_records.TryGetValue(id, out var record) ? CloneRecord(record) : null);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>> UpdateAsync(
        IReadOnlyList<BsyncRecordUpdate<TDocument>> updates,
        BsyncReplicaCursor? cursor = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updates);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            // Compute every new state first so that a throwing transform commits nothing.
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var staged = new List<(string Id, BsyncRecord<TDocument>? Record, bool Changed, bool ResultUnused)>(updates.Count);
            foreach (var update in updates)
            {
                ArgumentNullException.ThrowIfNull(update);
                if (!seen.Add(update.Id))
                {
                    throw new ArgumentException($"Duplicate record id '{update.Id}' in one update.", nameof(updates));
                }

                var owned = new HashSet<TDocument>(ReferenceEqualityComparer.Instance);
                BsyncRecord<TDocument>? existing = null;
                if (_records.TryGetValue(update.Id, out var stored))
                {
                    if (update.Pure)
                    {
                        // The transform only reads its input: it gets the stored record, whose documents are this store's.
                        existing = stored;
                        Own(stored, owned);
                    }
                    else
                    {
                        existing = CloneRecord(stored, owned);
                    }
                }

                var next = update.Transform(existing);
                if (next is null)
                {
                    // Report the committed state, not the transform's working copy (it may have mutated it).
                    staged.Add((update.Id, stored, false, update.ResultUnused));
                    continue;
                }

                if (!string.Equals(next.Current.Id, update.Id, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Transform for '{update.Id}' returned a record with id '{next.Current.Id}'.");
                }

                // Documents the transform took from its input are copies this store made; only the others need copying.
                if (update.Adopt)
                {
                    Own(next, owned);
                }

                staged.Add((update.Id, CloneRecord(next, reuse: owned), true, update.ResultUnused));
            }

            var results = new List<BsyncRecordUpdateResult<TDocument>>(staged.Count);
            foreach (var (id, record, changed, resultUnused) in staged)
            {
                if (changed)
                {
                    _records[id] = record!;
                    _ids.Add(id);
                    Reindex(id, record);
                    ObserveTimestamps(record!);
                }

                results.Add(new BsyncRecordUpdateResult<TDocument>(record is null || resultUnused ? null : CloneRecord(record), changed));
            }

            if (cursor is { } committed)
            {
                _cursor = committed;
            }

            return Task.FromResult<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>>(results);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetPendingAsync(
        int limit,
        IReadOnlySet<string>? exclude = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        lock (_gate)
        {
            var pending = _records.Values
                .Where(r => r.IsPushable && (exclude is null || !exclude.Contains(r.Current.Id)))
                .OrderBy(static r => r.Current.UpdatedAt)
                .ThenBy(static r => r.Current.Id, StringComparer.Ordinal)
                .Take(limit)
                .Select(r => CloneRecord(r))
                .ToList();

            return Task.FromResult<IReadOnlyList<BsyncRecord<TDocument>>>(pending);
        }
    }

    /// <inheritdoc />
    public Task<int> CountLiveAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_records.Values.Count(r => !r.MissingAfterReset && !r.Current.Deleted));
        }
    }

    /// <inheritdoc />
    public Task<int> CountDirtyAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_records.Values.Count(static r => r.IsDirty));
        }
    }

    /// <inheritdoc />
    public Task<int> PurgeTombstonesAsync(long throughVersion, long generation, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var gone = _records
                .Where(kv => kv.Value is { IsDirty: false, Conflict: null, Current.Deleted: true, BaseVersion: { } version } record && version <= throughVersion && record.Generation == generation)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var id in gone)
            {
                Remove(id);
            }

            return Task.FromResult(gone.Count);
        }
    }

    /// <inheritdoc />
    public Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(new BsyncIssueCounts(
                _records.Values.Count(static r => r.Conflict is not null),
                _records.Values.Count(static r => r.IsDirty && r.Rejection is not null),
                _records.Values.Count(static r => r.IsDirty && r.Rejection?.ErrorCode == BsyncPushErrorCodes.GroupFailed)));
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<TDocument>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var documents = _records.Values
                .Where(r => !r.MissingAfterReset && (includeDeleted || !r.Current.Deleted))
                .Select(r => _clone(r.Current))
                .ToList();

            return Task.FromResult<IReadOnlyList<TDocument>>(documents);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<TDocument>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        lock (_gate)
        {
            // The ids are kept sorted, so a page costs its own size, not the collection's.
            // GetViewBetween throws when its lower bound sorts after the upper one: the id a
            // caller pages after may have been purged since, and sort after every id left.
            if (afterId is not null && (_ids.Max is not { } max || string.CompareOrdinal(afterId, max) >= 0))
                return Task.FromResult<IReadOnlyList<TDocument>>([]);
            var ids = afterId is null ? _ids : _ids.GetViewBetween(afterId, _ids.Max!);
            var documents = ids
                .Where(id => afterId is null || string.CompareOrdinal(id, afterId) > 0)
                .Select(id => _records[id])
                .Where(r => !r.MissingAfterReset && (includeDeleted || !r.Current.Deleted))
                .Take(limit)
                .Select(r => _clone(r.Current))
                .ToList();
            return Task.FromResult<IReadOnlyList<TDocument>>(documents);
        }
    }

    /// <inheritdoc />
    public Task<BsyncReplicaCursor> GetCursorAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_cursor);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetConflictsAsync(int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        lock (_gate)
        {
            var conflicts = _records.Values
                .Where(static r => r.Conflict is not null)
                .OrderBy(static r => r.Current.Id, StringComparer.Ordinal)
                .Take(limit)
                .Select(r => CloneRecord(r))
                .ToList();
            return Task.FromResult<IReadOnlyList<BsyncRecord<TDocument>>>(conflicts);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetRejectedAsync(int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        lock (_gate)
        {
            var rejected = _records.Values
                .Where(static r => r.Rejection is not null)
                .OrderBy(static r => r.Current.Id, StringComparer.Ordinal)
                .Take(limit)
                .Select(r => CloneRecord(r))
                .ToList();
            return Task.FromResult<IReadOnlyList<BsyncRecord<TDocument>>>(rejected);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<TDocument>> QueryIndexAsync(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        lock (_gate)
        {
            if (!_indexes.TryGetValue(query.Index.Name, out var index) || index.Index.Version != query.Index.Version)
            {
                return BsyncLocalStoreIndexing.QueryAsync(this, query, after, limit, cancellationToken);
            }

            var documents = Range(index.Entries, query, after)
                .Take(limit)
                .Select(e => _clone(_records[e.Id].Current))
                .ToList();
            return Task.FromResult<IReadOnlyList<TDocument>>(documents);
        }
    }

    /// <inheritdoc />
    public Task<bool> PrepareIndexAsync(BsyncIndex<TDocument> index, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(index);
        lock (_gate)
        {
            return Task.FromResult(_indexes.TryGetValue(index.Name, out var kept) && kept.Index.Version == index.Version);
        }
    }

    /// <inheritdoc />
    public Task<int> CountIndexAsync(BsyncIndexQuery<TDocument> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        lock (_gate)
        {
            return !_indexes.TryGetValue(query.Index.Name, out var index) || index.Index.Version != query.Index.Version
                ? BsyncLocalStoreIndexing.CountAsync(this, query, cancellationToken)
                : Task.FromResult(Range(index.Entries, query, null).Count());
        }
    }

    private static IEnumerable<BsyncIndexCursor> Range(SortedSet<BsyncIndexCursor> entries, BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after)
    {
        if (entries.Count == 0)
        {
            return [];
        }

        // Every entry with key K sorts between (K, "") and (K + U+FFFF, ""). The view narrows the set; Contains decides.
        var low = query.Lower is null ? entries.Min : new BsyncIndexCursor(query.Lower, string.Empty);
        var high = query.Upper is null ? entries.Max : new BsyncIndexCursor(query.UpperExclusive ? query.Upper : query.Upper + '\uffff', string.Empty);
        if (after is { } resume)
        {
            // Continue from the last entry returned instead of skipping everything before it.
            if (query.IsDescending && EntryOrder.Instance.Compare(resume, high) < 0)
            {
                high = resume;
            }
            else if (!query.IsDescending && EntryOrder.Instance.Compare(resume, low) > 0)
            {
                low = resume;
            }
        }

        if (EntryOrder.Instance.Compare(low, high) > 0)
        {
            return [];
        }

        // SortedSet<T>.Reverse streams the view backwards (LINQ's Reverse would copy it first).
        var set = entries.GetViewBetween(low, high);
        var view = (query.IsDescending ? set.Reverse() : set).Where(e => query.Contains(e.Key));
        return after is { } position ? view.Where(e => query.Compare(e, position) > 0) : view;
    }

    private void Reindex(string id, BsyncRecord<TDocument>? record)
    {
        foreach (var (index, entries, keys) in _indexes.Values)
        {
            if (keys.Remove(id, out var old))
            {
                entries.Remove(new BsyncIndexCursor(old, id));
            }

            if (record is { MissingAfterReset: false, Current.Deleted: false })
            {
                var key = index.KeyOf(record.Current);
                keys[id] = key;
                entries.Add(new BsyncIndexCursor(key, id));
            }
        }
    }

    private bool Remove(string id)
    {
        if (!_records.Remove(id))
        {
            return false;
        }

        _ids.Remove(id);
        Reindex(id, null);
        return true;
    }

    /// <summary>Ordinal order of index entries: key, then id.</summary>
    private sealed class EntryOrder : IComparer<BsyncIndexCursor>
    {
        public static EntryOrder Instance { get; } = new();

        public int Compare(BsyncIndexCursor x, BsyncIndexCursor y)
        {
            var c = string.CompareOrdinal(x.Key, y.Key);
            return c != 0 ? c : string.CompareOrdinal(x.Id, y.Id);
        }
    }

    /// <inheritdoc />
    public Task<int> PurgeAsync(IReadOnlyList<string> ids, long generation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var removed = 0;
            foreach (var id in ids)
            {
                if (_records.TryGetValue(id, out var record) && !record.IsDirty && record.Conflict is null && record.Generation < generation && Remove(id))
                {
                    removed++;
                }
            }

            return Task.FromResult(removed);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, CancellationToken cancellationToken = default) =>
        GetStaleAsync(generation, limit, null, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncRecord<TDocument>>> GetStaleAsync(long generation, int limit, string? afterId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        lock (_gate)
        {
            var stale = _records.Values
                .Where(r => !r.IsDirty && !r.MissingAfterReset && r.Generation < generation)
                .Where(r => afterId is null || string.CompareOrdinal(r.Current.Id, afterId) > 0)
                .OrderBy(static r => r.Current.Id, StringComparer.Ordinal)
                .Take(limit)
                .Select(r => CloneRecord(r))
                .ToList();

            return Task.FromResult<IReadOnlyList<BsyncRecord<TDocument>>>(stale);
        }
    }

    /// <inheritdoc />
    public Task<BsyncHlcTimestamp> GetClockHighWaterAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_highWater);
        }
    }

    /// <inheritdoc />
    public Task ResetClockHighWaterAsync(BsyncHlcTimestamp value, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _highWater = value;
            return Task.CompletedTask;
        }
    }

    private void ObserveTimestamps(BsyncRecord<TDocument> record)
    {
        if (record.Current.UpdatedAt > _highWater)
        {
            _highWater = record.Current.UpdatedAt;
        }

        if (record.Pending is { } pending && pending.Payload.UpdatedAt > _highWater)
        {
            _highWater = pending.Payload.UpdatedAt;
        }
    }

    private static void Own(BsyncRecord<TDocument> record, HashSet<TDocument> owned)
    {
        owned.Add(record.Current);
        AddIfAny(record.Base);
        AddIfAny(record.Observed);
        AddIfAny(record.Pending?.Payload);
        if (record.Conflict is { } conflict)
        {
            owned.Add(conflict.Server);
            owned.Add(conflict.Local);
            AddIfAny(conflict.Base);
            foreach (var earlier in conflict.Earlier)
            {
                owned.Add(earlier);
            }
        }

        void AddIfAny(TDocument? document)
        {
            if (document is not null)
            {
                owned.Add(document);
            }
        }
    }

    // One copy per distinct document instance: a record often holds the same document as current, base and pending
    // payload, and documents in records are never mutated in place, so the copy is shared within the copied record (D9).
    private BsyncRecord<TDocument> CloneRecord(BsyncRecord<TDocument> record, HashSet<TDocument>? owned = null, HashSet<TDocument>? reuse = null)
    {
        var copies = new Dictionary<TDocument, TDocument>(4, ReferenceEqualityComparer.Instance);
        TDocument Copy(TDocument document)
        {
            if (reuse is not null && reuse.Contains(document))
            {
                return document;
            }

            if (!copies.TryGetValue(document, out var copy))
            {
                copies[document] = copy = _clone(document);
                owned?.Add(copy);
            }

            return copy;
        }

        return record with
        {
            Current = Copy(record.Current),
            Base = record.Base is { } b ? Copy(b) : null,
            Observed = record.Observed is { } o ? Copy(o) : null,
            Conflict = record.Conflict is { } c ? c with { Server = Copy(c.Server), Local = Copy(c.Local), Base = c.Base is { } cb ? Copy(cb) : null, Earlier = [.. c.Earlier.Select(Copy)] } : null,
            Pending = record.Pending is { } p ? p with { Payload = Copy(p.Payload) } : null,
        };
    }
}
