namespace Bit.Bsync;

/// <summary>
/// Tells the other server processes of one database about commits, for an authority that has no way of its own to (the EF
/// Core authority, which otherwise only polls): <c>UsePostgreSqlCommitHints</c> of Bit.Bsync.Server.PostgreSql registers one
/// on PostgreSQL's <c>LISTEN</c>/<c>NOTIFY</c>, and an application can register its own message bus as this service. What
/// it carries are hints (I13): one may be lost, repeated or late.
/// </summary>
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
