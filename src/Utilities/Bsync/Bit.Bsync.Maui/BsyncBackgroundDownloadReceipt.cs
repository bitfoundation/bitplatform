
namespace Bit.Bsync;

/// <summary>A durable record of one OS-owned download, written before the OS task exists (E4).</summary>
/// <param name="SchemaVersion">Record format (1).</param>
/// <param name="AccountKey">The account's storage key.</param>
/// <param name="Id">The download id (a GUID in N format).</param>
/// <param name="Sha256">The expected content hash.</param>
/// <param name="Size">The expected length.</param>
/// <param name="PinOwner">The cache pin owner that keeps the imported content.</param>
/// <param name="Imported">Whether the bytes were verified and imported.</param>
public sealed record BsyncBackgroundDownloadReceipt(int SchemaVersion, string AccountKey, string Id, string Sha256,
    long Size, string PinOwner, bool Imported = false)
{
    /// <summary>
    /// Why the spooled bytes can never be imported (<c>verification-failed</c>: their length or hash does not match), or
    /// null. <see cref="BsyncBackgroundDownloadInbox.DrainAsync"/> skips a failed download, keeping its receipt and spool
    /// for explicit repair (<see cref="BsyncBackgroundDownloadInbox.ForgetAsync"/>, then a new download).
    /// </summary>
    public string? Failure { get; init; }
}
