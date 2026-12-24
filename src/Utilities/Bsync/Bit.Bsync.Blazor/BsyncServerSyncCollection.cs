using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace Bit.Bsync;

/// <summary>
/// A collection for server-connected rendering (Interactive Server, prerendering, static SSR): it reads and
/// writes the authority in-process as the current user, through the same authorization as HTTP clients. There
/// is no local replica, so nothing works offline, and every successful write is already accepted by the server.
/// </summary>
/// <remarks>
/// <para>
/// Register it per circuit or request (scoped). A write of a document instance this collection returned
/// (<see cref="GetAsync"/>, <see cref="QueryAsync"/>, or a successful save of that instance) uses as its base the version
/// that instance was read at, whatever was read since: an editor opened on an older version gets
/// <see cref="BsyncConfirmation.Conflict"/> instead of overwriting a newer one. A save that conflicted keeps the instance
/// bound to that version, so saving it again conflicts again: apply the edit to a document read again (or save it with the
/// conditional <see cref="SaveAsync(TDocument, BsyncHlcTimestamp, CancellationToken)"/>).
/// </para>
/// <para>
/// Only those returned instances are protected by the collection itself. Any other instance (a copy, a form model, a new
/// object) and <see cref="DeleteAsync"/> use as their base the version this collection last returned for the id (by
/// <see cref="GetAsync"/>, <see cref="QueryAsync"/>, a live query's refresh, or a successful save), and an id it never
/// returned is written as new (a delete then uses the version it reads itself). After a write of the id conflicted, copies
/// and deletes have no base until a read returns the id again: they are sent as new and conflict again, rather than a
/// delete falling back to a version no read showed. So a copy is protected against versions
/// no read showed, but not against a version a later read returned while the copy was open: save copies with the conditional
/// <see cref="SaveAsync(TDocument, BsyncHlcTimestamp, CancellationToken)"/>, which compares the revision the edit was made on.
/// Reads that return no document to the caller change no base: <see cref="CountAsync"/>, <see cref="GetItemStatusAsync"/> and
/// the reads a live query makes to judge whether a change affects it.
/// </para>
/// <para>
/// Every write is stamped by the server's clock after it observed the timestamp of the state it replaces (the state read,
/// or the stored one where the write reads it), so it never carries an earlier timestamp than that state (protocol section
/// 2.3). A successful write reports the stored document's <see cref="IBsyncEntity.UpdatedAt"/> as
/// <see cref="BsyncWriteResult.UpdatedAt"/>.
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
public sealed class BsyncServerSyncCollection<TDocument> : IBsyncCollection<TDocument>, IBsyncProbeReader<TDocument>, IDisposable
    where TDocument : class, IBsyncEntity
{
    private readonly IBsyncAuthority<TDocument> _authority;
    private readonly IBsyncDocumentReader<TDocument> _reader;
    private readonly Func<CancellationToken, Task<BsyncCallContext>> _context;
    private readonly BsyncHybridLogicalClock _clock;
    private readonly Func<TDocument, TDocument> _clone;
    private readonly IBsyncCommitNotifier? _notifier;
    // The state last returned (or written) for each id: the base of copies and deletes. After a conflict the id holds no
    // base (the default) until a read returns it again.
    private readonly ConcurrentDictionary<string, Known> _versions = new(StringComparer.Ordinal);
    // The state each returned instance was read at: an editor's instance keeps its own base (by reference), also after a
    // conflict.
    private readonly ConditionalWeakTable<TDocument, StrongBox<Known>> _seen = [];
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

        _versions[id] = new Known(stored.Version, stored.Document.UpdatedAt);
        return stored.Document.Deleted ? null : Returned(stored);
    }

    /// <inheritdoc />
    /// <remarks>Returns no document, so it changes the base of no later write.</remarks>
    public async Task<BsyncItemStatus?> GetItemStatusAsync(string id, CancellationToken cancellationToken = default) =>
        await PeekAsync(id, cancellationToken).ConfigureAwait(false) is null ? null : new BsyncItemStatus(BsyncItemState.Synced);

    /// <inheritdoc />
    Task<TDocument?> IBsyncProbeReader<TDocument>.ProbeAsync(string id, CancellationToken cancellationToken) => PeekAsync(id, cancellationToken);

    /// <summary>Reads a live document without making it the base of a later write.</summary>
    private async Task<TDocument?> PeekAsync(string id, CancellationToken cancellationToken)
    {
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        return await _reader.GetAsync(context, id, cancellationToken).ConfigureAwait(false) is { Document.Deleted: false } stored ? stored.Document : null;
    }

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
        await foreach (var stored in WalkAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!query.Matches(stored.Document))
            {
                continue;
            }

            if (skipped < query.Skip)
            {
                skipped++;
                continue;
            }

            matches.Add(Returned(stored));
            if (matches.Count == query.Limit)
            {
                break;
            }
        }

        return matches;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Streams through the scope once without keeping it (P12, P15), so it has no scan limit. It returns no documents, so it
    /// changes the base of no later write.
    /// </remarks>
    public async Task<int> CountAsync(BsyncQuery<TDocument>? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new BsyncQuery<TDocument>();
        BsyncQueries.Validate(query);
        var count = 0;
        await foreach (var stored in WalkAsync(cancellationToken).ConfigureAwait(false))
        {
            if (query.Matches(stored.Document))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// The scope's documents in id order, read from the authority one page at a time. Only the documents a caller returns
    /// become write bases (<see cref="Returned"/>).
    /// </summary>
    private async IAsyncEnumerable<BsyncStoredDocument<TDocument>> WalkAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        string? after = null;
        while (true)
        {
            var page = await _reader.ListAsync(context, 500, after, cancellationToken).ConfigureAwait(false);
            foreach (var stored in page)
            {
                yield return stored;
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
        Comparison<(BsyncIndexCursor? Cursor, BsyncStoredDocument<TDocument> Stored)> order = query.Index is { } index
            ? (a, b) => index.Compare(a.Cursor!.Value, b.Cursor!.Value)
            : query.Order is { } custom
                ? (a, b) => custom(a.Stored.Document, b.Stored.Document) is var result && result != 0 ? result : string.CompareOrdinal(a.Stored.Document.Id, b.Stored.Document.Id)
                : (a, b) => string.CompareOrdinal(a.Stored.Document.Id, b.Stored.Document.Id);

        // A max-heap: the root is the worst document kept, replaced when a better one arrives.
        var heap = new PriorityQueue<(BsyncIndexCursor? Cursor, BsyncStoredDocument<TDocument> Stored), (BsyncIndexCursor? Cursor, BsyncStoredDocument<TDocument> Stored)>(
            keep + 1, Comparer<(BsyncIndexCursor? Cursor, BsyncStoredDocument<TDocument> Stored)>.Create((a, b) => order(b, a)));
        await foreach (var stored in WalkAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!query.Matches(stored.Document))
            {
                continue;
            }

            var entry = (query.Index is { } range ? BsyncLocalStoreIndexing.CursorOf(range, stored.Document) : (BsyncIndexCursor?)null, stored);
            if (heap.Count < keep)
            {
                heap.Enqueue(entry, entry);
            }
            else if (order(entry, heap.Peek()) < 0)
            {
                heap.DequeueEnqueue(entry, entry);
            }
        }

        var best = new List<(BsyncIndexCursor? Cursor, BsyncStoredDocument<TDocument> Stored)>(heap.Count);
        while (heap.TryDequeue(out var entry, out _))
        {
            best.Add(entry);
        }

        best.Reverse(); // dequeued worst-first
        return [.. best.Skip(query.Skip).Select(e => Returned(e.Stored))];
    }

    /// <inheritdoc />
    public async Task<BsyncWriteResult> SaveAsync(TDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        BsyncIds.Validate(document.Id, nameof(document));
        var known = BaseOf(document);
        var copy = _clone(document);
        copy.UpdatedAt = Stamp(known.UpdatedAt);
        return await PushAsync(copy, known.Version, document, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The stored live document must still carry <paramref name="expected"/> as its <see cref="IBsyncEntity.UpdatedAt"/>
    /// (with <see cref="BsyncHlcTimestamp.MinValue"/>: no live document is stored, none or a tombstone); the write is then based
    /// on the stored version, so a change the authority commits between the check and the write makes it
    /// <see cref="BsyncConfirmation.Conflict"/> too. This works for any instance (a copy, a form model), whatever this
    /// collection returned or read since. A successful save binds <paramref name="document"/> to the written version, like
    /// <see cref="SaveAsync(TDocument, CancellationToken)"/>, and its <see cref="BsyncWriteResult.UpdatedAt"/> is the stored
    /// document's, so the next save of the same editor chains on it.
    /// </remarks>
    public async Task<BsyncWriteResult> SaveAsync(TDocument document, BsyncHlcTimestamp expected, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        BsyncIds.Validate(document.Id, nameof(document));
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        var stored = await _reader.GetAsync(context, document.Id, cancellationToken).ConfigureAwait(false);
        // Only a live document is a revision: a tombstone is no document to the reader (GetAsync returns null), so a
        // create-only save may replace it (based on its version), and no other revision matches it.
        var live = stored is { Document.Deleted: false } ? stored.Document.UpdatedAt : (BsyncHlcTimestamp?)null;
        if (expected == BsyncHlcTimestamp.MinValue ? live is not null : live != expected)
        {
            return new BsyncWriteResult(document.Id, BsyncConfirmation.Conflict, StaleMessage);
        }

        var copy = _clone(document);
        copy.UpdatedAt = Stamp(stored?.Document.UpdatedAt);
        return await PushAsync(copy, stored?.Version, document, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Each document is based on the version it was read at, as with <see cref="SaveAsync(TDocument, CancellationToken)"/>. If any of them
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
            var known = BaseOf(document);
            var copy = _clone(document);
            copy.UpdatedAt = Stamp(known.UpdatedAt);
            return new BsyncPushOperation<TDocument>(Guid.CreateVersion7().ToString("N"), copy.Id, known.Version, copy)
            {
                Group = group,
                GroupSize = documents.Count,
            };
        }).ToList();
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        var outcomes = (await _authority.PushAsync(context, new BsyncPushRequest<TDocument>(operations), cancellationToken).ConfigureAwait(false)).Outcomes;
        return [.. documents.Select((document, i) => Result(operations[i].Document, outcomes[i], document))];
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
        tombstone.UpdatedAt = Stamp(stored.Document.UpdatedAt);

        // Base on the version last returned for the id; fall back to the one just read only if this collection never
        // returned it. Reads that return nothing (counts, item status, live-query probes) never move it. After a conflict
        // the id has no base until a read returns it again: the delete is sent as new, which the stored document refuses.
        var baseVersion = _versions.TryGetValue(id, out var seen) ? seen.Version : stored.Version;
        return await PushAsync(tombstone, baseVersion, source: null, cancellationToken).ConfigureAwait(false);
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
    /// <remarks>Always <see cref="BsyncConfirmation.NotFound"/>: without a local replica no conflict is kept.</remarks>
    public Task<BsyncWriteResult> ResolveConflictAsync(string id, TDocument resolved, CancellationToken cancellationToken = default) =>
        Task.FromResult(new BsyncWriteResult(id, BsyncConfirmation.NotFound));

    /// <inheritdoc />
    /// <remarks>
    /// Always <see cref="BsyncConfirmation.NotFound"/>, like <see cref="ResolveConflictAsync(string, TDocument, CancellationToken)"/>:
    /// without a local replica no conflict is kept (a conflicting write reports <see cref="BsyncConfirmation.Conflict"/> at
    /// once), so there is nothing to resolve and nothing is written.
    /// </remarks>
    public Task<BsyncWriteResult> ResolveConflictAsync(string id, TDocument resolved, BsyncHlcTimestamp expectedServer, CancellationToken cancellationToken = default) =>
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

    /// <summary>Records the version of a document about to be returned, for the id and for the returned instance.</summary>
    private TDocument Returned(BsyncStoredDocument<TDocument> stored)
    {
        var known = new Known(stored.Version, stored.Document.UpdatedAt);
        _versions[stored.Document.Id] = known;
        _seen.AddOrUpdate(stored.Document, new StrongBox<Known>(known));
        return stored.Document;
    }

    /// <summary>
    /// The base of a write of <paramref name="document"/>: the state that instance was returned at, else the state last
    /// returned for its id, else none (written as new). After a conflict the id has none until a read returns it again.
    /// </summary>
    private Known BaseOf(TDocument document) =>
        _seen.TryGetValue(document, out var seen) ? seen.Value
        : _versions.TryGetValue(document.Id, out var known) ? known
        : default;

    /// <summary>
    /// A fresh timestamp for a write that replaces the state stamped <paramref name="replaced"/>: the clock first observes it
    /// (protocol section 2.3), so the write never carries an earlier timestamp than the state it replaces, whichever server
    /// process or replica stamped that state. A replaced stamp beyond the clock's drift limit is not observed.
    /// </summary>
    private BsyncHlcTimestamp Stamp(BsyncHlcTimestamp? replaced)
    {
        if (replaced is { } stamp && stamp != BsyncHlcTimestamp.MinValue)
        {
            try
            {
                return _clock.Update(stamp);
            }
            catch (BsyncClockDriftException)
            {
                // The clock refuses to follow a timestamp that far ahead; the authority judges the write as it is.
            }
        }

        return _clock.Now();
    }

    // source: the caller's instance, which takes the accepted version as the base of its next save.
    private async Task<BsyncWriteResult> PushAsync(TDocument document, long? baseVersion, TDocument? source, CancellationToken cancellationToken)
    {
        var context = await ContextAsync(cancellationToken).ConfigureAwait(false);
        var operation = new BsyncPushOperation<TDocument>(Guid.CreateVersion7().ToString("N"), document.Id, baseVersion, document);
        var outcome = (await _authority.PushAsync(context, new BsyncPushRequest<TDocument>([operation]), cancellationToken).ConfigureAwait(false)).Outcomes[0];
        return Result(document, outcome, source);
    }

    private const string StaleMessage = "The document was changed by someone else. Reload it and try again.";

    // written: the stamped copy that was sent; source: the caller's instance.
    private BsyncWriteResult Result(TDocument written, BsyncPushOutcome<TDocument> outcome, TDocument? source)
    {
        var id = written.Id;
        switch (outcome.Kind)
        {
            case BsyncPushOutcomeKind.Accepted:
                // The stored canonical document's timestamp: the authority keeps the origin timestamp, but a write handler
                // that rebuilds the document may not, and the next conditional save is checked against what is stored.
                var known = new Known(outcome.Version!.Value, outcome.Document?.UpdatedAt ?? written.UpdatedAt);
                _versions[id] = known;
                if (source is not null)
                {
                    _seen.AddOrUpdate(source, new StrongBox<Known>(known));
                }

                return new BsyncWriteResult(id, BsyncConfirmation.AcceptedByServer) { UpdatedAt = known.UpdatedAt };
            case BsyncPushOutcomeKind.Conflict:
                // The saved instance stays bound to the version it was read at, so saving it again conflicts again however
                // often the id is read meanwhile: its content predates the newer version. Copies and deletes have no base
                // until a read returns the id again: written as new, they conflict again with the stored document (a delete
                // never falls back to a version it read itself, which no read showed the caller).
                _versions[id] = default;
                return new BsyncWriteResult(id, BsyncConfirmation.Conflict, StaleMessage);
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

    /// <summary>
    /// A state of a document this collection returned or wrote: its version and timestamp. The default (no version) is no
    /// base: a write is sent as new.
    /// </summary>
    private readonly record struct Known(long? Version, BsyncHlcTimestamp? UpdatedAt);
}
