namespace Bit.Bsync;

/// <summary>The result of a write.</summary>
/// <param name="Id">The document id.</param>
/// <param name="Confirmation">How far the write is confirmed.</param>
/// <param name="Message">An error code or explanation for <see cref="BsyncConfirmation.Rejected"/> and <see cref="BsyncConfirmation.Conflict"/>.</param>
public sealed record BsyncWriteResult(string Id, BsyncConfirmation Confirmation, string? Message = null)
{
    /// <summary>Whether the write took effect (locally or on the server).</summary>
    public bool Succeeded => Confirmation is BsyncConfirmation.SavedLocally or BsyncConfirmation.AcceptedByServer;

    /// <summary>
    /// The <see cref="IBsyncEntity.UpdatedAt"/> the written revision was stamped with when the write took effect, otherwise
    /// <see langword="null"/>. The caller's object is not modified: pass this value as the <c>expected</c> revision of the
    /// same editor's next conditional save
    /// (<see cref="IBsyncCollection{TDocument}.SaveAsync(TDocument, BsyncHlcTimestamp, CancellationToken)"/>).
    /// </summary>
    public BsyncHlcTimestamp? UpdatedAt { get; init; }

    /// <summary>
    /// The local revision the write created in a local replica (<see cref="BsyncLocalWriteReceipt.LocalRevision"/>), to wait
    /// for its upload with <see cref="BsyncGoal.Accepted(string, long)"/> or, over several collections,
    /// <see cref="BsyncGoal.Accepted(string, string, long)"/>; <see langword="null"/> when nothing was written locally (a
    /// server-connected collection, whose successful writes are already accepted, or a write that did not take effect).
    /// </summary>
    public long? LocalRevision { get; init; }
}
