namespace Bit.Bsync;

/// <summary>
/// A collection backed by a local replica (browser IndexedDB or native SQLite) through a
/// <see cref="BsyncSession{TDocument}"/>. Writes are durable locally at once and uploaded in the background.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncLocalSyncCollection<TDocument> : IBsyncCollection<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly BsyncSession<TDocument> _session;
    private readonly Func<CancellationToken, Task<string>> _resolveAccount;

    /// <summary>Creates the collection.</summary>
    /// <param name="session">The session that owns the replica.</param>
    /// <param name="resolveAccount">
    /// Returns the signed-in account. When it changes, the next call switches the session to that account's
    /// replica.
    /// </param>
    public BsyncLocalSyncCollection(BsyncSession<TDocument> session, Func<CancellationToken, Task<string>> resolveAccount)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(resolveAccount);
        _session = session;
        _resolveAccount = resolveAccount;
        Capabilities = new BsyncCapabilities(session.Host, DurableOfflineWrites: !session.PullOnly, WritesConfirmedByServer: false, LiveUpdates: session.LiveHints);
    }

    /// <inheritdoc />
    public BsyncCapabilities Capabilities { get; }

    /// <inheritdoc />
    public BsyncStatus Status => _session.Status;

    /// <inheritdoc />
    public async Task<TDocument?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        var record = await engine.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return record is { MissingAfterReset: false, Current.Deleted: false } ? record.Current : null;
    }

    /// <inheritdoc />
    public async Task<BsyncItemStatus?> GetItemStatusAsync(string id, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        return await engine.GetAsync(id, cancellationToken).ConfigureAwait(false) switch
        {
            null => null,
            { MissingAfterReset: true } => new BsyncItemStatus(BsyncItemState.MissingAfterReset),
            { Conflict: not null } => new BsyncItemStatus(BsyncItemState.Conflicted),
            { Rejection: { } rejection } => new BsyncItemStatus(BsyncItemState.Rejected, rejection.ErrorCode) { Arguments = rejection.Arguments },
            { IsDirty: true } => new BsyncItemStatus(BsyncItemState.Pending),
            _ => new BsyncItemStatus(BsyncItemState.Synced),
        };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TDocument>> QueryAsync(BsyncQuery<TDocument>? query = null, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        query ??= new BsyncQuery<TDocument>();
        BsyncQueries.Validate(query);
        if (query.Order is not null)
        {
            var documents = await engine.QueryAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            BsyncQueries.Materialized(documents.Count, "full-sort");
            var result = query.Apply(documents);
            BsyncQueries.Returned(result.Count, "full-sort");
            return result;
        }

        // Both the default (id) order and an index are store order: walk it in pages and stop at the limit, so memory
        // and time stay bounded by the page, however large the collection is.
        var matches = new List<TDocument>(query.Limit);
        var skip = query.Skip;
        await foreach (var document in WalkAsync(engine, query, cancellationToken).ConfigureAwait(false))
        {
            if (skip > 0)
            {
                skip--;
                continue;
            }

            matches.Add(document);
            if (matches.Count == query.Limit)
            {
                break;
            }
        }

        BsyncQueries.Returned(matches.Count, query.Index is null ? "id-page" : "index-page");
        return matches;
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(BsyncQuery<TDocument>? query = null, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        query ??= new BsyncQuery<TDocument>();
        BsyncQueries.Validate(query);
        if (query is { Index: { } index, Where: null })
        {
            _ = await engine.PrepareIndexAsync(index.Index, cancellationToken).ConfigureAwait(false);
            return await engine.CountIndexAsync(index, cancellationToken).ConfigureAwait(false);
        }

        if (query is { Index: null, Where: null })
        {
            // The order does not change a count: the store counts without reading any document (P12).
            return await engine.CountLiveAsync(cancellationToken).ConfigureAwait(false);
        }

        if (query.Order is not null)
        {
            var documents = await engine.QueryAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            BsyncQueries.Materialized(documents.Count, "full-count");
            return documents.Count(d => query.Where?.Invoke(d) ?? true);
        }

        var count = 0;
        await foreach (var _ in WalkAsync(engine, query, cancellationToken).ConfigureAwait(false))
        {
            count++;
        }

        return count;
    }

    /// <summary>The matching documents in store order (id, or the query's index), read page by page.</summary>
    private static async IAsyncEnumerable<TDocument> WalkAsync(BsyncEngine<TDocument> engine, BsyncQuery<TDocument> query, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (query.Index is { } indexQuery && !await engine.PrepareIndexAsync(indexQuery.Index, cancellationToken).ConfigureAwait(false))
        {
            // P11: without usable stored keys every page would evaluate the whole collection; evaluate it once instead.
            var all = await engine.QueryIndexAsync(indexQuery, null, int.MaxValue, cancellationToken).ConfigureAwait(false);
            BsyncQueries.Materialized(all.Count, "index-fallback");
            foreach (var document in all)
            {
                if (query.Where?.Invoke(document) ?? true)
                {
                    yield return document;
                }
            }

            yield break;
        }

        string? afterId = null;
        BsyncIndexCursor? afterEntry = null;
        while (true)
        {
            var page = query.Index is { } index
                ? await engine.QueryIndexAsync(index, afterEntry, BsyncQueries.PageSize, cancellationToken).ConfigureAwait(false)
                : await engine.QueryPageAsync(afterId, BsyncQueries.PageSize, cancellationToken: cancellationToken).ConfigureAwait(false);
            BsyncQueries.Materialized(page.Count, query.Index is null ? "id-page" : "index-page");
            foreach (var document in page)
            {
                if (query.Where?.Invoke(document) ?? true)
                {
                    yield return document;
                }
            }

            if (page.Count < BsyncQueries.PageSize)
            {
                yield break;
            }

            afterId = page[^1].Id;
            afterEntry = query.Index is { } current ? BsyncLocalStoreIndexing.CursorOf(current, page[^1]) : null;
        }
    }

    /// <inheritdoc />
    public async Task<BsyncWriteResult> SaveAsync(TDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        var receipt = await engine.WriteAsync(document, cancellationToken).ConfigureAwait(false);
        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return Saved(receipt);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Checked atomically with the local commit (<see cref="BsyncEngine{TDocument}.WriteAsync(TDocument, BsyncHlcTimestamp, CancellationToken)"/>):
    /// a pull, a conflict decision, a revert or another save that replaced the expected revision makes it
    /// <see cref="BsyncConfirmation.Conflict"/> without writing. The server's acceptance of this replica's own edit keeps its
    /// <see cref="IBsyncEntity.UpdatedAt"/>, so one editor's saves chain on <see cref="BsyncWriteResult.UpdatedAt"/> while they
    /// upload in the background. One exception: an edit the server rejected with <c>clock-skew</c> is stamped again in the
    /// background (<see cref="BsyncOptions{TDocument}.RestampSkewedWrites"/>), and a save chained on its old timestamp is then
    /// <see cref="BsyncConfirmation.Conflict"/>: read the document again (same content, new timestamp) and save on it.
    /// </remarks>
    public async Task<BsyncWriteResult> SaveAsync(TDocument document, BsyncHlcTimestamp expected, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        BsyncLocalWriteReceipt receipt;
        try
        {
            receipt = await engine.WriteAsync(document, expected, cancellationToken).ConfigureAwait(false);
        }
        catch (BsyncStaleWriteException)
        {
            return new BsyncWriteResult(document.Id, BsyncConfirmation.Conflict, "The document changed since it was read. Reload it and apply the change again.");
        }

        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return Saved(receipt);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncWriteResult>> SaveAllAsync(IReadOnlyList<TDocument> documents, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        var receipts = await engine.WriteGroupAsync(documents, cancellationToken).ConfigureAwait(false);
        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return [.. receipts.Select(Saved)];
    }

    /// <inheritdoc />
    public async Task<BsyncWriteResult> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        if (await engine.DeleteAsync(id, cancellationToken).ConfigureAwait(false) is not { } receipt)
        {
            return new BsyncWriteResult(id, BsyncConfirmation.NotFound);
        }

        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return Saved(receipt);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BsyncDocumentConflict<TDocument>>> GetConflictsAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        var records = await engine.GetConflictsAsync(limit, cancellationToken).ConfigureAwait(false);
        return [.. records.Select(r => new BsyncDocumentConflict<TDocument>(r.Current.Id, r.Conflict!.Local, r.Conflict.Server, r.Conflict.Base) { Earlier = r.Conflict.Earlier })];
    }

    /// <inheritdoc />
    public async Task<BsyncGoalResult> SyncAsync(BsyncGoal goal, TimeSpan budget, IProgress<BsyncProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        return await _session.SyncGoalAsync(_resolveAccount, goal, budget, progress, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<BsyncIssuePage> GetIssuesAsync(int offset = 0, int limit = 100, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        var counts = await engine.CountIssuesAsync(cancellationToken).ConfigureAwait(false);
        // Conflicts come first. A page past them reads none, so the rejected list is skipped by the conflicts before it.
        var skipped = offset < counts.Conflicts ? 0 : counts.Conflicts;
        var wanted = (int)Math.Min((long)offset - skipped + limit, int.MaxValue);
        var conflicts = offset < counts.Conflicts ? await engine.GetConflictsAsync(wanted, cancellationToken).ConfigureAwait(false) : [];
        var rejected = offset + limit > counts.Conflicts ? await engine.GetRejectedAsync(wanted, cancellationToken).ConfigureAwait(false) : [];
        var items = conflicts.Select(r => new BsyncIssue(r.Current.Id, BsyncIssueKind.Conflict) { ServerUpdatedAt = r.Conflict?.Server.UpdatedAt })
            .Concat(rejected.Select(r => new BsyncIssue(
                r.Current.Id,
                r.Rejection?.ErrorCode == BsyncPushErrorCodes.GroupFailed ? BsyncIssueKind.Blocked : BsyncIssueKind.Rejected,
                r.Rejection?.ErrorCode,
                r.Rejection?.Message)
            { Arguments = r.Rejection?.Arguments }))
            .Skip(offset - skipped)
            .Take(limit)
            .ToList();
        return new BsyncIssuePage(items, counts.Total);
    }

    /// <inheritdoc />
    public async Task<BsyncWriteResult> ResolveConflictAsync(string id, TDocument resolved, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        if (await engine.ResolveConflictAsync(id, resolved, cancellationToken).ConfigureAwait(false) is not { } receipt)
        {
            return new BsyncWriteResult(id, BsyncConfirmation.NotFound);
        }

        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return Saved(receipt);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Checked atomically with the local commit
    /// (<see cref="BsyncEngine{TDocument}.ResolveConflictAsync(string, TDocument, BsyncHlcTimestamp, CancellationToken)"/>): when a
    /// pull moved the conflict's server side to a newer state since it was read, nothing is written and the result is
    /// <see cref="BsyncConfirmation.Conflict"/>.
    /// </remarks>
    public async Task<BsyncWriteResult> ResolveConflictAsync(string id, TDocument resolved, BsyncHlcTimestamp expectedServer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        BsyncLocalWriteReceipt? receipt;
        try
        {
            receipt = await engine.ResolveConflictAsync(id, resolved, expectedServer, cancellationToken).ConfigureAwait(false);
        }
        catch (BsyncStaleWriteException)
        {
            return new BsyncWriteResult(id, BsyncConfirmation.Conflict, "The server's version changed since the conflict was read. Read the conflict again and decide against the newer version.");
        }

        if (receipt is not { } resolution)
        {
            return new BsyncWriteResult(id, BsyncConfirmation.NotFound);
        }

        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return Saved(resolution);
    }

    /// <inheritdoc />
    public async Task<bool> DiscardConflictAsync(string id, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        if (!await engine.DiscardConflictAsync(id, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public async Task<BsyncWriteResult> RetryAsync(string id, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        if (await engine.RetryRejectedAsync(id, cancellationToken).ConfigureAwait(false) is not { } receipt)
        {
            return new BsyncWriteResult(id, BsyncConfirmation.NotFound);
        }

        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return Saved(receipt);
    }

    /// <inheritdoc />
    public async Task<bool> RevertAsync(string id, CancellationToken cancellationToken = default)
    {
        var engine = await EngineAsync(cancellationToken).ConfigureAwait(false);
        if (!await engine.RevertAsync(id, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await _session.NotifyCommittedWriteAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public IDisposable Subscribe(Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        _session.Changed += onChanged;
        return new BsyncUnsubscriber(() => _session.Changed -= onChanged);
    }

    /// <inheritdoc />
    public IDisposable Subscribe(Action<BsyncChange> onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        _session.DocumentsChanged += onChanged;
        return new BsyncUnsubscriber(() => _session.DocumentsChanged -= onChanged);
    }

    /// <summary>The result of a write committed locally: its timestamp and local revision (for <see cref="BsyncGoal.Accepted(string, long)"/>).</summary>
    private static BsyncWriteResult Saved(BsyncLocalWriteReceipt receipt) =>
        new(receipt.Id, BsyncConfirmation.SavedLocally) { UpdatedAt = receipt.UpdatedAt, LocalRevision = receipt.LocalRevision };

    private async Task<BsyncEngine<TDocument>> EngineAsync(CancellationToken cancellationToken)
    {
        var account = await _resolveAccount(cancellationToken).ConfigureAwait(false);
        return await _session.GetEngineAsync(account, cancellationToken).ConfigureAwait(false);
    }
}
