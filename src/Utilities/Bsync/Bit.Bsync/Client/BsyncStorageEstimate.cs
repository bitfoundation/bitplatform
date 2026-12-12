namespace Bit.Bsync;

/// <summary>
/// The platform's estimate of the storage the replica's origin uses and may use (E3), for example a browser's
/// <c>navigator.storage.estimate()</c>. Estimates are approximate and never promise that a write will fit.
/// </summary>
/// <param name="Usage">Bytes in use.</param>
/// <param name="Quota">Bytes the platform says the origin may use.</param>
public sealed record BsyncStorageEstimate(long Usage, long Quota)
{
    /// <summary>The used share of the quota, from 0 to 1 (more when over quota); <see langword="null"/> without a quota.</summary>
    public double? UsedFraction => Quota > 0 ? (double)Usage / Quota : null;
}
