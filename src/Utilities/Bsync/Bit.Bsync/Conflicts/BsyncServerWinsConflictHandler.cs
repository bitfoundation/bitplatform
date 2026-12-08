namespace Bit.Bsync;

/// <summary>
/// The server's current state always wins; local changes that conflict are discarded. Mirrors
/// RxDB's default and protects against a long-offline client clobbering newer collaborative changes.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncServerWinsConflictHandler<TDocument> : IBsyncConflictHandler<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <inheritdoc />
    public BsyncConflictResolution<TDocument> Resolve(BsyncConflictContext<TDocument> context) =>
        BsyncConflictResolution<TDocument>.AcceptMaster();
}
