using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>
/// A durable authority whose feeds, receipts and read membership are EF Core entities on the application's own
/// <typeparamref name="TContext"/> (O1), so it runs on any relational EF provider (SQLite, SQL Server, PostgreSQL, MySQL).
/// Add the tables to the model with <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/> and create them with the
/// application's migrations; the authority never runs DDL. The PostgreSQL and SQL Server authorities stay the optimized
/// paths for those databases.
/// </summary>
/// <remarks>
/// <para>
/// <b>Committed-prefix feed.</b> A push runs in one transaction that first takes its feed's write lock with an
/// <c>UPDATE bs_feeds SET sequence = sequence</c> of the feed row, then assigns versions from it. Another writer of the
/// same feed waits for that lock, so versions become visible in the order they are assigned. On SQL Server, PostgreSQL and
/// MySQL the lock is the feed row's, so writers of different scopes do not wait for each other; SQLite has one writer per
/// database, so every write waits for the previous one (use WAL mode, so readers never wait). A feed row is created on its
/// first write; a concurrent creation is detected by the unique index and retried, so no provider-specific upsert is used.
/// </para>
/// <para>
/// <b>Transactions.</b> Own transactions run at READ COMMITTED (SQLite: its only level, serializable) inside the context's
/// execution strategy, so retrying strategies work. The write APIs that take a <see cref="DbTransaction"/> enlist in the
/// caller's transaction (<c>Database.UseTransactionAsync</c> on the transaction's connection) and never commit it; use
/// READ COMMITTED for it too (MySQL defaults to REPEATABLE READ, under which reads made before the feed lock see an older
/// snapshot). A transaction that reads a snapshot is refused with an <see cref="ArgumentException"/>: SNAPSHOT, REPEATABLE
/// READ and SERIALIZABLE on PostgreSQL, and an explicit REPEATABLE READ on MySQL.
/// </para>
/// <para>
/// <b>Hints.</b> Commits by this instance are announced to <see cref="Committed"/> at once; commits by other processes are
/// found by polling the feed heads (<see cref="BsyncEntityFrameworkSyncAuthorityOptions{TDocument, TContext}.CommitPollInterval"/>),
/// and heard at once with a <see cref="BsyncEntityFrameworkSyncAuthorityOptions{TDocument, TContext}.CommitRelay"/>
/// (<c>UsePostgreSqlCommitHints</c> on PostgreSQL). After committing a caller's transaction, call <see cref="NotifyCommitted"/>.
/// </para>
/// <para>
/// <b>Restores.</b> After restoring the database from a backup, call <see cref="BeginNewEpochAsync"/> with a version floor at
/// or above anything the lost history may have issued; replicas then reset.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <typeparam name="TContext">The application's context, whose model has the Bsync tables.</typeparam>
public sealed class BsyncEntityFrameworkSyncAuthority<TDocument, TContext> : IBsyncAuthority<TDocument>, IBsyncDocumentReader<TDocument>, IBsyncCommitNotifier, IBsyncPublisher<TDocument>, IBsyncRetentionTarget, IBsyncRetentionState, IBsyncAdministration, IBsyncCommitAnnouncer, IAsyncDisposable
    where TDocument : class, IBsyncEntity
    where TContext : DbContext
{
    private const string EpochKey = "epoch";
    private const string VersionFloorKey = "version_floor";
    private const string OperationSavepoint = "bs_op";
    private const string GroupSavepoint = "bs_group";
    private const string FeedSavepoint = "bs_feed";

    // The most rows a retention statement deletes from one table. SQL Server escalates a statement holding about 5,000
    // locks on one table to a table lock, which would block every feed's pushes and pulls until the purge ends; each batch
    // commits on its own.
    private const int PurgeBatchSize = 1000;

    // The db.system label of the shared authority metrics (O1).
    private const string MetricsSystem = "entityframeworkcore";

    // The push whose write handler may be running on this flow (see ActivePush).
    private static readonly AsyncLocal<ActivePush?> CurrentPush = new();

    private static readonly Type[] Tables = [typeof(BsyncFeedRow), typeof(BsyncDocumentRow), typeof(BsyncReceiptRow), typeof(BsyncDocumentAccessRow), typeof(BsyncHeadSampleRow), typeof(BsyncMetaRow)];

    private readonly BsyncEntityFrameworkSyncAuthorityOptions<TDocument, TContext> _options;
    private readonly string _collection;
    private readonly string _collectionKey;
    private readonly Func<TDocument, IEnumerable<string>>? _readers;
    private readonly Func<BsyncCallContext, string?>? _principalKey;
    private readonly IBsyncPhysicalClock _physical;
    private readonly BsyncHybridLogicalClock _publisherClock;
    private readonly ILogger? _logger;
    private readonly Lock _pollGate = new();
    private Action<BsyncAuthorityCommit>? _committed;
    private CancellationTokenSource? _polling;
    private Task? _poller;
    private IDisposable? _relayed;
    private volatile string _epoch = string.Empty;

    private BsyncEntityFrameworkSyncAuthority(BsyncEntityFrameworkSyncAuthorityOptions<TDocument, TContext> options)
    {
        _options = options;
        _collection = options.Collection;
        _collectionKey = OrdinalKey(options.Collection);
        _readers = options.Readers ?? (options.Rules is { } rules ? rules.BucketsOf : null);
        _principalKey = options.PrincipalKey ?? (options.Rules is not null ? static caller => caller.Bucket : null);
        _physical = options.PhysicalClock ?? BsyncSystemPhysicalClock.Instance;
        _publisherClock = new BsyncHybridLogicalClock("server", _physical);
        _logger = options.Logger;
    }

    /// <summary>
    /// Creates the authority on existing tables: checks that <typeparamref name="TContext"/>'s model and database have
    /// them, and records the database's epoch on first use. Nothing else is created.
    /// </summary>
    /// <exception cref="BsyncEntityFrameworkSchemaException">The model or the database lacks the Bsync tables.</exception>
    public static async Task<BsyncEntityFrameworkSyncAuthority<TDocument, TContext>> CreateAsync(BsyncEntityFrameworkSyncAuthorityOptions<TDocument, TContext> options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.CreateContext);
        ArgumentNullException.ThrowIfNull(options.DocumentType);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxOperationsPerPush, 1, nameof(options.MaxOperationsPerPush));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxPageSize, 1, nameof(options.MaxPageSize));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxDocumentBytes, 1, nameof(options.MaxDocumentBytes));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxPageBytes, 1, nameof(options.MaxPageBytes));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxClockSkew, TimeSpan.Zero, nameof(options.MaxClockSkew));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.CommitPollInterval, TimeSpan.Zero, nameof(options.CommitPollInterval));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.RetentionLeaseDuration, TimeSpan.Zero, nameof(options.RetentionLeaseDuration));
        if (!BsyncIds.IsValid(options.Collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(options));
        }

        if ((options.Readers is null) != (options.PrincipalKey is null))
        {
            throw new ArgumentException("Readers and PrincipalKey are set together.", nameof(options));
        }

        if (options.Rules is not null && options.Readers is not null)
        {
            throw new ArgumentException("Set either Rules or Readers and PrincipalKey.", nameof(options));
        }

        var authority = new BsyncEntityFrameworkSyncAuthority<TDocument, TContext>(options);
        authority._epoch = await authority.StartAsync(cancellationToken).ConfigureAwait(false);
        return authority;
    }

    /// <inheritdoc />
    public BsyncAuthorityLimits Limits => new(_options.MaxOperationsPerPush, _options.MaxPageSize);

    /// <summary>Identifies the database's feed history (changes with <see cref="BeginNewEpochAsync"/>).</summary>
    public string Epoch => _epoch;

    private async Task<string> StartAsync(CancellationToken cancellationToken)
    {
        await using var db = NewContext();
        var missing = Tables.Where(type => db.Model.FindEntityType(type) is null).Select(type => type.Name).ToList();
        if (missing.Count > 0)
        {
            throw new BsyncEntityFrameworkSchemaException(
                $"{typeof(TContext).Name}'s model has no {string.Join(", ", missing)}: call modelBuilder.AddBitBsync() in OnModelCreating, then add and apply a migration.");
        }

        // Opened apart from the reads, and a transient failure of a read is not caught: a database that cannot be reached must
        // not be reported as one without the tables.
        await db.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Reads every mapped column of every table: a missing table or column fails here, not on the first push.
            await db.Set<BsyncFeedRow>().AsNoTracking().Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            await db.Set<BsyncDocumentRow>().AsNoTracking().Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            await db.Set<BsyncReceiptRow>().AsNoTracking().Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            await db.Set<BsyncDocumentAccessRow>().AsNoTracking().Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            await db.Set<BsyncHeadSampleRow>().AsNoTracking().Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            await db.Set<BsyncMetaRow>().AsNoTracking().Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is DbException or InvalidCastException && !IsTransient(error))
        {
            // A column of an older model (an int feed_id before 0.6.0) fails to read as the type the model now maps.
            throw new BsyncEntityFrameworkSchemaException(
                $"The database of {typeof(TContext).Name} lacks the Bsync tables or columns (bs_feeds, bs_documents, bs_receipts, bs_document_access, bs_head_samples, bs_meta), or has the column types of an older version. Add a migration after modelBuilder.AddBitBsync() and apply it (Database.MigrateAsync); the authority never creates tables.",
                error);
        }
        finally
        {
            await db.Database.CloseConnectionAsync().ConfigureAwait(false);
        }

        if (await ReadMetaAsync(db, EpochKey, cancellationToken).ConfigureAwait(false) is { } epoch)
        {
            return epoch;
        }

        // First use of the tables: record an epoch. A concurrent first start wins the race; its epoch is read back.
        db.Add(new BsyncMetaRow { Key = EpochKey, Value = NewEpoch() });
        try
        {
            await SaveAsync(db, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException failure) when (!IsTransient(failure))
        {
            db.ChangeTracker.Clear();
        }

        return await ReadMetaAsync(db, EpochKey, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The Bsync tables have no epoch.");
    }

    private static string NewEpoch() => $"ef-{Guid.NewGuid():N}";

    // ------------------------------------------------------------------------------------------------------------ pull

    /// <inheritdoc />
    public async Task<BsyncPullResult<TDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        // C1: a rules pull reads one subscription's bucket; its checkpoint is bound to that bucket.
        HashSet<string>? others = null;
        if (_options.Rules is { } rules)
        {
            (var bucket, others) = rules.ResolvePull(context, request);
            context = context with { Bucket = bucket };
        }

        Scope(context);
        if (request.BatchSize < 1)
        {
            throw new BsyncProtocolException("The pull limit must be at least 1.");
        }

        var limit = Math.Min(request.BatchSize, _options.MaxPageSize);
        try
        {
            await using var db = NewContext();
            _epoch = await ReadMetaAsync(db, EpochKey, cancellationToken).ConfigureAwait(false) ?? throw new InvalidOperationException("The Bsync tables have no epoch.");
            var head = await ReadFeedAsync(db, context.Scope, cancellationToken).ConfigureAwait(false);
            var requested = ParseCheckpoint(context, request.Since);
            requested.CheckHorizon(head?.PurgedThrough ?? 0);
            var from = BsyncFeedPosition.Begin(request.Since, requested, request.Leaving && others is not null, head?.PurgedThrough ?? 0, _principalKey is null ? 0 : head?.Sequence ?? 0);
            var sequence = head?.Sequence ?? 0;
            if (_principalKey is { } principalKey)
            {
                var membership = await PullMembershipAsync(db, head, context, request, principalKey(context), requested, from, limit, others, cancellationToken).ConfigureAwait(false);
                BsyncAuthorityMetrics.RecordVersionsBehind(MetricsSystem, sequence, membership.HasMore ? from.Version : sequence);
                return membership;
            }

            var since = from.Version;

            var window = new List<(long Version, string Json)>();
            var hasMore = false;
            long purgedThrough = 0;
            if (head is { } feed)
            {
                var rows = await db.Set<BsyncDocumentRow>().AsNoTracking()
                    .Where(d => d.FeedId == feed.Id && d.Version > since)
                    .OrderBy(d => d.Version)
                    .Take(limit + 1)
                    .Select(d => new { d.Version, d.Document })
                    .ToListAsync(cancellationToken).ConfigureAwait(false);
                var bytes = 0L;
                foreach (var row in rows)
                {
                    if (window.Count == limit)
                    {
                        hasMore = true;
                        break;
                    }

                    bytes += Encoding.UTF8.GetByteCount(row.Document);
                    if (window.Count > 0 && bytes > _options.MaxPageBytes)
                    {
                        // P2: the page is full by size; the rest follows in the next page.
                        hasMore = true;
                        break;
                    }

                    window.Add((row.Version, row.Document));
                }

                purgedThrough = await RecheckHorizonAsync(db, feed.Id, requested, cancellationToken).ConfigureAwait(false);
            }

            var page = new List<BsyncRemoteChange<TDocument>>(window.Count);
            foreach (var (version, json) in window)
            {
                var document = Deserialize(json);
                if (_options.CanRead?.Invoke(context, document) ?? true)
                {
                    page.Add(new BsyncRemoteChange<TDocument>(document, version));
                }
            }

            var position = from.After(window.Count, window.Count > 0 ? window[^1].Version : 0);
            BsyncAuthorityMetrics.RecordVersionsBehind(MetricsSystem, sequence, position.Version);
            return new BsyncPullResult<TDocument>(page, FormatCheckpoint(context, position), hasMore)
            {
                Features = [BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention],
                Limits = new BsyncLimits(_options.MaxOperationsPerPush, _options.MaxPageSize),
                ServerTime = _physical.NowMilliseconds(),
                RetentionHorizon = purgedThrough,
            };
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsTransient(error))
        {
            throw Unavailable(error);
        }
    }

    /// <summary>
    /// ADR-015: reads the caller's access rows in version order. Revoked rows become removals for replicas that asked for
    /// them; others must resnapshot (<c>scope-changed</c>). The rows and the documents are read by separate statements, so
    /// a document changed in between ends the page before it (its access rows moved to the newer version, which the next
    /// page reads). When that is the page's first row the read is repeated, so a concurrent write never answers a page
    /// that reports more without advancing.
    /// </summary>
    private async Task<BsyncPullResult<TDocument>> PullMembershipAsync(TContext db, FeedHead? head, BsyncCallContext context, BsyncPullRequest request, string? key, BsyncFeedPosition requested, BsyncFeedPosition from, int limit, HashSet<string>? others, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            if (await PullMembershipPageAsync(db, head, context, request, key, requested, from, limit, others, cancellationToken).ConfigureAwait(false) is { } page)
            {
                return page;
            }

            if (attempt == MembershipReadAttempts)
            {
                throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "The caller's documents kept changing while they were read.", isTransient: true);
            }
        }
    }

    // How often a membership page is read again when its first document changed between its two statements.
    private const int MembershipReadAttempts = 5;

    // Null when the first row's document changed after its access row was read: nothing could be consumed, so the caller
    // reads again instead of answering a page that does not advance.
    private async Task<BsyncPullResult<TDocument>?> PullMembershipPageAsync(TContext db, FeedHead? head, BsyncCallContext context, BsyncPullRequest request, string? key, BsyncFeedPosition requested, BsyncFeedPosition from, int limit, HashSet<string>? others, CancellationToken cancellationToken)
    {
        // C1: a document still held by another subscription of the replica is not removed; leaving a subscription evicts
        // what only it held.
        var leaving = from.Leaving;
        var since = from.Version;
        var acceptsRemovals = request.Features?.Contains(BsyncFeatures.Removals, StringComparer.Ordinal) == true;
        if (leaving && !acceptsRemovals)
        {
            throw new BsyncProtocolException("Leaving a subscription needs the removals feature.");
        }

        var changes = new List<BsyncRemoteChange<TDocument>>();
        var removals = new List<string>();
        var hasMore = false;
        var position = from;
        long purgedThrough = head?.PurgedThrough ?? 0;
        if (head is { } feed && key is not null && BsyncIds.IsValid(key))
        {
            var principal = OrdinalKey(key);
            var rows = await db.Set<BsyncDocumentAccessRow>().AsNoTracking()
                .Where(a => a.FeedId == feed.Id && a.PrincipalKey == principal && a.Version > since)
                .OrderBy(a => a.Version)
                .Take(limit + 1)
                .Select(a => new { a.Version, a.Granted, a.Id })
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            if (rows.Count > limit)
            {
                hasMore = true;
                rows.RemoveAt(limit);
            }

            var ids = rows.Select(r => r.Id).Distinct(StringComparer.Ordinal).Select(OrdinalKey).ToList();
            var elsewhere = new HashSet<string>(StringComparer.Ordinal);
            if (others is { Count: > 0 } && ids.Count > 0)
            {
                var held = others.Select(OrdinalKey).ToList();
                elsewhere.UnionWith(await db.Set<BsyncDocumentAccessRow>().AsNoTracking()
                    .Where(o => o.FeedId == feed.Id && ids.Contains(o.IdKey) && o.Granted && held.Contains(o.PrincipalKey))
                    .Select(o => o.Id)
                    .ToListAsync(cancellationToken).ConfigureAwait(false));
            }

            var documents = new Dictionary<string, (long Version, string Json)>(StringComparer.Ordinal);
            var wanted = leaving ? [] : rows.Where(r => r.Granted).Select(r => r.Id).Distinct(StringComparer.Ordinal).Select(OrdinalKey).ToList();
            if (wanted.Count > 0)
            {
                foreach (var document in await db.Set<BsyncDocumentRow>().AsNoTracking()
                    .Where(d => d.FeedId == feed.Id && wanted.Contains(d.IdKey))
                    .Select(d => new { d.Id, d.Version, d.Document })
                    .ToListAsync(cancellationToken).ConfigureAwait(false))
                {
                    documents[document.Id] = (document.Version, document.Document);
                }
            }

            var bytes = 0L;
            var taken = 0;
            foreach (var row in rows)
            {
                (long Version, string Json)? stored = row.Granted && !leaving && documents.TryGetValue(row.Id, out var found) ? found : null;
                if (stored is { } current && current.Version != row.Version)
                {
                    // Changed after its access row was read: the newer access rows hold it.
                    if (taken == 0)
                    {
                        return null;
                    }

                    hasMore = true;
                    break;
                }

                bytes += stored is { } sized ? Encoding.UTF8.GetByteCount(sized.Json) : 0;
                if (taken > 0 && bytes > _options.MaxPageBytes)
                {
                    hasMore = true;
                    break;
                }

                taken++;
                position = from.Advance(row.Version);
                if (leaving)
                {
                    // Revoked rows too: a document that moved out of the subscription while the replica was away may still
                    // be on the device, and no later pull of this subscription will remove it.
                    if (!elsewhere.Contains(row.Id))
                    {
                        removals.Add(row.Id);
                    }
                }
                else if (row.Granted && stored is { } kept && Deserialize(kept.Json) is var document && (_options.CanRead?.Invoke(context, document) ?? true))
                {
                    changes.Add(new BsyncRemoteChange<TDocument>(document, kept.Version));
                }
                else if (!row.Granted && from.MayHold(row.Version) && !elsewhere.Contains(row.Id))
                {
                    // Revoked: the document left the caller's view, and a replica that holds it must drop it, unless another
                    // subscription still holds it. A snapshot never needs a removal for a row revoked before it began: the replica
                    // never got that document. A row that still grants the document but that CanRead refuses is skipped
                    // without a word: the authority cannot tell whether the caller ever held it, so a removal could reveal the id
                    // of a document it never saw. With membership, CanRead must not depend on content that changes (ADR-015).
                    if (!acceptsRemovals)
                    {
                        throw new BsyncResetRequiredException("A document left this caller's view.", BsyncResetReasons.ScopeChanged);
                    }

                    removals.Add(row.Id);
                }
            }

            purgedThrough = await RecheckHorizonAsync(db, feed.Id, requested, cancellationToken).ConfigureAwait(false);
        }

        return new BsyncPullResult<TDocument>(changes, FormatCheckpoint(context, position.Advance(position.Version)), hasMore)
        {
            Features = _options.Rules is null
                ? [BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention, BsyncFeatures.Removals]
                : [BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention, BsyncFeatures.Removals, BsyncFeatures.Rules],
            Limits = new BsyncLimits(_options.MaxOperationsPerPush, _options.MaxPageSize),
            ServerTime = _physical.NowMilliseconds(),
            RetentionHorizon = purgedThrough,
            Removals = acceptsRemovals ? removals : null,
        };
    }

    // A purge that commits while a page is read may have removed tombstones the page needed: the horizon is read again
    // after the page, so such a checkpoint resets instead of skipping deletes.
    private static async Task<long> RecheckHorizonAsync(TContext db, long feed, BsyncFeedPosition requested, CancellationToken cancellationToken)
    {
        var purgedThrough = await db.Set<BsyncFeedRow>().AsNoTracking().Where(f => f.FeedId == feed).Select(f => f.PurgedThrough).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        requested.CheckHorizon(purgedThrough);
        return purgedThrough;
    }

    // ------------------------------------------------------------------------------------------------------------ push

    /// <inheritdoc />
    public Task<BsyncPushResult<TDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default) =>
        PushAsync(context, request, null, cancellationToken);

    /// <summary>
    /// Pushes in the caller's transaction (D8): the outcomes, the feed rows and the application's own changes commit
    /// together when the caller commits; then call <see cref="NotifyCommitted"/>. Without a transaction the authority uses
    /// its own.
    /// </summary>
    public async Task<BsyncPushResult<TDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<TDocument> request, DbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);
        Scope(context);
        if (request.Operations is null)
        {
            throw new BsyncProtocolException("The push request has no operations.");
        }

        if (request.Operations.Count > _options.MaxOperationsPerPush)
        {
            throw new BsyncTransportException(BsyncErrorCodes.PayloadTooLarge, $"A push may carry at most {_options.MaxOperationsPerPush} operations.", isTransient: false);
        }

        HashSet<string>? principals = null;
        var outcomes = await BsyncOperationFailures.PushAsync<TDocument, List<BsyncPushOutcome<TDocument>>>(transaction is not null, ended => InTransactionAsync(
            transaction,
            db => PushCoreAsync(db, context, request.Operations, request.AcceptsHidden, Touch, ended, cancellationToken),
            cancellationToken,
            Settle)).ConfigureAwait(false);

        var committed = request.Operations
            .Zip(outcomes)
            .Where(pair => pair.Second is { Kind: BsyncPushOutcomeKind.Accepted, IsDuplicate: false })
            .Select(pair => pair.First.DocumentId)
            .ToList();
        if (committed.Count > 0 && transaction is null)
        {
            Announce(new BsyncAuthorityCommit(context.Scope, committed) { Principals = principals });
        }

        BsyncOperationFailures.Report(outcomes);
        return new BsyncPushResult<TDocument>(outcomes);

        // Added up over the attempts of a retrying strategy: the last one may only replay what an earlier one committed.
        void Touch(HashSet<string>? touched)
        {
            if (touched is not null)
            {
                (principals ??= new HashSet<string>(StringComparer.Ordinal)).UnionWith(touched);
            }
        }

        // A write that is a duplicate only because an earlier attempt of this very push had committed it is new to the caller.
        static List<BsyncPushOutcome<TDocument>> Settle(List<BsyncPushOutcome<TDocument>> earlier, List<BsyncPushOutcome<TDocument>> now) =>
            [.. now.Select((outcome, i) => outcome.IsDuplicate && !earlier[i].IsDuplicate ? earlier[i] : outcome)];
    }

    private async Task<List<BsyncPushOutcome<TDocument>>> PushCoreAsync(
        TContext db,
        BsyncCallContext context,
        IReadOnlyList<BsyncPushOperation<TDocument>> operations,
        bool acceptsHidden,
        Action<HashSet<string>?> touched,
        IReadOnlyDictionary<string, BsyncTransactionEndedException<TDocument>> ended,
        CancellationToken cancellationToken)
    {
        var outcomes = new BsyncPushOutcome<TDocument>[operations.Count];

        // 1. Protocol checks that need no state (protocol §4 step 1), in decision order: independent operations, then
        //    dependency groups.
        var inRequest = new HashSet<string>(StringComparer.Ordinal);
        var operationsInRequest = new HashSet<string>(StringComparer.Ordinal);
        var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var independent = new List<int>();
        for (var i = 0; i < operations.Count; i++)
        {
            if (operations[i]?.Group is { } group)
            {
                (groups.TryGetValue(group, out var members) ? members : groups[group] = []).Add(i);
            }
            else
            {
                independent.Add(i);
            }
        }

        var slots = new Slot?[operations.Count];
        foreach (var i in independent)
        {
            slots[i] = Prepare(operations[i], inRequest, operationsInRequest, out outcomes[i]!);
        }

        var validGroups = new List<List<int>>();
        foreach (var (group, members) in groups)
        {
            if (!BsyncIds.IsValid(group) || members.Any(i => operations[i].GroupSize != members.Count))
            {
                foreach (var i in members)
                {
                    inRequest.Add(operations[i]?.DocumentId ?? string.Empty);
                    operationsInRequest.Add(operations[i]?.OperationId ?? string.Empty);
                    outcomes[i] = BsyncPushOutcome<TDocument>.Rejected(operations[i]?.OperationId ?? string.Empty, BsyncPushErrorCodes.Invalid, "The dependency group is malformed or incomplete.");
                }

                continue;
            }

            foreach (var i in members)
            {
                slots[i] = Prepare(operations[i], inRequest, operationsInRequest, out outcomes[i]!);
            }

            validGroups.Add(members);
        }

        // 2. Lock the feed and load every receipt, document and access row the request needs.
        var prepared = slots.Where(s => s is not null).Select(s => s!).ToList();
        var state = await LoadAsync(db, context.Scope, prepared, cancellationToken).ConfigureAwait(false);
        state.Ended = ended;
        var batch = new WriteBatch(state.Head.Sequence);
        var transaction = db.Database.CurrentTransaction!;

        // A write handler may publish into this feed in this transaction: the publisher then takes its versions from this
        // batch (ActivePush). Reset when this method returns, also by an exception.
        var push = _options.WriteHandler is null ? null : new ActivePush(this, transaction.GetDbTransaction(), context.Scope, state.Head.Id, batch.NextVersion, inRequest);
        CurrentPush.Value = push;

        // 3. Decide in memory (the write handler, if any, runs here in the transaction).
        foreach (var i in independent)
        {
            if (slots[i] is { } slot)
            {
                outcomes[i] = Visible(context, acceptsHidden, await ApplyAsync(db, context, slot, state, batch, cancellationToken).ConfigureAwait(false));
            }
        }

        // Dependency groups (protocol §4.1): all members commit, or none. The members' pending rows are dropped (and a
        // savepoint undoes a write handler's work) when one of them is not accepted; the failed members' decisions are then
        // recorded again.
        foreach (var members in validGroups)
        {
            var mark = batch.Mark();
            if (_options.WriteHandler is not null)
            {
                await transaction.CreateSavepointAsync(GroupSavepoint, cancellationToken).ConfigureAwait(false);
            }

            var decided = new List<BsyncPushOutcome<TDocument>>(members.Count);
            foreach (var i in members)
            {
                decided.Add(slots[i] is { } slot
                    ? await ApplyAsync(db, context, slot, state, batch, cancellationToken).ConfigureAwait(false)
                    : outcomes[i]);
            }

            if (decided.All(o => o.Kind == BsyncPushOutcomeKind.Accepted))
            {
                if (_options.WriteHandler is not null)
                {
                    await transaction.ReleaseSavepointAsync(GroupSavepoint, cancellationToken).ConfigureAwait(false);
                }

                for (var m = 0; m < members.Count; m++)
                {
                    outcomes[members[m]] = Visible(context, acceptsHidden, decided[m]);
                }

                continue;
            }

            batch.Reset(mark);
            if (_options.WriteHandler is not null)
            {
                await transaction.RollbackToSavepointAsync(GroupSavepoint, cancellationToken).ConfigureAwait(false);
            }

            for (var m = 0; m < members.Count; m++)
            {
                var outcome = decided[m];
                if (outcome.Kind == BsyncPushOutcomeKind.Accepted && !outcome.IsDuplicate)
                {
                    outcome = BsyncPushOutcome<TDocument>.RetryLater(outcome.OperationId, BsyncPushErrorCodes.GroupAborted, "Another change of the same group was not accepted.");
                }
                else if (slots[members[m]] is { } slot && !outcome.IsDuplicate && outcome.Kind != BsyncPushOutcomeKind.RetryLater
                    && outcome.ErrorCode is not (BsyncPushErrorCodes.Invalid or BsyncPushErrorCodes.OperationIdReused))
                {
                    batch.Receipts.Add(Receipt(slot, outcome));
                }

                outcomes[members[m]] = Visible(context, acceptsHidden, outcome);
            }
        }

        // 4. Write every document, access row and receipt, and advance the feed.
        CurrentPush.Value = null;
        await WriteAsync(db, state, batch, cancellationToken).ConfigureAwait(false);
        touched(_readers is null ? null : batch.Access.Select(a => a.Principal).Concat(push?.Principals ?? []).ToHashSet(StringComparer.Ordinal));
        return [.. outcomes];
    }

    /// <summary>Checks an operation's shape; returns its slot, or <see langword="null"/> with the rejection.</summary>
    private Slot? Prepare(BsyncPushOperation<TDocument>? operation, HashSet<string> inRequest, HashSet<string> operationsInRequest, out BsyncPushOutcome<TDocument>? rejection)
    {
        rejection = null;
        if (operation is null || !BsyncIds.IsValid(operation.OperationId))
        {
            rejection = BsyncPushOutcome<TDocument>.Rejected(operation?.OperationId ?? string.Empty, BsyncPushErrorCodes.Invalid, "Missing or invalid operation id.");
            return null;
        }

        var opId = operation.OperationId;
        if (!operationsInRequest.Add(opId))
        {
            // Receipts are keyed by operation id, so a second use in one request could not be recorded.
            rejection = BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Invalid, "A push may contain each operation id once.");
            return null;
        }

        if (!BsyncIds.IsValid(operation.DocumentId)
            || operation.Document is null
            || !string.Equals(operation.Document.Id, operation.DocumentId, StringComparison.Ordinal)
            || operation.BaseVersion is < 1)
        {
            rejection = BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Invalid, "Malformed operation.");
            return null;
        }

        if (!inRequest.Add(operation.DocumentId))
        {
            rejection = BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Invalid, "A push may contain one operation per document.");
            return null;
        }

        if (TrySerialize(operation.Document) is not { } json)
        {
            // Raw JSON content the serializer cannot write back (a string or member name with a lone surrogate) can never be
            // stored: refused like any malformed operation, so the rest of the push goes on.
            rejection = BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Invalid, "The document cannot be serialized.");
            return null;
        }

        if (Encoding.UTF8.GetByteCount(json) > _options.MaxDocumentBytes)
        {
            // P2: decided by the payload alone, so a resend is answered the same way without a receipt.
            rejection = BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.PayloadTooLarge, $"The document is larger than {_options.MaxDocumentBytes} bytes.");
            return null;
        }

        return new Slot(operation, json, BsyncOperationFingerprint.Compute(operation, operation.ReceivedDocument is null ? Encoding.UTF8.GetBytes(json) : [], _options.DocumentType.Options));
    }

    private async Task<FeedState> LoadAsync(TContext db, string scope, List<Slot> slots, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var head = await LockFeedAsync(db, scope, cancellationToken).ConfigureAwait(false);
        var state = new FeedState(head);
        if (slots.Count == 0)
        {
            BsyncAuthorityMetrics.RecordLockWait(MetricsSystem, started);
            return state;
        }

        var operationKeys = slots.Select(s => OrdinalKey(s.Operation.OperationId)).ToList();
        var documentIds = slots.Select(s => s.Operation.DocumentId).ToList();
        var documentKeys = documentIds.Select(OrdinalKey).ToList();
        foreach (var receipt in await db.Set<BsyncReceiptRow>().AsNoTracking()
            .Where(r => r.FeedId == head.Id && operationKeys.Contains(r.OperationKey))
            .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            state.Receipts[receipt.OperationId] = receipt;
        }

        foreach (var document in await db.Set<BsyncDocumentRow>()
            .Where(d => d.FeedId == head.Id && documentKeys.Contains(d.IdKey))
            .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            state.Documents[document.Id] = document;
        }

        if (_readers is not null)
        {
            await LoadAccessAsync(db, head.Id, documentIds, state.Access, cancellationToken).ConfigureAwait(false);
        }

        BsyncAuthorityMetrics.RecordLockWait(MetricsSystem, started);
        return state;
    }

    private static async Task LoadAccessAsync(TContext db, long feed, List<string> documentIds, Dictionary<string, Dictionary<string, BsyncDocumentAccessRow>> into, CancellationToken cancellationToken)
    {
        var documentKeys = documentIds.Select(OrdinalKey).ToList();
        foreach (var access in await db.Set<BsyncDocumentAccessRow>()
            .Where(a => a.FeedId == feed && documentKeys.Contains(a.IdKey))
            .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            (into.TryGetValue(access.Id, out var rows) ? rows : into[access.Id] = new(StringComparer.Ordinal))[access.Principal] = access;
        }
    }

    private static HashSet<string> GrantedOf(Dictionary<string, Dictionary<string, BsyncDocumentAccessRow>> access, string id) =>
        access.TryGetValue(id, out var rows)
            ? rows.Values.Where(a => a.Granted).Select(a => a.Principal).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);

    private async Task<BsyncPushOutcome<TDocument>> ApplyAsync(TContext db, BsyncCallContext context, Slot slot, FeedState state, WriteBatch batch, CancellationToken cancellationToken)
    {
        var operation = slot.Operation;
        if (state.Receipts.TryGetValue(operation.OperationId, out var receipt))
        {
            if (!Matches(receipt.Fingerprint, slot))
            {
                return BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.OperationIdReused, "The operation id was already used for a different request.");
            }

            var kind = (BsyncPushOutcomeKind)receipt.Kind;
            return new BsyncPushOutcome<TDocument>(operation.OperationId, kind)
            {
                Version = receipt.Version,
                ErrorCode = receipt.ErrorCode,
                Message = receipt.Message,
                Arguments = receipt.Arguments is { } arguments ? JsonSerializer.Deserialize(arguments, BsyncEntityFrameworkJson.Default.DictionaryStringString) : null,

                // P5: an accepted receipt keeps no copy of a document stored exactly as submitted; the same request (same
                // fingerprint) carries it again.
                Document = receipt.Document is { } stored ? Deserialize(stored)
                    : kind == BsyncPushOutcomeKind.Accepted ? Deserialize(slot.Json)
                    : null,
                IsDuplicate = true,
            };
        }

        var outcome = await DecideAsync(db, context, slot, state, batch, cancellationToken).ConfigureAwait(false);
        if (outcome.Kind != BsyncPushOutcomeKind.RetryLater)
        {
            batch.Receipts.Add(Receipt(slot, outcome));
        }

        return outcome;
    }

    private async Task<BsyncPushOutcome<TDocument>> DecideAsync(TContext db, BsyncCallContext context, Slot slot, FeedState state, WriteBatch batch, CancellationToken cancellationToken)
    {
        var operation = slot.Operation;
        var opId = operation.OperationId;
        if (operation.Document.UpdatedAt.WallTime > _physical.NowMilliseconds() + (long)_options.MaxClockSkew.TotalMilliseconds)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.ClockSkew, "The document's timestamp is too far in the future.");
        }

        var exists = state.Documents.TryGetValue(operation.DocumentId, out var stored);
        if (!exists && operation.BaseVersion is { } baseVersion && baseVersion <= state.Head.PurgedThrough)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.BaseExpired, "The document no longer exists on the server.");
        }

        // ADR-015, A5: only a current reader may change an existing document. This comes before every check that looks at the
        // stored document or runs application code, so a caller learns nothing about it beyond "forbidden".
        var granted = exists && _readers is not null ? GrantedOf(state.Access, operation.DocumentId) : null;
        if (granted is not null && (_options.Rules is { } rules
                ? !rules.Admits(context, granted)
                : _principalKey!(context) is not { } key || !granted.Contains(key)))
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Forbidden);
        }

        BsyncStoredDocument<TDocument>? current = null;
        if (stored is not null)
        {
            try
            {
                current = new BsyncStoredDocument<TDocument>(Deserialize(stored.Document), stored.Version);
            }
            catch (Exception failure) when (failure is JsonException or InvalidOperationException or NotSupportedException)
            {
                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.InvalidDocument, failure); // A3
            }
        }

        // A3: application hooks that throw reject this operation only.
        bool permitted;
        try
        {
            permitted = _options.CanWrite is not { } canWrite || canWrite(context, operation, current?.Document);
        }
        catch (Exception failure) when (IsDeterministic(failure))
        {
            return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
        }

        if (!permitted)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Forbidden);
        }

        if (_options.Rules?.CheckWrite(context, operation, IsDeterministic) is { } outside)
        {
            return outside;
        }

        if (BsyncReaderChanges.Check(context, operation, current?.Document, granted, _readers, _options.CanChangeReaders, IsDeterministic) is { } refused)
        {
            return refused;
        }

        string? invalid;
        try
        {
            invalid = _options.Validator?.Invoke(context, operation, current?.Document);
        }
        catch (Exception failure) when (IsDeterministic(failure))
        {
            return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
        }

        if (invalid is { } error)
        {
            return BsyncOperationFailures.Checked(BsyncPushOutcome<TDocument>.Rejected(opId, error));
        }

        if (current is not null && operation.BaseVersion != current.Version)
        {
            slot.OutcomeJson = stored!.Document;
            return BsyncPushOutcome<TDocument>.Conflict(opId, current.Version, current.Document);
        }

        var canonical = slot.Json;
        IDbContextTransaction? savepoint = null;
        if (_options.WriteHandler is { } handler)
        {
            // D8: the handler runs in the transaction; a savepoint undoes its work when the write is not accepted.
            var transaction = db.Database.CurrentTransaction!;
            await transaction.CreateSavepointAsync(OperationSavepoint, cancellationToken).ConfigureAwait(false);
            var offered = operation with { Document = Deserialize(slot.Json) };
            var copy = current is null ? null : new BsyncStoredDocument<TDocument>(Deserialize(stored!.Document), current.Version);
            BsyncWriteDecision<TDocument>? decision;
            if (state.Ended?.TryGetValue(opId, out var ended) == true)
            {
                decision = ended.Decision;
                if (decision is null)
                {
                    return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, ended.Failure);
                }
            }
            else try
            {
                decision = await handler.HandleAsync(new BsyncWriteContext<TDocument>(context, offered, copy, db.Database.GetDbConnection(), transaction.GetDbTransaction()), cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("The write handler returned no decision.");
                if (decision.Kind == BsyncWriteDecisionKind.Accept && transaction.GetDbTransaction().Connection is null)
                {
                    // Otherwise the next operation would be blamed for it.
                    throw new InvalidOperationException("The write handler accepted a write whose transaction had ended.");
                }
            }
            catch (Exception failure) when (IsDeterministic(failure) || IsConstraintViolation(failure))
            {
                await UndoAsync(db, transaction, opId, failure, null, cancellationToken).ConfigureAwait(false);
                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
            }

            switch (decision.Kind)
            {
                case BsyncWriteDecisionKind.Accept:
                    if (!string.Equals(decision.Document!.Id, operation.DocumentId, StringComparison.Ordinal))
                    {
                        var different = new InvalidOperationException("The write handler accepted a document with a different id.");
                        await UndoAsync(db, transaction, opId, different, null, cancellationToken).ConfigureAwait(false);
                        return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, different);
                    }

                    // The savepoint stays until the write is finally accepted: computing the canonical document's readers
                    // below may still reject it, and then the handler's work must be undone too.
                    savepoint = transaction;
                    canonical = Serialize(decision.Document);
                    break;

                case BsyncWriteDecisionKind.Conflict:
                    await UndoAsync(db, transaction, opId, new InvalidOperationException("The write handler's work ended the push's transaction."), decision, cancellationToken).ConfigureAwait(false);
                    if (current is null)
                    {
                        return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, new InvalidOperationException("The write handler answered a conflict for a document that does not exist."));
                    }

                    slot.OutcomeJson = stored!.Document;
                    return BsyncPushOutcome<TDocument>.Conflict(opId, current.Version, current.Document);

                case BsyncWriteDecisionKind.Reject:
                    await UndoAsync(db, transaction, opId, new InvalidOperationException("The write handler's work ended the push's transaction."), decision, cancellationToken).ConfigureAwait(false);
                    return BsyncOperationFailures.Checked(BsyncPushOutcome<TDocument>.Rejected(opId, decision.ErrorCode!, decision.Message) with { Arguments = decision.Arguments });

                default:
                    await UndoAsync(db, transaction, opId, new InvalidOperationException("The write handler's work ended the push's transaction."), decision, cancellationToken).ConfigureAwait(false);
                    return BsyncOperationFailures.Checked(BsyncPushOutcome<TDocument>.RetryLater(opId, decision.ErrorCode!, decision.Message));
            }
        }

        var accepted = Deserialize(canonical);
        IEnumerable<string>? readers = null;
        if (_readers is { } compute && !accepted.Deleted)
        {
            try
            {
                readers = compute(accepted).ToList();
            }
            catch (Exception failure) when (IsDeterministic(failure))
            {
                if (savepoint is not null)
                {
                    await UndoAsync(db, savepoint, opId, failure, null, cancellationToken).ConfigureAwait(false);
                }

                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure); // A3
            }
        }

        if (savepoint is not null)
        {
            await savepoint.ReleaseSavepointAsync(OperationSavepoint, cancellationToken).ConfigureAwait(false);
        }

        var version = batch.NextVersion();
        batch.Documents.Add(new PendingDocument(operation.DocumentId, version, accepted.Deleted, canonical));
        if (_readers is not null)
        {
            AddAccess(batch.Access, operation.DocumentId, GrantedOf(state.Access, operation.DocumentId), readers, version);
        }

        if (!ReferenceEquals(canonical, slot.Json) && canonical != slot.Json)
        {
            slot.OutcomeJson = canonical; // a handler's canonical document differs from the request: the receipt keeps it
        }

        return BsyncPushOutcome<TDocument>.Accepted(opId, version, accepted);
    }

    /// <summary>
    /// Undoes what the operation's write handler wrote. Some errors end the whole transaction (in SQL Server one raised in a
    /// trigger, or any with XACT_ABORT): then there is no savepoint left, and the push runs again without this handler call
    /// (<see cref="BsyncOperationFailures.PushAsync"/>). With the connection gone, everything is resent.
    /// </summary>
    private static async Task UndoAsync(TContext db, IDbContextTransaction transaction, string operationId, Exception failure, BsyncWriteDecision<TDocument>? decision, CancellationToken cancellationToken)
    {
        try
        {
            await transaction.RollbackToSavepointAsync(OperationSavepoint, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception undo) when (undo is InvalidOperationException or DbException)
        {
            cancellationToken.ThrowIfCancellationRequested(); // the caller's cancellation is no outage
            throw db.Database.GetDbConnection().State != ConnectionState.Open || IsTransient(undo)
                ? Unavailable(failure)
                : new BsyncTransactionEndedException<TDocument>(operationId, failure, decision);
        }
    }

    private BsyncReceiptRow Receipt(Slot slot, BsyncPushOutcome<TDocument> outcome) =>
        new()
        {
            OperationId = slot.Operation.OperationId,
            OperationKey = OrdinalKey(slot.Operation.OperationId),
            Fingerprint = slot.Fingerprint,
            Kind = (short)outcome.Kind,
            Version = outcome.Version,
            ErrorCode = outcome.ErrorCode,
            Message = outcome.Message,
            Document = outcome.Document is null ? null : slot.OutcomeJson, // P5: an accepted request carries its own document
            Arguments = outcome.Arguments is { Count: > 0 } arguments
                ? JsonSerializer.Serialize(new Dictionary<string, string>(arguments, StringComparer.Ordinal), BsyncEntityFrameworkJson.Default.DictionaryStringString)
                : null,
        };

    /// <summary>
    /// ADR-015: every current reader's access row moves to <paramref name="version"/> (granted) and principals that just lost
    /// access are marked revoked at the same version. A tombstone (<paramref name="readers"/> null) goes to everyone who could
    /// read the document.
    /// </summary>
    private static void AddAccess(List<PendingAccess> into, string id, HashSet<string> before, IEnumerable<string>? readers, long version)
    {
        var after = readers is null ? before : readers.Where(BsyncIds.IsValid).ToHashSet(StringComparer.Ordinal);
        foreach (var principal in after)
        {
            into.Add(new PendingAccess(id, principal, version, true));
        }

        foreach (var principal in before)
        {
            if (!after.Contains(principal))
            {
                into.Add(new PendingAccess(id, principal, version, false));
            }
        }
    }

    private async Task WriteAsync(TContext db, FeedState state, WriteBatch batch, CancellationToken cancellationToken)
    {
        var feed = state.Head.Id;
        foreach (var document in batch.Documents)
        {
            Stage(db, feed, state.Documents.GetValueOrDefault(document.Id), document);
        }

        Stage(db, feed, state.Access, batch.Access);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var receipt in batch.Receipts)
        {
            receipt.FeedId = feed;
            receipt.CreatedAt = now;
            db.Add(receipt);
        }

        if (batch.Sequence != batch.StartSequence)
        {
            var sequence = batch.Sequence;
            await db.Set<BsyncFeedRow>().Where(f => f.FeedId == feed).ExecuteUpdateAsync(s => s.SetProperty(f => f.Sequence, sequence), cancellationToken).ConfigureAwait(false);
        }

        await SaveAsync(db, cancellationToken).ConfigureAwait(false);
    }

    private static void Stage(TContext db, long feed, BsyncDocumentRow? existing, PendingDocument document)
    {
        if (existing is null)
        {
            db.Add(new BsyncDocumentRow { FeedId = feed, Id = document.Id, IdKey = OrdinalKey(document.Id), Version = document.Version, Deleted = document.Deleted, Document = document.Json });
        }
        else
        {
            existing.Version = document.Version;
            existing.Deleted = document.Deleted;
            existing.Document = document.Json;
        }
    }

    // The access row's key includes its version, so a row that moves to a new version is replaced (EF deletes the old row
    // before inserting the new one, which shares its unique (feed, id, principal)).
    private static void Stage(TContext db, long feed, Dictionary<string, Dictionary<string, BsyncDocumentAccessRow>> existing, List<PendingAccess> access)
    {
        foreach (var row in access)
        {
            var rows = existing.TryGetValue(row.Id, out var known) ? known : existing[row.Id] = new(StringComparer.Ordinal);
            if (rows.TryGetValue(row.Principal, out var previous))
            {
                db.Remove(previous);
            }

            var replacement = new BsyncDocumentAccessRow
            {
                FeedId = feed,
                PrincipalKey = OrdinalKey(row.Principal),
                Principal = row.Principal,
                Version = row.Version,
                IdKey = OrdinalKey(row.Id),
                Id = row.Id,
                Granted = row.Granted,
            };
            db.Add(replacement);
            rows[row.Principal] = replacement;
        }
    }

    // ------------------------------------------------------------------------------------------------------- publisher

    /// <inheritdoc />
    /// <remarks>With <paramref name="transaction"/>, the write enlists in it and the caller commits (then calls <see cref="NotifyCommitted"/>).</remarks>
    public Task<BsyncPublishResult> UpsertAsync(string scope, TDocument document, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return PublishAsync([scope], transaction, (write, ct) => PublishOneAsync(write, document, ct), cancellationToken);
    }

    /// <inheritdoc />
    public Task<BsyncPublishResult> DeleteAsync(string scope, string id, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        return PublishAsync([scope], transaction, (write, ct) => DeleteOneAsync(write, id, ct), cancellationToken);
    }

    /// <inheritdoc />
    public Task<BsyncPublishResult> ReplaceScopeAsync(string scope, IEnumerable<TDocument> documents, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var list = documents.ToList();
        return PublishAsync(
            [scope],
            transaction,
            async (write, ct) =>
            {
                foreach (var row in await write.Db.Set<BsyncDocumentRow>().Where(d => d.FeedId == write.Feed).ToListAsync(ct).ConfigureAwait(false))
                {
                    write.Documents[row.Id] = row;
                }

                var keep = new HashSet<string>(StringComparer.Ordinal);
                var result = BsyncPublishResult.None;
                foreach (var document in list)
                {
                    if (!keep.Add(document.Id))
                    {
                        throw new ArgumentException($"The document '{document.Id}' is listed twice.", nameof(documents));
                    }

                    result = result.Add(await PublishOneAsync(write, document, ct).ConfigureAwait(false));
                }

                foreach (var (id, current) in write.Documents.ToList())
                {
                    if (!keep.Contains(id) && current is { Deleted: false })
                    {
                        result = result.Add(await DeleteOneAsync(write, id, ct).ConfigureAwait(false));
                    }
                }

                return result;
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<BsyncPublishResult> PublishAsync(TDocument document, IEnumerable<string> scopes, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(scopes);
        return PublishAsync([.. scopes], transaction, (write, ct) => PublishOneAsync(write, document, ct), cancellationToken);
    }

    /// <summary>
    /// Acquires this collection/scope's feed lock in the caller's transaction before domain rows are read or changed (O5), as
    /// the SQL Server and PostgreSQL authorities do. Use the same feed-before-domain order as write handlers. For several
    /// feeds, establish one application-wide collection/scope order and acquire all locks in that order. Nothing is
    /// published, committed or announced here.
    /// </summary>
    public Task AcquirePublicationLockAsync(string scope, DbTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (!BsyncIds.IsValid(scope))
        {
            throw new ArgumentException("Scope must be a valid identifier.", nameof(scope));
        }

        return InTransactionAsync(transaction, async db =>
        {
            await LockFeedAsync(db, scope, cancellationToken).ConfigureAwait(false);
            return true;
        }, cancellationToken);
    }

    // Feeds are locked in ordinal scope order, so concurrent fan-outs cannot deadlock on each other.
    private async Task<BsyncPublishResult> PublishAsync(
        IReadOnlyList<string> scopes,
        DbTransaction? transaction,
        Func<PublishScope, CancellationToken, Task<BsyncPublishResult>> publish,
        CancellationToken cancellationToken)
    {
        var ordered = scopes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (ordered.Any(scope => !BsyncIds.IsValid(scope)))
        {
            throw new ArgumentException("Every scope must be a valid identifier.", nameof(scopes));
        }

        var changed = new HashSet<string>(StringComparer.Ordinal);
        var total = await InTransactionAsync(
            transaction,
            async db =>
            {
                // Kept over the attempts of a retrying strategy: the last one may find an earlier one's commit unchanged.
                var result = BsyncPublishResult.None;
                foreach (var scope in ordered)
                {
                    if (CurrentPush.Value is { } push && ReferenceEquals(push.Owner, this) && ReferenceEquals(push.Transaction, transaction) && string.Equals(push.Scope, scope, StringComparison.Ordinal))
                    {
                        // A write handler publishing into its own push's feed: the push holds the feed's lock and issues the
                        // versions, and writes the sequence once it has decided every operation.
                        result = result.Add(await publish(new PublishScope(db, push.Feed, 0, push), cancellationToken).ConfigureAwait(false));
                        await SaveAsync(db, cancellationToken).ConfigureAwait(false);
                        db.ChangeTracker.Clear();
                        continue;
                    }

                    var head = await LockFeedAsync(db, scope, cancellationToken).ConfigureAwait(false);
                    var write = new PublishScope(db, head.Id, head.Sequence);
                    result = result.Add(await publish(write, cancellationToken).ConfigureAwait(false));
                    if (write.Sequence != head.Sequence)
                    {
                        var sequence = write.Sequence;
                        await db.Set<BsyncFeedRow>().Where(f => f.FeedId == head.Id).ExecuteUpdateAsync(s => s.SetProperty(f => f.Sequence, sequence), cancellationToken).ConfigureAwait(false);
                        changed.Add(scope);
                    }

                    await SaveAsync(db, cancellationToken).ConfigureAwait(false);
                    db.ChangeTracker.Clear();
                }

                return result;
            },
            cancellationToken,
            static (earlier, now) => now.Written + now.Deleted < earlier.Written + earlier.Deleted ? earlier : now).ConfigureAwait(false);

        if (transaction is null)
        {
            foreach (var scope in changed)
            {
                Announce(new BsyncAuthorityCommit(scope, []));
            }
        }

        return total;
    }

    // Unchanged content (ignoring the timestamp) keeps its version, so rebuilding a projection adds no feed entries. Changed
    // content gets a timestamp after the stored one (IBsyncPublisher): a read-modify-publish never keeps the old one. A given
    // timestamp further ahead than MaxClockSkew is not kept (PublisherStamp), as a replica's write would be refused.
    private async Task<BsyncPublishResult> PublishOneAsync(PublishScope write, TDocument document, CancellationToken cancellationToken)
    {
        BsyncIds.Validate(document.Id);
        write.Push?.Refuse(document.Id);
        var current = await ReadOneAsync(write, document.Id, cancellationToken).ConfigureAwait(false);
        var stored = Deserialize(Serialize(document));
        var given = PublisherStamp(document);
        if (current is not null)
        {
            var previous = Deserialize(current.Document).UpdatedAt;
            stored.UpdatedAt = previous;
            if (Serialize(stored) == current.Document
                && (_readers is not { } readers || (await ReadAccessAsync(write, document.Id, cancellationToken).ConfigureAwait(false)).Values.Where(a => a.Granted).Select(a => a.Principal).ToHashSet(StringComparer.Ordinal).SetEquals(readers(stored).Where(BsyncIds.IsValid))))
            {
                return new BsyncPublishResult(0, 1, 0);
            }

            stored.UpdatedAt = given > previous ? given : _publisherClock.Update(previous);
        }
        else
        {
            stored.UpdatedAt = given == default ? _publisherClock.Now() : given;
        }

        await WriteDocumentAsync(write, document.Id, current, stored, cancellationToken).ConfigureAwait(false);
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

    private async Task<BsyncPublishResult> DeleteOneAsync(PublishScope write, string id, CancellationToken cancellationToken)
    {
        write.Push?.Refuse(id);
        var current = await ReadOneAsync(write, id, cancellationToken).ConfigureAwait(false);
        if (current is null)
        {
            return BsyncPublishResult.None;
        }

        if (current.Deleted)
        {
            return new BsyncPublishResult(0, 1, 0);
        }

        var tombstone = Deserialize(current.Document);
        tombstone.Deleted = true;
        tombstone.UpdatedAt = _publisherClock.Update(tombstone.UpdatedAt);
        await WriteDocumentAsync(write, id, current, tombstone, cancellationToken).ConfigureAwait(false);
        return new BsyncPublishResult(0, 0, 1);
    }

    private static async Task<BsyncDocumentRow?> ReadOneAsync(PublishScope write, string id, CancellationToken cancellationToken)
    {
        if (!write.Documents.TryGetValue(id, out var row))
        {
            var key = OrdinalKey(id);
            row = await write.Db.Set<BsyncDocumentRow>().FirstOrDefaultAsync(d => d.FeedId == write.Feed && d.IdKey == key, cancellationToken).ConfigureAwait(false);
            write.Documents[id] = row;
        }

        return row;
    }

    private static async Task<Dictionary<string, BsyncDocumentAccessRow>> ReadAccessAsync(PublishScope write, string id, CancellationToken cancellationToken)
    {
        if (!write.Access.TryGetValue(id, out var rows))
        {
            await LoadAccessAsync(write.Db, write.Feed, [id], write.Access, cancellationToken).ConfigureAwait(false);
            rows = write.Access.TryGetValue(id, out var loaded) ? loaded : write.Access[id] = new(StringComparer.Ordinal);
        }

        return rows;
    }

    private async Task WriteDocumentAsync(PublishScope write, string id, BsyncDocumentRow? current, TDocument document, CancellationToken cancellationToken)
    {
        var version = write.NextVersion();
        var json = Serialize(document);
        if (current is null)
        {
            write.Documents[id] = current = new BsyncDocumentRow { FeedId = write.Feed, Id = id, IdKey = OrdinalKey(id), Version = version, Deleted = document.Deleted, Document = json };
            write.Db.Add(current);
        }
        else
        {
            current.Version = version;
            current.Deleted = document.Deleted;
            current.Document = json;
        }

        if (_readers is { } readers)
        {
            var before = (await ReadAccessAsync(write, id, cancellationToken).ConfigureAwait(false)).Values.Where(a => a.Granted).Select(a => a.Principal).ToHashSet(StringComparer.Ordinal);
            var access = new List<PendingAccess>();
            AddAccess(access, id, before, document.Deleted ? null : readers(document), version);
            write.Push?.Principals.UnionWith(access.Select(a => a.Principal));
            Stage(write.Db, write.Feed, write.Access, access);
        }
    }

    // ------------------------------------------------------------------------------------------------------ direct reads

    /// <inheritdoc />
    public async Task<BsyncStoredDocument<TDocument>?> GetAsync(BsyncCallContext context, string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(id);
        Scope(context);
        var rules = _options.Rules;
        var principal = rules is null ? _principalKey?.Invoke(context) : null;
        if (rules is null && _principalKey is not null && !BsyncIds.IsValid(principal))
        {
            return null;
        }

        await using var db = NewContext();
        if (await ReadFeedAsync(db, context.Scope, cancellationToken).ConfigureAwait(false) is not { } feed)
        {
            return null;
        }

        var key = OrdinalKey(id);
        var query = db.Set<BsyncDocumentRow>().AsNoTracking().Where(d => d.FeedId == feed.Id && d.IdKey == key);
        if (rules is null && _principalKey is not null)
        {
            var principalKey = OrdinalKey(principal!);
            query = query.Where(d => db.Set<BsyncDocumentAccessRow>().Any(a => a.FeedId == d.FeedId && a.IdKey == d.IdKey && a.PrincipalKey == principalKey && a.Granted));
        }

        var row = await query.Select(d => new { d.Version, d.Document }).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        if (rules is not null)
        {
            var buckets = await db.Set<BsyncDocumentAccessRow>().AsNoTracking()
                .Where(a => a.FeedId == feed.Id && a.IdKey == key && a.Granted)
                .Select(a => a.Principal)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            if (!rules.Admits(context, buckets))
            {
                return null;
            }
        }

        var document = Deserialize(row.Document);
        return _options.CanRead?.Invoke(context, document) ?? true ? new BsyncStoredDocument<TDocument>(document, row.Version) : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncStoredDocument<TDocument>>> ListAsync(BsyncCallContext context, int limit, string? afterId = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        Scope(context);
        var rules = _options.Rules;
        var principal = rules is null ? _principalKey?.Invoke(context) : null;
        if (rules is null && _principalKey is not null && !BsyncIds.IsValid(principal))
        {
            return [];
        }

        await using var db = NewContext();
        if (await ReadFeedAsync(db, context.Scope, cancellationToken).ConfigureAwait(false) is not { } feed)
        {
            return [];
        }

        // C1: with rules or CanRead the page is filtered after reading, so it may be short. It is empty only at the end:
        // a read whose rows were all filtered out reads on from the last row it saw.
        var take = Math.Min(limit, _options.MaxPageSize);
        // id_key holds the id's UTF-16BE bytes, so binary order is ordinal order whatever the collation.
        var after = afterId is null ? null : OrdinalKey(afterId);
        var principalKey = rules is null && _principalKey is not null ? OrdinalKey(principal!) : null;
        var page = new List<BsyncStoredDocument<TDocument>>();
        while (true)
        {
            var query = db.Set<BsyncDocumentRow>().AsNoTracking().Where(d => d.FeedId == feed.Id && !d.Deleted);
            if (after is not null)
            {
                var key = after;
                query = query.Where(d => d.IdKey.CompareTo(key) > 0);
            }

            if (principalKey is not null)
            {
                query = query.Where(d => db.Set<BsyncDocumentAccessRow>().Any(a => a.FeedId == d.FeedId && a.IdKey == d.IdKey && a.PrincipalKey == principalKey && a.Granted));
            }

            var rows = await query.OrderBy(d => d.IdKey).Take(take).Select(d => new { d.Id, d.IdKey, d.Version, d.Document }).ToListAsync(cancellationToken).ConfigureAwait(false);
            Dictionary<string, List<string>>? buckets = null;
            if (rules is not null && rows.Count > 0)
            {
                var keys = rows.Select(r => r.IdKey).ToList();
                buckets = (await db.Set<BsyncDocumentAccessRow>().AsNoTracking()
                        .Where(a => a.FeedId == feed.Id && keys.Contains(a.IdKey) && a.Granted)
                        .Select(a => new { a.Id, a.Principal })
                        .ToListAsync(cancellationToken).ConfigureAwait(false))
                    .GroupBy(a => a.Id, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.Select(a => a.Principal).ToList(), StringComparer.Ordinal);
            }

            foreach (var row in rows)
            {
                if (rules is not null && !rules.Admits(context, buckets!.GetValueOrDefault(row.Id) ?? []))
                {
                    continue;
                }

                var document = Deserialize(row.Document);
                if (_options.CanRead?.Invoke(context, document) ?? true)
                {
                    page.Add(new BsyncStoredDocument<TDocument>(document, row.Version));
                }
            }

            if (page.Count > 0 || rows.Count < take)
            {
                return page;
            }

            after = rows[^1].IdKey;
        }
    }

    // -------------------------------------------------------------------------------------------- retention and epochs

    /// <summary>
    /// Removes tombstones of <paramref name="scope"/> at or below <paramref name="throughVersion"/>, compacts access rows
    /// revoked at or below it and raises its retention horizon (reset reason <c>expired</c> for older checkpoints;
    /// <c>base-expired</c> for edits based on purged documents).
    /// </summary>
    /// <returns>The number of tombstones removed.</returns>
    /// <remarks>
    /// Purges in batches of at most 1,000 rows per table, each in a transaction of its own that holds the feed's lock and
    /// raises the horizon over what it removed, so a large purge delays the feed's pushes by one batch at a time and never
    /// makes a database such as SQL Server lock a whole table.
    /// </remarks>
    public async Task<int> PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default)
    {
        // Tombstones first, in version order: each batch continues after the last version the previous one removed, so
        // the documents kept below it are read once, not once per batch.
        var total = 0;
        long after = 0;
        long through = 0;
        while (true)
        {
            var batch = await InTransactionAsync(null, async db =>
            {
                if (await ReadFeedAsync(db, scope, cancellationToken).ConfigureAwait(false) is null)
                {
                    return ((int Removed, long Last, long Through)?)null;
                }

                var head = await LockFeedAsync(db, scope, cancellationToken).ConfigureAwait(false);
                var upTo = Math.Min(throughVersion, head.Sequence);
                var feed = head.Id;
                var versions = await db.Set<BsyncDocumentRow>().AsNoTracking()
                    .Where(d => d.FeedId == feed && d.Deleted && d.Version > after && d.Version <= upTo)
                    .OrderBy(d => d.Version)
                    .Take(PurgeBatchSize)
                    .Select(d => d.Version)
                    .ToListAsync(cancellationToken).ConfigureAwait(false);
                var last = versions.Count > 0 ? versions[^1] : after;
                var removed = versions.Count == 0 ? 0 : await db.Set<BsyncDocumentRow>()
                    .Where(d => d.FeedId == feed && d.Deleted && d.Version > after && d.Version <= last)
                    .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                await db.Set<BsyncFeedRow>().Where(f => f.FeedId == feed && f.PurgedThrough < upTo).ExecuteUpdateAsync(s => s.SetProperty(f => f.PurgedThrough, upTo), cancellationToken).ConfigureAwait(false);
                return (removed, last, upTo);
            }, cancellationToken).ConfigureAwait(false);
            if (batch is not { } done)
            {
                return total;
            }

            total += done.Removed;
            (after, through) = (done.Last, done.Through);
            if (done.Removed < PurgeBatchSize)
            {
                break;
            }
        }

        // Then, once, rows of purged documents and revocations no checkpoint at or above the new horizon can still need
        // (P5), in key order, each batch continuing after the last row the previous one removed.
        var principal = string.Empty;
        long version = -1;
        while (true)
        {
            var batch = await InTransactionAsync(null, async db =>
            {
                if (await ReadFeedAsync(db, scope, cancellationToken).ConfigureAwait(false) is null)
                {
                    return ((int Removed, string Principal, long Version)?)null;
                }

                var feed = (await LockFeedAsync(db, scope, cancellationToken).ConfigureAwait(false)).Id;
                var compactable = db.Set<BsyncDocumentAccessRow>()
                    .Where(a => a.FeedId == feed && (string.Compare(a.PrincipalKey, principal) > 0 || (a.PrincipalKey == principal && a.Version > version)))
                    .Where(a => (!a.Granted && a.Version <= through) || !db.Set<BsyncDocumentRow>().Any(d => d.FeedId == a.FeedId && d.IdKey == a.IdKey));
                var keys = await compactable.AsNoTracking()
                    .OrderBy(a => a.PrincipalKey).ThenBy(a => a.Version)
                    .Take(PurgeBatchSize)
                    .Select(a => new { a.PrincipalKey, a.Version })
                    .ToListAsync(cancellationToken).ConfigureAwait(false);
                if (keys.Count == 0)
                {
                    return (0, principal, version);
                }

                var (lastPrincipal, lastVersion) = (keys[^1].PrincipalKey, keys[^1].Version);
                var removed = await compactable
                    .Where(a => string.Compare(a.PrincipalKey, lastPrincipal) < 0 || (a.PrincipalKey == lastPrincipal && a.Version <= lastVersion))
                    .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                return (removed, lastPrincipal, lastVersion);
            }, cancellationToken).ConfigureAwait(false);
            if (batch is not { Removed: PurgeBatchSize } done)
            {
                return total;
            }

            (principal, version) = (done.Principal, done.Version);
        }
    }

    /// <summary>Removes receipts of operations of <paramref name="scope"/> accepted at or below <paramref name="throughVersion"/>.</summary>
    /// <remarks>Keep receipts longer than any replica may stay offline; see docs/guide.md#disaster-recovery-and-stuck-replicas.</remarks>
    public async Task<int> PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default)
    {
        await using var db = NewContext();
        if (await ReadFeedAsync(db, scope, cancellationToken).ConfigureAwait(false) is not { } feed)
        {
            return 0;
        }

        const short accepted = (short)BsyncPushOutcomeKind.Accepted;
        return await DeleteInBatchesAsync(db.Set<BsyncReceiptRow>().Where(r => r.FeedId == feed.Id && r.Kind == accepted && r.Version <= throughVersion).OrderBy(r => r.OperationKey), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> PurgeReceiptsOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        await using var db = NewContext();
        var before = cutoff.ToUnixTimeMilliseconds();
        var feeds = await FeedIdsAsync(db, cancellationToken).ConfigureAwait(false);
        var removed = 0;
        foreach (var feed in feeds)
        {
            removed += await DeleteInBatchesAsync(db.Set<BsyncReceiptRow>().Where(r => r.FeedId == feed && r.CreatedAt < before).OrderBy(r => r.OperationKey), cancellationToken).ConfigureAwait(false);
        }

        return removed;
    }

    /// <summary>
    /// Deletes <paramref name="rows"/> in statements of at most <see cref="PurgeBatchSize"/> rows, each committing on its
    /// own, until one removes fewer.
    /// </summary>
    /// <returns>The number of rows removed.</returns>
    private static async Task<int> DeleteInBatchesAsync<TRow>(IOrderedQueryable<TRow> rows, CancellationToken cancellationToken)
    {
        var total = 0;
        while (true)
        {
            var removed = await rows.Take(PurgeBatchSize).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            total += removed;
            if (removed < PurgeBatchSize)
            {
                return total;
            }
        }
    }

    /// <inheritdoc />
    public async Task RecordHeadsAsync(DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        await using var db = NewContext();
        var recordedAt = at.ToUnixTimeMilliseconds();
        var heads = await db.Set<BsyncFeedRow>().AsNoTracking().Where(f => f.CollectionKey == _collectionKey).Select(f => new { f.FeedId, f.Sequence }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var ids = heads.Select(h => h.FeedId).ToList();
        var known = (await db.Set<BsyncHeadSampleRow>().AsNoTracking().Where(h => ids.Contains(h.FeedId) && h.RecordedAt == recordedAt).Select(h => h.FeedId).ToListAsync(cancellationToken).ConfigureAwait(false)).ToHashSet();
        foreach (var head in heads.Where(h => !known.Contains(h.FeedId)))
        {
            db.Add(new BsyncHeadSampleRow { FeedId = head.FeedId, RecordedAt = recordedAt, Version = head.Sequence });
        }

        try
        {
            await SaveAsync(db, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Another instance recorded the same instant: its samples serve as well.
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, long>> GetHeadsAtAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        await using var db = NewContext();
        var at = cutoff.ToUnixTimeMilliseconds();
        var samples = db.Set<BsyncHeadSampleRow>();
        var rows = await db.Set<BsyncFeedRow>().AsNoTracking()
            .Where(f => f.CollectionKey == _collectionKey)
            .Select(f => new
            {
                f.Scope,
                Version = samples.Where(h => h.FeedId == f.FeedId && h.RecordedAt <= at).OrderByDescending(h => h.RecordedAt).Select(h => (long?)h.Version).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var heads = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Version is { } version)
            {
                heads[row.Scope] = version;
            }
        }

        return heads;
    }

    /// <inheritdoc />
    public async Task PruneHeadSamplesAsync(DateTimeOffset before, CancellationToken cancellationToken = default)
    {
        await using var db = NewContext();
        var at = before.ToUnixTimeMilliseconds();
        var ids = await FeedIdsAsync(db, cancellationToken).ConfigureAwait(false);

        // Keep the newest sample at or before the cutoff of each feed: it is still the answer for that cutoff.
        var newest = await db.Set<BsyncHeadSampleRow>().AsNoTracking()
            .Where(h => ids.Contains(h.FeedId) && h.RecordedAt <= at)
            .GroupBy(h => h.FeedId)
            .Select(g => new { FeedId = g.Key, Newest = g.Max(h => h.RecordedAt) })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var feed in newest)
        {
            var keep = Math.Min(feed.Newest, at);
            await DeleteInBatchesAsync(db.Set<BsyncHeadSampleRow>().Where(h => h.FeedId == feed.FeedId && h.RecordedAt < keep).OrderBy(h => h.RecordedAt), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The lease is a row of <c>bs_meta</c> with an expiry (<see cref="BsyncEntityFrameworkSyncAuthorityOptions{TDocument, TContext}.RetentionLeaseDuration"/>),
    /// taken with a compare-and-set, so it works on every provider; a holder that stops without releasing it delays the
    /// next run until it expires.
    /// </remarks>
    public async Task<IAsyncDisposable?> TryAcquireRetentionLeaseAsync(CancellationToken cancellationToken = default)
    {
        var key = $"retention:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(_collection)))[..32]}";
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var mine = string.Create(CultureInfo.InvariantCulture, $"{Guid.NewGuid():N}|{now + (long)_options.RetentionLeaseDuration.TotalMilliseconds}");
        await using var db = NewContext();
        var held = await ReadMetaAsync(db, key, cancellationToken).ConfigureAwait(false);
        if (held is null)
        {
            db.Add(new BsyncMetaRow { Key = key, Value = mine });
            try
            {
                await SaveAsync(db, cancellationToken).ConfigureAwait(false);
                return new RetentionLease(this, key, mine);
            }
            catch (DbUpdateException)
            {
                return null; // another instance took it first
            }
        }

        var separator = held.LastIndexOf('|');
        if (separator > 0 && long.TryParse(held.AsSpan(separator + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expires) && expires > now)
        {
            return null;
        }

        var taken = await db.Set<BsyncMetaRow>().Where(m => m.Key == key && m.Value == held).ExecuteUpdateAsync(s => s.SetProperty(m => m.Value, mine), cancellationToken).ConfigureAwait(false);
        return taken == 1 ? new RetentionLease(this, key, mine) : null;
    }

    /// <summary>
    /// Starts a new epoch after the database was restored from a backup: every checkpoint issued before gets
    /// <c>reset-required</c> (<c>epoch</c>), and every feed continues above <paramref name="versionFloor"/>, which must be at
    /// or above any version the lost history may have issued; feeds created afterwards start above it as well. Affects every
    /// collection in the tables and every instance (they read the epoch with every pull).
    /// </summary>
    public async Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(versionFloor);
        var epoch = NewEpoch();
        await InTransactionAsync(null, async db =>
        {
            await db.Set<BsyncFeedRow>().Where(f => f.Sequence < versionFloor).ExecuteUpdateAsync(s => s.SetProperty(f => f.Sequence, versionFloor), cancellationToken).ConfigureAwait(false);

            // Feeds created later start at the floor too (A2). Kept as the highest floor ever set.
            var floor = await db.Set<BsyncMetaRow>().FirstOrDefaultAsync(m => m.Key == VersionFloorKey, cancellationToken).ConfigureAwait(false);
            if (floor is null)
            {
                db.Add(new BsyncMetaRow { Key = VersionFloorKey, Value = versionFloor.ToString(CultureInfo.InvariantCulture) });
            }
            else if (long.Parse(floor.Value, CultureInfo.InvariantCulture) < versionFloor)
            {
                floor.Value = versionFloor.ToString(CultureInfo.InvariantCulture);
            }

            var current = await db.Set<BsyncMetaRow>().FirstAsync(m => m.Key == EpochKey, cancellationToken).ConfigureAwait(false);
            current.Value = epoch;
            await SaveAsync(db, cancellationToken).ConfigureAwait(false);
            return true;
        }, cancellationToken).ConfigureAwait(false);

        // P6: swapped in one step; there is never a moment without an epoch.
        _epoch = epoch;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, long>> GetFeedHeadsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = NewContext();
        return await HeadsAsync(db, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncFeedState>> GetFeedStatesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = NewContext();
        var feeds = await db.Set<BsyncFeedRow>().AsNoTracking().Where(f => f.CollectionKey == _collectionKey).ToListAsync(cancellationToken).ConfigureAwait(false);
        var ids = feeds.Select(f => f.FeedId).ToList();
        var counts = await db.Set<BsyncReceiptRow>().AsNoTracking()
            .Where(r => ids.Contains(r.FeedId))
            .GroupBy(r => new { r.FeedId, r.Kind })
            .Select(g => new { g.Key.FeedId, g.Key.Kind, Count = g.LongCount() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        long Count(long feed, BsyncPushOutcomeKind kind) => counts.Where(c => c.FeedId == feed && c.Kind == (short)kind).Sum(c => c.Count);
        return [.. feeds
            .OrderBy(f => f.Scope, StringComparer.Ordinal)
            .Select(f => new BsyncFeedState(f.Scope, f.Sequence, f.PurgedThrough, Count(f.FeedId, BsyncPushOutcomeKind.Accepted), Count(f.FeedId, BsyncPushOutcomeKind.Conflict), Count(f.FeedId, BsyncPushOutcomeKind.Rejected)))];
    }

    /// <summary>The highest version issued in <paramref name="scope"/> (diagnostics, restore planning).</summary>
    public async Task<long> GetHighestVersionAsync(string scope, CancellationToken cancellationToken = default)
    {
        await using var db = NewContext();
        return (await ReadFeedAsync(db, scope, cancellationToken).ConfigureAwait(false))?.Sequence ?? 0;
    }

    // ------------------------------------------------------------------------------------------------------------ hints

    /// <inheritdoc />
    /// <remarks>
    /// Raised after this instance commits a write it owns, and, while there are subscribers, when polling the feed heads
    /// (<see cref="BsyncEntityFrameworkSyncAuthorityOptions{TDocument, TContext}.CommitPollInterval"/>) finds commits by
    /// other processes, or a <see cref="BsyncEntityFrameworkSyncAuthorityOptions{TDocument, TContext}.CommitRelay"/> reports
    /// them (those carry no ids, and a commit may be announced twice). After committing a caller's
    /// transaction, or when the host's own message bus reports a commit, call <see cref="NotifyCommitted"/>.
    /// </remarks>
    public event Action<BsyncAuthorityCommit>? Committed
    {
        add
        {
            lock (_pollGate)
            {
                _committed += value;
                if (_committed is not null)
                {
                    // Not announced again: the process that committed told every other one.
                    try
                    {
                        _relayed ??= _options.CommitRelay?.Subscribe(_collection, scope => Raise(new BsyncAuthorityCommit(scope, []) { IsRemote = true }));
                    }
                    catch (Exception error) when (error is not OutOfMemoryException)
                    {
                        // The poll below finds the other processes' commits; the next subscriber tries the relay again.
                        _logger?.LogWarning(error, "The Bsync commit relay failed.");
                    }
                }

                if (_poller is null && _committed is not null && _options.CommitPollInterval > TimeSpan.Zero)
                {
                    _polling = new CancellationTokenSource();
                    _poller = Task.Run(() => PollAsync(_polling.Token));
                }
            }
        }

        remove
        {
            lock (_pollGate)
            {
                _committed -= value;
            }
        }
    }

    /// <summary>
    /// Announces committed changes to <see cref="Committed"/> subscribers: after committing a caller's transaction that
    /// wrote through this authority, or when another process reports a commit (host bridge). A hint only (I13).
    /// </summary>
    /// <remarks>
    /// The commit goes to the <see cref="BsyncEntityFrameworkSyncAuthorityOptions{TDocument, TContext}.CommitRelay"/> too,
    /// with or without <see cref="BsyncAuthorityCommit.Ids"/>, unless it is marked <see cref="BsyncAuthorityCommit.IsRemote"/>:
    /// mark a commit another process reported, which must not be sent on.
    /// </remarks>
    public void NotifyCommitted(BsyncAuthorityCommit commit)
    {
        ArgumentNullException.ThrowIfNull(commit);
        if (commit.IsRemote)
        {
            Raise(commit);
        }
        else
        {
            Announce(commit);
        }
    }

    /// <inheritdoc />
    void IBsyncCommitAnnouncer.AnnounceCommitted(string scope) => Announce(new BsyncAuthorityCommit(scope, []));

    /// <inheritdoc />
    public string? HintPrincipal(BsyncCallContext caller) => _principalKey?.Invoke(caller);

    /// <inheritdoc />
    public IReadOnlyCollection<string>? HintPrincipals(BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription> subscriptions) => _options.Rules?.ResolveHints(caller, subscriptions);

    /// <inheritdoc />
    public bool HintsBypassReadFilter => _options.CanRead is not null && _options.PrincipalKey is null && _options.Rules is null;

    /// <summary>Stops polling and listening for commits by other processes.</summary>
    public async ValueTask DisposeAsync()
    {
        Task? poller;
        lock (_pollGate)
        {
            _polling?.Cancel();
            poller = _poller;
            _relayed?.Dispose();
        }

        if (poller is not null)
        {
            try
            {
                await poller.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        _polling?.Dispose();
    }

    // A commit of this process: its subscribers hear first, then the other processes.
    private void Announce(BsyncAuthorityCommit commit)
    {
        Raise(commit);
        try
        {
            _options.CommitRelay?.Publish(_collection, commit.Scope);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // The write is committed; the other processes' poll finds it.
            _logger?.LogWarning(error, "The Bsync commit relay failed.");
        }
    }

    private void Raise(BsyncAuthorityCommit commit)
    {
        if (_committed is not { } subscribers)
        {
            return;
        }

        foreach (var subscriber in subscribers.GetInvocationList().Cast<Action<BsyncAuthorityCommit>>())
        {
            try
            {
                subscriber(commit);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // A subscriber's failure must not fail a committed write, starve the other subscribers or stop polling.
                _logger?.LogWarning(error, "A Bsync commit subscriber failed.");
            }
        }
    }

    // Compares every feed's head with the previous tick: portable, and its cost follows the number of feeds.
    private async Task PollAsync(CancellationToken stopping)
    {
        IReadOnlyDictionary<string, long>? last = null;
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await using var db = NewContext();
                var heads = await HeadsAsync(db, stopping).ConfigureAwait(false);
                if (last is not null)
                {
                    foreach (var (scope, head) in heads)
                    {
                        if (!last.TryGetValue(scope, out var before) || before != head)
                        {
                            Raise(new BsyncAuthorityCommit(scope, []) { IsRemote = true });
                        }
                    }
                }

                last = heads;
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // Hints are best effort (protocol §8): try again on the next tick; clients reconcile on their own schedule.
                _logger?.LogWarning(error, "Bsync could not poll the feeds of collection {Collection} for commits.", _collection);
            }

            try
            {
                await Task.Delay(_options.CommitPollInterval, stopping).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    // ----------------------------------------------------------------------------------------------------------- helpers

    private TContext NewContext()
    {
        var db = (_options.CreateContext() ?? throw new InvalidOperationException("CreateContext returned no context.")).Tracking();
        if (_options.CommandTimeout is { } timeout)
        {
            db.Database.SetCommandTimeout(timeout);
        }

        return db;
    }

    /// <summary>
    /// Runs <paramref name="work"/> in the caller's transaction, or in an own one that is committed after it. When the answer
    /// to a commit was lost and a retrying strategy runs the work again, <paramref name="settle"/> gets the results of the
    /// attempt that may have committed and of the one after it, and gives the one to return.
    /// </summary>
    private async Task<T> InTransactionAsync<T>(DbTransaction? caller, Func<TContext, Task<T>> work, CancellationToken cancellationToken, Func<T, T, T>? settle = null)
    {
        if (caller is not null)
        {
            var connection = caller.Connection ?? throw new ArgumentException("The transaction has already completed.", nameof(caller));
            if (ReadsSnapshot(caller))
            {
                throw new ArgumentException($"{caller.IsolationLevel} transactions of this database read a snapshot and are not supported; use READ COMMITTED.", nameof(caller));
            }

            var db = (_options.CreateContext() ?? throw new InvalidOperationException("CreateContext returned no context.")).Tracking();
            await using (db.ConfigureAwait(false))
            {
                // A context of the factory is moved to the caller's connection and moved back before it is disposed (a
                // pooled context keeps its connection for the next lease).
                var moved = !ReferenceEquals(db.Database.GetDbConnection(), connection);
                if (moved)
                {
                    db.Database.SetDbConnection(connection, contextOwnsConnection: false);
                }

                try
                {
                    await db.Database.UseTransactionAsync(caller, cancellationToken).ConfigureAwait(false);

                    // The transaction is the caller's to retry: a retrying strategy of this context would refuse it.
                    return await new BsyncEnlistedExecutionStrategy(db).ExecuteAsync(_ => UnwrappedAsync(work, db), cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    await db.Database.UseTransactionAsync(null, CancellationToken.None).ConfigureAwait(false);
                    if (moved)
                    {
                        var relational = RelationalOptionsExtension.Extract(db.GetService<IDbContextOptions>());
                        if (relational.Connection is { } original)
                        {
                            db.Database.SetDbConnection(original, relational.IsConnectionOwned);
                        }
                        else
                        {
                            // The context creates its connection from the string again, and owns it as before the
                            // move: one it does not own is never closed when the context is disposed or returned to its
                            // pool, so a pooled context would keep a connection open for good.
                            db.Database.SetDbConnection(null, contextOwnsConnection: true);
                            db.Database.SetConnectionString(relational.ConnectionString);
                        }
                    }
                }
            }
        }

        try
        {
            // A retrying strategy uses the context it was created from when it runs, so that context lives until it ends. The
            // first attempt runs on it too: a second context would take a second connection from the pool for every write
            // when the factory opens them. A retry gets a new one, prepared by the factory as the first was.
            await using var owner = NewContext();
            var attempts = 0;
            (bool Lost, T Result) commit = default;
            return await owner.Database.CreateExecutionStrategy().ExecuteAsync(
                async ct =>
                {
                    if (attempts++ == 0)
                    {
                        return await AttemptAsync(owner, ct).ConfigureAwait(false);
                    }

                    await owner.Database.CloseConnectionAsync().ConfigureAwait(false);
                    await using var db = NewContext();
                    return await AttemptAsync(db, ct).ConfigureAwait(false);
                },
                cancellationToken).ConfigureAwait(false);

            async Task<T> AttemptAsync(TContext db, CancellationToken ct)
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
                var result = await UnwrappedAsync(work, db).ConfigureAwait(false);
                if (commit.Lost && settle is not null)
                {
                    result = settle(commit.Result, result);
                }

                commit = (true, result);
                await transaction.CommitAsync(ct).ConfigureAwait(false);
                return result;
            }
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsTransient(error))
        {
            // Nothing was committed; the client resends the same operations.
            throw Unavailable(error);
        }
    }

    /// <summary>
    /// Runs <paramref name="work"/>, taking a transient error out of the <see cref="InvalidOperationException"/> that EF
    /// Core's SQL Server provider wraps it in for a context without a retrying strategy (a write handler's, say): the
    /// strategy around the transaction would not recognize it there.
    /// </summary>
    private static async Task<T> UnwrappedAsync<T>(Func<TContext, Task<T>> work, TContext db)
    {
        try
        {
            return await work(db).ConfigureAwait(false);
        }
        catch (InvalidOperationException error) when (error.InnerException is DbException or DbUpdateException or TimeoutException && IsTransient(error))
        {
            ExceptionDispatchInfo.Throw(error.InnerException);
            throw;
        }
    }

    /// <summary>
    /// Whether <paramref name="transaction"/> reads a snapshot taken before the feed lock instead of the latest commits, as
    /// the authority's reads after the lock need (READ COMMITTED does): SNAPSHOT anywhere, REPEATABLE READ and SERIALIZABLE
    /// on PostgreSQL, REPEATABLE READ on MySQL. On PostgreSQL the feed lock would then fail once another write committed;
    /// on MySQL the reads would silently miss that write. The provider is told by the transaction's type, as the package
    /// references none.
    /// </summary>
    private static bool ReadsSnapshot(DbTransaction transaction)
    {
        var provider = transaction.GetType().FullName ?? string.Empty;
        return transaction.IsolationLevel switch
        {
            IsolationLevel.Snapshot => true,
            IsolationLevel.RepeatableRead => provider.StartsWith("Npgsql.", StringComparison.Ordinal) || provider.StartsWith("MySql", StringComparison.Ordinal),
            IsolationLevel.Serializable => provider.StartsWith("Npgsql.", StringComparison.Ordinal),
            _ => false,
        };
    }

    internal static bool IsTransient(Exception error) =>
        error is RetryLimitExceededException || BsyncOperationFailures.IsTransient(error, IsTransientDatabaseError);

    /// <summary>Whether an operation's failure is lasting, so it rejects the operation (A3).</summary>
    private static bool IsDeterministic(Exception error) => BsyncOperationFailures.IsDeterministic(error, IsTransient);

    // Microsoft.Data.Sqlite does not mark SQLITE_BUSY (5) and SQLITE_LOCKED (6) as transient, SqlClient no error, and Npgsql
    // not a statement cut off by the server's statement_timeout (57014).
    private static bool IsTransientDatabaseError(DbException error) => error.IsTransient || error.SqlState == "57014"
        || HasProviderError(error, static code => code is 5 or 6, BsyncOperationFailures.IsTransientSqlServerError);

    private static bool IsConstraintViolation(Exception error) =>
        BsyncOperationFailures.IsConstraintViolation(error)
        || (error is DbException database && !IsTransient(error) && HasProviderError(database, static code => code == 19, BsyncOperationFailures.IsSqlServerConstraintError));

    // The package references neither provider, so their own error codes (DbException.ErrorCode is only the HRESULT) are read
    // by name. A SqlException lists every error of its batch, and any of them may tell what happened.
    private static bool HasProviderError(DbException error, Func<int, bool> sqlite, Func<int, bool> sqlServer) => error.GetType().FullName switch
    {
        "Microsoft.Data.Sqlite.SqliteException" => Read(error, "SqliteErrorCode") is int code && sqlite(code),
        "Microsoft.Data.SqlClient.SqlException" => Read(error, "Errors") is System.Collections.IEnumerable errors
            && errors.Cast<object>().Any(e => Read(e, "Class") is byte severity && severity >= BsyncOperationFailures.MinSqlServerErrorClass && Read(e, "Number") is int number && sqlServer(number)),
        _ => false,
    };

    private static object? Read(object error, string property) => error.GetType().GetProperty(property)?.GetValue(error);

    private static BsyncTransportException Unavailable(Exception error) =>
        new(BsyncErrorCodes.Unavailable, "The database is temporarily unavailable.", isTransient: true, retryAfter: TimeSpan.FromSeconds(1), innerException: error);

    /// <summary>
    /// Takes the feed's write lock in the current transaction (creating the feed on its first write) and returns its head.
    /// The lock is an update of the feed row, which every relational database holds until the transaction ends.
    /// </summary>
    private async Task<FeedHead> LockFeedAsync(TContext db, string scope, CancellationToken cancellationToken)
    {
        var collectionKey = _collectionKey;
        var scopeKey = OrdinalKey(scope);
        for (var attempt = 0; ; attempt++)
        {
            var locked = await db.Set<BsyncFeedRow>()
                .Where(f => f.CollectionKey == collectionKey && f.ScopeKey == scopeKey)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.Sequence, f => f.Sequence), cancellationToken).ConfigureAwait(false);
            if (locked > 0)
            {
                return await ReadFeedAsync(db, scope, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("The locked feed row was not found.");
            }

            if (attempt > 0)
            {
                throw new InvalidOperationException($"The feed of scope '{scope}' could not be created.");
            }

            await CreateFeedAsync(db, scope, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Creates a scope's feed on first write. A new feed starts at the version floor of the last new epoch (A2), so a feed
    /// that did not exist in a restored backup never reissues versions the lost history may have issued. A concurrent
    /// creation fails on the unique (collection, scope_key) index; a savepoint keeps the transaction usable and the lock is
    /// then taken on the other writer's row.
    /// </summary>
    private async Task CreateFeedAsync(TContext db, string scope, CancellationToken cancellationToken)
    {
        var floor = await ReadMetaAsync(db, VersionFloorKey, cancellationToken).ConfigureAwait(false) is { } value ? long.Parse(value, CultureInfo.InvariantCulture) : 0;
        var transaction = db.Database.CurrentTransaction!;
        var savepoint = transaction.SupportsSavepoints;
        if (savepoint)
        {
            await transaction.CreateSavepointAsync(FeedSavepoint, cancellationToken).ConfigureAwait(false);
        }

        var row = new BsyncFeedRow { Collection = _collection, CollectionKey = _collectionKey, Scope = scope, ScopeKey = OrdinalKey(scope), Sequence = floor, PurgedThrough = 0 };
        db.Add(row);
        try
        {
            await SaveAsync(db, cancellationToken).ConfigureAwait(false);
            if (savepoint)
            {
                await transaction.ReleaseSavepointAsync(FeedSavepoint, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (DbUpdateException failure) when (!IsTransient(failure))
        {
            if (savepoint)
            {
                await transaction.RollbackToSavepointAsync(FeedSavepoint, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            db.Entry(row).State = EntityState.Detached;
        }
    }

    private async Task<FeedHead?> ReadFeedAsync(TContext db, string scope, CancellationToken cancellationToken)
    {
        var collectionKey = _collectionKey;
        var scopeKey = OrdinalKey(scope);
        var row = await db.Set<BsyncFeedRow>().AsNoTracking()
            .Where(f => f.CollectionKey == collectionKey && f.ScopeKey == scopeKey)
            .Select(f => new { f.FeedId, f.Sequence, f.PurgedThrough })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row is null ? null : new FeedHead(row.FeedId, row.Sequence, row.PurgedThrough);
    }

    private Task<List<long>> FeedIdsAsync(TContext db, CancellationToken cancellationToken)
    {
        var collectionKey = _collectionKey;
        return db.Set<BsyncFeedRow>().AsNoTracking().Where(f => f.CollectionKey == collectionKey).Select(f => f.FeedId).ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyDictionary<string, long>> HeadsAsync(TContext db, CancellationToken cancellationToken)
    {
        var collectionKey = _collectionKey;
        var rows = await db.Set<BsyncFeedRow>().AsNoTracking().Where(f => f.CollectionKey == collectionKey).Select(f => new { f.Scope, f.Sequence }).ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.ToDictionary(r => r.Scope, r => r.Sequence, StringComparer.Ordinal);
    }

    private static Task<string?> ReadMetaAsync(TContext db, string key, CancellationToken cancellationToken) =>
        db.Set<BsyncMetaRow>().AsNoTracking().Where(m => m.Key == key).Select(m => m.Value).FirstOrDefaultAsync(cancellationToken);

    private static async Task SaveAsync(TContext db, CancellationToken cancellationToken)
    {
        // The authority's own rows are never application changes a BsyncPublishingInterceptor should publish.
        using (BsyncPublishingInterceptor.Suppress())
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // The scope_key, id_key and principal_key value of an identifier: its UTF-16BE bytes, compared ordinally whatever the
    // database's collation (see BitBsyncServerEntityFrameworkCore).
    private static string OrdinalKey(string id) => Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(id));

    private static void Scope(BsyncCallContext context)
    {
        if (!BsyncIds.IsValid(context.Scope))
        {
            throw new BsyncTransportException(BsyncErrorCodes.Forbidden, "No valid scope for the caller.", isTransient: false);
        }
    }

    /// <summary>Never reveals a document the caller may not read; see <c>BsyncPushRequest.Features</c> for A4.</summary>
    private BsyncPushOutcome<TDocument> Visible(BsyncCallContext context, bool acceptsHidden, BsyncPushOutcome<TDocument> outcome) =>
        outcome.Document is { } document
        && ((_options.CanRead is { } canRead && !canRead(context, document))
            || (_options.Rules is { } rules
                ? !rules.Admits(context, rules.BucketsOf(document))
                : _principalKey is { } principalKey && (principalKey(context) is not { } key || !_readers!(document).Contains(key, StringComparer.Ordinal))))
            ? acceptsHidden && outcome.Kind == BsyncPushOutcomeKind.Accepted
                ? outcome with { Document = null } // A4: committed, but no longer readable by this caller
                : BsyncPushOutcome<TDocument>.Rejected(outcome.OperationId, BsyncPushErrorCodes.Forbidden) with { IsDuplicate = outcome.IsDuplicate }
            : outcome;

    private string Serialize(TDocument document) => JsonSerializer.Serialize(document, _options.DocumentType);

    private string? TrySerialize(TDocument document)
    {
        try
        {
            return Serialize(document);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private TDocument Deserialize(string json) =>
        JsonSerializer.Deserialize(json, _options.DocumentType) ?? throw new InvalidOperationException("A stored document deserialized to null.");

    // A receipt stored before fingerprints hashed the canonical JSON of the received document (BsyncOperationFingerprint)
    // holds a digest over this authority's own serialization; it is compared that way until it expires.
    private static bool Matches(string stored, Slot slot) =>
        BsyncOperationFingerprint.IsCurrent(stored)
            ? string.Equals(stored, slot.Fingerprint, StringComparison.Ordinal)
            : string.Equals(stored.TrimEnd(), LegacyFingerprint(slot.Operation, slot.Json), StringComparison.Ordinal);

    private static string LegacyFingerprint(BsyncPushOperation<TDocument> operation, string json)
    {
        var canonical = string.Create(CultureInfo.InvariantCulture, $"{operation.DocumentId.Length}:{operation.DocumentId}|{operation.BaseVersion}|{operation.Group}|{operation.GroupSize}|{json}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private BsyncCheckpoint FormatCheckpoint(BsyncCallContext context, BsyncFeedPosition position) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{Epoch}~{ScopeHash(context)}:{position.Format()}"));

    // A checkpoint names a position in one feed: bind the collection, the scope and what the caller may see, so a checkpoint
    // from another feed of the same database is never resumed. With membership the principal (with rules, the bucket) is
    // bound too. Each part is length-prefixed, so different parts never encode to the same text.
    private string ScopeHash(BsyncCallContext context)
    {
        var fingerprint = _options.ScopeFingerprint?.Invoke(context) ?? string.Empty;
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $"{_collection.Length}:{_collection}|{context.Scope.Length}:{context.Scope}|{fingerprint.Length}:{fingerprint}");
        if (_principalKey is { } principalKey)
        {
            var key = principalKey(context) ?? string.Empty;
            text += string.Create(CultureInfo.InvariantCulture, $"|{key.Length}:{key}");
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
    }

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

        if (scopeSeparator <= 0 || !value.AsSpan(0, scopeSeparator).SequenceEqual(Epoch))
        {
            throw new BsyncResetRequiredException("The checkpoint was issued by a different server epoch.", BsyncResetReasons.Epoch);
        }

        if (!value.AsSpan(scopeSeparator + 1, separator - scopeSeparator - 1).SequenceEqual(ScopeHash(context)))
        {
            throw new BsyncResetRequiredException("What this caller may see has changed since the checkpoint was issued.", BsyncResetReasons.ScopeChanged);
        }

        return position;
    }

    private sealed record FeedHead(long Id, long Sequence, long PurgedThrough);

    private sealed class Slot(BsyncPushOperation<TDocument> operation, string json, string fingerprint)
    {
        public BsyncPushOperation<TDocument> Operation { get; } = operation;

        public string Json { get; } = json;

        public string Fingerprint { get; } = fingerprint;

        /// <summary>The document JSON a receipt keeps: a conflict's current state, or a handler's canonical document.</summary>
        public string? OutcomeJson { get; set; }
    }

    private sealed record PendingDocument(string Id, long Version, bool Deleted, string Json);

    private sealed record PendingAccess(string Id, string Principal, long Version, bool Granted);

    private sealed class FeedState(FeedHead head)
    {
        public FeedHead Head { get; } = head;

        public Dictionary<string, BsyncReceiptRow> Receipts { get; } = new(StringComparer.Ordinal);

        /// <summary>The tracked rows of the request's documents.</summary>
        public Dictionary<string, BsyncDocumentRow> Documents { get; } = new(StringComparer.Ordinal);

        /// <summary>The tracked access rows of the request's documents, by document and principal.</summary>
        public Dictionary<string, Dictionary<string, BsyncDocumentAccessRow>> Access { get; } = new(StringComparer.Ordinal);

        /// <summary>The push's operations whose write handler ended an earlier transaction of it: they are not handled again.</summary>
        public IReadOnlyDictionary<string, BsyncTransactionEndedException<TDocument>>? Ended { get; set; }
    }

    /// <summary>Rows decided so far, written together at the end; a failed dependency group truncates them.</summary>
    private sealed class WriteBatch(long sequence)
    {
        public long StartSequence { get; } = sequence;

        public long Sequence { get; private set; } = sequence;

        public List<PendingDocument> Documents { get; } = [];

        public List<PendingAccess> Access { get; } = [];

        public List<BsyncReceiptRow> Receipts { get; } = [];

        public long NextVersion() => ++Sequence;

        public (int Documents, int Access, int Receipts, long Sequence) Mark() => (Documents.Count, Access.Count, Receipts.Count, Sequence);

        public void Reset((int Documents, int Access, int Receipts, long Sequence) mark)
        {
            Documents.RemoveRange(mark.Documents, Documents.Count - mark.Documents);
            Access.RemoveRange(mark.Access, Access.Count - mark.Access);
            Receipts.RemoveRange(mark.Receipts, Receipts.Count - mark.Receipts);
            Sequence = mark.Sequence;
        }
    }

    /// <summary>
    /// One scope of a publisher call: its tracked rows and the versions it issues, or, for a write handler publishing into
    /// its own push's feed, that <paramref name="push"/> issues.
    /// </summary>
    private sealed class PublishScope(TContext db, long feed, long sequence, ActivePush? push = null)
    {
        public TContext Db { get; } = db;

        public long Feed { get; } = feed;

        public long Sequence { get; set; } = sequence;

        public ActivePush? Push { get; } = push;

        public long NextVersion() => Push is { } shared ? shared.NextVersion() : ++Sequence;

        public Dictionary<string, BsyncDocumentRow?> Documents { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, Dictionary<string, BsyncDocumentAccessRow>> Access { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>
    /// A push deciding its operations, set while it may run its write handler. A publisher call of the handler in the same
    /// transaction and feed takes its versions from the push's batch instead of the stored sequence, which the push writes
    /// only once it has decided every operation (otherwise both would issue the same versions). It must not write a document
    /// of the push itself: the push decides those from the state it loaded, and would overwrite the publisher's version.
    /// The principals whose access it changed join the push's commit hint.
    /// </summary>
    private sealed class ActivePush(object owner, DbTransaction transaction, string scope, long feed, Func<long> nextVersion, HashSet<string> documents)
    {
        public object Owner { get; } = owner;

        public DbTransaction Transaction { get; } = transaction;

        public string Scope { get; } = scope;

        public long Feed { get; } = feed;

        public Func<long> NextVersion { get; } = nextVersion;

        public HashSet<string> Principals { get; } = new(StringComparer.Ordinal);

        public void Refuse(string id)
        {
            if (documents.Contains(id))
            {
                throw new InvalidOperationException($"A write handler cannot publish the document '{id}', which the push it handles writes itself; return it from the handler instead.");
            }
        }
    }

    private sealed class RetentionLease(BsyncEntityFrameworkSyncAuthority<TDocument, TContext> owner, string key, string value) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await using var db = owner.NewContext();
            await db.Set<BsyncMetaRow>().Where(m => m.Key == key && m.Value == value).ExecuteDeleteAsync().ConfigureAwait(false);
        }
    }
}
