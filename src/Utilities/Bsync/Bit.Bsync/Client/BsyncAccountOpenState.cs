
namespace Bit.Bsync;

/// <summary>Outcome of opening local account resources. Network credentials are separate from local unlock.</summary>
public enum BsyncAccountOpenState
{
    /// <summary>All local replicas are open.</summary>
    Opened,
    /// <summary>Local key access is locked.</summary>
    Locked,
    /// <summary>A required local key is unavailable; data remains intact.</summary>
    KeyUnavailable,
    /// <summary>Storage cannot be opened or its schema is unsupported.</summary>
    StorageUnavailable,
    /// <summary>No account is open, including after completing interrupted deletion.</summary>
    Stopped,
    /// <summary>Local replicas are open, but the host cannot currently supply network credentials.</summary>
    CredentialsRequired,
    /// <summary>The host deferred local opening until a migration can safely complete; existing data remains intact.</summary>
    Migrating,
    /// <summary>Another account lifetime is performing exclusive deletion/migration. Retry after it closes.</summary>
    InUse,
}
