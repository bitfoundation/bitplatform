using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>
/// A durable authority on the application's SQL Server database (ADR-005, ADR-009, ADR-014). Each (collection, scope)
/// has its own feed, versions and receipts in the <see cref="BsyncSqlServerSyncAuthorityOptions{TDocument}.Schema"/> schema,
/// so one instance serves every tenant; the caller's <see cref="BsyncCallContext.Scope"/> selects the feed.
/// </summary>
/// <remarks>
/// <para>
/// <b>Committed-prefix feed.</b> A push runs in one transaction that first reads its feed row with
/// <c>UPDLOCK, HOLDLOCK</c> and assigns versions from it. Another writer of the same feed waits for that lock, so a
/// version becomes visible only after every lower version of its feed committed or rolled back.
/// </para>
/// <para>
/// <b>Domain logic.</b> An <see cref="IBsyncWriteHandler{TDocument}"/> runs in the same transaction for every write
/// about to be accepted, and may write the application's tables and return a canonical document. The write APIs
/// that take a <see cref="DbTransaction"/> enlist in the caller's transaction and never commit it, so an EF Core
/// <c>SaveChanges</c> and the feed can commit together.
/// </para>
/// <para>
/// <b>Restores.</b> After restoring the database, call <see cref="BeginNewEpochAsync"/> with a version floor at or
/// above anything the lost history may have issued (docs/guide.md#disaster-recovery-and-stuck-replicas).
/// </para>
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncSqlServerSyncAuthority<TDocument> : IBsyncAuthority<TDocument>, IBsyncDocumentReader<TDocument>, IBsyncCommitNotifier, IBsyncPublisher<TDocument>, IBsyncRetentionTarget, IBsyncRetentionState, IBsyncAdministration, IAsyncDisposable
    where TDocument : class, IBsyncEntity
{
    private const string OperationSavepoint = "bs_op";
    private const string GroupSavepoint = "bs_group";

    // The most rows a retention statement deletes from one table. SQL Server escalates a statement holding about 5,000
    // locks on one table to a table lock, which would block every feed's pushes and pulls until the purge ends; each batch
    // commits on its own (a delete also locks the rows' entries of the table's secondary index).
    private const int PurgeBatchSize = 1000;

    // The push whose write handler may be running on this flow (see ActivePush).
    private static readonly AsyncLocal<ActivePush?> CurrentPush = new();

    private readonly BsyncSqlServerSyncAuthorityOptions<TDocument> _options;
    private readonly string _schema;
    private readonly IBsyncPhysicalClock _physical;
    private readonly byte[] _collectionKey;
    private readonly int _commandTimeout;
    private readonly BsyncHybridLogicalClock _publisherClock;
    private readonly object _pollGate = new();
    private Action<BsyncAuthorityCommit>? _committed;
    private CancellationTokenSource? _polling;
    private Task? _poller;
    private string? _epoch;

    private readonly Func<TDocument, IEnumerable<string>>? _readers;
    private readonly Func<BsyncCallContext, string?>? _principalKey;

    private BsyncSqlServerSyncAuthority(BsyncSqlServerSyncAuthorityOptions<TDocument> options)
    {
        _options = options;
        _readers = options.Readers ?? (options.Rules is { } rules ? rules.BucketsOf : null);
        _principalKey = options.PrincipalKey ?? (options.Rules is not null ? static caller => caller.Bucket : null);
        _schema = BsyncSqlServerSchema.Quote(options.Schema);
        _physical = options.PhysicalClock ?? BsyncSystemPhysicalClock.Instance;
        _collectionKey = Key(options.Collection);
        _commandTimeout = (int)Math.Ceiling(options.CommandTimeout.TotalSeconds);
        _publisherClock = new BsyncHybridLogicalClock("server", _physical);
    }

    /// <summary>Creates the authority, creating or upgrading the schema if needed.</summary>
    /// <exception cref="BsyncSqlServerSchemaException">The database uses a newer schema.</exception>
    public static async Task<BsyncSqlServerSyncAuthority<TDocument>> CreateAsync(BsyncSqlServerSyncAuthorityOptions<TDocument> options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrEmpty(options.ConnectionString) == (options.CreateConnection is null))
        {
            throw new ArgumentException("Set either ConnectionString or CreateConnection.", nameof(options));
        }

        ArgumentNullException.ThrowIfNull(options.DocumentType);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxOperationsPerPush, 1, nameof(options.MaxOperationsPerPush));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxPageSize, 1, nameof(options.MaxPageSize));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxClockSkew, TimeSpan.Zero, nameof(options.MaxClockSkew));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.CommandTimeout, TimeSpan.Zero, nameof(options.CommandTimeout));
        if ((options.Readers is null) != (options.PrincipalKey is null))
        {
            throw new ArgumentException("Readers and PrincipalKey are set together.", nameof(options));
        }

        if (options.Rules is not null && options.Readers is not null)
        {
            throw new ArgumentException("Set either Rules or Readers and PrincipalKey.", nameof(options));
        }
        if (!BsyncIds.IsValid(options.Collection))
        {
            throw new ArgumentException("The collection name must be a valid identifier.", nameof(options));
        }

        var authority = new BsyncSqlServerSyncAuthority<TDocument>(options);
        authority._epoch = options.CreateSchema
            ? await BsyncSqlServerSchema.EnsureAsync(authority.NewConnection, options.Schema, cancellationToken).ConfigureAwait(false)
            : await BsyncSqlServerSchema.VerifyAsync(authority.NewConnection, options.Schema, cancellationToken).ConfigureAwait(false);
        return authority;
    }

    /// <inheritdoc />
    public BsyncAuthorityLimits Limits => new(_options.MaxOperationsPerPush, _options.MaxPageSize);

    /// <summary>Identifies the database's feed history (changes with <see cref="BeginNewEpochAsync"/>).</summary>
    public string Epoch => _epoch!;

    /// <inheritdoc />
    /// <remarks>
    /// Raised after this instance commits a push it owns, and, while there are subscribers, when polling the feed heads
    /// (<see cref="BsyncSqlServerSyncAuthorityOptions{TDocument}.CommitPollInterval"/>) finds commits by other processes (those
    /// carry no ids, and an own commit may be announced twice). After committing a caller's transaction, or when the host's
    /// own message bus reports a commit, call <see cref="NotifyCommitted"/>.
    /// </remarks>
    public event Action<BsyncAuthorityCommit>? Committed
    {
        add
        {
            lock (_pollGate)
            {
                _committed += value;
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
                _options.Logger?.LogWarning(error, "A Bsync commit subscriber failed.");
            }
        }
    }

    /// <inheritdoc />
    public async Task<BsyncPullResult<TDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        Scope(context);

        // C1: a rules pull reads one subscription's bucket; its checkpoint is bound to that bucket.
        HashSet<string>? others = null;
        if (_options.Rules is { } rules)
        {
            (var bucket, others) = rules.ResolvePull(context, request);
            context = context with { Bucket = bucket };
        }

        if (request.BatchSize < 1)
        {
            throw new BsyncProtocolException("The pull limit must be at least 1.");
        }

        try
        {
            return await RetryDeadlockAsync(() => PullCoreAsync(context, request, others, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsTransient(error))
        {
            throw Unavailable(error);
        }
    }

    private async Task<BsyncPullResult<TDocument>> PullCoreAsync(BsyncCallContext context, BsyncPullRequest request, HashSet<string>? others, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await RefreshEpochAsync(connection, null, cancellationToken).ConfigureAwait(false);
        var requested = ParseCheckpoint(context, request.Since);
        var leaving = request.Leaving && others is not null;
        var limit = Math.Min(request.BatchSize, _options.MaxPageSize);
        if (_principalKey is { } principalKey)
        {
            return await PullMembershipAsync(connection, context, request, principalKey(context), requested, leaving, limit, others, cancellationToken).ConfigureAwait(false);
        }

        // The horizon a snapshot starts above is read before the documents (its floor), and the horizon the checkpoint is
        // checked against after them: a purge between the two is then seen as a raised horizon (reset), never as
        // tombstones silently missing from the page.
        var since = BsyncFeedPosition.Begin(request.Since, requested, leaving, 0).Version;
        await using var command = Command(
            $"""
            SELECT [purged_through] FROM {_schema}.[feeds] WHERE [collection_key] = @collection AND [scope_key] = @scope;
            SELECT TOP (@take) d.[id], d.[version], d.[document]
            FROM {_schema}.[documents] d JOIN {_schema}.[feeds] f ON f.[feed_id] = d.[feed_id]
            WHERE f.[collection_key] = @collection AND f.[scope_key] = @scope AND d.[version] > @since
            ORDER BY d.[version];
            SELECT [purged_through], [sequence] FROM {_schema}.[feeds] WHERE [collection_key] = @collection AND [scope_key] = @scope;
            """,
            connection,
            null);
        command.Parameters.Add("@take", SqlDbType.Int).Value = limit + 1;
        AddFeedKey(command, context.Scope);
        command.Parameters.Add("@since", SqlDbType.BigInt).Value = since;
        long head = 0;

        var raw = new List<(string Id, long Version, string Json)>();
        long purgedThrough = 0;
        long floor = 0;
        var full = false;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                floor = reader.GetInt64(0);
            }

            await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
            var bytes = 0L;
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var json = reader.GetString(2);
                bytes += Encoding.UTF8.GetByteCount(json);
                if (raw.Count > 0 && raw.Count <= limit && bytes > _options.MaxPageBytes)
                {
                    full = true; // P2: the page is full by size; the rest follows in the next page
                    break;
                }

                raw.Add((reader.GetString(0), reader.GetInt64(1), json));
            }

            if (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false) && await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                purgedThrough = reader.GetInt64(0);
                head = reader.GetInt64(1);
            }
        }

        requested.CheckHorizon(purgedThrough);
        var from = BsyncFeedPosition.Begin(request.Since, requested, leaving, floor);
        var hasMore = full || raw.Count > limit;
        if (raw.Count > limit)
        {
            raw.RemoveAt(raw.Count - 1);
        }

        // Under locking READ COMMITTED a row updated during the scan can be read at its old and its new version; keep
        // the newest (ADR-014). Under READ_COMMITTED_SNAPSHOT the statement reads one snapshot and this does nothing.
        var newest = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < raw.Count; i++)
        {
            newest[raw[i].Id] = i;
        }

        var page = new List<BsyncRemoteChange<TDocument>>(raw.Count);
        for (var i = 0; i < raw.Count; i++)
        {
            if (newest[raw[i].Id] != i)
            {
                continue;
            }

            var document = Deserialize(raw[i].Json);
            if (_options.CanRead?.Invoke(context, document) ?? true)
            {
                page.Add(new BsyncRemoteChange<TDocument>(document, raw[i].Version));
            }
        }

        var position = from.After(raw.Count, raw.Count > 0 ? raw[^1].Version : 0);
        BsyncAuthorityMetrics.RecordVersionsBehind("mssql", head, position.Version);
        return new BsyncPullResult<TDocument>(page, FormatCheckpoint(context, position), hasMore) { Features = [BsyncFeatures.Groups, BsyncFeatures.Limits, BsyncFeatures.ServerTime, BsyncFeatures.Retention], Limits = new BsyncLimits(_options.MaxOperationsPerPush, _options.MaxPageSize), ServerTime = _physical.NowMilliseconds(), RetentionHorizon = purgedThrough };
    }

    /// <inheritdoc />
    public Task<BsyncPushResult<TDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<TDocument> request, CancellationToken cancellationToken = default) =>
        PushAsync(context, request, transaction: null, cancellationToken);

    /// <summary>
    /// Decides each operation and returns one outcome per operation, in order. With <paramref name="transaction"/>, the
    /// writes enlist in the caller's transaction, which the caller commits (then calls <see cref="NotifyCommitted"/>) or
    /// rolls back; the authority never ends it.
    /// </summary>
    /// <exception cref="BsyncTransportException">The request exceeds <see cref="Limits"/>, or the database is unavailable.</exception>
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
            (connection, active) => PushCoreAsync(connection, active, transaction is not null, context, request.Operations, request.AcceptsHidden, touched => principals = touched, ended, cancellationToken),
            cancellationToken)).ConfigureAwait(false);

        var committed = request.Operations
            .Zip(outcomes)
            .Where(pair => pair.Second is { Kind: BsyncPushOutcomeKind.Accepted, IsDuplicate: false })
            .Select(pair => pair.First.DocumentId)
            .ToList();
        if (committed.Count > 0 && transaction is null)
        {
            Raise(new BsyncAuthorityCommit(context.Scope, committed) { Principals = principals });
        }

        BsyncOperationFailures.Report(outcomes);
        return new BsyncPushResult<TDocument>(outcomes);
    }

    /// <inheritdoc />
    public Task<BsyncPublishResult> UpsertAsync(string scope, TDocument document, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        return PublishAsync([scope], transaction, (write, ct) => PublishOneAsync(write, document, null, ct), [document.Id], cancellationToken);
    }

    /// <summary>
    /// Acquires this collection/scope's feed lock in the caller's transaction before domain rows are read or changed.
    /// Use the same feed-before-domain order as replication handlers. For multiple feeds, establish one application-wide
    /// collection/scope order and acquire all locks in that order. No publication, commit or notification occurs here.
    /// The transaction must use this authority's database and a supported isolation level.
    /// </summary>
    public Task AcquirePublicationLockAsync(string scope, DbTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (!BsyncIds.IsValid(scope)) throw new ArgumentException("Scope must be a valid identifier.", nameof(scope));
        return InTransactionAsync(transaction, async (connection, active) =>
        {
            _ = await LockFeedAsync(connection, active, scope, cancellationToken).ConfigureAwait(false);
            return true;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<BsyncPublishResult> DeleteAsync(string scope, string id, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        return PublishAsync([scope], transaction, (write, ct) => DeleteOneAsync(write, id, null, ct), [id], cancellationToken);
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
                var stored = await ReadFeedAsync(write, ct).ConfigureAwait(false);
                var keep = new HashSet<string>(StringComparer.Ordinal);
                var result = BsyncPublishResult.None;
                foreach (var document in list)
                {
                    if (!keep.Add(document.Id))
                    {
                        throw new ArgumentException($"The document '{document.Id}' is listed twice.", nameof(documents));
                    }

                    result = result.Add(await PublishOneAsync(write, document, stored.GetValueOrDefault(document.Id), ct).ConfigureAwait(false));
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
            null,
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<BsyncPublishResult> PublishAsync(TDocument document, IEnumerable<string> scopes, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(scopes);
        return PublishAsync([.. scopes], transaction, (write, ct) => PublishOneAsync(write, document, null, ct), [document.Id], cancellationToken);
    }

    /// <inheritdoc />
    public async Task<BsyncStoredDocument<TDocument>?> GetAsync(BsyncCallContext context, string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(id);
        Scope(context);
        var rules = _options.Rules;
        var principal = rules is null ? _principalKey?.Invoke(context) : null;
        if (rules is null && _principalKey is not null && !BsyncIds.IsValid(principal)) return null;
        var membership = rules is not null || _principalKey is null ? "" : $"AND EXISTS (SELECT 1 FROM {_schema}.[document_access] a WHERE a.[feed_id]=d.[feed_id] AND a.[id_key]=d.[id_key] AND a.[principal_key]=@principal AND a.[granted]=1)";
        var buckets = rules is null ? "" : $", (SELECT STRING_AGG(CONVERT(nvarchar(max), CAST(a.[principal_key] AS varbinary(512)), 2), ',') FROM {_schema}.[document_access] a WHERE a.[feed_id]=d.[feed_id] AND a.[id_key]=d.[id_key] AND a.[granted]=1)";
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = Command(
            $"""
            SELECT d.[version], d.[document]{buckets} FROM {_schema}.[documents] d JOIN {_schema}.[feeds] f ON f.[feed_id] = d.[feed_id]
            WHERE f.[collection_key] = @collection AND f.[scope_key] = @scope AND d.[id_key] = @id {membership}
            """,
            connection,
            null);
        AddFeedKey(command, context.Scope);
        if (rules is null && _principalKey is not null) command.Parameters.Add("@principal", SqlDbType.VarBinary, 512).Value = Key(principal!);
        command.Parameters.Add("@id", SqlDbType.VarBinary, 512).Value = Key(id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false) || (rules is not null && !rules.Admits(context, Buckets(reader, 2))))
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
        if (rules is null && _principalKey is not null && !BsyncIds.IsValid(principal)) return [];

        // C1: with rules or CanRead the page is filtered after reading, so it may be short. It is empty only at the end:
        // a read whose rows were all filtered out reads on from the last row it saw.
        var membership = rules is not null || _principalKey is null ? "" : $"AND EXISTS (SELECT 1 FROM {_schema}.[document_access] a WHERE a.[feed_id]=d.[feed_id] AND a.[id_key]=d.[id_key] AND a.[principal_key]=@principal AND a.[granted]=1)";
        var buckets = rules is null ? "" : $", (SELECT STRING_AGG(CONVERT(nvarchar(max), CAST(a.[principal_key] AS varbinary(512)), 2), ',') FROM {_schema}.[document_access] a WHERE a.[feed_id]=d.[feed_id] AND a.[id_key]=d.[id_key] AND a.[granted]=1)";
        var take = Math.Min(limit, _options.MaxPageSize);
        var after = afterId is null ? null : Key(afterId);
        var page = new List<BsyncStoredDocument<TDocument>>();
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        while (true)
        {
            await using var command = Command(
                $"""
                SELECT TOP (@take) d.[version], d.[document], d.[id_key]{buckets} FROM {_schema}.[documents] d JOIN {_schema}.[feeds] f ON f.[feed_id] = d.[feed_id]
                WHERE f.[collection_key] = @collection AND f.[scope_key] = @scope AND d.[deleted] = 0 AND (@after IS NULL OR d.[id_key] > @after) {membership}
                ORDER BY d.[id_key]
                """,
                connection,
                null);
            command.Parameters.Add("@take", SqlDbType.Int).Value = take;
            AddFeedKey(command, context.Scope);
            if (rules is null && _principalKey is not null) command.Parameters.Add("@principal", SqlDbType.VarBinary, 512).Value = Key(principal!);
            command.Parameters.Add("@after", SqlDbType.VarBinary, 512).Value = after is null ? DBNull.Value : after;
            var read = 0;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    read++;
                    after = reader.GetFieldValue<byte[]>(2);
                    if (rules is not null && !rules.Admits(context, Buckets(reader, 3)))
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

    /// <summary>
    /// Removes tombstones of <paramref name="scope"/> at or below <paramref name="throughVersion"/> and raises its retention
    /// horizon (reset reason <c>expired</c> for older checkpoints; <c>base-expired</c> for edits based on purged documents).
    /// </summary>
    /// <returns>The number of tombstones removed.</returns>
    /// <remarks>
    /// Purges in batches of at most 1,000 rows per table, each in a transaction of its own that holds the feed's lock and
    /// raises the horizon over what it removed, so a large purge delays the feed's pushes by one batch at a time and never
    /// locks a whole table.
    /// </remarks>
    public async Task<int> PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);

        // Tombstones first, in version order: each batch continues after the last version the previous one removed, so
        // the documents kept below it are read once, not once per batch.
        var total = 0;
        long after = 0;
        long through;
        while (true)
        {
            var (removed, last, horizon) = await PurgeBatchAsync(
                scope,
                $"""
                DECLARE @through bigint = CASE WHEN @requested < @sequence THEN @requested ELSE @sequence END;
                DECLARE @gone TABLE ([version] bigint NOT NULL);
                WITH [batch] AS (
                    SELECT TOP (@batch) [version] FROM {_schema}.[documents]
                    WHERE [feed_id] = @feed AND [deleted] = 1 AND [version] > @after AND [version] <= @through
                    ORDER BY [version])
                DELETE FROM [batch] OUTPUT deleted.[version] INTO @gone;
                UPDATE {_schema}.[feeds] SET [purged_through] = CASE WHEN [purged_through] > @through THEN [purged_through] ELSE @through END
                WHERE [feed_id] = @feed;
                SELECT COUNT(*), ISNULL(MAX([version]), 0), @through FROM @gone;
                """,
                command =>
                {
                    command.Parameters.Add("@requested", SqlDbType.BigInt).Value = throughVersion;
                    command.Parameters.Add("@after", SqlDbType.BigInt).Value = after;
                },
                reader => (reader.GetInt32(0), reader.GetInt64(1), reader.GetInt64(2)),
                cancellationToken).ConfigureAwait(false) ?? (-1, 0L, 0L);
            if (removed < 0)
            {
                return total;
            }

            total += removed;
            (after, through) = (last, horizon);
            if (removed < PurgeBatchSize)
            {
                break;
            }
        }

        // Then, once, rows of purged documents and revocations no checkpoint at or above the new horizon can still need
        // (P5), in key order, each batch continuing after the last row the previous one removed.
        var principal = Array.Empty<byte>();
        long version = -1;
        while (true)
        {
            var (compacted, lastPrincipal, lastVersion) = await PurgeBatchAsync(
                scope,
                $"""
                DECLARE @gone TABLE ([principal_key] varbinary(512) NOT NULL, [version] bigint NOT NULL);
                WITH [batch] AS (
                    SELECT TOP (@batch) a.[principal_key], a.[version] FROM {_schema}.[document_access] a
                    WHERE a.[feed_id] = @feed AND (a.[principal_key] > @principal OR (a.[principal_key] = @principal AND a.[version] > @version))
                      AND ((a.[granted] = 0 AND a.[version] <= @through)
                        OR NOT EXISTS (SELECT 1 FROM {_schema}.[documents] d WHERE d.[feed_id] = a.[feed_id] AND d.[id_key] = a.[id_key]))
                    ORDER BY a.[principal_key], a.[version])
                DELETE FROM [batch] OUTPUT deleted.[principal_key], deleted.[version] INTO @gone;
                SELECT TOP (1) (SELECT COUNT(*) FROM @gone), [principal_key], [version] FROM @gone ORDER BY [principal_key] DESC, [version] DESC;
                """,
                command =>
                {
                    command.Parameters.Add("@through", SqlDbType.BigInt).Value = through;
                    command.Parameters.Add("@principal", SqlDbType.VarBinary, 512).Value = principal;
                    command.Parameters.Add("@version", SqlDbType.BigInt).Value = version;
                },
                reader => (reader.GetInt32(0), (byte[])reader[1], reader.GetInt64(2)),
                cancellationToken).ConfigureAwait(false) ?? (0, [], 0L);
            if (compacted < PurgeBatchSize)
            {
                return total;
            }

            (principal, version) = (lastPrincipal, lastVersion);
        }
    }

    // Runs one purge batch in a transaction of its own that holds the feed's lock (@feed and @sequence are set before
    // sql runs); default when the scope has no feed or sql selects no row.
    private Task<T?> PurgeBatchAsync<T>(string scope, string sql, Action<SqlCommand> parameters, Func<SqlDataReader, T> read, CancellationToken cancellationToken)
        where T : struct =>
        InTransactionAsync<T?>(
            null,
            async (connection, transaction) =>
            {
                await using var command = Command(
                    $"""
                    DECLARE @feed bigint, @sequence bigint;
                    SELECT @feed = [feed_id], @sequence = [sequence] FROM {_schema}.[feeds] WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                    WHERE [collection_key] = @collection AND [scope_key] = @scope;
                    IF @feed IS NOT NULL
                    BEGIN
                    {sql}
                    END
                    """,
                    connection,
                    transaction);
                AddFeedKey(command, scope);
                command.Parameters.Add("@batch", SqlDbType.Int).Value = PurgeBatchSize;
                parameters(command);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? read(reader) : null;
            },
            cancellationToken);

    /// <summary>
    /// Runs <paramref name="sql"/>, a <c>DELETE TOP (@batch)</c>, until it removes fewer than <see cref="PurgeBatchSize"/>
    /// rows, each statement committing on its own.
    /// </summary>
    /// <returns>The number of rows removed.</returns>
    private async Task<int> DeleteInBatchesAsync(string sql, Action<SqlCommand> parameters, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        var total = 0;
        while (true)
        {
            await using var command = Command(sql, connection, null);
            parameters(command);
            command.Parameters.Add("@batch", SqlDbType.Int).Value = PurgeBatchSize;
            var removed = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            total += removed;
            if (removed < PurgeBatchSize)
            {
                return total;
            }
        }
    }

    /// <summary>
    /// Runs <paramref name="sql"/>, a delete of at most <c>@batch</c> rows that selects how many it removed and the
    /// position to continue from (<c>@position</c>, starting at <paramref name="start"/>), until it removes fewer than
    /// <see cref="PurgeBatchSize"/>, each statement committing on its own.
    /// </summary>
    /// <returns>The number of rows removed.</returns>
    private async Task<int> DeleteInBatchesAsync(string sql, Action<SqlCommand> parameters, SqlDbType position, object start, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        var total = 0;
        var from = start;
        while (true)
        {
            await using var command = Command(sql, connection, null);
            parameters(command);
            command.Parameters.Add("@batch", SqlDbType.Int).Value = PurgeBatchSize;
            command.Parameters.Add("@position", position).Value = from;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            var removed = reader.GetInt32(0);
            total += removed;
            if (removed < PurgeBatchSize)
            {
                return total;
            }

            from = reader.GetValue(1);
        }
    }

    /// <summary>Removes receipts of operations of <paramref name="scope"/> accepted at or below <paramref name="throughVersion"/>.</summary>
    /// <remarks>Keep receipts longer than any replica may stay offline; see docs/guide.md#disaster-recovery-and-stuck-replicas.</remarks>
    /// <returns>The number of receipts removed.</returns>
    public Task<int> PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return DeleteInBatchesAsync(
            $"""
            DELETE TOP (@batch) r FROM {_schema}.[receipts] r JOIN {_schema}.[feeds] f ON f.[feed_id] = r.[feed_id]
            WHERE f.[collection_key] = @collection AND f.[scope_key] = @scope AND r.[kind] = 0 AND r.[version] <= @through
            """,
            command =>
            {
                AddFeedKey(command, scope);
                command.Parameters.Add("@through", SqlDbType.BigInt).Value = throughVersion;
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<int> PurgeReceiptsOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default) =>
        // In age order, each batch continuing from the age the previous one ended at, so receipts of other collections
        // in the range are passed once, not once per batch.
        DeleteInBatchesAsync(
            $"""
            DECLARE @gone TABLE ([created_at] datetime2(3) NOT NULL);
            DELETE r OUTPUT deleted.[created_at] INTO @gone
            FROM {_schema}.[receipts] r
            JOIN (SELECT TOP (@batch) o.[feed_id], o.[operation_key] FROM {_schema}.[receipts] o JOIN {_schema}.[feeds] f ON f.[feed_id] = o.[feed_id]
                  WHERE f.[collection_key] = @collection AND o.[created_at] < @cutoff AND o.[created_at] >= @position
                  ORDER BY o.[created_at]) b ON b.[feed_id] = r.[feed_id] AND b.[operation_key] = r.[operation_key];
            SELECT COUNT(*), MAX([created_at]) FROM @gone;
            """,
            command =>
            {
                command.Parameters.Add("@collection", SqlDbType.VarBinary, 512).Value = _collectionKey;
                command.Parameters.Add("@cutoff", SqlDbType.DateTime2).Value = cutoff.UtcDateTime;
            },
            SqlDbType.DateTime2,
            DateTime.MinValue,
            cancellationToken);

    /// <inheritdoc />
    public async Task RecordHeadsAsync(DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = Command(
            $"""
            INSERT INTO {_schema}.[head_samples] ([feed_id], [recorded_at], [version])
            SELECT f.[feed_id], @at, f.[sequence] FROM {_schema}.[feeds] f
            WHERE f.[collection_key] = @collection
              AND NOT EXISTS (SELECT 1 FROM {_schema}.[head_samples] h WHERE h.[feed_id] = f.[feed_id] AND h.[recorded_at] = @at)
            """,
            connection,
            null);
        command.Parameters.Add("@collection", SqlDbType.VarBinary, 512).Value = _collectionKey;
        command.Parameters.Add("@at", SqlDbType.DateTime2).Value = at.UtcDateTime;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, long>> GetHeadsAtAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = Command(
            $"""
            SELECT f.[scope], s.[version] FROM {_schema}.[feeds] f
            CROSS APPLY (SELECT TOP (1) h.[version] FROM {_schema}.[head_samples] h WHERE h.[feed_id] = f.[feed_id] AND h.[recorded_at] <= @cutoff ORDER BY h.[recorded_at] DESC) s
            WHERE f.[collection_key] = @collection
            """,
            connection,
            null);
        command.Parameters.Add("@collection", SqlDbType.VarBinary, 512).Value = _collectionKey;
        command.Parameters.Add("@cutoff", SqlDbType.DateTime2).Value = cutoff.UtcDateTime;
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
            $"""
            DECLARE @gone TABLE ([feed_id] bigint NOT NULL);
            WITH [batch] AS (
                SELECT TOP (@batch) h.[feed_id] FROM {_schema}.[head_samples] h
                WHERE h.[feed_id] >= @position AND h.[recorded_at] < @before
                  AND h.[feed_id] IN (SELECT f.[feed_id] FROM {_schema}.[feeds] f WHERE f.[collection_key] = @collection)
                  AND h.[recorded_at] < (SELECT MAX(k.[recorded_at]) FROM {_schema}.[head_samples] k WHERE k.[feed_id] = h.[feed_id] AND k.[recorded_at] <= @before)
                ORDER BY h.[feed_id], h.[recorded_at])
            DELETE FROM [batch] OUTPUT deleted.[feed_id] INTO @gone;
            SELECT COUNT(*), MAX([feed_id]) FROM @gone;
            """,
            command =>
            {
                command.Parameters.Add("@collection", SqlDbType.VarBinary, 512).Value = _collectionKey;
                command.Parameters.Add("@before", SqlDbType.DateTime2).Value = before.UtcDateTime;
            },
            SqlDbType.BigInt,
            0L,
            cancellationToken);

    /// <inheritdoc />
    public async Task<IAsyncDisposable?> TryAcquireRetentionLeaseAsync(CancellationToken cancellationToken = default)
    {
        // A session-owned application lock on a dedicated connection: one runner per collection and schema (P4).
        var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var command = Command(
                "DECLARE @result int; EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0; SELECT @result;",
                connection,
                null);
            command.Parameters.Add("@resource", SqlDbType.NVarChar, 255).Value = RetentionResource;
            if ((int)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))! >= 0)
            {
                return new RetentionLease(connection, RetentionResource);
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

    private string RetentionResource => $"bsync-retention-{_options.Schema}-{Convert.ToHexString(SHA256.HashData(_collectionKey))[..32]}";

    private sealed class RetentionLease(SqlConnection connection, string resource) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new SqlCommand("EXEC sp_releaseapplock @Resource = @resource, @LockOwner = 'Session'", connection);
                command.Parameters.Add("@resource", SqlDbType.NVarChar, 255).Value = resource;
                await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            finally
            {
                await connection.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Starts a new epoch after the database was restored from a backup: every checkpoint issued before gets
    /// <c>reset-required</c> (<c>epoch</c>), and every feed, including feeds created later, continues above
    /// <paramref name="versionFloor"/>, which must be at or above any version the lost history may have issued. Affects
    /// every collection in the schema and every instance (they re-read the epoch on their next pull).
    /// </summary>
    public async Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(versionFloor);
        var epoch = BsyncSqlServerSchema.NewEpoch();
        await InTransactionAsync(
            null,
            async (connection, transaction) =>
            {
                await using var command = Command(
                    $"""
                    UPDATE {_schema}.[feeds] WITH (TABLOCKX) SET [sequence] = @floor WHERE [sequence] < @floor;
                    UPDATE {_schema}.[meta] SET [value] = @epoch WHERE [key] = 'epoch';
                    UPDATE {_schema}.[meta] SET [value] = CAST(@floor AS nvarchar(40))
                    WHERE [key] = 'version_floor' AND CAST([value] AS bigint) < @floor;
                    """,
                    connection,
                    transaction);
                command.Parameters.Add("@floor", SqlDbType.BigInt).Value = versionFloor;
                command.Parameters.Add("@epoch", SqlDbType.NVarChar, 400).Value = epoch;
                return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        _epoch = epoch;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, long>> GetFeedHeadsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = Command($"SELECT [scope], [sequence] FROM {_schema}.[feeds] WHERE [collection_key] = @collection", connection, null);
        command.Parameters.Add("@collection", SqlDbType.VarBinary, 512).Value = _collectionKey;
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
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = Command(
            $"""
            SELECT f.[scope], f.[sequence], f.[purged_through],
                   COUNT_BIG(CASE WHEN r.[kind] = 0 THEN 1 END), COUNT_BIG(CASE WHEN r.[kind] = 1 THEN 1 END), COUNT_BIG(CASE WHEN r.[kind] = 2 THEN 1 END)
            FROM {_schema}.[feeds] f LEFT JOIN {_schema}.[receipts] r ON r.[feed_id] = f.[feed_id]
            WHERE f.[collection_key] = @collection
            GROUP BY f.[scope], f.[sequence], f.[purged_through]
            ORDER BY f.[scope]
            """,
            connection,
            null);
        command.Parameters.Add("@collection", SqlDbType.VarBinary, 512).Value = _collectionKey;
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
        ArgumentNullException.ThrowIfNull(scope);
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = Command($"SELECT [sequence] FROM {_schema}.[feeds] WHERE [collection_key] = @collection AND [scope_key] = @scope", connection, null);
        AddFeedKey(command, scope);
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is long sequence ? sequence : 0;
    }

    /// <summary>Stops polling for commits by other processes.</summary>
    public async ValueTask DisposeAsync()
    {
        Task? poller;
        lock (_pollGate)
        {
            _polling?.Cancel();
            poller = _poller;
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
    }

    // P3: reads only the feeds whose rowversion changed since the last tick, below MIN_ACTIVE_ROWVERSION() so a change
    // that commits late is still seen on a later tick; the cost follows the feeds that changed, not every feed.
    private async Task PollAsync(CancellationToken stopping)
    {
        byte[]? last = null;
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await using var connection = await OpenAsync(stopping).ConfigureAwait(false);
                await using var command = Command(
                    $"""
                    DECLARE @active binary(8) = MIN_ACTIVE_ROWVERSION();
                    SELECT [scope] FROM {_schema}.[feeds] WHERE @last IS NOT NULL AND [collection_key] = @collection AND [changed] >= @last AND [changed] < @active;
                    SELECT @active;
                    """,
                    connection,
                    null);
                command.Parameters.Add("@collection", SqlDbType.VarBinary, 512).Value = _collectionKey;
                command.Parameters.Add("@last", SqlDbType.Binary, 8).Value = (object?)last ?? DBNull.Value;
                var changed = new List<string>();
                await using (var reader = await command.ExecuteReaderAsync(stopping).ConfigureAwait(false))
                {
                    while (await reader.ReadAsync(stopping).ConfigureAwait(false))
                    {
                        changed.Add(reader.GetString(0));
                    }

                    await reader.NextResultAsync(stopping).ConfigureAwait(false);
                    await reader.ReadAsync(stopping).ConfigureAwait(false);
                    last = (byte[])reader[0];
                }

                foreach (var scope in changed)
                {
                    Raise(new BsyncAuthorityCommit(scope, []) { IsRemote = true });
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // Hints are best effort (protocol §8): try again on the next tick; clients reconcile on their own schedule.
                _options.Logger?.LogWarning(error, "Bsync could not poll the feeds of collection {Collection} for commits.", _options.Collection);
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

    private async Task<List<BsyncPushOutcome<TDocument>>> PushCoreAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        bool callerOwned,
        BsyncCallContext context,
        IReadOnlyList<BsyncPushOperation<TDocument>> operations,
        bool acceptsHidden,
        Action<HashSet<string>?> touched,
        IReadOnlyDictionary<string, BsyncTransactionEndedException<TDocument>> ended,
        CancellationToken cancellationToken)
    {
        var outcomes = new BsyncPushOutcome<TDocument>[operations.Count];

        // 1. Protocol checks that need no state (protocol §4 step 1), in decision order: independent operations, then
        //    dependency groups. Each document is serialized once.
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
        var state = await LoadAsync(connection, transaction, callerOwned, context.Scope, [.. slots.Where(s => s is not null).Select(s => s!)], cancellationToken).ConfigureAwait(false);
        var batch = new WriteBatch(state.Sequence);
        var write = new WriteScope(connection, transaction, context, state.Feed, state.PurgedThrough, batch.NextVersion) { Ended = ended };

        // A write handler may publish into this feed in this transaction: the publisher then takes its versions from this
        // batch (ActivePush). Reset when this method returns, also by an exception.
        var push = _options.WriteHandler is null ? null : new ActivePush(this, transaction, context.Scope, state.Feed, state.PurgedThrough, batch.NextVersion, inRequest);
        CurrentPush.Value = push;

        // 3. Decide in memory (the write handler, if any, runs here in the transaction).
        foreach (var i in independent)
        {
            if (slots[i] is { } slot)
            {
                outcomes[i] = Visible(context, acceptsHidden, await ApplyAsync(write, slot, state, batch, cancellationToken).ConfigureAwait(false));
            }
        }

        // Dependency groups (protocol §4.1): all members commit, or none. The members' pending rows are dropped (and a
        // savepoint undoes a write handler's work) when one member is not accepted; the failed members' decisions are
        // then recorded again.
        foreach (var members in validGroups)
        {
            var mark = batch.Mark();
            if (_options.WriteHandler is not null)
            {
                transaction.Save(GroupSavepoint);
            }

            var decided = new List<BsyncPushOutcome<TDocument>>(members.Count);
            foreach (var i in members)
            {
                decided.Add(slots[i] is { } slot ? await ApplyAsync(write, slot, state, batch, cancellationToken).ConfigureAwait(false) : outcomes[i]);
            }

            if (decided.All(o => o.Kind == BsyncPushOutcomeKind.Accepted))
            {
                for (var m = 0; m < members.Count; m++)
                {
                    outcomes[members[m]] = Visible(context, acceptsHidden, decided[m]);
                }

                continue;
            }

            batch.Reset(mark);
            if (_options.WriteHandler is not null)
            {
                transaction.Rollback(GroupSavepoint);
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
        await WriteAsync(connection, transaction, callerOwned, state.Feed, batch, cancellationToken).ConfigureAwait(false);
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

    private async Task<FeedState> LoadAsync(SqlConnection connection, SqlTransaction transaction, bool callerOwned, string scope, List<Slot> slots, CancellationToken cancellationToken)
    {
        var sql = new StringBuilder();
        if (!callerOwned && _options.LockTimeout > TimeSpan.Zero)
        {
            // Reset in WriteAsync; a failed request discards the connection's session state with the pool's reset.
            sql.Append(CultureInfo.InvariantCulture, $"SET LOCK_TIMEOUT {(long)_options.LockTimeout.TotalMilliseconds};\n");
        }

        sql.Append(LockFeedSql);
        sql.Append(
            $"""

            SELECT r.[operation_key], r.[fingerprint], r.[kind], r.[version], r.[error_code], r.[message], r.[document], r.[arguments]
            FROM {_schema}.[receipts] r JOIN @operations o ON o.[k] = r.[operation_key] WHERE r.[feed_id] = @feed;
            SELECT d.[id], d.[version], d.[document]
            FROM {_schema}.[documents] d JOIN @ids i ON i.[k] = d.[id_key] WHERE d.[feed_id] = @feed;
            """);
        if (_readers is not null)
        {
            sql.Append(
                $"""

                SELECT a.[id], a.[principal_key]
                FROM {_schema}.[document_access] a JOIN @ids i ON i.[k] = a.[id_key] WHERE a.[feed_id] = @feed AND a.[granted] = 1;
                """);
        }

        await using var command = Command(sql.ToString(), connection, transaction);
        AddFeedKey(command, scope);
        command.Parameters.Add("@collectionName", SqlDbType.NVarChar, 256).Value = _options.Collection;
        command.Parameters.Add("@scopeName", SqlDbType.NVarChar, 256).Value = scope;
        AddKeys(command, "@operations", slots.Select(s => s.Operation.OperationId));
        AddKeys(command, "@ids", slots.Select(s => s.Operation.DocumentId));

        var state = new FeedState();
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        (state.Feed, state.Sequence, state.PurgedThrough) = (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));

        await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            state.Receipts[Encoding.BigEndianUnicode.GetString((byte[])reader[0])] = new StoredReceipt(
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
                (state.Granted.TryGetValue(id, out var set) ? set : state.Granted[id] = new HashSet<string>(StringComparer.Ordinal))
                    .Add(Encoding.BigEndianUnicode.GetString((byte[])reader[1]));
            }
        }

        BsyncAuthorityMetrics.RecordLockWait("mssql", started);
        return state;
    }

    private async Task<BsyncPushOutcome<TDocument>> ApplyAsync(WriteScope write, Slot slot, FeedState state, WriteBatch batch, CancellationToken cancellationToken)
    {
        var operation = slot.Operation;
        if (state.Receipts.TryGetValue(operation.OperationId, out var receipt))
        {
            // A replay returns the stored outcome; nothing is decided again and the write handler is not called (I04, I11).
            if (!Matches(receipt.Fingerprint, slot))
            {
                return BsyncPushOutcome<TDocument>.Rejected(operation.OperationId, BsyncPushErrorCodes.OperationIdReused, "The operation id was already used for a different request.");
            }

            return new BsyncPushOutcome<TDocument>(operation.OperationId, receipt.Kind)
            {
                Version = receipt.Version,
                ErrorCode = receipt.ErrorCode,
                Message = receipt.Message,
                Arguments = receipt.Arguments is { } arguments ? JsonSerializer.Deserialize(arguments, BsyncSqlServerJson.Default.DictionaryStringString) : null,

                // P5: an accepted receipt keeps no copy of a document stored exactly as submitted; the same request
                // (same fingerprint) carries it again.
                Document = receipt.Document is { } stored ? Deserialize(stored)
                    : receipt.Kind == BsyncPushOutcomeKind.Accepted ? Deserialize(slot.Json)
                    : null,
                IsDuplicate = true,
            };
        }

        var outcome = await DecideAsync(write, slot, state, batch, cancellationToken).ConfigureAwait(false);
        if (outcome.Kind != BsyncPushOutcomeKind.RetryLater)
        {
            batch.Receipts.Add(Receipt(slot, outcome));
        }

        return outcome;
    }

    private async Task<BsyncPushOutcome<TDocument>> DecideAsync(WriteScope write, Slot slot, FeedState state, WriteBatch batch, CancellationToken cancellationToken)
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
                ? !rules.Admits(write.Context, granted)
                : _principalKey!(write.Context) is not { } key || !granted.Contains(key)))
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
            permitted = _options.CanWrite is not { } canWrite || canWrite(write.Context, operation, current?.Document);
        }
        catch (Exception failure) when (IsDeterministic(failure))
        {
            return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
        }

        if (!permitted)
        {
            return BsyncPushOutcome<TDocument>.Rejected(opId, BsyncPushErrorCodes.Forbidden);
        }

        if (_options.Rules?.CheckWrite(write.Context, operation, IsDeterministic) is { } outside)
        {
            return outside;
        }

        if (BsyncReaderChanges.Check(write.Context, operation, current?.Document, granted, _readers, _options.CanChangeReaders, IsDeterministic) is { } refused)
        {
            return refused;
        }

        string? invalid;
        try
        {
            invalid = _options.Validator?.Invoke(write.Context, operation, current?.Document);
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
        if (_options.WriteHandler is { } handler)
        {
            write.Transaction.Save(OperationSavepoint);
            var offered = operation with { Document = Deserialize(slot.Json) };
            var copy = current is null ? null : new BsyncStoredDocument<TDocument>(Deserialize(stored.Json), current.Version);
            BsyncWriteDecision<TDocument>? decision;
            if (write.Ended?.TryGetValue(opId, out var ended) == true)
            {
                decision = ended.Decision;
                if (decision is null)
                {
                    return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, ended.Failure);
                }
            }
            else try
            {
                decision = await handler.HandleAsync(new BsyncWriteContext<TDocument>(write.Context, offered, copy, write.Connection, write.Transaction), cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("The write handler returned no decision.");
                if (decision.Kind == BsyncWriteDecisionKind.Accept && write.Transaction.Connection is null)
                {
                    // Otherwise the next operation would be blamed for it.
                    throw new InvalidOperationException("The write handler accepted a write whose transaction had ended.");
                }
            }
            catch (Exception failure) when (IsDeterministic(failure) || IsConstraintViolation(failure))
            {
                // A3: undo whatever the handler wrote, and reject this operation only.
                Undo(write, opId, failure, null, cancellationToken);
                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure);
            }

            switch (decision.Kind)
            {
                case BsyncWriteDecisionKind.Accept:
                    if (!string.Equals(decision.Document!.Id, operation.DocumentId, StringComparison.Ordinal))
                    {
                        var different = new InvalidOperationException("The write handler accepted a document with a different id.");
                        Undo(write, opId, different, null, cancellationToken);
                        return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, different);
                    }

                    canonical = Serialize(decision.Document);
                    break;

                case BsyncWriteDecisionKind.Conflict:
                    Undo(write, opId, decision, cancellationToken);
                    if (current is null)
                    {
                        return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, new InvalidOperationException("The write handler answered a conflict for a document that does not exist."));
                    }

                    slot.OutcomeJson = stored.Json;
                    return BsyncPushOutcome<TDocument>.Conflict(opId, current.Version, current.Document);

                case BsyncWriteDecisionKind.Reject:
                    Undo(write, opId, decision, cancellationToken);
                    return BsyncOperationFailures.Checked(BsyncPushOutcome<TDocument>.Rejected(opId, decision.ErrorCode!, decision.Message) with { Arguments = decision.Arguments });

                default:
                    Undo(write, opId, decision, cancellationToken);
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
                if (_options.WriteHandler is not null)
                {
                    // The handler accepted, and its work is still inside the operation's savepoint: undo it with the write.
                    Undo(write, opId, failure, null, cancellationToken);
                }

                return BsyncOperationFailures.Reject<TDocument>(opId, BsyncPushErrorCodes.ServerError, failure); // A3
            }
        }

        var version = batch.NextVersion();
        batch.Documents.Add(new DocumentRow(operation.DocumentId, version, accepted.Deleted, canonical));
        if (_readers is not null)
        {
            AddAccess(batch, operation.DocumentId, state.Granted.TryGetValue(operation.DocumentId, out var previous) ? previous : [], readers, version);
        }

        if (canonical != slot.Json)
        {
            slot.OutcomeJson = canonical; // a handler's canonical document differs from the request: the receipt keeps it
        }

        return BsyncPushOutcome<TDocument>.Accepted(opId, version, accepted);
    }

    private static void Undo(WriteScope write, string operationId, BsyncWriteDecision<TDocument> decision, CancellationToken cancellationToken) =>
        Undo(write, operationId, new InvalidOperationException("The write handler's work ended the push's transaction."), decision, cancellationToken);

    /// <summary>
    /// Undoes what the operation's write handler wrote. SQL Server ends the whole transaction on some errors (one raised in
    /// a trigger, or any with XACT_ABORT): then there is no savepoint left, and the push runs again without this handler
    /// call (<see cref="BsyncOperationFailures.PushAsync"/>). With the connection gone, everything is resent.
    /// </summary>
    private static void Undo(WriteScope write, string operationId, Exception failure, BsyncWriteDecision<TDocument>? decision, CancellationToken cancellationToken)
    {
        try
        {
            write.Transaction.Rollback(OperationSavepoint);
        }
        catch (Exception undo) when (undo is InvalidOperationException or DbException)
        {
            cancellationToken.ThrowIfCancellationRequested(); // the caller's cancellation is no outage
            throw write.Connection.State != ConnectionState.Open || IsTransient(undo)
                ? Unavailable(failure)
                : new BsyncTransactionEndedException<TDocument>(operationId, failure, decision);
        }
    }

    private static ReceiptRow Receipt(Slot slot, BsyncPushOutcome<TDocument> outcome) =>
        new(
            slot.Operation.OperationId,
            slot.Fingerprint,
            (short)outcome.Kind,
            outcome.Version,
            outcome.ErrorCode,
            outcome.Message,
            outcome.Document is null ? null : slot.OutcomeJson, // P5: an accepted request carries its own document
            outcome.Arguments is { Count: > 0 } arguments
                ? JsonSerializer.Serialize(new Dictionary<string, string>(arguments, StringComparer.Ordinal), BsyncSqlServerJson.Default.DictionaryStringString)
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

    private async Task WriteAsync(SqlConnection connection, SqlTransaction transaction, bool callerOwned, long feed, WriteBatch batch, CancellationToken cancellationToken)
    {
        var sql = new StringBuilder();
        if (batch.Documents.Count > 0)
        {
            sql.Append(
                $"""
                UPDATE d SET [version] = r.[version], [deleted] = r.[deleted], [document] = r.[document]
                FROM {_schema}.[documents] d JOIN @documents r ON r.[id_key] = d.[id_key] WHERE d.[feed_id] = @feed;
                INSERT INTO {_schema}.[documents] ([feed_id], [id_key], [id], [version], [deleted], [document])
                SELECT @feed, r.[id_key], r.[id], r.[version], r.[deleted], r.[document] FROM @documents r
                WHERE NOT EXISTS (SELECT 1 FROM {_schema}.[documents] d WHERE d.[feed_id] = @feed AND d.[id_key] = r.[id_key]);

                """);
        }

        if (batch.Access.Count > 0)
        {
            sql.Append(AccessSql);
        }

        if (batch.Receipts.Count > 0)
        {
            sql.Append(
                $"""
                INSERT INTO {_schema}.[receipts] ([feed_id], [operation_key], [fingerprint], [kind], [version], [error_code], [message], [document], [arguments])
                SELECT @feed, [operation_key], [fingerprint], [kind], [version], [error_code], [message], [document], [arguments] FROM @receipts;

                """);
        }

        if (batch.Sequence != batch.StartSequence)
        {
            sql.Append($"UPDATE {_schema}.[feeds] SET [sequence] = @sequence WHERE [feed_id] = @feed;\n");
        }

        if (!callerOwned && _options.LockTimeout > TimeSpan.Zero)
        {
            sql.Append("SET LOCK_TIMEOUT -1;\n");
        }

        if (sql.Length == 0)
        {
            return;
        }

        await using var command = Command(sql.ToString(), connection, transaction);
        command.Parameters.Add("@feed", SqlDbType.BigInt).Value = feed;
        command.Parameters.Add("@sequence", SqlDbType.BigInt).Value = batch.Sequence;
        if (batch.Documents.Count > 0)
        {
            var rows = DocumentRowsTable();
            foreach (var row in batch.Documents)
            {
                rows.Rows.Add(Key(row.Id), row.Id, row.Version, row.Deleted, row.Json);
            }

            AddTable(command, "@documents", "document_rows", rows);
        }

        if (batch.Access.Count > 0)
        {
            AddAccessTable(command, batch.Access);
        }

        if (batch.Receipts.Count > 0)
        {
            var rows = new DataTable();
            rows.Columns.Add("operation_key", typeof(byte[]));
            rows.Columns.Add("fingerprint", typeof(string));
            rows.Columns.Add("kind", typeof(short));
            rows.Columns.Add("version", typeof(long));
            rows.Columns.Add("error_code", typeof(string));
            rows.Columns.Add("message", typeof(string));
            rows.Columns.Add("document", typeof(string));
            rows.Columns.Add("arguments", typeof(string));
            foreach (var row in batch.Receipts)
            {
                rows.Rows.Add(Key(row.OperationId), row.Fingerprint, row.Kind, (object?)row.Version ?? DBNull.Value, (object?)row.ErrorCode ?? DBNull.Value, (object?)row.Message ?? DBNull.Value, (object?)row.Document ?? DBNull.Value, (object?)row.Arguments ?? DBNull.Value);
            }

            AddTable(command, "@receipts", "receipt_rows", rows);
        }

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private string AccessSql =>
        $"""
        UPDATE a SET [version] = r.[version], [granted] = r.[granted]
        FROM {_schema}.[document_access] a JOIN @access r ON r.[id_key] = a.[id_key] AND r.[principal_key] = a.[principal_key] WHERE a.[feed_id] = @feed;
        INSERT INTO {_schema}.[document_access] ([feed_id], [principal_key], [version], [id_key], [id], [granted])
        SELECT @feed, r.[principal_key], r.[version], r.[id_key], r.[id], r.[granted] FROM @access r
        WHERE NOT EXISTS (SELECT 1 FROM {_schema}.[document_access] a WHERE a.[feed_id] = @feed AND a.[id_key] = r.[id_key] AND a.[principal_key] = r.[principal_key]);

        """;

    private void AddAccessTable(SqlCommand command, List<AccessRow> access)
    {
        var rows = new DataTable();
        rows.Columns.Add("id_key", typeof(byte[]));
        rows.Columns.Add("principal_key", typeof(byte[]));
        rows.Columns.Add("id", typeof(string));
        rows.Columns.Add("version", typeof(long));
        rows.Columns.Add("granted", typeof(bool));
        foreach (var row in access)
        {
            rows.Rows.Add(Key(row.Id), Key(row.Principal), row.Id, row.Version, row.Granted);
        }

        AddTable(command, "@access", "access_rows", rows);
    }

    private static DataTable DocumentRowsTable()
    {
        var rows = new DataTable();
        rows.Columns.Add("id_key", typeof(byte[]));
        rows.Columns.Add("id", typeof(string));
        rows.Columns.Add("version", typeof(long));
        rows.Columns.Add("deleted", typeof(bool));
        rows.Columns.Add("document", typeof(string));
        return rows;
    }

    /// <summary>The granted bucket keys aggregated as hexadecimal <c>principal_key</c> bytes (C1 direct reads).</summary>
    private static IEnumerable<string> Buckets(SqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? []
            : reader.GetString(ordinal).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(hex => Encoding.BigEndianUnicode.GetString(Convert.FromHexString(hex)));

    private void AddKeys(SqlCommand command, string name, IEnumerable<string> values)
    {
        var rows = new DataTable();
        rows.Columns.Add("k", typeof(byte[]));
        foreach (var value in values.Distinct(StringComparer.Ordinal))
        {
            rows.Rows.Add(Key(value));
        }

        AddTable(command, name, "key_list", rows);
    }

    private void AddTable(SqlCommand command, string name, string type, DataTable rows)
    {
        var parameter = command.Parameters.Add(name, SqlDbType.Structured);
        parameter.TypeName = $"{_schema}.[{type}]";
        parameter.Value = rows;
    }

    /// <summary>
    /// Runs a publisher write in each scope's feed, in one transaction (the caller's, if given). Feeds are locked in
    /// ordinal scope order, so concurrent fan-outs cannot deadlock on each other.
    /// </summary>
    private async Task<BsyncPublishResult> PublishAsync(
        IReadOnlyList<string> scopes,
        DbTransaction? transaction,
        Func<WriteScope, CancellationToken, Task<BsyncPublishResult>> publish,
        IReadOnlyList<string>? ids,
        CancellationToken cancellationToken)
    {
        var ordered = scopes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (ordered.Any(scope => !BsyncIds.IsValid(scope)))
        {
            throw new ArgumentException("Every scope must be a valid identifier.", nameof(scopes));
        }

        var changed = new List<string>();
        var result = await InTransactionAsync(
            transaction,
            async (connection, active) =>
            {
                var total = BsyncPublishResult.None;
                foreach (var scope in ordered)
                {
                    if (CurrentPush.Value is { } push && ReferenceEquals(push.Owner, this) && ReferenceEquals(push.Transaction, active) && string.Equals(push.Scope, scope, StringComparison.Ordinal))
                    {
                        // A write handler publishing into its own push's feed: the push holds the feed's lock and issues the
                        // versions, and writes the sequence once it has decided every operation.
                        var shared = new WriteScope(connection, active, BsyncCallContext.Anonymous with { Scope = scope }, push.Feed, push.PurgedThrough, push.NextVersion, push);
                        total = total.Add(await publish(shared, cancellationToken).ConfigureAwait(false));
                        continue;
                    }

                    var (feed, sequence, purgedThrough) = await LockFeedAsync(connection, active, scope, cancellationToken).ConfigureAwait(false);
                    var start = sequence;
                    var write = new WriteScope(connection, active, BsyncCallContext.Anonymous with { Scope = scope }, feed, purgedThrough, () => ++sequence);
                    total = total.Add(await publish(write, cancellationToken).ConfigureAwait(false));
                    if (sequence != start)
                    {
                        await AdvanceAsync(connection, active, feed, sequence, cancellationToken).ConfigureAwait(false);
                        changed.Add(scope);
                    }
                }

                return total;
            },
            cancellationToken).ConfigureAwait(false);

        if (transaction is null)
        {
            foreach (var scope in changed)
            {
                Raise(new BsyncAuthorityCommit(scope, ids ?? []));
            }
        }

        return result;
    }

    // Unchanged content (ignoring the timestamp) keeps its version, so rebuilding a projection adds no feed entries. Changed
    // content gets a timestamp after the stored one (IBsyncPublisher): a read-modify-publish never keeps the old one. A given
    // timestamp further ahead than MaxClockSkew is not kept (PublisherStamp), as a replica's write would be refused.
    private async Task<BsyncPublishResult> PublishOneAsync(WriteScope write, TDocument document, StoredJson? known, CancellationToken cancellationToken)
    {
        BsyncIds.Validate(document.Id);
        write.Push?.Refuse(document.Id);
        var current = known ?? await ReadOneAsync(write, document.Id, cancellationToken).ConfigureAwait(false);
        var stored = Deserialize(Serialize(document));
        var given = PublisherStamp(document);
        if (current is not null)
        {
            var previous = Deserialize(current.Json).UpdatedAt;
            stored.UpdatedAt = previous;
            if (Serialize(stored) == current.Json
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

        await WriteDocumentAsync(write, document.Id, current is not null, stored, cancellationToken).ConfigureAwait(false);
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

    private async Task<BsyncPublishResult> DeleteOneAsync(WriteScope write, string id, StoredJson? known, CancellationToken cancellationToken)
    {
        write.Push?.Refuse(id);
        var current = known ?? await ReadOneAsync(write, id, cancellationToken).ConfigureAwait(false);
        if (current is null)
        {
            return BsyncPublishResult.None;
        }

        if (current.Deleted)
        {
            return new BsyncPublishResult(0, 1, 0);
        }

        var tombstone = Deserialize(current.Json);
        tombstone.Deleted = true;
        tombstone.UpdatedAt = _publisherClock.Update(tombstone.UpdatedAt);
        await WriteDocumentAsync(write, id, exists: true, tombstone, cancellationToken).ConfigureAwait(false);
        return new BsyncPublishResult(0, 0, 1);
    }

    private async Task<StoredJson?> ReadOneAsync(WriteScope write, string id, CancellationToken cancellationToken)
    {
        await using var read = Command($"SELECT [deleted], [document] FROM {_schema}.[documents] WHERE [feed_id] = @feed AND [id_key] = @id", write.Connection, write.Transaction);
        read.Parameters.Add("@feed", SqlDbType.BigInt).Value = write.Feed;
        read.Parameters.Add("@id", SqlDbType.VarBinary, 512).Value = Key(id);
        await using var reader = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? new StoredJson(reader.GetBoolean(0), reader.GetString(1)) : null;
    }

    private async Task<Dictionary<string, StoredJson>> ReadFeedAsync(WriteScope write, CancellationToken cancellationToken)
    {
        await using var read = Command($"SELECT [id], [deleted], [document] FROM {_schema}.[documents] WHERE [feed_id] = @feed", write.Connection, write.Transaction);
        read.Parameters.Add("@feed", SqlDbType.BigInt).Value = write.Feed;
        var stored = new Dictionary<string, StoredJson>(StringComparer.Ordinal);
        await using var reader = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            stored[reader.GetString(0)] = new StoredJson(reader.GetBoolean(1), reader.GetString(2));
        }

        return stored;
    }

    private async Task<long> WriteDocumentAsync(WriteScope write, string id, bool exists, TDocument document, CancellationToken cancellationToken)
    {
        var version = write.NextVersion();
        await using var store = Command(
            exists
                ? $"UPDATE {_schema}.[documents] SET [version] = @version, [deleted] = @deleted, [document] = @document WHERE [feed_id] = @feed AND [id_key] = @id"
                : $"INSERT INTO {_schema}.[documents] ([feed_id], [id_key], [id], [version], [deleted], [document]) VALUES (@feed, @id, @name, @version, @deleted, @document)",
            write.Connection,
            write.Transaction);
        store.Parameters.Add("@feed", SqlDbType.BigInt).Value = write.Feed;
        store.Parameters.Add("@id", SqlDbType.VarBinary, 512).Value = Key(id);
        store.Parameters.Add("@name", SqlDbType.NVarChar, 256).Value = id;
        store.Parameters.Add("@version", SqlDbType.BigInt).Value = version;
        store.Parameters.Add("@deleted", SqlDbType.Bit).Value = document.Deleted;
        store.Parameters.Add("@document", SqlDbType.NVarChar, -1).Value = Serialize(document);
        await store.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (_readers is { } readers)
        {
            await WriteAccessAsync(write, id, document.Deleted ? null : readers(document), version, cancellationToken).ConfigureAwait(false);
        }

        return version;
    }

    /// <summary>
    /// ADR-015: moves every current reader's access row to <paramref name="version"/> (granted) and marks principals that
    /// just lost access as revoked at the same version. A tombstone (<paramref name="readers"/> null) goes to everyone who
    /// could read the document.
    /// </summary>
    private async Task WriteAccessAsync(WriteScope write, string id, IEnumerable<string>? readers, long version, CancellationToken cancellationToken)
    {
        var batch = new WriteBatch(0);
        AddAccess(batch, id, await ReadGrantedAsync(write, id, cancellationToken).ConfigureAwait(false), readers, version);
        write.Push?.Principals.UnionWith(batch.Access.Select(a => a.Principal));
        if (batch.Access.Count == 0)
        {
            return;
        }

        await using var command = Command(AccessSql, write.Connection, write.Transaction);
        command.Parameters.Add("@feed", SqlDbType.BigInt).Value = write.Feed;
        AddAccessTable(command, batch.Access);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<HashSet<string>> ReadGrantedAsync(WriteScope write, string id, CancellationToken cancellationToken)
    {
        await using var read = Command(
            $"SELECT [principal_key] FROM {_schema}.[document_access] WHERE [feed_id] = @feed AND [id_key] = @id AND [granted] = 1",
            write.Connection,
            write.Transaction);
        read.Parameters.Add("@feed", SqlDbType.BigInt).Value = write.Feed;
        read.Parameters.Add("@id", SqlDbType.VarBinary, 512).Value = Key(id);
        var granted = new HashSet<string>(StringComparer.Ordinal);
        await using var reader = await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            granted.Add(Encoding.BigEndianUnicode.GetString((byte[])reader[0]));
        }

        return granted;
    }

    /// <summary>
    /// ADR-015: reads the caller's access rows in version order (full pages; cost follows what the caller can see). Revoked
    /// rows become removals for replicas that asked for them; others must resnapshot (<c>scope-changed</c>).
    /// </summary>
    /// <remarks>
    /// Under locking READ COMMITTED the statement reads an access row and then its document, which a write can change in
    /// between (it writes the document first, then the access rows): the document is then newer than the row, and the row
    /// may no longer grant it. Such a row ends the page before it (the newer access rows hold the document); when it is
    /// the page's first row the read is repeated, so a page that reports more always advances.
    /// </remarks>
    private async Task<BsyncPullResult<TDocument>> PullMembershipAsync(SqlConnection connection, BsyncCallContext context, BsyncPullRequest request, string? key, BsyncFeedPosition requested, bool leaving, int limit, HashSet<string>? others, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            if (await PullMembershipPageAsync(connection, context, request, key, requested, leaving, limit, others, cancellationToken).ConfigureAwait(false) is { } page)
            {
                return page;
            }

            if (attempt == MembershipReadAttempts)
            {
                throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "The caller's documents kept changing while they were read.", isTransient: true);
            }
        }
    }

    // How often a membership page is read again when its first document changed after its access row was read.
    private const int MembershipReadAttempts = 5;

    // Null when the first row's document changed after its access row was read.
    private async Task<BsyncPullResult<TDocument>?> PullMembershipPageAsync(SqlConnection connection, BsyncCallContext context, BsyncPullRequest request, string? key, BsyncFeedPosition requested, bool leaving, int limit, HashSet<string>? others, CancellationToken cancellationToken)
    {
        // C1: a document still held by another subscription of the replica is not removed; leaving a subscription
        // evicts what only it held.
        var since = BsyncFeedPosition.Begin(request.Since, requested, leaving, 0).Version;
        var raw = new List<(long Version, bool Granted, string Id, long? DocumentVersion, string? Json, bool Elsewhere)>();
        long purgedThrough = 0;
        long floor = 0;
        long head = 0;
        var full = false;
        if (key is not null && BsyncIds.IsValid(key))
        {
            await using var command = Command(
                $"""
                SELECT [purged_through], [sequence] FROM {_schema}.[feeds] WHERE [collection_key] = @collection AND [scope_key] = @scope;
                SELECT TOP (@take) a.[version], a.[granted], a.[id], d.[version], CASE WHEN @leaving = 1 THEN NULL ELSE d.[document] END,
                       CASE WHEN EXISTS (SELECT 1 FROM {_schema}.[document_access] o JOIN @others k ON k.[k] = o.[principal_key]
                                         WHERE o.[feed_id] = a.[feed_id] AND o.[id_key] = a.[id_key] AND o.[granted] = 1) THEN 1 ELSE 0 END
                FROM {_schema}.[document_access] a
                JOIN {_schema}.[feeds] f ON f.[feed_id] = a.[feed_id]
                LEFT JOIN {_schema}.[documents] d ON a.[granted] = 1 AND d.[feed_id] = a.[feed_id] AND d.[id_key] = a.[id_key]
                WHERE f.[collection_key] = @collection AND f.[scope_key] = @scope AND a.[principal_key] = @principal AND a.[version] > @since
                ORDER BY a.[version];
                SELECT [purged_through] FROM {_schema}.[feeds] WHERE [collection_key] = @collection AND [scope_key] = @scope;
                """,
                connection,
                null);
            command.Parameters.Add("@take", SqlDbType.Int).Value = limit + 1;
            AddFeedKey(command, context.Scope);
            command.Parameters.Add("@principal", SqlDbType.VarBinary, 512).Value = Key(key);
            command.Parameters.Add("@since", SqlDbType.BigInt).Value = since;
            command.Parameters.Add("@leaving", SqlDbType.Bit).Value = leaving;
            AddKeys(command, "@others", others ?? []);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                floor = reader.GetInt64(0);
                head = reader.GetInt64(1);
            }

            await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
            var bytes = 0L;
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var json = reader.IsDBNull(4) ? null : reader.GetString(4);
                bytes += json is null ? 0 : Encoding.UTF8.GetByteCount(json);
                if (raw.Count > 0 && raw.Count <= limit && bytes > _options.MaxPageBytes)
                {
                    full = true; // P2
                    break;
                }

                raw.Add((reader.GetInt64(0), reader.GetBoolean(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetInt64(3), json, reader.GetInt32(5) == 1));
            }

            if (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false) && await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                purgedThrough = reader.GetInt64(0);
            }
        }

        requested.CheckHorizon(purgedThrough);
        var from = BsyncFeedPosition.Begin(request.Since, requested, leaving, floor, head);
        var hasMore = full || raw.Count > limit;
        if (raw.Count > limit)
        {
            raw.RemoveAt(raw.Count - 1);
        }

        // As in the plain pull: a row updated during a locking scan can be read twice; keep its newest version.
        var newest = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < raw.Count; i++)
        {
            newest[raw[i].Id] = i;
        }

        var acceptsRemovals = request.Features?.Contains(BsyncFeatures.Removals, StringComparer.Ordinal) == true;
        var changes = new List<BsyncRemoteChange<TDocument>>();
        var removals = new List<string>();
        for (var i = 0; i < raw.Count; i++)
        {
            var row = raw[i];
            if (newest[row.Id] != i)
            {
                continue;
            }

            if (!leaving && row.Granted && row.DocumentVersion is { } stored && stored != row.Version)
            {
                // The document changed after this access row was read (see the remarks): end the page before it.
                if (i == 0)
                {
                    return null;
                }

                raw.RemoveRange(i, raw.Count - i);
                hasMore = true;
                break;
            }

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

    private async Task AdvanceAsync(SqlConnection connection, SqlTransaction transaction, long feed, long sequence, CancellationToken cancellationToken)
    {
        await using var advance = Command($"UPDATE {_schema}.[feeds] SET [sequence] = @sequence WHERE [feed_id] = @feed", connection, transaction);
        advance.Parameters.Add("@sequence", SqlDbType.BigInt).Value = sequence;
        advance.Parameters.Add("@feed", SqlDbType.BigInt).Value = feed;
        await advance.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Locks the caller's feed row for the rest of the transaction, creating it (at the version floor) if needed.</summary>
    private async Task<(long Feed, long Sequence, long PurgedThrough)> LockFeedAsync(SqlConnection connection, SqlTransaction transaction, string scope, CancellationToken cancellationToken)
    {
        await using var command = Command(LockFeedSql, connection, transaction);
        AddFeedKey(command, scope);
        command.Parameters.Add("@collectionName", SqlDbType.NVarChar, 256).Value = _options.Collection;
        command.Parameters.Add("@scopeName", SqlDbType.NVarChar, 256).Value = scope;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
    }

    // Reads the feed row with UPDLOCK, HOLDLOCK (held until the transaction ends), creating it at the version floor.
    private string LockFeedSql =>
            $"""
            DECLARE @feed bigint, @sequence bigint, @purged bigint;
            SELECT @feed = [feed_id], @sequence = [sequence], @purged = [purged_through]
            FROM {_schema}.[feeds] WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
            WHERE [collection_key] = @collection AND [scope_key] = @scope;
            IF @feed IS NULL
            BEGIN
                SELECT @sequence = CAST([value] AS bigint) FROM {_schema}.[meta] WHERE [key] = 'version_floor';
                INSERT INTO {_schema}.[feeds] ([collection_key], [scope_key], [collection], [scope], [sequence], [purged_through])
                VALUES (@collection, @scope, @collectionName, @scopeName, @sequence, 0);
                SELECT @feed = CAST(SCOPE_IDENTITY() AS bigint), @purged = 0;
            END
            SELECT @feed, @sequence, @purged;
            """;

    private async Task<T> InTransactionAsync<T>(DbTransaction? caller, Func<SqlConnection, SqlTransaction, Task<T>> work, CancellationToken cancellationToken)
    {
        if (caller is not null)
        {
            var enlisted = caller as SqlTransaction
                ?? throw new ArgumentException("The transaction must be a Microsoft.Data.SqlClient transaction.", nameof(caller));
            var connection = enlisted.Connection
                ?? throw new ArgumentException("The transaction has already completed.", nameof(caller));
            if (enlisted.IsolationLevel == IsolationLevel.Snapshot)
            {
                // Under SNAPSHOT a read sees the transaction's start, not the latest commit under the feed lock.
                throw new ArgumentException("SNAPSHOT transactions are not supported; use READ COMMITTED (the default).", nameof(caller));
            }

            return await work(connection, enlisted).ConfigureAwait(false);
        }

        try
        {
            await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
            var result = await work(connection, transaction).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsTransient(error))
        {
            // Nothing was committed; the client resends the same operations.
            throw Unavailable(error);
        }
    }

    /// <summary>Retries a read chosen as a deadlock victim (safe: it changed nothing) a few times before reporting it.</summary>
    private static async Task<T> RetryDeadlockAsync<T>(Func<Task<T>> read, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await read().ConfigureAwait(false);
            }
            catch (SqlException error) when (attempt < 4 && error.Number == 1205)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20 * attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>A new, unopened connection to the application's database.</summary>
    private SqlConnection NewConnection() =>
        _options.CreateConnection is { } create
            ? create() ?? throw new InvalidOperationException("CreateConnection returned null.")
            : new SqlConnection(_options.ConnectionString);

    private async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = NewConnection();
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private SqlCommand Command(string sql, SqlConnection connection, SqlTransaction? transaction) =>
        new(sql, connection, transaction) { CommandTimeout = _commandTimeout };

    private void AddFeedKey(SqlCommand command, string scope)
    {
        command.Parameters.Add("@collection", SqlDbType.VarBinary, 512).Value = _collectionKey;
        command.Parameters.Add("@scope", SqlDbType.VarBinary, 512).Value = Key(scope);
    }

    private async Task RefreshEpochAsync(SqlConnection connection, SqlTransaction? transaction, CancellationToken cancellationToken)
    {
        // Another instance may have started a new epoch; read it once per pull (a primary-key lookup).
        await using var command = Command($"SELECT [value] FROM {_schema}.[meta] WHERE [key] = 'epoch'", connection, transaction);
        _epoch = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string
            ?? throw new InvalidOperationException("The Bsync schema has no epoch.");
    }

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

    private static byte[] Key(string value) => Encoding.BigEndianUnicode.GetBytes(value);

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

    // A checkpoint names a position in one feed: bind the collection, the scope and what the caller may see. Each part is
    // length-prefixed, so different (collection, scope, fingerprint) triples never encode to the same text.
    private string ScopeHash(BsyncCallContext context)
    {
        var fingerprint = _options.ScopeFingerprint?.Invoke(context) ?? string.Empty;
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $"{_options.Collection.Length}:{_options.Collection}|{context.Scope.Length}:{context.Scope}|{fingerprint.Length}:{fingerprint}");

        // With membership a checkpoint names a position in one principal's view.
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

    private static bool IsTransient(Exception error) => BsyncOperationFailures.IsTransient(error, IsTransientDatabaseError);

    /// <summary>Whether an operation's failure is lasting, so it rejects the operation (A3).</summary>
    private static bool IsDeterministic(Exception error) => BsyncOperationFailures.IsDeterministic(error, IsTransient);

    private static bool IsConstraintViolation(Exception error) =>
        BsyncOperationFailures.IsConstraintViolation(error) || (error is SqlException sql && !IsTransient(sql) && HasError(sql, BsyncOperationFailures.IsSqlServerConstraintError));

    private static bool IsTransientDatabaseError(DbException error) =>
        error.IsTransient || (error is SqlException sql && HasError(sql, BsyncOperationFailures.IsTransientSqlServerError));

    private static bool HasError(SqlException error, Func<int, bool> matches) =>
        error.Errors.Cast<SqlError>().Any(e => e.Class >= BsyncOperationFailures.MinSqlServerErrorClass && matches(e.Number));

    private static BsyncTransportException Unavailable(Exception error) =>
        new(BsyncErrorCodes.Unavailable, "The database is temporarily unavailable.", isTransient: true, retryAfter: TimeSpan.FromSeconds(1), innerException: error);

    private sealed record StoredJson(bool Deleted, string Json);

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

    private sealed record WriteScope(SqlConnection Connection, SqlTransaction Transaction, BsyncCallContext Context, long Feed, long PurgedThrough, Func<long> NextVersion, ActivePush? Push = null)
    {
        /// <summary>The push's operations whose write handler ended an earlier transaction of it: they are not handled again.</summary>
        public IReadOnlyDictionary<string, BsyncTransactionEndedException<TDocument>>? Ended { get; init; }
    }

    /// <summary>
    /// A push deciding its operations, set while it may run its write handler. A publisher call of the handler in the same
    /// transaction and feed takes its versions from the push's batch instead of the stored sequence, which the push writes
    /// only once it has decided every operation (otherwise both would issue the same versions). It must not write a document
    /// of the push itself: the push decides those from the state it loaded, and would overwrite the publisher's version.
    /// The principals whose access it changed join the push's commit hint.
    /// </summary>
    private sealed class ActivePush(object owner, SqlTransaction transaction, string scope, long feed, long purgedThrough, Func<long> nextVersion, HashSet<string> documents)
    {
        public object Owner { get; } = owner;

        public SqlTransaction Transaction { get; } = transaction;

        public string Scope { get; } = scope;

        public long Feed { get; } = feed;

        public long PurgedThrough { get; } = purgedThrough;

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
}
