
namespace Bit.Bsync;

/// <summary>Persisted transfer state, independent of document replication status.</summary>
public enum BsyncBlobTransferState
{
    /// <summary>Eligible for execution.</summary>
    Queued,
    /// <summary>Owned by a worker; recovered by the next owner after interruption.</summary>
    Running,
    /// <summary>Retry after connectivity/backoff allows.</summary>
    WaitingForConnectivity,
    /// <summary>Host must restore credentials and resume the job.</summary>
    WaitingForCredentials,
    /// <summary>Explicitly paused.</summary>
    Paused,
    /// <summary>Requires explicit retry or repair.</summary>
    Failed,
    /// <summary>Verified local download or authority-confirmed upload.</summary>
    Complete,
    /// <summary>Explicitly canceled; an already committed remote upload cannot be recalled.</summary>
    Canceled,
}
