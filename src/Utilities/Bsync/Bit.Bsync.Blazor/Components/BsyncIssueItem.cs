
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

    /// <summary>Settles a conflict with <paramref name="resolved"/> (for example a merge of both versions).</summary>
    public Task<BsyncWriteResult> ResolveAsync(TDocument resolved) => Collection.ResolveConflictAsync(Issue.Id, resolved);
}
