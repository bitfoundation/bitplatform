
namespace Bit.Bsync;

/// <summary>Approximate origin-wide storage hints, separate from managed payload accounting.</summary>
/// <param name="UsageBytes">Estimated usage, if exposed by the browser.</param>
/// <param name="QuotaBytes">Estimated quota, if exposed by the browser.</param>
public sealed record BsyncBrowserStorageEstimate(long? UsageBytes, long? QuotaBytes);
