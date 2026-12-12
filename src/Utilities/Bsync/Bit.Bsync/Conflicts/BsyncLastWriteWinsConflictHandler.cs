namespace Bit.Bsync;

/// <summary>
/// Resolves by comparing authoring timestamps: the state with the greater origin
/// <see cref="IBsyncEntity.UpdatedAt"/> wins, whole-document, including deletions. A winning local
/// state is re-pushed with its original timestamp (<see cref="BsyncConflictResolution{TDocument}.KeepFork"/>),
/// so the result does not depend on which replica uploads first. Ties (which require identical node
/// ids) fall back to the server.
/// </summary>
/// <remarks>
/// This is a lossy policy: the losing concurrent edit is discarded. Its correctness depends on replica
/// clocks being roughly synchronized; the server bounds forward skew but cannot detect a clock that runs
/// behind.
/// </remarks>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncLastWriteWinsConflictHandler<TDocument> : IBsyncConflictHandler<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <inheritdoc />
    public BsyncConflictResolution<TDocument> Resolve(BsyncConflictContext<TDocument> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Fork.UpdatedAt > context.RealMaster.UpdatedAt
            ? BsyncConflictResolution<TDocument>.KeepFork()
            : BsyncConflictResolution<TDocument>.AcceptMaster();
    }
}
