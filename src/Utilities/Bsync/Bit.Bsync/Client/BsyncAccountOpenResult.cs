
namespace Bit.Bsync;

/// <summary>Local open result; paused/offline opening does not test server credentials.</summary>
/// <param name="State">Local resource outcome.</param>
/// <param name="Account">Account scope.</param>
/// <param name="PendingWork">Current summary, or null when inaccessible storage makes it unknown.</param>
public sealed record BsyncAccountOpenResult(BsyncAccountOpenState State, BsyncAccountScope Account, BsyncAccountPendingWork? PendingWork);
