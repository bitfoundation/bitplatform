namespace Bit.Bsync;

/// <summary>A conflict kept for later resolution.</summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="Server">The server state the local change conflicted with.</param>
/// <param name="ServerVersion">The server version of <paramref name="Server"/>.</param>
/// <param name="Local">The local change that was not applied.</param>
/// <param name="Base">The common ancestor the local change was made from, if known.</param>
public sealed record BsyncConflict<TDocument>(TDocument Server, long ServerVersion, TDocument Local, TDocument? Base)
    where TDocument : class, IBsyncEntity
{
    /// <summary>
    /// Local changes of earlier kept conflicts of the record that are still undecided, oldest first. With the server view
    /// (<see cref="BsyncKeptConflictView.Server"/>) a record that keeps a conflict can be edited and pushed; when that
    /// edit conflicts again and is kept too, it becomes <see cref="Local"/> and the change it displaced is listed here,
    /// so no local change is lost before someone decides. Resolving or discarding the conflict decides them all.
    /// </summary>
    public IReadOnlyList<TDocument> Earlier { get; init; } = [];
}
