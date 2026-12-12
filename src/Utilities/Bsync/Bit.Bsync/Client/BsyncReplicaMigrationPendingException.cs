
namespace Bit.Bsync;

/// <summary>Host replica factories throw this when a migration requires a later retry; never open an empty replacement.</summary>
public sealed class BsyncReplicaMigrationPendingException() : Exception("Local replica migration must complete before opening.");
