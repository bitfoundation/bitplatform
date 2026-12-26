using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// A reference, in-memory implementation of the server side of the protocol. It is the authoritative
/// store: it assigns document versions from a single commit sequence, detects conflicts by comparing
/// each operation's base version with the current version, records the outcome of every operation so
/// that retries are answered without repeating the write, and serves the change feed by sequence.
/// </summary>
/// <remarks>
/// <para>
/// Because every operation executes under one lock, the commit sequence is also the visibility order,
/// so every issued checkpoint trivially covers a committed, gap-free prefix. A database-backed server
/// must prove the same property explicitly (see <c>docs/architecture.md#adr-005-committed-prefix-feed-ordering-and-epochs</c>).
/// </para>
/// <para>
/// State, including operation receipts, lives only for the lifetime of the instance; receipts are never
/// expired. It performs no authentication; authorization is delegated to the optional
/// <see cref="BsyncInMemorySyncServerOptions{TDocument}.CanRead"/> and
/// <see cref="BsyncInMemorySyncServerOptions{TDocument}.CanWrite"/> hooks, and scopes are isolated by giving each
/// scope its own instance (<see cref="BsyncScopedAuthority{TDocument}"/>). Intended for tests, samples and
/// in-process hosting only.
/// </para>
/// <para>
/// Not for production (P8): memory grows with every document, tombstone and receipt and is never released, and every
/// pull sorts the whole collection under the one lock, so throughput falls as the data grows. Use the PostgreSQL or SQL
/// Server authority for real data.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncInMemorySyncServer<TDocument> : IBsyncAuthority<TDocument>, IBsyncDocumentReader<TDocument>, IBsyncCommitNotifier, IBsyncPublisher<TDocument>, IBsyncRetentionTarget
    where TDocument : class, IBsyncEntity
{
    private readonly Dictionary<string, Entry> _documents = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Receipt> _receipts = new(StringComparer.Ordinal);
    private readonly Func<TDocument, TDocument> _clone;
    private readonly Func<TDocument, string> _fingerprint;
    private readonly System.Text.Json.Serialization.Metadata.JsonTypeInfo<TDocument>? _documentType;
    private readonly IBsyncPhysicalClock _physical;
    private readonly BsyncInMemorySyncServerOptions<TDocument> _options;
    private readonly object _gate = new();
    private readonly Func<TDocument, IEnumerable<string>>? _readers;
    private readonly Func<BsyncCallContext, string?>? _principalKey;
    private readonly BsyncHybridLogicalClock _publisherClock;

    // ADR-015: per principal, one access row per document it can or could read: the version of the row's last change and
    // whether the principal can still read it.
    private readonly Dictionary<string, Dictionary<string, Access>> _access = new(StringComparer.Ordinal);
    private long _sequence;
    private long _purgedThrough;

    /// <summary>
    /// Creates a server that clones and fingerprints documents with reflection-based JSON (not
    /// trim/AOT safe). Use the options constructor in trimmed or AOT-compiled apps.
    /// </summary>
    /// <param name="serverId">Prefix of the server's epoch identifier.</param>
    [RequiresUnreferencedCode("Uses reflection-based JSON. Use the options constructor for trimmed or AOT targets.")]
    [RequiresDynamicCode("Uses reflection-based JSON. Use the options constructor for trimmed or AOT targets.")]
    public BsyncInMemorySyncServer(string serverId = "server")
        : this(
            new BsyncInMemorySyncServerOptions<TDocument>
            {
                Cloner = static doc => BsyncDocumentCloner.JsonClone(doc),
                Fingerprint = static doc => JsonSerializer.Serialize(doc),
            },
            serverId)
    {
    }

    /// <summary>Creates a server from <paramref name="options"/>.</summary>
    /// <param name="options">The configuration.</param>
    /// <param name="serverId">Prefix of the server's epoch identifier.</param>
    public BsyncInMemorySyncServer(BsyncInMemorySyncServerOptions<TDocument> options, string serverId = "server")
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Cloner, nameof(options.Cloner));
        ArgumentNullException.ThrowIfNull(options.Fingerprint, nameof(options.Fingerprint));
        ArgumentException.ThrowIfNullOrEmpty(serverId);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxOperationsPerPush, 1, nameof(options.MaxOperationsPerPush));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxPageSize, 1, nameof(options.MaxPageSize));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxClockSkew, TimeSpan.Zero, nameof(options.MaxClockSkew));
        if ((options.Readers is null) != (options.PrincipalKey is null))
        {
            throw new ArgumentException("Readers and PrincipalKey are set together.", nameof(options));
        }

        if (options.Rules is not null && options.Readers is not null)
        {
            throw new ArgumentException("Set either Rules or Readers and PrincipalKey.", nameof(options));
        }

        _options = options;
        _readers = options.Readers ?? (options.Rules is { } rules ? rules.BucketsOf : null);
        _principalKey = options.PrincipalKey ?? (options.Rules is not null ? static caller => caller.Bucket : null);
        _clone = options.Cloner;
        _fingerprint = options.Fingerprint;

        // Operation fingerprints hash canonical JSON (protocol §4). The metadata comes from the JSON fingerprint or cloner
        // when the options use them; otherwise the application's fingerprint text stands in for it.
        _documentType = (options.Fingerprint.Target as BsyncJsonFingerprint<TDocument>)?.TypeInfo
            ?? (options.Cloner.Target as BsyncJsonCloner<TDocument>)?.TypeInfo;
        _physical = options.PhysicalClock ?? BsyncSystemPhysicalClock.Instance;
        _publisherClock = new BsyncHybridLogicalClock("server", _physical);
        if (options.VersionFloor is { } floor)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(floor, nameof(options.VersionFloor));
            _sequence = floor;
        }
        else if (options.RestoreFrom is not null)
        {
            // Protocol 6.1: a new epoch does not make a reissued version harmless, since a replica's pending change keeps
            // its base version across the reset and would be taken as based on whatever state now has that version.
            throw new ArgumentException(
                "A restore needs VersionFloor at or above every version the lost history may have issued, so no version is reused for a different state.",
                nameof(options));
        }

        if (options.RestoreFrom is { } backup)
        {
            foreach (var (id, entry) in backup.Documents)
            {
                Store(id, _clone(entry.Document), entry.Version);
            }

            foreach (var (id, receipt) in backup.Receipts)
            {
                _receipts[id] = new Receipt(receipt.Fingerprint, receipt.Outcome with { Document = receipt.Outcome.Document is { } d ? _clone(d) : null });
            }

            _sequence = Math.Max(_sequence, backup.Sequence);
            _purgedThrough = backup.PurgedThrough;
        }

        Epoch = $"{serverId}-{Guid.NewGuid():N}";
    }

    /// <summary>
    /// Copies the documents, operation receipts and version sequence, as a database backup would.
    /// Starting a server from it (<see cref="BsyncInMemorySyncServerOptions{TDocument}.RestoreFrom"/>) simulates a
    /// restore that loses everything committed after this point.
    /// </summary>
    public BsyncInMemorySyncServerBackup<TDocument> CreateBackup()
    {
        lock (_gate)
        {
            return new BsyncInMemorySyncServerBackup<TDocument>(
                _documents.ToDictionary(kv => kv.Key, kv => (_clone(kv.Value.Document), kv.Value.Version), StringComparer.Ordinal),
                _receipts.ToDictionary(kv => kv.Key, kv => (kv.Value.Fingerprint, kv.Value.Outcome with { Document = kv.Value.Outcome.Document is { } d ? _clone(d) : null }), StringComparer.Ordinal),
                _sequence,
                _purgedThrough);
        }
    }

    /// <summary>The state of this server's feed under the name <paramref name="scope"/> (O2).</summary>
    internal BsyncFeedState FeedState(string scope)
    {
        lock (_gate)
        {
            long accepted = 0, conflicts = 0, rejections = 0;
            foreach (var receipt in _receipts.Values)
            {
                switch (receipt.Outcome.Kind)
                {
                    case BsyncPushOutcomeKind.Accepted: accepted++; break;
                    case BsyncPushOutcomeKind.Conflict: conflicts++; break;
                    case BsyncPushOutcomeKind.Rejected: rejections++; break;
                }
            }

            return new BsyncFeedState(scope, _sequence, _purgedThrough, accepted, conflicts, rejections);
        }
    }

    /// <summary>The highest version issued so far (diagnostics).</summary>
    public long HighestVersion
    {
        get
        {
            lock (_gate)
            {
                return _sequence;
            }
        }
    }

    /// <summary>
    /// Identifies this server's feed history. Checkpoints from another epoch cannot be resumed.
    /// </summary>
    public string Epoch { get; }

    /// <summary>The number of stored operation receipts (diagnostics).</summary>
    public int ReceiptCount
    {
        get
        {
            lock (_gate)
            {
                return _receipts.Count;
            }
        }
    }

    /// <inheritdoc />
    public BsyncAuthorityLimits Limits => new(_options.MaxOperationsPerPush, _options.MaxPageSize);

    /// <inheritdoc />
    public Task<BsyncPullResult<TDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Pull(context, request));
    }

    /// <inheritdoc />
    public Task<BsyncPushResult<TDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Push(context, request));
    }

    /// <summary>Serves the next page of changes for an anonymous caller.</summary>
    public BsyncPullResult<TDocument> Pull(BsyncPullRequest request) => Pull(BsyncCallContext.Anonymous, request);

    /// <summary>Decides a push for an anonymous caller.</summary>
    public BsyncPushResult<TDocument> Push(BsyncPushRequest<TDocument> request) => Push(BsyncCallContext.Anonymous, request);

    /// <summary>Serves the next page of changes strictly after <paramref name="request"/>'s checkpoint.</summary>
    /// <exception cref="BsyncResetRequiredException">The checkpoint belongs to a different epoch.</exception>
    /// <exception cref="BsyncProtocolException">The checkpoint or batch size is malformed.</exception>
    public BsyncPullResult<TDocument> Pull(BsyncCallContext context, BsyncPullRequest request)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (request.BatchSize < 1)
        {
            throw new BsyncProtocolException("The pull limit must be at least 1.");
        }

        // C1: a rules pull reads one subscription's bucket; its checkpoint is bound to that bucket.
        HashSet<string>? others = null;
        if (_options.Rules is { } rules)
        {
            (var bucket, others) = rules.ResolvePull(context, request);
            context = context with { Bucket = bucket };
        }

        var requested = ParseCheckpoint(context, request.Since);
        var limit = Math.Min(request.BatchSize, _options.MaxPageSize);

        lock (_gate)
        {
            // Tombstones at or below the horizon are gone: a replica that has not seen everything up to it cannot
            // learn about those deletions incrementally and must resnapshot.
            requested.CheckHorizon(_purgedThrough);
            var from = BsyncFeedPosition.Begin(request.Since, requested, request.Leaving && others is not null, _purgedThrough, _principalKey is null ? 0 : _sequence);
            if (_principalKey is { } principalKey)
            {
                return PullMembership(context, request, principalKey(context), from, limit, others);
            }

            var since = from.Version;

            var candidates = _documents.Values
                .Where(e => e.Version > since)
                .OrderBy(static e => e.Version)
                .Take(limit + 1)
                .ToList();

            var hasMore = candidates.Count > limit;
            var window = candidates.Take(limit).ToList();
            if (_options.MaxPageBytes is { } budget && Cut(window.Select(e => (TDocument?)e.Document).ToList(), budget) is { } keep)
            {
                window.RemoveRange(keep, window.Count - keep);
                hasMore = true;
            }

            // Unreadable documents are skipped, but the checkpoint still moves past them.
            var page = window
                .Where(e => _options.CanRead?.Invoke(context, e.Document) ?? true)
                .Select(e => new BsyncRemoteChange<TDocument>(_clone(e.Document), e.Version))
                .ToList();

            var position = from.After(window.Count, window.Count > 0 ? window[^1].Version : 0);
            return new BsyncPullResult<TDocument>(page, FormatCheckpoint(context, position), hasMore) { Features = [BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention], Limits = new BsyncLimits(_options.MaxOperationsPerPush, _options.MaxPageSize), ServerTime = _physical.NowMilliseconds(), RetentionHorizon = _purgedThrough };
        }
    }

    /// <summary>P2: how many leading entries fit in <paramref name="budget"/> bytes (at least one), or null when all do.</summary>
    private int? Cut(List<TDocument?> documents, int budget)
    {
        var bytes = 0L;
        for (var i = 0; i < documents.Count; i++)
        {
            bytes += documents[i] is { } document ? SizeOf(document) : 0;
            if (i > 0 && bytes > budget)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>
    /// ADR-015: reads the caller's access rows in version order, so pages are full and cost follows what the caller can
    /// see. Revoked rows become removals for replicas that asked for them; others must resnapshot (<c>scope-changed</c>).
    /// </summary>
    private BsyncPullResult<TDocument> PullMembership(BsyncCallContext context, BsyncPullRequest request, string? key, BsyncFeedPosition from, int limit, HashSet<string>? others = null)
    {
        // C1: a document still held by another subscription of the replica is not removed; leaving a subscription
        // evicts what only it held.
        var leaving = from.Leaving;
        var since = from.Version;
        bool HeldElsewhere(string id) => others is not null && others.Any(o => _access.TryGetValue(o, out var rows) && rows.TryGetValue(id, out var row) && row.Granted);
        var rows = BsyncIds.IsValid(key) && _access.TryGetValue(key, out var mine)
            ? mine.Where(kv => kv.Value.Version > since).OrderBy(static kv => kv.Value.Version).Take(limit + 1).ToList()
            : [];
        var hasMore = rows.Count > limit;
        var window = rows.Take(limit).ToList();
        if (_options.MaxPageBytes is { } budget && Cut(window.Select(row => row.Value.Granted ? _documents[row.Key].Document : null).ToList(), budget) is { } keep)
        {
            window.RemoveRange(keep, window.Count - keep);
            hasMore = true;
        }

        var acceptsRemovals = request.Features?.Contains(BsyncFeatures.Removals, StringComparer.Ordinal) == true;
        var changes = new List<BsyncRemoteChange<TDocument>>();
        var removals = new List<string>();
        foreach (var (id, access) in window)
        {
            if (leaving)
            {
                // Revoked rows too: a document that moved out of the subscription while the replica was away may still be
                // on the device, and no later pull of this subscription will remove it.
                if (!HeldElsewhere(id))
                {
                    removals.Add(id);
                }
            }
            else if (access.Granted && _documents[id] is var entry && (_options.CanRead?.Invoke(context, entry.Document) ?? true))
            {
                changes.Add(new BsyncRemoteChange<TDocument>(_clone(entry.Document), entry.Version));
            }
            else if (!access.Granted && from.MayHold(access.Version))
            {
                // Revoked: the document left the caller's view, and a replica that holds it must drop it, unless another
                // subscription still holds it. A snapshot never needs a removal for a row revoked before it began: the replica
                // never got that document. A row that still grants the document but that CanRead refuses is skipped
                // without a word: the authority cannot tell whether the caller ever held it, so a removal could reveal the id
                // of a document it never saw. With membership, CanRead must not depend on content that changes (ADR-015).
                if (HeldElsewhere(id))
                {
                    continue;
                }

                if (!acceptsRemovals)
                {
                    throw new BsyncResetRequiredException("A document left this caller's view.", BsyncResetReasons.ScopeChanged);
                }

                removals.Add(id);
            }
        }

        if (leaving && !acceptsRemovals)
        {
            throw new BsyncProtocolException("Leaving a subscription needs the removals feature.");
        }

        var position = from.After(window.Count, window.Count > 0 ? window[^1].Value.Version : 0);
        return new BsyncPullResult<TDocument>(changes, FormatCheckpoint(context, position), hasMore)
        {
            Features = _options.Rules is null
                ? [BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention, BsyncFeatures.Removals]
                : [BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention, BsyncFeatures.Removals, BsyncFeatures.Rules],
            Limits = new BsyncLimits(_options.MaxOperationsPerPush, _options.MaxPageSize),
            ServerTime = _physical.NowMilliseconds(),
            RetentionHorizon = _purgedThrough,
            Removals = acceptsRemovals ? removals : null,
        };
    }

    /// <summary>
    /// Applies a batch of independent operations and returns exactly one outcome per operation, in
    /// request order.
    /// </summary>
    /// <exception cref="BsyncTransportException">The request exceeds <see cref="BsyncInMemorySyncServerOptions{TDocument}.MaxOperationsPerPush"/> (<c>payload-too-large</c>).</exception>
    public BsyncPushResult<TDocument> Push(BsyncCallContext context, BsyncPushRequest<TDocument> request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Operations is null)
        {
            throw new BsyncProtocolException("The push request has no operations.");
        }

        if (request.Operations.Count > _options.MaxOperationsPerPush)
        {
            throw new BsyncTransportException(
                BsyncErrorCodes.PayloadTooLarge,
                $"A push may carry at most {_options.MaxOperationsPerPush} operations.",
                isTransient: false);
        }

        var outcomes = new BsyncPushOutcome<TDocument>[request.Operations.Count];
        var documentsInRequest = new HashSet<string>(StringComparer.Ordinal);
        var operationsInRequest = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string>? principals;
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? aborted = null;
        lock (_gate)
        {
            _touched = _readers is null ? null : new HashSet<string>(StringComparer.Ordinal);

            // A write handler may publish other documents (the lock is reentrant), but not the push's own (see RefusePushed).
            _pushed = _options.WriteHandler is null
                ? null
                : request.Operations.Where(o => o is not null && BsyncIds.IsValid(o.DocumentId)).Select(o => o.DocumentId).ToHashSet(StringComparer.Ordinal);
            try
            {
                var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
                for (var i = 0; i < request.Operations.Count; i++)
                {
                    var operation = request.Operations[i];
                    if (operation?.Group is { } group)
                    {
                        (groups.TryGetValue(group, out var members) ? members : groups[group] = []).Add(i);
                        continue;
                    }

                    outcomes[i] = Visible(context, Apply(context, operation, documentsInRequest, operationsInRequest), request.AcceptsHidden);
                }

                foreach (var (group, members) in groups)
                {
                    ApplyGroup(context, group, members, request.Operations, outcomes, documentsInRequest, operationsInRequest, request.AcceptsHidden);
                }
            }
            catch (Exception error)
            {
                // There is no transaction to undo the operations applied before it: they stay, their receipts answer the
                // resend, and other replicas must hear about them all the same.
                aborted = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error);
            }
            finally
            {
                _pushed = null;
            }

            principals = _touched;
            _touched = null;
        }

        var committed = request.Operations
            .Zip(outcomes)
            .Where(pair => pair.Second is { Kind: BsyncPushOutcomeKind.Accepted, IsDuplicate: false })
            .Select(pair => pair.First.DocumentId)
            .ToList();
        if (committed.Count > 0)
        {
            // Outside the lock: handlers must never delay or block writers.
            Committed?.Invoke(new BsyncAuthorityCommit(context.Scope, committed) { Principals = principals });
        }

        BsyncOperationFailures.Report(outcomes);
        aborted?.Throw();
        return new BsyncPushResult<TDocument>(outcomes);
    }

    /// <inheritdoc />
    public event Action<BsyncAuthorityCommit>? Committed;

    /// <inheritdoc />
    public string? HintPrincipal(BsyncCallContext caller) => _principalKey?.Invoke(caller);

    /// <inheritdoc />
    public IReadOnlyCollection<string>? HintPrincipals(BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription> subscriptions) => _options.Rules?.ResolveHints(caller, subscriptions);

    /// <inheritdoc />
    public bool HintsBypassReadFilter => _options.CanRead is not null && _options.PrincipalKey is null && _options.Rules is null;

    // Principals whose access rows the current push changed (P3); set only while a push holds the lock.
    private HashSet<string>? _touched;

    // The documents of the push whose write handler may be running; set only while a push holds the lock.
    private HashSet<string>? _pushed;

    /// <summary>
    /// Refuses a publisher write, by a write handler, of a document that the push it handles writes itself, as the
    /// database authorities do (they decide those from the state they loaded first): the handler returns it instead.
    /// </summary>
    private void RefusePushed(string id)
    {
        if (_pushed?.Contains(id) == true)
        {
            throw new InvalidOperationException($"A write handler cannot publish the document '{id}', which the push it handles writes itself; return it from the handler instead.");
        }
    }

    /// <inheritdoc />
    /// <remarks>This server is one feed: <paramref name="scope"/> only labels the commit hint (use <see cref="BsyncScopedAuthority{TDocument}"/> for per-scope feeds). It has no database, so <paramref name="transaction"/> must be <see langword="null"/>.</remarks>
    public Task<BsyncPublishResult> UpsertAsync(string scope, TDocument document, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return PublishAsync(scope, transaction, () => PublishLocked(document), [document.Id]);
    }

    /// <inheritdoc />
    /// <remarks>This server is one feed: <paramref name="scope"/> only labels the commit hint. <paramref name="transaction"/> must be <see langword="null"/>.</remarks>
    public Task<BsyncPublishResult> DeleteAsync(string scope, string id, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        return PublishAsync(scope, transaction, () => DeleteLocked(id), [id]);
    }

    /// <inheritdoc />
    /// <remarks>This server is one feed: <paramref name="scope"/> only labels the commit hint. <paramref name="transaction"/> must be <see langword="null"/>.</remarks>
    public Task<BsyncPublishResult> ReplaceScopeAsync(string scope, IEnumerable<TDocument> documents, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var list = documents.ToList();
        var listed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var document in list)
        {
            // Checked before anything is written: this server has no transaction to undo a partial replacement.
            ArgumentNullException.ThrowIfNull(document, nameof(documents));
            if (!listed.Add(document.Id))
            {
                throw new ArgumentException($"The document '{document.Id}' is listed twice.", nameof(documents));
            }
        }

        return PublishAsync(
            scope,
            transaction,
            () =>
            {
                var keep = new HashSet<string>(list.Select(d => d.Id), StringComparer.Ordinal);
                var result = list.Aggregate(BsyncPublishResult.None, (sum, document) => sum.Add(PublishLocked(document)));
                foreach (var gone in _documents.Where(kv => !kv.Value.Document.Deleted && !keep.Contains(kv.Key)).Select(kv => kv.Key).ToList())
                {
                    result = result.Add(DeleteLocked(gone));
                }

                return result;
            },
            null);
    }

    /// <inheritdoc />
    /// <remarks>This server is one feed: the document is written once, whatever <paramref name="scopes"/> lists. <paramref name="transaction"/> must be <see langword="null"/>.</remarks>
    public Task<BsyncPublishResult> PublishAsync(TDocument document, IEnumerable<string> scopes, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(scopes);
        return PublishAsync(scopes.FirstOrDefault() ?? BsyncCallContext.Anonymous.Scope, transaction, () => PublishLocked(document), [document.Id]);
    }

    private Task<BsyncPublishResult> PublishAsync(string scope, DbTransaction? transaction, Func<BsyncPublishResult> publish, IReadOnlyList<string>? ids)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (transaction is not null)
        {
            throw new ArgumentException("The in-memory authority has no database transaction to enlist in.", nameof(transaction));
        }

        BsyncPublishResult result;
        lock (_gate)
        {
            result = publish();
        }

        if (result.Written + result.Deleted > 0)
        {
            Committed?.Invoke(new BsyncAuthorityCommit(scope, ids ?? []));
        }

        return Task.FromResult(result);
    }

    // Unchanged content (ignoring the timestamp) keeps its version, so rebuilding a projection adds no feed entries. Changed
    // content gets a timestamp after the stored one (IBsyncPublisher): a read-modify-publish never keeps the old one. A given
    // timestamp further ahead than MaxClockSkew is not kept (PublisherStamp), as a replica's write would be refused.
    private BsyncPublishResult PublishLocked(TDocument document)
    {
        BsyncIds.Validate(document.Id);
        RefusePushed(document.Id);
        var stored = _clone(document);
        stored.UpdatedAt = PublisherStamp(document);
        if (_documents.TryGetValue(document.Id, out var current))
        {
            var candidate = _clone(document);
            candidate.UpdatedAt = current.Document.UpdatedAt;
            if (_fingerprint(candidate) == _fingerprint(current.Document) && SameReaders(candidate, current))
            {
                return new BsyncPublishResult(0, 1, 0);
            }

            if (stored.UpdatedAt <= current.Document.UpdatedAt)
            {
                stored.UpdatedAt = _publisherClock.Update(current.Document.UpdatedAt);
            }
        }
        else if (stored.UpdatedAt == default)
        {
            stored.UpdatedAt = _publisherClock.Now();
        }

        Store(document.Id, stored, ++_sequence);
        return new BsyncPublishResult(1, 0, 0);
    }

    /// <summary>
    /// The timestamp a publisher keeps of <paramref name="document"/>: its own, unless it is further ahead of the physical
    /// clock than <c>MaxClockSkew</c> (a replica's write would be refused with <c>clock-skew</c>); such a stamp counts as
    /// none, so the document is stamped fresh and the publisher clock, which every later publisher write follows, never
    /// moves to it.
    /// </summary>
    private BsyncHlcTimestamp PublisherStamp(TDocument document) =>
        document.UpdatedAt.WallTime > _physical.NowMilliseconds() + (long)_options.MaxClockSkew.TotalMilliseconds ? default : document.UpdatedAt;

    private BsyncPublishResult DeleteLocked(string id)
    {
        RefusePushed(id);
        if (!_documents.TryGetValue(id, out var current) || current.Document.Deleted)
        {
            return current is null ? BsyncPublishResult.None : new BsyncPublishResult(0, 1, 0);
        }

        var tombstone = _clone(current.Document);
        tombstone.Deleted = true;
        tombstone.UpdatedAt = _publisherClock.Update(current.Document.UpdatedAt);
        Store(id, tombstone, ++_sequence);
        return new BsyncPublishResult(0, 0, 1);
    }

    /// <inheritdoc />
    public Task<BsyncStoredDocument<TDocument>?> GetAsync(BsyncCallContext context, string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(id);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(
                _documents.TryGetValue(id, out var entry) && MayRead(context, id) && (_options.CanRead?.Invoke(context, entry.Document) ?? true)
                    ? new BsyncStoredDocument<TDocument>(_clone(entry.Document), entry.Version)
                    : null);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<BsyncStoredDocument<TDocument>>> ListAsync(BsyncCallContext context, int limit, string? afterId = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            IReadOnlyList<BsyncStoredDocument<TDocument>> page = _documents
                .Where(kv => afterId is null || string.CompareOrdinal(kv.Key, afterId) > 0)
                .Where(kv => !kv.Value.Document.Deleted && MayRead(context, kv.Key) && (_options.CanRead?.Invoke(context, kv.Value.Document) ?? true))
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Take(Math.Min(limit, _options.MaxPageSize))
                .Select(kv => new BsyncStoredDocument<TDocument>(_clone(kv.Value.Document), kv.Value.Version))
                .ToList();
            return Task.FromResult(page);
        }
    }

    /// <summary>Returns a snapshot of the current documents (test/diagnostic helper).</summary>
    public IReadOnlyList<TDocument> Snapshot(bool includeDeleted = true)
    {
        lock (_gate)
        {
            return _documents.Values
                .Where(e => includeDeleted || !e.Document.Deleted)
                .Select(e => _clone(e.Document))
                .ToList();
        }
    }

    /// <summary>Returns the current version of <paramref name="id"/>, or <see langword="null"/> if unknown.</summary>
    public long? GetVersion(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        lock (_gate)
        {
            return _documents.TryGetValue(id, out var entry) ? entry.Version : null;
        }
    }

    /// <summary>
    /// Never reveals a document the caller may not read, whether the outcome is fresh or replayed. An accepted write that
    /// removed the caller's own access stays accepted, without its document, for a replica that understands it (A4).
    /// </summary>
    private BsyncPushOutcome<TDocument> Visible(BsyncCallContext context, BsyncPushOutcome<TDocument> outcome, bool acceptsHidden) =>
        outcome.Document is { } document
        && ((_options.CanRead is { } canRead && !canRead(context, document)) || !MayRead(context, document.Id))
            ? acceptsHidden && outcome.Kind == BsyncPushOutcomeKind.Accepted
                ? outcome with { Document = null }
                : BsyncPushOutcome<TDocument>.Rejected(outcome.OperationId, BsyncPushErrorCodes.Forbidden) with { IsDuplicate = outcome.IsDuplicate }
            : outcome;

    /// <summary>With membership, whether the caller is among the current readers of <paramref name="id"/>.</summary>
    private bool MayRead(BsyncCallContext context, string id) =>
        _options.Rules is { } rules
            ? _documents.TryGetValue(id, out var held) && rules.Admits(context, held.Readers)
            : _principalKey is not { } principal
              || (principal(context) is { } key && BsyncIds.IsValid(key) && _documents.TryGetValue(id, out var entry) && entry.Readers?.Contains(key) == true);

    private bool SameReaders(TDocument candidate, Entry current) =>
        _readers is not { } readers || (current.Readers ?? EmptyReaders).SetEquals(readers(candidate).Where(BsyncIds.IsValid));

    private static readonly HashSet<string> EmptyReaders = new(StringComparer.Ordinal);

    /// <summary>Stores a document version and, with membership, updates its readers' access rows at the same version.</summary>
    private void Store(string id, TDocument stored, long version)
    {
        HashSet<string>? readers = null;
        if (_readers is { } compute)
        {
            var before = _documents.TryGetValue(id, out var previous) ? previous.Readers ?? EmptyReaders : EmptyReaders;

            // A tombstone goes to everyone who could read the document, so each of them learns about the delete.
            // Reader ids that are not valid ids (null, empty) are ignored, as by the database authorities.
            readers = stored.Deleted ? [.. before] : compute(stored).Where(BsyncIds.IsValid).ToHashSet(StringComparer.Ordinal);
            _touched?.UnionWith(readers);
            _touched?.UnionWith(before);
            foreach (var principal in readers)
            {
                Rows(principal)[id] = new Access(version, Granted: true);
            }

            foreach (var principal in before)
            {
                if (!readers.Contains(principal))
                {
                    Rows(principal)[id] = new Access(version, Granted: false);
                }
            }
        }

        _documents[id] = new Entry(stored, version, readers);
    }

    private Dictionary<string, Access> Rows(string principal) =>
        _access.TryGetValue(principal, out var rows) ? rows : _access[principal] = new Dictionary<string, Access>(StringComparer.Ordinal);

    private BsyncPushOutcome<TDocument> Apply(BsyncCallContext context, BsyncPushOperation<TDocument>? operation, HashSet<string> documentsInRequest, HashSet<string> operationsInRequest)
    {
        if (Validate(operation, documentsInRequest, operationsInRequest) is { } invalid)
        {
            return invalid;
        }

        if (Replay(operation!) is { } replayed)
        {
            return replayed;
        }

        var outcome = Evaluate(context, operation!, out var canonical) ?? Commit(operation!, canonical);
        if (outcome.Kind != BsyncPushOutcomeKind.RetryLater)
        {
            // Not decided yet: the same operation id may be decided later (ADR-014).
            Remember(operation!, outcome);
        }

        return outcome;
    }

    /// <summary>
    /// A dependency group (protocol §4.1): every member is decided, and the accepted ones are committed only if all of
    /// them would be accepted. Otherwise the members that failed keep their outcome and the others get
    /// <see cref="BsyncPushOutcomeKind.RetryLater"/> with <see cref="BsyncPushErrorCodes.GroupAborted"/> and no receipt.
    /// </summary>
    private void ApplyGroup(BsyncCallContext context, string group, List<int> members, IReadOnlyList<BsyncPushOperation<TDocument>> operations, BsyncPushOutcome<TDocument>[] outcomes, HashSet<string> documentsInRequest, HashSet<string> operationsInRequest, bool acceptsHidden)
    {
        var invalid = !BsyncIds.IsValid(group) || members.Any(i => operations[i].GroupSize != members.Count);
        foreach (var i in members)
        {
            if (Validate(operations[i], documentsInRequest, operationsInRequest) is { } rejected)
            {
                outcomes[i] = rejected;
                invalid = true;
            }
        }

        if (invalid)
        {
            foreach (var i in members)
            {
                outcomes[i] = outcomes[i] ?? BsyncPushOutcome<TDocument>.Rejected(operations[i].OperationId, BsyncPushErrorCodes.Invalid, "The dependency group is malformed or incomplete.");
            }

            return;
        }

        // Evaluate everything first; nothing changes until the whole group is known to succeed.
        var decided = new BsyncPushOutcome<TDocument>?[members.Count];
        var replayed = new bool[members.Count];
        var canonical = new TDocument[members.Count];
        var allAccept = true;
        for (var m = 0; m < members.Count; m++)
        {
            var operation = operations[members[m]];
            canonical[m] = operation.Document;
            var replay = Replay(operation);
            replayed[m] = replay is not null;
            decided[m] = replay ?? Evaluate(context, operation, out canonical[m]);
            allAccept &= decided[m] is null or { Kind: BsyncPushOutcomeKind.Accepted };
        }

        for (var m = 0; m < members.Count; m++)
        {
            var operation = operations[members[m]];
            BsyncPushOutcome<TDocument> outcome;
            if (decided[m] is { } final)
            {
                outcome = final;
                // A replay (a duplicate, or an id reused for another request) answers from the receipt and never replaces it.
                if (!replayed[m] && final.Kind != BsyncPushOutcomeKind.RetryLater)
                {
                    Remember(operation, final);
                }
            }
            else if (allAccept)
            {
                outcome = Commit(operation, canonical[m]);
                Remember(operation, outcome);
            }
            else
            {
                outcome = BsyncPushOutcome<TDocument>.RetryLater(operation.OperationId, BsyncPushErrorCodes.GroupAborted, "Another change of the same group was not accepted.");
            }

            outcomes[members[m]] = Visible(context, outcome, acceptsHidden);
        }
    }

    private BsyncPushOutcome<TDocument>? Validate(BsyncPushOperation<TDocument>? operation, HashSet<string> documentsInRequest, HashSet<string> operationsInRequest)
    {
        if (operation is null || !BsyncIds.IsValid(operation.OperationId))
        {
            return BsyncPushOutcome<TDocument>.Rejected(operation?.OperationId ?? string.Empty, BsyncPushErrorCodes.Invalid, "Missing or invalid operation id.");
        }

        if (!operationsInRequest.Add(operation.OperationId))
        {
            // Receipts are keyed by operation id, so a second use in one request could not be recorded.
            return BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.Invalid, "A push may contain each operation id once.");
        }

        if (!BsyncIds.IsValid(operation.DocumentId)
            || operation.Document is null
            || !string.Equals(operation.Document.Id, operation.DocumentId, StringComparison.Ordinal)
            || operation.BaseVersion is < 1)
        {
            return BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.Invalid, "Malformed operation.");
        }

        if (!documentsInRequest.Add(operation.DocumentId))
        {
            return BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.Invalid, "A push may contain one operation per document.");
        }

        long size;
        try
        {
            size = SizeOf(operation.Document);
        }
        catch (JsonException)
        {
            // Raw JSON content the serializer cannot write back (a string or member name with a lone surrogate) can never be
            // stored: refused like any malformed operation, so the rest of the push goes on.
            return BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.Invalid, "The document cannot be serialized.");
        }

        // P2: decided by the payload alone, so a resend is answered the same way without a receipt.
        return _options.MaxDocumentBytes is { } max && size > max
            ? BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.PayloadTooLarge, $"The document is larger than {max} bytes.")
            : null;
    }

    // Measured as the UTF-8 length of the fingerprint, which is the document's JSON with BsyncDocumentCloner.JsonFingerprint.
    private long SizeOf(TDocument document) => Encoding.UTF8.GetByteCount(_fingerprint(document));

    private BsyncPushOutcome<TDocument>? Replay(BsyncPushOperation<TDocument> operation) =>
        _receipts.TryGetValue(operation.OperationId, out var receipt)
            ? receipt.Fingerprint == Fingerprint(operation)
                ? receipt.Outcome with { IsDuplicate = true, Document = receipt.Outcome.Document is { } d ? _clone(d) : null }
                : BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.OperationIdReused, "The operation id was already used for a different request.")
            : null;

    // Receipts keep their own copy of the outcome's document, except an accepted one, which shares the stored copy:
    // neither is ever mutated, and a replay returns a fresh clone (D9).
    private void Remember(BsyncPushOperation<TDocument> operation, BsyncPushOutcome<TDocument> outcome) =>
        _receipts[operation.OperationId] = new Receipt(
            Fingerprint(operation),
            outcome with
            {
                Failure = null,
                Document = outcome.Document is not { } doc ? null
                    : outcome.Kind == BsyncPushOutcomeKind.Accepted && _documents.TryGetValue(operation.DocumentId, out var stored) && stored.Version == outcome.Version ? stored.Document
                    : _clone(doc),
            });

    /// <summary>Decides an operation without changing anything: a final outcome, or <see langword="null"/> if it would be accepted.</summary>
    private BsyncPushOutcome<TDocument>? Evaluate(BsyncCallContext context, BsyncPushOperation<TDocument> operation, out TDocument canonical)
    {
        canonical = operation.Document;
        var opId = operation.OperationId;
        var id = operation.DocumentId;
        var limit = _physical.NowMilliseconds() + (long)_options.MaxClockSkew.TotalMilliseconds;
        if (operation.Document.UpdatedAt.WallTime > limit)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.ClockSkew, "The document's timestamp is too far in the future.");
        }

        _documents.TryGetValue(id, out var current);

        // Without the document and with a base at or below the horizon, it may have been deleted and purged:
        // accepting would resurrect it. A base above the horizon (a restore lost it) is still accepted.
        if (current is null && operation.BaseVersion is { } baseVersion && baseVersion <= _purgedThrough)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.BaseExpired, "The document no longer exists on the server.");
        }

        // ADR-015, A5: only a current reader may change an existing document. This comes before every check that looks at
        // the stored document or runs application code, so a caller learns nothing about it beyond "forbidden".
        if (current is not null && !MayRead(context, id))
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Forbidden);
        }

        // A3: application hooks that throw reject this operation only.
        bool permitted;
        try
        {
            permitted = _options.CanWrite is not { } canWrite || canWrite(context, operation, current is null ? null : _clone(current.Document));
        }
        catch (Exception failure) when (BsyncOperationFailures.IsDeterministic(failure))
        {
            return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
        }

        if (!permitted)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Forbidden);
        }

        if (_options.Rules?.CheckWrite(context, operation, BsyncOperationFailures.IsDeterministic) is { } outside)
        {
            return outside;
        }

        if (BsyncReaderChanges.Check(context, operation, current is null || _options.CanChangeReaders is null ? null : _clone(current.Document), current?.Readers, _readers, _options.CanChangeReaders, BsyncOperationFailures.IsDeterministic) is { } refused)
        {
            return refused;
        }

        string? invalid;
        try
        {
            invalid = _options.Validator?.Invoke(context, operation, current is null ? null : _clone(current.Document));
        }
        catch (Exception failure) when (BsyncOperationFailures.IsDeterministic(failure))
        {
            return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
        }

        if (invalid is { } error)
        {
            return BsyncOperationFailures.Checked(BsyncPushOutcome<TDocument>.Rejected(opId, error));
        }

        // Accept only if the base names the current version. A missing current state accepts any base:
        // there is nothing to overwrite. A null base against an existing document is a same-id insert.
        if (current is not null && operation.BaseVersion != current.Version)
        {
            return BsyncPushOutcome<TDocument>.Conflict(opId, current.Version, _clone(current.Document));
        }

        if (_options.WriteHandler is { } handler)
        {
            // No database and no transaction here: the handler decides and may return a canonical document, but has no
            // side effects to undo. It runs under the server's lock, so it must complete synchronously.
            var stored = current is null ? null : new BsyncStoredDocument<TDocument>(_clone(current.Document), current.Version);
            var write = new BsyncWriteContext<TDocument>(context, operation with { Document = _clone(operation.Document) }, stored, null, null);
            BsyncWriteDecision<TDocument>? decision;
            try
            {
                decision = handler.HandleAsync(write, CancellationToken.None).AsTask().GetAwaiter().GetResult();
            }
            catch (Exception failure) when (BsyncOperationFailures.IsDeterministic(failure) || BsyncOperationFailures.IsConstraintViolation(failure))
            {
                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
            }

            if (decision is null)
            {
                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, new InvalidOperationException("The write handler returned no decision."));
            }
            switch (decision.Kind)
            {
                case BsyncWriteDecisionKind.Accept:
                    if (!string.Equals(decision.Document!.Id, operation.DocumentId, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("The write handler accepted a document with a different id.");
                    }

                    canonical = decision.Document;
                    break;
                case BsyncWriteDecisionKind.Conflict:
                    return current is null
                        ? throw new InvalidOperationException("The write handler answered a conflict for a document that does not exist.")
                        : BsyncPushOutcome<TDocument>.Conflict(opId, current.Version, _clone(current.Document));
                case BsyncWriteDecisionKind.Reject:
                    return BsyncOperationFailures.Checked(BsyncPushOutcome<TDocument>.Rejected(opId, decision.ErrorCode!, decision.Message) with { Arguments = decision.Arguments });
                default:
                    return BsyncOperationFailures.Checked(BsyncPushOutcome<TDocument>.RetryLater(opId, decision.ErrorCode!, decision.Message));
            }
        }

        return null;
    }

    private BsyncPushOutcome<TDocument> Commit(BsyncPushOperation<TDocument> operation, TDocument canonical)
    {
        var version = ++_sequence;
        var stored = _clone(canonical);
        Store(operation.DocumentId, stored, version);
        return BsyncPushOutcome<TDocument>.Accepted(operation.OperationId, version, _clone(stored));
    }

    // Over the document as received (the canonical JSON the replica sent over HTTP), otherwise over the canonical JSON of the
    // server's serialization, or the application's fingerprint text when the server has no JSON metadata (protocol §4).
    private string Fingerprint(BsyncPushOperation<TDocument> operation) =>
        _documentType is { } documentType
            ? BsyncOperationFingerprint.Compute(operation, documentType)
            : BsyncOperationFingerprint.Compute(operation, operation.ReceivedDocument is null ? _fingerprint(operation.Document) : string.Empty);

    /// <summary>
    /// Removes tombstones with a version at or below <paramref name="throughVersion"/> and raises the retention
    /// horizon. Afterwards, checkpoints below the horizon get <see cref="BsyncResetReasons.Expired"/>, and a write based on
    /// a version at or below it for a document that no longer exists is rejected with
    /// <see cref="BsyncPushErrorCodes.BaseExpired"/>, so a long-offline replica cannot resurrect a purged document.
    /// </summary>
    /// <returns>The number of tombstones removed.</returns>
    public int PurgeTombstones(long throughVersion)
    {
        lock (_gate)
        {
            throughVersion = Math.Min(throughVersion, _sequence);
            var expired = _documents.Where(kv => kv.Value.Document.Deleted && kv.Value.Version <= throughVersion).Select(kv => kv.Key).ToList();
            foreach (var id in expired)
            {
                _documents.Remove(id);
                foreach (var rows in _access.Values)
                {
                    rows.Remove(id);
                }
            }

            _purgedThrough = Math.Max(_purgedThrough, throughVersion);
            return expired.Count;
        }
    }

    /// <inheritdoc />
    /// <remarks>This server is one feed, reported as scope <c>default</c>.</remarks>
    Task<IReadOnlyDictionary<string, long>> IBsyncRetentionTarget.GetFeedHeadsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, long>>(new Dictionary<string, long> { [BsyncCallContext.Anonymous.Scope] = HighestVersion });

    /// <inheritdoc />
    Task<int> IBsyncRetentionTarget.PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken) =>
        Task.FromResult(PurgeTombstones(throughVersion));

    /// <inheritdoc />
    Task<int> IBsyncRetentionTarget.PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken) =>
        Task.FromResult(PurgeReceipts(throughVersion));

    /// <summary>Removes receipts of operations accepted at or below <paramref name="throughVersion"/>.</summary>
    /// <remarks>
    /// Keep receipts longer than any replica may stay offline. A replay after its receipt is gone can never be applied
    /// twice (the accepted write changed the version, so the replay's base no longer matches), but it is answered as a
    /// conflict. The replica takes a conflict that still carries its own write as the acceptance, but once another write
    /// followed, its conflict handler runs for a write that had in fact succeeded.
    /// </remarks>
    /// <returns>The number of receipts removed.</returns>
    public int PurgeReceipts(long throughVersion)
    {
        lock (_gate)
        {
            var expired = _receipts
                .Where(kv => kv.Value.Outcome.Kind == BsyncPushOutcomeKind.Accepted && kv.Value.Outcome.Version <= throughVersion)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var opId in expired)
            {
                _receipts.Remove(opId);
            }

            return expired.Count;
        }
    }

    /// <summary>The retention horizon: the highest version whose tombstones may have been purged.</summary>
    public long PurgedThrough
    {
        get
        {
            lock (_gate)
            {
                return _purgedThrough;
            }
        }
    }

    // Checkpoint: "{epoch}~{scope}:{position}", where scope is a short hash of the caller's scope fingerprint.
    private BsyncCheckpoint FormatCheckpoint(BsyncCallContext context, BsyncFeedPosition position) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{Epoch}~{ScopeHash(context)}:{position.Format()}"));

    // With membership the caller's principal key is bound too: a checkpoint names a position in one principal's view.
    private string ScopeHash(BsyncCallContext context) =>
        (_options.ScopeFingerprint, _principalKey) switch
        {
            (null, null) => string.Empty,
            (var fingerprint, null) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint!(context))))[..16],
            (var fingerprint, var principal) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{fingerprint?.Invoke(context)}\u001f{principal(context)}")))[..16],
        };

    private BsyncFeedPosition ParseCheckpoint(BsyncCallContext context, BsyncCheckpoint checkpoint)
    {
        if (checkpoint.IsStart)
        {
            return default;
        }

        var value = checkpoint.Value!;
        var separator = value.LastIndexOf(':');
        var scopeSeparator = value.LastIndexOf('~', Math.Max(separator, 0));
        if (separator <= 0 || !BsyncFeedPosition.TryParse(value.AsSpan(separator + 1), out var position))
        {
            throw new BsyncProtocolException($"Malformed checkpoint '{value}'.");
        }

        if (scopeSeparator <= 0)
        {
            // "{epoch}:{position}", issued before checkpoints carried a scope: resnapshot rather than strand the replica.
            throw new BsyncResetRequiredException("The checkpoint was issued by an older server version.", BsyncResetReasons.Epoch);
        }

        if (!value.AsSpan(0, scopeSeparator).SequenceEqual(Epoch))
        {
            throw new BsyncResetRequiredException("The checkpoint was issued by a different server epoch.", BsyncResetReasons.Epoch);
        }

        if (!value.AsSpan(scopeSeparator + 1, separator - scopeSeparator - 1).SequenceEqual(ScopeHash(context)))
        {
            throw new BsyncResetRequiredException("What this caller may see has changed since the checkpoint was issued.", BsyncResetReasons.ScopeChanged);
        }

        return position;
    }

    private sealed record Entry(TDocument Document, long Version, HashSet<string>? Readers = null);

    private readonly record struct Access(long Version, bool Granted);

    private sealed record Receipt(string Fingerprint, BsyncPushOutcome<TDocument> Outcome);
}
