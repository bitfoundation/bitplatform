
namespace Bit.Bsync;

/// <summary>Durable replacement progress. Promotion includes the provider's full hash verification and atomic switch.</summary>
public enum BsyncBlobRepairState
{
    /// <summary>Repairable damage was observed; bytes have not been replaced.</summary>
    Needed,
    /// <summary>Isolated partial content is resumable under physical content ownership.</summary>
    Downloading,
    /// <summary>Durable intent precedes verification and atomic provider promotion; reverify on restart.</summary>
    Promoting,
    /// <summary>Verified bytes are reachable. A lost transfer acknowledgement can be reconciled without downloading again.</summary>
    Completed,
    /// <summary>Capacity, credentials, keys or connectivity require a later retry.</summary>
    Deferred,
    /// <summary>Explicit host action is required; unreadable data is retained.</summary>
    RecoveryRequired,
}
