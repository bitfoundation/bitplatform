using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Orchestrates replication of a single collection between a local store and a server transport.
/// </summary>
/// <remarks>
/// <para>
/// Local writes (<see cref="WriteAsync(TDocument, CancellationToken)"/>, <see cref="DeleteAsync"/>) commit atomically to the store
/// and never wait for the network. Replication (<see cref="PullAsync"/>, <see cref="PushAsync"/>,
/// <see cref="SyncAsync"/>) is single-flight per engine: overlapping calls run one after another.
/// Every state change the engine makes is an atomic compare-and-transform in the store, so a local
/// edit made while a request is in flight is never overwritten or marked clean by that request.
/// </para>
/// <para>
/// Push operations carry a persisted operation id and immutable payload. When a response is lost the
/// same operation is resent, and a conforming server replays its original outcome instead of applying
/// the write again.
/// </para>
/// <para>
/// Only one engine may replicate a given store at a time; the single-flight guarantee does not extend
/// across engine instances or processes.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncEngine<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly IBsyncLocalStore<TDocument> _store;
    private readonly IBsyncTransport<TDocument> _transport;
    private readonly IBsyncConflictHandler<TDocument> _conflictHandler;
    private readonly BsyncHybridLogicalClock _clock;
    private readonly BsyncOptions<TDocument> _options;
    private readonly Func<TDocument, TDocument> _clone;
    // Compares two documents' full content (null: the engine knows no JSON metadata for the document type).
    private readonly Func<TDocument, TDocument, bool>? _sameContent;
    private readonly SemaphoreSlim _replicationGate = new(1, 1);
    private readonly object _observerGate = new();
    private ImmutableObserverList _observers = ImmutableObserverList.Empty;
    private readonly object _initGate = new();
    private readonly BsyncDiagnostics.QueueState _queue;
    private readonly KeyValuePair<string, object?> _nameTag;
    private Task? _initialization;

    // What the server advertised on the last pull page (null: not known yet in this engine instance).
    private volatile IReadOnlyList<string>? _serverFeatures;
    private volatile BsyncLimits? _serverLimits;
    private long _compactedThrough;
    private volatile bool _serverTimeKnown;

    // The retention horizon the last pull page reported (0: none). Valid while _resendNeedsPull is false.
    private long _retentionHorizon;

    // A4: the confirmed revisions of documents whose accepted write took away the caller's read access and whose clean
    // copies were purged since, so a goal waiting for such a revision (BsyncGoal.Documents) still sees it accepted. Kept in
    // memory for the waits of this process, oldest dropped beyond MaxPurgedConfirmed.
    private readonly Dictionary<string, long> _purgedConfirmed = new(StringComparer.Ordinal);
    private readonly Queue<string> _purgedConfirmedOrder = new();
    private const int MaxPurgedConfirmed = 1024;

    // Whether a create sent before (its answer lost) must wait for a pull before it is resent: set from the start (a
    // previous process may have left one) and whenever a push leaves an outcome unknown, cleared by a pull page. The pull
    // is what tells the engine whether the server's history moved past the point where the create was sent: a reset after
    // an expiry, or the retention horizon.
    private volatile bool _resendNeedsPull = true;

    /// <summary>
    /// Creates an engine for one collection that clones documents with reflection-based JSON. Not
    /// trim/AOT safe; use the overload that takes a cloner in trimmed or AOT-compiled apps.
    /// </summary>
    /// <param name="store">The local persistence layer.</param>
    /// <param name="transport">The client-side view of the server.</param>
    /// <param name="clock">
    /// The Hybrid Logical Clock used to stamp local writes. Before its first write the engine advances
    /// it past the store's high-water mark, so timestamps are not reused after a restart.
    /// </param>
    /// <param name="conflictHandler">
    /// The conflict strategy. Defaults to <see cref="BsyncDeferConflictHandler{TDocument}"/>: keep conflicts for resolution.
    /// </param>
    /// <param name="options">Optional tuning; sensible defaults are used when omitted.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    [RequiresUnreferencedCode("Clones documents with reflection-based JSON. Use the constructor that takes a cloner for trimmed or AOT targets.")]
    [RequiresDynamicCode("Clones documents with reflection-based JSON. Use the constructor that takes a cloner for trimmed or AOT targets.")]
    public BsyncEngine(
        IBsyncLocalStore<TDocument> store,
        IBsyncTransport<TDocument> transport,
        BsyncHybridLogicalClock clock,
        IBsyncConflictHandler<TDocument>? conflictHandler = null,
        BsyncOptions<TDocument>? options = null)
        : this(store, transport, clock, static doc => BsyncDocumentCloner.JsonClone(doc), conflictHandler, options)
    {
        _sameContent = static (a, b) => JsonSerializer.SerializeToUtf8Bytes(a).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(b));
    }

    /// <summary>Creates an engine for one collection with an explicit, trim/AOT-safe cloner.</summary>
    /// <param name="store">The local persistence layer.</param>
    /// <param name="transport">The client-side view of the server.</param>
    /// <param name="clock">The Hybrid Logical Clock used to stamp local writes.</param>
    /// <param name="cloner">
    /// Returns a deep, independent copy of a document, for example <c>doc =&gt; doc.Clone()</c> or
    /// <see cref="BsyncDocumentCloner.Json{T}"/> with source-generated metadata.
    /// </param>
    /// <param name="conflictHandler">The conflict strategy. Defaults to <see cref="BsyncDeferConflictHandler{TDocument}"/>.</param>
    /// <param name="options">Optional tuning; sensible defaults are used when omitted.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    public BsyncEngine(
        IBsyncLocalStore<TDocument> store,
        IBsyncTransport<TDocument> transport,
        BsyncHybridLogicalClock clock,
        Func<TDocument, TDocument> cloner,
        IBsyncConflictHandler<TDocument>? conflictHandler = null,
        BsyncOptions<TDocument>? options = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(cloner);

        _options = options ?? new BsyncOptions<TDocument>();
        ArgumentNullException.ThrowIfNull(_options.TimeProvider);
        _options.Validate();
        _store = store;
        _transport = transport;
        _clock = clock;
        _conflictHandler = conflictHandler ?? new BsyncDeferConflictHandler<TDocument>();
        _clone = cloner;
        // A cloner made by BsyncDocumentCloner.Json carries the JSON metadata the engine compares contents with.
        _sameContent = BsyncJsonCloner<TDocument>.ContentComparer(cloner);
        _nameTag = new KeyValuePair<string, object?>(BsyncDiagnostics.NameTag, _options.DiagnosticsName);
        _queue = BsyncDiagnostics.Track(this, _options.DiagnosticsName);
    }

    /// <summary>
    /// Creates an engine that compares documents' contents with <paramref name="documentType"/> (sessions of the client
    /// builder), whatever <paramref name="cloner"/> is.
    /// </summary>
    internal BsyncEngine(
        IBsyncLocalStore<TDocument> store,
        IBsyncTransport<TDocument> transport,
        BsyncHybridLogicalClock clock,
        Func<TDocument, TDocument> cloner,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<TDocument>? documentType,
        IBsyncConflictHandler<TDocument>? conflictHandler,
        BsyncOptions<TDocument>? options)
        : this(store, transport, clock, cloner, conflictHandler, options)
    {
        if (documentType is not null)
        {
            _sameContent ??= BsyncJsonCloner<TDocument>.ContentComparer(documentType);
        }
    }

    /// <summary>Returns the app-visible documents in the local store.</summary>
    public async Task<IReadOnlyList<TDocument>> QueryAsync(bool includeDeleted = false, CancellationToken cancellationToken = default) =>
        Upgraded(await _store.QueryAsync(includeDeleted, cancellationToken).ConfigureAwait(false));

    /// <summary>Returns up to <paramref name="limit"/> app-visible documents after <paramref name="afterId"/>, in ordinal id order (bounded paging).</summary>
    public async Task<IReadOnlyList<TDocument>> QueryPageAsync(string? afterId, int limit, bool includeDeleted = false, CancellationToken cancellationToken = default) =>
        Upgraded(await _store.QueryPageAsync(afterId, limit, includeDeleted, cancellationToken).ConfigureAwait(false));

    /// <summary>Returns up to <paramref name="limit"/> live documents of an index range after <paramref name="after"/> (ADR-018).</summary>
    public async Task<IReadOnlyList<TDocument>> QueryIndexAsync(BsyncIndexQuery<TDocument> query, BsyncIndexCursor? after, int limit, CancellationToken cancellationToken = default) =>
        Upgraded(await _store.QueryIndexAsync(query, after, limit, cancellationToken).ConfigureAwait(false));

    // C5: documents stored by an older app, in the current shape.
    private IReadOnlyList<TDocument> Upgraded(IReadOnlyList<TDocument> documents) =>
        _options.Upgrade is { } upgrade ? [.. documents.Select(upgrade)] : documents;

    private IReadOnlyList<BsyncRecord<TDocument>> Upgraded(IReadOnlyList<BsyncRecord<TDocument>> records) =>
        _options.Upgrade is null ? records : [.. records.Select(record => Upgraded(record)!)];

    private TDocument Upgraded(TDocument document) => _options.Upgrade is { } upgrade ? upgrade(document) : document;

    private BsyncRecord<TDocument>? Upgraded(BsyncRecord<TDocument>? record) =>
        _options.Upgrade is not { } upgrade || record is null
            ? record
            : record with
            {
                Current = upgrade(record.Current),
                Base = record.Base is { } baseDocument ? upgrade(baseDocument) : null,
                Pending = record.Pending is { } pending ? pending with { Payload = upgrade(pending.Payload) } : null,
                Observed = record.Observed is { } observed ? upgrade(observed) : null,
                Conflict = record.Conflict is { } conflict
                    ? conflict with
                    {
                        Server = upgrade(conflict.Server),
                        Local = upgrade(conflict.Local),
                        Base = conflict.Base is { } b ? upgrade(b) : null,
                        Earlier = [.. conflict.Earlier.Select(upgrade)],
                    }
                    : null,
            };

    /// <summary>
    /// Rewrites up to <paramref name="limit"/> stored records after <paramref name="afterId"/> in the current shape with
    /// <see cref="BsyncOptions{TDocument}.Upgrade"/> (C5), so index keys and pushes no longer depend on the lazy upgrade.
    /// Sync state (pending work, versions, conflicts) is unchanged, and so is a pending operation: it may already have been
    /// sent, so it is resent exactly as it was prepared. Returns the id to continue after, or
    /// <see langword="null"/> when every record was visited: call it in pages, for example at start-up or when idle.
    /// </summary>
    public async Task<string?> UpgradeStoredAsync(string? afterId = null, int limit = 200, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        if (_options.Upgrade is null)
        {
            return null;
        }

        var page = await _store.QueryPageAsync(afterId, limit, includeDeleted: true, cancellationToken).ConfigureAwait(false);
        if (page.Count == 0)
        {
            return null;
        }

        await _store.UpdateAsync(
            [.. page.Select(document => new BsyncRecordUpdate<TDocument>(document.Id, record => Upgraded(record) is { } upgraded ? upgraded with { Pending = record!.Pending } : null) { ResultUnused = true })],
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return page.Count < limit ? null : page[^1].Id;
    }

    /// <summary>Whether index queries read stored keys, rebuilding unusable keys first when allowed (P11).</summary>
    public Task<bool> PrepareIndexAsync(BsyncIndex<TDocument> index, CancellationToken cancellationToken = default) =>
        _store.PrepareIndexAsync(index, cancellationToken);

    /// <summary>Counts the live documents without reading them (P12).</summary>
    public Task<int> CountLiveAsync(CancellationToken cancellationToken = default) =>
        _store.CountLiveAsync(cancellationToken);

    /// <summary>Counts the live documents of an index range (ADR-018).</summary>
    public Task<int> CountIndexAsync(BsyncIndexQuery<TDocument> query, CancellationToken cancellationToken = default) =>
        _store.CountIndexAsync(query, cancellationToken);

    /// <summary>Returns the stored record (including sync metadata) for <paramref name="id"/>.</summary>
    public async Task<BsyncRecord<TDocument>?> GetAsync(string id, CancellationToken cancellationToken = default) =>
        Upgraded(await _store.GetAsync(id, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Registers <paramref name="onChange"/> to be called after every committed store transaction made by
    /// this engine that changed at least one record: one call per transaction, listing the changed ids.
    /// Dispose the result to stop observing.
    /// </summary>
    /// <remarks>
    /// Callbacks run synchronously on the thread that committed, after the commit, and must be quick;
    /// UI code should dispatch to its own context. An exception from a callback is passed to
    /// <paramref name="onError"/> (or ignored) and never affects replication. Changes made by other store
    /// instances or processes are not observed.
    /// </remarks>
    public IDisposable Observe(Action<BsyncChange> onChange, Action<Exception>? onError = null)
    {
        ArgumentNullException.ThrowIfNull(onChange);
        var observer = new Observer(onChange, onError);
        lock (_observerGate)
        {
            _observers = _observers.Add(observer);
        }

        return new Subscription(this, observer);
    }

    /// <summary>Returns the number of documents with local changes not yet confirmed by the server.</summary>
    public Task<int> CountDirtyAsync(CancellationToken cancellationToken = default) =>
        _store.CountDirtyAsync(cancellationToken);

    /// <summary>
    /// One-shot headless sync (task C4), for background tasks with a time limit: runs <see cref="SyncAsync"/> until no work
    /// remains, <paramref name="maxRuns"/> runs were made, or <paramref name="timeBudget"/> ran out. Running out of time is
    /// not an error: the result reports <see cref="BsyncResult.HasRemainingWork"/>, every applied page and acknowledged
    /// operation is already committed with its checkpoint, and the next call resumes from there. When a run moves nothing
    /// and only defers work (a retry-later answer, a document held back by <see cref="BsyncOptions{TDocument}.ReadyToPush"/>),
    /// the next run waits, from one second doubling up to 30 seconds; when that wait would end after the budget, the call
    /// returns at once with <see cref="BsyncResult.HasRemainingWork"/>.
    /// </summary>
    /// <remarks>
    /// The counts of work done (<see cref="BsyncResult.Pulled"/>, <see cref="BsyncResult.Pushed"/>, conflicts, rejections, ...)
    /// add up every run. <see cref="BsyncResult.Deferred"/> is what the last run left held back: work deferred by an earlier
    /// run and uploaded by a later one is not outstanding, so a call whose last run drained the queue is
    /// <see cref="BsyncResult.IsComplete"/>.
    /// </remarks>
    public async Task<BsyncResult> SyncForAsync(TimeSpan timeBudget, int maxRuns = int.MaxValue, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeBudget, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRuns, 1);
        if (timeBudget == TimeSpan.Zero)
        {
            BsyncCooperativeDeadline.RecordStop("sync_for", cancellationToken, false, true);
            cancellationToken.ThrowIfCancellationRequested();
            return new BsyncResult { HasRemainingWork = true };
        }
        using var budget = new BsyncCooperativeDeadline(timeBudget, _options.TimeProvider, cancellationToken, "sync_for");
        var total = default(BsyncResult);
        var idleRuns = 0;
        for (var run = 0; run < maxRuns; run++)
        {
            try
            {
                _ = budget.Remaining;
                var result = await SyncAsync(budget.Token).ConfigureAwait(false);
                // Work done adds up; what is still held back is the last run's alone (a deferral that a later run uploaded
                // is not outstanding work).
                total += result;
                total = total with { Deferred = result.Deferred };
                // Include gate waits and callbacks that return successfully after ignoring cancellation.
                _ = budget.Remaining;
                if (!result.HasRemainingWork)
                    return total with { HasRemainingWork = false };

                // What remains was held back (retry-later, an outcome missing, ReadyToPush, the conflict budget). A run that
                // moved nothing waits before trying again, longer each time, instead of pulling and pushing in a tight loop
                // until the budget runs out; when the next attempt would come after the deadline, it returns now. Conflicts
                // do not count as progress: a document that conflicts on every attempt uses up its conflict budget in each
                // run and is deferred, and a conflict that was settled leaves nothing for the next run to do at once.
                idleRuns = result is { Deferred: > 0, Pulled: 0, Pushed: 0, Rejected: 0, Removed: 0 } ? idleRuns + 1 : 0;
                if (idleRuns > 0 && run + 1 < maxRuns)
                {
                    var wait = IdleBackoff(idleRuns);
                    if (wait >= budget.Remaining)
                        return total with { HasRemainingWork = true };
                    await Task.Delay(wait, _options.TimeProvider, budget.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && budget.Expired)
            {
                return total with { HasRemainingWork = true };
            }
        }

        return total with { HasRemainingWork = true };
    }

    /// <summary>
    /// The wait before run number <paramref name="idleRuns"/> + 1 of <see cref="SyncForAsync"/> after runs that only
    /// deferred work: one second, doubling up to 30 seconds, with jitter so replicas held back by the same server do not
    /// retry in step.
    /// </summary>
    private static TimeSpan IdleBackoff(int idleRuns) =>
        TimeSpan.FromMilliseconds(Math.Min(1_000 * Math.Pow(2, Math.Min(idleRuns - 1, 16)), 30_000) * (0.5 + (Random.Shared.NextDouble() / 2)));

    /// <summary>Counts records that need a decision: kept conflicts and parked rejections (task C5).</summary>
    public async Task<BsyncIssueCounts> CountIssuesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        return await _store.CountIssuesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Commits a local create or update and queues it for push. A copy of <paramref name="document"/>
    /// is stored with a fresh HLC timestamp; the caller's object is not modified. The last-known server
    /// baseline is preserved so conflicts are still detected against it.
    /// </summary>
    /// <exception cref="ArgumentException">The document id is invalid.</exception>
    /// <exception cref="BsyncReadOnlyException">The replica is <see cref="BsyncMode.PullOnly"/>.</exception>
    public Task<BsyncLocalWriteReceipt> WriteAsync(TDocument document, CancellationToken cancellationToken = default) =>
        WriteCoreAsync(document, null, cancellationToken);

    /// <summary>
    /// Commits a local create or update like <see cref="WriteAsync(TDocument, CancellationToken)"/>, but only if the stored
    /// document is still the revision the edit was made on: a conditional save for an editor that keeps a copy open while
    /// sync runs. Checked atomically with the write. When a pull (another device's edit), a conflict decision, a revert or
    /// another local save changed the document since, nothing is written and <see cref="BsyncStaleWriteException"/> is thrown:
    /// read the document again and apply the edit to it.
    /// </summary>
    /// <param name="document">The edited document.</param>
    /// <param name="expected">
    /// The <see cref="IBsyncEntity.UpdatedAt"/> of the revision the edit was made on: the value the document had when the app
    /// read it (<see cref="QueryAsync"/>, <see cref="GetAsync"/>), or <see cref="BsyncLocalWriteReceipt.UpdatedAt"/> of the
    /// previous save from the same editor. <see cref="BsyncHlcTimestamp.MinValue"/> creates the document only if this replica
    /// holds no live document for it: none, a deleted one (a tombstone) or one hidden after a reset
    /// (<see cref="BsyncRecord{TDocument}.MissingAfterReset"/>), which the collection's reads do not return either (a refusal then
    /// reports <see cref="BsyncStaleWriteException.Expected"/> as <see langword="null"/>). Any other value matches only a live
    /// document: a document deleted or hidden since it was read is refused.
    /// </param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <remarks>
    /// <para>A revision is identified by its origin timestamp, which every local edit renews and every other device's edit carries
    /// as its own; the server's acceptance of this replica's own edit keeps it (even when the server's write handler adjusted
    /// the document), so saves from one editor chain on their receipts while the edits upload in the background. The check
    /// relies on the authority giving every other server state a new origin timestamp, including content it publishes
    /// itself (the reference authorities stamp one when published content changes): a server state that changed content
    /// under the timestamp the editor read cannot be told apart from the revision read.</para>
    /// <para>One background step renews the timestamp of this replica's own edit: when the server rejects it with
    /// <c>clock-skew</c> (the device clock is ahead) and <see cref="BsyncOptions{TDocument}.RestampSkewedWrites"/> is on, the edit
    /// is stamped again and resent (ADR-017). An editor that chains on the receipt of that edit then gets a refusal: read the
    /// document again (it shows the same content under the new timestamp) and save on it.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">The document id is invalid.</exception>
    /// <exception cref="BsyncReadOnlyException">The replica is <see cref="BsyncMode.PullOnly"/>.</exception>
    /// <exception cref="BsyncStaleWriteException">The stored document is no longer the expected revision.</exception>
    public Task<BsyncLocalWriteReceipt> WriteAsync(TDocument document, BsyncHlcTimestamp expected, CancellationToken cancellationToken = default) =>
        WriteCoreAsync(document, expected, cancellationToken);

    private async Task<BsyncLocalWriteReceipt> WriteCoreAsync(TDocument document, BsyncHlcTimestamp? expected, CancellationToken cancellationToken)
    {
        EnsureWritable();
        ArgumentNullException.ThrowIfNull(document);
        BsyncIds.Validate(document.Id, nameof(document));
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);

        var copy = _clone(document);
        copy.UpdatedAt = _clock.Now();
        var stale = false;
        BsyncHlcTimestamp? found = null;
        var results = await CommitAsync(BsyncChangeKind.Local,
            [new BsyncRecordUpdate<TDocument>(copy.Id, existing =>
            {
                // A store may run a transform more than once: the outcome is decided by the committed state it last saw. Only
                // a live document is a revision: a tombstone or a record hidden after a reset is no document to the app
                // (GetAsync and queries do not return it), so a create-only save may replace it and no other revision matches it.
                found = existing is { MissingAfterReset: false, Current.Deleted: false } ? existing.Current.UpdatedAt : null;
                stale = expected is { } condition && (condition == BsyncHlcTimestamp.MinValue ? found is not null : found != condition);
                return stale ? null
                    : existing is null ? new BsyncRecord<TDocument>(copy, null, IsDirty: true) { LocalRevision = 1 }
                    : Edit(existing, copy);
            })],
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (stale)
        {
            throw new BsyncStaleWriteException(copy.Id, expected == BsyncHlcTimestamp.MinValue ? null : expected, found);
        }

        return new BsyncLocalWriteReceipt(copy.Id, results[0].Record!.LocalRevision, copy.UpdatedAt);
    }

    /// <summary>
    /// Soft-deletes the document with <paramref name="id"/> (stores a tombstone and queues it for push).
    /// Returns <see langword="null"/> without writing if the document is unknown locally.
    /// </summary>
    /// <exception cref="BsyncReadOnlyException">The replica is <see cref="BsyncMode.PullOnly"/>.</exception>
    public async Task<BsyncLocalWriteReceipt?> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        EnsureWritable();
        BsyncIds.Validate(id);
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);

        var stamp = _clock.Now();
        var results = await CommitAsync(BsyncChangeKind.Local,
            [new BsyncRecordUpdate<TDocument>(id, existing =>
            {
                if (existing is null)
                {
                    return null;
                }

                var tombstone = _clone(existing.Current); // transforms are pure: never mutate the stored record
                tombstone.Deleted = true;
                tombstone.UpdatedAt = stamp;
                return Edit(existing, tombstone);
            })],
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return results[0] is { Changed: true, Record: { } record }
            ? new BsyncLocalWriteReceipt(id, record.LocalRevision, stamp)
            : null;
    }

    /// <summary>
    /// Commits several local writes as one <b>dependency group</b>: they are stored atomically, uploaded in one request,
    /// and the server applies them all or none (protocol §4.1). Use it for changes that are only meaningful together,
    /// such as an order and its lines. Pass documents with <see cref="IBsyncEntity.Deleted"/> set to delete them in the group.
    /// </summary>
    /// <remarks>
    /// <para>If one change of the group conflicts or is rejected, nothing of the group is applied. A conflict resolved by
    /// the conflict handler is resent with the rest of the group; a conflict kept for the user, a conflict settled with the
    /// server state, or a rejection parks the other changes with <see cref="BsyncPushErrorCodes.GroupFailed"/>. Resolving
    /// (<see cref="ResolveConflictAsync(string, TDocument, CancellationToken)"/>), retrying (<see cref="RetryRejectedAsync"/>),
    /// discarding (<see cref="DiscardConflictAsync"/>) or reverting (<see cref="RevertAsync"/>) any member releases the parked ones.</para>
    /// <para>A document whose change in an earlier group is not confirmed yet keeps that dependency: the earlier group and the
    /// new one are merged into one group, applied all or nothing, so no part of the earlier group is uploaded without it.</para>
    /// <para>Groups are sent only to servers that advertise <see cref="BsyncFeatures.Groups"/>; with other servers the changes
    /// are parked with <see cref="BsyncPushErrorCodes.GroupsUnsupported"/> instead of being applied one by one. A group is sent in
    /// one request, so keep it within the server's operation limit.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">The list is empty, or an id is invalid or repeated.</exception>
    public async Task<IReadOnlyList<BsyncLocalWriteReceipt>> WriteGroupAsync(IReadOnlyList<TDocument> documents, CancellationToken cancellationToken = default)
    {
        EnsureWritable();
        ArgumentNullException.ThrowIfNull(documents);
        if (documents.Count == 0)
        {
            throw new ArgumentException("A group needs at least one document.", nameof(documents));
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var document in documents)
        {
            ArgumentNullException.ThrowIfNull(document, nameof(documents));
            BsyncIds.Validate(document.Id, nameof(documents));
            if (!ids.Add(document.Id))
            {
                throw new ArgumentException($"The document '{document.Id}' appears twice in the group.", nameof(documents));
            }
        }

        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);

        // A document may still belong to an earlier group whose changes are not confirmed yet. Moving it to the new group
        // alone would leave the rest of the earlier group to be uploaded without it: the groups are merged instead, so every
        // dependency stated so far still holds (the merged group is applied all or nothing).
        var members = new List<string>(ids.Count);
        members.AddRange(documents.Select(static d => d.Id));
        var absorbed = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < members.Count; i++)
        {
            if (await _store.GetAsync(members[i], cancellationToken).ConfigureAwait(false) is { Group: { } earlier } record
                && (record.IsDirty || record.Conflict is not null) && absorbed.Add(earlier.Id))
            {
                members.AddRange(earlier.Members.Where(ids.Add));
            }
        }

        var group = new BsyncGroup(Guid.CreateVersion7().ToString("N"), members);
        var copies = documents.Select(document =>
        {
            var copy = _clone(document);
            copy.UpdatedAt = _clock.Now();
            return copy;
        }).ToList();
        var results = await CommitAsync(
            BsyncChangeKind.Local,
            [
                .. copies.Select(copy => new BsyncRecordUpdate<TDocument>(copy.Id, existing => existing is null
                    ? new BsyncRecord<TDocument>(copy, null, IsDirty: true) { LocalRevision = 1, Group = group }
                    : Edit(existing, copy) with { Group = group })),
                .. members.Skip(copies.Count).Select(member => new BsyncRecordUpdate<TDocument>(member, existing =>
                    existing is { Group: { } earlier } && (existing.IsDirty || existing.Conflict is not null) && absorbed.Contains(earlier.Id)
                        ? existing with { Group = group }
                        : null)),
            ],
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return [.. copies.Select((copy, i) => new BsyncLocalWriteReceipt(copy.Id, results[i].Record!.LocalRevision, copy.UpdatedAt))];
    }

    /// <summary>
    /// Returns up to <paramref name="limit"/> records with an unresolved conflict, in the current shape like
    /// <see cref="GetAsync"/> (<see cref="BsyncOptions{TDocument}.Upgrade"/>, including the earlier local changes a conflict keeps).
    /// </summary>
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetConflictsAsync(int limit = 100, CancellationToken cancellationToken = default) =>
        Upgraded(await _store.GetConflictsAsync(limit, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Resolves a kept conflict with <paramref name="resolved"/>, which becomes a new local edit based on the latest
    /// server state the replica knows. Returns <see langword="null"/> if the document has no unresolved conflict.
    /// </summary>
    public Task<BsyncLocalWriteReceipt?> ResolveConflictAsync(string id, TDocument resolved, CancellationToken cancellationToken = default) =>
        ResolveConflictCoreAsync(id, resolved, null, cancellationToken);

    /// <summary>
    /// Resolves a kept conflict like <see cref="ResolveConflictAsync(string, TDocument, CancellationToken)"/>, but only if
    /// its server side is still the state the decision was made against. Checked atomically with the resolution. When a
    /// pull brought a newer server state meanwhile (the conflict now offers it), nothing is written and
    /// <see cref="BsyncStaleWriteException"/> is thrown: read the conflict again and decide against the newer state.
    /// Returns <see langword="null"/> if the document has no unresolved conflict.
    /// </summary>
    /// <param name="id">The document id.</param>
    /// <param name="resolved">The decided document.</param>
    /// <param name="expectedServer">
    /// The <see cref="IBsyncEntity.UpdatedAt"/> of the conflict's <see cref="BsyncConflict{TDocument}.Server"/> side as the
    /// app read it (<see cref="GetConflictsAsync"/>, <see cref="GetAsync"/>). Like the revision of a conditional save, a
    /// server state is identified by its origin timestamp (see <see cref="WriteAsync(TDocument, BsyncHlcTimestamp, CancellationToken)"/>).
    /// </param>
    /// <param name="cancellationToken">Cancels the resolution.</param>
    /// <exception cref="BsyncReadOnlyException">The replica is <see cref="BsyncMode.PullOnly"/>.</exception>
    /// <exception cref="BsyncStaleWriteException">The conflict's server side is no longer the expected state.</exception>
    public Task<BsyncLocalWriteReceipt?> ResolveConflictAsync(string id, TDocument resolved, BsyncHlcTimestamp expectedServer, CancellationToken cancellationToken = default) =>
        ResolveConflictCoreAsync(id, resolved, expectedServer, cancellationToken);

    private async Task<BsyncLocalWriteReceipt?> ResolveConflictCoreAsync(string id, TDocument resolved, BsyncHlcTimestamp? expectedServer, CancellationToken cancellationToken)
    {
        EnsureWritable();
        BsyncIds.Validate(id);
        ArgumentNullException.ThrowIfNull(resolved);
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        var copy = _clone(resolved);
        copy.Id = id;
        copy.UpdatedAt = _clock.Now();
        var stale = false;
        BsyncHlcTimestamp? found = null;
        var results = await CommitAsync(
            BsyncChangeKind.Local,
            [new BsyncRecordUpdate<TDocument>(id, existing =>
            {
                // A store may run a transform more than once: the outcome is decided by the committed state it last saw.
                found = existing?.Conflict?.Server.UpdatedAt;
                stale = expectedServer is { } condition && found is { } actual && actual != condition;
                return existing?.Conflict is null || stale
                    ? null
                    : existing with { Current = copy, IsDirty = true, LocalRevision = existing.LocalRevision + 1, Rejection = null, Conflict = null, MissingAfterReset = false };
            })],
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (stale)
        {
            throw new BsyncStaleWriteException(id, expectedServer == BsyncHlcTimestamp.MinValue ? null : expectedServer, found);
        }

        if (results[0] is not { Changed: true, Record: { } record })
        {
            return null;
        }

        await ReleaseGroupAsync(record.Group, cancellationToken).ConfigureAwait(false);
        return new BsyncLocalWriteReceipt(id, record.LocalRevision, copy.UpdatedAt);
    }

    /// <summary>
    /// Discards a kept conflict: the local change is dropped and the server state stays. Returns whether one existed. The
    /// other changes of its dependency group, parked while the conflict waited, are released and sent without it.
    /// </summary>
    public async Task<bool> DiscardConflictAsync(string id, CancellationToken cancellationToken = default)
    {
        BsyncIds.Validate(id);
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        var results = await CommitAsync(
            BsyncChangeKind.Local,
            // The record shows the latest known server state again (it may have shown the local edit, D7). An edit made on the
            // server state after the conflict was kept (server view) is not the conflict's local change: it stays and is uploaded.
            [new BsyncRecordUpdate<TDocument>(id, existing => existing?.Conflict is null ? null : existing with
            {
                Conflict = null,
                Current = !existing.IsDirty && existing.Base is { } server ? _clone(server) : existing.Current,
            })],
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (results[0] is not { Changed: true, Record: { } record })
        {
            return false;
        }

        await ReleaseGroupAsync(record.Group, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Returns up to <paramref name="limit"/> records whose latest local change the server rejected, in the current shape
    /// like <see cref="GetAsync"/> (<see cref="BsyncOptions{TDocument}.Upgrade"/>).
    /// </summary>
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> GetRejectedAsync(int limit = 100, CancellationToken cancellationToken = default) =>
        Upgraded(await _store.GetRejectedAsync(limit, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Sends a rejected change again, as a new operation with a fresh timestamp (for example after the server's rules
    /// or the device clock were fixed). Returns <see langword="null"/> if the record is not rejected.
    /// </summary>
    public async Task<BsyncLocalWriteReceipt?> RetryRejectedAsync(string id, CancellationToken cancellationToken = default)
    {
        EnsureWritable();
        BsyncIds.Validate(id);
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        var stamp = _clock.Now();
        var results = await CommitAsync(
            BsyncChangeKind.Local,
            [new BsyncRecordUpdate<TDocument>(id, existing =>
            {
                if (existing?.Rejection is null)
                {
                    return null;
                }

                var copy = _clone(existing.Current);
                copy.UpdatedAt = stamp;
                return existing with
                {
                    Current = copy,
                    IsDirty = true,
                    LocalRevision = existing.LocalRevision + 1,
                    Pending = null,
                    Rejection = null,
                    // Retrying a create parked because its earlier attempt's outcome is unknown is the decision to create the
                    // document again: it is sent as a new create.
                    SentGeneration = existing.Rejection.ErrorCode == BsyncPushErrorCodes.OutcomeUnknown ? null : existing.SentGeneration,
                };
            })],
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (results[0] is not { Changed: true, Record: { } record })
        {
            return null;
        }

        await ReleaseGroupAsync(record.Group, cancellationToken).ConfigureAwait(false);
        return new BsyncLocalWriteReceipt(id, record.LocalRevision, stamp);
    }

    /// <summary>Clears the <see cref="BsyncPushErrorCodes.GroupFailed"/> and <see cref="BsyncPushErrorCodes.GroupsUnsupported"/> parking of a group's other changes.</summary>
    private async Task ReleaseGroupAsync(BsyncGroup? group, CancellationToken cancellationToken)
    {
        if (group is null)
        {
            return;
        }

        await CommitAsync(
            BsyncChangeKind.Local,
            [.. group.Members.Select(member => new BsyncRecordUpdate<TDocument>(member, existing =>
                existing is { Group: { } g, Rejection.ErrorCode: BsyncPushErrorCodes.GroupFailed or BsyncPushErrorCodes.GroupsUnsupported } && g.Id == group.Id
                    ? existing with { Rejection = null, Pending = null }
                    : null))],
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Parks the pushable changes of <paramref name="group"/> (a member failed, or groups are unsupported).</summary>
    private async Task ParkGroupAsync(BsyncGroup group, string code, string message, CancellationToken cancellationToken)
    {
        await CommitAsync(BsyncChangeKind.Sync, ParkUpdates(group, group.Members, code, message), cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The updates that park the pushable changes of <paramref name="group"/> among <paramref name="members"/>.</summary>
    private static List<BsyncRecordUpdate<TDocument>> ParkUpdates(BsyncGroup group, IEnumerable<string> members, string code, string message) =>
        [.. members.Select(member => new BsyncRecordUpdate<TDocument>(member, existing =>
            existing is { IsDirty: true, Rejection: null, Group: { } g } && g.Id == group.Id
                ? existing with { Rejection = new BsyncRejection(existing.LocalRevision, code, message) }
                : null))];

    /// <summary>
    /// Discards the unsynchronized local change of one document (pending or rejected) and returns it to the newest
    /// server state the replica knows (after a reset, of the server's new history). A document the server has never
    /// confirmed, or that the snapshot after a reset did not contain, is hidden like a missing record until a pull brings
    /// it. Returns whether there was a change to discard.
    /// </summary>
    /// <remarks>
    /// An operation already sent cannot be recalled: if the server accepted it before the revert, the next pull shows
    /// that state. A kept conflict is not affected; see <see cref="DiscardConflictAsync"/>. The other changes of the
    /// document's dependency group, parked because of it, are released and sent without it.
    /// </remarks>
    public async Task<bool> RevertAsync(string id, CancellationToken cancellationToken = default)
    {
        BsyncIds.Validate(id);
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        var cursor = await _store.GetCursorAsync(cancellationToken).ConfigureAwait(false);
        var results = await CommitAsync(
            BsyncChangeKind.Local,
            [new BsyncRecordUpdate<TDocument>(id, existing =>
            {
                if (existing is not { IsDirty: true })
                {
                    return null;
                }

                var clean = existing with { IsDirty = false, LocalRevision = existing.LocalRevision + 1, Pending = null, Rejection = null, Observed = null, ObservedVersion = null, SentGeneration = null };

                // After a reset the server's history may have changed (a restore). A record that the completed snapshot did
                // not bring has no server state in the current history: its base and anything observed before belong to the
                // old one, and showing them again would bring back state the server lost. It is hidden like a missing
                // record; its base stays, so a new edit is still sent on it and the server decides (protocol section 6.1).
                if (existing.Generation < cursor.Generation && !cursor.Resnapshot)
                {
                    return clean with { Current = existing.Base is { } lost ? _clone(lost) : existing.Current, MissingAfterReset = true };
                }

                // A server state pulled while the change waited is the newest the replica knows: newer than the base in the
                // same generation, and after a reset from the new history, so it wins even with a lower version than a base
                // from the old one. (While a resnapshot runs, its later pages or its sweep settle what a revert left from
                // the old history.) A record hidden because the caller may no longer read it stays hidden.
                if (existing.ObservedVersion is { } observed && existing.Observed is { } newer)
                {
                    return clean with { Current = _clone(newer), Base = _clone(newer), BaseVersion = observed };
                }

                return existing.Base is { } confirmed
                    ? clean with { Current = _clone(confirmed) }
                    : clean with { MissingAfterReset = true };
            })],
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (results[0] is not { Changed: true, Record: { } record })
        {
            return false;
        }

        // The cursor was read before the commit and outside the replication gate: a resnapshot that completed in between
        // skipped the record (it was still dirty), and the revert above took it for confirmed in the current history. A
        // clean record of an older generation after a completed resnapshot has no server state in the current history:
        // it is hidden as the sweep would have hidden it.
        var now = await _store.GetCursorAsync(cancellationToken).ConfigureAwait(false);
        if (record is { IsDirty: false, MissingAfterReset: false } && record.Generation < now.Generation && !now.Resnapshot)
        {
            var revision = record.LocalRevision;
            await CommitAsync(
                BsyncChangeKind.Local,
                [new BsyncRecordUpdate<TDocument>(id, existing =>
                    existing is { IsDirty: false, MissingAfterReset: false } && existing.LocalRevision == revision && existing.Generation < now.Generation
                        ? existing with { Current = existing.Base is { } lost ? _clone(lost) : existing.Current, MissingAfterReset = true }
                        : null)],
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        await ReleaseGroupAsync(record.Group, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Returns every record that holds local work: unsynchronized changes (pending or rejected) and kept conflicts,
    /// with their pending operations. Use it to move work to a rebuilt or new store with
    /// <see cref="ImportLocalChangesAsync"/>, or to show it to support. Not bounded: it reads all such records.
    /// </summary>
    public async Task<IReadOnlyList<BsyncRecord<TDocument>>> ExportLocalChangesAsync(CancellationToken cancellationToken = default)
    {
        var byId = new Dictionary<string, BsyncRecord<TDocument>>(StringComparer.Ordinal);
        foreach (var record in (await _store.GetPendingAsync(int.MaxValue, cancellationToken: cancellationToken).ConfigureAwait(false))
            .Concat(await _store.GetRejectedAsync(int.MaxValue, cancellationToken).ConfigureAwait(false))
            .Concat(await _store.GetConflictsAsync(int.MaxValue, cancellationToken).ConfigureAwait(false)))
        {
            byId[record.Current.Id] = record;
        }

        return [.. byId.Values.OrderBy(static r => r.Current.Id, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Adds exported local work to this replica. A record is imported only where this replica has no local work of
    /// its own for the id (absent, or clean without a conflict); pending operations keep their ids, so a resend is
    /// replayed by the server rather than applied twice. The exported members of a dependency group are imported together
    /// or not at all: when one of them is skipped, so are the others. Returns the ids that were skipped.
    /// </summary>
    /// <remarks>
    /// Where this replica already holds a newer server state of the document than the imported change was made on, that
    /// state is kept as the newest known one (as if a pull had brought it while the change waited): the change is still
    /// sent on its own base, so the server detects the conflict, and <see cref="RevertAsync"/> returns to that newer state
    /// rather than to the older base the change came with.
    /// </remarks>
    public async Task<IReadOnlyList<string>> ImportLocalChangesAsync(IReadOnlyList<BsyncRecord<TDocument>> records, CancellationToken cancellationToken = default)
    {
        EnsureWritable();
        ArgumentNullException.ThrowIfNull(records);
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        var generation = (await _store.GetCursorAsync(cancellationToken).ConfigureAwait(false)).Generation;
        var skipped = new List<string>();

        // A group member imported without the others would be uploaded as a smaller group, applying part of what was meant
        // to be applied all or nothing (protocol §4.1). The exported members of a group form one unit, committed in one
        // transaction, and a unit with a member this replica has local work for is skipped whole.
        var units = new List<List<BsyncRecord<TDocument>>>();
        foreach (var unit in records.GroupBy(static r => r.Group?.Id ?? "\0" + r.Current.Id, StringComparer.Ordinal))
        {
            var members = unit.ToList();
            var blocked = false;
            if (members[0].Group is not null)
            {
                foreach (var member in members)
                {
                    blocked |= !Importable(await _store.GetAsync(member.Current.Id, cancellationToken).ConfigureAwait(false));
                }
            }

            if (blocked)
            {
                skipped.AddRange(members.Select(static m => m.Current.Id));
            }
            else
            {
                units.Add(members);
            }
        }

        var batch = new List<List<BsyncRecord<TDocument>>>();
        var size = 0;
        foreach (var unit in units)
        {
            if (batch.Count > 0 && size + unit.Count > _options.PushBatchSize)
            {
                await ImportBatchAsync(batch, generation, skipped, cancellationToken).ConfigureAwait(false);
                batch.Clear();
                size = 0;
            }

            batch.Add(unit);
            size += unit.Count;
        }

        if (batch.Count > 0)
        {
            await ImportBatchAsync(batch, generation, skipped, cancellationToken).ConfigureAwait(false);
        }

        foreach (var record in records)
        {
            _clock.Update(record.Current.UpdatedAt);
            if (record.Pending is { } pending)
            {
                _clock.Update(pending.Payload.UpdatedAt);
            }
        }

        return skipped;
    }

    /// <summary>
    /// The imported copy of <paramref name="record"/> over this replica's clean record <paramref name="existing"/>, if any.
    /// A server state this replica pulled in the current generation that is newer than the imported base (or than nothing,
    /// for an imported create) stays known as observed, with the current generation: a revert returns to it, and the base
    /// the change was made on still goes with the change (and, like a pull while a change waits, a clean copy is never
    /// rolled back to an older state).
    /// </summary>
    private BsyncRecord<TDocument> Import(BsyncRecord<TDocument>? existing, BsyncRecord<TDocument> record, long generation)
    {
        // Generations of another store do not compare with this one's: a change sent there counts as sent in this generation.
        var imported = CloneRecord(record) with
        {
            Generation = Math.Min(record.Generation, generation),
            MissingAfterReset = false,
            SentGeneration = record.SentGeneration is null ? null : generation,
        };
        if (existing is { IsDirty: false, MissingAfterReset: false } && existing.Generation == generation && existing.KnownVersion is { } known
            && (imported.KnownVersion is not { } carried || known > carried))
        {
            imported = imported.IsDirty
                ? imported with { Observed = _clone(existing.Current), ObservedVersion = known, Generation = generation }
                : imported with
                {
                    // A kept conflict imported over a newer clean copy: its server side becomes that newer state (D7).
                    Current = imported.Conflict is not null && _options.KeptConflictView == BsyncKeptConflictView.Local ? imported.Current : _clone(existing.Current),
                    Conflict = WithServer(imported.Conflict, existing.Current, known),
                    Base = existing.Base is { } newer ? _clone(newer) : null,
                    BaseVersion = known,
                    Observed = null,
                    ObservedVersion = null,
                    Generation = generation,
                };
        }

        return imported;
    }

    /// <summary>Whether an exported record may be imported over <paramref name="existing"/> (no local work of this replica's own).</summary>
    private static bool Importable(BsyncRecord<TDocument>? existing) => existing is null or { IsDirty: false, Conflict: null };

    /// <summary>
    /// Imports whole units (a record, or the exported members of a dependency group) in one transaction. A group whose
    /// member got local work in the meantime is imported only in part: the imported members are parked with
    /// <see cref="BsyncPushErrorCodes.GroupFailed"/>, so they are not uploaded without it.
    /// </summary>
    private async Task ImportBatchAsync(List<List<BsyncRecord<TDocument>>> units, long generation, List<string> skipped, CancellationToken cancellationToken)
    {
        var records = units.SelectMany(static u => u).ToList();
        var results = await CommitAsync(
            BsyncChangeKind.Local,
            [.. records.Select(record => new BsyncRecordUpdate<TDocument>(record.Current.Id, existing =>
                Importable(existing)
                    ? Import(existing, record, generation)
                    : null))],
            cancellationToken: cancellationToken).ConfigureAwait(false);
        var notImported = new HashSet<string>(records.Where((_, i) => !results[i].Changed).Select(static r => r.Current.Id), StringComparer.Ordinal);
        skipped.AddRange(records.Select(static r => r.Current.Id).Where(notImported.Contains));
        foreach (var unit in units)
        {
            if (unit[0].Group is { } group && unit.Any(m => notImported.Contains(m.Current.Id)))
            {
                await CommitAsync(
                    BsyncChangeKind.Local,
                    ParkUpdates(group, unit.Select(static m => m.Current.Id).Where(id => !notImported.Contains(id)), BsyncPushErrorCodes.GroupFailed,
                        "Another change of the same group was not imported; resolve or retry it."),
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private BsyncRecord<TDocument> CloneRecord(BsyncRecord<TDocument> record) => record with
    {
        Current = _clone(record.Current),
        Base = record.Base is { } confirmed ? _clone(confirmed) : null,
        Observed = record.Observed is { } observed ? _clone(observed) : null,
        Pending = record.Pending is { } pending ? pending with { Payload = _clone(pending.Payload) } : null,
        Conflict = record.Conflict is { } conflict
            ? conflict with { Server = _clone(conflict.Server), Local = _clone(conflict.Local), Base = conflict.Base is { } ancestor ? _clone(ancestor) : null }
            : null,
    };

    /// <summary>Runs a full sync: pull server changes, then push local writes.</summary>
    public async Task<BsyncResult> SyncAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        await _replicationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await RunAsync("sync", async () =>
            {
                var pull = await PullCoreAsync(cancellationToken).ConfigureAwait(false);
                var push = await PushCoreAsync(cancellationToken).ConfigureAwait(false);
                return pull + push;
            }).ConfigureAwait(false);
        }
        finally
        {
            _replicationGate.Release();
        }
    }

    /// <summary>
    /// Pulls change-feed pages after the stored checkpoint and applies each page, together with its
    /// checkpoint, in one atomic store update. Records with unconfirmed local changes are left untouched
    /// so their divergence is resolved during push.
    /// </summary>
    /// <remarks>
    /// When the server can no longer serve the stored checkpoint (<see cref="BsyncResetRequiredException"/>),
    /// the engine starts a new generation and pulls a full snapshot. Pending local changes and their
    /// operations are kept. Clean records the snapshot does not contain are marked
    /// <see cref="BsyncRecord{TDocument}.MissingAfterReset"/> and hidden from queries; they are not deleted
    /// on the server.
    /// </remarks>
    public async Task<BsyncResult> PullAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        await _replicationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await RunAsync("pull", () => PullCoreAsync(cancellationToken)).ConfigureAwait(false);
        }
        finally
        {
            _replicationGate.Release();
        }
    }

    /// <summary>
    /// Pushes pending local changes in batches until the queue is drained or a work budget is reached.
    /// Accepted operations adopt the server's authoritative state unless the record was edited again in
    /// the meantime; conflicts are resolved by the configured <see cref="IBsyncConflictHandler{TDocument}"/>.
    /// </summary>
    /// <remarks>
    /// It may pull first, at most once per call (as <see cref="PullAsync"/> does), and its result then includes the pull's
    /// counts. A replica that never pulled (its stored checkpoint is the start of the feed) and has pending work pulls
    /// before it pushes, as <see cref="SyncAsync"/> does: a later pull from the start would claim the replica holds nothing,
    /// so a document it pushed and then lost access to would never reach it as a removal (protocol section 3.2). A create
    /// whose earlier attempt got no answer is resent only after a pull answered after that attempt (it tells whether the
    /// server's history moved on, protocol section 5), so when such a create is due and no pull has run since, the push
    /// runs one before it reads the queue again. Dependency groups also wait for the server's features, which a pull
    /// reports: before this engine's first pull they are not sent.
    /// </remarks>
    public async Task<BsyncResult> PushAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
        await _replicationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await RunAsync("push", () => PushCoreAsync(cancellationToken, pullIfNeverPulled: true)).ConfigureAwait(false);
        }
        finally
        {
            _replicationGate.Release();
        }
    }

    /// <summary>Runs one replication operation inside a trace span, and records its duration and the queue afterwards.</summary>
    private async Task<BsyncResult> RunAsync(string operation, Func<Task<BsyncResult>> run)
    {
        using var activity = BsyncDiagnostics.ActivitySource.StartActivity($"bsync.{operation}");
        activity?.SetTag(BsyncDiagnostics.NameTag, _options.DiagnosticsName);
        var started = Stopwatch.GetTimestamp();
        var result = "error";
        string? errorType = null;
        try
        {
            var outcome = await run().ConfigureAwait(false);
            result = outcome.IsComplete ? "complete" : "incomplete";
            if (activity is not null)
            {
                activity.SetTag("bsync.pulled", outcome.Pulled);
                activity.SetTag("bsync.pushed", outcome.Pushed);
                activity.SetTag("bsync.conflicts", outcome.Conflicts);
                activity.SetTag("bsync.rejected", outcome.Rejected);
                activity.SetTag("bsync.deferred", outcome.Deferred);
                activity.SetTag("bsync.reset", outcome.ResetPerformed);
                activity.SetTag("bsync.result", result);
            }

            return outcome;
        }
        catch (Exception error)
        {
            errorType = error switch
            {
                BsyncTransportException transport => transport.ErrorCode,
                OperationCanceledException => "cancelled",
                _ => error.GetType().Name,
            };
            activity?.SetStatus(ActivityStatusCode.Error, errorType);
            activity?.SetTag("error.type", errorType);
            throw;
        }
        finally
        {
            if (BsyncDiagnostics.RunDuration.Enabled)
            {
                var tags = new TagList { _nameTag, { "bsync.operation", operation }, { "bsync.result", result } };
                if (errorType is not null)
                {
                    tags.Add("error.type", errorType);
                }

                BsyncDiagnostics.RunDuration.Record(Stopwatch.GetElapsedTime(started).TotalSeconds, tags);
            }

            await MeasureQueueAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Refreshes the queue gauges, only while someone listens to them.</summary>
    private async Task MeasureQueueAsync()
    {
        if (!BsyncDiagnostics.QueueDepth.Enabled && !BsyncDiagnostics.QueueOldestAge.Enabled && !BsyncDiagnostics.Issues.Enabled)
        {
            return;
        }

        try
        {
            if (BsyncDiagnostics.Issues.Enabled)
            {
                _queue.Issues = await _store.CountIssuesAsync(CancellationToken.None).ConfigureAwait(false);
            }

            var depth = await _store.CountDirtyAsync(CancellationToken.None).ConfigureAwait(false);
            var oldest = await _store.GetPendingAsync(1, cancellationToken: CancellationToken.None).ConfigureAwait(false);
            _queue.Update(depth, oldest.Count == 0 ? null : oldest[0].Current.UpdatedAt.WallTime);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Diagnostics must never change the outcome of a run (the store may be closing, for example).
        }
    }

    private static string OutcomeName(BsyncPushOutcomeKind kind) => kind switch
    {
        BsyncPushOutcomeKind.Accepted => "accepted",
        BsyncPushOutcomeKind.Conflict => "conflict",
        BsyncPushOutcomeKind.Rejected => "rejected",
        BsyncPushOutcomeKind.RetryLater => "retry-later",
        _ => "unknown",
    };

    private Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        lock (_initGate)
        {
            // Shared by all callers, so it must not observe any one caller's cancellation.
            if (_initialization is null || _initialization.IsFaulted)
            {
                _initialization = InitializeAsync();
            }

            return _initialization.WaitAsync(cancellationToken);
        }
    }

    private async Task InitializeAsync()
    {
        var highWater = await _store.GetClockHighWaterAsync(CancellationToken.None).ConfigureAwait(false);
        if (highWater != BsyncHlcTimestamp.MinValue)
        {
            _clock.Update(highWater);
        }
    }

    private async Task<BsyncResult> PullCoreAsync(CancellationToken cancellationToken)
    {
        var applied = 0;
        var removed = 0;
        var compacted = 0;
        var reset = false;
        var cursor = await _store.GetCursorAsync(cancellationToken).ConfigureAwait(false);

        for (var page = 0; page < _options.MaxPullPages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            BsyncPullResult<TDocument> result;
            var sent = _clock.PhysicalMilliseconds();
            try
            {
                result = await _transport
                    .PullAsync(new BsyncPullRequest(cursor.Checkpoint, PullBatchSize) { Features = ReplicaFeatures, Replica = _clock.Replica ?? _clock.Node }, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (BsyncResetRequiredException required) when (!cursor.Checkpoint.IsStart)
            {
                // Start a new generation and a full snapshot, atomically. Local records are untouched. After a change
                // of access or retention, records the snapshot lacks are removed rather than kept hidden.
                cursor = new BsyncReplicaCursor(required.Restart ?? BsyncCheckpoint.Start, cursor.Generation + 1, Resnapshot: true, PurgeMissing: required.Reason is BsyncResetReasons.ScopeChanged or BsyncResetReasons.Expired);
                await CommitAsync(BsyncChangeKind.Remote, required.Reason == BsyncResetReasons.Epoch ? await CarrySentAsync(cursor.Generation, cancellationToken).ConfigureAwait(false) : [], cursor, cancellationToken).ConfigureAwait(false);
                reset = true;
                BsyncDiagnostics.Resets.Add(1, _nameTag, new KeyValuePair<string, object?>("bsync.reason", required.Reason));
                Activity.Current?.AddEvent(new ActivityEvent("bsync.reset", tags: new ActivityTagsCollection { ["bsync.reason"] = required.Reason }));
                continue;
            }

            ValidatePullPage(result, cursor.Checkpoint);
            // The server answered the stored checkpoint without a reset: its retention has not passed it, and the horizon
            // below is current. Creates whose answers were lost may be resent now (or are parked, PrepareOperationsAsync).
            Interlocked.Exchange(ref _retentionHorizon,
                result.Features?.Contains(BsyncFeatures.Retention, StringComparer.Ordinal) == true && result.RetentionHorizon is { } reported ? reported : 0);
            _resendNeedsPull = false;
            _serverFeatures = result.Features ?? [];
            _serverLimits = result.Features?.Contains(BsyncFeatures.Limits, StringComparer.Ordinal) == true
                && result.Limits is { MaxOperationsPerPush: > 0, MaxPageSize: > 0 } limits ? limits : null;
            if (result.Features?.Contains(BsyncFeatures.ServerTime, StringComparer.Ordinal) == true && result.ServerTime is { } serverTime)
            {
                CorrectClock(serverTime, sent, _clock.PhysicalMilliseconds());
            }

            var generation = cursor.Generation;
            var updates = new List<BsyncRecordUpdate<TDocument>>(result.Changes.Count);
            var removals = result.Features?.Contains(BsyncFeatures.Removals, StringComparer.Ordinal) == true ? result.Removals ?? [] : [];
            if (removals.Count > 0)
            {
                // ADR-015: clean copies leave the device. The purge runs before the page commits, so an interrupted run
                // repeats it (it is idempotent); records with local changes or a kept conflict are hidden in the same
                // atomic update as the page, and their uploads are answered forbidden and parked.
                removed += await _store.PurgeAsync(removals, generation + 1, cancellationToken).ConfigureAwait(false);
                foreach (var id in removals)
                {
                    updates.Add(new BsyncRecordUpdate<TDocument>(id, existing =>
                        existing is { MissingAfterReset: false } && (existing.IsDirty || existing.Conflict is not null)
                            ? Hide(existing, generation)
                            : null));
                }

                Notify(new BsyncChange(BsyncChangeKind.Remote, removals));
            }

            foreach (var change in result.Changes)
            {
                // Keep the local clock ahead of every timestamp observed from other replicas.
                _clock.Update(change.Document.UpdatedAt);
                updates.Add(new BsyncRecordUpdate<TDocument>(change.Document.Id, existing => ApplyRemote(existing, change, generation)));
            }

            var next = cursor with { Checkpoint = result.Checkpoint };
            var results = await CommitAsync(BsyncChangeKind.Remote, updates, next, cancellationToken).ConfigureAwait(false);

            // D4: tombstones the server has purged are kept by nobody else; drop this replica's clean copies too, so they
            // do not accumulate forever. Versions compare only within the current generation.
            if (result.Features?.Contains(BsyncFeatures.Retention, StringComparer.Ordinal) == true
                && result.RetentionHorizon is { } horizon && horizon > Interlocked.Read(ref _compactedThrough) && !next.Resnapshot)
            {
                compacted += await _store.PurgeTombstonesAsync(horizon, generation, cancellationToken).ConfigureAwait(false);
                Interlocked.Exchange(ref _compactedThrough, horizon);
            }
            // The removal updates come first in the batch, then one per change.
            removed += results.Take(removals.Count).Count(static r => r.Changed);
            var changed = results.Skip(removals.Count).Count(static r => r.Changed);
            applied += changed;
            BsyncDiagnostics.PulledChanges.Add(changed, _nameTag);
            cursor = next;

            if (!result.HasMore)
            {
                var swept = cursor.Resnapshot
                    ? await CompleteResnapshotAsync(cursor, cancellationToken).ConfigureAwait(false)
                    : default;
                return new BsyncResult(applied, 0, 0)
                {
                    ResetPerformed = reset,
                    MissingAfterReset = swept.Hidden,
                    PurgedAfterReset = swept.Purged,
                    Removed = removed,
                    Compacted = compacted,
                };
            }
        }

        return new BsyncResult(applied, 0, 0) { HasRemainingWork = true, ResetPerformed = reset, Removed = removed, Compacted = compacted };
    }

    /// <summary>
    /// The updates that carry the sent changes of this replica into the generation <paramref name="generation"/> started by
    /// a restore (an <see cref="BsyncResetReasons.Epoch"/> reset). A restored server decides a resend with the receipts and
    /// documents of its restored history, and a create the restore lost is meant to be uploaded again (protocol section
    /// 6.1); after any other reset a create sent before it is parked instead (PrepareOperationsAsync), because the server's
    /// retention, not a restore, may have removed its receipt and a later deletion. Committed with the new cursor.
    /// Only changes sent in the generation the restore ended are carried: one sent before an earlier reset of another kind
    /// keeps that older generation (the earlier reset still parks it), and one parked with
    /// <see cref="BsyncPushErrorCodes.OutcomeUnknown"/> stays parked, also after a later edit (an edit keeps that parking),
    /// until it is retried or reverted.
    /// </summary>
    private async Task<List<BsyncRecordUpdate<TDocument>>> CarrySentAsync(long generation, CancellationToken cancellationToken)
    {
        var updates = new List<BsyncRecordUpdate<TDocument>>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in (await _store.GetPendingAsync(int.MaxValue, cancellationToken: cancellationToken).ConfigureAwait(false))
            .Concat(await _store.GetRejectedAsync(int.MaxValue, cancellationToken).ConfigureAwait(false)))
        {
            if ((record.SentGeneration is not null || record.Pending is not null) && ids.Add(record.Current.Id))
            {
                // An operation stored without the mark (by an earlier version) counts as sent in the generation that ended.
                updates.Add(new BsyncRecordUpdate<TDocument>(record.Current.Id, existing =>
                    existing is { IsDirty: true } && existing.Rejection?.ErrorCode != BsyncPushErrorCodes.OutcomeUnknown
                    && (existing.SentGeneration is { } sent ? sent == generation - 1 : existing.Pending is not null)
                        ? existing with { SentGeneration = generation }
                        : null)
                {
                    Pure = true,
                    ResultUnused = true,
                });
            }
        }

        return updates;
    }

    /// <summary>
    /// Marks clean records that the completed snapshot did not contain as missing (or purges them), in bounded
    /// batches, then leaves resnapshot mode. Safe to repeat after a crash: the cursor stays in resnapshot mode
    /// until every stale record is handled.
    /// </summary>
    private async Task<(int Hidden, int Purged)> CompleteResnapshotAsync(BsyncReplicaCursor cursor, CancellationToken cancellationToken)
    {
        var hidden = 0;
        var purged = 0;
        var generation = cursor.Generation;
        string? after = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // P12: each batch continues after the previous one. When the end is reached, one more pass from the start
            // catches a record that became stale behind the position (a local change acknowledged meanwhile).
            var stale = await _store.GetStaleAsync(generation, _options.PullBatchSize, after, cancellationToken).ConfigureAwait(false);
            if (stale.Count == 0)
            {
                if (after is not null)
                {
                    after = null;
                    continue;
                }

                await CommitAsync(BsyncChangeKind.Remote, [], cursor with { Resnapshot = false, PurgeMissing = false }, cancellationToken).ConfigureAwait(false);
                return (hidden, purged);
            }

            after = stale[^1].Current.Id;

            if (cursor.PurgeMissing)
            {
                var ids = stale.Select(static r => r.Current.Id).ToList();
                purged += await _store.PurgeAsync(ids, generation, cancellationToken).ConfigureAwait(false);
                Notify(new BsyncChange(BsyncChangeKind.Remote, ids));

                // A record that keeps an unresolved conflict still holds a local change, so it is not purged; it is
                // hidden like after an epoch reset (the conflict stays listed). The loop below handles it.
            }

            var updates = stale
                .Select(record => new BsyncRecordUpdate<TDocument>(record.Current.Id, existing =>
                    existing is { IsDirty: false, MissingAfterReset: false } && existing.Generation < generation
                        ? Hide(existing, generation)
                        : null))
                .ToList();
            var results = await CommitAsync(BsyncChangeKind.Remote, updates, cancellationToken: cancellationToken).ConfigureAwait(false);
            hidden += results.Count(static r => r.Changed);
        }
    }

    /// <summary>
    /// Sends a batch. When the server refuses it as too large (<c>payload-too-large</c>, nothing applied), sends each half
    /// separately, down to a single document or dependency group. One that is too large on its own is parked locally with
    /// a <see cref="BsyncPushErrorCodes.PayloadTooLarge"/> rejection, so the rest of the queue keeps moving (I19); after making
    /// it smaller, <see cref="RetryRejectedAsync"/> sends it as a new operation.
    /// </summary>
    private async Task<List<BsyncPushOutcome<TDocument>>> SendSplittingAsync(IReadOnlyList<BsyncPushOperation<TDocument>> operations, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _transport.PushAsync(new BsyncPushRequest<TDocument>(operations) { Features = ReplicaFeatures }, cancellationToken).ConfigureAwait(false);
            return response?.Outcomes is { } outcomes ? [.. outcomes] : throw new BsyncProtocolException("The server returned no push result.");
        }
        catch (BsyncTransportException tooLarge) when (tooLarge.ErrorCode == BsyncErrorCodes.PayloadTooLarge && !tooLarge.IsTransient)
        {
            // A group is never split: its members are applied together or not at all (protocol §4.1).
            var units = operations
                .Select((operation, index) => (operation, key: operation.Group ?? "\0" + index.ToString(CultureInfo.InvariantCulture)))
                .GroupBy(pair => pair.key, StringComparer.Ordinal)
                .Select(unit => unit.Select(pair => pair.operation).ToList())
                .ToList();
            if (units.Count == 1)
            {
                return [.. operations.Select(o => BsyncPushOutcome<TDocument>.Rejected(o.OperationId, BsyncPushErrorCodes.PayloadTooLarge, "Too large for the server, even on its own. Make it smaller, then retry it."))];
            }

            var half = units.Count / 2;
            var first = await SendSplittingAsync([.. units.Take(half).SelectMany(u => u)], cancellationToken).ConfigureAwait(false);
            var second = await SendSplittingAsync([.. units.Skip(half).SelectMany(u => u)], cancellationToken).ConfigureAwait(false);
            return [.. first, .. second];
        }
    }

    /// <summary>
    /// Task D2: estimates the server's clock at the midpoint of the request. When this device's clock is ahead (by a second
    /// or more, beyond network jitter), the local clock is corrected by the difference, so writes are stamped with times
    /// the server accepts instead of being rejected with <c>clock-skew</c>. A clock that is behind is left alone: the server
    /// accepts its writes, and origin timestamps stay the device's own.
    /// </summary>
    private void CorrectClock(long serverTime, long sent, long received)
    {
        _serverTimeKnown = true;
        var offset = serverTime - (sent + ((received - sent) / 2));
        _clock.PhysicalOffset = offset <= -1_000 ? TimeSpan.FromMilliseconds(offset) : TimeSpan.Zero;
    }

    /// <summary>The response features this replica understands, sent with every pull.</summary>
    private static readonly IReadOnlyList<string> ReplicaFeatures = [BsyncFeatures.Removals];

    // The configured batch sizes, clamped to the limits the server advertised (feature "limits"), so a replica never
    // sends a push the server must refuse as too large.
    private int PullBatchSize => _serverLimits is { } limits ? Math.Min(_options.PullBatchSize, limits.MaxPageSize) : _options.PullBatchSize;

    private int PushBatchSize => _serverLimits is { } limits ? Math.Min(_options.PushBatchSize, limits.MaxOperationsPerPush) : _options.PushBatchSize;

    private void ValidatePullPage(BsyncPullResult<TDocument>? result, BsyncCheckpoint requested)
    {
        if (result?.Changes is null)
        {
            throw new BsyncProtocolException("The server returned no pull result.");
        }

        if (result.Changes.Count > PullBatchSize)
        {
            throw new BsyncProtocolException("The server returned more changes than requested.");
        }

        if (result.HasMore && result.Checkpoint == requested)
        {
            throw new BsyncProtocolException("The server reported more changes without advancing the checkpoint.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var change in result.Changes)
        {
            if (change?.Document is null || !BsyncIds.IsValid(change.Document.Id) || change.Version < 1)
            {
                throw new BsyncProtocolException("The server returned a malformed change.");
            }

            if (!ids.Add(change.Document.Id))
            {
                throw new BsyncProtocolException($"The server returned document '{change.Document.Id}' twice in one page.");
            }
        }

        foreach (var id in result.Removals ?? [])
        {
            if (!BsyncIds.IsValid(id) || !ids.Add(id))
            {
                throw new BsyncProtocolException("The server returned a malformed or repeated removal.");
            }
        }

        if (ids.Count > PullBatchSize)
        {
            throw new BsyncProtocolException("The server returned more entries than requested.");
        }
    }

    private void EnsureWritable()
    {
        if (_options.Mode == BsyncMode.PullOnly)
        {
            throw new BsyncReadOnlyException();
        }
    }

    private BsyncRecord<TDocument>? ApplyRemote(BsyncRecord<TDocument>? existing, BsyncRemoteChange<TDocument> change, long generation)
    {
        // A pull-only replica never edits, so it never needs the base copy that conflict detection and merges use.
        var pullOnly = _options.Mode == BsyncMode.PullOnly;
        if (existing is null)
        {
            return new BsyncRecord<TDocument>(_clone(change.Document), pullOnly ? null : _clone(change.Document), IsDirty: false)
            {
                BaseVersion = change.Version,
                Generation = generation,
            };
        }

        // Never regress to an older or equal server version (duplicate or reordered delivery). Versions
        // from an earlier generation are not compared: after a restore the server may legitimately serve
        // an older state than the replica last saw. A hidden record is the exception for the version it
        // already knows: it left the caller's view without a new version (ADR-015), and the same version
        // delivered again means it is back in view (a subscription rejoined), so it is shown again.
        if (existing.Generation == generation && existing.KnownVersion is { } known
            && (known > change.Version || (known == change.Version && !existing.MissingAfterReset)))
        {
            return null;
        }

        // Unconfirmed local changes win locally until push resolves the divergence. The base stays the
        // state the edit was made against; the newer server state is remembered because the checkpoint
        // moves past it.
        if (existing.IsDirty)
        {
            // A dirty record hidden because it had left the caller's view (ADR-015) is visible again once it is back.
            // When the server state is the one the edit was made on (it came back unchanged), it is the base again
            // (hiding dropped the copy) rather than a newer observation.
            if (existing.Generation == generation && existing.BaseVersion == change.Version)
            {
                return existing with
                {
                    Base = existing.Base ?? (pullOnly ? null : _clone(change.Document)),
                    Observed = null,
                    ObservedVersion = null,
                    Conflict = WithServer(existing.Conflict, change.Document, change.Version),
                    MissingAfterReset = false,
                };
            }

            return existing with
            {
                Observed = _clone(change.Document),
                ObservedVersion = change.Version,
                Conflict = WithServer(existing.Conflict, change.Document, change.Version),
                Generation = generation,
                MissingAfterReset = false,
            };
        }

        // A kept conflict that shows the local edit keeps showing it; in either view the newer server state becomes the
        // side the decision is made against (D7).
        var showLocal = existing.Conflict is not null && _options.KeptConflictView == BsyncKeptConflictView.Local;
        return existing with
        {
            Current = showLocal ? existing.Current : _clone(change.Document),
            Conflict = WithServer(existing.Conflict, change.Document, change.Version),
            Base = pullOnly ? null : _clone(change.Document),
            BaseVersion = change.Version,
            Observed = null,
            ObservedVersion = null,
            Generation = generation,
            MissingAfterReset = false,
        };
    }

    /// <summary>
    /// Applies a local write or deletion to an existing record. While a conflict is kept with the local view (D7) the
    /// record already shows the local side, so the edit replaces that side and, like it, is uploaded only once the
    /// conflict is resolved: made dirty, it would be pushed on the newer server base and silently overwrite the server
    /// state the conflict still offers. With the server view the edit is made on the server state and is pushed as usual.
    /// An edit releases a rejection (the edit is the new attempt), except a create parked with
    /// <see cref="BsyncPushErrorCodes.OutcomeUnknown"/>: the edit is still a create whose earlier attempt may have been applied
    /// and deleted since, so it stays parked, stored and listed, until <see cref="RetryRejectedAsync"/> or
    /// <see cref="RevertAsync"/> decides it (I10).
    /// </summary>
    private BsyncRecord<TDocument> Edit(BsyncRecord<TDocument> existing, TDocument current)
    {
        var revision = existing.LocalRevision + 1;
        var rejection = existing.Rejection is { ErrorCode: BsyncPushErrorCodes.OutcomeUnknown } parked ? parked with { Revision = revision } : null;
        return existing.Conflict is { } conflict && _options.KeptConflictView == BsyncKeptConflictView.Local
            ? existing with { Current = current, Conflict = conflict with { Local = _clone(current) }, LocalRevision = revision, Rejection = rejection, MissingAfterReset = false }
            : existing with { Current = current, IsDirty = true, LocalRevision = revision, Rejection = rejection, MissingAfterReset = false };
    }

    /// <summary>
    /// Hides a record that has no server state the caller may see any more: a resnapshot did not bring it (the history
    /// was restored, or access or retention changed), a pull removed it, or a write of its own took away the caller's read
    /// access (A4). The copies of earlier server states (base and observed) go with it, since they belong to a lost
    /// history or to a document the caller may no longer read; the base version stays, so a later edit is still sent on
    /// it and the server decides. A local edit makes the record visible again (it shows the user's own change); reverting
    /// that edit then finds no server state to return to and hides the record again (protocol section 6.1).
    /// </summary>
    private static BsyncRecord<TDocument> Hide(BsyncRecord<TDocument> record, long generation) =>
        record with { MissingAfterReset = true, Generation = generation, Base = null, Observed = null, ObservedVersion = null };

    /// <summary>Moves a kept conflict's server side to a newer server state, so the decision is offered against it.</summary>
    private BsyncConflict<TDocument>? WithServer(BsyncConflict<TDocument>? conflict, TDocument server, long version) =>
        conflict is null ? null : conflict with { Server = _clone(server), ServerVersion = version };

    /// <summary>
    /// Drops an observed server state that the base has caught up with, and makes a clean record adopt an
    /// observed state that is newer than its base.
    /// </summary>
    private BsyncRecord<TDocument> Settle(BsyncRecord<TDocument> record)
    {
        if (record.ObservedVersion is not { } observed)
        {
            return record;
        }

        if (record.BaseVersion is { } baseVersion && observed <= baseVersion)
        {
            return record with { Observed = null, ObservedVersion = null };
        }

        return record.IsDirty
            ? record
            : record with
            {
                Current = record.Conflict is not null && _options.KeptConflictView == BsyncKeptConflictView.Local ? record.Current : _clone(record.Observed!),
                Conflict = WithServer(record.Conflict, record.Observed!, observed),
                Base = _clone(record.Observed!),
                BaseVersion = observed,
                Observed = null,
                ObservedVersion = null,
            };
    }

    private async Task<BsyncResult> PushCoreAsync(CancellationToken cancellationToken, bool afterRestamp = false, bool pullIfNeverPulled = false)
    {
        var skewed = new HashSet<string>(StringComparer.Ordinal); // documents rejected with clock-skew in this run
        var pushed = 0;
        var conflicts = 0;
        var rejected = 0;
        var deferred = 0;
        var cursor = await _store.GetCursorAsync(cancellationToken).ConfigureAwait(false);
        var excluded = new HashSet<string>(StringComparer.Ordinal);
        var reissued = new HashSet<string>(StringComparer.Ordinal); // documents answered operation-id-reused in this run
        var conflictCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        BsyncResult pulledFirst = default; // the pull this push needed first (PushAsync without a pull)
        var pulledThisRun = false;
        if (pullIfNeverPulled && cursor.Checkpoint.IsStart && (await _store.GetPendingAsync(1, cancellationToken: cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            // Protocol section 3.2: a pull from the start claims the replica holds nothing, so documents this replica pushed
            // before its first pull are not accounted for by that pull's snapshot, and a revocation before the snapshot
            // began would never reach them as a removal. A replica that never pulled therefore pulls first, as SyncAsync
            // does. The pull also answers after any earlier attempt, so it serves the resend of an uncertain create below.
            pulledThisRun = true;
            pulledFirst = await PullCoreAsync(cancellationToken).ConfigureAwait(false);
            cursor = await _store.GetCursorAsync(cancellationToken).ConfigureAwait(false);
        }

        var generation = cursor.Generation;

        for (var batch = 0; batch < _options.MaxPushBatches; batch++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var candidates = await _store.GetPendingAsync(PushBatchSize, excluded, cancellationToken).ConfigureAwait(false);
            if (candidates.Count == 0)
            {
                break;
            }

            candidates = await ExpandGroupsAsync(candidates, excluded, cancellationToken).ConfigureAwait(false);
            if (_options.ReadyToPush is { } ready && candidates.Count > 0)
            {
                var before = candidates.Count;
                candidates = await HoldBackAsync(candidates, ready, excluded, cancellationToken).ConfigureAwait(false);
                deferred += before - candidates.Count;
            }

            if (candidates.Count == 0)
            {
                continue;
            }

            if (_resendNeedsPull && candidates.Any(IsUncertainCreate))
            {
                if (!pulledThisRun)
                {
                    // A create whose answer was lost is resent only after a pull answered after that attempt: the pull is
                    // what reports a reset (the server's retention passed the replica's position, so the create's receipt
                    // and a later deletion may be gone) or the retention horizon. SyncAsync pulls first; PushAsync alone
                    // pulls here, once, then reads the batch again.
                    pulledThisRun = true;
                    pulledFirst = await PullCoreAsync(cancellationToken).ConfigureAwait(false);
                    generation = (await _store.GetCursorAsync(cancellationToken).ConfigureAwait(false)).Generation;
                    batch--;
                    continue;
                }

                // The pull read no page (no page budget): such creates wait for the next run with a pull.
                foreach (var waiting in candidates.Where(IsUncertainCreate))
                {
                    excluded.Add(waiting.Current.Id);
                    deferred++;
                    if (waiting.Group is { } waitingGroup)
                    {
                        excluded.UnionWith(waitingGroup.Members);
                    }
                }

                candidates = [.. candidates.Where(c => !excluded.Contains(c.Current.Id))];
                if (candidates.Count == 0)
                {
                    continue;
                }
            }

            var (operations, resent, parked) = await PrepareOperationsAsync(candidates, generation, cancellationToken).ConfigureAwait(false);
            foreach (var record in parked)
            {
                // A create sent before the server's history moved on: kept for a decision (OutcomeUnknown); the rest of
                // its group is parked with it, so no part of the group is uploaded without it.
                rejected++;
                excluded.Add(record.Current.Id);
                if (record.Group is { } parkedGroup)
                {
                    await ParkGroupAsync(parkedGroup, BsyncPushErrorCodes.GroupFailed, WaitsForDecision(record.Current.Id), cancellationToken).ConfigureAwait(false);
                    excluded.UnionWith(parkedGroup.Members);
                }
            }

            if (operations.Count == 0)
            {
                continue;
            }

            // Until a complete answer is read, the server may have applied any of the operations without this replica knowing:
            // resending a create then waits for a pull (a failure, a refused answer, or a missing outcome leaves it so).
            var needsPull = _resendNeedsPull;
            _resendNeedsPull = true;
            var response = new BsyncPushResult<TDocument>(await SendSplittingAsync(operations, cancellationToken).ConfigureAwait(false));
            var outcomes = CorrelateOutcomes(operations, response);
            DropIncompleteGroups(operations, outcomes);
            if (outcomes.Count == operations.Count)
            {
                _resendNeedsPull = needsPull;
            }

            if (BsyncDiagnostics.Operations.Enabled)
            {
                foreach (var operation in operations)
                {
                    var tags = new TagList { _nameTag };
                    if (outcomes.TryGetValue(operation.OperationId, out var outcome))
                    {
                        tags.Add("bsync.outcome", OutcomeName(outcome.Kind));
                        tags.Add("bsync.duplicate", outcome.IsDuplicate);
                        if (outcome.Kind == BsyncPushOutcomeKind.Rejected)
                        {
                            tags.Add("error.type", outcome.ErrorCode ?? "rejected");
                        }
                    }
                    else
                    {
                        tags.Add("bsync.outcome", "missing");
                    }

                    BsyncDiagnostics.Operations.Add(1, tags);
                }
            }

            var acknowledgements = new List<BsyncRecordUpdate<TDocument>>();
            List<string>? hidden = null;
            var failedGroups = new List<string>();
            foreach (var operation in operations)
            {
                if (!outcomes.TryGetValue(operation.OperationId, out var outcome))
                {
                    // Unknown result: keep the operation pending and resend the same id next time.
                    excluded.Add(operation.DocumentId);
                    deferred++;
                    continue;
                }

                if (outcome.Kind == BsyncPushOutcomeKind.Conflict && outcome.Document is { } current && IsOwnWrite(current, operation.Document))
                {
                    // A conflict with this very write: the server holds the state the operation wrote (the authority never
                    // re-stamps the origin timestamp), so an earlier attempt was applied and its receipt is gone (expired, or a
                    // resend the server serialized differently, or the operation was replaced after its group changed). It is
                    // an acknowledgement: running the conflict policy would merge the write into itself, and a counter would
                    // count its increment twice. The timestamp alone proves it only when this replica's per-instance clock
                    // issued it; another engine sharing a bare node may have issued the same one for different content.
                    outcome = BsyncPushOutcome<TDocument>.Accepted(operation.OperationId, outcome.Version!.Value, current);
                    outcomes[operation.OperationId] = outcome;
                }

                switch (outcome.Kind)
                {
                    case BsyncPushOutcomeKind.Accepted:
                        if (outcome.Document is { } acceptedDocument)
                        {
                            _clock.Update(acceptedDocument.UpdatedAt);
                        }
                        else
                        {
                            (hidden ??= []).Add(operation.DocumentId); // A4: accepted, but no longer readable by this caller
                        }

                        acknowledgements.Add(new BsyncRecordUpdate<TDocument>(
                            operation.DocumentId,
                            existing => ApplyAccepted(existing, operation.OperationId, outcome, generation))
                        {
                            Pure = true,
                            ResultUnused = true,
                            Adopt = true,
                        });
                        pushed++;
                        break;

                    case BsyncPushOutcomeKind.Rejected when outcome.ErrorCode == BsyncPushErrorCodes.OperationIdReused:
                        // Operation ids are random and operations immutable, so a replica does not reuse an id for another
                        // change: this answer means the same operation was serialized differently on a resend (a document type
                        // that changed on either side between two attempts, or an upgrade of the pending payload). Its outcome
                        // is unknown, so the same operation (payload, base, revision, group) is sent again under a new id, in
                        // this run: if the first attempt was applied, the base no longer matches and the answer is a conflict
                        // with this very write, taken as its acknowledgement (as after an expired receipt, section 4). Nothing
                        // is applied twice, counted as rejected or parked, and a later local edit is still sent after it on
                        // the confirmed base. A second such answer in one run (a misbehaving server) waits for the next run.
                        if (!reissued.Add(operation.DocumentId))
                        {
                            excluded.Add(operation.DocumentId);
                            deferred++;
                        }

                        var reissuedId = Guid.CreateVersion7().ToString("N");
                        acknowledgements.Add(new BsyncRecordUpdate<TDocument>(
                            operation.DocumentId,
                            existing => existing?.Pending is { } sent && sent.OperationId == operation.OperationId
                                ? existing with { Pending = sent with { OperationId = reissuedId } }
                                : null)
                        {
                            Pure = true,
                            ResultUnused = true,
                        });
                        break;

                    case BsyncPushOutcomeKind.Rejected:
                        var firstAttempt = !resent.Contains(operation.OperationId);
                        acknowledgements.Add(new BsyncRecordUpdate<TDocument>(
                            operation.DocumentId,
                            existing => ApplyRejected(existing, operation.OperationId, outcome, firstAttempt))
                        {
                            Pure = true,
                            ResultUnused = true,
                        });
                        excluded.Add(operation.DocumentId);
                        rejected++;
                        if (outcome.ErrorCode == BsyncPushErrorCodes.ClockSkew)
                        {
                            skewed.Add(operation.DocumentId);
                        }
                        if (operation.Group is not null)
                        {
                            failedGroups.Add(operation.DocumentId);
                        }

                        break;

                    case BsyncPushOutcomeKind.RetryLater when outcome.ErrorCode == BsyncPushErrorCodes.GroupAborted:
                        // Not decided: the group goes again with the member that failed once that member is settled
                        // (or is parked with it, or skipped with it if that member is excluded from this run).
                        break;

                    case BsyncPushOutcomeKind.RetryLater:
                        excluded.Add(operation.DocumentId);
                        deferred++;
                        break;
                }
            }

            await CommitAsync(BsyncChangeKind.Sync, acknowledgements, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (hidden is { Count: > 0 })
            {
                // A4: the caller can no longer read these documents; their clean copies leave the device. Their accepted
                // revisions are remembered first, since the records that held them go.
                foreach (var id in hidden)
                {
                    if (await _store.GetAsync(id, cancellationToken).ConfigureAwait(false) is { IsDirty: false, ConfirmedRevision: { } confirmed })
                    {
                        RememberPurgedConfirmed(id, confirmed);
                    }
                }

                await _store.PurgeAsync(hidden, generation + 1, cancellationToken).ConfigureAwait(false);
                Notify(new BsyncChange(BsyncChangeKind.Remote, hidden));
                hidden = null;
            }

            foreach (var operation in operations)
            {
                if (outcomes.TryGetValue(operation.OperationId, out var outcome) && outcome.Kind == BsyncPushOutcomeKind.Conflict)
                {
                    conflicts++;
                    var count = conflictCounts[operation.DocumentId] = conflictCounts.GetValueOrDefault(operation.DocumentId) + 1;
                    var stillPending = await ResolveConflictAsync(operation.OperationId, outcome, generation, resent.Contains(operation.OperationId), cancellationToken).ConfigureAwait(false);
                    if (stillPending && count >= _options.MaxConflictRetries)
                    {
                        excluded.Add(operation.DocumentId);
                        deferred++;
                    }

                    if (!stillPending && operation.Group is not null)
                    {
                        // Kept for the user, or settled with the server state: the group cannot be applied as a whole.
                        failedGroups.Add(operation.DocumentId);
                    }
                }
            }

            foreach (var failed in failedGroups)
            {
                if (await _store.GetAsync(failed, cancellationToken).ConfigureAwait(false) is { Group: { } group })
                {
                    await ParkGroupAsync(group, BsyncPushErrorCodes.GroupFailed, $"Another change of the same group ('{failed}') was not accepted; resolve or retry it.", cancellationToken).ConfigureAwait(false);
                    foreach (var member in group.Members)
                    {
                        excluded.Add(member);
                    }
                }
            }
        }

        // ADR-017 part 2: writes rejected only because this device's clock ran ahead get new timestamps and go again at once.
        if (skewed.Count > 0 && !afterRestamp && _options.RestampSkewedWrites && _serverTimeKnown)
        {
            var restamped = await RestampSkewedAsync(cancellationToken).ConfigureAwait(false);
            if (restamped.Count > 0)
            {
                var again = await PushCoreAsync(cancellationToken, afterRestamp: true).ConfigureAwait(false);
                return pulledFirst + (again with
                {
                    Pushed = pushed + again.Pushed,
                    Conflicts = conflicts + again.Conflicts,
                    // Only the re-stamped writes this run counted as rejected: group members parked with them were not
                    // counted, and skew rejections left from earlier runs were counted by those runs.
                    Rejected = rejected - restamped.Count(skewed.Contains) + again.Rejected,
                    Deferred = deferred + again.Deferred,
                });
            }
        }

        var remaining = await _store.GetPendingAsync(1, cancellationToken: cancellationToken).ConfigureAwait(false);
        return pulledFirst + new BsyncResult(0, pushed, conflicts)
        {
            Rejected = rejected,
            Deferred = deferred,
            HasRemainingWork = remaining.Count > 0,
        };
    }

    /// <summary>
    /// ADR-017 part 2. A write rejected with <c>clock-skew</c> carries a timestamp above anything the server accepted, so
    /// no peer has seen it. Moves the clock back to the newest timestamp the server may hold: clean documents, the confirmed
    /// base of dirty ones and operations that may have been accepted. A dirty write never sent (held back, deferred or
    /// excluded this run) does not count: stamped while the clock ran ahead, it would keep the clock there, and the server
    /// refuses it in turn when it is sent. Gives the skew-rejected writes (and group members parked with them) new
    /// timestamps in their original order as new operations, and lowers the stored high-water mark so a restart does not
    /// jump ahead again. Returns the ids of the records re-stamped.
    /// </summary>
    private async Task<IReadOnlyCollection<string>> RestampSkewedAsync(CancellationToken cancellationToken)
    {
        var rejected = await _store.GetRejectedAsync(int.MaxValue, cancellationToken).ConfigureAwait(false);
        var groups = rejected.Where(static r => r.Rejection?.ErrorCode == BsyncPushErrorCodes.ClockSkew && r.Group is not null)
            .Select(static r => r.Group!.Id)
            .ToHashSet(StringComparer.Ordinal);
        var targets = rejected
            .Where(r => r.Rejection?.ErrorCode == BsyncPushErrorCodes.ClockSkew
                || (r.Rejection?.ErrorCode == BsyncPushErrorCodes.GroupFailed && r.Group is { } g && groups.Contains(g.Id)))
            .OrderBy(static r => r.Current.UpdatedAt)
            .ToList();
        if (targets.Count == 0)
        {
            return [];
        }

        // Dirty records are read first: one that a push confirms meanwhile then counts with its older base (the clock may
        // fall a little lower), while a write made meanwhile is missed and counts as confirmed (the clock stays ahead and
        // the re-stamped writes are refused once more: they stay parked for a later run).
        var dirty = new Dictionary<string, BsyncRecord<TDocument>>(StringComparer.Ordinal);
        foreach (var record in (await _store.GetPendingAsync(int.MaxValue, cancellationToken: cancellationToken).ConfigureAwait(false)).Concat(rejected))
        {
            dirty[record.Current.Id] = record;
        }

        var floor = BsyncHlcTimestamp.MinValue;
        void Raise(TDocument? document)
        {
            if (document is not null && document.UpdatedAt > floor)
            {
                floor = document.UpdatedAt;
            }
        }

        foreach (var document in await _store.QueryAsync(includeDeleted: true, cancellationToken).ConfigureAwait(false))
        {
            if (!dirty.TryGetValue(document.Id, out var record))
            {
                Raise(document); // the server's state
                continue;
            }

            Raise(record.Base);
            if (record is { Pending: { } sent, Rejection: null })
            {
                Raise(sent.Payload); // possibly accepted already, its answer lost
            }
        }

        _clock.Rewind(floor);
        var updates = targets.Select(target => new BsyncRecordUpdate<TDocument>(target.Current.Id, existing =>
        {
            if (existing is not { IsDirty: true, Rejection: { } rejection } || existing.LocalRevision != target.LocalRevision
                || rejection.ErrorCode is not (BsyncPushErrorCodes.ClockSkew or BsyncPushErrorCodes.GroupFailed))
            {
                return null; // changed meanwhile: a new edit already has a new timestamp
            }

            var current = _clone(existing.Current);
            current.UpdatedAt = _clock.Now();
            return existing with { Current = current, Rejection = null, Pending = null };
        })).ToList();
        var results = await CommitAsync(BsyncChangeKind.Sync, updates, cancellationToken: cancellationToken).ConfigureAwait(false);

        try
        {
            await _store.ResetClockHighWaterAsync(floor > _clock.Last ? floor : _clock.Last, cancellationToken).ConfigureAwait(false);
        }
        catch (NotSupportedException)
        {
            // The store keeps its higher mark; only a restart before real time catches up is affected.
        }

        return [.. results.Where(static r => r.Changed && r.Record is not null).Select(static r => r.Record!.Current.Id)];
    }

    /// <summary>
    /// Removes candidates that <see cref="BsyncOptions{TDocument}.ReadyToPush"/> holds back, with every member of their
    /// dependency groups, and excludes them from the rest of this run.
    /// </summary>
    private static async Task<IReadOnlyList<BsyncRecord<TDocument>>> HoldBackAsync(
        IReadOnlyList<BsyncRecord<TDocument>> candidates,
        Func<TDocument, CancellationToken, ValueTask<bool>> ready,
        HashSet<string> excluded,
        CancellationToken cancellationToken)
    {
        var held = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in candidates)
        {
            if (!await ready(candidate.Current, cancellationToken).ConfigureAwait(false))
            {
                held.Add(candidate.Current.Id);
                if (candidate.Group is { } group)
                {
                    held.UnionWith(group.Members);
                }
            }
        }

        if (held.Count == 0)
        {
            return candidates;
        }

        excluded.UnionWith(held);
        return candidates.Where(c => !held.Contains(c.Current.Id)).ToList();
    }

    /// <summary>
    /// Adds every pending member of each dependency group among <paramref name="candidates"/>, so a group always travels in
    /// one request. A group with a parked member is parked as a whole; groups wait for the server's features and are parked
    /// if the server does not support them.
    /// </summary>
    private async Task<IReadOnlyList<BsyncRecord<TDocument>>> ExpandGroupsAsync(
        IReadOnlyList<BsyncRecord<TDocument>> candidates,
        HashSet<string> excluded,
        CancellationToken cancellationToken)
    {
        if (candidates.All(static c => c.Group is null))
        {
            return candidates;
        }

        var expanded = new List<BsyncRecord<TDocument>>(candidates.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in candidates)
        {
            if (!seen.Add(candidate.Current.Id))
            {
                continue;
            }

            if (candidate.Group is not { } group)
            {
                expanded.Add(candidate);
                continue;
            }

            if (_serverFeatures is not { } features)
            {
                // Not known until the first pull of this engine (SyncAsync pulls first): wait.
                excluded.Add(candidate.Current.Id);
                continue;
            }

            if (!features.Contains(BsyncFeatures.Groups, StringComparer.Ordinal))
            {
                await ParkGroupAsync(group, BsyncPushErrorCodes.GroupsUnsupported, "The server does not apply dependency groups atomically.", cancellationToken).ConfigureAwait(false);
                excluded.UnionWith(group.Members);
                continue;
            }

            if (group.Members.Any(excluded.Contains))
            {
                // A member is out of this run (retry-later, conflict budget): the group waits with it.
                excluded.UnionWith(group.Members);
                seen.UnionWith(group.Members);
                continue;
            }

            var members = new List<BsyncRecord<TDocument>>(group.Members.Count);
            var blocked = false;
            foreach (var id in group.Members)
            {
                var member = id == candidate.Current.Id ? candidate : await _store.GetAsync(id, cancellationToken).ConfigureAwait(false);
                if (member is { IsDirty: true, Group: { } g } && g.Id == group.Id)
                {
                    blocked |= member.Rejection is not null;
                    members.Add(member);
                }
                else if (member is { Conflict: not null, Group: { } kept } && kept.Id == group.Id)
                {
                    // A member edited while its conflict is kept with the local view waits for the decision (D7).
                    blocked = true;
                }
            }

            seen.UnionWith(group.Members);
            if (blocked)
            {
                await ParkGroupAsync(group, BsyncPushErrorCodes.GroupFailed, "Another change of the same group is waiting for a decision.", cancellationToken).ConfigureAwait(false);
                excluded.UnionWith(group.Members);
                continue;
            }

            expanded.AddRange(members);
        }

        return expanded;
    }

    /// <summary>
    /// Persists a new immutable operation for each candidate that does not already have one, then returns
    /// every candidate's pending operation, the ids of the operations whose change was sent before (the server may already
    /// have applied it), and the records parked instead. Existing pending operations are resent unchanged (payload, base,
    /// group and size: a resend must be the same operation), unless the candidate's dependency group changed since the
    /// operation was made (then a new operation replaces it: an operation that may already have been applied carries an old
    /// base version, so resending under a new id conflicts and is never applied twice). An operation's change is marked sent
    /// (<see cref="BsyncRecord{TDocument}.SentGeneration"/>) in the same commit that persists it, before its first attempt.
    /// A new operation that does not leave after all (its dependency group is incomplete because a member was edited,
    /// regrouped or parked while preparing) is taken back in the next commit, with the mark it replaced: the server cannot
    /// have applied it, and a mark left behind would make a later attempt look like a resend (a create parked after a reset,
    /// a conflict told the change may already be applied). The members of a group parked because one of them was parked are
    /// parked in that same commit.
    /// </summary>
    /// <remarks>
    /// A create (no base version) sent before is not resent when the server's history may have moved past the point where it
    /// was sent: a reset since (a new generation: the server's retention passed the replica's checkpoint, so the create's
    /// receipt and a deletion of the document after it may both be gone), or a retention horizon that reached the server
    /// state the replica saw of the document. The server could not tell the resend from a new document and would bring a
    /// deleted one back, so the record is parked with <see cref="BsyncPushErrorCodes.OutcomeUnknown"/> for a decision. An
    /// update or deletion needs no such rule: its base version tells the server (<see cref="BsyncPushErrorCodes.BaseExpired"/>).
    /// </remarks>
    private async Task<(List<BsyncPushOperation<TDocument>> Operations, HashSet<string> Resent, List<BsyncRecord<TDocument>> Parked)> PrepareOperationsAsync(
        IReadOnlyList<BsyncRecord<TDocument>> candidates,
        long generation,
        CancellationToken cancellationToken)
    {
        var groupSizes = candidates.Where(static c => c.Group is not null).GroupBy(static c => c.Group!.Id, StringComparer.Ordinal).ToDictionary(static g => g.Key, static g => g.Count(), StringComparer.Ordinal);
        var updates = new List<BsyncRecordUpdate<TDocument>>(candidates.Count);
        var prepared = new List<(string OperationId, string? Group, int Size)>(candidates.Count);
        // Per candidate, from the transform's last run (the committed one): whether the change was sent before, whether it
        // was parked instead, and whether a new operation was persisted, with the operation and mark it replaced.
        var marks = new (bool Resent, bool Parked, bool Created, BsyncPendingOperation<TDocument>? Replaced, long? ReplacedSent)[candidates.Count];
        var horizon = Interlocked.Read(ref _retentionHorizon);
        // ReadyToPush decided on the revision it was shown: an edit made since (even by the callback itself) is checked
        // again in the next batch rather than sent unchecked.
        var checkRevision = _options.ReadyToPush is not null;
        for (var i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            var index = i;
            var operationId = Guid.CreateVersion7().ToString("N");
            var group = candidate.Group?.Id;
            var size = group is null ? 0 : groupSizes[group];
            var revision = candidate.LocalRevision;
            prepared.Add((operationId, group, size));
            updates.Add(new BsyncRecordUpdate<TDocument>(candidate.Current.Id, existing =>
            {
                marks[index] = default;
                if (existing is not { IsPushable: true } || existing.Group?.Id != group)
                {
                    return null;
                }

                var resend = existing.Pending is { } sent && sent.Group == group && sent.GroupSize == size;
                if (!resend && checkRevision && existing.LocalRevision != revision)
                {
                    return null;
                }

                // Sent before: by the pending operation, or by one it replaced for the same change. A pending operation stored
                // without the mark (by an earlier version) may have been sent, in this generation as far as the replica knows.
                // A generation above the replica's own (work moved from another store) counts as this one.
                var sentIn = (existing.SentGeneration ?? (existing.Pending is not null ? generation : null)) is { } known ? Math.Min(known, generation) : (long?)null;
                var baseVersion = resend ? existing.Pending!.BaseVersion : existing.BaseVersion;
                // A live server state observed meanwhile is no reason: the document exists, so the server answers the resend
                // with a conflict. A deletion observed at or below the horizon may have been purged with its tombstone.
                if (sentIn is { } earlier && baseVersion is null
                    && (earlier < generation
                        || (existing is { ObservedVersion: { } observed, Observed.Deleted: true } && existing.Generation == generation && observed <= horizon)))
                {
                    marks[index] = (true, true, false, null, null);
                    return existing with
                    {
                        Pending = null,
                        SentGeneration = earlier,
                        Rejection = new BsyncRejection(existing.LocalRevision, BsyncPushErrorCodes.OutcomeUnknown,
                            "This new document was sent before without an answer, and the server's history moved on since: it may have been created and deleted again. Retry it to create it again, or revert it."),
                    };
                }

                marks[index] = (sentIn is not null, false, false, null, null);
                if (resend)
                {
                    return existing.SentGeneration == sentIn ? null : existing with { SentGeneration = sentIn };
                }

                // C5: a new operation carries the current shape. The payload is never upgraded again afterwards: a resend
                // must carry the operation as it may already have been applied.
                var payload = _options.Upgrade is { } upgrade ? upgrade(existing.Current) : existing.Current;
                marks[index] = (sentIn is not null, false, true, existing.Pending, existing.SentGeneration);
                return existing with
                {
                    Pending = new BsyncPendingOperation<TDocument>(operationId, existing.LocalRevision, existing.BaseVersion, payload) { Group = group, GroupSize = size },
                    SentGeneration = sentIn ?? generation,
                };
            })
            {
                Pure = true,
            });
        }

        var results = await CommitAsync(BsyncChangeKind.Sync, updates, cancellationToken: cancellationToken).ConfigureAwait(false);
        var operations = new List<BsyncPushOperation<TDocument>>(results.Count);
        var resent = new HashSet<string>(StringComparer.Ordinal);
        var parked = new List<BsyncRecord<TDocument>>();
        for (var i = 0; i < results.Count; i++)
        {
            if (marks[i].Parked && results[i] is { Changed: true, Record: { } stopped })
            {
                parked.Add(stopped);
                continue;
            }

            // Only an operation that matches the candidate's group as prepared is sent (a record regrouped meanwhile waits).
            if (results[i].Record is { IsPushable: true, Pending: { } pending } record && pending.Group == prepared[i].Group && pending.GroupSize == prepared[i].Size)
            {
                operations.Add(new BsyncPushOperation<TDocument>(pending.OperationId, record.Current.Id, pending.BaseVersion, pending.Payload) { Group = pending.Group, GroupSize = pending.GroupSize });
                if (marks[i].Resent)
                {
                    resent.Add(pending.OperationId);
                }
            }
        }

        // A group whose members changed while preparing is not sent incomplete.
        List<BsyncPushOperation<TDocument>> complete = [.. operations.Where(o => o.Group is null || operations.Count(other => other.Group == o.Group) == o.GroupSize)];
        if (complete.Count < operations.Count)
        {
            // Not cancellable: the commit above persisted the operations and their sent marks, so stopping between the two
            // would leave changes that never left marked as sent (their first conflict then taken for a resend).
            await TakeBackUnsentAsync(candidates, prepared, marks, results, complete, parked).ConfigureAwait(false);
        }

        return (complete, resent, parked);
    }

    /// <summary>
    /// Takes back the new operations PrepareOperationsAsync persisted that are not sent (their group is incomplete): each
    /// record gets back the operation and the sent mark it had before, and the members of a group whose member was parked
    /// are parked with it, in one commit. It completes the prepare commit, so it runs whatever the caller's cancellation.
    /// </summary>
    private async Task TakeBackUnsentAsync(
        IReadOnlyList<BsyncRecord<TDocument>> candidates,
        List<(string OperationId, string? Group, int Size)> prepared,
        (bool Resent, bool Parked, bool Created, BsyncPendingOperation<TDocument>? Replaced, long? ReplacedSent)[] marks,
        IReadOnlyList<BsyncRecordUpdateResult<TDocument>> results,
        List<BsyncPushOperation<TDocument>> sending,
        List<BsyncRecord<TDocument>> parked)
    {
        var sent = sending.Select(static o => o.OperationId).ToHashSet(StringComparer.Ordinal);
        var parkedGroups = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var record in parked)
        {
            if (record.Group is { } group)
            {
                parkedGroups.TryAdd(group.Id, record.Current.Id);
            }
        }

        var updates = new List<BsyncRecordUpdate<TDocument>>();
        for (var i = 0; i < candidates.Count; i++)
        {
            var (_, _, created, replaced, replacedSent) = marks[i];
            var operationId = prepared[i].OperationId;
            if (!created || !results[i].Changed || sent.Contains(operationId))
            {
                continue;
            }

            var group = prepared[i].Group;
            var parkedBy = group is not null && parkedGroups.TryGetValue(group, out var by) ? by : null;
            updates.Add(new BsyncRecordUpdate<TDocument>(candidates[i].Current.Id, existing =>
            {
                if (existing?.Pending?.OperationId != operationId)
                {
                    return null;
                }

                var restored = existing with { Pending = replaced, SentGeneration = replacedSent };
                return parkedBy is not null && restored is { IsDirty: true, Rejection: null } && restored.Group?.Id == group
                    ? restored with { Rejection = new BsyncRejection(restored.LocalRevision, BsyncPushErrorCodes.GroupFailed, WaitsForDecision(parkedBy)) }
                    : restored;
            })
            {
                Pure = true,
                ResultUnused = true,
            });
        }

        if (updates.Count > 0)
        {
            await CommitAsync(BsyncChangeKind.Sync, updates, cancellationToken: CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>The message that parks the other members of a group whose member <paramref name="id"/> waits for a decision.</summary>
    private static string WaitsForDecision(string id) =>
        $"Another change of the same group ('{id}') waits for a decision; resolve or retry it.";

    /// <summary>
    /// Protocol §4.1: the outcomes of a dependency group are applied together or not at all. When the answer lacks the
    /// outcome of one member, the outcomes of the others are dropped too: the whole group stays pending, as when no answer
    /// came, and is replayed later with its original operations (ids, bases, payloads and size), so the server's receipts
    /// answer the replay. Acknowledging the members that got an outcome would resend the rest as a smaller group under new
    /// operation ids, which no receipt recognizes.
    /// </summary>
    private static void DropIncompleteGroups(List<BsyncPushOperation<TDocument>> operations, Dictionary<string, BsyncPushOutcome<TDocument>> outcomes)
    {
        HashSet<string>? incomplete = null;
        foreach (var operation in operations)
        {
            if (operation.Group is { } group && !outcomes.ContainsKey(operation.OperationId))
            {
                (incomplete ??= new HashSet<string>(StringComparer.Ordinal)).Add(group);
            }
        }

        if (incomplete is null)
        {
            return;
        }

        foreach (var operation in operations)
        {
            if (operation.Group is { } group && incomplete.Contains(group))
            {
                outcomes.Remove(operation.OperationId);
            }
        }
    }

    /// <summary>
    /// Whether pushing <paramref name="record"/> would resend a create (no base version) whose change was sent before: the
    /// server may have applied it, and only a pull tells whether its history moved on since (PrepareOperationsAsync).
    /// </summary>
    private static bool IsUncertainCreate(BsyncRecord<TDocument> record) =>
        (record.SentGeneration is not null || record.Pending is not null) && (record.Pending is { } pending ? pending.BaseVersion : record.BaseVersion) is null;

    /// <summary>
    /// Whether <paramref name="server"/>, the server's state in a conflict answer, is the state <paramref name="payload"/>
    /// wrote. The authority never changes an origin timestamp, so the same timestamp is the evidence; it proves the write
    /// alone when a per-instance clock of this replica issued it (<see cref="BsyncHybridLogicalClock.ForInstance"/>: one
    /// clock instance never issues a timestamp twice), even when the server stored different content (a write handler that
    /// adjusted the document, a newer server type that added members). A shared or bare node may issue the same timestamp
    /// from two writers of the replica, so the content must match too: compared as JSON when the engine knows the document's
    /// JSON metadata; without it there is no evidence beyond the timestamp, and the conflict goes to the handler.
    /// </summary>
    private bool IsOwnWrite(TDocument server, TDocument payload) =>
        server.UpdatedAt == payload.UpdatedAt && server.Deleted == payload.Deleted
        && (_clock.IssuedByAnInstance(payload.UpdatedAt) || (_sameContent is { } same && same(server, payload)));

    private static Dictionary<string, BsyncPushOutcome<TDocument>> CorrelateOutcomes(
        List<BsyncPushOperation<TDocument>> operations,
        BsyncPushResult<TDocument>? response)
    {
        if (response?.Outcomes is null)
        {
            throw new BsyncProtocolException("The server returned no push result.");
        }

        var sent = operations.ToDictionary(static o => o.OperationId, StringComparer.Ordinal);
        var outcomes = new Dictionary<string, BsyncPushOutcome<TDocument>>(StringComparer.Ordinal);
        foreach (var outcome in response.Outcomes)
        {
            if (outcome is null || !sent.TryGetValue(outcome.OperationId, out var operation))
            {
                throw new BsyncProtocolException($"The server reported an outcome for unknown operation '{outcome?.OperationId}'.");
            }

            if (!outcomes.TryAdd(outcome.OperationId, outcome))
            {
                throw new BsyncProtocolException($"The server reported operation '{outcome.OperationId}' twice.");
            }

            var carriesState = outcome.Kind is BsyncPushOutcomeKind.Accepted or BsyncPushOutcomeKind.Conflict;
            // A4: an accepted write may come without its document when it removed the caller's own access.
            var hiddenAccepted = outcome.Kind == BsyncPushOutcomeKind.Accepted && outcome.Document is null && outcome.Version is >= 1;
            if (carriesState && !hiddenAccepted
                && (outcome.Document is null
                    || outcome.Version is not >= 1
                    || !string.Equals(outcome.Document.Id, operation.DocumentId, StringComparison.Ordinal)))
            {
                throw new BsyncProtocolException($"The server returned a malformed {outcome.Kind} outcome for '{outcome.OperationId}'.");
            }

            if (!Enum.IsDefined(outcome.Kind))
            {
                throw new BsyncProtocolException($"The server returned an unknown outcome kind for '{outcome.OperationId}'.");
            }
        }

        return outcomes;
    }

    private BsyncRecord<TDocument>? ApplyAccepted(BsyncRecord<TDocument>? existing, string operationId, BsyncPushOutcome<TDocument> outcome, long generation)
    {
        // A stale or duplicate response for an operation that is no longer pending changes nothing.
        if (existing?.Pending is not { } pending || pending.OperationId != operationId)
        {
            return null;
        }

        if (outcome.Document is null)
        {
            // A4: the write committed but took away this caller's read access. A clean copy is purged after this commit
            // (like a pulled removal); a later local edit is hidden and, when pushed, answered forbidden and parked.
            var hidden = Hide(existing, generation) with { Pending = null, BaseVersion = outcome.Version, SentGeneration = null, ConfirmedRevision = Confirmed(existing, pending) };
            return existing.LocalRevision == pending.Revision
                ? hidden with { IsDirty = false, Rejection = null }
                : hidden;
        }

        // Base and current share one document: documents in records are never mutated in place. The outcome's document
        // is this engine's alone (the transport deserialized or copied it), and the store copies what it keeps (D9).
        var confirmed = outcome.Document;
        var rebased = existing with
        {
            Base = confirmed,
            BaseVersion = outcome.Version,
            Conflict = WithServer(existing.Conflict, confirmed, outcome.Version!.Value),
            Pending = null,
            Generation = generation,
            Group = pending.Group is not null && existing.Group?.Id == pending.Group ? null : existing.Group,
            // The change is settled: a later edit is a new change, not sent yet.
            SentGeneration = null,
            ConfirmedRevision = Confirmed(existing, pending),
        };

        // Only the revision that was sent becomes clean; a later local edit stays dirty on the new base.
        return Settle(existing.LocalRevision == pending.Revision
            ? rebased with { Current = confirmed, IsDirty = false, Rejection = null }
            : rebased);
    }

    /// <summary>
    /// The newest local revision of <paramref name="id"/> the server accepted (<see cref="BsyncRecord{TDocument}.ConfirmedRevision"/>),
    /// also for a document whose record was purged after an accepted write took away the caller's read access (A4), as
    /// long as this engine instance remembers it; <see langword="null"/> when none is known. A record stored for the id
    /// answers for itself.
    /// </summary>
    internal async Task<long?> GetConfirmedRevisionAsync(string id, CancellationToken cancellationToken)
    {
        if (await _store.GetAsync(id, cancellationToken).ConfigureAwait(false) is { } record)
        {
            return record.ConfirmedRevision;
        }

        lock (_purgedConfirmed)
        {
            return _purgedConfirmed.TryGetValue(id, out var confirmed) ? confirmed : null;
        }
    }

    private void RememberPurgedConfirmed(string id, long confirmed)
    {
        lock (_purgedConfirmed)
        {
            if (_purgedConfirmed.TryAdd(id, confirmed))
            {
                _purgedConfirmedOrder.Enqueue(id);
                while (_purgedConfirmedOrder.Count > MaxPurgedConfirmed)
                {
                    _purgedConfirmed.Remove(_purgedConfirmedOrder.Dequeue());
                }
            }
            else
            {
                _purgedConfirmed[id] = confirmed; // the latest record's revisions (a document back in view starts again)
            }
        }
    }

    /// <summary>The confirmed revision of <paramref name="existing"/> once the server accepted <paramref name="pending"/>.</summary>
    private static long Confirmed(BsyncRecord<TDocument> existing, BsyncPendingOperation<TDocument> pending) =>
        existing.ConfirmedRevision is { } confirmed && confirmed > pending.Revision ? confirmed : pending.Revision;

    /// <summary>
    /// Parks a rejected change. A rejection is final for the operation: the server did not apply it. When it was the first
    /// attempt of the change (no operation of it was sent before), nothing of the change reached the server, so the sent mark
    /// is cleared: a later attempt (a retry, or an edit after a local <see cref="BsyncPushErrorCodes.PayloadTooLarge"/>, which
    /// the server refused whole) is a first attempt too. After a resend the mark stays: an earlier attempt may be applied.
    /// </summary>
    private static BsyncRecord<TDocument>? ApplyRejected(BsyncRecord<TDocument>? existing, string operationId, BsyncPushOutcome<TDocument> outcome, bool firstAttempt)
    {
        if (existing?.Pending is not { } pending || pending.OperationId != operationId)
        {
            return null;
        }

        // The server no longer knows the base: the record is parked whatever was edited since, because a later edit
        // was also made on the purged state. Forgetting the base without parking would send that edit as a new
        // document and resurrect a deleted one; recreating it stays an explicit choice (a new write or a retry).
        if (outcome.ErrorCode == BsyncPushErrorCodes.BaseExpired)
        {
            // The document is gone on the server: sending it again is the explicit choice to create it anew, not a resend.
            return existing with
            {
                Pending = null, Base = null, BaseVersion = null, Observed = null, ObservedVersion = null, SentGeneration = null,
                Rejection = new BsyncRejection(existing.LocalRevision, outcome.ErrorCode, outcome.Message) { Arguments = outcome.Arguments },
            };
        }

        var forgotten = existing with { Pending = null, SentGeneration = firstAttempt ? null : existing.SentGeneration };
        return existing.LocalRevision == pending.Revision
            ? forgotten with { Rejection = new BsyncRejection(pending.Revision, outcome.ErrorCode ?? "rejected", outcome.Message) { Arguments = outcome.Arguments } }
            : forgotten;
    }

    /// <summary>Runs the conflict handler and commits its decision; returns whether the record is still pushable.</summary>
    private async Task<bool> ResolveConflictAsync(string operationId, BsyncPushOutcome<TDocument> outcome, long generation, bool resent, CancellationToken cancellationToken)
    {
        var master = outcome.Document!;
        var masterVersion = outcome.Version!.Value;
        _clock.Update(master.UpdatedAt);

        var snapshot = await _store.GetAsync(master.Id, cancellationToken).ConfigureAwait(false);
        if (snapshot?.Pending?.OperationId != operationId)
        {
            return snapshot?.IsPushable ?? false;
        }

        // C5: the three sides in one shape, the current one the app edits in. The stored base (and an edit stored by an
        // older app) may still be in an older shape that the editor only saw upgraded: compared raw, a field the upgrade
        // fills would look changed on both sides and turn independent edits into a conflict.
        var resolution = _conflictHandler.Resolve(new BsyncConflictContext<TDocument>(
            RealMaster: Upgraded(_clone(master)),
            AssumedMaster: snapshot.Base is { } b ? Upgraded(_clone(b)) : null,
            Fork: Upgraded(_clone(snapshot.Current)))
        {
            // A resent operation may have been applied by an attempt whose answer was lost (its receipt gone), and this
            // conflict does not show it (it is not the operation's own write): a handler must not apply its change again.
            MayAlreadyBeApplied = resent,
        });

        BsyncDiagnostics.ConflictDecisions.Add(1, _nameTag, new KeyValuePair<string, object?>("bsync.decision", resolution.Outcome switch
        {
            BsyncConflictOutcome.UseMaster => "use-master",
            BsyncConflictOutcome.UseResolved => "use-resolved",
            BsyncConflictOutcome.KeepFork => "keep-fork",
            BsyncConflictOutcome.Defer => "defer",
            _ => "unknown",
        }));

        TDocument? resolved = null;
        if (resolution.Outcome == BsyncConflictOutcome.UseResolved)
        {
            resolved = _clone(resolution.Resolved ?? throw new InvalidOperationException("A UseResolved resolution must carry a document."));
            resolved.Id = master.Id;
            resolved.UpdatedAt = _clock.Update(master.UpdatedAt);
        }

        var decision = new BsyncRecordUpdate<TDocument>(master.Id, existing =>
            {
                if (existing?.Pending?.OperationId != operationId)
                {
                    return null;
                }

                if (existing.LocalRevision != snapshot.LocalRevision)
                {
                    // Edited while resolving: drop the stale operation but keep the old base, so the
                    // next push conflicts again and the handler sees the latest local state.
                    return existing with { Pending = null };
                }

                // A conflict the record already keeps is decided against the newest server state, like after a pull (D7).
                // The conflict answered the operation: whatever is sent next is a new operation on the server's state.
                var rebased = existing with
                {
                    Base = _clone(master),
                    BaseVersion = masterVersion,
                    Conflict = WithServer(existing.Conflict, master, masterVersion),
                    Pending = null,
                    Generation = generation,
                    SentGeneration = null,
                };
                return Settle(resolution.Outcome switch
                {
                    BsyncConflictOutcome.UseMaster => rebased with { Current = _clone(master), IsDirty = false, Rejection = null },
                    BsyncConflictOutcome.KeepFork => rebased with { IsDirty = true },
                    BsyncConflictOutcome.Defer => rebased with
                    {
                        Current = _options.KeptConflictView == BsyncKeptConflictView.Local ? existing.Current : _clone(master),
                        IsDirty = false,
                        Rejection = null,
                        // An edit made on the server view of a record that already keeps a conflict conflicted again: it
                        // becomes the conflict's local side and the undecided one it displaces is kept beside it.
                        Conflict = new BsyncConflict<TDocument>(_clone(master), masterVersion, _clone(existing.Current), existing.Base is { } ancestor ? _clone(ancestor) : null)
                        {
                            Earlier = existing.Conflict is { } kept ? [.. kept.Earlier.Select(_clone), _clone(kept.Local)] : [],
                        },
                    },
                    _ => rebased with { Current = _clone(resolved!), IsDirty = true, LocalRevision = existing.LocalRevision + 1 },
                });
            });

        // A dependency group cannot be applied without a member settled with the server state or kept for the user: the
        // other members are parked in the same transaction as the decision, so no restart between the two can find the rest
        // of the group pending without it and upload it alone (protocol §4.1).
        var group = snapshot.Pending.Group is { } sentGroup && snapshot.Group is { } g && g.Id == sentGroup ? g : null;
        var parks = group is not null && resolution.Outcome is BsyncConflictOutcome.UseMaster or BsyncConflictOutcome.Defer;
        List<BsyncRecordUpdate<TDocument>> updates = [decision];
        if (parks)
        {
            updates.AddRange(ParkUpdates(group!, group!.Members.Where(member => member != master.Id), BsyncPushErrorCodes.GroupFailed,
                $"Another change of the same group ('{master.Id}') was not accepted; resolve or retry it."));
        }

        var results = await CommitAsync(BsyncChangeKind.Sync, updates, cancellationToken: cancellationToken).ConfigureAwait(false);
        var pushable = results[0].Record?.IsPushable ?? false;
        if (parks && pushable)
        {
            // Edited while resolving: the decision was not applied and the member goes again, so the group is not failed.
            await ReleaseGroupAsync(group, cancellationToken).ConfigureAwait(false);
        }

        return pushable;
    }

    private async Task<IReadOnlyList<BsyncRecordUpdateResult<TDocument>>> CommitAsync(
        BsyncChangeKind kind,
        IReadOnlyList<BsyncRecordUpdate<TDocument>> updates,
        BsyncReplicaCursor? cursor = null,
        CancellationToken cancellationToken = default)
    {
        var results = await _store.UpdateAsync(updates, cursor, cancellationToken).ConfigureAwait(false);
        List<string>? changed = null;
        for (var i = 0; i < results.Count; i++)
        {
            if (results[i].Changed)
            {
                (changed ??= []).Add(updates[i].Id);
            }
        }

        if (changed is not null)
        {
            Notify(new BsyncChange(kind, changed));
        }

        return results;
    }

    private void Notify(BsyncChange change)
    {
        ImmutableObserverList observers;
        lock (_observerGate)
        {
            observers = _observers;
        }

        foreach (var observer in observers.Items)
        {
            try
            {
                observer.OnChange(change);
            }
            catch (Exception error)
            {
                try
                {
                    observer.OnError?.Invoke(error);
                }
                catch
                {
                    // An observer's error handler must not affect replication either.
                }
            }
        }
    }

    private sealed record Observer(Action<BsyncChange> OnChange, Action<Exception>? OnError);

    /// <summary>Copy-on-write list so notifications never hold the lock while calling observers.</summary>
    private sealed class ImmutableObserverList(Observer[] items)
    {
        public static readonly ImmutableObserverList Empty = new([]);

        public Observer[] Items { get; } = items;

        public ImmutableObserverList Add(Observer observer) => new([.. Items, observer]);

        public ImmutableObserverList Remove(Observer observer) => new(Items.Where(o => !ReferenceEquals(o, observer)).ToArray());
    }

    private sealed class Subscription(BsyncEngine<TDocument> engine, Observer observer) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                lock (engine._observerGate)
                {
                    engine._observers = engine._observers.Remove(observer);
                }
            }
        }
    }
}
