namespace Bit.Bsync;

/// <summary>
/// Tells the other server processes of one database about commits, for an authority that has no way of its own to (the EF
/// Core authority, which otherwise only polls): <c>UsePostgreSqlCommitHints</c> of Bit.Bsync.Server.PostgreSql registers one
/// on PostgreSQL's <c>LISTEN</c>/<c>NOTIFY</c>, and an application can register its own message bus as this service. What
/// it carries are hints (I13): one may be lost, repeated or late.
/// </summary>
/// <remarks>
/// A hint names the collection and the scope only. It does not say whose documents changed
/// (<see cref="BsyncAuthorityCommit.Principals"/>), so on the receiving processes it wakes every hint stream of the scope,
/// also those of users who cannot read the changed document: they learn that something changed in the scope and when, never
/// what. Everyone who can listen on the relay's transport sees collection names, scopes and the time of each commit.
/// </remarks>
public interface IBsyncCommitRelay
{
    /// <summary>
    /// Tells the other processes that <paramref name="scope"/> of <paramref name="collection"/> changed. Called on the
    /// committing thread after the commit: returns at once and never throws for a failed delivery.
    /// </summary>
    void Publish(string collection, string scope);

    /// <summary>
    /// Calls <paramref name="committed"/> with the scope of each commit of <paramref name="collection"/> that another process
    /// published, until the result is disposed. This process's own <see cref="Publish"/> does not come back.
    /// </summary>
    IDisposable Subscribe(string collection, Action<string> committed);
}
