namespace Bit.Bsync;

/// <summary>One document that needs a decision.</summary>
/// <param name="Id">The document id.</param>
/// <param name="Kind">What kind of decision.</param>
/// <param name="ErrorCode">For a rejection, the server's stable code (match on it, never on <paramref name="Message"/>).</param>
/// <param name="Message">For a rejection, the server's explanation, for logs and developers.</param>
public sealed record BsyncIssue(string Id, BsyncIssueKind Kind, string? ErrorCode = null, string? Message = null)
{
    /// <summary>Values that complete <see cref="ErrorCode"/> (task C5), when the server sent any.</summary>
    public IReadOnlyDictionary<string, string>? Arguments { get; init; }

    /// <summary>
    /// For a conflict, the <see cref="IBsyncEntity.UpdatedAt"/> of the server state it was kept against when the issue was
    /// listed, so a decision made on the issue can be refused once a newer server state arrived
    /// (<see cref="IBsyncCollection{TDocument}.ResolveConflictAsync(string, TDocument, BsyncHlcTimestamp, CancellationToken)"/>);
    /// otherwise <see langword="null"/>.
    /// </summary>
    public BsyncHlcTimestamp? ServerUpdatedAt { get; init; }
}
