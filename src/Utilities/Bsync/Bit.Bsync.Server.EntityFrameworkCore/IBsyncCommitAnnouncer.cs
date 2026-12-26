namespace Bit.Bsync;

/// <summary>An authority that does not learn by itself when a transaction it published in commits (the EF Core authority).</summary>
internal interface IBsyncCommitAnnouncer
{
    /// <summary>Tells this process's subscribers, and the other processes, that a transaction that changed <paramref name="scope"/>'s feed committed.</summary>
    void AnnounceCommitted(string scope);
}
