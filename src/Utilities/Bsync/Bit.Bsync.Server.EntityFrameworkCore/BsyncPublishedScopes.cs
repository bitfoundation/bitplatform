namespace Bit.Bsync;

/// <summary>
/// The feeds a save published to, announced once its transaction committed: an authority publishing in somebody else's
/// transaction cannot tell when that is.
/// </summary>
internal sealed class BsyncPublishedScopes
{
    private readonly HashSet<(IBsyncCommitAnnouncer Authority, string Scope)> _changed = [];

    /// <summary>Notes what publishing to <paramref name="scope"/> through <paramref name="publisher"/> changed.</summary>
    public void Add(object publisher, string scope, BsyncPublishResult result)
    {
        if (publisher is IBsyncCommitAnnouncer authority && (result.Written > 0 || result.Deleted > 0))
        {
            _changed.Add((authority, scope));
        }
    }

    /// <summary>Announces the feeds noted. Call after the commit.</summary>
    public void Announce()
    {
        foreach (var (authority, scope) in _changed)
        {
            authority.AnnounceCommitted(scope);
        }
    }
}
