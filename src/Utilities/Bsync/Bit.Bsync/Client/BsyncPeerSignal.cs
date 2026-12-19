namespace Bit.Bsync;

/// <summary>What one session tells the other sessions sharing its replica (E1).</summary>
public enum BsyncPeerSignal
{
    /// <summary>This session committed a change to the shared replica; <see cref="BsyncPeerMessage.Ids"/> lists the records.</summary>
    Changed = 0,

    /// <summary>A follower wrote locally and asks the session holding the replication lease to sync now.</summary>
    SyncRequested = 1,

    /// <summary>
    /// A follower became visible (its tab is shown) while the lease holder may be hidden and throttled: a hidden lease
    /// holder hands the lease over (E1).
    /// </summary>
    Visible = 2,

    /// <summary>The lease holder released the lease for a visible session; followers try to take it at once (E1).</summary>
    Released = 3,
}
