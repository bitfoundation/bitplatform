namespace Bit.Bsync;

/// <summary>
/// The default strategy: nothing is overwritten and nothing is lost. The replica shows the server's state and keeps
/// the local change as an unresolved conflict, with the common ancestor, until the application or user resolves it
/// (<c>BsyncEngine.ResolveConflictAsync</c>) or discards it.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncDeferConflictHandler<TDocument> : IBsyncConflictHandler<TDocument>
    where TDocument : class, IBsyncEntity
{
    /// <inheritdoc />
    public BsyncConflictResolution<TDocument> Resolve(BsyncConflictContext<TDocument> context) => BsyncConflictResolution<TDocument>.Defer();
}
