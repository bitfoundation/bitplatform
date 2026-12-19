using System.Collections.Concurrent;

namespace Bit.Bsync;

/// <summary>
/// A collection for server-connected rendering (Interactive Server, prerendering, static SSR): it reads and
/// writes the authority in-process as the current user, through the same authorization as HTTP clients. There
/// is no local replica, so nothing works offline, and every successful write is already accepted by the server.
/// </summary>
/// <remarks>
/// <para>
/// Register it per circuit or request (scoped). A write uses as its base the version this instance last read
/// for the document; a document it has not read is written as new, so it can never silently overwrite a
/// version the user did not see. A conflict returns <see cref="BsyncConfirmation.Conflict"/>; reading again
/// picks up the new version.
/// </para>
/// <para>
/// A query in the default order (by id, no <see cref="BsyncQuery{TDocument}.Order"/> or index) reads the authority's
/// list page by page and stops once it has the requested documents, and counts stream through the pages without keeping
/// them (P15). A query with its own order or an index range streams through the scope once and keeps only the best
/// <see cref="BsyncQuery{TDocument}.Skip"/> + <see cref="BsyncQuery{TDocument}.Limit"/> documents, so its memory is bounded
/// whatever the scope's size; its time still grows with the scope, because the authority keeps no index of its own.
/// </para>
/// <para>
/// Change notifications are coalesced: a burst of commits in the caller's scope raises one notification, after
/// <see cref="ChangeNotificationDelay"/>, off the committing thread.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncServerSyncCollection<TDocument> : IBsyncCollection<TDocument>, IDisposable
    where TDocument : class, IBsyncEntity
{
    /// <summary>The largest collection a query used to scan; no longer enforced (P15).</summary>
    [Obsolete("No longer enforced: ordered and indexed queries keep only Skip + Limit documents in memory (P15).")]
    public const int ScanLimit = 10_000;

    private readonly IBsyncAuthority<TDocument> _authority;
    private readonly IBsyncDocumentReader<TDocument> _reader;
    private readonly Func<CancellationToken, Task<BsyncCallContext>> _context;
    private readonly BsyncHybridLogicalClock _clock;
    private readonly Func<TDocument, TDocument> _clone;
    private readonly IBsyncCommitNotifier? _notifier;
    private readonly ConcurrentDictionary<string, long> _versions = new(StringComparer.Ordinal);
    private readonly List<Action<BsyncChange>> _subscribers = [];
    private readonly HashSet<string> _burst = new(StringComparer.Ordinal);
    private bool _burstUnknown;
    private string? _scope;
    private int _notificationPending;

    /// <summary>
    /// How long a commit's notification waits so later commits in the same burst share it (P15). Default 50 ms. With
    /// <see cref="TimeSpan.Zero"/> each burst is still delivered off the committing thread.
    /// </summary>
    public TimeSpan ChangeNotificationDelay
    {
        get;
        init => field = value >= TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = TimeSpan.FromMilliseconds(50);

    /// <summary>Creates the collection.</summary>
    /// <param name="authority">The authority; it must also implement <see cref="IBsyncDocumentReader{TDocument}"/>.</param>
    /// <param name="context">Returns the caller's context (principal and scope) from authenticated state.</param>
    /// <param name="clock">The server's clock for stamping writes made on behalf of users.</param>
    /// <param name="cloner">Deep-clone function.</param>
    public BsyncServerSyncCollection(
        IBsyncAuthority<TDocument> authority,
        Func<CancellationToken, Task<BsyncCallContext>> context,
        BsyncHybridLogicalClock clock,
        Func<TDocument, TDocument> cloner)
    {
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(cloner);
        _authority = authority;
        _reader = authority as IBsyncDocumentReader<TDocument>
            ?? throw new ArgumentException("The authority must support direct reads (IBsyncDocumentReader).", nameof(authority));
        _context = context;
        _clock = clock;
        _clone = cloner;
        _notifier = authority as IBsyncCommitNotifier;
        if (_notifier is not null)
        {
            _notifier.Committed += OnCommitted;
        }

        Capabilities = new BsyncCapabilities("server", DurableOfflineWrites: false, WritesConfirmedByServer: true, LiveUpdates: _notifier is not null);
    }

    /// <inheritdoc />
    public BsyncCapabilities Capabilities { get; }

    /// <inheritdoc />
    public BsyncStatus Status { get; } = new(BsyncState.Synced, 0, null, null);

    /// <inheritdoc />
    public async Task<TDocument?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        var stored = await _reader.GetAsync(context, id, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return null;
        }

        _versions[id] = stored.Version;
        return stored.Document.Deleted ? null : stored.Document;
    }

    /// <inheritdoc />
    public async Task<BsyncItemStatus?> GetItemStatusAsync(string id, CancellationToken cancellationToken = default) =>
        await GetAsync(id, cancellationToken).ConfigureAwait(false) is null ? null : new BsyncItemStatus(BsyncItemState.Synced);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryAsync(BsyncQuery<TDocument>? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new BsyncQuery<TDocument>();
        if (query is not { Order: null, Index: null })
        {
            return await TopAsync(query, cancellationToken).ConfigureAwait(false);
        }

        // P15: id order is the authority's list order, so read pages only until the requested documents are found.
        BsyncQueries.Validate(query);
        var matches = new List<TDocument>(Math.Min(query.Limit, 500));
        var skipped = 0;
        await foreach (var document in WalkAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!query.Matches(document))
            {
                continue;
            }

            if (skipped < query.Skip)
            {
                skipped++;
                continue;
            }

            matches.Add(document);
            if (matches.Count == query.Limit)
            {
                break;
            }
        }

        return matches;
    }

    /// <inheritdoc />
    /// <remarks>Streams through the scope once without keeping it (P12, P15), so it has no <see cref="ScanLimit"/>.</remarks>
    public async Task<int> CountAsync(BsyncQuery<TDocument>? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new BsyncQuery<TDocument>();
        BsyncQueries.Validate(query);
        var count = 0;
        await foreach (var document in WalkAsync(cancellationToken).ConfigureAwait(false))
        {
            if (query.Matches(document))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The scope's documents in id order, read from the authority one page at a time.</summary>
    private async IAsyncEnumerable<TDocument> WalkAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        string? after = null;
        while (true)
        {
            var page = await _reader.ListAsync(context, 500, after, cancellationToken).ConfigureAwait(false);
            foreach (var stored in page)
            {
                _versions[stored.Document.Id] = stored.Version;
                yield return stored.Document;
            }

            if (page.Count == 0)
            {
                yield break;
            }

            after = page[^1].Document.Id;
        }
    }

    /// <summary>
    /// P15: one pass over the scope that keeps the best <c>Skip + Limit</c> matches in a heap ordered worst-first, so
    /// memory is bounded by the page, not the scope. Ties in a custom order break by id, so pages are stable.
    /// </summary>
    private async Task<IReadOnlyList<TDocument>> TopAsync(BsyncQuery<TDocument> query, CancellationToken cancellationToken)
    {
        BsyncQueries.Validate(query);
        var keep = query.Skip + query.Limit;
        Comparison<(BsyncIndexCursor? Cursor, TDocument Document)> order = query.Index is { } index
            ? (a, b) => index.Compare(a.Cursor!.Value, b.Cursor!.Value)
            : query.Order is { } custom
                ? (a, b) => custom(a.Document, b.Document) is var result && result != 0 ? result : string.CompareOrdinal(a.Document.Id, b.Document.Id)
                : (a, b) => string.CompareOrdinal(a.Document.Id, b.Document.Id);

        // A max-heap: the root is the worst document kept, replaced when a better one arrives.
        var heap = new PriorityQueue<(BsyncIndexCursor? Cursor, TDocument Document), (BsyncIndexCursor? Cursor, TDocument Document)>(
            keep + 1, Comparer<(BsyncIndexCursor? Cursor, TDocument Document)>.Create((a, b) => order(b, a)));
        await foreach (var document in WalkAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!query.Matches(document))
            {
                continue;
            }

            var entry = (query.Index is { } range ? BsyncLocalStoreIndexing.CursorOf(range, document) : (BsyncIndexCursor?)null, document);
            if (heap.Count < keep)
            {
                heap.Enqueue(entry, entry);
            }
            else if (order(entry, heap.Peek()) < 0)
            {
                heap.DequeueEnqueue(entry, entry);
            }
        }

        var best = new List<(BsyncIndexCursor? Cursor, TDocument Document)>(heap.Count);
        while (heap.TryDequeue(out var entry, out _))
        {
            best.Add(entry);
        }

        best.Reverse(); // dequeued worst-first
        return [.. best.Skip(query.Skip).Select(e => e.Document)];
    }

    /// <inheritdoc />
    public async Task<BsyncWriteResult> SaveAsync(TDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        BsyncIds.Validate(document.Id, nameof(document));
        var copy = _clone(document);
        copy.UpdatedAt = _clock.Now();
        return await PushAsync(copy, _versions.TryGetValue(copy.Id, out var version) ? version : null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Each document is based on the version this instance last read, as with <see cref="SaveAsync"/>. If any of them
    /// conflicts or is refused, none is written: that document reports its own result and the others report
    /// <see cref="BsyncConfirmation.Conflict"/> with a message naming the group.
    /// </remarks>
    public async Task<IReadOnlyList<BsyncWriteResult>> SaveAllAsync(IReadOnlyList<TDocument> documents, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documents);
        if (documents.Count == 0 || documents.Select(static d => d.Id).Distinct(StringComparer.Ordinal).Count() != documents.Count)
        {
            throw new ArgumentException("The group must contain at least one document and each id once.", nameof(documents));
        }

        var group = Guid.CreateVersion7().ToString("N");
        var operations = documents.Select(document =>
        {
            BsyncIds.Validate(document.Id, nameof(documents));
            var copy = _clone(document);
            copy.UpdatedAt = _clock.Now();
            return new BsyncPushOperation<TDocument>(Guid.CreateVersion7().ToString("N"), copy.Id, _versions.TryGetValue(copy.Id, out var version) ? version : null, copy)
            {
                Group = group,
                GroupSize = documents.Count,
            };
        }).ToList();
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        var outcomes = (await _authority.PushAsync(context, new BsyncPushRequest<TDocument>(operations), cancellationToken).ConfigureAwait(false)).Outcomes;
        return [.. operations.Zip(outcomes).Select(pair => Result(pair.First.DocumentId, pair.Second))];
    }

    /// <inheritdoc />
    public async Task<BsyncWriteResult> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        var stored = await _reader.GetAsync(context, id, cancellationToken).ConfigureAwait(false);
        if (stored is null || stored.Document.Deleted)
        {
            return new BsyncWriteResult(id, BsyncConfirmation.NotFound);
        }

        var tombstone = _clone(stored.Document);
        tombstone.Deleted = true;
        tombstone.UpdatedAt = _clock.Now();

        // Base on the version the user saw; fall back to the one just read only if this instance never read it.
        var baseVersion = _versions.TryGetValue(id, out var seen) ? seen : stored.Version;
        return await PushAsync(tombstone, baseVersion, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>Always empty: without a local replica a conflicting write returns <see cref="BsyncConfirmation.Conflict"/> at once.</remarks>
    public Task<IReadOnlyList<BsyncDocumentConflict<TDocument>>> GetConflictsAsync(int limit = 100, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BsyncDocumentConflict<TDocument>>>([]);

    /// <inheritdoc />
    /// <remarks>Reached at once: writes are confirmed by the server before they return, and reads go to the server.</remarks>
    public Task<BsyncGoalResult> SyncAsync(BsyncGoal goal, TimeSpan budget, IProgress<BsyncProgress>? progress = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(new BsyncGoalResult(true, true, 0, [], default));

    /// <inheritdoc />
    /// <remarks>Always empty: without a local replica nothing waits for a decision.</remarks>
    public Task<BsyncIssuePage> GetIssuesAsync(int offset = 0, int limit = 100, CancellationToken cancellationToken = default) =>
        Task.FromResult(new BsyncIssuePage([], 0));

    /// <inheritdoc />
    public Task<BsyncWriteResult> ResolveConflictAsync(string id, TDocument resolved, CancellationToken cancellationToken = default) =>
        Task.FromResult(new BsyncWriteResult(id, BsyncConfirmation.NotFound));

    /// <inheritdoc />
    public Task<bool> DiscardConflictAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(false);

    /// <inheritdoc />
    /// <remarks>Always <see cref="BsyncConfirmation.NotFound"/>: a refused server-connected write is reported at once and nothing is kept.</remarks>
    public Task<BsyncWriteResult> RetryAsync(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult(new BsyncWriteResult(id, BsyncConfirmation.NotFound));

    /// <inheritdoc />
    /// <remarks>Always <see langword="false"/>: there are no unsynchronized changes.</remarks>
    public Task<bool> RevertAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(false);

    /// <inheritdoc />
    public IDisposable Subscribe(Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        return Subscribe(_ => onChanged());
    }

    /// <inheritdoc />
    /// <remarks>Ids come from the authority's commits in the caller's scope, gathered over one notification burst.</remarks>
    public IDisposable Subscribe(Action<BsyncChange> onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        lock (_subscribers)
        {
            _subscribers.Add(onChanged);
        }

        return new BsyncUnsubscriber(() =>
        {
            lock (_subscribers)
            {
                _subscribers.Remove(onChanged);
            }
        });
    }

    /// <summary>Stops listening to the authority (called when the circuit or request scope ends).</summary>
    public void Dispose()
    {
        if (_notifier is not null)
        {
            _notifier.Committed -= OnCommitted;
        }

        lock (_subscribers)
        {
            _subscribers.Clear();
        }
    }

    /// <summary>The number of active subscriptions (diagnostics).</summary>
    public int SubscriberCount
    {
        get
        {
            lock (_subscribers)
            {
                return _subscribers.Count;
            }
        }
    }

    private async Task<BsyncWriteResult> PushAsync(TDocument document, long? baseVersion, CancellationToken cancellationToken)
    {
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        var operation = new BsyncPushOperation<TDocument>(Guid.CreateVersion7().ToString("N"), document.Id, baseVersion, document);
        var outcome = (await _authority.PushAsync(context, new BsyncPushRequest<TDocument>([operation]), cancellationToken).ConfigureAwait(false)).Outcomes[0];
        return Result(document.Id, outcome);
    }

    private BsyncWriteResult Result(string id, BsyncPushOutcome<TDocument> outcome)
    {
        switch (outcome.Kind)
        {
            case BsyncPushOutcomeKind.Accepted:
                _versions[id] = outcome.Version!.Value;
                return new BsyncWriteResult(id, BsyncConfirmation.AcceptedByServer);
            case BsyncPushOutcomeKind.Conflict:
                _versions.TryRemove(id, out _);
                return new BsyncWriteResult(id, BsyncConfirmation.Conflict, "The document was changed by someone else. Reload it and try again.");
            case BsyncPushOutcomeKind.RetryLater when outcome.ErrorCode == BsyncPushErrorCodes.GroupAborted:
                return new BsyncWriteResult(id, BsyncConfirmation.Conflict, "Not saved: another document of the same group could not be saved.");
            default:
                return new BsyncWriteResult(id, BsyncConfirmation.Rejected, outcome.ErrorCode);
        }
    }

    private async Task<BsyncCallContext> ContextAsync(CancellationToken cancellationToken)
    {
        var context = await _context(cancellationToken).ConfigureAwait(false);
        _scope = context.Scope;
        return context;
    }

    private void OnCommitted(BsyncAuthorityCommit commit)
    {
        // Only this user's scope; a hint to re-query, never a data carrier.
        if (_scope is null || !string.Equals(commit.Scope, _scope, StringComparison.Ordinal))
        {
            return;
        }

        // D5: the burst's ids; a commit without ids (another process, a publisher) makes the whole burst unknown.
        lock (_subscribers)
        {
            if (commit.Ids.Count == 0)
            {
                _burstUnknown = true;
            }
            else
            {
                _burst.UnionWith(commit.Ids);
            }
        }

        // P15: one notification per burst, delivered off the committing thread (which serves another user's write).
        if (Interlocked.Exchange(ref _notificationPending, 1) == 0)
        {
            _ = NotifyAsync();
        }
    }

    private async Task NotifyAsync()
    {
        if (ChangeNotificationDelay > TimeSpan.Zero)
        {
            await Task.Delay(ChangeNotificationDelay).ConfigureAwait(false);
        }
        else
        {
            await Task.Yield();
        }

        // Cleared before notifying: a commit from now on schedules another notification, so none is lost.
        Volatile.Write(ref _notificationPending, 0);
        Action<BsyncChange>[] subscribers;
        BsyncChange change;
        lock (_subscribers)
        {
            subscribers = [.. _subscribers];
            change = _burstUnknown || _burst.Count == 0 ? BsyncChange.Unknown : new BsyncChange(BsyncChangeKind.Remote, [.. _burst]);
            _burst.Clear();
            _burstUnknown = false;
        }

        foreach (var subscriber in subscribers)
        {
            try
            {
                subscriber(change);
            }
            catch
            {
                // A failing component must not affect other users' writes.
            }
        }
    }
}
