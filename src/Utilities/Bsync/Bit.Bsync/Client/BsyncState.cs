namespace Bit.Bsync;

/// <summary>Replication state of a collection.</summary>
public enum BsyncState
{
    /// <summary>Opening the local replica or connecting.</summary>
    Starting = 0,

    /// <summary>Nothing known to be pending; the last sync reached the server's then-current state.</summary>
    Synced = 1,

    /// <summary>A sync is running or more work is queued.</summary>
    Syncing = 2,

    /// <summary>The server is unreachable; local writes are kept and retried with backoff.</summary>
    Offline = 3,

    /// <summary>Another tab owns replication for this replica; this tab reads and writes locally.</summary>
    Follower = 4,

    /// <summary>Sync stopped for a reason that needs the user or the app (sign-in, upgrade, rejected writes, storage).</summary>
    AttentionRequired = 5,

    /// <summary>The session was stopped or disposed.</summary>
    Stopped = 6,

    /// <summary>Replication is paused (for example while a native app is in the background) or not enabled; local work continues.</summary>
    Paused = 7,

    /// <summary>
    /// The replica is encrypted and its key is locked: the host's key callback threw
    /// <see cref="BsyncReplicaKeyUnavailableException"/> with <see cref="BsyncReplicaKeyUnavailableException.Locked"/>. Nothing
    /// is open and nothing is lost. Show the user a way to unlock the key, then use the collection again: every operation
    /// opens the replica, and asks for the key, anew.
    /// </summary>
    Locked = 8,
}
