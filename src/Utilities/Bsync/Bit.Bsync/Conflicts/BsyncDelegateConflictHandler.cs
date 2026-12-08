namespace Bit.Bsync;

/// <summary>
/// Adapts a delegate into an <see cref="IBsyncConflictHandler{TDocument}"/>, the simplest way to plug in
/// custom merge logic without declaring a class.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
public sealed class BsyncDelegateConflictHandler<TDocument> : IBsyncConflictHandler<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly Func<BsyncConflictContext<TDocument>, BsyncConflictResolution<TDocument>> _resolve;

    /// <summary>Wraps <paramref name="resolve"/> as a conflict handler.</summary>
    public BsyncDelegateConflictHandler(Func<BsyncConflictContext<TDocument>, BsyncConflictResolution<TDocument>> resolve)
    {
        ArgumentNullException.ThrowIfNull(resolve);
        _resolve = resolve;
    }

    /// <inheritdoc />
    public BsyncConflictResolution<TDocument> Resolve(BsyncConflictContext<TDocument> context) => _resolve(context);
}
