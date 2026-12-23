namespace Bit.Bsync;

/// <summary>
/// The UI-facing API for one synchronized collection. Components and view models depend only on this interface,
/// so the same UI code works in every Blazor render mode and in native hosts; what differs between hosts is
/// described by <see cref="Capabilities"/> and by the confirmation level of each write.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public interface IBsyncCollection<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <summary>What this host can do (offline writes, server-confirmed writes, live updates).</summary>
    BsyncCapabilities Capabilities { get; }

    /// <summary>The current replication status.</summary>
    BsyncStatus Status { get; }

    /// <summary>Returns the document, or <see langword="null"/> if it does not exist or is deleted.</summary>
    Task<TDocument?> GetAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns documents matching <paramref name="query"/>, bounded by <see cref="BsyncQuery{TDocument}.Limit"/>. The
    /// filter and order run in memory (they are not translated to a database query). With the default order (by id), local
    /// replicas read the store in index order page by page and stop at the limit; a custom order reads the whole
    /// collection.
    /// </summary>
    Task<IReadOnlyList<TDocument>> QueryAsync(BsyncQuery<TDocument>? query = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the documents <paramref name="query"/> matches, ignoring its <see cref="BsyncQuery{TDocument}.Skip"/> and
    /// <see cref="BsyncQuery{TDocument}.Limit"/> (ADR-018). An index range without <see cref="BsyncQuery{TDocument}.Where"/>
    /// is counted by the store; otherwise the default pages through <see cref="QueryAsync"/>.
    /// </summary>
    async Task<int> CountAsync(BsyncQuery<TDocument>? query = null, CancellationToken cancellationToken = default)
    {
        query = (query ?? new BsyncQuery<TDocument>()) with { Limit = BsyncQuery<TDocument>.MaxLimit };
        var count = 0;
        while (true)
        {
            var page = await QueryAsync(query with { Skip = count }, cancellationToken).ConfigureAwait(false);
            count += page.Count;
            if (page.Count < BsyncQuery<TDocument>.MaxLimit)
            {
                return count;
            }
        }
    }

    /// <summary>Returns where one document stands (synced, pending, rejected), or <see langword="null"/> if unknown.</summary>
    Task<BsyncItemStatus?> GetItemStatusAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Creates or updates a document. The result says how far the write is confirmed.</summary>
    /// <remarks>
    /// What a save is checked against depends on the host. A local replica (<see cref="BsyncLocalSyncCollection{TDocument}"/>)
    /// keeps last-writer-wins locally: the save replaces whatever the replica holds now, also a newer state pulled from another
    /// device after the document was read, and conflicts are detected only when the upload reaches the server (against the
    /// server state the replica knew). A server-connected collection bases an instance it returned on the version that
    /// instance was read at and reports <see cref="BsyncConfirmation.Conflict"/> when the server has a newer one; see its
    /// remarks for other instances. An editor that keeps a copy open while sync runs should use the conditional
    /// <see cref="SaveAsync(TDocument, BsyncHlcTimestamp, CancellationToken)"/>, which refuses a stale save on every host.
    /// </remarks>
    Task<BsyncWriteResult> SaveAsync(TDocument document, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or updates a document only if it is still the revision the edit was made on (a conditional save for an
    /// editor that keeps a copy open while sync runs). When the document changed since (another device's edit, a conflict
    /// decision, a revert, another save), nothing is written and the result is <see cref="BsyncConfirmation.Conflict"/>:
    /// read the document again and apply the edit to it.
    /// </summary>
    /// <param name="document">The edited document.</param>
    /// <param name="expected">
    /// The <see cref="IBsyncEntity.UpdatedAt"/> of the revision the edit was made on: the value the document had when it was
    /// read, or <see cref="BsyncWriteResult.UpdatedAt"/> of the same editor's previous save. <see cref="BsyncHlcTimestamp.MinValue"/>
    /// creates the document only if there is no live document with its id: none was ever stored, it was deleted, or a local
    /// replica hides it after a reset (<see cref="BsyncItemState.MissingAfterReset"/>), exactly when <see cref="GetAsync"/>
    /// returns <see langword="null"/>. Any other value matches only a live document, so a save on a document deleted since it
    /// was read is refused.
    /// </param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <remarks>
    /// <para>A local replica checks the condition atomically with its local commit; the upload then follows like any other write.
    /// A server-connected collection checks it against the authority's stored document and bases the write on that version,
    /// so a change committed in between is refused by the authority too. The default implementation throws
    /// <see cref="NotSupportedException"/>.</para>
    /// <para>On a local replica one background step renews the timestamp of the replica's own edit: an edit the server
    /// rejected with <c>clock-skew</c> (the device clock was ahead) is stamped again and resent
    /// (<see cref="BsyncOptions{TDocument}.RestampSkewedWrites"/>). A save chained on that edit's
    /// <see cref="BsyncWriteResult.UpdatedAt"/> is then <see cref="BsyncConfirmation.Conflict"/>: read the document again (same
    /// content, new timestamp) and save on it.</para>
    /// </remarks>
    Task<BsyncWriteResult> SaveAsync(TDocument document, BsyncHlcTimestamp expected, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This collection does not support conditional saves.");

    /// <summary>
    /// Saves several documents as one dependency group: the server applies them all or none (for example an order and its
    /// lines). Local replicas commit the group at once and upload it in one request; server-connected hosts write it in one
    /// request. Set <see cref="IBsyncEntity.Deleted"/> on a document to delete it as part of the group.
    /// </summary>
    Task<IReadOnlyList<BsyncWriteResult>> SaveAllAsync(IReadOnlyList<TDocument> documents, CancellationToken cancellationToken = default);

    /// <summary>Deletes a document (a tombstone that replicates).</summary>
    Task<BsyncWriteResult> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns up to <paramref name="limit"/> documents whose local change conflicted with a newer server change
    /// and was kept for a decision (the default conflict policy). Hosts without a local replica return an empty list:
    /// their writes report <see cref="BsyncConfirmation.Conflict"/> immediately instead.
    /// </summary>
    Task<IReadOnlyList<BsyncDocumentConflict<TDocument>>> GetConflictsAsync(int limit = 100, CancellationToken cancellationToken = default);

    /// <summary>
    /// Waits until <paramref name="goal"/> is reached or <paramref name="budget"/> runs out (task C4), for example
    /// <see cref="BsyncGoal.Complete"/> before signing out, or <see cref="BsyncGoal.Accepted(string, long)"/> with a write's revision.
    /// Background replication continues either way; cancelling the wait never undoes a local write.
    /// </summary>
    Task<BsyncGoalResult> SyncAsync(BsyncGoal goal, TimeSpan budget, IProgress<BsyncProgress>? progress = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This collection cannot wait for sync goals.");

    /// <summary>
    /// Returns a page of documents that need a decision (kept conflicts, rejections, blocked group members) and how many
    /// there are in all (task C5). Hosts without a local replica return an empty page.
    /// </summary>
    Task<BsyncIssuePage> GetIssuesAsync(int offset = 0, int limit = 100, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This collection does not list issues.");

    /// <summary>
    /// Resolves a kept conflict: <paramref name="resolved"/> becomes a new local change based on the newest server
    /// state known locally, and is uploaded like any other write. Returns <see cref="BsyncConfirmation.NotFound"/> if
    /// the document has no unresolved conflict.
    /// </summary>
    Task<BsyncWriteResult> ResolveConflictAsync(string id, TDocument resolved, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves a kept conflict like <see cref="ResolveConflictAsync(string, TDocument, CancellationToken)"/>, but only if its
    /// server side is still the state the decision was made against (a conflict UI that stays open while sync runs). When a
    /// newer server state arrived since (the conflict now offers it), nothing is written and the result is
    /// <see cref="BsyncConfirmation.Conflict"/>: read the conflict again and decide against the newer state. Returns
    /// <see cref="BsyncConfirmation.NotFound"/> if the document has no unresolved conflict.
    /// </summary>
    /// <param name="id">The document id.</param>
    /// <param name="resolved">The decided document.</param>
    /// <param name="expectedServer">
    /// The <see cref="IBsyncEntity.UpdatedAt"/> of the conflict's <see cref="BsyncDocumentConflict{TDocument}.Server"/> side as
    /// it was read (<see cref="GetConflictsAsync"/>), or <see cref="BsyncIssue.ServerUpdatedAt"/> of the issue.
    /// </param>
    /// <param name="cancellationToken">Cancels the resolution.</param>
    /// <remarks>The default implementation throws <see cref="NotSupportedException"/>.</remarks>
    Task<BsyncWriteResult> ResolveConflictAsync(string id, TDocument resolved, BsyncHlcTimestamp expectedServer, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This collection does not support conditional conflict resolutions.");

    /// <summary>Drops the kept local change of a conflict; the server state stays. Returns whether a conflict existed.</summary>
    Task<bool> DiscardConflictAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads a rejected change again as a new write (after the cause was fixed, for example a permission or the
    /// device clock). Returns <see cref="BsyncConfirmation.NotFound"/> if the document is not rejected.
    /// </summary>
    Task<BsyncWriteResult> RetryAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Discards the unsynchronized change of a document (pending or rejected) and returns it to the newest server
    /// state known. Returns whether there was a change to discard. An upload already in flight cannot be recalled.
    /// </summary>
    Task<bool> RevertAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls <paramref name="onChanged"/> when documents or <see cref="Status"/> may have changed. The callback
    /// may run on any thread: Blazor components should call <c>InvokeAsync(StateHasChanged)</c>, other UIs should
    /// dispatch to their UI thread, and then re-query. Dispose the result (for example in the component's or view
    /// model's <c>Dispose</c>) to stop receiving calls.
    /// </summary>
    IDisposable Subscribe(Action onChanged);

    /// <summary>
    /// Calls <paramref name="onChanged"/> with the ids of the documents that changed (D5), so a view can skip a re-query
    /// that cannot affect it; <see cref="BsyncChange.Unknown"/> when they are not known. Status changes are not reported
    /// here. Dispose the result to stop. The default implementation reports every change as unknown.
    /// </summary>
    IDisposable Subscribe(Action<BsyncChange> onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        return Subscribe(() => onChanged(BsyncChange.Unknown));
    }
}
