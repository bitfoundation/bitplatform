using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Bit.Bsync;

/// <summary>
/// A durable authority on PostgreSQL (ADR-005, ADR-009). Each (collection, scope) has its own feed, versions and
/// receipts, so one instance serves every tenant; the caller's <see cref="BsyncCallContext.Scope"/> selects the feed.
/// </summary>
/// <remarks>
/// <para>
/// <b>Committed-prefix feed.</b> A push runs in one transaction that first locks its feed row
/// (<c>SELECT … FOR UPDATE</c>) and assigns versions from it. Another writer of the same feed waits for the lock, so
/// versions become visible in the order they are assigned: a pull can never see version <c>n + 1</c> while <c>n</c> is
/// uncommitted, and no checkpoint can skip a change that commits later. Writers of different scopes do not wait for
/// each other. Any number of server processes may share the database.
/// </para>
/// <para>
/// <b>Set-based push (P1).</b> A push locks the feed and loads every receipt, document and access row it needs in one
/// round trip, decides in memory, and writes every row in a second round trip, so the lock is held for a fixed number
/// of round trips whatever the number of operations (plus two per operation when a write handler is configured).
/// </para>
/// <para>
/// <b>Atomicity.</b> Each push request commits all of its outcomes and receipts together, or none (a failed
/// transaction is reported to the client as <c>unavailable</c> and retried with the same operation ids).
/// </para>
/// <para>
/// <b>Restores.</b> After restoring the database from a backup, call <see cref="BeginNewEpochAsync"/> with a version
/// floor at or above anything the lost history may have issued; replicas then reset (docs/guide.md#disaster-recovery-and-stuck-replicas).
/// </para>
/// <para>
/// <b>Hints.</b> Commits are announced with <c>NOTIFY</c> after they commit (coalesced over a few milliseconds, so the
/// notification queue never serializes commits); every instance that has subscribers to <see cref="Committed"/>
/// listens, so a commit on one server process reaches clients connected to another. A write in a caller's transaction
/// notifies when that transaction commits, this instance included.
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncPostgreSqlSyncAuthority<TDocument> : IBsyncAuthority<TDocument>, IBsyncDocumentReader<TDocument>, IBsyncCommitNotifier, IBsyncPublisher<TDocument>, IBsyncRetentionTarget, IBsyncRetentionState, IBsyncAdministration, IAsyncDisposable
    where TDocument : class, IBsyncEntity
{
    /// <summary>The <c>NOTIFY</c> channel used for commit hints.</summary>
    public const string Channel = "bsync_commits";

    // Commits are announced after this delay, so a burst of commits in one scope costs one NOTIFY.
    private static readonly TimeSpan NotifyDelay = TimeSpan.FromMilliseconds(20);

    // The push whose write handler may be running on this flow (see ActivePush).
    private static readonly AsyncLocal<ActivePush?> CurrentPush = new();

    // Session-level advisory lock that elects one retention runner per collection and database (P4): the first key names
    // Bsync retention, the second the collection.
    private const int RetentionLock = 0x42537274; // "BSrt"

    // The most rows a retention statement deletes from one table: each batch commits on its own, so a large purge never
    // holds a feed's lock, or keeps a long transaction open, for its whole length.
    private const int PurgeBatchSize = 1000;

    private readonly BsyncPostgreSqlSyncAuthorityOptions<TDocument> _options;
    private readonly NpgsqlDataSource _source;
    private readonly Func<TDocument, IEnumerable<string>>? _readers;
    private readonly Func<BsyncCallContext, string?>? _principalKey;
    private readonly IBsyncPhysicalClock _physical;
    private readonly BsyncHybridLogicalClock _publisherClock;
    private readonly ILogger? _logger;
    private readonly string _instance = Guid.NewGuid().ToString("N");
    private readonly object _listenGate = new();
    private readonly object _notifyGate = new();
    private Action<BsyncAuthorityCommit>? _committed;
    private CancellationTokenSource? _listening;
    private Task? _listener;
    private HashSet<string>? _pendingNotify;
    private Task _notifying = Task.CompletedTask;
    private volatile string _epoch = string.Empty;

    private BsyncPostgreSqlSyncAuthority(BsyncPostgreSqlSyncAuthorityOptions<TDocument> options)
    {
        _options = options;
        _readers = options.Readers ?? (options.Rules is { } rules ? rules.BucketsOf : null);
        _principalKey = options.PrincipalKey ?? (options.Rules is not null ? static caller => caller.Bucket : null);
        _source = options.DataSource;
        _physical = options.PhysicalClock ?? BsyncSystemPhysicalClock.Instance;
        _publisherClock = new BsyncHybridLogicalClock("server", _physical);
        _logger = options.Logger;
    }

    /// <summary>Creates the authority, creating or upgrading the schema if needed (unless <see cref="BsyncPostgreSqlSyncAuthorityOptions{TDocument}.CreateSchema"/> is false).</summary>
    /// <exception cref="BsyncPostgreSqlSchemaException">The database uses a newer schema, or, without schema creation, a missing or older one.</exception>
    public static async Task<BsyncPostgreSqlSyncAuthority<TDocument>> CreateAsync(BsyncPostgreSqlSyncAuthorityOptions<TDocument> options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.DataSource);
        ArgumentNullException.ThrowIfNull(options.DocumentType);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxOperationsPerPush, 1, nameof(options.MaxOperationsPerPush));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxPageSize, 1, nameof(options.MaxPageSize));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxDocumentBytes, 1, nameof(options.MaxDocumentBytes));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxPageBytes, 1, nameof(options.MaxPageBytes));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxClockSkew, TimeSpan.Zero, nameof(options.MaxClockSkew));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.LockTimeout, TimeSpan.Zero, nameof(options.LockTimeout));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.StatementTimeout, TimeSpan.Zero, nameof(options.StatementTimeout));
        if (!BsyncIds.IsValid(options.Collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(options));
        }

        if ((options.Readers is null) != (options.PrincipalKey is null))
        {
            throw new ArgumentException("Readers and PrincipalKey are set together.", nameof(options));
        }

        if (options.NotifyChannel is not { Length: > 0 and <= 63 } channel
            || !(char.IsAsciiLetterLower(channel[0]) || channel[0] == '_')
            || !channel.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_'))
        {
            throw new ArgumentException("NotifyChannel uses 1..63 lower-case letters, digits and underscores, and starts with a letter or underscore.", nameof(options));
        }

        if (options.Rules is not null && options.Readers is not null)
        {
            throw new ArgumentException("Set either Rules or Readers and PrincipalKey.", nameof(options));
        }

        var authority = new BsyncPostgreSqlSyncAuthority<TDocument>(options);
        authority._epoch = options.CreateSchema
            ? await BsyncPostgreSqlSchema.EnsureAsync(options.DataSource, cancellationToken).ConfigureAwait(false)
            : await BsyncPostgreSqlSchema.VerifyAsync(options.DataSource, cancellationToken).ConfigureAwait(false);
        return authority;
    }

    /// <inheritdoc />
    public BsyncAuthorityLimits Limits => new(_options.MaxOperationsPerPush, _options.MaxPageSize);

    /// <summary>Identifies the database's feed history (changes with <see cref="BeginNewEpochAsync"/>).</summary>
    public string Epoch => _epoch;

    // ------------------------------------------------------------------------------------------------------------ pull

    /// <inheritdoc />
    public async Task<BsyncPullResult<TDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default)
    {
        // C1: a rules pull reads one subscription's bucket; its checkpoint is bound to that bucket.
        HashSet<string>? others = null;
        if (_options.Rules is { } rules)
        {
            (var bucket, others) = rules.ResolvePull(context, request);
            context = context with { Bucket = bucket };
        }

        ArgumentNullException.ThrowIfNull(context);
        Scope(context);
        if (request.BatchSize < 1)
        {
            throw new BsyncProtocolException("The pull limit must be at least 1.");
        }

        try
        {
            return await PullCoreAsync(context, request, others, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsTransient(error))
        {
            throw Unavailable(error);
        }
    }

    private async Task<BsyncPullResult<TDocument>> PullCoreAsync(BsyncCallContext context, BsyncPullRequest request, HashSet<string>? others, CancellationToken cancellationToken)
    {
        var limit = Math.Min(request.BatchSize, _options.MaxPageSize);

        // One connection and one snapshot (P6): the epoch, the feed and its documents are read consistently.
        await using var connection = await _source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
        long? feed = null;
        long purgedThrough = 0;
        long sequence = 0;
        await using (var head = new NpgsqlCommand(
            "SELECT m.value, f.feed_id, f.purged_through, f.sequence FROM bs_meta m LEFT JOIN bs_feeds f ON f.collection = $1 AND f.scope = $2 WHERE m.key = 'epoch'",
            connection,
            transaction))
        {
            head.Parameters.Add(new() { Value = _options.Collection });
            head.Parameters.Add(new() { Value = context.Scope });
            await using var reader = await head.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                throw new InvalidOperationException("The Bsync schema has no epoch.");
            }

            _epoch = reader.GetString(0);
            if (!reader.IsDBNull(1))
            {
                feed = reader.GetInt64(1);
                purgedThrough = reader.GetInt64(2);
                sequence = reader.GetInt64(3);
            }
        }

        var requested = ParseCheckpoint(context, request.Since);
        requested.CheckHorizon(purgedThrough);
        var from = BsyncFeedPosition.Begin(request.Since, requested, request.Leaving && others is not null, purgedThrough, _principalKey is null ? 0 : sequence);
        if (_principalKey is { } principalKey)
        {
            var membership = await PullMembershipAsync(connection, transaction, feed, context, request, principalKey(context), from, limit, purgedThrough, others, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            BsyncAuthorityMetrics.RecordVersionsBehind("postgresql", sequence, membership.HasMore ? from.Version : sequence);
            return membership;
        }

        var since = from.Version;

        var window = new List<(long Version, string Json)>();
        var hasMore = false;
        if (feed is { } feedId)
        {
            await using var command = new NpgsqlCommand(
                "SELECT version, document FROM bs_documents WHERE feed_id = $1 AND version > $2 ORDER BY version LIMIT $3",
                connection,
                transaction);
            command.Parameters.Add(new() { Value = feedId });
            command.Parameters.Add(new() { Value = since });
            command.Parameters.Add(new() { Value = limit + 1 });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            var bytes = 0L;
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (window.Count == limit)
                {
                    hasMore = true;
                    break;
                }

                var json = reader.GetString(1);
                bytes += Encoding.UTF8.GetByteCount(json);
                if (window.Count > 0 && bytes > _options.MaxPageBytes)
                {
                    // P2: the page is full by size; the rest follows in the next page.
                    hasMore = true;
                    break;
                }

                window.Add((reader.GetInt64(0), json));
            }
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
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
        BsyncAuthorityMetrics.RecordVersionsBehind("postgresql", sequence, position.Version);
        return new BsyncPullResult<TDocument>(page, FormatCheckpoint(context, position), hasMore) { Features = [BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention], Limits = new BsyncLimits(_options.MaxOperationsPerPush, _options.MaxPageSize), ServerTime = _physical.NowMilliseconds(), RetentionHorizon = purgedThrough };
    }

    /// <summary>
    /// ADR-015: reads the caller's access rows in version order (full pages; cost follows what the caller can see). Revoked
    /// rows become removals for replicas that asked for them; others must resnapshot (<c>scope-changed</c>).
    /// </summary>
    private async Task<BsyncPullResult<TDocument>> PullMembershipAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, long? feed, BsyncCallContext context, BsyncPullRequest request, string? key, BsyncFeedPosition from, int limit, long purgedThrough, HashSet<string>? others, CancellationToken cancellationToken)
    {
        // C1: a document still held by another subscription of the replica is not removed; leaving a subscription
        // evicts what only it held.
        var leaving = from.Leaving;
        var since = from.Version;
        var raw = new List<(long Version, bool Granted, string Id, long? DocumentVersion, string? Json, bool Elsewhere)>();
        var hasMore = false;
        if (feed is { } feedId && key is not null && BsyncIds.IsValid(key))
        {
            await using var command = new NpgsqlCommand(
                """
                SELECT a.version, a.granted, a.id, d.version, CASE WHEN $6 THEN NULL ELSE d.document END,
                       cardinality($5::text[]) > 0 AND EXISTS (SELECT 1 FROM bs_document_access o WHERE o.feed_id = a.feed_id AND o.id = a.id AND o.granted AND o.principal_key = ANY($5::text[]))
                FROM bs_document_access a
                LEFT JOIN bs_documents d ON a.granted AND d.feed_id = a.feed_id AND d.id = a.id
                WHERE a.feed_id = $1 AND a.principal_key = $2 AND a.version > $3
                ORDER BY a.version
                LIMIT $4
                """,
                connection,
                transaction);
            command.Parameters.Add(new() { Value = feedId });
            command.Parameters.Add(new() { Value = key });
            command.Parameters.Add(new() { Value = since });
            command.Parameters.Add(new() { Value = limit + 1 });
            command.Parameters.Add(new() { Value = others?.ToArray() ?? [], NpgsqlDbType = NpgsqlDbType.Array | NpgsqlDbType.Text });
            command.Parameters.Add(new() { Value = leaving });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            var bytes = 0L;
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (raw.Count == limit)
                {
                    hasMore = true;
                    break;
                }

                var json = reader.IsDBNull(4) ? null : reader.GetString(4);
                bytes += json is null ? 0 : Encoding.UTF8.GetByteCount(json);
                if (raw.Count > 0 && bytes > _options.MaxPageBytes)
                {
                    hasMore = true;
                    break;
                }

                raw.Add((reader.GetInt64(0), reader.GetBoolean(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetInt64(3), json, reader.GetBoolean(5)));
            }
        }

        var acceptsRemovals = request.Features?.Contains(BsyncFeatures.Removals, StringComparer.Ordinal) == true;
        var changes = new List<BsyncRemoteChange<TDocument>>();
        var removals = new List<string>();
        foreach (var row in raw)
        {
            if (leaving)
            {
                // Revoked rows too: a document that moved out of the subscription while the replica was away may still be
                // on the device, and no later pull of this subscription will remove it.
                if (!row.Elsewhere)
                {
                    removals.Add(row.Id);
                }
            }
            else if (row.Granted && row.Json is not null && Deserialize(row.Json) is var document && (_options.CanRead?.Invoke(context, document) ?? true))
            {
                changes.Add(new BsyncRemoteChange<TDocument>(document, row.DocumentVersion!.Value));
            }
            else if (!row.Granted && from.MayHold(row.Version) && !row.Elsewhere)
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

        if (leaving && !acceptsRemovals)
        {
            throw new BsyncProtocolException("Leaving a subscription needs the removals feature.");
        }

        var position = from.After(raw.Count, raw.Count > 0 ? raw[^1].Version : 0);
        return new BsyncPullResult<TDocument>(changes, FormatCheckpoint(context, position), hasMore)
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

    // ------------------------------------------------------------------------------------------------------------ push

    /// <inheritdoc />
    public Task<BsyncPushResult<TDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default) =>
        PushAsync(context, request, null, cancellationToken);

    /// <summary>
    /// Pushes in the caller's transaction (D8): the outcomes, the feed rows and the application's own changes commit
    /// together when the caller commits. The transaction must be an <see cref="NpgsqlTransaction"/> at READ COMMITTED.
    /// Commit hints are sent when it commits (through <c>NOTIFY</c>, to this instance too). Without a transaction the
    /// authority uses its own.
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
        var outcomes = await InTransactionAsync(
            transaction,
            (connection, active, callerOwned) => PushCoreAsync(connection, active, callerOwned, context, request.Operations, request.AcceptsHidden, touched => principals = touched, cancellationToken),
            cancellationToken).ConfigureAwait(false);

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
    }

    private async Task<List<BsyncPushOutcome<TDocument>>> PushCoreAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        bool callerOwned,
        BsyncCallContext context,
        IReadOnlyList<BsyncPushOperation<TDocument>> operations,
        bool acceptsHidden,
        Action<HashSet<string>?> touched,
        CancellationToken cancellationToken)
    {
        var outcomes = new BsyncPushOutcome<TDocument>[operations.Count];

        // 1. Protocol checks that need no state (protocol §4 step 1), in decision order: independent operations, then
        //    dependency groups. Each document is serialized once (P6).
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

        // 2. One round trip: lock the feed and load every receipt, document and access row the request needs (P1).
        var prepared = slots.Where(s => s is not null).Select(s => s!).ToList();
        var state = await LoadAsync(connection, transaction, callerOwned, context.Scope, prepared, cancellationToken).ConfigureAwait(false);
        var batch = new WriteBatch(state.Sequence);

        // A write handler may publish into this feed in this transaction: the publisher then takes its versions from this
        // batch (ActivePush). Reset when this method returns, also by an exception.
        var push = _options.WriteHandler is null ? null : new ActivePush(this, transaction, context.Scope, state.Feed, batch.NextVersion, inRequest);
        CurrentPush.Value = push;

        // 3. Decide in memory (the write handler, if any, runs here in the transaction).
        foreach (var i in independent)
        {
            if (slots[i] is { } slot)
            {
                outcomes[i] = Visible(context, acceptsHidden, await ApplyAsync(connection, transaction, context, slot, state, batch, cancellationToken).ConfigureAwait(false));
            }
        }

        // Dependency groups (protocol §4.1): all members commit, or none. The members' pending rows are dropped (and a
        // savepoint undoes a write handler's work) when one of them is not accepted; the failed members' decisions are
        // then recorded again.
        foreach (var members in validGroups)
        {
            var mark = batch.Mark();
            if (_options.WriteHandler is not null)
            {
                await transaction.SaveAsync("bs_group", cancellationToken).ConfigureAwait(false);
            }

            var decided = new List<BsyncPushOutcome<TDocument>>(members.Count);
            foreach (var i in members)
            {
                decided.Add(slots[i] is { } slot
                    ? await ApplyAsync(connection, transaction, context, slot, state, batch, cancellationToken).ConfigureAwait(false)
                    : outcomes[i]);
            }

            if (decided.All(o => o.Kind == BsyncPushOutcomeKind.Accepted))
            {
                if (_options.WriteHandler is not null)
                {
                    await transaction.ReleaseAsync("bs_group", cancellationToken).ConfigureAwait(false);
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
                await transaction.RollbackAsync("bs_group", cancellationToken).ConfigureAwait(false);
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

        // 4. One round trip: write every document, access row and receipt, and advance the feed.
        CurrentPush.Value = null;
        await WriteAsync(connection, transaction, callerOwned, state.Feed, context.Scope, batch, cancellationToken).ConfigureAwait(false);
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

    private async Task<FeedState> LoadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, bool callerOwned, string scope, List<Slot> slots, CancellationToken cancellationToken)
    {
        var operationIds = slots.Select(s => s.Operation.OperationId).ToArray();
        var documentIds = slots.Select(s => s.Operation.DocumentId).ToArray();
        await using var batch = new NpgsqlBatch(connection, transaction);
        if (!callerOwned)
        {
            if (_options.LockTimeout > TimeSpan.Zero)
            {
                batch.BatchCommands.Add(new NpgsqlBatchCommand(string.Create(CultureInfo.InvariantCulture, $"SET LOCAL lock_timeout = {(long)_options.LockTimeout.TotalMilliseconds}")));
            }

            if (_options.StatementTimeout > TimeSpan.Zero)
            {
                batch.BatchCommands.Add(new NpgsqlBatchCommand(string.Create(CultureInfo.InvariantCulture, $"SET LOCAL statement_timeout = {(long)_options.StatementTimeout.TotalMilliseconds}")));
            }
        }

        batch.BatchCommands.Add(Batch(CreateFeedSql, _options.Collection, scope));
        batch.BatchCommands.Add(Batch("SELECT feed_id, sequence, purged_through FROM bs_feeds WHERE collection = $1 AND scope = $2 FOR UPDATE", _options.Collection, scope));
        batch.BatchCommands.Add(Batch(
            """
            SELECT r.operation_id, r.fingerprint, r.kind, r.version, r.error_code, r.message, r.document, r.arguments
            FROM bs_receipts r JOIN bs_feeds f ON f.feed_id = r.feed_id
            WHERE f.collection = $1 AND f.scope = $2 AND r.operation_id = ANY($3)
            """,
            _options.Collection,
            scope,
            operationIds));
        batch.BatchCommands.Add(Batch(
            """
            SELECT d.id, d.version, d.document
            FROM bs_documents d JOIN bs_feeds f ON f.feed_id = d.feed_id
            WHERE f.collection = $1 AND f.scope = $2 AND d.id = ANY($3)
            """,
            _options.Collection,
            scope,
            documentIds));
        if (_readers is not null)
        {
            batch.BatchCommands.Add(Batch(
                """
                SELECT a.id, a.principal_key
                FROM bs_document_access a JOIN bs_feeds f ON f.feed_id = a.feed_id
                WHERE f.collection = $1 AND f.scope = $2 AND a.id = ANY($3) AND a.granted
                """,
                _options.Collection,
                scope,
                documentIds));
        }

        var state = new FeedState();
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        await using var reader = await batch.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        (state.Feed, state.Sequence, state.PurgedThrough) = (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));

        await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            state.Receipts[reader.GetString(0)] = new StoredReceipt(
                reader.GetString(1),
                (BsyncPushOutcomeKind)reader.GetInt16(2),
                reader.IsDBNull(3) ? null : reader.GetInt64(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7));
        }

        await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            state.Documents[reader.GetString(0)] = (reader.GetInt64(1), reader.GetString(2));
        }

        if (_readers is not null)
        {
            await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var id = reader.GetString(0);
                (state.Granted.TryGetValue(id, out var set) ? set : state.Granted[id] = new HashSet<string>(StringComparer.Ordinal)).Add(reader.GetString(1));
            }
        }

        BsyncAuthorityMetrics.RecordLockWait("postgresql", started);
        return state;
    }

    private async Task<BsyncPushOutcome<TDocument>> ApplyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, BsyncCallContext context, Slot slot, FeedState state, WriteBatch batch, CancellationToken cancellationToken)
    {
        var operation = slot.Operation;
        if (state.Receipts.TryGetValue(operation.OperationId, out var receipt))
        {
            if (!Matches(receipt.Fingerprint, slot))
            {
                return BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.OperationIdReused, "The operation id was already used for a different request.");
            }

            return new BsyncPushOutcome<TDocument>(operation.OperationId, receipt.Kind)
            {
                Version = receipt.Version,
                ErrorCode = receipt.ErrorCode,
                Message = receipt.Message,
                Arguments = receipt.Arguments is { } arguments ? JsonSerializer.Deserialize(arguments, BsyncPostgreSqlJson.Default.DictionaryStringString) : null,

                // P5: an accepted receipt keeps no copy of a document stored exactly as submitted; the same request
                // (same fingerprint) carries it again.
                Document = receipt.Document is { } stored ? Deserialize(stored)
                    : receipt.Kind == BsyncPushOutcomeKind.Accepted ? Deserialize(slot.Json)
                    : null,
                IsDuplicate = true,
            };
        }

        var outcome = await DecideAsync(connection, transaction, context, slot, state, batch, cancellationToken).ConfigureAwait(false);
        if (outcome.Kind != BsyncPushOutcomeKind.RetryLater)
        {
            batch.Receipts.Add(Receipt(slot, outcome));
        }

        return outcome;
    }

    private async Task<BsyncPushOutcome<TDocument>> DecideAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, BsyncCallContext context, Slot slot, FeedState state, WriteBatch batch, CancellationToken cancellationToken)
    {
        var operation = slot.Operation;
        var opId = operation.OperationId;
        if (operation.Document.UpdatedAt.WallTime > _physical.NowMilliseconds() + (long)_options.MaxClockSkew.TotalMilliseconds)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.ClockSkew, "The document's timestamp is too far in the future.");
        }

        var exists = state.Documents.TryGetValue(operation.DocumentId, out var stored);
        if (!exists && operation.BaseVersion is { } baseVersion && baseVersion <= state.PurgedThrough)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.BaseExpired, "The document no longer exists on the server.");
        }

        // ADR-015, A5: only a current reader may change an existing document. This comes before every check that looks at
        // the stored document or runs application code, so a caller learns nothing about it beyond "forbidden".
        var granted = exists && _readers is not null
            ? state.Granted.TryGetValue(operation.DocumentId, out var set) ? set : []
            : null;
        if (granted is not null && (_options.Rules is { } rules
                ? !rules.Admits(context, granted)
                : _principalKey!(context) is not { } key || !granted.Contains(key)))
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Forbidden);
        }

        BsyncStoredDocument<TDocument>? current = null;
        if (exists)
        {
            try
            {
                current = new BsyncStoredDocument<TDocument>(Deserialize(stored.Json), stored.Version);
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
            slot.OutcomeJson = stored.Json;
            return BsyncPushOutcome<TDocument>.Conflict(opId, current.Version, current.Document);
        }

        var canonical = slot.Json;
        var savepoint = false;
        if (_options.WriteHandler is { } handler)
        {
            // D8: the handler runs in the transaction; a savepoint undoes its work when the write is not accepted.
            await transaction.SaveAsync("bs_op", cancellationToken).ConfigureAwait(false);
            var offered = operation with { Document = Deserialize(slot.Json) };
            var copy = current is null ? null : new BsyncStoredDocument<TDocument>(Deserialize(stored.Json), current.Version);
            BsyncWriteDecision<TDocument>? decision;
            try
            {
                decision = await handler.HandleAsync(new BsyncWriteContext<TDocument>(context, offered, copy, connection, transaction), cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("The write handler returned no decision.");
            }
            catch (Exception failure) when (IsDeterministic(failure) || IsConstraintViolation(failure))
            {
                try
                {
                    await transaction.RollbackAsync("bs_op", cancellationToken).ConfigureAwait(false);
                }
                catch (Exception) when (connection.State != ConnectionState.Open)
                {
                    // The connection was lost with the transaction: the handler's failure is a symptom, not an answer. A
                    // caller that cancelled gets its cancellation, not an outage.
                    cancellationToken.ThrowIfCancellationRequested();
                    throw Unavailable(failure);
                }

                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
            }

            switch (decision.Kind)
            {
                case BsyncWriteDecisionKind.Accept:
                    if (!string.Equals(decision.Document!.Id, operation.DocumentId, StringComparison.Ordinal))
                    {
                        await transaction.RollbackAsync("bs_op", cancellationToken).ConfigureAwait(false);
                        return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, new InvalidOperationException("The write handler accepted a document with a different id."));
                    }

                    // The savepoint stays until the write is finally accepted: computing the canonical document's readers
                    // below may still reject it, and then the handler's work must be undone too.
                    savepoint = true;
                    canonical = Serialize(decision.Document);
                    break;

                case BsyncWriteDecisionKind.Conflict:
                    await transaction.RollbackAsync("bs_op", cancellationToken).ConfigureAwait(false);
                    if (current is null)
                    {
                        return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, new InvalidOperationException("The write handler answered a conflict for a document that does not exist."));
                    }

                    slot.OutcomeJson = stored.Json;
                    return BsyncPushOutcome<TDocument>.Conflict(opId, current.Version, current.Document);

                case BsyncWriteDecisionKind.Reject:
                    await transaction.RollbackAsync("bs_op", cancellationToken).ConfigureAwait(false);
                    return BsyncOperationFailures.Checked(BsyncPushOutcome<TDocument>.Rejected(opId, decision.ErrorCode!, decision.Message) with { Arguments = decision.Arguments });

                default:
                    await transaction.RollbackAsync("bs_op", cancellationToken).ConfigureAwait(false);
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
                if (savepoint)
                {
                    await transaction.RollbackAsync("bs_op", cancellationToken).ConfigureAwait(false);
                }

                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure); // A3
            }
        }

        if (savepoint)
        {
            await transaction.ReleaseAsync("bs_op", cancellationToken).ConfigureAwait(false);
        }

        var version = batch.NextVersion();

        batch.Documents.Add(new DocumentRow(operation.DocumentId, version, accepted.Deleted, canonical));
        if (_readers is not null)
        {
            var before = state.Granted.TryGetValue(operation.DocumentId, out var previous) ? previous : [];
            AddAccess(batch, operation.DocumentId, before, readers, version);
        }

        if (!ReferenceEquals(canonical, slot.Json) && canonical != slot.Json)
        {
            slot.OutcomeJson = canonical; // a handler's canonical document differs from the request: the receipt keeps it
        }

        return BsyncPushOutcome<TDocument>.Accepted(opId, version, accepted);
    }

    private ReceiptRow Receipt(Slot slot, BsyncPushOutcome<TDocument> outcome) =>
        new(
            slot.Operation.OperationId,
            slot.Fingerprint,
            (short)outcome.Kind,
            outcome.Version,
            outcome.ErrorCode,
            outcome.Message,
            outcome.Document is null ? null : slot.OutcomeJson, // P5: an accepted request carries its own document
            outcome.Arguments is { Count: > 0 } arguments
                ? JsonSerializer.Serialize(new Dictionary<string, string>(arguments, StringComparer.Ordinal), BsyncPostgreSqlJson.Default.DictionaryStringString)
                : null);

    /// <summary>
    /// ADR-015: every current reader's access row moves to <paramref name="version"/> (granted) and principals that just
    /// lost access are marked revoked at the same version. A tombstone (<paramref name="readers"/> null) goes to everyone
    /// who could read the document.
    /// </summary>
    private static void AddAccess(WriteBatch batch, string id, HashSet<string> before, IEnumerable<string>? readers, long version)
    {
        var after = readers is null ? before : readers.Where(BsyncIds.IsValid).ToHashSet(StringComparer.Ordinal);
        foreach (var principal in after)
        {
            batch.Access.Add(new AccessRow(id, principal, version, true));
        }

        foreach (var principal in before)
        {
            if (!after.Contains(principal))
            {
                batch.Access.Add(new AccessRow(id, principal, version, false));
            }
        }
    }

    private async Task WriteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, bool callerOwned, long feed, string scope, WriteBatch batch, CancellationToken cancellationToken)
    {
        await using var write = new NpgsqlBatch(connection, transaction);
        if (batch.Documents.Count > 0)
        {
            write.BatchCommands.Add(Batch(
                """
                INSERT INTO bs_documents (feed_id, id, id_key, version, deleted, document)
                SELECT $1, t.id, t.id_key, t.version, t.deleted, t.document
                FROM unnest($2::text[], $3::bytea[], $4::bigint[], $5::boolean[], $6::text[]) AS t(id, id_key, version, deleted, document)
                ON CONFLICT (feed_id, id) DO UPDATE SET version = excluded.version, deleted = excluded.deleted, document = excluded.document
                """,
                feed,
                batch.Documents.Select(d => d.Id).ToArray(),
                batch.Documents.Select(d => Encoding.BigEndianUnicode.GetBytes(d.Id)).ToArray(),
                batch.Documents.Select(d => d.Version).ToArray(),
                batch.Documents.Select(d => d.Deleted).ToArray(),
                batch.Documents.Select(d => d.Json).ToArray()));
        }

        if (batch.Access.Count > 0)
        {
            write.BatchCommands.Add(AccessCommand(feed, batch.Access));
        }

        if (batch.Receipts.Count > 0)
        {
            write.BatchCommands.Add(Batch(
                """
                INSERT INTO bs_receipts (feed_id, operation_id, fingerprint, kind, version, error_code, message, document, arguments)
                SELECT $1, t.* FROM unnest($2::text[], $3::text[], $4::smallint[], $5::bigint[], $6::text[], $7::text[], $8::text[], $9::text[])
                    AS t(operation_id, fingerprint, kind, version, error_code, message, document, arguments)
                """,
                feed,
                batch.Receipts.Select(r => r.OperationId).ToArray(),
                batch.Receipts.Select(r => r.Fingerprint).ToArray(),
                batch.Receipts.Select(r => r.Kind).ToArray(),
                batch.Receipts.Select(r => r.Version).ToArray(),
                batch.Receipts.Select(r => r.ErrorCode).ToArray(),
                batch.Receipts.Select(r => r.Message).ToArray(),
                batch.Receipts.Select(r => r.Document).ToArray(),
                batch.Receipts.Select(r => r.Arguments).ToArray()));
        }

        if (batch.Sequence != batch.StartSequence)
        {
            write.BatchCommands.Add(Batch("UPDATE bs_feeds SET sequence = $2 WHERE feed_id = $1", feed, batch.Sequence));
            if (callerOwned && _options.CrossInstanceHints)
            {
                // Delivered when the caller commits, to every instance including this one (P7).
                write.BatchCommands.Add(Batch("SELECT pg_notify($1, $2)", _options.NotifyChannel, Payload(scope, callerTransaction: true)));
            }
        }

        if (write.BatchCommands.Count > 0)
        {
            await write.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static NpgsqlBatchCommand AccessCommand(long feed, List<AccessRow> rows) =>
        Batch(
            """
            INSERT INTO bs_document_access (feed_id, principal_key, version, id, granted)
            SELECT $1, t.p, t.v, t.id, t.g FROM unnest($2::text[], $3::bigint[], $4::text[], $5::boolean[]) AS t(p, v, id, g)
            ON CONFLICT (feed_id, id, principal_key) DO UPDATE SET version = excluded.version, granted = excluded.granted
            """,
            feed,
            rows.Select(r => r.Principal).ToArray(),
            rows.Select(r => r.Version).ToArray(),
            rows.Select(r => r.Id).ToArray(),
            rows.Select(r => r.Granted).ToArray());

    // ------------------------------------------------------------------------------------------------------- publisher

    /// <inheritdoc />
    /// <remarks>With <paramref name="transaction"/> (an <see cref="NpgsqlTransaction"/>), the write enlists in it and the caller commits.</remarks>
    public Task<BsyncPublishResult> UpsertAsync(string scope, TDocument document, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return PublishAsync([scope], transaction, (write, ct) => PublishOneAsync(write, document, null, ct), cancellationToken);
    }

    /// <inheritdoc />
    public Task<BsyncPublishResult> DeleteAsync(string scope, string id, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        return PublishAsync([scope], transaction, (write, ct) => DeleteOneAsync(write, id, null, ct), cancellationToken);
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
                var stored = new Dictionary<string, (bool Deleted, string Json)>(StringComparer.Ordinal);
                await using (var read = new NpgsqlCommand("SELECT id, deleted, document FROM bs_documents WHERE feed_id = $1", write.Connection, write.Transaction))
                {
                    read.Parameters.Add(new() { Value = write.Feed });
                    await using var reader = await read.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        stored[reader.GetString(0)] = (reader.GetBoolean(1), reader.GetString(2));
                    }
                }

                var keep = new HashSet<string>(StringComparer.Ordinal);
                var result = BsyncPublishResult.None;
                foreach (var document in list)
                {
                    if (!keep.Add(document.Id))
                    {
                        throw new ArgumentException($"The document '{document.Id}' is listed twice.", nameof(documents));
                    }

                    result = result.Add(await PublishOneAsync(write, document, stored.TryGetValue(document.Id, out var known) ? known : null, ct).ConfigureAwait(false));
                }

                foreach (var (id, current) in stored)
                {
                    if (!keep.Contains(id) && !current.Deleted)
                    {
                        result = result.Add(await DeleteOneAsync(write, id, current, ct).ConfigureAwait(false));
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
        return PublishAsync([.. scopes], transaction, (write, ct) => PublishOneAsync(write, document, null, ct), cancellationToken);
    }

    /// <summary>
    /// Acquires this collection/scope's feed lock in the caller's transaction before domain rows are read or changed (O5),
    /// as SQL Server's authority does. Use the same feed-before-domain order as write handlers. For several feeds,
    /// establish one application-wide collection/scope order and acquire all locks in that order. Nothing is published,
    /// committed or announced here. The transaction must be an <see cref="NpgsqlTransaction"/> at READ COMMITTED.
    /// </summary>
    public Task AcquirePublicationLockAsync(string scope, DbTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (!BsyncIds.IsValid(scope))
        {
            throw new ArgumentException("Scope must be a valid identifier.", nameof(scope));
        }

        return InTransactionAsync(transaction, async (connection, active, _) =>
        {
            await LockFeedAsync(connection, active, scope, cancellationToken).ConfigureAwait(false);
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

        var changed = new List<string>();
        var total = await InTransactionAsync(
            transaction,
            async (connection, active, callerOwned) =>
            {
                var result = BsyncPublishResult.None;
                foreach (var scope in ordered)
                {
                    if (CurrentPush.Value is { } push && ReferenceEquals(push.Owner, this) && ReferenceEquals(push.Transaction, active) && string.Equals(push.Scope, scope, StringComparison.Ordinal))
                    {
                        // A write handler publishing into its own push's feed: the push holds the feed's lock and issues the
                        // versions, and writes the sequence once it has decided every operation.
                        result = result.Add(await publish(new PublishScope(connection, active, scope, push.Feed, push.NextVersion, push), cancellationToken).ConfigureAwait(false));
                        continue;
                    }

                    var (feed, sequence, _) = await LockFeedAsync(connection, active, scope, cancellationToken).ConfigureAwait(false);
                    var start = sequence;
                    result = result.Add(await publish(new PublishScope(connection, active, scope, feed, () => ++sequence), cancellationToken).ConfigureAwait(false));
                    if (sequence != start)
                    {
                        await ExecuteAsync(connection, active, "UPDATE bs_feeds SET sequence = $2 WHERE feed_id = $1", cancellationToken, feed, sequence).ConfigureAwait(false);
                        if (callerOwned && _options.CrossInstanceHints)
                        {
                            await ExecuteAsync(connection, active, "SELECT pg_notify($1, $2)", cancellationToken, _options.NotifyChannel, Payload(scope, callerTransaction: true)).ConfigureAwait(false);
                        }

                        changed.Add(scope);
                    }
                }

                return result;
            },
            cancellationToken).ConfigureAwait(false);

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
    private async Task<BsyncPublishResult> PublishOneAsync(PublishScope write, TDocument document, (bool Deleted, string Json)? known, CancellationToken cancellationToken)
    {
        BsyncIds.Validate(document.Id);
        write.Push?.Refuse(document.Id);
        var current = known ?? await ReadOneAsync(write, document.Id, cancellationToken).ConfigureAwait(false);
        var stored = Deserialize(Serialize(document));
        var given = PublisherStamp(document);
        if (current is { } existing)
        {
            var previous = Deserialize(existing.Json).UpdatedAt;
            stored.UpdatedAt = previous;
            if (Serialize(stored) == existing.Json
                && (_readers is not { } readers || (await ReadGrantedAsync(write, document.Id, cancellationToken).ConfigureAwait(false)).SetEquals(readers(stored).Where(BsyncIds.IsValid))))
            {
                return new BsyncPublishResult(0, 1, 0);
            }

            stored.UpdatedAt = given > previous ? given : _publisherClock.Update(previous);
        }
        else
        {
            stored.UpdatedAt = given == default ? _publisherClock.Now() : given;
        }

        await WriteDocumentAsync(write, document.Id, stored, cancellationToken).ConfigureAwait(false);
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

    private async Task<BsyncPublishResult> DeleteOneAsync(PublishScope write, string id, (bool Deleted, string Json)? known, CancellationToken cancellationToken)
    {
        write.Push?.Refuse(id);
        var current = known ?? await ReadOneAsync(write, id, cancellationToken).ConfigureAwait(false);
        if (current is not { } existing)
        {
            return BsyncPublishResult.None;
        }

        if (existing.Deleted)
        {
            return new BsyncPublishResult(0, 1, 0);
        }

        var tombstone = Deserialize(existing.Json);
        tombstone.Deleted = true;
        tombstone.UpdatedAt = _publisherClock.Update(tombstone.UpdatedAt);
        await WriteDocumentAsync(write, id, tombstone, cancellationToken).ConfigureAwait(false);
        return new BsyncPublishResult(0, 0, 1);
    }

    private static async Task<(bool Deleted, string Json)?> ReadOneAsync(PublishScope write, string id, CancellationToken cancellationToken)
    {
        await using var read = new NpgsqlCommand("SELECT deleted, document FROM bs_documents WHERE feed_id = $1 AND id = $2", write.Connection, write.Transaction);
        read.Parameters.Add(new() { Value = write.Feed });
        read.Parameters.Add(new() { Value = id });
        await using var reader = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? (reader.GetBoolean(0), reader.GetString(1)) : null;
    }

    private async Task WriteDocumentAsync(PublishScope write, string id, TDocument document, CancellationToken cancellationToken)
    {
        var version = write.NextVersion();
        await ExecuteAsync(
            write.Connection,
            write.Transaction,
            """
            INSERT INTO bs_documents (feed_id, id, id_key, version, deleted, document) VALUES ($1, $2, $3, $4, $5, $6)
            ON CONFLICT (feed_id, id) DO UPDATE SET version = excluded.version, deleted = excluded.deleted, document = excluded.document
            """,
            cancellationToken,
            write.Feed,
            id,
            Encoding.BigEndianUnicode.GetBytes(id),
            version,
            document.Deleted,
            Serialize(document)).ConfigureAwait(false);
        if (_readers is { } readers)
        {
            var batch = new WriteBatch(0);
            AddAccess(batch, id, await ReadGrantedAsync(write, id, cancellationToken).ConfigureAwait(false), document.Deleted ? null : readers(document), version);
            write.Push?.Principals.UnionWith(batch.Access.Select(a => a.Principal));
            if (batch.Access.Count > 0)
            {
                await using var command = new NpgsqlBatch(write.Connection, write.Transaction);
                command.BatchCommands.Add(AccessCommand(write.Feed, batch.Access));
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static async Task<HashSet<string>> ReadGrantedAsync(PublishScope write, string id, CancellationToken cancellationToken)
    {
        await using var read = new NpgsqlCommand("SELECT principal_key FROM bs_document_access WHERE feed_id = $1 AND id = $2 AND granted", write.Connection, write.Transaction);
        read.Parameters.Add(new() { Value = write.Feed });
        read.Parameters.Add(new() { Value = id });
        var granted = new HashSet<string>(StringComparer.Ordinal);
        await using var reader = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            granted.Add(reader.GetString(0));
        }

        return granted;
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

        var membership = rules is not null || _principalKey is null ? "" : "AND EXISTS (SELECT 1 FROM bs_document_access a WHERE a.feed_id = d.feed_id AND a.id = d.id AND a.principal_key = $4 AND a.granted)";
        var buckets = rules is null ? "" : ", ARRAY(SELECT a.principal_key FROM bs_document_access a WHERE a.feed_id = d.feed_id AND a.id = d.id AND a.granted)";
        await using var command = _source.CreateCommand(
            $"SELECT d.version, d.document{buckets} FROM bs_documents d JOIN bs_feeds f ON f.feed_id = d.feed_id WHERE f.collection = $1 AND f.scope = $2 AND d.id = $3 {membership}");
        command.Parameters.Add(new() { Value = _options.Collection });
        command.Parameters.Add(new() { Value = context.Scope });
        command.Parameters.Add(new() { Value = id });
        if (rules is null && _principalKey is not null)
        {
            command.Parameters.Add(new() { Value = principal! });
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false) || (rules is not null && !rules.Admits(context, reader.GetFieldValue<string[]>(2))))
        {
            return null;
        }

        var document = Deserialize(reader.GetString(1));
        return _options.CanRead?.Invoke(context, document) ?? true ? new BsyncStoredDocument<TDocument>(document, reader.GetInt64(0)) : null;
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

        // C1: with rules or CanRead the page is filtered after reading, so it may be short. It is empty only at the end:
        // a read whose rows were all filtered out reads on from the last row it saw.
        var membership = rules is not null || _principalKey is null ? "" : "AND EXISTS (SELECT 1 FROM bs_document_access a WHERE a.feed_id = d.feed_id AND a.id = d.id AND a.principal_key = $5 AND a.granted)";
        var buckets = rules is null ? "" : ", ARRAY(SELECT a.principal_key FROM bs_document_access a WHERE a.feed_id = d.feed_id AND a.id = d.id AND a.granted)";
        var take = Math.Min(limit, _options.MaxPageSize);
        var after = afterId is null ? null : Encoding.BigEndianUnicode.GetBytes(afterId);
        var page = new List<BsyncStoredDocument<TDocument>>();
        while (true)
        {
            // COLLATE "C" orders by bytes of UTF-8, which is not UTF-16 ordinal order for every string; ids compare with
            // the id_key column (UTF-16BE bytes) instead.
            await using var command = _source.CreateCommand(
                $"SELECT d.version, d.document, d.id_key{buckets} FROM bs_documents d JOIN bs_feeds f ON f.feed_id = d.feed_id WHERE f.collection = $1 AND f.scope = $2 AND NOT d.deleted AND ($3::bytea IS NULL OR d.id_key > $3) {membership} ORDER BY d.id_key LIMIT $4");
            command.Parameters.Add(new() { Value = _options.Collection });
            command.Parameters.Add(new() { Value = context.Scope });
            command.Parameters.Add(new() { Value = after is null ? DBNull.Value : after, NpgsqlDbType = NpgsqlDbType.Bytea });
            command.Parameters.Add(new() { Value = take });
            if (rules is null && _principalKey is not null)
            {
                command.Parameters.Add(new() { Value = principal! });
            }

            var read = 0;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    read++;
                    after = reader.GetFieldValue<byte[]>(2);
                    if (rules is not null && !rules.Admits(context, reader.GetFieldValue<string[]>(3)))
                    {
                        continue;
                    }

                    var document = Deserialize(reader.GetString(1));
                    if (_options.CanRead?.Invoke(context, document) ?? true)
                    {
                        page.Add(new BsyncStoredDocument<TDocument>(document, reader.GetInt64(0)));
                    }
                }
            }

            if (page.Count > 0 || read < take)
            {
                return page;
            }
        }
    }

    // -------------------------------------------------------------------------------------------- retention and epochs

    /// <summary>
    /// Removes tombstones of <paramref name="scope"/> at or below <paramref name="throughVersion"/>, compacts access rows
    /// revoked at or below it (P5) and raises its retention horizon (reset reason <c>expired</c> for older checkpoints;
    /// <c>base-expired</c> for edits based on purged documents).
    /// </summary>
    /// <returns>The number of tombstones removed.</returns>
    /// <remarks>
    /// Purges in batches of at most 1,000 rows per table, each in a transaction of its own that holds the feed's lock and
    /// raises the horizon over what it removed, so a large purge delays the feed's pushes by one batch at a time.
    /// </remarks>
    public async Task<int> PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default)
    {
        // Tombstones first, in version order: each batch continues after the last version the previous one removed, so
        // the documents kept below it are read once, not once per batch.
        var total = 0;
        long after = 0;
        long through;
        while (true)
        {
            var batch = await PurgeBatchAsync(scope, async (connection, transaction, feed, sequence) =>
            {
                var upTo = Math.Min(throughVersion, sequence);
                await using var command = new NpgsqlCommand(
                    """
                    WITH batch AS (
                        SELECT ctid AS row_id, version FROM bs_documents
                        WHERE feed_id = $1 AND deleted AND version > $2 AND version <= $3
                        ORDER BY version
                        LIMIT $4),
                    gone AS (DELETE FROM bs_documents WHERE ctid = ANY (ARRAY (SELECT row_id FROM batch)) RETURNING version)
                    SELECT count(*)::int, coalesce(max(version), 0) FROM gone
                    """,
                    connection,
                    transaction);
                command.Parameters.Add(new() { Value = feed });
                command.Parameters.Add(new() { Value = after });
                command.Parameters.Add(new() { Value = upTo });
                command.Parameters.Add(new() { Value = PurgeBatchSize });
                int removed;
                long last;
                await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
                {
                    await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                    (removed, last) = (reader.GetInt32(0), reader.GetInt64(1));
                }

                await ExecuteAsync(connection, transaction, "UPDATE bs_feeds SET purged_through = GREATEST(purged_through, $2) WHERE feed_id = $1", cancellationToken, feed, upTo).ConfigureAwait(false);
                return (removed, last, (object)upTo);
            }, cancellationToken).ConfigureAwait(false);
            if (batch is not { } done)
            {
                return total;
            }

            total += done.Removed;
            after = done.Last;
            through = (long)done.State;
            if (done.Removed < PurgeBatchSize)
            {
                break;
            }
        }

        // Then, once, rows of purged documents and revocations no checkpoint at or above the new horizon can still need
        // (P5), in key order, each batch continuing after the last row the previous one removed.
        string? principal = null;
        long version = 0;
        while (true)
        {
            var batch = await PurgeBatchAsync(scope, async (connection, transaction, feed, _) =>
            {
                await using var command = new NpgsqlCommand(
                    $"""
                    WITH batch AS (
                        SELECT a.ctid AS row_id, a.principal_key, a.version FROM bs_document_access a
                        WHERE a.feed_id = $1 {(principal is null ? "" : "AND (a.principal_key, a.version) > ($4, $5)")}
                          AND ((NOT a.granted AND a.version <= $2) OR NOT EXISTS (SELECT 1 FROM bs_documents d WHERE d.feed_id = a.feed_id AND d.id = a.id))
                        ORDER BY a.principal_key, a.version
                        LIMIT $3),
                    gone AS (DELETE FROM bs_document_access WHERE ctid = ANY (ARRAY (SELECT row_id FROM batch)) RETURNING 1)
                    SELECT (SELECT count(*) FROM gone)::int, last.principal_key, last.version
                    FROM (SELECT principal_key, version FROM batch ORDER BY principal_key DESC, version DESC LIMIT 1) last
                    """,
                    connection,
                    transaction);
                command.Parameters.Add(new() { Value = feed });
                command.Parameters.Add(new() { Value = through });
                command.Parameters.Add(new() { Value = PurgeBatchSize });
                if (principal is not null)
                {
                    command.Parameters.Add(new() { Value = principal });
                    command.Parameters.Add(new() { Value = version });
                }

                await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
                    ? (reader.GetInt32(0), reader.GetInt64(2), (object)reader.GetString(1))
                    : (0, 0, string.Empty);
            }, cancellationToken).ConfigureAwait(false);
            if (batch is not { Removed: PurgeBatchSize } done)
            {
                return total;
            }

            (principal, version) = ((string)done.State, done.Last);
        }
    }

    // Runs one purge batch in a transaction of its own that holds the feed's lock; null when the scope has no feed.
    private async Task<(int Removed, long Last, object State)?> PurgeBatchAsync(string scope, Func<NpgsqlConnection, NpgsqlTransaction, long, long, Task<(int, long, object)>> batch, CancellationToken cancellationToken)
    {
        await using var connection = await _source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        long feed;
        long sequence;
        await using (var head = new NpgsqlCommand("SELECT feed_id, sequence FROM bs_feeds WHERE collection = $1 AND scope = $2 FOR UPDATE", connection, transaction))
        {
            head.Parameters.Add(new() { Value = _options.Collection });
            head.Parameters.Add(new() { Value = scope });
            await using var reader = await head.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            (feed, sequence) = (reader.GetInt64(0), reader.GetInt64(1));
        }

        var result = await batch(connection, transaction, feed, sequence).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <summary>Removes receipts of operations of <paramref name="scope"/> accepted at or below <paramref name="throughVersion"/>.</summary>
    /// <remarks>Keep receipts longer than any replica may stay offline; see docs/guide.md#disaster-recovery-and-stuck-replicas.</remarks>
    public async Task<int> PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default)
    {
        long feed;
        await using (var lookup = _source.CreateCommand("SELECT feed_id FROM bs_feeds WHERE collection = $1 AND scope = $2"))
        {
            lookup.Parameters.Add(new() { Value = _options.Collection });
            lookup.Parameters.Add(new() { Value = scope });
            if (await lookup.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not long found)
            {
                return 0;
            }

            feed = found;
        }

        // In key order, each batch continuing after the last operation id the previous one removed.
        return await DeleteInBatchesAsync(
            """
            WITH batch AS (
                SELECT ctid AS row_id, operation_id AS position FROM bs_receipts
                WHERE feed_id = $1 AND kind = $2 AND version <= $3 AND operation_id > $4
                ORDER BY operation_id
                LIMIT $5),
            gone AS (DELETE FROM bs_receipts WHERE ctid = ANY (ARRAY (SELECT row_id FROM batch)) RETURNING 1)
            SELECT (SELECT count(*) FROM gone)::int, (SELECT max(position) FROM batch)
            """,
            [feed, (short)BsyncPushOutcomeKind.Accepted, throughVersion],
            string.Empty,
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<int> PurgeReceiptsOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default) =>
        // Feed by feed, each batch continuing from the feed the previous one ended in.
        DeleteInBatchesAsync(
            """
            WITH batch AS (
                SELECT r.ctid AS row_id, r.feed_id AS position FROM bs_receipts r JOIN bs_feeds f ON f.feed_id = r.feed_id
                WHERE f.collection = $1 AND r.created_at < $2 AND r.feed_id >= $3
                ORDER BY r.feed_id
                LIMIT $4),
            gone AS (DELETE FROM bs_receipts WHERE ctid = ANY (ARRAY (SELECT row_id FROM batch)) RETURNING 1)
            SELECT (SELECT count(*) FROM gone)::int, (SELECT max(position) FROM batch)
            """,
            [_options.Collection, cutoff.UtcDateTime], // a UTC DateTime is sent as timestamptz
            0L,
            cancellationToken);

    /// <summary>
    /// Runs <paramref name="sql"/>, a delete of at most its last parameter's rows that returns how many it removed and the
    /// position to continue from (the parameter before the batch size), until it removes fewer than
    /// <see cref="PurgeBatchSize"/>, each statement committing on its own.
    /// </summary>
    /// <returns>The number of rows removed.</returns>
    private async Task<int> DeleteInBatchesAsync(string sql, object[] parameters, object start, CancellationToken cancellationToken)
    {
        await using var connection = await _source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var total = 0;
        var position = start;
        while (true)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            foreach (var parameter in parameters)
            {
                command.Parameters.Add(new() { Value = parameter });
            }

            command.Parameters.Add(new() { Value = position });
            command.Parameters.Add(new() { Value = PurgeBatchSize });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            var removed = reader.GetInt32(0);
            total += removed;
            if (removed < PurgeBatchSize)
            {
                return total;
            }

            position = reader.GetValue(1);
        }
    }

    /// <inheritdoc />
    public async Task RecordHeadsAsync(DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        await using var command = _source.CreateCommand(
            "INSERT INTO bs_head_samples (feed_id, recorded_at, version) SELECT feed_id, $2, sequence FROM bs_feeds WHERE collection = $1 ON CONFLICT DO NOTHING");
        command.Parameters.Add(new() { Value = _options.Collection });
        command.Parameters.Add(new() { Value = at.UtcDateTime, NpgsqlDbType = NpgsqlDbType.TimestampTz });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, long>> GetHeadsAtAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        await using var command = _source.CreateCommand(
            """
            SELECT f.scope, s.version FROM bs_feeds f
            CROSS JOIN LATERAL (SELECT version FROM bs_head_samples h WHERE h.feed_id = f.feed_id AND h.recorded_at <= $2 ORDER BY h.recorded_at DESC LIMIT 1) s
            WHERE f.collection = $1
            """);
        command.Parameters.Add(new() { Value = _options.Collection });
        command.Parameters.Add(new() { Value = cutoff.UtcDateTime, NpgsqlDbType = NpgsqlDbType.TimestampTz });
        var heads = new Dictionary<string, long>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            heads[reader.GetString(0)] = reader.GetInt64(1);
        }

        return heads;
    }

    /// <inheritdoc />
    public Task PruneHeadSamplesAsync(DateTimeOffset before, CancellationToken cancellationToken = default) =>
        // Keep the newest sample at or before the cutoff of each feed: it is still the answer for that cutoff. Feed by
        // feed, each batch continuing from the feed the previous one ended in.
        DeleteInBatchesAsync(
            """
            WITH batch AS (
                SELECT h.ctid AS row_id, h.feed_id AS position FROM bs_head_samples h JOIN bs_feeds f ON f.feed_id = h.feed_id
                WHERE f.collection = $1 AND h.recorded_at < $2 AND h.feed_id >= $3
                  AND h.recorded_at < (SELECT max(k.recorded_at) FROM bs_head_samples k WHERE k.feed_id = h.feed_id AND k.recorded_at <= $2)
                ORDER BY h.feed_id
                LIMIT $4),
            gone AS (DELETE FROM bs_head_samples WHERE ctid = ANY (ARRAY (SELECT row_id FROM batch)) RETURNING 1)
            SELECT (SELECT count(*) FROM gone)::int, (SELECT max(position) FROM batch)
            """,
            [_options.Collection, before.UtcDateTime],
            0L,
            cancellationToken);

    /// <inheritdoc />
    public async Task<IAsyncDisposable?> TryAcquireRetentionLeaseAsync(CancellationToken cancellationToken = default)
    {
        // A session-level advisory lock held on a dedicated connection: one runner per database (P4).
        var connection = await _source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var key = CollectionLockKey();
            await using var command = new NpgsqlCommand($"SELECT pg_try_advisory_lock({RetentionLock}, {key})", connection);
            if ((bool)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!)
            {
                return new RetentionLease(connection, key);
            }
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        await connection.DisposeAsync().ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Creates a scope's feed on first write. A new feed starts at the version floor of the last new epoch (A2), so a feed
    /// that did not exist in a restored backup never reissues versions the lost history may have issued. It inserts only
    /// when the feed is missing: PostgreSQL takes the <c>feed_id</c> identity value before it detects a conflict, so an
    /// insert attempted on every write would use up the sequence. <c>ON CONFLICT</c> still settles two first writes racing.
    /// </summary>
    private const string CreateFeedSql = """
        INSERT INTO bs_feeds (collection, scope, sequence, purged_through)
        SELECT $1, $2, COALESCE((SELECT value::bigint FROM bs_meta WHERE key = 'version_floor'), 0), 0
        WHERE NOT EXISTS (SELECT 1 FROM bs_feeds WHERE collection = $1 AND scope = $2)
        ON CONFLICT DO NOTHING
        """;

    private async Task<(long Feed, long Sequence, long PurgedThrough)> LockFeedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string scope, CancellationToken cancellationToken)
    {
        await using var batch = new NpgsqlBatch(connection, transaction);
        batch.BatchCommands.Add(Batch(CreateFeedSql, _options.Collection, scope));
        batch.BatchCommands.Add(Batch("SELECT feed_id, sequence, purged_through FROM bs_feeds WHERE collection = $1 AND scope = $2 FOR UPDATE", _options.Collection, scope));
        await using var reader = await batch.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
    }

    /// <summary>
    /// Starts a new epoch after the database was restored from a backup: every checkpoint issued before gets
    /// <c>reset-required</c> (<c>epoch</c>), and every feed continues above <paramref name="versionFloor"/>, which must be
    /// at or above any version the lost history may have issued; feeds created afterwards start above it as well. Affects
    /// every collection in the database and every instance (they read the epoch with every pull).
    /// </summary>
    public async Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(versionFloor);
        var epoch = BsyncPostgreSqlSchema.NewEpoch();
        await using var connection = await _source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await ExecuteAsync(connection, transaction, "UPDATE bs_feeds SET sequence = GREATEST(sequence, $1)", cancellationToken, versionFloor).ConfigureAwait(false);
        // Feeds created later start at the floor too (A2). Kept as the highest floor ever set; older binaries ignore it.
        await ExecuteAsync(connection, transaction, """
            INSERT INTO bs_meta (key, value) VALUES ('version_floor', $1)
            ON CONFLICT (key) DO UPDATE SET value = GREATEST(bs_meta.value::bigint, EXCLUDED.value::bigint)::text
            """, cancellationToken, versionFloor.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
        await ExecuteAsync(connection, transaction, "UPDATE bs_meta SET value = $1 WHERE key = 'epoch'", cancellationToken, epoch).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        // P6: swapped in one step; there is never a moment without an epoch.
        _epoch = epoch;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, long>> GetFeedHeadsAsync(CancellationToken cancellationToken = default)
    {
        await using var command = _source.CreateCommand("SELECT scope, sequence FROM bs_feeds WHERE collection = $1");
        command.Parameters.Add(new() { Value = _options.Collection });
        var heads = new Dictionary<string, long>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            heads[reader.GetString(0)] = reader.GetInt64(1);
        }

        return heads;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncFeedState>> GetFeedStatesAsync(CancellationToken cancellationToken = default)
    {
        await using var command = _source.CreateCommand(
            """
            SELECT f.scope, f.sequence, f.purged_through,
                   count(*) FILTER (WHERE r.kind = 0), count(*) FILTER (WHERE r.kind = 1), count(*) FILTER (WHERE r.kind = 2)
            FROM bs_feeds f LEFT JOIN bs_receipts r ON r.feed_id = f.feed_id
            WHERE f.collection = $1
            GROUP BY f.scope, f.sequence, f.purged_through
            ORDER BY f.scope
            """);
        command.Parameters.Add(new() { Value = _options.Collection });
        var states = new List<BsyncFeedState>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            states.Add(new BsyncFeedState(reader.GetString(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3), reader.GetInt64(4), reader.GetInt64(5)));
        }

        return states;
    }

    /// <summary>The highest version issued in <paramref name="scope"/> (diagnostics, restore planning).</summary>
    public async Task<long> GetHighestVersionAsync(string scope, CancellationToken cancellationToken = default)
    {
        await using var connection = await _source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await ScalarAsync<long?>(connection, null, "SELECT sequence FROM bs_feeds WHERE collection = $1 AND scope = $2", cancellationToken, _options.Collection, scope).ConfigureAwait(false) ?? 0;
    }

    // ------------------------------------------------------------------------------------------------------------ hints

    /// <inheritdoc />
    /// <remarks>
    /// Raised for commits by this instance, for commits of caller transactions (through <c>NOTIFY</c>), and, while there
    /// are subscribers, for commits by other instances sharing the database (those carry no ids). With
    /// <see cref="BsyncPostgreSqlSyncAuthorityOptions{TDocument}.CrossInstanceHints"/> off, only for this instance's own commits.
    /// </remarks>
    public event Action<BsyncAuthorityCommit>? Committed
    {
        add
        {
            lock (_listenGate)
            {
                _committed += value;
                if (_listener is null && _committed is not null && _options.CrossInstanceHints)
                {
                    _listening = new CancellationTokenSource();
                    _listener = Task.Run(() => ListenAsync(_listening.Token));
                }
            }
        }

        remove
        {
            lock (_listenGate)
            {
                _committed -= value;
            }
        }
    }

    /// <summary>
    /// Announces committed changes to <see cref="Committed"/> subscribers of this instance (P7): for example when the host's
    /// own message bus reports a commit. Writes in a caller's transaction are announced through <c>NOTIFY</c> when it
    /// commits, so they need no call. A hint only (I13).
    /// </summary>
    public void NotifyCommitted(BsyncAuthorityCommit commit)
    {
        ArgumentNullException.ThrowIfNull(commit);
        Raise(commit);
    }

    /// <inheritdoc />
    public string? HintPrincipal(BsyncCallContext caller) => _principalKey?.Invoke(caller);

    /// <inheritdoc />
    public IReadOnlyCollection<string>? HintPrincipals(BsyncCallContext caller, IReadOnlyCollection<BsyncSubscription> subscriptions) => _options.Rules?.ResolveHints(caller, subscriptions);

    /// <inheritdoc />
    public bool HintsBypassReadFilter => _options.CanRead is not null && _options.PrincipalKey is null && _options.Rules is null;

    /// <summary>Stops listening for commits by other instances and sends pending commit notifications.</summary>
    public async ValueTask DisposeAsync()
    {
        Task? listener;
        lock (_listenGate)
        {
            _listening?.Cancel();
            listener = _listener;
        }

        if (listener is not null)
        {
            try
            {
                await listener.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        Task notifying;
        lock (_notifyGate)
        {
            notifying = _notifying;
        }

        await notifying.ConfigureAwait(false);
    }

    // Local subscribers hear at once; other instances after the coalescing delay, once the commit is durable.
    private void Announce(BsyncAuthorityCommit commit)
    {
        Raise(commit);
        if (!_options.CrossInstanceHints)
        {
            return;
        }

        lock (_notifyGate)
        {
            if (_pendingNotify is not null)
            {
                _pendingNotify.Add(commit.Scope);
                return;
            }

            _pendingNotify = new HashSet<string>(StringComparer.Ordinal) { commit.Scope };
            _notifying = Task.Run(FlushNotificationsAsync);
        }
    }

    private async Task FlushNotificationsAsync()
    {
        await Task.Delay(NotifyDelay).ConfigureAwait(false);
        string[] scopes;
        lock (_notifyGate)
        {
            scopes = [.. _pendingNotify!];
            _pendingNotify = null;
        }

        try
        {
            await using var command = _source.CreateCommand("SELECT pg_notify($1, s) FROM unnest($2::text[]) AS s");
            command.Parameters.Add(new() { Value = _options.NotifyChannel });
            command.Parameters.Add(new() { Value = scopes.Select(scope => Payload(scope, callerTransaction: false)).ToArray() });
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
        catch (Exception error) when (error is NpgsqlException or IOException or TimeoutException or InvalidOperationException)
        {
            // Hints are best effort (I13): other instances' clients reconcile on their own schedule.
            _logger?.LogWarning(error, "Bsync could not announce commits of collection {Collection} to other instances.", _options.Collection);
        }
    }

    private string Payload(string scope, bool callerTransaction) =>
        callerTransaction ? $"{_instance}\u001f{_options.Collection}\u001f{scope}\u001fc" : $"{_instance}\u001f{_options.Collection}\u001f{scope}";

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
                // A subscriber's failure must not fail a committed write, starve the other subscribers or stop the
                // listener (P7).
                _logger?.LogWarning(error, "A Bsync commit subscriber failed.");
            }
        }
    }

    private async Task ListenAsync(CancellationToken stopping)
    {
        var delay = TimeSpan.FromMilliseconds(200);
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await using var connection = await _source.OpenConnectionAsync(stopping).ConfigureAwait(false);
                connection.Notification += (_, e) =>
                {
                    var parts = e.Payload.Split('\u001f');

                    // Another instance's commit, or a caller transaction's commit from this one (P7).
                    if (parts.Length is 3 or 4 && parts[1] == _options.Collection && (parts[0] != _instance || (parts.Length == 4 && parts[3] == "c")))
                    {
                        Raise(new BsyncAuthorityCommit(parts[2], []));
                    }
                };
                // Validated as a lower-case identifier, so quoting keeps the name exactly as pg_notify sends it.
                await using (var listen = new NpgsqlCommand($"LISTEN \"{_options.NotifyChannel}\"", connection))
                {
                    await listen.ExecuteNonQueryAsync(stopping).ConfigureAwait(false);
                }

                delay = TimeSpan.FromMilliseconds(200);
                while (!stopping.IsCancellationRequested)
                {
                    await connection.WaitAsync(stopping).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // P7: any fault restarts the listener with backoff, and is logged; hints are best effort (protocol §8).
                _logger?.LogWarning(error, "The Bsync commit listener of collection {Collection} failed; reconnecting in {Delay}.", _options.Collection, delay);
                try
                {
                    await Task.Delay(delay, stopping).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, TimeSpan.FromSeconds(30).Ticks));
            }
        }
    }

    // ----------------------------------------------------------------------------------------------------------- helpers

    private void Scope(BsyncCallContext context)
    {
        if (!BsyncIds.IsValid(context.Scope))
        {
            throw new BsyncTransportException(BsyncErrorCodes.Forbidden, "No valid scope for the caller.", isTransient: false);
        }
    }

    /// <summary>Runs <paramref name="work"/> in the caller's transaction, or in an own one that is committed after it.</summary>
    private async Task<T> InTransactionAsync<T>(DbTransaction? caller, Func<NpgsqlConnection, NpgsqlTransaction, bool, Task<T>> work, CancellationToken cancellationToken)
    {
        if (caller is not null)
        {
            var enlisted = caller as NpgsqlTransaction
                ?? throw new ArgumentException("The transaction must be an Npgsql transaction.", nameof(caller));
            var connection = enlisted.Connection
                ?? throw new ArgumentException("The transaction has already completed.", nameof(caller));
            if (enlisted.IsolationLevel is not (IsolationLevel.ReadCommitted or IsolationLevel.Unspecified))
            {
                // Under REPEATABLE READ or SERIALIZABLE a read sees the transaction's start, not the latest commit under the feed lock.
                throw new ArgumentException("Only READ COMMITTED transactions are supported.", nameof(caller));
            }

            return await work(connection, enlisted, true).ConfigureAwait(false);
        }

        try
        {
            await using var connection = await _source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
            var result = await work(connection, transaction, false).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsTransient(error))
        {
            // Nothing was committed; the client resends the same operations.
            throw Unavailable(error);
        }
    }

    private static BsyncTransportException Unavailable(Exception error) =>
        new(BsyncErrorCodes.Unavailable, "The database is temporarily unavailable.", isTransient: true, retryAfter: TimeSpan.FromSeconds(1), innerException: error);

    /// <summary>Whether an operation's failure is lasting, so it rejects the operation (A3).</summary>
    private static bool IsDeterministic(Exception error) => BsyncOperationFailures.IsDeterministic(error, IsTransient);

    private static bool IsConstraintViolation(Exception error) => BsyncOperationFailures.IsConstraintViolation(error);

    private static bool IsTransient(Exception error) => BsyncOperationFailures.IsTransient(error, IsTransientDatabaseError);

    private static bool IsTransientDatabaseError(DbException error) =>
        error.IsTransient
        || error is PostgresException
        {
            SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.QueryCanceled
        };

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

    // A checkpoint names a position in one feed: bind the collection, the scope and what the caller may see, so a
    // checkpoint from another feed of the same database is never resumed.
    // With membership a checkpoint names a position in one principal's view, so the principal is bound too. Each part is
    // length-prefixed, so different parts never encode to the same text.
    private string ScopeHash(BsyncCallContext context)
    {
        var fingerprint = _options.ScopeFingerprint?.Invoke(context) ?? string.Empty;
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $"{_options.Collection.Length}:{_options.Collection}|{context.Scope.Length}:{context.Scope}|{fingerprint.Length}:{fingerprint}");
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

    private static NpgsqlBatchCommand Batch(string sql, params object?[] parameters)
    {
        var command = new NpgsqlBatchCommand(sql);
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = parameter ?? DBNull.Value });
        }

        return command;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql, CancellationToken cancellationToken, params object?[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(new() { Value = parameter ?? DBNull.Value });
        }

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<T> ScalarAsync<T>(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql, CancellationToken cancellationToken, params object?[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(new() { Value = parameter ?? DBNull.Value });
        }

        var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return value is null or DBNull ? default! : (T)value;
    }

    private sealed record PublishScope(NpgsqlConnection Connection, NpgsqlTransaction Transaction, string Scope, long Feed, Func<long> NextVersion, ActivePush? Push = null);

    /// <summary>
    /// A push deciding its operations, set while it may run its write handler. A publisher call of the handler in the same
    /// transaction and feed takes its versions from the push's batch instead of the stored sequence, which the push writes
    /// only once it has decided every operation (otherwise both would issue the same versions). It must not write a document
    /// of the push itself: the push decides those from the state it loaded, and would overwrite the publisher's version.
    /// The principals whose access it changed join the push's commit hint.
    /// </summary>
    private sealed class ActivePush(object owner, NpgsqlTransaction transaction, string scope, long feed, Func<long> nextVersion, HashSet<string> documents)
    {
        public object Owner { get; } = owner;

        public NpgsqlTransaction Transaction { get; } = transaction;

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

    private sealed class Slot(BsyncPushOperation<TDocument> operation, string json, string fingerprint)
    {
        public BsyncPushOperation<TDocument> Operation { get; } = operation;

        public string Json { get; } = json;

        public string Fingerprint { get; } = fingerprint;

        /// <summary>The document JSON a receipt keeps: a conflict's current state, or a handler's canonical document.</summary>
        public string? OutcomeJson { get; set; }
    }

    private sealed record StoredReceipt(string Fingerprint, BsyncPushOutcomeKind Kind, long? Version, string? ErrorCode, string? Message, string? Document, string? Arguments);

    private sealed record DocumentRow(string Id, long Version, bool Deleted, string Json);

    private sealed record AccessRow(string Id, string Principal, long Version, bool Granted);

    private sealed record ReceiptRow(string OperationId, string Fingerprint, short Kind, long? Version, string? ErrorCode, string? Message, string? Document, string? Arguments);

    private sealed class FeedState
    {
        public long Feed;
        public long Sequence;
        public long PurgedThrough;
        public Dictionary<string, StoredReceipt> Receipts { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, (long Version, string Json)> Documents { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, HashSet<string>> Granted { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Rows decided so far, written in one round trip at the end; a failed dependency group truncates them.</summary>
    private sealed class WriteBatch(long sequence)
    {
        public long StartSequence { get; } = sequence;
        public long Sequence { get; private set; } = sequence;
        public List<DocumentRow> Documents { get; } = [];
        public List<AccessRow> Access { get; } = [];
        public List<ReceiptRow> Receipts { get; } = [];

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

    private int CollectionLockKey() => BitConverter.ToInt32(SHA256.HashData(Encoding.UTF8.GetBytes(_options.Collection)), 0);

    private sealed class RetentionLease(NpgsqlConnection connection, int key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new NpgsqlCommand($"SELECT pg_advisory_unlock({RetentionLock}, {key})", connection);
                await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            finally
            {
                await connection.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}
