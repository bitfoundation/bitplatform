namespace Bit.Bsync;

/// <summary>What one session tells the other sessions sharing its replica (E1).</summary>
public enum BsyncPeerSignal
{
    /// <summary>This session committed a change to the shared replica; <see cref="BsyncPeerMessage.Ids"/> lists the records.</summary>
    Changed = 0,

    /// <summary>
    /// A follower wrote locally, or waits for a goal, and asks the session holding the replication lease to sync now.
    /// <see cref="BsyncPeerMessage.Ids"/> names the follower's goal waits, if any; the lease holder answers them with
    /// <see cref="Synced"/>.
    /// </summary>
    SyncRequested = 1,

    /// <summary>
    /// A follower became visible (its tab is shown) while the lease holder may be hidden and throttled: a hidden lease
    /// holder hands the lease over (E1).
    /// </summary>
    Visible = 2,

    /// <summary>The lease holder released the lease for a visible session; followers try to take it at once (E1).</summary>
    Released = 3,

    /// <summary>
    /// The lease holder completed a run that started after the goal waits named in <see cref="BsyncPeerMessage.Ids"/> asked
    /// for it (<see cref="SyncRequested"/>) and whose pull read everything the server had (uploads may remain): those waits
    /// are caught up (E1). Sessions of an older version ignore it, and their waits time out as before.
    /// </summary>
    Synced = 4,
}
