
namespace Bit.Bsync;

/// <summary>One issue shown by <see cref="BsyncIssueList{TDocument}"/>, with the actions that settle it.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Issue">The conflict or rejection.</param>
/// <param name="Collection">The collection it belongs to.</param>
public sealed record BsyncIssueItem<TDocument>(BsyncIssue Issue, IBsyncCollection<TDocument> Collection)
    where TDocument : class, IBsyncEntity
{
    /// <summary>Sends a rejected change again (after the cause was fixed).</summary>
    public Task<BsyncWriteResult> RetryAsync() => Collection.RetryAsync(Issue.Id);

    /// <summary>Gives up a rejected local change and returns to the server's version.</summary>
    public Task<bool> RevertAsync() => Collection.RevertAsync(Issue.Id);

    /// <summary>Keeps the server's version of a conflicted document.</summary>
    public Task<bool> DiscardAsync() => Collection.DiscardConflictAsync(Issue.Id);

    /// <summary>
    /// Settles a conflict with <paramref name="resolved"/> (for example a merge of both versions). When the issue names the
    /// server state the conflict was kept against (<see cref="BsyncIssue.ServerUpdatedAt"/>), the decision is taken only if the
    /// conflict still offers that state
    /// (<see cref="IBsyncCollection{TDocument}.ResolveConflictAsync(string, TDocument, BsyncHlcTimestamp, CancellationToken)"/>):
    /// once a newer server state arrived the result is <see cref="BsyncConfirmation.Conflict"/> and nothing is written, so a
    /// decision shown against an older state never overwrites a newer one. The list refreshes with the newer state; decide again.
    /// </summary>
    public Task<BsyncWriteResult> ResolveAsync(TDocument resolved) =>
        Issue.ServerUpdatedAt is { } server
            ? Collection.ResolveConflictAsync(Issue.Id, resolved, server)
            : Collection.ResolveConflictAsync(Issue.Id, resolved);

    /// <summary>
    /// Settles a conflict with <paramref name="resolved"/> only if its server side is still the state with
    /// <paramref name="expectedServer"/> as its <see cref="IBsyncEntity.UpdatedAt"/>: the state the decision was shown against,
    /// for example <see cref="BsyncDocumentConflict{TDocument}.Server"/> as read with
    /// <see cref="IBsyncCollection{TDocument}.GetConflictsAsync"/>.
    /// </summary>
    public Task<BsyncWriteResult> ResolveAsync(TDocument resolved, BsyncHlcTimestamp expectedServer) =>
        Collection.ResolveConflictAsync(Issue.Id, resolved, expectedServer);
}
