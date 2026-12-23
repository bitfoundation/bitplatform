
namespace Bit.Bsync;

/// <summary>Stable, idempotent account request. Hosts use Account.StorageKey as their unique work name.</summary>
/// <param name="Account">Local account boundary; never server authorization.</param>
/// <param name="Priority">Host priority hint.</param>
/// <param name="Constraints">Host constraints.</param>
public sealed record BsyncBackgroundWorkRequest(BsyncAccountScope Account, int Priority, BsyncBackgroundConstraints Constraints);
